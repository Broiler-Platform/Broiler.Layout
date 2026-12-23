using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;


namespace Broiler.Layout.Engine;

internal partial class CssBox : CssBoxProperties, IDisposable
{
    /// <summary>
    /// CSS Multi-column §6.2: resolves <c>column-gap</c>.  The initial value
    /// 'normal' is ≈ 1em; an explicit length (including 0) overrides it.
    /// </summary>
    internal double ResolveColumnGap()
    {
        if (!string.IsNullOrEmpty(ColumnGap) && ColumnGap != "normal")
            // column-gap resolves against the multicol container's own (already zoom-scaled) content
            // width, so a percentage carries the full effective factor; an absolute gap scales by zoom.
            return ParseUsedLength(ColumnGap, Size.Width, percentAgainstContainingBlock: false);

        return GetEmHeight(); // 'normal' ≈ 1em, already zoomed via GetEmHeight (increment 2)
    }

    private sealed class FlexItemLayout
    {
        public required CssBox Box { get; init; }
        public double Grow { get; init; }
        public double Shrink { get; init; }

        /// <summary>
        /// The item's flex base size as an outer width (CSS Flexbox §9.2 step 3), before its min
        /// and max widths clamp it. §9.7 distributes a line's free space from this.
        /// </summary>
        public double FlexBaseOuterWidth { get; init; }

        /// <summary>
        /// The item's inner flex base size: its flex base size as a content-box width, by which
        /// §9.7 scales its <c>flex-shrink</c>.
        /// </summary>
        public double FlexBaseInnerWidth { get; init; }

        /// <summary>
        /// The item's hypothetical main size as an outer width: its flex base size clamped by its
        /// min and max widths. Lines are broken by this, and whether a line grows or shrinks is
        /// decided by it (§9.3, §9.7 step 1).
        /// </summary>
        public double HypotheticalOuterWidth { get; init; }

        public double TargetOuterWidth { get; set; }

        /// <summary>
        /// The item's cross-axis content height when that size is definite before layout — its own
        /// <c>height</c>, or the height it stretches to in a container whose cross size is definite.
        /// <see langword="null"/> when the cross size is content-based, which is when CSS Flexbox
        /// §4.5 has no transferred size suggestion to offer.
        /// </summary>
        public double? DefiniteCrossContentHeight { get; init; }
    }

    private sealed class FlexLineLayout
    {
        public List<FlexItemLayout> Items { get; } = [];
        public double HypotheticalOuterWidth { get; set; }
        public double CrossSize { get; set; }
    }

    /// <summary>
    /// The main or the cross axis of a flex container, along or across its content box:
    /// <paramref name="Length"/> long from <paramref name="Near"/>, its left or its top edge. The far
    /// edge is the right or the bottom one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The alignment keywords name an axis' ends in two ways (CSS Box Alignment 3 §4.1).
    /// <c>start</c> and <c>end</c> go by the text: across the page, right-to-left text starts at the
    /// right. <c>flex-start</c> and <c>flex-end</c> go by the flex layout, whose main-start and
    /// cross-start the items and the lines are laid out from (CSS Flexbox §5.1, §5.2). Those are the
    /// text's ends, too, unless <c>row-reverse</c>, <c>column-reverse</c> or <c>wrap-reverse</c>
    /// swaps them.
    /// </para>
    /// <para>
    /// The direction of the text used to go unread, and <c>row-reverse</c> packed the items to the
    /// other end without turning their order round: two items in a right-to-left row stood at its
    /// left end, the first left of the second, and those of a <c>row-reverse</c> one at its right
    /// end, in the same order. Browsers put the first at the right end in both.
    /// </para>
    /// </remarks>
    /// <param name="StartIsFar">Whether the text starts at the far edge.</param>
    /// <param name="Reversed">Whether the items, or the lines, are laid out against the text.</param>
    private readonly record struct FlexAxis(double Near, double Length, bool StartIsFar, bool Reversed)
    {
        /// <summary>Whether main-start, or cross-start, is the far edge.</summary>
        public bool FlexStartIsFar => StartIsFar != Reversed;

        /// <summary>
        /// The near edge of what is <paramref name="size"/> long and begins <paramref name="offset"/>
        /// from main-start or cross-start.
        /// </summary>
        public double NearEdge(double offset, double size) =>
            FlexStartIsFar ? Near + Length - offset - size : Near + offset;
    }

    private bool IsFlexContainer() => Display is "flex" or "inline-flex";

    /// <summary>
    /// The item whose baseline this flex container's is (CSS Flexbox §8.5): on the line nearest the
    /// start of its text, or of the page, the item nearest that start. Null when that is its first
    /// item (<see cref="CssLayoutEngine.FirstFlexOrGridItem"/>), or before it was laid out.
    /// </summary>
    /// <remarks>
    /// The items of a <c>row-reverse</c> container run against its text, so it is the last on their
    /// line, and the lines of a <c>wrap-reverse</c> one against the page, so it is on the last. An
    /// <c>inline-flex</c> container with <c>row-reverse</c> and a 2px and then a 12px item stands on
    /// the bottom of the 12px one, as browsers have it.
    /// </remarks>
    internal CssBox? FlexBaselineItem { get; private set; }

    /// <summary>
    /// Whether this box is a flex item: a child of a flex container, and not out of its flow
    /// (CSS Flexbox §4).
    /// </summary>
    private bool IsFlexItem() => ParentBox is { } parent && parent.IsFlexContainer() && IsInFlowFlexItem(this);

    /// <summary>
    /// Whether this box's text runs from right to left, and with it its inline axis (CSS Writing
    /// Modes 4 §2.1).
    /// </summary>
    private bool IsRightToLeft() =>
        string.Equals(Direction?.Trim(), CssConstants.Rtl, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// CSS Flexbox §5.4 / CSS Display §3: reorders this container's children into <em>order-modified
    /// document order</em> — ascending <c>order</c>, document order preserved within an ordinal group.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Done by sorting <see cref="CssBoxProperties.Boxes"/> in place rather than inside one layout
    /// algorithm, because the children reach the page by several routes: a row flex container walks
    /// this list itself, a column one falls through to ordinary block/inline flow over the same list
    /// (the line-break-per-item path in <c>CssLayoutEngine</c>), and painting walks it too. `order`
    /// is defined to affect layout *and* paint order, so moving the boxes once serves all three.
    /// </para>
    /// <para>
    /// The sort is stable, so equal <c>order</c> keeps document order, and it is idempotent: a list
    /// already in order-modified order re-sorts to itself, which matters because layout runs more
    /// than once per render. Boxes whose <c>order</c> is absent or not an integer count as 0, the
    /// initial value.
    /// </para>
    /// <para>
    /// A container reaches its children's layout by two routes, and both sort here first: a
    /// block-level one through <see cref="LayoutBlockChildren"/>, and one laid out as an atomic
    /// inline-level box (an <c>inline-flex</c> or <c>inline-grid</c> one, or a flex or grid
    /// container that is itself an item laid out that way) through
    /// <c>CssLayoutEngine.FlowInlineBlock</c>.
    /// </para>
    /// </remarks>
    internal void ApplyOrderModifiedDocumentOrder()
    {
        if (Boxes.Count < 2)
            return;

        var orders = new int[Boxes.Count];
        var reordered = false;
        for (var index = 0; index < Boxes.Count; index++)
        {
            orders[index] = ParseOrder(Boxes[index].Order);
            if (index > 0 && orders[index] < orders[index - 1])
                reordered = true;
        }

        if (!reordered)
            return;

        // List<T>.Sort is unstable, so pair each box with its document index and break ties on it.
        var sorted = new List<CssBox>(Boxes.Count);
        var indices = new List<int>(Boxes.Count);
        for (var index = 0; index < Boxes.Count; index++)
            indices.Add(index);

        indices.Sort((left, right) =>
        {
            var byOrder = orders[left].CompareTo(orders[right]);
            return byOrder != 0 ? byOrder : left.CompareTo(right);
        });

        foreach (var index in indices)
            sorted.Add(Boxes[index]);

        Boxes.Clear();
        Boxes.AddRange(sorted);
    }

    private static int ParseOrder(string? value) =>
        int.TryParse((value ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var order)
            ? order
            : 0;

    internal bool IsRowFlexContainer()
    {
        if (!IsFlexContainer())
            return false;

        string direction = FlexDirection?.Trim().ToLowerInvariant() ?? "row";
        return direction is not ("column" or "column-reverse");
    }

    /// <summary>A flex container whose main axis is the block axis, so its cross axis is inline.</summary>
    internal bool IsColumnFlexContainer() => IsFlexContainer() && !IsRowFlexContainer();

    /// <summary>
    /// CSS Flexbox §9.9.1: the min- and max-content widths of a row flex container's content box.
    /// Its items sit side by side on one line, so their contributions add up, where the children
    /// of a block container, each on a line of its own, contribute the widest.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The max-content width is the sum of the items' max-content contributions, each item's
    /// max-content width and its horizontal margins, with a column gap between each two. The
    /// min-content width of a single-line container is the same sum over the min-content
    /// contributions. A multi-line one can break between any two items, so its min-content width
    /// is its largest single contribution, with no gap.
    /// </para>
    /// <para>
    /// Every intrinsic measurement took a flex container for a block container. Its items are
    /// blockified, so each started a line of its own, and a row came out as wide as its widest
    /// item. An auto-width inline-flex row, a floated or absolutely positioned flex row, and one
    /// sized min-, max- or fit-content all squeezed their items into that width, where the items
    /// wrapped or ran out of the box.
    /// </para>
    /// <para>
    /// A percentage gap resolves against zero here, as CSS Box Alignment has it for intrinsic size
    /// contributions. Children that are not flex items (out of flow, <c>display: none</c>, or
    /// collapsible white space) contribute nothing, as they take no room in layout.
    /// </para>
    /// </remarks>
    /// <returns><see langword="false"/> for anything but a row flex container in a horizontal
    /// writing mode, whose width is then its main size.</returns>
    internal bool TryGetFlexRowIntrinsicContentWidths(out double minContent, out double maxContent)
    {
        minContent = 0;
        maxContent = 0;

        if (!IsRowFlexContainer() || IsVerticalWritingMode(WritingMode))
            return false;

        bool multiLine = FlexWrap is "wrap" or "wrap-reverse";
        double gap = ResolveFlexGap(ColumnGap, 0);
        double sumOfMins = 0, sumOfMaxes = 0, largestMin = 0;
        int items = 0;

        foreach (var child in Boxes)
        {
            if (!IsInFlowFlexItem(child) || IsCollapsibleWhitespaceItem(child))
                continue;

            child.GetMinMaxWidth(out double childMin, out double childMax);
            double margins = child.ActualMarginLeft + child.ActualMarginRight;

            childMin = child.HoldContribution(double.IsNaN(childMin) ? 0 : childMin) + (double.IsNaN(margins) ? 0 : margins);
            childMax = child.HoldContribution(double.IsNaN(childMax) ? 0 : childMax) + (double.IsNaN(margins) ? 0 : margins);

            sumOfMins += childMin;
            sumOfMaxes += childMax;
            largestMin = Math.Max(largestMin, childMin);
            items++;
        }

        double gaps = items > 1 && gap > 0 ? (items - 1) * gap : 0;
        maxContent = sumOfMaxes + gaps;
        minContent = multiLine ? largestMin : sumOfMins + gaps;
        return true;
    }

    internal void PerformFlexRowLayout(ILayoutEnvironment g)
    {
        using var trace = LayoutWorkTrace.Measure(LayoutWorkTrace.Ops.Flex);

        EnsureDescendantWordsMeasured(g);

        double contentLeft = ClientLeft;
        double contentTop = ClientTop;
        double contentWidth = Math.Max(0, Size.Width
            - ActualBorderLeftWidth - ActualBorderRightWidth
            - ActualPaddingLeft - ActualPaddingRight);

        double columnGap = ResolveFlexGap(ColumnGap, contentWidth);
        double rowGap = ResolveFlexGap(RowGap, Size.Height);
        bool wrap = FlexWrap is "wrap" or "wrap-reverse";

        var lines = new List<FlexLineLayout>();
        var currentLine = new FlexLineLayout();

        // Read before the items are measured, not after: an item's *cross* size is what CSS
        // Flexbox §4.5 transfers through an aspect ratio to bound its main size, and the container's
        // definite content height is where a stretched item's cross size comes from.
        double? definiteContentHeight = TryGetDefiniteContentHeight();

        foreach (var child in Boxes)
        {
            if (!IsInFlowFlexItem(child))
                continue;

            double? itemCrossContentHeight =
                ResolveFlexItemDefiniteCrossContentHeight(child, definiteContentHeight);

            double margins = child.ActualMarginLeft + child.ActualMarginRight;
            double flexBase = ResolveFlexItemFlexBaseBorderBoxWidth(
                child, contentWidth, itemCrossContentHeight);

            var item = new FlexItemLayout
            {
                Box = child,
                Grow = ParseFlexFactor(child.FlexGrow, 0),
                Shrink = ParseFlexFactor(child.FlexShrink, 1),
                DefiniteCrossContentHeight = itemCrossContentHeight,
                FlexBaseOuterWidth = flexBase + margins,
                FlexBaseInnerWidth = flexBase
                    - child.ActualBorderLeftWidth - child.ActualBorderRightWidth
                    - child.ActualPaddingLeft - child.ActualPaddingRight,
                HypotheticalOuterWidth = margins + ClampFlexItemBorderBoxWidth(
                    child, flexBase, contentWidth, itemCrossContentHeight),
            };

            item.TargetOuterWidth = item.HypotheticalOuterWidth;

            // §9.3 step 5, with a gap between each two items (CSS Box Alignment 3 §8.1), and not only
            // before this one: with the others left out, nine of ten 30px items 20px apart went on a
            // 300px line, where browsers put six.
            double candidateWidth = currentLine.HypotheticalOuterWidth + item.HypotheticalOuterWidth
                + currentLine.Items.Count * columnGap;

            if (wrap && currentLine.Items.Count > 0 && candidateWidth > contentWidth + 0.5)
            {
                lines.Add(currentLine);
                currentLine = new FlexLineLayout();
            }

            currentLine.Items.Add(item);
            currentLine.HypotheticalOuterWidth += item.HypotheticalOuterWidth;
        }

        if (currentLine.Items.Count > 0 || lines.Count == 0)
            lines.Add(currentLine);

        // A column stretched across its line flexes and aligns its items in the height that gives it,
        // and a row aligns and stretches its own. §9.8: where this container has a definite height and
        // one line, that is known from the start, and they are laid out at it. Elsewhere the line is
        // only as tall as the items turn out to be, and once it is, the column's passes run again, and
        // the row is laid out again (StretchFlexLineItems). None of that is done in a layout that is
        // itself done again (LeavesHeightsToALaterLayout).
        bool settlesHeights = Boxes.Exists(StretchesFlexContainer) && !LeavesHeightsToALaterLayout();
        double? definiteLineHeight = settlesHeights && !wrap && definiteContentHeight is { } definite
            ? ClampToContentHeightBounds(definite)
            : null;

        foreach (var line in lines)
        {
            ResolveFlexLineWidths(line, contentWidth, columnGap);

            foreach (var item in line.Items)
            {
                double? stretchedHeight = definiteLineHeight is { } lineHeight && StretchesFlexContainer(item.Box)
                    ? StretchedFlexItemHeight(item.Box, lineHeight) + item.Box.ActualMarginTop + item.Box.ActualMarginBottom
                    : null;

                LayoutFlexItemAtTargetSize(g, item.Box, item.TargetOuterWidth, stretchedHeight);

                double itemHeight = GetFlexItemOuterHeight(item.Box);

                if (itemHeight > line.CrossSize)
                    line.CrossSize = itemHeight;
            }
        }

        var mainAxis = FlexRowMainAxis(contentWidth);
        var crossAxis = ResolveFlexRowLineCrossSizes(
            lines, wrap, definiteContentHeight, contentTop, rowGap, out double lineOffset, out double lineGap);

        var startLine = lines[crossAxis.Reversed ? ^1 : 0].Items;
        FlexBaselineItem = startLine.Count > 0 ? startLine[mainAxis.Reversed ? ^1 : 0].Box : null;

        double contentExtent = 0;

        foreach (var line in lines)
        {
            StretchFlexLineItems(g, line, settlesHeights: settlesHeights && definiteLineHeight is null);

            double lineTop = crossAxis.NearEdge(lineOffset, line.CrossSize);
            double usedWidth = 0;
            int autoMargins = 0;

            foreach (var item in line.Items)
            {
                usedWidth += item.TargetOuterWidth;
                autoMargins += (item.Box.IsSpecifiedMarginLeftAuto ? 1 : 0) + (item.Box.IsSpecifiedMarginRightAuto ? 1 : 0);
            }

            int itemCount = line.Items.Count;
            double freeSpace = contentWidth - usedWidth - Math.Max(0, itemCount - 1) * columnGap;

            // §9.5 step 12: auto margins share the free space the items have left, and justify-content
            // has none to hand out then. They counted as nothing: `margin-left: auto` on the last item
            // of a row, the usual way to push it to the end, left it beside the one before.
            double autoMargin = 0;

            if (autoMargins > 0 && freeSpace > 0)
            {
                autoMargin = freeSpace / autoMargins;
                freeSpace = 0;
            }

            ResolveJustifyContent(itemCount, freeSpace, columnGap, mainAxis, out double itemOffset, out double itemGap);

            // In order from main-start, wherever that is.
            foreach (var item in line.Items)
            {
                var child = item.Box;

                double borderBoxWidth = Math.Max(0, item.TargetOuterWidth
                    - child.ActualMarginLeft - child.ActualMarginRight);
                double marginLeft = child.ActualMarginLeft + (child.IsSpecifiedMarginLeftAuto ? autoMargin : 0);
                double marginRight = child.ActualMarginRight + (child.IsSpecifiedMarginRightAuto ? autoMargin : 0);
                double marginBoxWidth = marginLeft + borderBoxWidth + marginRight;
                double itemLeft = mainAxis.NearEdge(itemOffset, marginBoxWidth) + marginLeft;

                double crossOffset = ResolveFlexCrossOffset(
                    child, line.CrossSize - GetFlexItemOuterHeight(child), crossAxis, selfStartIsFar: false,
                    child.IsSpecifiedMarginTopAuto, child.IsSpecifiedMarginBottomAuto);
                double itemTop = lineTop + crossOffset + child.ActualMarginTop;

                MoveFlexItemTo(child, itemLeft, itemTop);

                itemOffset += marginBoxWidth + itemGap;

                // The temporary width is restored after child layout; keep
                // the used border-box width in Size for painting/layout dumps.
                if (borderBoxWidth > 0 && Math.Abs(child.Size.Width - borderBoxWidth) > 0.5)
                    child.Size = new SizeF((float)borderBoxWidth, child.Size.Height);
            }

            lineOffset += line.CrossSize + lineGap;
            contentExtent += line.CrossSize + rowGap;
        }

        if (lines.Count > 0)
            contentExtent -= rowGap;

        // The lines' own extent, not where align-content has moved them to within the container's
        // height: a container is as tall as its lines, and its min-height, max-height or definite
        // height, which is where the free space the lines share came from, is applied after.
        ActualBottom = contentTop + contentExtent + ActualPaddingBottom + ActualBorderBottomWidth;
        ActualRight = Location.X + Size.Width;

        LayoutOutOfFlowFlexChildren(g, contentLeft, contentTop);
    }

    /// <summary>
    /// A row flex container's main axis: across its content box as its text runs, from the right in
    /// right-to-left text, or against it under <c>row-reverse</c> (CSS Flexbox §5.1).
    /// </summary>
    private FlexAxis FlexRowMainAxis(double contentWidth) =>
        new(ClientLeft, contentWidth, IsRightToLeft(), Reversed:
            string.Equals(FlexDirection?.Trim(), "row-reverse", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Moves a flex item to where the flex layout places its border box, from where the item's own
    /// layout left it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS2.1 §9.4.3: a relatively positioned item takes up the room the flex layout gives it and is
    /// then shifted by its offset, as its own layout shifted it. Moved to its place from where that
    /// layout left it, it lost the offset.
    /// </para>
    /// <para>
    /// The item takes what it holds with it, except a box that is positioned against something
    /// outside the item (see <see cref="OffsetLeftInFlow"/>): a menu with <c>left: 0</c> in the
    /// first item of a right-to-left bar, positioned against the bar, stays at the bar's left.
    /// </para>
    /// </remarks>
    private static void MoveFlexItemTo(CssBox child, double left, double top)
    {
        var (relativeX, relativeY) = child.RelativePositionOffset();
        double dx = left + relativeX - child.Location.X;
        double dy = top + relativeY - child.Location.Y;

        if (Math.Abs(dx) > 0.1)
            child.OffsetLeftInFlow(dx);

        if (Math.Abs(dy) > 0.1)
            child.OffsetTopInFlow(dy);
    }

    /// <summary>
    /// CSS Flexbox §4.1: an absolutely-positioned child of a flex container takes no part in
    /// flex layout, but it is still laid out — and painted — at a static position the container
    /// gives it (<see cref="OutOfFlowFlexChildLeft"/>).
    /// </summary>
    /// <remarks>
    /// This path replaces the ordinary block-flow child loop wholesale, and that loop is what
    /// calls <see cref="PerformLayout"/> on every child. Without this, an out-of-flow child of a
    /// flex container was never laid out at all and so never reached the canvas: a
    /// <c>body { display: flex }</c> holding a fixed backdrop and an abspos panel painted
    /// neither (WPT css-transforms/dynamic-fixed-pos-cb-change, whose test *and* reference both
    /// rendered a bare background).
    /// </remarks>
    private void LayoutOutOfFlowFlexChildren(ILayoutEnvironment g, double contentLeft, double contentTop)
    {
        foreach (var child in Boxes)
        {
            if (child.Display == CssConstants.None
                || child.Position is not (CssConstants.Absolute or CssConstants.Fixed))
                continue;

            child.Location = new PointF((float)contentLeft, (float)contentTop);
            child.ActualBottom = contentTop;
            child.PerformLayout(g);

            // §4.1 again, for the axes no inset pinned: the static position is where the child
            // would sit "as if it were the sole flex item", at the content box's top and where
            // justify-content puts a lone item along it. PerformLayout starts the child from there
            // (ComputeStaticAndFloatPosition), but can give it another width after that, a table for
            // one, and moves it down by its align-self as it would a block container's child.
            bool hasLeft = IsSpecifiedInset(child.Left), hasRight = IsSpecifiedInset(child.Right);
            bool hasTop = IsSpecifiedInset(child.Top), hasBottom = IsSpecifiedInset(child.Bottom);

            if (!hasLeft && !hasRight)
            {
                double dx = OutOfFlowFlexChildLeft(child) - child.Location.X;
                if (Math.Abs(dx) > 0.1)
                    child.OffsetLeft(dx);
            }

            if (!hasTop && !hasBottom)
            {
                double dy = contentTop + child.ActualMarginTop - child.Location.Y;
                if (Math.Abs(dy) > 0.1)
                    child.OffsetTop(dy);
            }
        }
    }

    /// <summary>
    /// CSS Flexbox §4.1: the left edge of an out-of-flow child of this flex container at its static
    /// position, which is where it would sit if it were the container's only item: along a row where
    /// <c>justify-content</c> would put it, and across a column where its alignment would. Its
    /// <c>auto</c> margins count as nothing.
    /// </summary>
    /// <remarks>
    /// It was the content box's left edge, where a lone item of a left-to-right container stands
    /// unless it is aligned. In a right-to-left one it stands at the right edge.
    /// </remarks>
    private double OutOfFlowFlexChildLeft(CssBox child)
    {
        // The rotation of vertical text leaves an out-of-flow box where it is on the page
        // (TransformVerticalSubtree), so the axes of the layout before it are not the box's.
        if (IsVerticalWritingMode(WritingMode))
            return ClientLeft + child.ActualMarginLeft;

        double contentWidth = Math.Max(0, Size.Width
            - ActualBorderLeftWidth - ActualBorderRightWidth
            - ActualPaddingLeft - ActualPaddingRight);
        double outerWidth = child.Size.Width + child.ActualMarginLeft + child.ActualMarginRight;

        if (IsRowFlexContainer())
        {
            var mainAxis = FlexRowMainAxis(contentWidth);
            var (align, safe) = ParseJustifyContent(mainAxis);

            // These centre a lone item, and one in the flow only as long as it does not overflow the
            // start. Browsers do not ask that of a static position.
            if (align is "space-around" or "space-evenly")
                align = "center";

            ResolveContentDistribution(
                align, safe, 1, contentWidth - outerWidth, 0, mainAxis, out double offset, out _);
            return mainAxis.NearEdge(offset, outerWidth) + child.ActualMarginLeft;
        }

        return ClientLeft + child.ActualMarginLeft + ResolveFlexCrossOffset(
            child, contentWidth - outerWidth, FlexColumnCrossAxis(contentWidth), child.IsRightToLeft(),
            nearMarginAuto: false, farMarginAuto: false);
    }

    private static bool IsSpecifiedInset(string value) =>
        !string.IsNullOrEmpty(value) && value != CssConstants.Auto;

    private static bool IsInFlowFlexItem(CssBox child) =>
        child.Display != CssConstants.None
        && child.Position is not (CssConstants.Absolute or CssConstants.Fixed);

    /// <summary>
    /// CSS Flexbox §9.2 step 3: an item's flex base size, as a border-box width, before its min and
    /// max widths clamp it into its hypothetical main size.
    /// </summary>
    private static double ResolveFlexItemFlexBaseBorderBoxWidth(
        CssBox child, double containerContentWidth, double? definiteCrossContentHeight)
    {
        double borderBoxWidth;
        string? basis = child.UsedFlexBasis(isWidth: true);

        if (!string.IsNullOrEmpty(basis)
            && !basis.Equals("auto", StringComparison.OrdinalIgnoreCase)
            && !basis.Equals("content", StringComparison.OrdinalIgnoreCase))
        {
            borderBoxWidth = child.ResolveSpecifiedWidthToBorderBox(
                ParseFlexLengthOrZero(child, basis, containerContentWidth));
        }
        else if (child.Width != CssConstants.Auto && !string.IsNullOrEmpty(child.Width)
            && !IsIntrinsicWidthKeyword(child.Width))
        {
            borderBoxWidth = child.ResolveSpecifiedWidthToBorderBox(
                ParseFlexLengthOrZero(child, child.Width, containerContentWidth));
        }
        // §9.2 step 3.B: an item with an intrinsic aspect ratio, a flex base size that would come
        // from its content, and a *definite* cross size takes its flex base size from that cross
        // size through the ratio — not from its natural main size. A 16x16 image stretched to a
        // 40px-tall row is 40px wide, and one whose `max-height` caps the stretch at 10px is 10px
        // wide; both are what css-flexbox/image-as-flexitem-size-003 measures, and Broiler left
        // every such item at its bitmap's width.
        else if (TryGetTransferredSizeSuggestion(
            child, definiteCrossContentHeight, authorRatioCounts: true, out double fromRatio))
        {
            borderBoxWidth = fromRatio;
        }
        else
        {
            // Its borders and padding are in that. Added again, they made an item with a 1px border around
            // 48px of content 52px wide.
            child.GetMinMaxWidth(out _, out borderBoxWidth);

            if (double.IsNaN(borderBoxWidth))
                borderBoxWidth = 0;
        }

        return Math.Max(0, borderBoxWidth);
    }

    /// <summary>
    /// CSS Flexbox §4.5 <em>specified size suggestion</em>: the item's own <c>width</c> as a
    /// border-box length when that width is definite, which is what caps the content-based
    /// minimum. An <c>auto</c> width, an intrinsic keyword or an absent one has no suggestion —
    /// the minimum is then the content size suggestion alone.
    /// </summary>
    private static bool TryGetSpecifiedSizeSuggestion(
        CssBox child, double containerContentWidth, out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (child.Width == CssConstants.Auto
            || string.IsNullOrEmpty(child.Width)
            || IsIntrinsicWidthKeyword(child.Width))
        {
            return false;
        }

        borderBoxWidth = child.ResolveSpecifiedWidthToBorderBox(
            ParseFlexLengthOrZero(child, child.Width, containerContentWidth));
        return true;
    }

    /// <summary>
    /// The cross-axis <em>content</em> height a row flex item is known to have before its main size
    /// is resolved, after <c>min-height</c>/<c>max-height</c>: its own <c>height</c>, or the height
    /// it stretches to in a container whose cross size is definite, or — for a replaced item — its
    /// natural height. <see langword="null"/> when it has none of those, which is when there is
    /// nothing for CSS Flexbox §4.5 to transfer through the aspect ratio.
    /// </summary>
    /// <remarks>
    /// The cross <em>constraints</em> are the reason the natural height is a source here at all. An
    /// <c>&lt;img&gt;</c> with <c>max-height</c> and an auto height has no stated cross size, but
    /// the height it will use is still bounded — and css-flexbox/flex-minimum-width-flex-items-010
    /// and -012 are exactly that shape, asserting that the implied minimum main size follows the
    /// clamped cross size through the ratio rather than the bitmap's own width.
    /// </remarks>
    private double? ResolveFlexItemDefiniteCrossContentHeight(
        CssBox child, double? containerDefiniteContentHeight)
    {
        double blockEdges = child.ActualBorderTopWidth + child.ActualBorderBottomWidth
                          + child.ActualPaddingTop + child.ActualPaddingBottom;

        double? crossContentHeight = null;

        if (!string.IsNullOrEmpty(child.Height) && child.Height != CssConstants.Auto)
        {
            double specified = ParseFlexLengthOrZero(
                child, child.Height, containerDefiniteContentHeight ?? 0);
            crossContentHeight = child.ResolveSpecifiedHeightToBorderBox(specified) - blockEdges;
        }
        else if (containerDefiniteContentHeight is { } lineCross
                 && ResolveFlexItemAlignment(child) == "stretch"
                 && !child.IsSpecifiedMarginTopAuto
                 && !child.IsSpecifiedMarginBottomAuto)
        {
            // §9.4 step 11: an item with an auto cross size, no auto cross margin and `stretch`
            // alignment is sized to the line — and a single line's cross size is the container's
            // own definite content height.
            crossContentHeight = lineCross
                - child.ActualMarginTop - child.ActualMarginBottom
                - blockEdges;
        }
        else if (child.TryGetNaturalReplacedSize(out SizeF natural) && natural.Height > 0)
        {
            crossContentHeight = natural.Height;
        }

        if (crossContentHeight is not { } cross)
            return null;

        cross = child.ToContentBoxBounds(child.ResolveBlockSizeBounds(), blockEdges).Clamp(cross);
        return cross > 0 ? cross : null;
    }

    /// <summary>
    /// CSS Flexbox §4.5 <em>transferred size suggestion</em>: for an item with a preferred aspect
    /// ratio and a definite cross size, the main size that cross size converts to through the ratio.
    /// It is what bounds the content size suggestion, so a replaced item stretched to a short flex
    /// line is allowed to shrink to the width that ratio asks for rather than to its bitmap's.
    /// </summary>
    /// <param name="authorRatioCounts">
    /// Whether an author <c>aspect-ratio</c> on a non-replaced box counts. It does for the flex base
    /// size (§9.2 step 3.B reads "a preferred aspect ratio", which CSS Sizing 4 §4 gives any box),
    /// and it does not for the automatic minimum: §4.5's transferred size suggestion is stated for
    /// an item with an <em>intrinsic</em> ratio, and css-sizing/aspect-ratio/flex-aspect-ratio-002
    /// says so in as many words — "no transferred size suggestion since the flex item is
    /// non-replaced" — with its <c>aspect-ratio: 1/2</c> item taking the 100px its content asks for
    /// rather than the 50px the ratio would transfer.
    /// </param>
    private static bool TryGetTransferredSizeSuggestion(
        CssBox child, double? definiteCrossContentHeight, bool authorRatioCounts, out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (definiteCrossContentHeight is not { } crossContentHeight || crossContentHeight <= 0)
            return false;

        bool hasNatural = child.TryGetNaturalReplacedSize(out SizeF natural) && natural.Height > 0;
        if (!hasNatural && !authorRatioCounts)
            return false;

        double ratio = hasNatural ? natural.Width / natural.Height : 0;
        if (TryParseAspectRatio(child.AspectRatio, out double preferred) && preferred > 0)
            ratio = preferred;

        if (ratio <= 0)
            return false;

        borderBoxWidth = child.ResolveSpecifiedWidthToBorderBox(crossContentHeight * ratio);
        return borderBoxWidth > 0;
    }

    private static double ParseFlexLengthOrZero(CssBox box, string value, double percentBase)
    {
        try
        {
            return box.ParseLengthWithLineHeight(value, percentBase);
        }
        catch
        {
            return 0;
        }
    }

    private static double ClampFlexItemBorderBoxWidth(
        CssBox child,
        double borderBoxWidth,
        double containerContentWidth,
        double? definiteCrossContentHeight)
    {
        // The definite maximum, which caps the automatic minimum below too. An intrinsic keyword
        // does not count: it is no length, and parsing one as 0 would cap the minimum at nothing.
        double? definiteMaxBorderBoxWidth = null;

        if (!string.IsNullOrEmpty(child.MaxWidth) && !child.MaxWidth.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            double length = ParseFlexLengthOrZero(child, child.MaxWidth, containerContentWidth);
            double maxWidth = child.ResolveSpecifiedWidthToBorderBox(length);

            if (borderBoxWidth > maxWidth)
                borderBoxWidth = maxWidth;

            if (!IsIntrinsicSizingWidthKeyword(child.MaxWidth))
                definiteMaxBorderBoxWidth = maxWidth;
        }

        bool useAutomaticMinWidth = !child.IsMinWidthSpecified || child.MinWidth.Equals("auto", StringComparison.OrdinalIgnoreCase);

        if (useAutomaticMinWidth)
        {
            // CSS Flexbox §4.5: an item that scrolls has an automatic minimum of zero. A pane with
            // `flex: 1; overflow: auto` was as wide as the widest thing in it.
            if (!IsVisibleOverflow(child.Overflow))
                return Math.Max(0, borderBoxWidth);

            // CSS Flexbox §4.5 automatic minimum size. The content-based minimum is the *content
            // size suggestion* — the item's min-content size — and, when the item has a definite
            // specified main size, no larger than that *specified size suggestion* either.
            //
            // GetMinMaxWidth folds the box's own `width` into what it reports, so it answered the
            // specified width rather than the content's: a `width: 300px` item declared a 300px
            // floor, and `flex-shrink` — which defaults to 1 — could not move it at all. A 300px
            // item in a 100px container simply overflowed, and every flex layout that relies on
            // shrinking an explicitly-sized item was wrong by the amount it should have shrunk.
            // GetContentMinMaxWidth is the same measurement with the box's own width suppressed,
            // which is the suggestion §4.5 actually asks for. `min-width: 0` was the workaround
            // that worked, because it takes the branch below instead of this one.
            child.GetContentMinMaxWidth(out double contentSuggestion, out _);

            // §4.5 *content size suggestion*: the item's min-content main size. For a replaced item
            // that is its NATURAL inline size — the bitmap's width — not the width the author
            // declared. The measurement above reports the width the box was laid out at even with
            // the box's own width suppressed (its whole purpose), because a replaced box's single
            // word carries the used size; so an <img style="width:999px"> claimed a 999px
            // min-content size and pinned the item there however much its container asked it to
            // shrink. Only the flex minimum reads it this way — grid track sizing asks the same
            // method a different question — so the correction lives here.
            if (child.TryGetNaturalReplacedSize(out SizeF naturalItem) && naturalItem.Width > 0)
            {
                contentSuggestion = naturalItem.Width
                    + child.ActualBorderLeftWidth + child.ActualBorderRightWidth
                    + child.ActualPaddingLeft + child.ActualPaddingRight;
            }

            // §4.5 *transferred size suggestion*: when the item has a preferred aspect ratio and a
            // definite cross size, that cross size converted through the ratio bounds the content
            // size suggestion. An <img> stretched to a 50px-tall flex line has a min-content width
            // of 50 × 300/150 = 100px, not the 300px its bitmap is wide — which is what
            // css-flexbox/flex-minimum-width-flex-items-013 measures, and what decides whether an
            // image in a fixed-height flex row shrinks to its line or overflows it.
            if (TryGetTransferredSizeSuggestion(
                    child, definiteCrossContentHeight, authorRatioCounts: false, out double transferred)
                && transferred < contentSuggestion)
            {
                contentSuggestion = transferred;
            }

            // Each of these suggestions is the width of the border box.
            double minBorderBoxWidth = contentSuggestion;

            if (TryGetSpecifiedSizeSuggestion(child, containerContentWidth, out double specified)
                && specified < minBorderBoxWidth)
            {
                minBorderBoxWidth = specified;
            }

            if (!double.IsNaN(minBorderBoxWidth) && minBorderBoxWidth > 0)
            {
                // §4.5 again: the content-based minimum is further clamped by the maximum main
                // size when that is definite. Applied after the maximum, the minimum overrode it:
                // content wider than an item's `max-width` widened the item instead of overflowing
                // it, and an `<img>` with `max-width: 100%` in a narrower row kept its bitmap's
                // width.
                if (definiteMaxBorderBoxWidth is { } cap && minBorderBoxWidth > cap)
                    minBorderBoxWidth = cap;

                if (borderBoxWidth < minBorderBoxWidth)
                    borderBoxWidth = minBorderBoxWidth;
            }
        }
        else if (TryResolveIntrinsicMinWidth(child, containerContentWidth, out double intrinsicMinWidth))
        {
            if (borderBoxWidth < intrinsicMinWidth)
                borderBoxWidth = intrinsicMinWidth;
        }
        else if (!string.IsNullOrEmpty(child.MinWidth) && !child.MinWidth.Equals("0", StringComparison.OrdinalIgnoreCase))
        {
            double length = ParseFlexLengthOrZero(child, child.MinWidth, containerContentWidth);
            double minWidth = child.ResolveSpecifiedWidthToBorderBox(length);

            if (borderBoxWidth < minWidth)
                borderBoxWidth = minWidth;
        }

        return Math.Max(0, borderBoxWidth);
    }

    /// <summary>
    /// CSS Sizing 3 §5: resolves a <c>min-width</c> written as an intrinsic keyword —
    /// <c>min-content</c>, <c>max-content</c> or <c>fit-content</c>, including the
    /// <c>-webkit-</c>/<c>-moz-</c> spellings a component library still ships — to a used
    /// border-box length for the flex item's minimum.
    /// </summary>
    /// <remarks>
    /// Such a value is not a length, so the length parse below it returned 0 and the item was left
    /// with no minimum at all — the opposite of what the one spelling that exists to stop an item
    /// collapsing under its own content asks for. <c>min-width: fit-content</c> paired with
    /// <c>overflow: hidden</c> is how a chip or pill that must not clip its own label is written,
    /// and duckduckgo.com's search/Ask-AI mode chips are declared exactly that way (a later rule
    /// in their cascade then pins the width to a variable, so this is not what clips them; the
    /// same declaration on its own shrank to nothing and clipped in Broiler where it does not in
    /// Chromium).
    /// </remarks>
    private static bool TryResolveIntrinsicMinWidth(CssBox child, double containerContentWidth, out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        var minWidth = child.MinWidth?.Trim();
        if (string.IsNullOrEmpty(minWidth))
            return false;

        bool isMinContent = minWidth.Equals("min-content", StringComparison.OrdinalIgnoreCase);
        bool isMaxContent = minWidth.Equals("max-content", StringComparison.OrdinalIgnoreCase);
        bool isFitContent = minWidth.Equals("fit-content", StringComparison.OrdinalIgnoreCase)
            || minWidth.Equals("-webkit-fit-content", StringComparison.OrdinalIgnoreCase)
            || minWidth.Equals("-moz-fit-content", StringComparison.OrdinalIgnoreCase);

        if (!isMinContent && !isMaxContent && !isFitContent)
            return false;

        child.GetMinMaxWidth(out double minContent, out double maxContent);

        if (double.IsNaN(minContent) || minContent < 0)
            minContent = 0;
        if (double.IsNaN(maxContent) || maxContent < minContent)
            maxContent = minContent;

        // fit-content(available) = min(max-content, max(min-content, available)), CSS Sizing 3 §5.1.
        // Both are widths of the border box already.
        borderBoxWidth = isMinContent
            ? minContent
            : isMaxContent
                ? maxContent
                : Math.Min(maxContent, Math.Max(minContent, containerContentWidth));
        return true;
    }

    /// <summary>
    /// CSS Flexbox §9.7 over one row flex line: grows or shrinks its items from their flex base
    /// sizes into the container's content width, in proportion to their flex factors, with each
    /// held within its own minimum and maximum width.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Free space is handed out from each item's flex base size, before its min and max widths
    /// clamp it. The clamped size, the hypothetical main size, decides only whether the line grows
    /// or shrinks. An item the clamp alone has already carried the way the line flexes is frozen
    /// at its hypothetical main size from the start (§9.7 step 3): one a growing line's item is
    /// held down to by its maximum, or a shrinking line's item is held up to by its minimum.
    /// Starting every item from its hypothetical main size instead made two <c>flex: 1</c> items
    /// in a 300px row, one holding a 120px box, 206 and 94px wide: the first grew from its 120px
    /// minimum rather than from 0, where browsers make both 150.
    /// </para>
    /// <para>
    /// Holding an item within its limits is why this is a loop. When the distribution takes an
    /// item below its minimum or past its maximum, the item is clamped to that limit (§9.7 step 4),
    /// and the width it could not give or take is left over. So after each pass some items are
    /// frozen at their clamped widths: those held at a minimum if clamping added width overall,
    /// those held at a maximum if it removed width, and all of them if it did neither. The pass
    /// then repeats for the unfrozen items, with the free space measured from the frozen ones'
    /// clamped widths. Every pass but the last freezes at least one item, so there are never more
    /// passes than items.
    /// </para>
    /// <para>
    /// This used to stop after the first pass, so the width a clamped item left over was never
    /// passed on. A 24px row holding items 8, 20 and 32px wide at max-content, and 8px each at
    /// min-content, gave them 3.2, 8 and 12.8px, held the first at its 8px minimum, and overflowed
    /// by 4.8px; browsers hold the first two at 8px and shrink the third to the 8px left. Growing
    /// was the same: three <c>flex-grow: 1</c> items in a 200px row, the middle one capped at 30px,
    /// left 36.7px of the row empty instead of giving it to the other two.
    /// </para>
    /// <para>
    /// Clamping applies whichever way the line flexes: when only shrinking clamped, <c>flex: 1</c>
    /// grew an item straight past its own <c>max-width</c>, and a <c>max-width: 10px</c> item in a
    /// 40px row came out 40px wide (css-flexbox/image-as-flexitem-size-005).
    /// </para>
    /// </remarks>
    private static void ResolveFlexLineWidths(FlexLineLayout line, double contentWidth, double columnGap)
    {
        int itemCount = line.Items.Count;

        if (itemCount == 0)
            return;

        double available = contentWidth - Math.Max(0, itemCount - 1) * columnGap;
        double freeSpace = available - line.HypotheticalOuterWidth;

        if (Math.Abs(freeSpace) <= 0.5)
            return;

        bool growing = freeSpace > 0;

        // §9.7 step 3: an item keeps its hypothetical main size, the target it starts with, when it
        // has no share to take (its flex factor is zero or, when shrinking, its flex base size is),
        // or when its min or max width has already clamped it the way the line flexes.
        var frozen = new bool[itemCount];
        var violations = new double[itemCount];

        for (int i = 0; i < itemCount; i++)
        {
            var item = line.Items[i];

            frozen[i] = FlexWeight(item, growing) <= 0
                || (growing
                    ? item.FlexBaseOuterWidth > item.HypotheticalOuterWidth + 0.01
                    : item.FlexBaseOuterWidth < item.HypotheticalOuterWidth - 0.01);
        }

        double initialFreeSpace = 0;

        for (int pass = 0; pass < itemCount; pass++)
        {
            double remaining = available;
            double weightTotal = 0;
            double factorTotal = 0;

            for (int i = 0; i < itemCount; i++)
            {
                var item = line.Items[i];
                remaining -= frozen[i] ? item.TargetOuterWidth : item.FlexBaseOuterWidth;

                if (!frozen[i])
                {
                    weightTotal += FlexWeight(item, growing);
                    factorTotal += growing ? item.Grow : item.Shrink;
                }
            }

            if (weightTotal <= 0)
                return;

            if (pass == 0)
                initialFreeSpace = remaining;

            remaining = LimitFreeSpaceByFlexFactors(remaining, initialFreeSpace, factorTotal);

            double totalViolation = 0;

            for (int i = 0; i < itemCount; i++)
            {
                if (frozen[i])
                    continue;

                var item = line.Items[i];
                double share = FlexWeight(item, growing) / weightTotal;
                double target = item.FlexBaseOuterWidth + remaining * share;
                double marginWidth = item.Box.ActualMarginLeft + item.Box.ActualMarginRight;
                double unclamped = target - marginWidth;
                double clamped = ClampFlexItemBorderBoxWidth(
                    item.Box,
                    Math.Max(0, unclamped),
                    contentWidth,
                    item.DefiniteCrossContentHeight);

                item.TargetOuterWidth = clamped + marginWidth;
                violations[i] = clamped - unclamped;
                totalViolation += violations[i];
            }

            if (Math.Abs(totalViolation) < 0.01)
                return;

            for (int i = 0; i < itemCount; i++)
            {
                if (!frozen[i] && (totalViolation > 0 ? violations[i] > 0 : violations[i] < 0))
                    frozen[i] = true;
            }
        }
    }

    /// <summary>
    /// An item's share of its line's free space, relative to the other items' (CSS Flexbox §9.7):
    /// its <c>flex-grow</c> when the line grows, and when it shrinks its <c>flex-shrink</c> scaled
    /// by its inner flex base size, so a large item gives up more of an overflow than a small one
    /// with the same factor.
    /// </summary>
    /// <remarks>
    /// The inner size, the content box, and not the outer one: an item's margins, borders and
    /// padding do not make it give up more. Two 100px items overflowing a row by 100px give up 50px
    /// each, and one with a 50px margin gave up 60px of it.
    /// </remarks>
    private static double FlexWeight(FlexItemLayout item, bool growing) =>
        growing ? item.Grow : item.Shrink * Math.Max(0, item.FlexBaseInnerWidth);

    /// <summary>
    /// The column flex passes that follow line layout, which stacks a <c>column</c> container's
    /// items one per line: breaking them into flex lines, aligning them across the inline axis,
    /// and flexing them along the block axis.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Flexbox §9.3/§9.5: a wrapping or reversed column flex container needs its items broken
    /// into lines and packed from the main-start, neither of which a post-pass over the single
    /// block-flow stack can express. <see cref="PerformFlexColumnLineLayout"/> takes the placement
    /// over when it applies; the one case it declines — a single line in ordinary <c>column</c>
    /// order — is what the two passes after it handle.
    /// </para>
    /// <para>
    /// A column container reaches line layout by two routes, and both finish here: a block-level
    /// one through <see cref="LayoutBlockChildren"/>, and an <c>inline-flex</c> one through
    /// <c>CssLayoutEngine.FlowInlineBlock</c>.
    /// </para>
    /// </remarks>
    internal void FinishFlexColumnLayout(ILayoutEnvironment g)
    {
        FlexBaselineItem = null;

        if (!PerformFlexColumnLineLayout(g))
        {
            bool stretchChangedHeights = StretchFlexColumnItems(g);
            ApplyFlexColumnMainAxisSizing(g, stretchChangedHeights);
            AlignFlexColumnItems();
        }
    }

    /// <summary>
    /// CSS Flexbox §9.7: distributes a <c>column</c> flex container's free space along its main
    /// (block) axis, growing its items into what is left over and shrinking them into what is not,
    /// and places its <c>row-gap</c> between each two items; and §9.5: aligns the items in what that
    /// leaves, by their <c>auto</c> margins and <c>justify-content</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A column container has no flex algorithm of its own here — its children stack through
    /// ordinary block flow — so until this ran, <c>flex-grow</c> did nothing at all in a column:
    /// a lone <c>flex-grow: 1</c> item in a 100px-tall container stayed at its content height.
    /// This is the resolve-flexible-lengths step over that stack, applied afterwards.
    /// </para>
    /// <para>
    /// It flexes only when the container's main size is <b>definite</b>, which per §9.2 means a
    /// specified <c>height</c> (then clamped by <c>min-height</c>/<c>max-height</c>) or a block
    /// size the box's own inset pair solves for — not a <c>min-height</c> alone. The distinction
    /// is exactly what css-flexbox/percentage-heights-003 pins: its <c>height: 0;
    /// min-height: 100%</c> containers flex their items to the clamped 100px, and its
    /// <c>min-height: 100%</c>-only containers, whose main size stays content-based, leave them at
    /// zero. Without one, an item is as tall as its content, or as a length it has for its
    /// <c>flex-basis</c> (<see cref="ResolveFlexColumnBases"/>).
    /// </para>
    /// <para>
    /// The row gap is placed either way. Block flow stacks the items touching, and the stack this
    /// pass rebuilds was the only place a gap went in, so a column that flexed nothing, and every
    /// column of <c>height: auto</c>, had none: three 16px items with a 10px row gap sat at 0, 16
    /// and 32 in a 48px container, where browsers put them at 0, 26 and 52 in a 68px one. A
    /// percentage gap resolves against the definite main size, and against zero without one.
    /// </para>
    /// <para>
    /// So are the items aligned, for which a <c>min-height</c> alone leaves room, too. The stack was
    /// rebuilt from the top with nothing but the gap: in a column 100px tall, or at least that,
    /// <c>justify-content: center</c> left two 10px items at 0 and 10, where browsers put them at 40
    /// and 50, and <c>margin-top: auto</c> left the second at 10, where they put it at 90.
    /// </para>
    /// <para>
    /// Each flexed item is laid out again at its target height rather than resized in place,
    /// because a percentage-height descendant resolves against the item's used height — the
    /// <c>span { height: 100% }</c> the same test measures — and poking <c>Size</c> alone would
    /// leave it reading the pre-flex one. So is one that the layouts before have left something in
    /// unfinished (<see cref="IsLaidOutAgainByItsColumn"/>). Single-line only: <c>column wrap</c> is
    /// <see cref="PerformFlexColumnLineLayout"/>'s.
    /// </para>
    /// <para>
    /// The stack is rebuilt, too, when <paramref name="itemHeightsChanged"/> says the cross-axis
    /// stretch changed an item's height (see <see cref="StretchFlexColumnItems"/>).
    /// Line layout stacked the items at the heights they had before it, and nothing moved the
    /// items after a taller one or grew the container around it, so they overlapped: an image a
    /// 320px column stretches is 0px tall while the column stacks it and 160px once stretched, and
    /// the two 10px items after it sat at its top in a 29px container, where browsers put them at
    /// 160 and 170 in a 180px one. A column with a definite height or a row gap was already
    /// rebuilt here, from the heights the stretch left, which is why only a column of
    /// <c>height: auto</c> without a gap showed it.
    /// </para>
    /// </remarks>
    private void ApplyFlexColumnMainAxisSizing(ILayoutEnvironment g, bool itemHeightsChanged = false)
    {
        if (!IsFlexContainer() || IsRowFlexContainer())
            return;

        // `column` names the *block* axis, so under a vertical writing mode the main axis is
        // horizontal — the opposite of every axis this pass reads, starting with the height it
        // takes for the container's main size. PerformFlexColumnLineLayout declines for the same
        // reason; growing on the wrong axis was merely inert here (a vertical container's items
        // rarely leave vertical free space to hand out), but shrinking on it is not, and
        // css-flexbox/flexbox-column-row-gap-002's `vertical-lr` container squashed all six of its
        // 28px items to fit a main size that is not its main size.
        if (IsVerticalWritingMode(WritingMode))
            return;

        double? mainSize = TryGetDefiniteMainAxisContentHeight();
        var items = CollectFlexColumnItems();

        if (items.Count == 0)
            return;

        double rowGap = ResolveFlexGap(RowGap, mainSize ?? 0);

        bool flexes = mainSize is { } definiteMainSize
            ? ResolveFlexColumnMainSizes(g, items, definiteMainSize, definiteMainSize, rowGap, out double[] targets)
            : ResolveFlexColumnBases(items, rowGap, out targets);

        double used = (items.Count - 1) * rowGap;

        for (int i = 0; i < items.Count; i++)
        {
            var child = items[i];

            bool missesItsHeight = flexes && MissesFlexedHeight(child, targets[i]);

            if (missesItsHeight || mainSize is not null && child.NeedsLayoutAtItsHeight)
                LayoutFlexItemAtTargetHeight(g, child, targets[i]);
            else if (child.HasUnfinishedContent)
                FinishFlexColumnItem(g, child);

            if (mainSize is null && !missesItsHeight && child.LaidOutAtItsHeight && IsAutoSize(child.HeightOnThePage))
                child.KeepContentHeight(child.Size.Width);

            used += GetFlexItemOuterHeight(child);
        }

        double freeSpace = ResolveFlexColumnFreeSpace(items, used, mainSize);

        // Nothing to place in a column as tall as its items: they are as block flow stacked them.
        if (mainSize is null && !flexes && !itemHeightsChanged && freeSpace == 0 && (rowGap <= 0 || items.Count < 2))
            return;

        // Even an item that did not flex: an earlier sibling that did has moved everything after it,
        // and so has every gap before it.
        var mainAxis = new FlexAxis(ClientTop, used + freeSpace, StartIsFar: false, Reversed: false);
        double[] tops = ResolveFlexColumnItemTops(items, freeSpace, rowGap, mainAxis);

        for (int i = 0; i < items.Count; i++)
            MoveFlexItemTo(items[i], items[i].Location.X - items[i].RelativePositionOffset().X, tops[i]);

        // As tall as the items and the gaps between them, not down to where the free space has put
        // the last: that space is the container's own height, which is settled after this. An item the
        // stretch changed the height of moves nothing when it is the last one, but the container still
        // has to grow around it, or, where its text takes fewer lines then, to close up behind it.
        ActualBottom = ClientTop + Math.Max(0, used) + ActualPaddingBottom + ActualBorderBottomWidth;
    }

    /// <summary>
    /// CSS Flexbox §9.5: how much longer this column is than a line of its items,
    /// <paramref name="used"/> long with the gaps between them, or shorter where that is negative.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Its length is its definite main size or, without one, what its items come to, within its
    /// <c>min-height</c> and <c>max-height</c>. A column with <c>min-height: 100px</c> and 20px of
    /// items has 80px to align them in, as one with <c>height: 100px</c> has.
    /// </para>
    /// <para>
    /// The items are not flexed into a <c>min-height</c> or a <c>max-height</c> alone (see
    /// <see cref="ApplyFlexColumnMainAxisSizing"/>), and what they would take of the space, or give
    /// up for want of it, is not there to align them in. Nor are they broken into lines at a
    /// <c>max-height</c>, on which they would not overflow the column. Where they would be, the items
    /// stay as block flow stacked them.
    /// </para>
    /// </remarks>
    private double ResolveFlexColumnFreeSpace(List<CssBox> items, double used, double? mainSize)
    {
        if (mainSize is { } definite)
            return definite - used;

        double freeSpace = ClampToContentHeightBounds(used) - used;
        bool wouldWrap = freeSpace < 0 && items.Count > 1 && FlexWrap is "wrap" or "wrap-reverse";

        return wouldWrap || items.Exists(child => WouldFlexAlongColumn(child, growing: freeSpace > 0)) ? 0 : freeSpace;
    }

    /// <summary>
    /// Whether a column's item would take free space along it, or shrink where there is too little. An
    /// item cannot shrink below its content (CSS Flexbox §4.5), which is as tall as it is unless it has
    /// a height or a minimum height of its own, or scrolls.
    /// </summary>
    private static bool WouldFlexAlongColumn(CssBox child, bool growing)
    {
        if (growing)
            return ParseFlexFactor(child.FlexGrow, 0) > 0;

        return ParseFlexFactor(child.FlexShrink, 1) > 0
            && (!HasAutomaticMinHeight(child) || !IsVisibleOverflow(child.Overflow) || !IsAutoSize(child.HeightOnThePage));
    }

    /// <summary>
    /// Whether an item's <c>min-height</c> is <c>auto</c>, the automatic minimum size of CSS Flexbox
    /// §4.5, which it computes to where none is declared.
    /// </summary>
    private static bool HasAutomaticMinHeight(CssBox child) =>
        !child.IsMinHeightSpecified || child.MinHeight.Equals("auto", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// CSS Flexbox §9.5: the top of each item's border box in a line down a column, whose
    /// <paramref name="mainAxis"/> has <paramref name="freeSpace"/> left beside the items and the gaps
    /// between them, or less than none where they overflow it.
    /// </summary>
    /// <remarks>
    /// Step 12: the items' <c>auto</c> top and bottom margins share the free space there is, and
    /// <c>justify-content</c> has none to hand out then. They counted as nothing: <c>margin-top: auto</c>
    /// on the last item of a column, the usual way to push it to the bottom, left it right below the one
    /// before.
    /// </remarks>
    private double[] ResolveFlexColumnItemTops(List<CssBox> items, double freeSpace, double rowGap, FlexAxis mainAxis)
    {
        int autoMargins = 0;
        double autoMargin = 0;

        foreach (var child in items)
            autoMargins += (child.IsSpecifiedMarginTopAuto ? 1 : 0) + (child.IsSpecifiedMarginBottomAuto ? 1 : 0);

        if (autoMargins > 0 && freeSpace > 0)
        {
            autoMargin = freeSpace / autoMargins;
            freeSpace = 0;
        }

        ResolveJustifyContent(items.Count, freeSpace, rowGap, mainAxis, out double itemOffset, out double itemGap);
        var tops = new double[items.Count];

        for (int i = 0; i < items.Count; i++)
        {
            var child = items[i];
            double autoTop = child.IsSpecifiedMarginTopAuto ? autoMargin : 0;
            double autoBottom = child.IsSpecifiedMarginBottomAuto ? autoMargin : 0;
            double outerHeight = autoTop + GetFlexItemOuterHeight(child) + autoBottom;

            tops[i] = mainAxis.NearEdge(itemOffset, outerHeight) + autoTop + child.ActualMarginTop;
            itemOffset += outerHeight + itemGap;
        }

        return tops;
    }

    /// <summary>
    /// CSS Flexbox §9.2, §9.4 and §9.7 over one column flex line: each item's flex base size in
    /// the block axis, clamped to its hypothetical main size, and the target outer height that
    /// growing or shrinking into <paramref name="mainSize"/> then gives it.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> when no item's target differs from the height block flow already
    /// gave it and no item has moved or changed height since, so the caller can leave the stack
    /// exactly as it stands.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The base size is read from <c>flex-basis</c> (or, when that is <c>auto</c>, from the item's
    /// own <c>height</c>) rather than from the height block flow gave it. Those coincide for an
    /// item sized by its content, which is why the growth-only pass this replaces got away with
    /// measuring: they part company the moment <c>flex-basis</c> names a block size of its own,
    /// which block flow does not implement and so had simply ignored — WPT
    /// css-flexbox/percentage-heights-002's <c>flex-basis: 100%</c> pane sat at the height of the
    /// one line of text in it.
    /// </para>
    /// <para>
    /// Shrinking is the half of §9.7 that was left out here until now, on the grounds that §4.5's
    /// automatic minimum size did not exist in this axis to floor it with. It does now
    /// (<see cref="ClampFlexColumnItemBorderBoxHeight"/>), so an item that overflows its container
    /// shrinks the way <c>flex-shrink: 1</c> — the initial value, and therefore what nearly every
    /// column flex item on the web has — asks it to, and no further than its own content.
    /// </para>
    /// <para>
    /// That clamp is applied to the base size, giving §9.4 step 3's hypothetical main size, and
    /// again to each distributed target (§9.7 step 4). The hypothetical main sizes decide whether
    /// the line grows or shrinks, but the free space is handed out from the flex base sizes, before
    /// the clamp; an item the clamp alone has already carried the way the line flexes is frozen at
    /// its hypothetical main size from the start (§9.7 step 3). Starting from the hypothetical
    /// sizes gave two <c>flex: 1</c> items in a 300px column, the first with
    /// <c>min-height: 100px</c>, 192 and 108px, where browsers make both 150. Both clamps are
    /// load-bearing: an item that takes no share at all still has a minimum and a maximum.
    /// <c>flex-basis: 0</c> with a 100px child in a 10px container
    /// (<c>flex-minimum-height-flex-items-011</c>) is floored at its content either way, and
    /// <c>max-height: min-content</c> over a <c>flex-basis: 200px</c>
    /// (<c>flex-item-max-height-min-content</c>) is capped at it.
    /// </para>
    /// <para>
    /// The second clamp is why distributing is a loop. When it holds an item at a limit, the
    /// height the item could not give or take is left over. So after each pass some items are
    /// frozen at their clamped heights: those held at a minimum if clamping added height overall,
    /// those held at a maximum if it removed height, and all of them if it did neither. The pass
    /// then repeats for the unfrozen items, with the free space measured from the frozen ones'
    /// clamped heights. Every pass but the last freezes at least one item, and each item's content
    /// size is measured once however many passes read it, so the extra passes lay nothing out.
    /// This used to stop after the first pass: a 150px column of three 100px items, the first
    /// with <c>min-height: 90px</c>, gave them 90, 50 and 50px and overflowed by 40px, where
    /// browsers give 90, 30 and 30.
    /// </para>
    /// </remarks>
    /// <param name="mainSize">The height the items share.</param>
    /// <param name="percentageBase">The container's height, which percentages refer to, or null where it
    /// has none of its own and <paramref name="mainSize"/> is only what the items come to.</param>
    private bool ResolveFlexColumnMainSizes(
        ILayoutEnvironment g, List<CssBox> items, double mainSize, double? percentageBase, double rowGap,
        out double[] targets)
    {
        int count = items.Count;
        targets = new double[count];

        // Where block flow left each item. Reading an item's content size below lays it out again
        // at that size, and block flow then restacks the items after it.
        var laidOutTops = new double[count];
        var laidOutHeights = new double[count];

        for (int i = 0; i < count; i++)
        {
            laidOutTops[i] = items[i].Location.Y;
            laidOutHeights[i] = GetFlexItemOuterHeight(items[i]);
        }

        // The §4.5 content size suggestion, memoized: reading it re-lays an item out, and each is
        // read by every clamp below.
        var contentHeights = new double?[count];
        var flexBases = new double[count];
        var hypothetical = new double[count];
        double usedOuterHeight = 0;

        for (int i = 0; i < count; i++)
        {
            flexBases[i] = ResolveFlexItemBaseOuterHeight(g, items[i], percentageBase, ref contentHeights[i]);
            hypothetical[i] = ClampFlexColumnItemOuterHeight(
                g, items[i], flexBases[i], percentageBase, ref contentHeights[i]);

            targets[i] = hypothetical[i];
            usedOuterHeight += hypothetical[i];
        }

        double available = mainSize - Math.Max(0, count - 1) * rowGap;
        double freeSpace = available - usedOuterHeight;

        // A container without a height of its own grows with its items, and makes none of them shorter.
        if (percentageBase is null && freeSpace < 0)
            freeSpace = 0;

        if (Math.Abs(freeSpace) > 0.5)
        {
            bool growing = freeSpace > 0;
            var weights = new double[count];
            var frozen = new bool[count];
            var violations = new double[count];

            for (int i = 0; i < count; i++)
            {
                // §9.7: the shrink factor is scaled by the inner flex base size, so a large item
                // gives up more of the overflow than a small one with the same `flex-shrink`. The
                // flex base size here is an outer height, and the item's margins, borders and
                // padding do not make it give up more, as they do not in a row (FlexWeight).
                weights[i] = growing
                    ? ParseFlexFactor(items[i].FlexGrow, 0)
                    : ParseFlexFactor(items[i].FlexShrink, 1) * Math.Max(0, flexBases[i]
                        - items[i].ActualMarginTop - items[i].ActualMarginBottom
                        - items[i].ActualBorderTopWidth - items[i].ActualBorderBottomWidth
                        - items[i].ActualPaddingTop - items[i].ActualPaddingBottom);

                // §9.7 step 3: an item keeps its hypothetical main size when it has no share to
                // take, or when its min or max height has already clamped it the way the line
                // flexes.
                frozen[i] = weights[i] <= 0
                    || (growing
                        ? flexBases[i] > hypothetical[i] + 0.01
                        : flexBases[i] < hypothetical[i] - 0.01);
            }

            double initialFreeSpace = 0;

            for (int pass = 0; pass < count; pass++)
            {
                double remaining = available;
                double weightTotal = 0;
                double factorTotal = 0;

                for (int i = 0; i < count; i++)
                {
                    remaining -= frozen[i] ? targets[i] : flexBases[i];

                    if (!frozen[i])
                    {
                        weightTotal += weights[i];
                        factorTotal += growing
                            ? ParseFlexFactor(items[i].FlexGrow, 0)
                            : ParseFlexFactor(items[i].FlexShrink, 1);
                    }
                }

                if (weightTotal <= 0)
                    break;

                if (pass == 0)
                    initialFreeSpace = remaining;

                remaining = LimitFreeSpaceByFlexFactors(remaining, initialFreeSpace, factorTotal);

                double totalViolation = 0;

                for (int i = 0; i < count; i++)
                {
                    if (frozen[i])
                        continue;

                    double target = flexBases[i] + remaining * (weights[i] / weightTotal);

                    targets[i] = ClampFlexColumnItemOuterHeight(
                        g, items[i], target, percentageBase, ref contentHeights[i]);
                    violations[i] = targets[i] - target;
                    totalViolation += violations[i];
                }

                if (Math.Abs(totalViolation) < 0.01)
                    break;

                for (int i = 0; i < count; i++)
                {
                    // More than what rounding leaves of an item's margins, taken off and added again: it
                    // froze an item with a margin before it had given up its share.
                    if (!frozen[i] && (totalViolation > 0 ? violations[i] > 1e-6 : violations[i] < -1e-6))
                        frozen[i] = true;
                }
            }
        }

        // A measured item's target can equal the content height it was measured at, which is
        // where an item held at its automatic minimum ends. It is still laid out without a height
        // then, and so is what is in it: a column with `height: 100px; max-height: 10px`, measured
        // at 10px, held a 100px item it had not flexed.
        for (int i = 0; i < count; i++)
        {
            if (!MissesFlexedHeight(items[i], targets[i])
                && !HasContentLaidOutInItsHeight(items[i], targets[i], percentageBase, measured: contentHeights[i] is not null))
            {
                LayoutFlexItemAtTargetHeight(g, items[i], targets[i]);
            }
        }

        // The stack has changed, too: it is block flow's restack after the measurement, without the
        // gaps between the items.
        for (int i = 0; i < count; i++)
        {
            double height = GetFlexItemOuterHeight(items[i]);

            if (MissesFlexedHeight(items[i], targets[i])
                || Math.Abs(height - laidOutHeights[i]) > 0.5
                || Math.Abs(items[i].Location.Y - laidOutTops[i]) > 0.1)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The outer heights of the items of a column flex container that has no height of its own, and is as tall
    /// as they come to: that of an item with a length for its <c>flex-basis</c> is that length, held to its
    /// limits, where its content does not make it taller, and those of the others are what they are.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Such a <c>flex-basis</c> did nothing: a card with a <c>flex: 0 0 200px</c> picture above 20px of text was
    /// 20px tall, where browsers make it 220px. A grid lays the card out again where its row is taller, as tall
    /// as that, and with a height the item had its 200px, which then ran out of the card over the next row.
    /// </para>
    /// <para>
    /// A <c>flex-basis</c> shorter than the content still does nothing here. Browsers let it make the item
    /// shorter where that has a <c>min-height: 0</c> or scrolls, and then flex it into the <c>min-height</c> of
    /// the container, which no pass here does: with <c>flex: 1 1 0</c> the item would vanish. Nor does a taller
    /// one where the container would outgrow its <c>max-height</c>, which browsers shrink the items into.
    /// </para>
    /// </remarks>
    /// <returns>Whether any item gets another height than it has.</returns>
    private bool ResolveFlexColumnBases(List<CssBox> items, double rowGap, out double[] targets)
    {
        targets = new double[items.Count];
        double contentHeight = (items.Count - 1) * rowGap;
        bool changes = false;

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            targets[i] = GetFlexItemOuterHeight(item);

            if (item.UsedFlexBasis(isWidth: false) is { } basis && IsGiven(basis))
            {
                double height = item.ActualMarginTop + item.ActualMarginBottom + Math.Min(
                    item.ResolveSpecifiedHeightToBorderBox(ParseFlexLengthOrZero(item, basis, 0)),
                    BorderBoxHeightLimits(item).Most);

                if (height > targets[i] + 0.5)
                    (targets[i], changes) = (height, true);
            }

            contentHeight += targets[i];
        }

        return changes && ClampToContentHeightBounds(contentHeight) >= contentHeight - 0.5;
    }

    /// <summary>
    /// Whether what is in an item with a height of its own, which is as tall as the column makes it, was
    /// laid out in that height. An item without one is as tall as its content.
    /// </summary>
    /// <remarks>
    /// It was not where the item was laid out without its height, to measure its content; where a
    /// <c>min-height</c> or a <c>max-height</c> has changed the height, against which a percentage in the
    /// content resolves; nor where the last layout says so (<see cref="LaidOutAtItsHeight"/>).
    /// </remarks>
    private static bool HasContentLaidOutInItsHeight(
        CssBox child, double targetOuterHeight, double? percentageBase, bool measured)
    {
        if (!TryGetSpecifiedBlockSizeSuggestion(child, percentageBase, out double specified))
            return true;

        double margins = child.ActualMarginTop + child.ActualMarginBottom;

        return !measured
            && child.LaidOutAtItsHeight
            && Math.Abs(targetOuterHeight - margins - specified) <= 0.1;
    }

    /// <summary>
    /// Whether a column's item is not as tall yet as it is flexed to be. Half a pixel off, which was let
    /// pass, adds up over the items: of six 16px lines of text that share the 3px left in 99, the last
    /// stood 2.5px too high.
    /// </summary>
    private static bool MissesFlexedHeight(CssBox child, double targetOuterHeight) =>
        Math.Abs(targetOuterHeight - GetFlexItemOuterHeight(child)) > 0.1;

    /// <summary>
    /// <see cref="ClampFlexColumnItemBorderBoxHeight"/> over an <em>outer</em> height, since that
    /// is the currency §9.7 distributes free space in.
    /// </summary>
    private static double ClampFlexColumnItemOuterHeight(
        ILayoutEnvironment g, CssBox child, double outerHeight, double? percentageBase,
        ref double? contentHeight)
    {
        double marginHeight = child.ActualMarginTop + child.ActualMarginBottom;
        double borderBoxHeight = ClampFlexColumnItemBorderBoxHeight(
            g, child, Math.Max(0, outerHeight - marginHeight), percentageBase, ref contentHeight);

        // It is never less tall than its padding and borders.
        double edges = child.ActualPaddingTop + child.ActualPaddingBottom
            + child.ActualBorderTopWidth + child.ActualBorderBottomWidth;

        return Math.Max(borderBoxHeight, edges) + marginHeight;
    }

    /// <summary>
    /// CSS Flexbox §9.2 step 3 in the block axis: an item's flex base size, as an outer height.
    /// <c>flex-basis</c> when it names a length, the item's own definite <c>height</c> when it does
    /// not, and the block size its content produced when neither does.
    /// </summary>
    /// <remarks>
    /// A percentage of a container whose height comes from its items is <c>content</c> (CSS Flexbox
    /// §7.2.3). In a <c>column-reverse</c> it was taken of what the items came to: with
    /// <c>flex: 0 0 100%</c>, as the full-width columns of a grid framework have it, each of two
    /// items was as tall as both.
    /// </remarks>
    private static double ResolveFlexItemBaseOuterHeight(
        ILayoutEnvironment g, CssBox child, double? percentageBase, ref double? contentHeight)
    {
        double marginHeight = child.ActualMarginTop + child.ActualMarginBottom;
        double borderBoxHeight;
        string? basis = child.UsedFlexBasis(isWidth: false);

        if (IsPercentageOfNothing(basis, percentageBase))
        {
            contentHeight ??= MeasureFlexColumnItemContentBorderBoxHeight(g, child);
            return contentHeight.Value + marginHeight;
        }

        if (HasLengthAsFlexBasis(child))
        {
            borderBoxHeight = child.ResolveSpecifiedHeightToBorderBox(
                ParseFlexLengthOrZero(child, basis!, percentageBase ?? 0));
        }
        else if (TryGetSpecifiedBlockSizeSuggestion(child, percentageBase, out double specified))
        {
            borderBoxHeight = specified;
        }
        else
        {
            // The height block flow settled on, which for an auto-height item *is* its content
            // size — the third branch of §9.2 step 3, already measured.
            return GetFlexItemOuterHeight(child);
        }

        return Math.Max(0, borderBoxHeight) + marginHeight;
    }

    /// <summary>
    /// Whether <paramref name="size"/> is a percentage, or a function of one, of a height the container
    /// does not have.
    /// </summary>
    private static bool IsPercentageOfNothing(string? size, double? percentageBase) =>
        percentageBase is null && size is not null && size.Contains('%');

    /// <summary>
    /// CSS Flexbox §4.5 and §9.7 step 4 in the block axis: clamps an item's target border-box
    /// height by its <c>min-height</c>/<c>max-height</c>, treating an undeclared
    /// <c>min-height</c> as the <c>auto</c> it computes to on a flex item — the automatic minimum
    /// size, which is the item's own content block size, and no larger than a definite
    /// <c>height</c> it declares.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is the floor that makes column shrinking safe to turn on: without it a container
    /// smaller than its content squashes every item towards nothing, because <c>flex-shrink</c>
    /// defaults to <c>1</c>. The row axis has had the same clamp for as long as it has shrunk
    /// (<see cref="ClampFlexItemBorderBoxWidth"/>); this is its block-axis twin, and reads the
    /// content size the same way — by measuring the item with its own size declaration suppressed,
    /// so a <c>height: 300px</c> item does not declare a 300px floor and become unshrinkable.
    /// </para>
    /// <para>
    /// One thing it adds that the row clamp does not: §4.5 gives an automatic minimum size only to
    /// an item whose main-axis <c>overflow</c> is <c>visible</c>. A scroll container states that
    /// its content may be scrolled rather than that its box must fit it, and
    /// <c>flex: 1; overflow: auto</c> is how the scrolling pane of nearly every column layout on
    /// the web is written — flooring it at its content is what makes such a pane push its own
    /// container open instead of scrolling.
    /// </para>
    /// <para>
    /// <paramref name="contentHeight"/> memoizes the content measurement across the two clamps one
    /// item takes (base size, then distributed target), because taking it re-lays the item out.
    /// </para>
    /// </remarks>
    /// <param name="percentageBase">The container's height, or null where it has none of its own: a
    /// <c>min-height</c> or <c>max-height</c> in percent is no limit then (CSS2.1 §10.7).</param>
    private static double ClampFlexColumnItemBorderBoxHeight(
        ILayoutEnvironment g, CssBox child, double borderBoxHeight, double? percentageBase,
        ref double? contentHeight)
    {
        double? measured = contentHeight;

        double ContentHeight() => measured ??= MeasureFlexColumnItemContentBorderBoxHeight(g, child);

        // The maximum, which caps the automatic minimum below too.
        double? maxBorderBoxHeight = null;

        if (!string.IsNullOrEmpty(child.MaxHeight) && !child.MaxHeight.Equals("none", StringComparison.OrdinalIgnoreCase)
            && !IsPercentageOfNothing(child.MaxHeight, percentageBase))
        {
            // An intrinsic `max-height` is a content measurement, not a length: parsing it as one
            // yields 0 and caps the item at nothing.
            double maxHeight = IsIntrinsicSizingHeightKeyword(child.MaxHeight)
                ? ContentHeight()
                : child.ResolveSpecifiedHeightToBorderBox(
                    ParseFlexLengthOrZero(child, child.MaxHeight, percentageBase ?? 0));

            if (borderBoxHeight > maxHeight)
                borderBoxHeight = maxHeight;

            maxBorderBoxHeight = maxHeight;
        }

        if (HasAutomaticMinHeight(child))
        {
            if (!IsVisibleOverflow(child.Overflow))
            {
                contentHeight = measured;
                return Math.Max(0, borderBoxHeight);
            }

            // The minimum is no more than the item's own definite height, nor than its maximum, so
            // an item at least that tall is not held to it whatever its content comes to, and is not
            // laid out to find out. That is every item that keeps its height, and a column in a row
            // is asked twice, for the height its items give it and for the one it is stretched to.
            bool hasOwnHeight = TryGetSpecifiedBlockSizeSuggestion(child, percentageBase, out double specified);
            double mostMinimum = Math.Min(
                hasOwnHeight ? specified : double.PositiveInfinity, maxBorderBoxHeight ?? double.PositiveInfinity);

            if (borderBoxHeight >= mostMinimum)
            {
                contentHeight = measured;
                return Math.Max(0, borderBoxHeight);
            }

            double minBorderBoxHeight = ContentHeight();

            // §4.5 in the block axis, the twin of the two corrections
            // <see cref="ClampFlexItemBorderBoxWidth"/> makes: a replaced item's *content size
            // suggestion* is its natural block size rather than the height block flow settled on
            // (which is the height the container already squashed it to), and its *transferred size
            // suggestion* — its definite cross size through the aspect ratio — bounds that.
            if (child.TryGetNaturalReplacedSize(out SizeF naturalItem) && naturalItem.Height > 0)
                minBorderBoxHeight = child.ToBorderBoxHeight(naturalItem.Height);

            // Where the item has a definite width (§9.8), of its own or because the column stretches it,
            // that is its content size suggestion, too: a 34px by 47px image stretched to 100px, and so
            // 138px tall, shrank to 47px in a column too short for it.
            bool hasDefiniteWidth = !IsAutoSize(child.WidthOnThePage) || IsStretchedAcrossItsColumn(child);

            if (TryGetColumnTransferredSizeSuggestion(child, out double transferred)
                && (transferred < minBorderBoxHeight || hasDefiniteWidth))
            {
                minBorderBoxHeight = transferred;
            }

            if (hasOwnHeight && specified < minBorderBoxHeight)
                minBorderBoxHeight = specified;

            // §4.5 caps the content-based minimum by the maximum main size. The content height
            // measured through block layout is within `max-height` already, but a replaced item's
            // natural height is read past it: an image held at 100px by its maximum still counted
            // at its 150px bitmap here, and the items beside it were left that much less room.
            if (maxBorderBoxHeight is { } cap && minBorderBoxHeight > cap)
                minBorderBoxHeight = cap;

            if (borderBoxHeight < minBorderBoxHeight)
                borderBoxHeight = minBorderBoxHeight;
        }
        else if (!string.IsNullOrEmpty(child.MinHeight)
            && !child.MinHeight.Equals("0", StringComparison.OrdinalIgnoreCase)
            && !IsPercentageOfNothing(child.MinHeight, percentageBase))
        {
            double minHeight = IsIntrinsicSizingHeightKeyword(child.MinHeight)
                ? ContentHeight()
                : child.ResolveSpecifiedHeightToBorderBox(
                    ParseFlexLengthOrZero(child, child.MinHeight, percentageBase ?? 0));

            if (borderBoxHeight < minHeight)
                borderBoxHeight = minHeight;
        }

        contentHeight = measured;
        return Math.Max(0, borderBoxHeight);
    }

    /// <summary>
    /// CSS Flexbox §4.5 <em>transferred size suggestion</em> in the block axis: the height a column
    /// flex item's cross (inline) size converts to through its preferred aspect ratio. The cross
    /// size is the width the item has already been given — a column container resolves its items'
    /// inline axis before their main sizes — clamped by <c>min-width</c>/<c>max-width</c>.
    /// </summary>
    private static bool TryGetColumnTransferredSizeSuggestion(CssBox child, out double borderBoxHeight)
    {
        borderBoxHeight = 0;

        if (!child.TryGetNaturalReplacedSize(out SizeF natural) || natural.Height <= 0)
            return false;

        double ratio = natural.Width / natural.Height;
        if (TryParseAspectRatio(child.AspectRatio, out double preferred) && preferred > 0)
            ratio = preferred;

        if (ratio <= 0)
            return false;

        double inlineEdges = child.ActualBorderLeftWidth + child.ActualBorderRightWidth
                           + child.ActualPaddingLeft + child.ActualPaddingRight;
        double crossContentWidth = child.Size.Width - inlineEdges;

        if (crossContentWidth <= 0)
            return false;

        crossContentWidth = child
            .ToContentBoxBounds(child.ResolveInlineSizeBounds(), inlineEdges)
            .Clamp(crossContentWidth);

        if (crossContentWidth <= 0)
            return false;

        borderBoxHeight = child.ToBorderBoxHeight(crossContentWidth / ratio);
        return borderBoxHeight > 0;
    }

    /// <summary>
    /// The border-box height around a content height, whatever the <c>box-sizing</c>, which is only
    /// about the heights an author gives.
    /// </summary>
    private double ToBorderBoxHeight(double contentHeight) =>
        contentHeight + ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth;

    private static bool IsVisibleOverflow(string overflow) =>
        string.IsNullOrEmpty(overflow)
        || overflow.Equals("visible", StringComparison.OrdinalIgnoreCase)
        || overflow.Equals("clip", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// CSS Flexbox §4.5 <em>specified size suggestion</em> in the block axis — the block-axis twin
    /// of <see cref="TryGetSpecifiedSizeSuggestion"/>.
    /// </summary>
    private static bool TryGetSpecifiedBlockSizeSuggestion(
        CssBox child, double? percentageBase, out double borderBoxHeight)
    {
        borderBoxHeight = 0;
        string height = child.HeightOnThePage;

        if (IsAutoSize(height)
            || IsIntrinsicSizingHeightKeyword(height)
            || (child.IsLaidOutOnItsSide ? IsPercentageOfNothing(height, percentageBase) : child.HeightPercentageResolvesToAuto()))
        {
            return false;
        }

        borderBoxHeight = child.ResolveSpecifiedHeightToBorderBox(
            ParseFlexLengthOrZero(child, height, percentageBase ?? 0));
        return true;
    }

    /// <summary>
    /// CSS Flexbox §4.5 <em>content size suggestion</em> in the block axis: the border-box height
    /// the item's content alone produces, measured by laying it out with its own <c>height</c>
    /// declaration suppressed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An item that declares no height needs no measurement at all — block flow has already
    /// produced exactly this number, and the box is left untouched.
    /// </para>
    /// <para>
    /// One that does is laid out again, and the inline axis is <b>pinned</b> across that pass. The
    /// item's used width at this point is the one the column path shrink-wrapped it to, and a
    /// re-layout would re-derive it from the <c>auto</c> declaration against the ordinary
    /// containing block instead — so measuring the block axis silently widened the item, and the
    /// cross sizes and offsets computed from that width before the measurement no longer described
    /// it (WPT css-flexbox/flex-lines/multi-line-wrap-with-column-reverse lost the 10px gutters
    /// between its three columns, which is what the widened items had swallowed). A size
    /// measurement must not move the axis it is not measuring.
    /// </para>
    /// <para>
    /// It does leave the item laid out at the measured content height, which is why
    /// <see cref="ResolveFlexColumnMainSizes"/>'s callers re-lay every item out whose target
    /// differs from its current height — and after a measurement, one whose target is its base
    /// size differs, so the pass restores it rather than leaving the measurement showing. One whose
    /// target is the measured height that method lays out again itself.
    /// </para>
    /// </remarks>
    private static double MeasureFlexColumnItemContentBorderBoxHeight(ILayoutEnvironment g, CssBox child)
    {
        double Measured() => Math.Max(0, child.ActualBottom - child.Location.Y);

        // Its lines can be as short as its longest word, however long they were laid out.
        if (child._lineLengths is { Shortest: var shortest })
            return shortest;

        string savedHeight = child.SpecifiedHeight;

        if (!child.WaitsForItsColumn
            && (string.IsNullOrEmpty(savedHeight) || savedHeight == CssConstants.Auto || child.HeightPercentageResolvesToAuto()))
        {
            return Measured();
        }

        if (child.TryGetContentHeight(out double known))
            return known;

        string savedWidth = child.SpecifiedWidth;
        double borderBoxWidth = child.Size.Width;
        double cssWidth = child.UsesBorderBoxSizing
            ? borderBoxWidth
            : borderBoxWidth
              - child.ActualPaddingLeft - child.ActualPaddingRight
              - child.ActualBorderLeftWidth - child.ActualBorderRightWidth;

        child.Width = FormatCssPx(child.StatedWidth(Math.Max(0, cssWidth)));
        child.Height = CssConstants.Auto;
        child._columnItemLayout = ColumnItemLayout.Measure;
        child._isMeasuredForItsColumn = !IsIntrinsicSizingHeightKeyword(savedHeight);
        child.PerformLayout(g);
        child._isMeasuredForItsColumn = false;
        child._columnItemLayout = ColumnItemLayout.Stack;
        child.Width = savedWidth;
        child.Height = savedHeight;
        child.KeepContentHeight(borderBoxWidth);

        return Measured();
    }

    /// <summary>The height of an item of a column without one of its own, and the widths it and the column had.</summary>
    private sealed record ContentHeight(long LayoutPass, double Width, double ColumnWidth, double Height);

    private ContentHeight? _contentHeight;

    /// <summary>
    /// Keeps the height this item of a column has just been laid out at, <paramref name="width"/> wide and
    /// without a height of its own, for <see cref="TryGetContentHeight"/>.
    /// </summary>
    private void KeepContentHeight(double width) =>
        _contentHeight = ResolveBlockSizeBounds().IsUnconstrained
            ? new(LayoutPass, width, ParentBox!.Size.Width, ActualBottom - Location.Y)
            : null;

    /// <summary>
    /// How tall this item of a column is without a height of its own, where it was laid out like that before,
    /// at the width it has now and in this layout of the page.
    /// </summary>
    /// <remarks>
    /// It is as tall every time: no percentage in it has a height to refer to, and one in its padding refers
    /// to the width of the column. A pane that fills what is left of a column is laid out for the height of
    /// its content first, and so was each pane in it, again at its own level: 789 boxes for 8 levels of an app
    /// shell in an app shell, and 277 now.
    /// </remarks>
    private bool TryGetContentHeight(out double height)
    {
        height = _contentHeight?.Height ?? 0;

        return _contentHeight is { } kept
            && kept.LayoutPass == LayoutPass
            && Math.Abs(kept.Width - Size.Width) < 0.01
            && Math.Abs(kept.ColumnWidth - ParentBox!.Size.Width) < 0.01
            && ResolveBlockSizeBounds().IsUnconstrained;
    }

    private sealed class FlexColumnLine
    {
        public List<CssBox> Items { get; } = [];

        /// <summary>Sum of the items' outer heights and the gaps between them.</summary>
        public double MainSize { get; set; }

        /// <summary>The line's extent across the inline axis.</summary>
        public double CrossSize { get; set; }
    }

    /// <summary>
    /// CSS Flexbox §9.3/§9.5/§9.6 for a <c>column</c> flex container: breaks its items into flex
    /// lines along the main (block) axis, stacks those lines across the inline axis, and packs
    /// each line from the direction's main-start — the block-<em>end</em> edge, for
    /// <c>column-reverse</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A column container has no flex algorithm of its own here: its items stack through ordinary
    /// block flow, one per line (the line-break-per-item path in <c>CssLayoutEngine</c>), and the
    /// two passes that follow this one size and align that single stack. Neither of the two things
    /// this pass exists for is expressible that way. <c>flex-wrap</c> in a column needs the stack
    /// broken into several, which no post-pass over one line can do — so a wrapping column
    /// container rendered every item in one full-width column that overflowed the container
    /// (WPT css-flexbox/flex-lines/multi-line-wrap-with-column-reverse laid its six items out as
    /// six stacked bands instead of three columns). And <c>column-reverse</c> reverses the main
    /// axis, so its items are ordered bottom-to-top and packed from the block-end edge, which the
    /// block flow that produced them cannot express at all — the keyword was parsed, recognised
    /// everywhere it selects the column path, and then laid out exactly like <c>column</c>.
    /// </para>
    /// <para>
    /// Returns <see langword="false"/> — leaving the existing single-line passes to run — for the
    /// case they already handle: one line in ordinary <c>column</c> order, as wide as the container.
    /// So this changes nothing about a container that does not wrap and does not reverse, which is
    /// nearly all of them. The one line of a container that wraps is as wide as its widest item
    /// instead where that is wider, or where <c>align-content</c> places the line and does not
    /// stretch it.
    /// </para>
    /// <para>
    /// Line breaking needs a definite main size to break against (§9.3), so a column container
    /// whose <c>height</c> is <c>auto</c> keeps everything on one line however it is wrapped —
    /// its main size is what its content adds up to, and nothing can overflow it.
    /// </para>
    /// </remarks>
    private bool PerformFlexColumnLineLayout(ILayoutEnvironment g)
    {
        if (!IsFlexContainer() || IsRowFlexContainer())
            return false;

        // `column` names the *block* axis, so under a vertical writing mode the main axis is
        // horizontal and the cross axis vertical — the opposite of every axis this pass reads.
        // The single-line passes it would displace make the same horizontal assumption, so
        // declining here leaves a vertical container exactly as it was rather than transposed
        // (WPT css-flexbox/gap-003-lr and -rl are `vertical-lr`/`-rl` column containers).
        if (IsVerticalWritingMode(WritingMode))
            return false;

        double contentWidth = Math.Max(0, Size.Width
            - ActualBorderLeftWidth - ActualBorderRightWidth
            - ActualPaddingLeft - ActualPaddingRight);
        var items = CollectFlexColumnItems();

        if (items.Count == 0)
            return false;

        bool reverse = string.Equals(FlexDirection?.Trim(), "column-reverse", StringComparison.OrdinalIgnoreCase);
        bool wrap = FlexWrap is "wrap" or "wrap-reverse";
        double? definiteMain = TryGetDefiniteMainAxisContentHeight();
        double rowGap = ResolveFlexGap(RowGap, definiteMain ?? 0);
        double columnGap = ResolveFlexGap(ColumnGap, contentWidth);

        var lines = CollectFlexColumnLines(items, wrap ? definiteMain : null, rowGap);

        bool lineFillsContainer = !wrap
            || (NormalizeBoxAlignment(AlignContent) is "" or "auto" or "normal" or "stretch"
                && !items.Exists(child =>
                    child.Size.Width + child.ActualMarginLeft + child.ActualMarginRight > contentWidth));

        if (lines.Count == 1 && !reverse && lineFillsContainer)
            return false;

        using var trace = LayoutWorkTrace.Measure(LayoutWorkTrace.Ops.Flex);

        var crossAxis = FlexColumnCrossAxis(contentWidth);
        ResolveFlexColumnLineCrossSizes(lines, wrap, crossAxis, columnGap, out double lineOffset, out double lineGap);
        FlexBaselineItem = lines[crossAxis.Reversed ? ^1 : 0].Items[reverse ? ^1 : 0];

        double usedMain = 0;

        foreach (var line in lines)
        {
            // Each line is laid out against the container's own main size when that is definite;
            // that is the size the lines were broken against, and what an item's `flex-grow` share
            // and `justify-content`'s free space are measured from.
            ResolveFlexColumnLineItemSizes(g, line, definiteMain, rowGap);
            PlaceFlexColumnLineItems(line, ResolveFlexColumnFreeSpace(line.Items, line.MainSize, definiteMain),
                rowGap, reverse, crossAxis, crossAxis.NearEdge(lineOffset, line.CrossSize));

            usedMain = Math.Max(usedMain, Math.Min(definiteMain ?? line.MainSize, line.MainSize));
            lineOffset += line.CrossSize + lineGap;
        }

        // This pass owns the container's in-flow content extent now: without this the block flow's
        // one-item-per-line stack would still be the height reported, which for a wrapped
        // container is every line's content added up rather than the tallest line's.
        ActualBottom = ClientTop + usedMain + ActualPaddingBottom + ActualBorderBottomWidth;
        return true;
    }

    /// <summary>
    /// A column flex container's cross axis: across its content box as its text runs, from the
    /// right in right-to-left text, or against it under <c>wrap-reverse</c> (CSS Flexbox §5.2).
    /// </summary>
    private FlexAxis FlexColumnCrossAxis(double contentWidth) =>
        new(ClientLeft, contentWidth, IsRightToLeft(), Reversed: FlexWrap == "wrap-reverse");

    /// <summary>The items of this column flex container that its passes place, in their order.</summary>
    private List<CssBox> CollectFlexColumnItems() =>
        Boxes.FindAll(child => IsInFlowFlexItem(child) && !IsCollapsibleWhitespaceItem(child));

    /// <summary>
    /// CSS Flexbox §9.3 step 5: collects the items into flex lines, breaking before an item that
    /// would not fit in the main size still available on the current line.
    /// </summary>
    /// <param name="mainLimit">
    /// The definite main size to break against, or <c>null</c> for a single-line container — which
    /// is both what <c>nowrap</c> asks for and all an indefinite main size can produce.
    /// </param>
    private static List<FlexColumnLine> CollectFlexColumnLines(List<CssBox> items, double? mainLimit, double rowGap)
    {
        var lines = new List<FlexColumnLine>();
        var current = new FlexColumnLine();

        foreach (var child in items)
        {
            double outerHeight = GetFlexItemOuterHeight(child);

            if (mainLimit is { } limit && current.Items.Count > 0
                && current.MainSize + rowGap + outerHeight > limit + 0.5)
            {
                lines.Add(current);
                current = new FlexColumnLine();
            }

            if (current.Items.Count > 0)
                current.MainSize += rowGap;

            current.Items.Add(child);
            current.MainSize += outerHeight;
        }

        lines.Add(current);
        return lines;
    }

    /// <summary>
    /// CSS Flexbox §9.4 step 8 and §9.6 step 15/16: sizes each line across the cross (inline) axis
    /// — the widest item's margin box — and then distributes the container's leftover cross space
    /// per <c>align-content</c>. The one line of a container that does not wrap is as wide as the
    /// container, whatever is in it (step 15).
    /// </summary>
    private void ResolveFlexColumnLineCrossSizes(
        List<FlexColumnLine> lines, bool wrap, FlexAxis crossAxis, double columnGap,
        out double lineOffset, out double lineGap)
    {
        lineOffset = 0;
        lineGap = columnGap;

        if (!wrap)
        {
            lines[0].CrossSize = crossAxis.Length;
            return;
        }

        double usedCross = 0;

        foreach (var line in lines)
        {
            double cross = 0;

            foreach (var child in line.Items)
                cross = Math.Max(cross, child.Size.Width + child.ActualMarginLeft + child.ActualMarginRight);

            line.CrossSize = cross;
            usedCross += cross;
        }

        double freeCross = crossAxis.Length - usedCross - Math.Max(0, lines.Count - 1) * columnGap;
        var (align, safe) = ParseBoxAlignment(AlignContent);

        // `normal` behaves as `stretch` for a flex container, and it is what an unstyled one has.
        if (align is "" or "auto" or "normal" or "stretch")
        {
            if (freeCross > 0.5)
            {
                double share = freeCross / lines.Count;

                foreach (var line in lines)
                    line.CrossSize += share;
            }

            return;
        }

        ResolveContentDistribution(
            align, safe, lines.Count, freeCross, columnGap, crossAxis, out lineOffset, out lineGap);
    }

    /// <summary>
    /// CSS Flexbox §9.4 step 11 and §9.7 for one column flex line: stretches an
    /// <c>auto</c>-width item across the line's cross size, and flexes the items into the line's
    /// main size, <paramref name="definiteMain"/> or what they come to without one.
    /// </summary>
    /// <remarks>
    /// In that order, as in the single-line pass, because an item's height, which it flexes from, can
    /// change with its width; and a column among the items leaves its own passes to the layout that
    /// stretches it (<see cref="WillStretchColumnItem"/>), and has no row gaps before. Flexed from the
    /// height it had without them, one with a 10px gap was 10px too short. The main-axis half is
    /// <see cref="ResolveFlexColumnMainSizes"/>, shared with that pass so a wrapped container flexes
    /// by the same rules an unwrapped one does.
    /// </remarks>
    private void ResolveFlexColumnLineItemSizes(
        ILayoutEnvironment g, FlexColumnLine line, double? definiteMain, double rowGap)
    {
        double MainSize()
        {
            double size = (line.Items.Count - 1) * rowGap;

            foreach (var child in line.Items)
                size += GetFlexItemOuterHeight(child);

            return size;
        }

        foreach (var child in line.Items)
        {
            if (ShouldStretchFlexColumnItemAcrossLine(child, line.CrossSize))
                LayoutFlexItemAtTargetWidth(g, child, line.CrossSize);
        }

        bool flexes = ResolveFlexColumnMainSizes(
            g, line.Items, definiteMain ?? MainSize(), definiteMain, rowGap, out double[] targets);

        for (int i = 0; i < line.Items.Count; i++)
        {
            var child = line.Items[i];

            if (flexes && MissesFlexedHeight(child, targets[i]) || definiteMain is not null && child.NeedsLayoutAtItsHeight)
                LayoutFlexItemAtTargetHeight(g, child, targets[i]);
            else if (child.HasUnfinishedContent)
                FinishFlexColumnItem(g, child);
        }

        line.MainSize = MainSize();
    }

    /// <summary>
    /// CSS Flexbox §9.4 step 11 on the axis a column container crosses: whether an item's
    /// <c>auto</c> cross size should be stretched to its line.
    /// </summary>
    /// <remarks>
    /// The one line of a container that does not wrap is as wide as the container, whatever is in it
    /// (step 15), and so is an item stretched across it, whose content overflows it where that is
    /// wider. Line layout makes an item no narrower than its content, and it stayed that wide. In a
    /// container with vertical text it still does: its width is not the one its items are laid out in.
    /// </remarks>
    private bool ShouldStretchFlexColumnItemAcrossLine(CssBox child, double lineCrossSize)
    {
        if (!IsStretchedAcrossFlexColumn(child))
            return false;

        double room = lineCrossSize - child.Size.Width - child.ActualMarginLeft - child.ActualMarginRight;
        bool narrows = FlexWrap is not ("wrap" or "wrap-reverse") && !IsVerticalWritingMode(WritingMode);

        return room > 0.5 || (narrows && room < -0.5);
    }

    /// <summary>
    /// Whether a column flex item's width is its line's (§9.4 step 11): it resolves to
    /// <c>stretch</c>, its own width is <c>auto</c>, and neither of its side margins is. A
    /// <c>stretch</c> width fills the line too, whatever the alignment: see
    /// <see cref="StretchesAcrossRow"/>.
    /// </summary>
    private bool IsStretchedAcrossFlexColumn(CssBox child) =>
        (child.IsLaidOutOnItsSide ? child.StretchesHeight : child.StretchesWidth)
        || (ResolveFlexItemAlignment(child) == "stretch"
            && IsAutoSize(child.WidthOnThePage)
            && !child.IsSpecifiedMarginLeftAuto && !child.IsSpecifiedMarginRightAuto);

    /// <summary>
    /// Whether this box has vertical text and its parent has not. It is laid out on its side and turned
    /// after (<see cref="ApplyVerticalWritingModeFlow"/>), and gives its height as its width and its width
    /// as its height for that.
    /// </summary>
    private bool IsLaidOutOnItsSide =>
        IsVerticalWritingMode(WritingMode) && VerticalFlowPrototype.Enabled
        && ParentBox is { } parent && !IsVerticalWritingMode(parent.WritingMode);

    /// <summary>
    /// The width and the height this box declares, as they are on the page (<see cref="IsLaidOutOnItsSide"/>).
    /// </summary>
    private string WidthOnThePage => IsLaidOutOnItsSide ? Height : Width;

    /// <inheritdoc cref="WidthOnThePage"/>
    private string HeightOnThePage => IsLaidOutOnItsSide ? Width : Height;

    /// <summary>
    /// How tall this item of a column has to be for its longest word, and for its longest line without a
    /// break, with its padding and its borders and whatever height it declares. Null where its text is not
    /// vertical (<see cref="LayOutVerticalColumnItem"/>).
    /// </summary>
    private (double Shortest, double Longest)? _lineLengths;

    /// <summary>
    /// Lays <paramref name="item"/> out at a place in this column where it has vertical text and the column
    /// has not, and returns whether it did.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Any other item is laid out on a line first, as wide as its content needs, and again where the column
    /// then stretches it. This one is turned after its layout (<see cref="IsLaidOutOnItsSide"/>), so the
    /// width its content needs is its height, and it was as tall as the column is wide where it was stretched.
    /// </para>
    /// <para>
    /// That height can be measured without a layout, and in a column that does not wrap the width of its line
    /// is known. So it is laid out at both at once, and in a column with a height only when that has flexed
    /// it (<see cref="ApplyFlexColumnMainAxisSizing"/>): laid out twice, the items of a nest of such columns
    /// doubled the work at every level.
    /// </para>
    /// </remarks>
    internal bool LayOutVerticalColumnItem(ILayoutEnvironment g, CssBox item, double left, double top)
    {
        item._lineLengths = null;

        if (!IsColumnFlexContainer() || !item.IsLaidOutOnItsSide || !IsInFlowFlexItem(item))
            return false;

        item.MeasureLineLengths(g);

        double contentWidth = Size.Width
            - ActualBorderLeftWidth - ActualBorderRightWidth - ActualPaddingLeft - ActualPaddingRight;
        bool knowsItsLine = contentWidth > 0 && FlexWrap is not ("wrap" or "wrap-reverse");
        double? lineWidth = knowsItsLine && IsStretchedAcrossFlexColumn(item) ? contentWidth : null;

        // The height of an image can follow from its width, which only its layout gives.
        if (knowsItsLine && !HasAspectRatio(item) && TryGetDefiniteMainAxisContentHeight() is not null)
        {
            double width = (lineWidth ?? 0) - item.ActualMarginLeft - item.ActualMarginRight;
            double height = item.LineLengthInAColumn(item._lineLengths!.Value);

            item.Location = new PointF((float)left, (float)top);
            item.Size = new SizeF((float)Math.Max(0, width), (float)height);
            item.ActualBottom = top + height;
            item.WaitsForItsColumn = true;
            return true;
        }

        item._isMeasuredForItsColumn = WillFlexColumnItem(item);
        LayoutFlexItemAtTargetSize(g, item, lineWidth, targetOuterHeight: null, isFirstLayout: true);
        item._isMeasuredForItsColumn = false;

        item.OffsetLeftInFlow(left - item.Location.X);
        item.OffsetTopInFlow(top - item.Location.Y);
        return true;
    }

    /// <summary>
    /// Measures <see cref="_lineLengths"/>, before this box is laid out: its words are cut into the pieces
    /// that are drawn then.
    /// </summary>
    private void MeasureLineLengths(ILayoutEnvironment g)
    {
        EnsureDescendantWordsMeasured(g);

        // The padding and the borders at the ends of its lines are those at its top and its bottom.
        PushVerticalFrameLayout();
        try
        {
            GetContentMinMaxWidth(out double shortest, out double longest);
            _lineLengths = (shortest, longest);
        }
        finally
        {
            PopVerticalFrameLayout();
        }
    }

    /// <summary>
    /// The border-box height of this item of a column, with vertical text, before the column flexes it: the one
    /// it declares, or its longest line's, no taller than the view (CSS Writing Modes 4 §7.3), within its limits.
    /// </summary>
    private double LineLengthInAColumn((double Shortest, double Longest) lengths)
    {
        if (!TryGetSpecifiedBlockSizeSuggestion(this, percentageBase: null, out double height))
        {
            height = Math.Min(
                lengths.Longest, Math.Max(lengths.Shortest, LayoutEnvironment?.ViewportSize.Height ?? lengths.Longest));
        }

        double edges = ToBorderBoxHeight(0);
        return edges + ToContentBoxBounds(ResolveBlockSizeBounds(), edges).Clamp(height - edges);
    }

    private static bool IsAutoSize(string size) => string.IsNullOrEmpty(size) || size == CssConstants.Auto;

    /// <summary>
    /// CSS Flexbox §9.5: places one column flex line's items along the main axis per
    /// <c>justify-content</c>, and across the line per <c>align-items</c>/<c>align-self</c>.
    /// </summary>
    /// <remarks>
    /// For <c>column-reverse</c> the main-start is the line's block-end edge, so the items run
    /// bottom-to-top from there: the first item in order-modified document order sits lowest.
    /// </remarks>
    /// <param name="freeSpace">How much longer the line is than its items and the gaps between them.</param>
    /// <param name="lineLeft">The line's left edge.</param>
    private void PlaceFlexColumnLineItems(
        FlexColumnLine line, double freeSpace, double rowGap, bool reverse, FlexAxis crossAxis, double lineLeft)
    {
        var mainAxis = new FlexAxis(ClientTop, line.MainSize + freeSpace, StartIsFar: false, reverse);
        double[] tops = ResolveFlexColumnItemTops(line.Items, freeSpace, rowGap, mainAxis);

        for (int i = 0; i < line.Items.Count; i++)
        {
            var child = line.Items[i];
            MoveFlexItemTo(child, lineLeft + ResolveFlexColumnItemLeft(child, line.CrossSize, crossAxis), tops[i]);
        }
    }

    /// <summary>
    /// How far a column flex item's border box is from the left edge of its line, which is
    /// <paramref name="lineCrossSize"/> wide.
    /// </summary>
    private double ResolveFlexColumnItemLeft(CssBox child, double lineCrossSize, FlexAxis crossAxis)
    {
        double outerWidth = child.Size.Width + child.ActualMarginLeft + child.ActualMarginRight;

        return child.ActualMarginLeft + ResolveFlexCrossOffset(
            child, lineCrossSize - outerWidth, crossAxis, child.IsRightToLeft(),
            child.IsSpecifiedMarginLeftAuto, child.IsSpecifiedMarginRightAuto);
    }

    /// <summary>
    /// Lays a flex item out again at a target outer width, a target outer height, or both — one
    /// layout, so neither axis re-derives from the declaration the other one is overriding.
    /// </summary>
    /// <remarks>
    /// Without a target width, an item with an <c>auto</c> one keeps the width it has. Laid out as a
    /// block, it filled its container: an item with <c>flex: 1</c> in a column with
    /// <c>align-items: center</c>, 33px wide by its content, came out as wide as the column, with
    /// nothing left to centre.
    /// </remarks>
    /// <param name="isFirstLayout">Whether the item has no width to keep yet.</param>
    /// <param name="isFinal">Whether the item keeps the height it has, where it is given none here: a column can
    /// still flex one that it lays out at the width of its line.</param>
    private static void LayoutFlexItemAtTargetSize(
        ILayoutEnvironment g, CssBox child, double? targetOuterWidth, double? targetOuterHeight,
        bool isFirstLayout = false, bool isFinal = false)
    {
        // The lines of vertical text are as long as its box is tall, and block layout makes them as long as
        // the column is wide unless the box has a height.
        if (targetOuterHeight is null && child._lineLengths is { } lengths)
            targetOuterHeight = child.LineLengthInAColumn(lengths) + child.ActualMarginTop + child.ActualMarginBottom;

        bool keepsWidth = targetOuterWidth is null && !isFirstLayout
            && (FillsItsContainerWhenLaidOutAsABlock(child) || IsStretchedAcrossItsColumn(child));

        // Such a box gives the width it declares as its height, and its height as its width.
        bool onItsSide = child.IsLaidOutOnItsSide;
        string savedWidth = onItsSide ? child.SpecifiedHeight : child.SpecifiedWidth;
        string savedHeight = onItsSide ? child.SpecifiedWidth : child.SpecifiedHeight;

        if (targetOuterWidth is { } outerWidth)
        {
            double borderBoxWidth = Math.Max(0, outerWidth - child.ActualMarginLeft - child.ActualMarginRight);
            double cssWidth = child.UsesBorderBoxSizing
                ? borderBoxWidth
                : borderBoxWidth
                  - child.ActualPaddingLeft - child.ActualPaddingRight
                  - child.ActualBorderLeftWidth - child.ActualBorderRightWidth;

            child.Width = FormatCssPx(child.StatedWidth(Math.Max(0, cssWidth)));
        }
        else if (keepsWidth)
        {
            child.Width = FormatCssPx(child.StatedWidth(Math.Max(0, child.UsesBorderBoxSizing
                ? child.Size.Width
                : child.Size.Width
                  - child.ActualPaddingLeft - child.ActualPaddingRight
                  - child.ActualBorderLeftWidth - child.ActualBorderRightWidth)));
        }

        if (targetOuterHeight is { } outerHeight)
        {
            double borderBoxHeight = Math.Max(0, outerHeight - child.ActualMarginTop - child.ActualMarginBottom);
            double cssHeight = child.UsesBorderBoxSizing
                ? borderBoxHeight
                : borderBoxHeight
                  - child.ActualPaddingTop - child.ActualPaddingBottom
                  - child.ActualBorderTopWidth - child.ActualBorderBottomWidth;

            child.Height = FormatCssPx(Math.Max(0, cssHeight));
        }

        child._columnItemLayout = isFinal || targetOuterHeight is not null ? ColumnItemLayout.Finish : ColumnItemLayout.Stack;
        child.PerformLayout(g);
        child._columnItemLayout = ColumnItemLayout.Stack;

        if (targetOuterWidth is not null || keepsWidth)
            child.Width = savedWidth;

        if (targetOuterHeight is not null)
            child.Height = savedHeight;
    }

    /// <summary>What a column flex container lays an item out for.</summary>
    private enum ColumnItemLayout
    {
        /// <summary>To stack it, as wide as its content or as its line.</summary>
        Stack,

        /// <summary>For the height its content gives it (<see cref="MeasureFlexColumnItemContentBorderBoxHeight"/>).</summary>
        Measure,

        /// <summary>At the size it keeps (<see cref="LayoutFlexItemAtTargetSize"/>).</summary>
        Finish,
    }

    private ColumnItemLayout _columnItemLayout;

    /// <summary>
    /// Whether the column flex container this item is in lays it out again after the layout in progress, or has
    /// to if that leaves something in the item unfinished (<see cref="IsLaidOutProvisionally"/>).
    /// </summary>
    /// <remarks>
    /// It lays an item out as wide as its content, as wide as its line, and as tall as it flexes it, from the
    /// height the layouts before have found. Were each of these to finish the grids in the item, one nested in
    /// ten others with a <c>flex: 1</c> item around each would be laid out over 1,000 times.
    /// </remarks>
    private bool IsLaidOutAgainByItsColumn => _columnItemLayout switch
    {
        ColumnItemLayout.Measure => true,
        ColumnItemLayout.Finish => false,
        _ => ParentBox is { } container && (container.MayStretchColumnItem(this) || container.MayFlexColumnItem(this)),
    };

    /// <summary>
    /// Whether this column flex container can give <paramref name="item"/> another height than it has by its
    /// content: by a <c>flex-basis</c>, or where the container has a height, by growing or shrinking it. One with
    /// a <c>height</c> is laid out without that, too, to find its automatic minimum
    /// (<see cref="ClampFlexColumnItemBorderBoxHeight"/>).
    /// </summary>
    private bool MayFlexColumnItem(CssBox item)
    {
        if (!IsColumnFlexContainer() || IsVerticalWritingMode(WritingMode) || !IsInFlowFlexItem(item))
            return false;

        string? basis = item.UsedFlexBasis(isWidth: false);

        if (IsGiven(basis))
            return true;

        return (IsPercentage(basis) || IsGiven(item.Height) || IsPercentage(item.Height)
                || ParseFlexFactor(item.FlexGrow, 0) > 0
                || ParseFlexFactor(item.FlexShrink, 1) > 0 && !item.IsAsTallAsItsContentAtLeast)
            && TryGetDefiniteMainAxisContentHeight() is not null;
    }

    /// <summary>
    /// Whether this item of a column flex container has the automatic minimum height (CSS Flexbox §4.5), and
    /// nothing makes that less than the height of its content.
    /// </summary>
    private bool IsAsTallAsItsContentAtLeast =>
        !IsMinHeightSpecified && IsVisibleOverflow(Overflow) && (string.IsNullOrEmpty(Height) || Height == CssConstants.Auto);

    /// <summary>
    /// Whether <paramref name="child"/> is an item that its container, a column, stretches across its
    /// line (<see cref="IsStretchedAcrossFlexColumn"/>). The width it has is its line's then, whatever
    /// its height, also with an <c>aspect-ratio</c> or as a table.
    /// </summary>
    private static bool IsStretchedAcrossItsColumn(CssBox child) =>
        child.ParentBox is { } container && container.IsColumnFlexContainer() && container.IsStretchedAcrossFlexColumn(child);

    /// <summary>
    /// Whether <paramref name="child"/> has an <c>auto</c> width that block layout would make its
    /// container's: not a table's or a replaced element's, nor one an aspect ratio gives it from
    /// its height. That of an item with vertical text is not the width it is laid out at
    /// (<see cref="ApplyVerticalWritingModeFlow"/>).
    /// </summary>
    private static bool FillsItsContainerWhenLaidOutAsABlock(CssBox child) =>
        (string.IsNullOrEmpty(child.Width) || child.Width == CssConstants.Auto)
        && child.Display is not (CssConstants.Table or CssConstants.InlineTable)
        && !IsVerticalWritingMode(child.WritingMode)
        && !HasAspectRatio(child);

    /// <summary>Whether <paramref name="child"/> has a ratio that gives it one of its sizes from the other.</summary>
    private static bool HasAspectRatio(CssBox child) =>
        child.TryGetNaturalReplacedSize(out _) || (TryParseAspectRatio(child.AspectRatio, out double ratio) && ratio > 0);

    /// <summary>
    /// As <see cref="TryGetDefiniteMainAxisContentHeight"/>, for the rows of a grid. One that is aligned between
    /// its <c>top</c> and <c>bottom</c> is as tall as its rows, and gets no height from those.
    /// </summary>
    private bool TryGetDefiniteBlockContentHeight(out double contentHeight)
    {
        var definite = AlignsBetweenBlockInsets() && (string.IsNullOrEmpty(Height) || Height == CssConstants.Auto)
            ? null
            : TryGetDefiniteMainAxisContentHeight();
        contentHeight = definite ?? 0;
        return definite is not null;
    }

    /// <summary>
    /// The column flex container's definite main-axis content height — its specified
    /// <c>height</c> clamped by <c>min-height</c>/<c>max-height</c> — or <c>null</c> when
    /// <c>height</c> is <c>auto</c> and the main size is therefore content-based.
    /// </summary>
    /// <remarks>
    /// <see cref="TryGetDefiniteContentHeight()"/> answers a narrower question and cannot be reused:
    /// it drops a zero result, and <c>height: 0</c> under a <c>min-height</c> is precisely the
    /// definite-but-clamped case this exists to catch.
    /// </remarks>
    private double? TryGetDefiniteMainAxisContentHeight()
    {
        if (string.IsNullOrEmpty(Height) || Height == CssConstants.Auto || HeightPercentageResolvesToAuto())
        {
            // §9.2 reads "definite", not "declared": an out-of-flow container with an auto height
            // and both insets set has its main size solved by CSS2.1 §10.6.4, already clamped.
            return TryGetInsetDerivedContentHeight(out double insetHeight) ? insetHeight : null;
        }

        double basis = PercentageHeightContainingBlockHeight();
        double em = GetEmHeight();

        double ToContentHeight(double specified) =>
            ResolveSpecifiedHeightToBorderBox(specified)
            - ActualPaddingTop - ActualPaddingBottom
            - ActualBorderTopWidth - ActualBorderBottomWidth;

        double height = ToContentHeight(CssLengthParser.ParseLength(Height, basis, em));

        if (double.IsNaN(height) || double.IsInfinity(height))
            return null;

        if (!string.IsNullOrEmpty(MaxHeight) && MaxHeight != CssConstants.Auto
            && !MaxHeight.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            double max = ToContentHeight(CssLengthParser.ParseLength(MaxHeight, basis, em));
            if (!double.IsNaN(max) && !double.IsInfinity(max) && max < height)
                height = max;
        }

        // Last, as it wins where the two conflict (CSS2.1 §10.7).
        if (!string.IsNullOrEmpty(MinHeight) && MinHeight != CssConstants.Auto)
        {
            double min = ToContentHeight(CssLengthParser.ParseLength(MinHeight, basis, em));
            if (!double.IsNaN(min) && !double.IsInfinity(min) && min > height)
                height = min;
        }

        // A percentage of a height that is not known yet comes to nothing, and so does a keyword; no
        // height at all is a main size only where it is declared, or where a column has been flexed
        // or stretched to it.
        return height > 0 || Height is "0" or "0px" ? Math.Max(0, height) : null;
    }

    /// <summary>
    /// Sizes a row flex container's lines across the cross axis, once each is as tall as its
    /// tallest item, and finds how far the first is from cross-start and the gap between them.
    /// </summary>
    /// <returns>The cross axis: down the container's content box from
    /// <paramref name="contentTop"/>, or up it under <c>wrap-reverse</c>.</returns>
    /// <remarks>
    /// <para>
    /// CSS Flexbox §9.4 step 15: a single-line container's line is the container's inner cross
    /// size when that is definite; step 8: otherwise it is the tallest item's, clamped to the
    /// container's min and max cross sizes. The line was the tallest item's alone: a container 32px
    /// tall by its min-height aligned its items in a 20px line at its top, so an icon centred in
    /// an inline-flex button stood at the button's top, where browsers centre it, 6px down. And a
    /// line only grew to a definite height: in a container 10px tall, a 20px item centred in it
    /// stood at its top, where browsers put it 5px above.
    /// </para>
    /// <para>
    /// Steps 15 and 16 again: a multi-line container's lines keep their own sizes, and share the
    /// room the container has beyond them, from its definite height or its min-height, by
    /// <c>align-content</c>; <c>normal</c> stretches them, as <c>stretch</c> does. A lone line of a
    /// wrapping container grew to a definite height whatever <c>align-content</c> said, and was
    /// clamped to the min and max heights as if the container did not wrap.
    /// </para>
    /// <para>
    /// §5.2: <c>wrap-reverse</c> stacks the lines from the bottom up, and
    /// <c>align-items: flex-start</c> goes by the bottom with them. It wrapped the items and
    /// stacked their lines from the top down, as <c>wrap</c> does.
    /// </para>
    /// </remarks>
    private FlexAxis ResolveFlexRowLineCrossSizes(
        List<FlexLineLayout> lines, bool wrap, double? definiteContentHeight, double contentTop, double rowGap,
        out double lineOffset, out double lineGap)
    {
        lineOffset = 0;
        lineGap = rowGap;

        if (!wrap)
        {
            var line = lines[0];
            line.CrossSize = ClampToContentHeightBounds(definiteContentHeight ?? line.CrossSize);
            return new FlexAxis(contentTop, line.CrossSize, StartIsFar: false, Reversed: false);
        }

        double used = Math.Max(0, lines.Count - 1) * rowGap;

        foreach (var line in lines)
            used += line.CrossSize;

        double crossSize = ClampToContentHeightBounds(definiteContentHeight ?? used);
        double free = crossSize - used;
        var axis = new FlexAxis(contentTop, crossSize, StartIsFar: false, Reversed: FlexWrap == "wrap-reverse");
        var (align, safe) = ParseBoxAlignment(AlignContent);

        if (align is "" or "auto" or "normal" or "stretch")
        {
            if (free > 0.5)
            {
                double share = free / lines.Count;

                foreach (var line in lines)
                    line.CrossSize += share;
            }

            return axis;
        }

        ResolveContentDistribution(align, safe, lines.Count, free, rowGap, axis, out lineOffset, out lineGap);
        return axis;
    }

    /// <summary>
    /// <paramref name="contentHeight"/> clamped to this box's <c>min-height</c> and
    /// <c>max-height</c>, taken as content heights; <c>min-height</c> wins where they conflict.
    /// </summary>
    private double ClampToContentHeightBounds(double contentHeight)
    {
        var bounds = ResolveBlockSizeBounds();
        if (bounds.IsUnconstrained)
            return contentHeight;

        double edges = UsesBorderBoxSizing
            ? ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth
            : 0;
        double min = Math.Max(0, bounds.Min - edges);
        double max = double.IsPositiveInfinity(bounds.Max) ? double.PositiveInfinity : Math.Max(0, bounds.Max - edges);

        return Math.Max(Math.Min(contentHeight, max), min);
    }

    private static void LayoutFlexItemAtTargetHeight(ILayoutEnvironment g, CssBox child, double targetOuterHeight) =>
        LayoutFlexItemAtTargetSize(g, child, targetOuterWidth: null, targetOuterHeight);

    /// <summary>
    /// Lays an item of a column out again as it is, because an earlier layout has left something in it unfinished
    /// (<see cref="HasUnfinishedContent"/>).
    /// </summary>
    private static void FinishFlexColumnItem(ILayoutEnvironment g, CssBox child) =>
        LayoutFlexItemAtTargetSize(g, child, targetOuterWidth: null, targetOuterHeight: null, isFinal: true);

    private static void LayoutFlexItemAtTargetWidth(ILayoutEnvironment g, CssBox child, double targetOuterWidth) =>
        LayoutFlexItemAtTargetSize(g, child, targetOuterWidth, targetOuterHeight: null);

    private static string FormatCssPx(double value) => value.ToString("0.####", CultureInfo.InvariantCulture) + "px";

    /// <summary>
    /// CSS Flexbox §9.7 step 4b: the free space a pass of the flex loop hands out. When the flex
    /// factors of the items still flexing add up to less than 1, they take only that fraction of
    /// the line's initial free space, if it is less than what remains, and leave the rest.
    /// </summary>
    /// <remarks>
    /// The factors are the <c>flex-grow</c> or <c>flex-shrink</c> values themselves, not the
    /// shrink factors scaled by the flex base sizes that divide the space between the items. A lone
    /// <c>flex: 0.5 0 100px</c> item in a 400px row grows by half the 300px left over, to 250px, and
    /// a <c>flex: 0 0.5 300px</c> one in a 200px row absorbs half its 100px overflow and is 250px.
    /// Both used to take all of it, and filled the line.
    /// </remarks>
    private static double LimitFreeSpaceByFlexFactors(double remaining, double initialFreeSpace, double factorTotal)
    {
        if (factorTotal >= 1)
            return remaining;

        double fraction = initialFreeSpace * factorTotal;
        return Math.Abs(fraction) < Math.Abs(remaining) ? fraction : remaining;
    }

    private static double ParseFlexFactor(string value, double fallback)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && parsed >= 0)
            return parsed;

        return fallback;
    }

    private double ResolveFlexGap(string value, double percentBase)
    {
        if (string.IsNullOrEmpty(value) || value.Equals("normal", StringComparison.OrdinalIgnoreCase))
            return 0;

        try
        {
            return CssLengthParser.ParseLength(value, percentBase, GetEmHeight());
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>
    /// CSS Flexbox §8.2: how far from main-start <c>justify-content</c> puts the first of a line's
    /// items, and the gap between each two.
    /// </summary>
    private void ResolveJustifyContent(
        int itemCount, double freeSpace, double baseGap, FlexAxis axis, out double itemOffset, out double itemGap)
    {
        var (align, safe) = ParseJustifyContent(axis);
        ResolveContentDistribution(align, safe, itemCount, freeSpace, baseGap, axis, out itemOffset, out itemGap);
    }

    /// <summary>
    /// <c>justify-content</c> along this container's main axis, and whether it is <c>safe</c>.
    /// </summary>
    /// <remarks>
    /// <c>left</c> and <c>right</c> name the ends of a row's line, whichever way its text runs. A
    /// column has no such ends, and they are <c>start</c> there (CSS Box Alignment 3 §4.1).
    /// </remarks>
    private (string Keyword, bool Safe) ParseJustifyContent(FlexAxis axis)
    {
        var (align, safe) = ParseBoxAlignment(JustifyContent);

        if (align is "left" or "right")
            align = IsRowFlexContainer() && (align == "right") != axis.StartIsFar ? "end" : "start";

        return (align, safe);
    }

    /// <summary>
    /// CSS Box Alignment 3 §5: turns a content-distribution keyword and the free space on one
    /// axis into the offset of the first subject from main-start or cross-start and the gap between
    /// subjects.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Shared by <c>justify-content</c> along a flex line's main axis and by
    /// <c>align-content</c> across a multi-line container's lines, which distribute the same way.
    /// <c>stretch</c> is not handled here — it resizes the subjects rather than spacing them, so
    /// each caller applies it to whatever it is distributing.
    /// </para>
    /// <para>
    /// Without free space to share, or with one subject to give it to, the distributed values fall
    /// back (§5.3): <c>space-between</c> to <c>flex-start</c>, and <c>space-around</c> and
    /// <c>space-evenly</c> to a centre that is <c>safe</c>.
    /// </para>
    /// </remarks>
    private static void ResolveContentDistribution(
        string keyword, bool safe, int count, double freeSpace, double baseGap, FlexAxis axis,
        out double offset, out double gap)
    {
        offset = 0;
        gap = baseGap;

        switch (keyword)
        {
            case "space-between":
                if (count > 1 && freeSpace > 0)
                    gap += freeSpace / (count - 1);
                return;

            case "space-around" when count > 0 && freeSpace > 0:
                gap += freeSpace / count;
                offset = freeSpace / count / 2;
                return;

            case "space-evenly" when count > 0 && freeSpace > 0:
                gap += freeSpace / (count + 1);
                offset = freeSpace / (count + 1);
                return;

            case "space-around" or "space-evenly":
                keyword = "center";
                safe = true;
                break;
        }

        double near = ResolveAlignmentOffset(keyword, safe, freeSpace, axis, selfStartIsFar: axis.StartIsFar);
        offset = axis.FlexStartIsFar ? freeSpace - near : near;
    }

    /// <summary>
    /// CSS Box Alignment 3 §4.1: how far a positional keyword puts something from the near edge of
    /// the room it is aligned in, with <paramref name="freeSpace"/> of that room left over.
    /// </summary>
    /// <remarks>
    /// §4.4: what is larger than that room overflows it on the side the keyword leaves open, on both
    /// when centred and at the start when put at the end. Only <c>safe</c> keeps it at the start, so
    /// that a reader can scroll to all of it.
    /// </remarks>
    /// <param name="selfStartIsFar">Whether the text of what is aligned starts at the far edge.</param>
    private static double ResolveAlignmentOffset(
        string keyword, bool safe, double freeSpace, FlexAxis axis, bool selfStartIsFar)
    {
        if (safe && freeSpace < 0)
            keyword = "start";

        if (keyword == "center")
            return freeSpace / 2;

        bool atFarEdge = keyword switch
        {
            "start" => axis.StartIsFar,
            "end" => !axis.StartIsFar,
            "self-start" => selfStartIsFar,
            "self-end" => !selfStartIsFar,
            "flex-end" => !axis.FlexStartIsFar,

            // flex-start, and what is at it for want of anything else: normal, an item that
            // stretch cannot make as large as its line, and lines aligned by their baselines.
            _ => axis.FlexStartIsFar,
        };

        return atFarEdge ? freeSpace : 0;
    }

    /// <summary>
    /// This box's content-box height when its block size is definite, and <c>null</c> when it is
    /// not — the difference between a flex container that has cross-axis space to hand out and one
    /// that is sized by what it holds.
    /// </summary>
    /// <remarks>
    /// Read from the <c>height</c> declaration rather than from <see cref="CssBoxProperties.Size"/>,
    /// which is content-derived at this point: the specified height is only pre-resolved into
    /// <c>Size</c> for percentage values. For the same reason a percentage is not one of the parent's
    /// <c>Size</c>, which it was: a row with <c>height: 100%</c> in a block of 80px had its items at the
    /// top, whatever its <c>align-items</c>.
    /// </remarks>
    private double? TryGetDefiniteContentHeight()
    {
        if (string.IsNullOrEmpty(Height) || Height == CssConstants.Auto || HeightPercentageResolvesToAuto())
        {
            // Same §10.6.4 exception the main-axis helper above makes: an inset-sized out-of-flow
            // container has cross-axis space to hand out, so its items stretch rather than
            // collapsing to their own content.
            return TryGetInsetDerivedContentHeight(out double insetHeight) ? insetHeight : null;
        }

        double length = CssLengthParser.ParseLength(Height, PercentageHeightContainingBlockHeight(), GetEmHeight());
        double contentHeight = ResolveSpecifiedHeightToBorderBox(length)
            - ActualPaddingTop - ActualPaddingBottom
            - ActualBorderTopWidth - ActualBorderBottomWidth;

        return contentHeight > 0 ? contentHeight : null;
    }

    /// <summary>
    /// How a flex item is sized across its line, resolving <c>align-self: auto</c> against the
    /// container's <c>align-items</c> the way CSS Box Alignment 3 §6.2 does.
    /// </summary>
    private string ResolveFlexItemAlignment(CssBox child) => ResolveFlexItemAlignment(child, out _);

    /// <inheritdoc cref="ResolveFlexItemAlignment(CssBox)"/>
    /// <param name="safe">Whether the alignment is declared <c>safe</c>.</param>
    private string ResolveFlexItemAlignment(CssBox child, out bool safe)
    {
        (string align, safe) = ParseBoxAlignment(child.AlignSelf);
        if (align is "" or "auto" or "normal")
            (align, safe) = ParseBoxAlignment(AlignItems);

        // `normal` behaves as `stretch` for a flex item, and it is what an unstyled container has.
        return align is "" or "auto" or "normal" ? "stretch" : align;
    }

    /// <summary>
    /// Whether this column flex container will lay <paramref name="item"/> out again at its
    /// stretched width in <see cref="StretchFlexColumnItems"/>, and so through block
    /// layout.
    /// </summary>
    /// <remarks>
    /// These are the conditions that pass stretches an item on, asked as soon as the item has its
    /// shrink-to-fit width (<see cref="ShouldStretchFlexColumnItemAcrossLine"/>). The two have to
    /// agree: an item this answers yes for has its own column passes left to that layout. Of a
    /// container that wraps nothing can be said yet: its lines are as wide as what is in them, and
    /// an item that is the widest on its line is not stretched. A column that was had no row gaps.
    /// </remarks>
    internal bool WillStretchColumnItem(CssBox item) =>
        FlexWrap is not ("wrap" or "wrap-reverse") && MayStretchColumnItem(item);

    /// <summary>
    /// Whether this column flex container may lay <paramref name="item"/> out again at its stretched width: it
    /// will (<see cref="WillStretchColumnItem"/>), or it wraps, and does if the item is not the widest on its line.
    /// </summary>
    private bool MayStretchColumnItem(CssBox item)
    {
        if (!IsColumnFlexContainer() || !IsInFlowFlexItem(item))
            return false;

        double contentWidth = Math.Max(0, Size.Width
            - ActualBorderLeftWidth - ActualBorderRightWidth
            - ActualPaddingLeft - ActualPaddingRight);

        return contentWidth > 0 && ShouldStretchFlexColumnItemAcrossLine(item, contentWidth);
    }

    /// <summary>
    /// Whether this column flex container flexes <paramref name="item"/>, to a height other than the
    /// one the item has now as far as can be said before the others are laid out: an item without a
    /// height of its own that grows, in a column with a definite one, or that its row stretches to one
    /// (<see cref="StretchFlexLineItems"/>).
    /// </summary>
    private bool WillFlexColumnItem(CssBox item) =>
        IsColumnFlexContainer()
        && !IsVerticalWritingMode(WritingMode)
        && IsInFlowFlexItem(item)
        && IsAutoSize(item.HeightOnThePage)
        && ParseFlexFactor(item.FlexGrow, 0) > 0
        && (TryGetDefiniteMainAxisContentHeight() is not null
            || (Display == "flex" && ParentBox is { } row && row.IsRowFlexContainer() && row.StretchesFlexContainer(this)));

    /// <summary>
    /// Whether this row flex container lays <paramref name="item"/>, a row too, out again at the height it
    /// stretches it to, which it finds only by laying its items out: not where it has a definite height
    /// and one line.
    /// </summary>
    private bool WillStretchRowItem(CssBox item) =>
        IsRowFlexContainer() && item.Display == "flex" && item.IsRowFlexContainer() && StretchesFlexContainer(item)
        && (FlexWrap is "wrap" or "wrap-reverse" || TryGetDefiniteContentHeight() is null);

    /// <summary>
    /// Whether the flex container of this item has to lay it out when it has settled the item's height,
    /// even where the item has that height already: it was not laid out before
    /// (<see cref="WaitsForItsColumn"/>), or a row, the item itself or one in it, left the flex containers
    /// it stretches at the height of their content, for that layout
    /// (<see cref="LeavesHeightsToALaterLayout"/>).
    /// </summary>
    internal bool NeedsLayoutAtItsHeight { get; private set; }

    /// <summary>
    /// Whether this item was not laid out yet, because its column flexes it first
    /// (<see cref="FlexesBeforeLayout"/>). Cleared as each layout of the item begins, as
    /// <see cref="NeedsLayoutAtItsHeight"/> is with it.
    /// </summary>
    internal bool WaitsForItsColumn
    {
        get => _waitsForItsColumn;
        set => _waitsForItsColumn = NeedsLayoutAtItsHeight = value;
    }

    private bool _waitsForItsColumn;

    /// <summary>
    /// Whether this column lays <paramref name="item"/> out only once it has flexed it, at its width and its
    /// flexed height at once: it has a height, and the item a height or a <c>flex-basis</c>, from which it can
    /// be flexed before.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It was laid out on its line, again at its stretched width, and again at the height it was flexed to. In a
    /// nest of eight such columns 58,503 boxes were laid out, and it is 19 now. One that may not be shorter
    /// than its content is still laid out for the height of that first.
    /// </para>
    /// <para>
    /// Not in a column that wraps, whose lines are as wide as their items, and not a table, which has the
    /// width its own layout gives it.
    /// </para>
    /// </remarks>
    internal bool FlexesBeforeLayout(CssBox item) =>
        IsColumnFlexContainer()
        && !IsVerticalWritingMode(WritingMode)
        && FlexWrap is not ("wrap" or "wrap-reverse")
        && IsInFlowFlexItem(item)
        && item.Display is not (CssConstants.Table or CssConstants.InlineTable)
        && TryGetDefiniteMainAxisContentHeight() is { } height
        && (HasLengthAsFlexBasis(item) || TryGetSpecifiedBlockSizeSuggestion(item, height, out _));

    /// <summary>Whether <c>flex-basis</c> gives <paramref name="item"/> its height, in a column with a height.</summary>
    private static bool HasLengthAsFlexBasis(CssBox item)
    {
        string? basis = item.UsedFlexBasis(isWidth: false);

        return !string.IsNullOrEmpty(basis)
            && !basis.Equals("auto", StringComparison.OrdinalIgnoreCase)
            && !basis.Equals("content", StringComparison.OrdinalIgnoreCase)
            && !IsIntrinsicSizingHeightKeyword(basis);
    }

    /// <summary>
    /// Whether this item of a column is being laid out for the height of its content alone
    /// (<see cref="MeasureFlexColumnItemContentBorderBoxHeight"/>), and again after for the one it
    /// declares or is flexed to. One that declares the height of its content keeps that layout.
    /// </summary>
    private bool _isMeasuredForItsColumn;

    /// <summary>
    /// Whether the last layout of this box laid its content out in the box's own height as a block's
    /// layout does.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Not where that height is a percentage of one that was not known yet, as in a column before its row
    /// has stretched it; nor where it is a percentage at all, unless the box is a flex container: its
    /// lines are laid out without it, and a percentage of it on them comes to nothing.
    /// </para>
    /// <para>
    /// Nor on a line (<c>CssLayoutEngine.FlowInlineBlock</c>), the route the items of a column take first,
    /// unless the box is a flex container, which that route lays out alike. It breaks no content into the
    /// columns of <c>column-count</c>, does not align it by <c>align-content</c>, and derives no width
    /// from an <c>aspect-ratio</c>.
    /// </para>
    /// </remarks>
    internal bool LaidOutAtItsHeight { get; set; }

    /// <summary>
    /// Whether this layout of a row flex container is a first one, because the row is, or is in, an
    /// item that its own container lays out again: a column at its stretched width
    /// (<see cref="WillStretchColumnItem"/>), at its flexed height (<see cref="WillFlexColumnItem"/>) or
    /// after measuring its content, or a row at its stretched height (<see cref="WillStretchRowItem"/>).
    /// </summary>
    /// <remarks>
    /// The flex containers the row stretches flex their own items in the height that gives them, and
    /// wait with it for the layout that counts, as the row is no taller or shorter for it. Done in both
    /// layouts, it doubled the work at every level of a nest of rows and columns: 12,288 boxes laid out
    /// for twelve levels, where this takes 171. The later layout sets the item's width or height while
    /// it lasts, so that the item no longer reads as one to stretch or to flex.
    /// </remarks>
    private bool LeavesHeightsToALaterLayout()
    {
        for (var item = this; item.ParentBox is { } container; item = container)
        {
            if (item._isMeasuredForItsColumn
                || container.WillStretchColumnItem(item) || container.WillFlexColumnItem(item)
                || container.WillStretchRowItem(item))
            {
                item.NeedsLayoutAtItsHeight = true;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// CSS Flexbox §9.4 step 11: a flex item whose cross size is auto is stretched to fill its
    /// line. This is the initial value of <c>align-items</c>, so it is what happens to most flex
    /// items on most pages, and until now Broiler did none of it — an item was left at the size its
    /// own content gave it, which for an empty one is nothing at all.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Stretching a laid-out box does not reflow it, and does not need to. The cross axis is the
    /// block axis here, so growing the box moves no line and re-breaks no text — the content stays
    /// at the block-start, which is exactly what stretching means.
    /// </para>
    /// <para>
    /// Except in a column flex container, whose main axis that is: its items flex into its height and
    /// are aligned in it. It never learned the height it was stretched to, so in a 100px row a column
    /// with <c>justify-content: space-between</c> kept its two 10px items at 0 and 10, where browsers
    /// put them at 0 and 90 (see <see cref="FinishStretchedFlexColumnLayout"/>). And except in a row,
    /// which aligns its items across that height: a 20px link centred in one beside a 64px logo stood at
    /// the top, where browsers put it 22px down.
    /// </para>
    /// <para>
    /// Three things opt an item out. A cross size of its own, obviously. An auto margin on either
    /// cross-axis side, which CSS Flexbox §9.6 gives the free space to instead. And an alignment
    /// that is not <c>stretch</c>, which asks for the item to be placed rather than sized.
    /// </para>
    /// </remarks>
    /// <param name="settlesHeights">Whether the flex containers among the items are still to flex and
    /// align their own items in the height they are stretched to: not where it was known from the start,
    /// nor in a layout of this container that is done again.</param>
    private void StretchFlexLineItems(ILayoutEnvironment g, FlexLineLayout line, bool settlesHeights)
    {
        foreach (var item in line.Items)
        {
            var child = item.Box;

            // A line can be shorter than the item too, when its container's definite height or
            // max-height makes it so (ResolveFlexRowLineCrossSizes), and the item is then as short
            // as the line, its content overflowing it.
            double target = StretchedFlexItemHeight(child, line.CrossSize) ?? child.Size.Height;
            bool changes = Math.Abs(target - child.Size.Height) > 0.5;

            // A column that has the height already, by a `min-height` or `max-height` of its own, has
            // flexed nothing into it yet: only being stretched to it makes it definite. And one with an
            // item that waits for its flexed height gives it to it, even if it is the one it has.
            if (settlesHeights && child.IsColumnFlexContainer() && StretchesFlexContainer(child)
                && (changes || !child.ResolveBlockSizeBounds().IsUnconstrained
                    || child.Boxes.Exists(columnItem => columnItem.NeedsLayoutAtItsHeight)))
            {
                child.FinishStretchedFlexColumnLayout(g, target);
            }

            // A row aligns and stretches its items in the height as it lays them out, and is laid out
            // again for that.
            else if (settlesHeights && child.IsRowFlexContainer() && StretchesFlexContainer(child)
                && (changes || child.NeedsLayoutAtItsHeight))
            {
                LayoutFlexItemAtTargetSize(
                    g, child, item.TargetOuterWidth, target + child.ActualMarginTop + child.ActualMarginBottom);
            }

            if (changes)
                child.Size = new SizeF(child.Size.Width, (float)target);
        }
    }

    /// <summary>
    /// Whether this row stretches <paramref name="child"/> across its line (see
    /// <see cref="StretchFlexLineItems"/>).
    /// </summary>
    /// <remarks>
    /// CSS Sizing 3 §4.2: a <c>stretch</c> height fills the line too, whatever the alignment. It has
    /// been worked out from the container, which may have no height, or lines taller than it is.
    /// </remarks>
    private bool StretchesAcrossRow(CssBox child) =>
        (child.IsLaidOutOnItsSide ? child.StretchesWidth : child.StretchesHeight)
        || (ResolveFlexItemAlignment(child) == "stretch"
            && IsAutoSize(child.HeightOnThePage)
            && !child.IsSpecifiedMarginTopAuto && !child.IsSpecifiedMarginBottomAuto);

    /// <summary>
    /// Whether <paramref name="child"/> is a flex container that this row stretches, and that lays
    /// its own items out in the height it is stretched to: a column, which flexes and aligns them
    /// down it, or a row, which stretches and aligns them across it.
    /// </summary>
    /// <remarks>
    /// Not one with vertical text, which is laid out on its side and turned after.
    /// </remarks>
    private bool StretchesFlexContainer(CssBox child) =>
        child.IsFlexContainer() && IsInFlowFlexItem(child) && StretchesAcrossRow(child)
        && !IsVerticalWritingMode(child.WritingMode);

    /// <summary>
    /// The border-box height a flex item stretches to across a line <paramref name="lineCrossSize"/>
    /// tall, or <see langword="null"/> where it is not stretched.
    /// </summary>
    private double? StretchedFlexItemHeight(CssBox child, double lineCrossSize)
    {
        if (!StretchesAcrossRow(child))
            return null;

        double target = lineCrossSize - child.ActualMarginTop - child.ActualMarginBottom;

        // §9.4 step 11 stretches "subject to the item's min/max cross size". Without the clamp
        // an item was stretched straight past its own `max-height`: every `max-height: 10px`
        // image in css-flexbox/image-as-flexitem-size-003 came out 40px tall, the full line.
        double blockEdges = child.ActualBorderTopWidth + child.ActualBorderBottomWidth
                          + child.ActualPaddingTop + child.ActualPaddingBottom;
        target = blockEdges + child
            .ToContentBoxBounds(child.ResolveBlockSizeBounds(), blockEdges)
            .Clamp(target - blockEdges);

        // A table is as tall as its rows at least (CSS2.1 §17.5.3), and so as it has been laid out.
        if (child.Display is CssConstants.Table or CssConstants.InlineTable && !child.StretchesHeight)
            target = Math.Max(target, child.Size.Height);

        return target > 0 ? target : null;
    }

    /// <summary>
    /// The column passes of a column flex container that its row has stretched to
    /// <paramref name="borderBoxHeight"/> after laying it out, with that as its height.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Flexbox §9.8: the height an item is stretched to counts as definite, so the column flexes
    /// its items into it, and a percentage height of theirs resolves against it.
    /// </para>
    /// <para>
    /// The passes alone, and not another layout of the column, which would lay nested rows and columns
    /// out twice at every level. They move the items the column has laid out, and lay out again only
    /// those that flex. The exception is a column that wraps and whose items do not fit on one line in
    /// that height: it breaks them into lines by the widths they had before they were stretched across
    /// it, and only another layout gives them those.
    /// </para>
    /// </remarks>
    private void FinishStretchedFlexColumnLayout(ILayoutEnvironment g, double borderBoxHeight)
    {
        double contentHeight = Math.Max(0, borderBoxHeight
            - ActualPaddingTop - ActualPaddingBottom
            - ActualBorderTopWidth - ActualBorderBottomWidth);

        if (FlexWrap is "wrap" or "wrap-reverse"
            && CollectFlexColumnLines(CollectFlexColumnItems(), contentHeight, ResolveFlexGap(RowGap, contentHeight)).Count > 1)
        {
            LayoutFlexItemAtTargetHeight(g, this, borderBoxHeight + ActualMarginTop + ActualMarginBottom);
            return;
        }

        string savedHeight = SpecifiedHeight;

        Height = FormatCssPx(UsesBorderBoxSizing ? borderBoxHeight : contentHeight);
        FinishFlexColumnLayout(g);
        Height = savedHeight;

        ActualBottom = Location.Y + borderBoxHeight;
        LayOutAbsposAgainstResolvedHeight(g);
    }

    /// <summary>
    /// Where a flex item sits across its line: how far its margin box is from the line's near edge,
    /// its top or, in a column, its left, with <paramref name="freeSpace"/> of the line left over
    /// beside the item. A stretched item has been sized to the line already.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Flexbox §9.6 step 13: auto margins across the line take its free space, and there is
    /// nothing left for <c>align-self</c> to do. An item larger than its line has none to give them,
    /// and overflows the line at its end. They counted as nothing, and <c>margin: auto</c> centred
    /// no item.
    /// </para>
    /// <para>
    /// An alignment is unsafe unless it says otherwise (<see cref="ResolveAlignmentOffset"/>), so an
    /// item taller than its line, as one is in a line its container's max-height clamps (§9.4
    /// step 8), overflows it on both sides when centred and above it when aligned to the end.
    /// </para>
    /// </remarks>
    /// <param name="selfStartIsFar">Whether the item's own text starts at the line's far edge, which
    /// <c>self-start</c> and <c>self-end</c> go by.</param>
    private double ResolveFlexCrossOffset(
        CssBox child, double freeSpace, FlexAxis axis, bool selfStartIsFar, bool nearMarginAuto, bool farMarginAuto)
    {
        if (nearMarginAuto || farMarginAuto)
        {
            if (freeSpace <= 0)
                return axis.StartIsFar ? freeSpace : 0;

            return !farMarginAuto ? freeSpace : nearMarginAuto ? freeSpace / 2 : 0;
        }

        string align = ResolveFlexItemAlignment(child, out bool safe);

        // §8.3: items aligned by their baselines stand at cross-start, and by their last ones at
        // cross-end, which wrap-reverse swaps. The baselines themselves are not compared yet. A
        // positioned child has none to share, and stands at its start or end instead.
        bool inFlow = IsInFlowFlexItem(child);
        align = align switch
        {
            "baseline" or "first baseline" => inFlow ? "flex-start" : "start",
            "last baseline" => inFlow ? "flex-end" : "end",
            _ => align,
        };

        return ResolveAlignmentOffset(align, safe, freeSpace, axis, selfStartIsFar);
    }

    private static double GetFlexItemOuterHeight(CssBox child) =>
        Math.Max(0, child.ActualBottom - child.Location.Y)
        + child.ActualMarginTop + child.ActualMarginBottom;

    /// <summary>
    /// CSS Flexbox §9.4 step 11 on a column container's cross (inline) axis: stretches each item
    /// that asks for it to the container's width.
    /// </summary>
    /// <returns>
    /// Whether stretching changed an item's height, which leaves the items after it where line
    /// layout stacked them at the old height; <see cref="ApplyFlexColumnMainAxisSizing"/> then
    /// rebuilds the stack.
    /// </returns>
    private bool StretchFlexColumnItems(ILayoutEnvironment g)
    {
        if (!IsColumnFlexContainer())
            return false;

        double contentWidth = Math.Max(0, Size.Width
            - ActualBorderLeftWidth - ActualBorderRightWidth
            - ActualPaddingLeft - ActualPaddingRight);

        if (contentWidth <= 0)
            return false;

        bool heightsChanged = false;

        foreach (var child in Boxes)
        {
            // A column item reaches here shrink-wrapped — the column path lays items out as
            // inline-blocks — so an empty one is zero wide and paints nothing until it is stretched.
            if (!IsInFlowFlexItem(child) || IsCollapsibleWhitespaceItem(child)
                || !ShouldStretchFlexColumnItemAcrossLine(child, contentWidth))
            {
                continue;
            }

            if (FlexesBeforeLayout(child))
            {
                double width = contentWidth - child.ActualMarginLeft - child.ActualMarginRight;
                child.Size = new SizeF((float)Math.Max(0, width), child.Size.Height);
                child.WaitsForItsColumn = true;
                continue;
            }

            // Laid out again at the stretched width rather than resized in place. A column
            // item reaches here through the inline path, where its used width has already been
            // written into the line box it sits in and into its own descendants; poking the
            // box's size alone leaves both saying the old one.
            double top = child.Location.Y;
            double outerHeight = GetFlexItemOuterHeight(child);

            LayoutFlexItemAtTargetWidth(g, child, contentWidth);

            double dyBack = top - child.Location.Y;
            if (Math.Abs(dyBack) > 0.1)
                child.OffsetTopInFlow(dyBack);

            // Its height can change with its width: an image given `width: 100%` of the
            // anonymous block wrapping it, or a box with an `aspect-ratio`, is as tall as its
            // width allows, and it had none while line layout stacked it.
            heightsChanged |= Math.Abs(GetFlexItemOuterHeight(child) - outerHeight) > 0.5;
        }

        return heightsChanged;
    }

    /// <summary>
    /// CSS Flexbox §8.1 and §8.3 on a column container's cross (inline) axis: puts each item where
    /// its auto margins or its alignment have it across the container.
    /// </summary>
    /// <remarks>
    /// After every pass that lays an item out again. Each of those layouts places the item as a
    /// block, at its container's left edge, and an item that had been aligned before it stayed there:
    /// an item centred in a column with a <c>height</c> stood at its left. In right-to-left text an
    /// item starts at the right, and none stood there, aligned or not.
    /// </remarks>
    private void AlignFlexColumnItems()
    {
        if (!IsColumnFlexContainer())
            return;

        double contentWidth = Math.Max(0, Size.Width
            - ActualBorderLeftWidth - ActualBorderRightWidth
            - ActualPaddingLeft - ActualPaddingRight);
        var crossAxis = FlexColumnCrossAxis(contentWidth);

        foreach (var child in Boxes)
        {
            if (!IsInFlowFlexItem(child) || IsCollapsibleWhitespaceItem(child))
                continue;

            double left = ClientLeft + ResolveFlexColumnItemLeft(child, contentWidth, crossAxis);
            double top = child.Location.Y - child.RelativePositionOffset().Y;

            MoveFlexItemTo(child, left, top);
        }
    }

    /// <summary>
    /// CSS Box Alignment Level 3 §6.2 / CSS Flexbox §8.3: position flex/grid
    /// items along the block (cross) axis according to <c>align-items</c>
    /// (overridable per item by <c>align-self</c>).  Broiler approximates
    /// flex/grid with an inline formatting context (FlowInlineBlock), which
    /// leaves every item at the content-box block-start; this pass shifts
    /// items to center/end when the container has a definite block size with
    /// free space.  Only the common horizontal-writing-mode case is handled
    /// (grid and row/row-reverse flex); column flex (cross axis = inline)
    /// and overflowing content fall back to start alignment.  So do the items
    /// of a grid that are stacked in rows of their own, each of which shares
    /// the container's height with the others: aligned in all of it, they
    /// lay over one another.
    /// </summary>
    private void ApplyFlexGridCrossAxisAlignment()
    {
        if (Display is not ("flex" or "inline-flex" or "grid" or "inline-grid"))
            return;

        // The real definite-track grid pass already placed items in their areas
        // (including block-axis alignment); skip the approximate re-alignment.
        if (_gridTrackLayoutApplied)
            return;

        // The cross axis must be the block (vertical) axis: true for grid and
        // for row-direction flex.  Column flex aligns items on the inline
        // axis, which this approximation does not handle.
        if (Display is "flex" or "inline-flex" && FlexDirection is "column" or "column-reverse")
            return;

        if (Display is "grid" or "inline-grid" && !_gridItemsShareACell && Boxes.FindAll(IsInFlowFlexItem).Count > 1)
            return;

        // A definite block size is required to have free space to distribute.
        if (TryGetDefiniteContentHeight() is not { } contentHeight)
            return;

        double contentTop = ClientTop;

        string containerAlign = NormalizeBoxAlignment(AlignItems);

        foreach (CssBox item in Boxes)
        {
            if (item.Display == CssConstants.None)
                continue;

            // CSS2.1 §9.6.1 / §9.5: out-of-flow items are positioned separately.
            if (item.Position is CssConstants.Absolute or CssConstants.Fixed)
                continue;

            if (item.Float != CssConstants.None)
                continue;

            // 'align-self: auto' (and 'normal') resolve to the container's
            // 'align-items' (CSS Box Alignment §6.2).
            string self = NormalizeBoxAlignment(item.AlignSelf);
            string align = self is "" or "auto" or "normal" ? containerAlign : self;

            bool toCenter = align == "center";
            bool toEnd = align is "end" or "flex-end" or "self-end";

            if (!toCenter && !toEnd)
                continue; // start/flex-start/baseline/stretch → block-start

            double marginBoxHeight = (item.ActualBottom - item.Location.Y)
                + item.ActualMarginTop + item.ActualMarginBottom;
            double free = contentHeight - marginBoxHeight;

            if (free <= 0.5)
                continue; // safe alignment: no room → keep at start

            double marginBoxOffset = toCenter ? free / 2 : free;
            double targetTop = contentTop + marginBoxOffset + item.ActualMarginTop;
            double dy = targetTop - item.Location.Y;

            // The item's bottom edge moves with it.
            if (Math.Abs(dy) > 0.5)
                item.OffsetTop(dy);
        }
    }

    /// <summary>
    /// Normalises a CSS Box Alignment keyword: trims, strips a leading
    /// <c>safe</c>/<c>unsafe</c> overflow-alignment qualifier, and lower-cases.
    /// </summary>
    private static string NormalizeBoxAlignment(string value) => ParseBoxAlignment(value).Keyword;

    /// <summary>
    /// The keyword of a CSS Box Alignment value (see <see cref="NormalizeBoxAlignment"/>), and
    /// whether it is qualified as <c>safe</c>.
    /// </summary>
    private static (string Keyword, bool Safe) ParseBoxAlignment(string value)
    {
        if (string.IsNullOrEmpty(value))
            return ("", false);

        string v = value.Trim();
        bool safe = v.StartsWith("safe ", StringComparison.OrdinalIgnoreCase);

        if (safe)
            v = v[5..].Trim();
        else if (v.StartsWith("unsafe ", StringComparison.OrdinalIgnoreCase))
            v = v[7..].Trim();

        string keyword = v.ToLowerInvariant();

        // CSS Box Alignment 3 §4.1: the ends the content flows from and to, which in a flex container
        // are main-start and main-end, or cross-start and cross-end.
        if (keyword == "flow-start")
            keyword = "flex-start";
        else if (keyword == "flow-end")
            keyword = "flex-end";

        return (keyword, safe);
    }
}
