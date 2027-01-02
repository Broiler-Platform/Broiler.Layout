using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;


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
            // A calculation that comes out below 0 counts as 0 (CSS Values 4 §10.12).
            return Math.Max(0, ParseUsedLength(ColumnGap, Size.Width));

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

        /// <summary>
        /// Whether the item is a flex container or a grid that is stretched to nothing by a line whose height is known from the
        /// start: its margins take up the line, or its <c>max-height</c> is 0. It was laid out without a height then.
        /// </summary>
        public bool IsLeftNoHeight { get; set; }

        /// <summary>
        /// Whether the item was laid out at the height it stretches to, as that of its line was known from the start.
        /// </summary>
        public bool IsLaidOutAtItsStretchedHeight { get; set; }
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

    /// <summary>Whether this box is a flex item (<see cref="IsFlexItem"/>) that is flexed down the page.</summary>
    private bool IsColumnItem() =>
        ParentBox is { } column && column.IsColumnFlexContainer() && !IsVerticalWritingMode(column.WritingMode)
        && IsInFlowFlexItem(this);

    /// <summary>
    /// Whether this box's text runs from right to left, and with it its inline axis (CSS Writing
    /// Modes 4 §2.1).
    /// </summary>
    internal bool IsRightToLeft() =>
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

    /// <summary>Whether the items of this flex container go up it, the first lowest.</summary>
    private bool IsReversedColumn() =>
        string.Equals(FlexDirection?.Trim(), "column-reverse", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// CSS Flexbox §9.9.1: the min- and max-content widths of a flex container's content box, where it
    /// puts what is in it side by side: the items of a row, or the lines of a column that wraps. The
    /// children of a block container, each on a line of its own, contribute the widest.
    /// </summary>
    /// <returns><see langword="false"/> for any other box, and in a vertical writing mode.</returns>
    internal bool TryGetFlexIntrinsicContentWidths(out double minContent, out double maxContent) =>
        TryGetFlexRowIntrinsicContentWidths(out minContent, out maxContent)
        || TryGetFlexColumnIntrinsicContentWidths(out minContent, out maxContent);

    /// <summary>
    /// <see cref="TryGetFlexIntrinsicContentWidths"/> for a row: its items sit side by side on one line, so
    /// their contributions add up.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The max-content width is the sum of the items' max-content contributions
    /// (<see cref="GetFlexRowItemContributions"/>) and their horizontal margins, with a column gap
    /// between each two. The min-content width of a single-line container is the same sum over the
    /// min-content contributions. A multi-line one can break between any two items, so its
    /// min-content width is its largest single contribution, with no gap. Margins that are less than
    /// nothing do not make its max-content width less than that.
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
    /// <returns><see langword="false"/> for anything but a row flex container, whose width is its main size. With
    /// vertical text, that is the width it is laid out with, on its side.</returns>
    private bool TryGetFlexRowIntrinsicContentWidths(out double minContent, out double maxContent)
    {
        minContent = 0;
        maxContent = 0;

        if (!IsRowFlexContainer())
            return false;

        bool multiLine = FlexWrap is "wrap" or "wrap-reverse";
        double gap = ResolveFlexGap(ColumnGap, 0);
        double sumOfMins = 0, sumOfMaxes = 0, largestMin = 0;
        int items = 0;

        foreach (var child in Boxes)
        {
            if (!IsInFlowFlexItem(child) || IsCollapsibleWhitespaceItem(child))
                continue;

            GetFlexRowItemContributions(child, multiLine, out double childMin, out double childMax);
            double margins = child.ActualMarginLeft + child.ActualMarginRight;

            if (!double.IsNaN(margins))
            {
                childMin += margins;
                childMax += margins;
            }

            sumOfMins += childMin;
            sumOfMaxes += childMax;
            largestMin = Math.Max(largestMin, childMin);
            items++;
        }

        double gaps = items > 1 && gap > 0 ? (items - 1) * gap : 0;
        minContent = multiLine ? largestMin : sumOfMins + gaps;
        maxContent = Math.Max(minContent, sumOfMaxes + gaps);
        return true;
    }

    /// <summary>
    /// CSS Flexbox §9.9.1: what <paramref name="child"/>, an item of this row, adds to the row's min- and max-content width,
    /// from border edge to border edge: its own, by its <c>width</c> or else by its content, held to its limits and to its
    /// <c>flex-basis</c> (<see cref="HoldToFlexBasis"/>).
    /// </summary>
    /// <remarks>
    /// The basis did not count. A float around a row with an "a" in an item with <c>flex: 0 0 50px</c> and "aaaa" in the next
    /// was as wide as the two texts, 40px, where Chromium makes it 82px wide, and the second item ran out of it.
    /// </remarks>
    private void GetFlexRowItemContributions(CssBox child, bool multiLine, out double min, out double max)
    {
        bool isStretchedToAHeight = TryGetWidthOfStretchedItem(child, out min);

        if (isStretchedToAHeight)
            max = min;
        else
            child.GetMinMaxWidth(out min, out max);

        if (double.IsNaN(min))
            min = 0;
        if (double.IsNaN(max))
            max = 0;

        bool hasBasis = child.HasLengthForItsFlexBasis();
        bool isImage = child.TryGetNaturalReplacedSize(out _);
        bool hasPercentageWidth = isImage && IsPercentage(child.WidthOnThePage);

        // Its automatic minimum goes by its content also where it has a width, and has been measured by that. An <iframe> has
        // no content to measure, and the default style gives it the width it has by itself.
        bool isMeasuredByItsContent = isImage
            ? IsAutoSize(child.WidthOnThePage)
            : child.IsReplaced || !IsGiven(child.WidthOnThePage);

        // Without a length for its width, the limits of its height hold it through its ratio.
        if (isMeasuredByItsContent && !isStretchedToAHeight)
        {
            var transferredBounds = child.TransferredWidthBounds();
            (min, max) = (transferredBounds.Clamp(min), transferredBounds.Clamp(max));
        }

        // With `width: max-content` or `min-content` it is as wide as that in both, and what the content measures is kept.
        (double Min, double Max)? content = child.HasMinOrMaxContentWidth(out _) ? child._contentWidths
            : isMeasuredByItsContent ? (child.HasNaturalWidth ? max : min, max) : null;

        if (hasBasis || hasPercentageWidth)
            content ??= ContentWidths(child, ResolveFlexItemDefiniteCrossContentHeight(child, TryGetDefiniteContentHeight()));

        // CSS Sizing 3 §5.2.1: a percentage for the width of an image counts as auto here, but the image has been measured by
        // what it came to in a width that the row does not have yet.
        if (hasPercentageWidth)
            max = content!.Value.Max;

        // §5.2.2: with one there or in its max-width, an image can be as narrow as the row makes it, but not where it has a
        // width that it cannot shrink from. Any other image is as wide at the least as at the most.
        bool keepsItsWidth = !multiLine && IsGiven(child.WidthOnThePage)
            && IsAutoSize(child.FlexBasis) && ParseFlexFactor(child.FlexShrink, 1) <= 0;

        if (isImage)
            min = child.CanBeAsNarrowAsItsRow() && !keepsItsWidth ? child.ToBorderBoxWidth(0) : max;

        child.HoldContributions(ref min, ref max, content, throughItsRatio: !isStretchedToAHeight);

        if (!hasBasis)
            return;

        max = HoldToFlexBasis(child, max, content!.Value);

        if (!multiLine)
            min = HoldToFlexBasis(child, min, content.Value);
    }

    /// <summary>
    /// The border-box width that its <c>aspect-ratio</c> gives <paramref name="child"/> where this row, which has a height of its
    /// own and one line, stretches it to that: it is as good as a height of the item (<see cref="TryGetWidthByItsHeight"/>).
    /// </summary>
    private bool TryGetWidthOfStretchedItem(CssBox child, out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (!IsAutoSize(child.HeightOnThePage) || IsGiven(child.WidthOnThePage)
            || !child.TryGetRatioForItsWidth(out double ratio)
            || ResolveFlexItemDefiniteCrossContentHeight(child, TryGetDefiniteContentHeight()) is not { } contentHeight)
        {
            return false;
        }

        borderBoxWidth = Math.Max(
            child.TransferredWidth(child.ToBorderBoxHeight(contentHeight), ratio), child.LeastWidthBesideItsRatio());
        return true;
    }

    /// <summary>
    /// What <paramref name="child"/>, an item of this row, adds to the row's width where it asks for
    /// <paramref name="contribution"/>: that, if it can flex to it from a length its <c>flex-basis</c> gives, and otherwise
    /// what the basis makes it, held to its minimum and maximum width as in the layout of the row.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An item with <c>flex: 0 0 100px</c> that asks for less cannot shrink to it, and one with <c>flex: 0 1 10px</c> that
    /// asks for more cannot grow to it.
    /// </para>
    /// <para>
    /// This is what Chromium does. By the specification, an item with any other <c>flex-basis</c> would be held to its flex
    /// base size, too: one with <c>flex: none</c> would count with all its text on one line, also in the min-content width of
    /// the row, where Chromium counts its longest word. A percentage is one of the width being measured, and counts as
    /// <c>auto</c>. And where the row wraps, its min-content width goes by what the items ask for alone.
    /// </para>
    /// </remarks>
    /// <param name="content">The min- and max-content widths of the item, whatever its <c>width</c>.</param>
    private double HoldToFlexBasis(CssBox child, double contribution, (double Min, double Max) content)
    {
        double? crossContentHeight = ResolveFlexItemDefiniteCrossContentHeight(child, TryGetDefiniteContentHeight());
        double flexBase = ResolveFlexItemFlexBaseBorderBoxWidth(child, containerContentWidth: 0, crossContentHeight);

        bool flexesToIt = contribution > flexBase
            ? ParseFlexFactor(child.FlexGrow, 0) > 0
            : contribution == flexBase || ParseFlexFactor(child.FlexShrink, 1) > 0;

        if (flexesToIt)
            return contribution;

        double held = ClampFlexItemBorderBoxWidth(child, flexBase, containerContentWidth: null, crossContentHeight, content);

        // A table is as wide as its cells need at the least, whatever its min-width.
        return child.Display == CssConstants.Table ? Math.Max(held, content.Min) : held;
    }

    /// <summary>
    /// Whether this item of a row can be as narrow as the row makes it: an image with a percentage for its <c>width</c> or its
    /// <c>max-width</c> (CSS Sizing 3 §5.2.2), unless its <c>min-width</c> is that of its content.
    /// </summary>
    internal bool CanBeAsNarrowAsItsRow() =>
        (IsPercentage(WidthOnThePage) || IsPercentage(MaxWidthOnThePage))
        && !IsIntrinsicSizingWidthKeyword(MinWidthOnThePage)
        && TryGetNaturalReplacedSize(out _);

    /// <summary>
    /// Whether the <c>flex-basis</c> of this item of a row gives it a width whatever that of the row is: whether it is a
    /// length, and no keyword or percentage.
    /// </summary>
    internal bool HasLengthForItsFlexBasis() =>
        UsedFlexBasis(isWidth: true) is { } basis && IsSizeConstraintLength(basis) && !IsPercentage(basis);

    /// <summary>
    /// <see cref="TryGetFlexIntrinsicContentWidths"/> for a column that breaks its items into lines at a
    /// height or a <c>max-height</c> (<see cref="FlexColumnLineLimit"/>): the lines are side by side, each as
    /// wide as its widest item, with a column gap between each two. As a row that wraps, the column can be as
    /// narrow as the one of its items that needs the most.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It was as wide as its widest item, as a column is whose items are all on one line, and the other lines
    /// ran out of it: with two lines of 20px, one that is <c>inline-flex</c> or floats was 20px wide, where
    /// browsers make it 40px wide.
    /// </para>
    /// <para>
    /// Which items share a line depends on how tall they are, and only their layout tells that. So they are
    /// laid out for it (<see cref="StackFlexColumnLines"/>), as they are in browsers. That is done once in a
    /// layout of the page, and again only for another height to break the lines at. Each box around the column
    /// asks for its width, too, and in a nest of such columns the work would double at every level.
    /// </para>
    /// </remarks>
    /// <returns><see langword="false"/> for anything but such a column in a horizontal writing mode, and for one
    /// that is measured for the first time once the page is laid out, which would move its items.</returns>
    private bool TryGetFlexColumnIntrinsicContentWidths(out double minContent, out double maxContent)
    {
        minContent = 0;
        maxContent = 0;

        if (!IsColumnFlexContainer() || IsVerticalWritingMode(WritingMode))
            return false;

        double? definiteMain = TryGetDefiniteMainAxisContentHeight();
        double limit = FlexColumnLineLimit(definiteMain);

        if (double.IsPositiveInfinity(limit))
            return false;

        if (_lineWidths is not { } known || known.LayoutPass != LayoutPass || known.Limit != limit)
        {
            if (_layoutRoot is null)
                return false;

            known = (LayoutPass, limit, MeasureFlexColumnLineWidths(LayoutEnvironment, definiteMain));
            _lineWidths = known;
        }

        (minContent, maxContent) = known.Widths;
        return true;
    }

    /// <summary>
    /// The min- and max-content widths of this column's lines, for
    /// <see cref="TryGetFlexColumnIntrinsicContentWidths"/>.
    /// </summary>
    private (double MinContent, double MaxContent) MeasureFlexColumnLineWidths(ILayoutEnvironment g, double? definiteMain)
    {
        ApplyOrderModifiedDocumentOrder();

        var items = CollectFlexColumnItems();
        var widths = new Dictionary<CssBox, double>(items.Count);
        double minContent = 0, widest = 0;

        foreach (var child in items)
        {
            var (least, greatest) = CssBoxHelper.MeasureContribution(child);
            double margins = child.ActualMarginLeft + child.ActualMarginRight;

            widths[child] = greatest + margins;
            minContent = Math.Max(minContent, least + margins);
            widest = Math.Max(widest, greatest + margins);
        }

        // One item makes one line, however tall it is.
        if (items.Count < 2)
            return (minContent, widest);

        var lines = StackFlexColumnLines(g, items, definiteMain, widest);
        double maxContent = (lines.Count - 1) * Math.Max(0, ResolveFlexGap(ColumnGap, 0));

        foreach (var line in lines)
        {
            double lineWidth = 0;

            foreach (var child in line.Items)
                lineWidth = Math.Max(lineWidth, widths[child]);

            maxContent += lineWidth;
        }

        return (minContent, maxContent);
    }

    /// <summary>
    /// The lines that <paramref name="items"/> of this column break into where its content box is
    /// <paramref name="contentWidth"/> wide. They are found by laying the items out one below the other, as
    /// they are before the column's passes (<see cref="FinishFlexColumnLayout"/>). The size of the box, and
    /// what the document has come to, stay as they are.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is a layout of its own, of this box (<see cref="_layoutRoot"/>). The boxes around it lay the items out
    /// again later, but it takes their heights from here: in a row in a column, which is laid out again once it is
    /// stretched, a nested column was measured without its row gaps, and a grid as if it had no height.
    /// </para>
    /// <para>
    /// CSS Sizing 3 §5.2.1: a percentage of the width that is being measured is <c>auto</c>, or no limit, or
    /// nothing in a margin or a padding. The text in an item with <c>width: 30%</c> wraps as in one without,
    /// and does not make the item taller than it is there.
    /// </para>
    /// </remarks>
    private List<FlexColumnLine> StackFlexColumnLines(
        ILayoutEnvironment g, List<CssBox> items, double? definiteMain, double contentWidth)
    {
        var size = Size;
        double bottom = ActualBottom;
        var documentExtent = g.ActualSize;
        var layoutRoot = _layoutRoot;
        var declared = items.ConvertAll(child =>
            (Box: child, Stated: child.StatedSizes, Min: child.SpecifiedMinWidth, Max: child.SpecifiedMaxWidth));

        try
        {
            foreach (var (box, _, min, max) in declared)
            {
                if (IsPercentageWidth(box.WidthOnThePage)) box.StateWidth(CssConstants.Auto);
                if (IsPercentageWidth(min)) box.MinWidth = "0";
                if (IsPercentageWidth(max)) box.MaxWidth = "none";
            }

            Size = new SizeF((float)ToBorderBoxWidth(contentWidth), size.Height);
            (_layoutRoot, IsFindingItsLines) = (this, true);
            CssLayoutEngine.CreateLineBoxes(g, this);

            return CollectFlexColumnLines(g, items, definiteMain, ResolveFlexColumnRowGap(definiteMain));
        }
        finally
        {
            foreach (var (box, stated, min, max) in declared)
            {
                box.StatedSizes = stated;
                if (IsPercentageWidth(min)) box.MinWidth = min;
                if (IsPercentageWidth(max)) box.MaxWidth = max;
            }

            (_layoutRoot, IsFindingItsLines) = (layoutRoot, false);
            Size = size;
            ActualBottom = bottom;
            g.ActualSize = documentExtent;
        }
    }

    /// <summary>
    /// Whether this column flex container is laying its items out to find its lines
    /// (<see cref="StackFlexColumnLines"/>). It lays them out again after that.
    /// </summary>
    internal bool IsFindingItsLines { get; private set; }

    /// <summary>
    /// What <see cref="MeasureFlexColumnLineWidths"/> has found: in which layout of the page, and for lines
    /// broken at which height.
    /// </summary>
    private (long LayoutPass, double Limit, (double MinContent, double MaxContent) Widths)? _lineWidths;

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
        bool wrap = FlexWrap is "wrap" or "wrap-reverse";

        var lines = new List<FlexLineLayout>();
        var currentLine = new FlexLineLayout();

        // Read before the items are measured, not after: an item's *cross* size is what CSS
        // Flexbox §4.5 transfers through an aspect ratio to bound its main size, and the container's
        // definite content height is where a stretched item's cross size comes from.
        // So is the height that an aspect ratio gives the container, though its items can make it taller.
        double? definiteContentHeight = TryGetDefiniteContentHeight();
        double? percentageBase = HeightForPercentages(definiteContentHeight);
        double rowGap = ResolveFlexGap(RowGap, percentageBase ?? 0);

        // One line is as tall as that, and an item stretched to it is laid out in it. The lines of a row that wraps
        // have heights of their own.
        double? lineHeight = wrap ? null : definiteContentHeight ?? percentageBase;

        foreach (var child in Boxes)
        {
            if (!IsInFlowFlexItem(child))
                continue;

            // The layouts of the items do it, too, but how they are laid out depends on it (settlesHeights).
            child.NoteReferencesToItsHeight();

            double? itemCrossContentHeight = ResolveFlexItemDefiniteCrossContentHeight(child, percentageBase);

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
        // a row aligns and stretches its own, and a grid sizes its rows. §9.8: where this container has a
        // definite height and one line, that is known from the start, and they are laid out at it.
        // Elsewhere, the line is only as tall as the items turn out to be, and once it is, the column's
        // passes run again, and the row or the grid is laid out again (StretchFlexLineItems). So is any
        // other item in which something refers to its height. None of that is done in a layout that is
        // itself done again (LeavesHeightsToALaterLayout), and without a flex container or a grid among
        // them, the items have their heights in that already.
        //
        // A table shares the height out over its rows, and is laid out at it from the start where it is known, too. No other
        // layout has to come for that.
        bool settlesHeights = Boxes.Exists(GoesByItsStretchedHeight)
            && !LeavesHeightsToALaterLayout(haveTheirHeights: !Boxes.Exists(StretchesFlexOrGridContainer));

        foreach (var line in lines)
        {
            ResolveFlexLineWidths(line, contentWidth, columnGap);

            // Items can make the line taller than an aspect ratio does. What goes by the height it is stretched to is laid out
            // after the others, in the height that they give the line. If one of these makes it taller still, by a
            // `min-height`, they are laid out again (StretchFlexLineItems).
            bool growsWithItsItems = lineHeight is not null && definiteContentHeight is null;
            IEnumerable<FlexItemLayout> items =
                growsWithItsItems ? line.Items.OrderBy(item => TurnInAGrowingLine(item.Box)) : line.Items;

            foreach (var item in items)
            {
                if (growsWithItsItems && TurnInAGrowingLine(item.Box) is var turn and > 0)
                {
                    lineHeight = HeightAroundItsContent(line.CrossSize);
                    growsWithItsItems = turn == 1;
                }

                // A limit of its height can go by that, through an aspect ratio (StretchedFlexItemHeight).
                item.Box.Size = new SizeF(
                    (float)(item.TargetOuterWidth - item.Box.ActualMarginLeft - item.Box.ActualMarginRight), item.Box.Size.Height);

                double? stretchedHeight = lineHeight is { } height && StretchesAcrossRow(item.Box)
                    ? StretchedFlexItemHeight(item.Box, height) + item.Box.ActualMarginTop + item.Box.ActualMarginBottom
                    : null;

                item.IsLeftNoHeight = settlesHeights && lineHeight is not null && stretchedHeight is null
                    && StretchesFlexOrGridContainer(item.Box);
                item.IsLaidOutAtItsStretchedHeight = stretchedHeight is not null
                    && (StretchesTable(item.Box) || settlesHeights && GoesByItsStretchedHeight(item.Box));
                LayoutFlexItemAtTargetSize(g, item.Box, item.TargetOuterWidth,
                    item.IsLaidOutAtItsStretchedHeight ? stretchedHeight : null);

                double itemHeight = GetFlexItemOuterHeight(item.Box);

                // An item that is stretched to the height an aspect ratio gives the line does not make it taller, as
                // browsers have it: what is in the item overflows it, but for the rows of a table, or with a
                // `min-height` that goes by it.
                if (definiteContentHeight is null && stretchedHeight is { } outerHeight
                    && item.Box.Display is not (CssConstants.Table or CssConstants.InlineTable))
                {
                    double margins = item.Box.ActualMarginTop + item.Box.ActualMarginBottom;
                    itemHeight = HoldStretchedItemToItsContent(item.Box, outerHeight - margins) + margins;
                }

                if (itemHeight > line.CrossSize)
                    line.CrossSize = itemHeight;
            }
        }

        // Before the container's own height, min-height or max-height makes the lines taller or shorter.
        double itemsExtent = Math.Max(0, lines.Count - 1) * rowGap;

        foreach (var line in lines)
            itemsExtent += line.CrossSize;

        var mainAxis = FlexRowMainAxis(contentWidth);
        var crossAxis = ResolveFlexRowLineCrossSizes(
            lines, wrap, definiteContentHeight, contentTop, rowGap, out double lineOffset, out double lineGap);

        var startLine = lines[crossAxis.Reversed ? ^1 : 0].Items;
        FlexBaselineItem = startLine.Count > 0 ? startLine[mainAxis.Reversed ? ^1 : 0].Box : null;

        double contentExtent = 0;

        foreach (var line in lines)
        {
            bool isAsTallAsExpected = lineHeight is { } expected && Math.Abs(line.CrossSize - expected) < 0.01;

            StretchFlexLineItems(g, line, settlesHeights: settlesHeights && !isAsTallAsExpected);

            // A `min-height: fit-content` goes by the items as they are now, also by those stretched to the height that the
            // container has without it. They are stretched and aligned in the one that comes of that.
            if (!wrap && definiteContentHeight is not null && HasHeightLimitsByContent)
            {
                itemsExtent = 0;

                foreach (var item in line.Items)
                    itemsExtent = Math.Max(itemsExtent, GetFlexItemOuterHeight(item.Box));

                double height = HoldToContentHeightLimits(line.CrossSize, itemsExtent);

                if (height != line.CrossSize)
                {
                    line.CrossSize = height;
                    StretchFlexLineItems(g, line, settlesHeights);
                }
            }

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

        LayOutWhatWaitsInItems(g);
        LayoutOutOfFlowFlexChildren(g, contentLeft, contentTop);

        // The lines are stretched to those already. As an item of a column the container flexes from what
        // its items come to (HeightBeforeItsLimits), and it is as tall as that until they are applied.
        ActualBottom = contentTop + itemsExtent + ActualPaddingBottom + ActualBorderBottomWidth;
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

            LayOutOutOfFlowFlexChild(g, child, contentLeft, contentTop);
        }
    }

    /// <summary>Lays out <paramref name="child"/>, one of those, at its static position in the container's content box.</summary>
    private void LayOutOutOfFlowFlexChild(ILayoutEnvironment g, CssBox child, double contentLeft, double contentTop)
    {
        child.Location = new PointF((float)contentLeft, (float)contentTop);
        child.ActualBottom = contentTop;
        child.PerformLayout(g);

        if (child._waitsSince != null)
            return;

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

        double outerWidth = child.Size.Width + child.ActualMarginLeft + child.ActualMarginRight;
        return OutOfFlowFlexChildOuterLeft(child, outerWidth) + child.ActualMarginLeft;
    }

    /// <summary>The same for its margin box, <paramref name="outerWidth"/> wide in the layout of this container, which can be on its side.</summary>
    private double OutOfFlowFlexChildOuterLeft(CssBox child, double outerWidth)
    {
        double contentWidth = Math.Max(0, Size.Width
            - ActualBorderLeftWidth - ActualBorderRightWidth
            - ActualPaddingLeft - ActualPaddingRight);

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
            return mainAxis.NearEdge(offset, outerWidth);
        }

        return ClientLeft + ResolveFlexCrossOffset(
            child, contentWidth - outerWidth, FlexColumnCrossAxis(contentWidth), child.IsRightToLeft(),
            nearMarginAuto: false, farMarginAuto: false);
    }

    private static bool IsSpecifiedInset(string? value) =>
        !string.IsNullOrEmpty(value) && value != CssConstants.Auto;

    private static bool IsInFlowFlexItem(CssBox child) =>
        child.Display != CssConstants.None
        && child.Position is not (CssConstants.Absolute or CssConstants.Fixed);

    /// <summary>
    /// CSS Flexbox §9.2 step 3: an item's flex base size, as a border-box width, before its min and
    /// max widths clamp it into its hypothetical main size.
    /// </summary>
    /// <remarks>
    /// It is the item's border and padding at the least, as in a column
    /// (<see cref="ResolveFlexItemBaseOuterHeight"/>). The specification has only the hypothetical size
    /// floored like that, and not this one: under <c>box-sizing: border-box</c>, two <c>flex: 1</c> items in a
    /// 300px row, the first with 50px of padding on each side, would both grow from nothing, to 150px. No
    /// browser does that. In Chromium, Firefox and WebKit the first grows from its 100px of padding, and they
    /// are 200 and 100px wide.
    /// </remarks>
    private static double ResolveFlexItemFlexBaseBorderBoxWidth(
        CssBox child, double containerContentWidth, double? definiteCrossContentHeight)
    {
        double borderBoxWidth;
        string? basis = child.UsedFlexBasis(isWidth: true);

        if (child.TryGetWidthByContent(basis, containerContentWidth, out double ofItsContent))
        {
            // Read as a length, it was nothing, and the item as narrow as its automatic minimum lets it be.
            borderBoxWidth = ofItsContent;
        }
        else if (!string.IsNullOrEmpty(basis)
            && !basis.Equals("auto", StringComparison.OrdinalIgnoreCase)
            && !basis.Equals("content", StringComparison.OrdinalIgnoreCase))
        {
            borderBoxWidth = child.ResolveSpecifiedWidthToBorderBox(
                ParseFlexLengthOrZero(child, basis, containerContentWidth));
        }
        else if (!IsAutoSize(child.WidthOnThePage) && !IsIntrinsicWidthKeyword(child.WidthOnThePage))
        {
            borderBoxWidth = child.ResolveSpecifiedWidthToBorderBox(
                ParseFlexLengthOrZero(child, child.WidthOnThePage, containerContentWidth));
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
        else if (child.TryGetWidthByContent(child.WidthOnThePage, containerContentWidth, out double ofItsWidth))
        {
            borderBoxWidth = ofItsWidth;
        }
        else
        {
            child.GetMinMaxWidth(out _, out double preferred);

            if (double.IsNaN(preferred) || preferred < 0)
                preferred = 0;

            // The measurement is a border-box width. The item's borders were added to it once more,
            // so an item with borders and no width of its own was too wide by them even in a row
            // with room for it.
            borderBoxWidth = child.TransferredWidthBounds().Clamp(preferred);
        }

        return Math.Max(child.ToBorderBoxWidth(0), borderBoxWidth);
    }

    /// <summary>
    /// CSS Flexbox §4.5 <em>specified size suggestion</em>: the item's own <c>width</c> as a
    /// border-box length when that width is definite, which is what caps the content-based
    /// minimum. An <c>auto</c> width, an intrinsic keyword or an absent one has no suggestion —
    /// the minimum is then the content size suggestion alone.
    /// </summary>
    private static bool TryGetSpecifiedSizeSuggestion(
        CssBox child, double? containerContentWidth, out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (IsAutoSize(child.WidthOnThePage) || IsIntrinsicWidthKeyword(child.WidthOnThePage)
            || IsPercentageOfNothing(child.WidthOnThePage, containerContentWidth))
        {
            return false;
        }

        borderBoxWidth = child.ResolveSpecifiedWidthToBorderBox(
            ParseFlexLengthOrZero(child, child.WidthOnThePage, containerContentWidth ?? 0));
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

        if (!IsHeightOfContent(child.HeightOnThePage))
        {
            double specified = ParseFlexLengthOrZero(
                child, child.HeightOnThePage, containerDefiniteContentHeight ?? 0);
            crossContentHeight = child.ResolveSpecifiedHeightToBorderBox(specified) - blockEdges;
        }
        else if (IsAutoSize(child.HeightOnThePage)
                 && containerDefiniteContentHeight is { } lineCross
                 && FlexWrap is not ("wrap" or "wrap-reverse")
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

        cross = child.HasHeightLimitsByContent && child.TryGetNaturalReplacedSize(out SizeF size)
            ? child.HoldReplacedContentHeight(cross, size)
            : child.ToContentBoxBounds(child.HeightBoundsOnThePage(), blockEdges).Clamp(cross);

        // None at all is a height, too, but not as a percentage of one that is not known.
        return cross > 0 ? cross
            : IsPercentageOfNothing(child.HeightOnThePage, containerDefiniteContentHeight) ? null : 0;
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
        bool isDeclared = TryParseAspectRatio(child.AspectRatio, out double preferred) && preferred > 0;

        if (isDeclared)
            ratio = preferred;

        if (ratio <= 0)
            return false;

        // CSS Sizing 4 §4: a ratio is that of the content box, and the border and padding go on top
        // of what it gives, but one the author declares without `auto` is that of the box
        // `box-sizing` names. They were left out of both under `border-box`: a 2:1 image with 10px of
        // padding was 60px wide in a row 50px tall, where browsers make it 80px wide.
        bool isOfTheBorderBox = isDeclared
            && child.UsesBorderBoxSizing
            && !child.AspectRatio.Contains(CssConstants.Auto, StringComparison.OrdinalIgnoreCase);

        borderBoxWidth = isOfTheBorderBox
            ? child.ToBorderBoxHeight(crossContentHeight) * ratio
            : child.ToBorderBoxWidth(crossContentHeight * ratio);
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

    /// <summary>
    /// CSS Flexbox §4.5 and §9.7 step 4: <paramref name="borderBoxWidth"/> clamped by the <c>max-width</c> and the
    /// <c>min-width</c> of <paramref name="child"/>, an item of a row, or by its automatic minimum where that is <c>auto</c>.
    /// </summary>
    /// <param name="containerContentWidth">The row's width, or null while that is being measured by its items: a
    /// <c>max-width</c> in percent is no limit then, and a <c>min-width</c> in percent one of nothing (CSS Sizing 3
    /// §5.2.1).</param>
    /// <param name="content">The item's min- and max-content widths, whatever its <c>width</c>, where they are known
    /// already. Measured again for each item, those of a nest of rows would double the work at every level.</param>
    private static double ClampFlexItemBorderBoxWidth(
        CssBox child,
        double borderBoxWidth,
        double? containerContentWidth,
        double? definiteCrossContentHeight,
        (double Min, double Max)? content = null)
    {
        // §9.2 step 3 and §9.7 step 4 floor the content box at zero, too, so the item is as wide as its
        // border and padding at the least. It would shrink to less where its minimum is zero. And a table is
        // as wide as its columns need: with `max-width: 20px`, one around 35px of content was 20px wide, and
        // its cell ran out of it.
        double leastBorderBoxWidth = Math.Max(child.ToBorderBoxWidth(0), child.WidthForColumns());

        // The definite maximum, which caps the automatic minimum below too. One that goes by the content does not
        // count, and is no less than that minimum anyway.
        double? definiteMaxBorderBoxWidth = null;
        string childMinWidth = child.MinWidthOnThePage, childMaxWidth = child.MaxWidthOnThePage;

        if (TryGetLimitByContent(
            child, childMaxWidth, containerContentWidth ?? double.PositiveInfinity, definiteCrossContentHeight, content,
            out double maxByContent))
        {
            borderBoxWidth = Math.Min(borderBoxWidth, maxByContent);
        }
        else if (IsSizeConstraintLength(childMaxWidth) && !IsPercentageOfNothing(childMaxWidth, containerContentWidth))
        {
            double length = ParseFlexLengthOrZero(child, childMaxWidth, containerContentWidth ?? 0);
            double maxWidth = child.ResolveSpecifiedWidthToBorderBox(length);

            if (borderBoxWidth > maxWidth)
                borderBoxWidth = maxWidth;

            definiteMaxBorderBoxWidth = maxWidth;
        }

        bool useAutomaticMinWidth =
            !child.IsMinWidthOnThePageSpecified || childMinWidth.Equals("auto", StringComparison.OrdinalIgnoreCase);

        if (useAutomaticMinWidth)
        {
            // CSS Flexbox §4.5: an item that scrolls has an automatic minimum of zero. A pane with
            // `flex: 1; overflow: auto` was as wide as the widest thing in it.
            if (IsScrolled(child.OverflowX))
                return Math.Max(leastBorderBoxWidth, borderBoxWidth);

            // CSS Flexbox §4.5 automatic minimum size. The content-based minimum is the *content
            // size suggestion* — the item's min-content size — and, when the item has a definite
            // specified main size, no larger than that *specified size suggestion* either.
            content ??= ContentWidths(child, definiteCrossContentHeight);
            double contentSuggestion = content.Value.Min;

            // Every suggestion is a border-box width. The item's borders were added to the smallest
            // once more, so it could not shrink below its content and twice its borders, and a
            // triangle, `width: 0` between 10px borders, was 40px wide, where browsers make it 20px.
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
        else if (TryGetLimitByContent(
            child, childMinWidth, containerContentWidth ?? 0, definiteCrossContentHeight, content, out double minByContent))
        {
            borderBoxWidth = Math.Max(borderBoxWidth, minByContent);
        }
        else if (!string.IsNullOrEmpty(childMinWidth) && !childMinWidth.Equals("0", StringComparison.OrdinalIgnoreCase))
        {
            double length = ParseFlexLengthOrZero(child, childMinWidth, containerContentWidth ?? 0);
            double minWidth = child.ResolveSpecifiedWidthToBorderBox(length);

            if (borderBoxWidth < minWidth)
                borderBoxWidth = minWidth;
        }

        return Math.Max(leastBorderBoxWidth, borderBoxWidth);
    }

    /// <summary>
    /// The min- and max-content widths of <paramref name="child"/>, an item of a row, whatever its own <c>width</c>, from
    /// border edge to border edge. The first is its <em>content size suggestion</em> (CSS Flexbox §4.5).
    /// </summary>
    private static (double Min, double Max) ContentWidths(CssBox child, double? definiteCrossContentHeight)
    {
        // GetMinMaxWidth folds the box's own `width` into what it reports, so it answered the
        // specified width rather than the content's: a `width: 300px` item declared a 300px
        // floor, and `flex-shrink` — which defaults to 1 — could not move it at all. A 300px
        // item in a 100px container simply overflowed, and every flex layout that relies on
        // shrinking an explicitly-sized item was wrong by the amount it should have shrunk.
        // GetContentMinMaxWidth is the same measurement with the box's own width suppressed,
        // which is the suggestion §4.5 actually asks for. `min-width: 0` was the workaround
        // that worked, because it leaves out the automatic minimum.
        child.GetContentMinMaxWidth(out double min, out double max);

        // An image can be narrower in a box around it, but this is for itself.
        if (child.HasNaturalWidth)
            min = max;

        // A grid whose columns have fixed minimums is no wider than those at the least, and what it
        // holds runs out of them.
        if (child.TryComputeGridIntrinsicContentWidth(out double leastColumns, out double columns))
        {
            min = child.ToBorderBoxWidth(leastColumns);
            max = child.ToBorderBoxWidth(columns);
        }

        // For a replaced item it is its NATURAL inline size — the bitmap's width — not the width the
        // author declared. The measurement above reports the width the box was laid out at even with
        // the box's own width suppressed (its whole purpose), because a replaced box's single
        // word carries the used size; so an <img style="width:999px"> claimed a 999px
        // min-content size and pinned the item there however much its container asked it to
        // shrink. Only the flex minimum reads it this way — grid track sizing asks the same
        // method a different question — so the correction lives here. One that declares no width has
        // been measured by its natural size, and by what its height and the limits of that make of it:
        // with `min-height: 40px`, a 40x20 image is 80px wide, and shrank to 40px, too.
        if (!IsAutoSize(child.WidthOnThePage)
            && child.TryGetNaturalReplacedSize(out SizeF naturalItem) && naturalItem.Width > 0)
        {
            min = max = child.ToBorderBoxWidth(naturalItem.Width);
        }

        // §4.5 *transferred size suggestion*: when the item has a preferred aspect ratio and a
        // definite cross size, that cross size converted through the ratio bounds the content
        // size suggestion. An <img> stretched to a 50px-tall flex line has a min-content width
        // of 50 × 300/150 = 100px, not the 300px its bitmap is wide — which is what
        // css-flexbox/flex-minimum-width-flex-items-013 measures, and what decides whether an
        // image in a fixed-height flex row shrinks to its line or overflows it.
        //
        // Where it is the item's own height, that is its content size suggestion, too, as the width of
        // an item of a column is (ClampFlexColumnItemBorderBoxHeight): with `height: 40px`, a 40x20
        // image is 80px wide, and shrank to 40px in a row too narrow for it.
        if (TryGetTransferredSizeSuggestion(
                child, definiteCrossContentHeight, authorRatioCounts: false, out double transferred)
            && (transferred < min || IsGiven(child.HeightOnThePage)))
        {
            min = max = transferred;
        }

        // So it is for any box with an `aspect-ratio`, but none is narrower than its content for it: with `height: 50px;
        // aspect-ratio: 2` around a 30px block, an item is 100px wide at the least. Without a definite cross size, the
        // limits of that hold the content size suggestion through the ratio.
        if (child.TryGetRatioForItsWidth(out double ratio))
        {
            var bounds = child.TransferredWidthBounds();

            if (definiteCrossContentHeight is { } contentHeight && !child.HeightPercentageResolvesToAuto())
            {
                double ofItsHeight = child.TransferredWidth(child.ToBorderBoxHeight(contentHeight), ratio);
                bounds = new ReplacedBoxSizing.Bounds(
                    ofItsHeight, child.AppliesSizeContainment ? ofItsHeight : double.PositiveInfinity);
            }

            // An item with `contain: size` has no content that needs the room, and browsers let it get narrower than its ratio
            // makes it. Its `contain-intrinsic-width`, which is its minimum here, is no more than that width, though.
            min = child.AppliesSizeContainment ? Math.Min(min, bounds.Max) : bounds.Clamp(min);
            max = bounds.Clamp(max);
        }

        return (min, Math.Max(min, max));
    }

    /// <summary>
    /// The width that <paramref name="limit"/>, the <c>min-width</c> or the <c>max-width</c> of <paramref name="child"/>, an item
    /// of a row, comes to where it goes by the content, as <c>max-content</c> does; <see langword="false"/> for any other.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>min-width: fit-content</c> with <c>overflow: hidden</c> is how a chip or a pill that must not clip its own label is
    /// written.
    /// </para>
    /// <para>
    /// An image is as wide by its content as its ratio makes it of the height it has across the row. It was as wide as it is by
    /// itself: in a row with <c>height: 120px</c>, one of 40px by 20px with <c>max-width: max-content</c> was 40px by 120px, where
    /// browsers make it 240px by 120px.
    /// </para>
    /// </remarks>
    /// <param name="room">The row's width, which <c>fit-content</c> keeps the item in.</param>
    /// <param name="content">The item's <see cref="ContentWidths"/>, where they are known already.</param>
    private static bool TryGetLimitByContent(
        CssBox child, string limit, double room, double? definiteCrossContentHeight, (double Min, double Max)? content,
        out double borderBoxWidth)
    {
        if (IsSizeByContent(limit)
            && TryGetTransferredSizeSuggestion(child, definiteCrossContentHeight, authorRatioCounts: false, out borderBoxWidth))
        {
            return true;
        }

        if (content is not { } known)
            return child.TryGetWidthByContent(limit, room, out borderBoxWidth);

        double? width = child.WidthByContent(limit, room, known.Min, known.Max);
        borderBoxWidth = width ?? 0;
        return width is not null;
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

        // Stacking the items has left the column as tall as they are, and a percentage height is read from
        // there for what refers to it (TryGetPercentageBlockSizeBasis): an item with `max-height: 30%`,
        // laid out again in a column with `height: 50%`, was held to 30% of the stack. Any other box that is held to
        // the height of its content is as tall as that until it is.
        if (Height.Contains('%') && (IsColumnFlexContainer() || !HasHeightLimitsByContent)
            && TryGetDefiniteMainAxisContentHeight() is { } mainSize)
        {
            Size = new SizeF(Size.Width, (float)ToBorderBoxHeight(mainSize));
        }

        if (!PerformFlexColumnLineLayout(g))
        {
            bool stretchChangedHeights = StretchFlexColumnItems(g);
            ApplyFlexColumnMainAxisSizing(g, stretchChangedHeights);
            AlignFlexColumnItems();
        }

        LayOutWhatWaitsInItems(g);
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
    /// The items flex into the container's main size, which is its <c>height</c> or a block size the
    /// box's own inset pair solves for, within its <c>min-height</c> and <c>max-height</c>, or without
    /// either what the items come to, within the same two. A <c>min-height</c> or a <c>max-height</c>
    /// alone used to be no size to flex into: on a page with <c>min-height: 100vh</c>, a header, a main
    /// part with <c>flex: 1</c> and a footer, the main part was as tall as its content and the footer
    /// right below it, where browsers have it at the bottom of the page.
    /// </para>
    /// <para>
    /// What such a main size is not is <b>definite</b>, and a percentage of it is <c>auto</c> (§9.8, see
    /// <see cref="_flexedHeightIsDefinite"/>). That is what css-flexbox/percentage-heights-003 is
    /// about: a box with <c>height: 100%</c>, in the item of a container with <c>min-height: 100%</c>
    /// and no height, has no height itself, and yet the item is as tall as the container.
    /// </para>
    /// <para>
    /// The row gap is placed either way. Block flow stacks the items touching, and the stack this
    /// pass rebuilds was the only place a gap went in, so a column that flexed nothing, and every
    /// column of <c>height: auto</c>, had none: three 16px items with a 10px row gap sat at 0, 16
    /// and 32 in a 48px container, where browsers put them at 0, 26 and 52 in a 68px one. A
    /// percentage gap resolves against the definite main size, and against zero without one.
    /// </para>
    /// <para>
    /// So are the items aligned in what flexing leaves. The stack was rebuilt from the top with
    /// nothing but the gap: in a column 100px tall, or at least that,
    /// <c>justify-content: center</c> left two 10px items at 0 and 10, where browsers put them at 40
    /// and 50, and <c>margin-top: auto</c> left the second at 10, where they put it at 90.
    /// </para>
    /// <para>
    /// Each flexed item is laid out again at its target height rather than resized in place,
    /// because a percentage-height descendant resolves against the item's used height — the
    /// <c>span { height: 100% }</c> the same test measures — and poking <c>Size</c> alone would
    /// leave it reading the pre-flex one. So is one that keeps its height and holds a percentage of it
    /// (<see cref="WillResolvePercentages"/>), and one that the layouts before have left something in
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

        double? definiteMain = TryGetDefiniteMainAxisContentHeight();
        var items = CollectFlexColumnItems();

        if (items.Count == 0)
            return;

        var line = new FlexColumnLine { Items = items };
        double rowGap = ResolveFlexColumnRowGap(definiteMain);

        // What waits in an item is laid out for the answer, but not in one that is laid out again for its percentages.
        bool flexes = definiteMain is not null || FlexesIntoItsLimits() || FlexesFromABasis()
            || items.Exists(child => child.NeedsLayoutAtItsHeight
                || child.IsHeldToContentWithoutItsHeight && ItemLaidOutAgainByAStretch() is null
                || MissesWidthOfItsRatio(child, GetFlexItemOuterHeight(child))
                || child.HasCaptionsBesideItsLimits
                || !child.WillResolvePercentages() && child.StillNeedsLayoutAtItsHeight(g, container: this));
        bool resolvesPercentages = !flexes && items.Exists(child => child.WillResolvePercentages());
        bool areFinishedLate = false;
        double mainSize = 0, contentSize = 0;

        foreach (var child in items)
        {
            if (definiteMain is null && child.LaidOutAtItsHeight && !child.WaitsForItsColumn
                && IsHeightOfContent(child.HeightOnThePage))
            {
                child.KeepContentHeight(child.Size.Width);
            }
        }

        if (flexes || resolvesPercentages)
            mainSize = ResolveFlexColumnMainSizes(g, [line], definiteMain, rowGap, out contentSize, flexes);
        else
            areFinishedLate = FinishFlexColumnItems(g, items);

        double used = FlexColumnLineLength(items, rowGap);

        // A column with neither a height nor limits is as tall as its items, and they are as block flow
        // stacked them, but for those that were laid out again since: they stand where a block would, with
        // their top margin in the bottom one of the item before.
        if (!flexes && !resolvesPercentages)
        {
            if (!itemHeightsChanged && !areFinishedLate && (rowGap <= 0 || items.Count < 2))
                return;

            mainSize = contentSize = used;
        }

        double freeSpace = mainSize - used;

        // Even an item that did not flex: an earlier sibling that did has moved everything after it,
        // and so has every gap before it.
        var mainAxis = new FlexAxis(ClientTop, used + freeSpace, StartIsFar: false, Reversed: false);
        double[] tops = ResolveFlexColumnItemTops(items, freeSpace, rowGap, mainAxis);

        for (int i = 0; i < items.Count; i++)
            MoveFlexItemTo(items[i], items[i].Location.X - items[i].RelativePositionOffset().X, tops[i]);

        // As tall as the items come to and the gaps between them, not down to where flexing or the free
        // space has put the last: that is the container's own height, which is settled after this, and
        // what it flexes from as an item of another column. An item the stretch changed the height of
        // moves nothing when it is the last one, but the container still has to grow around it, or,
        // where its text takes fewer lines then, to close up behind it.
        ActualBottom = ClientTop + Math.Max(0, contentSize) + ActualPaddingBottom + ActualBorderBottomWidth;
    }

    /// <summary>
    /// How long a line of <paramref name="items"/> down this column is: their outer heights and the gaps
    /// between them.
    /// </summary>
    private static double FlexColumnLineLength(List<CssBox> items, double rowGap)
    {
        double length = (items.Count - 1) * rowGap;

        foreach (var child in items)
            length += GetFlexItemOuterHeight(child);

        return length;
    }

    /// <summary>
    /// The gap between this column's items. A percentage is one of its main size, and nothing without a
    /// definite one.
    /// </summary>
    private double ResolveFlexColumnRowGap(double? definiteMain) =>
        ResolveFlexGap(RowGap, HeightForPercentages(definiteMain) ?? 0);

    /// <summary>
    /// Whether this column flex container, where it has no height, flexes its items into a <c>min-height</c>
    /// or a <c>max-height</c>, or the height that an aspect ratio gives it.
    /// </summary>
    private bool FlexesIntoItsLimits() =>
        !ResolveBlockSizeBounds().IsUnconstrained || TryGetContentHeightOfItsRatio(out _);

    /// <summary>
    /// Whether an item of this column flex container has a <c>flex-basis</c> of its own, which counts in
    /// what the items come to also where the column has neither a height nor limits.
    /// </summary>
    private bool FlexesFromABasis() =>
        Boxes.Exists(item => IsInFlowFlexItem(item) && HasFlexBasisOfItsOwn(item, percentageBase: null));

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
    /// CSS Flexbox §9.2, §9.4 and §9.7 over the lines of a column: each item's flex base size in
    /// the block axis, clamped to its hypothetical main size, and the target outer height that
    /// growing or shrinking into the container's main size then gives it, at which it is laid out.
    /// </summary>
    /// <returns>
    /// That main size: <paramref name="definiteMain"/> or, without one, what the items of the longest
    /// line come to, within the container's <c>min-height</c> and <c>max-height</c>.
    /// </returns>
    /// <remarks>
    /// <para>
    /// It is the container's, and so the same for every line of it (§9.2 step 4). In a column that wraps
    /// at a <c>max-height</c>, an item with <c>flex-grow: 1</c>, 30px tall and alone on its line, grows to
    /// the 40px of the line beside it.
    /// </para>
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
    /// <param name="definiteMain">The height the container has, its own or the one it is laid out at, or
    /// null where that comes from its items.</param>
    /// <param name="contentSize">What the items of the longest line come to before they flex: their
    /// hypothetical main sizes and the gaps between them.</param>
    /// <param name="flexes">Whether the column has anything to flex its items for. One that has not is here for the
    /// percentages in some of them, and leaves the others as they are where they keep their heights.</param>
    private double ResolveFlexColumnMainSizes(
        ILayoutEnvironment g, List<FlexColumnLine> lines, double? definiteMain, double rowGap, out double contentSize,
        bool flexes = true)
    {
        double? percentageBase = HeightForPercentages(definiteMain);

        contentSize = double.NegativeInfinity;

        foreach (var line in lines)
        {
            MeasureFlexColumnLine(g, line, percentageBase, rowGap);
            contentSize = Math.Max(contentSize, line.MainSize);
        }

        // Negative margins can make the items come to less than nothing.
        double mainSize = definiteMain ?? Math.Max(0, HeightAroundItsContent(contentSize));

        // With `height: 10px; min-height: fit-content`, there is room for the items, and none has to shrink.
        if (HasHeightLimitsByContent)
            mainSize = HoldToContentHeightLimits(mainSize, contentSize);

        foreach (var line in lines)
        {
            if (!ResolveFlexColumnLineHeights(g, line, mainSize, definiteMain is not null, percentageBase, rowGap, flexes))
                return contentSize;
        }

        return mainSize;
    }

    /// <summary>
    /// The first half of <see cref="ResolveFlexColumnMainSizes"/> for one line: its items' flex base sizes
    /// and hypothetical main sizes, and what the latter come to with the gaps between them.
    /// </summary>
    private static void MeasureFlexColumnLine(
        ILayoutEnvironment g, FlexColumnLine line, double? percentageBase, double rowGap)
    {
        int count = line.Items.Count;

        line.ContentHeights = new double?[count];
        line.FlexBases = new double[count];
        line.HypotheticalSizes = new double[count];
        line.MainSize = Math.Max(0, count - 1) * rowGap;

        for (int i = 0; i < count; i++)
        {
            line.FlexBases[i] = ResolveFlexItemBaseOuterHeight(
                g, line.Items[i], percentageBase, ref line.ContentHeights[i]);
            line.HypotheticalSizes[i] = ClampFlexColumnItemOuterHeight(
                g, line.Items[i], line.FlexBases[i], percentageBase, ref line.ContentHeights[i]);
            line.MainSize += line.HypotheticalSizes[i];
        }
    }

    /// <summary>
    /// The second half, for one measured line: flexes its items into the container's main size, and lays out
    /// those that are not as tall as that makes them.
    /// </summary>
    /// <param name="mainSizeIsDefinite">Whether the container has that height, and not from its items.</param>
    /// <param name="flexes">See <see cref="ResolveFlexColumnMainSizes"/>.</param>
    /// <returns><see langword="false"/> where that is left to a later layout
    /// (<see cref="LeavesItemsToALaterLayout"/>).</returns>
    private bool ResolveFlexColumnLineHeights(
        ILayoutEnvironment g, FlexColumnLine line, double mainSize, bool mainSizeIsDefinite, double? percentageBase,
        double rowGap, bool flexes)
    {
        var items = line.Items;
        int count = items.Count;
        var flexBases = line.FlexBases;
        var hypothetical = line.HypotheticalSizes;
        var contentHeights = line.ContentHeights;
        var targets = (double[])hypothetical.Clone();
        double gaps = Math.Max(0, count - 1) * rowGap;
        double freeSpace = mainSize - line.MainSize;

        if (Math.Abs(freeSpace) > 0.5)
        {
            bool growing = freeSpace > 0;
            var factors = new double[count];
            var weights = new double[count];
            var frozen = new bool[count];
            var violations = new double[count];

            for (int i = 0; i < count; i++)
            {
                factors[i] = growing ? ParseFlexFactor(items[i].FlexGrow, 0) : ParseFlexFactor(items[i].FlexShrink, 1);

                // §9.7: the shrink factor is scaled by the inner flex base size, so a large item
                // gives up more of the overflow than a small one with the same `flex-shrink`. The
                // flex base size here is an outer height, and the item's margins, borders and
                // padding do not make it give up more, as they do not in a row (FlexWeight).
                weights[i] = growing
                    ? factors[i]
                    : factors[i] * Math.Max(0, flexBases[i]
                        - items[i].ActualMarginTop - items[i].ActualMarginBottom
                        - items[i].ActualBorderTopWidth - items[i].ActualBorderBottomWidth
                        - items[i].ActualPaddingTop - items[i].ActualPaddingBottom);

                // §9.7 step 3: an item keeps its hypothetical main size when its flex factor is zero,
                // or when its min or max height has already clamped it the way the line flexes. Not
                // when it only has nothing to give up: an empty item's `flex-shrink` still counts
                // where those of the line are under 1 (LimitFreeSpaceByFlexFactors).
                frozen[i] = factors[i] <= 0
                    || (growing
                        ? flexBases[i] > hypothetical[i] + 0.01
                        : flexBases[i] < hypothetical[i] - 0.01);
            }

            if (!mainSizeIsDefinite && Array.Exists(frozen, isFrozen => !isFrozen) && LeavesItemsToALaterLayout())
                return false;

            double initialFreeSpace = 0;

            for (int pass = 0; pass < count; pass++)
            {
                double remaining = mainSize - gaps;
                double weightTotal = 0;
                double factorTotal = 0;

                for (int i = 0; i < count; i++)
                {
                    remaining -= frozen[i] ? targets[i] : flexBases[i];

                    if (!frozen[i])
                    {
                        weightTotal += weights[i];
                        factorTotal += factors[i];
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

        var laidOutAgain = new List<int>();
        bool haveTheirHeights = true;

        for (int i = 0; i < count; i++)
        {
            // A measured item's target can equal the content height it was measured at, which is
            // where an item held at its automatic minimum ends. It is still laid out without a height
            // then, and so is what is in it: a column with `height: 100px; max-height: 10px`, measured
            // at 10px, held a 100px item it had not flexed.
            bool hasItsHeight = !MissesFlexedHeight(items[i], targets[i])
                && (!flexes || HasContentLaidOutInItsHeight(
                    items[i], targets[i], percentageBase, measured: contentHeights[i] is not null));

            haveTheirHeights &= hasItsHeight;

            // Whether what is in the item needs that comes last, as what waits in it is laid out for the answer.
            if (!hasItsHeight || items[i].WillResolvePercentages() || MissesWidthOfItsRatio(items[i], targets[i])
                || items[i].StillNeedsLayoutAtItsHeight(g, container: this))
            {
                laidOutAgain.Add(i);
            }
        }

        // Also a column with a height, where its items have theirs, and are laid out again for what follows from it.
        if (laidOutAgain.Count > 0 && (!mainSizeIsDefinite || haveTheirHeights) && LeavesItemsToALaterLayout(haveTheirHeights))
            return haveTheirHeights;

        bool isDefinite = HasDefiniteMainSize();

        foreach (int i in laidOutAgain)
            LayoutFlexItemAtTargetHeight(g, items[i], targets[i], isDefinite || HasDefiniteFlexedHeight(items[i]));

        FinishFlexColumnItems(g, items);
        return true;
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
    /// Whether a column's item gets its width from the height it is flexed to, through an aspect ratio, and
    /// is not that wide yet.
    /// </summary>
    private static bool MissesWidthOfItsRatio(CssBox child, double targetOuterHeight) =>
        GetsItsWidthFromItsRatio(child)
        && Math.Abs(WidthFromItsRatio(child, Math.Max(0, targetOuterHeight
            - child.ActualMarginTop - child.ActualMarginBottom)) - child.Size.Width) > 0.1;

    /// <summary>
    /// <see cref="ClampFlexColumnItemBorderBoxHeight"/> over an <em>outer</em> height, since that
    /// is the currency §9.7 distributes free space in. That leaves the content no less than nothing, and
    /// a table no less than its rows take (CSS2.1 §17.5.3).
    /// </summary>
    private static double ClampFlexColumnItemOuterHeight(
        ILayoutEnvironment g, CssBox child, double outerHeight, double? percentageBase,
        ref double? contentHeight)
    {
        double marginHeight = child.ActualMarginTop + child.ActualMarginBottom;
        double borderBoxHeight = ClampFlexColumnItemBorderBoxHeight(
            g, child, Math.Max(0, outerHeight - marginHeight), percentageBase, ref contentHeight);
        double least = child.ToBorderBoxHeight(0);

        if (child.Display is CssConstants.Table or CssConstants.InlineTable)
        {
            contentHeight ??= MeasureFlexColumnItemContentBorderBoxHeight(g, child);
            least = Math.Max(least, contentHeight.Value);
        }

        return Math.Max(least, borderBoxHeight) + marginHeight;
    }

    /// <summary>
    /// CSS Flexbox §9.2 step 3 in the block axis: an item's flex base size, as an outer height.
    /// <c>flex-basis</c> when it names a length, the item's own definite <c>height</c> when it does
    /// not, and the block size its content produces when neither does.
    /// </summary>
    /// <remarks>
    /// That last is its content's alone: the item's <c>min-height</c> and <c>max-height</c> hold it to
    /// them after it (§9.7). It was the height the item had been laid out at, and in a 100px column
    /// an empty item with <c>flex-grow: 1</c> and <c>min-height: 34px</c> grew from those 34px, to 56px
    /// beside one with <c>flex-grow: 2</c>, where browsers have 34 and 66px.
    /// </remarks>
    private static double ResolveFlexItemBaseOuterHeight(
        ILayoutEnvironment g, CssBox child, double? percentageBase, ref double? contentHeight)
    {
        double marginHeight = child.ActualMarginTop + child.ActualMarginBottom;

        if (TryGetFlexBasisHeight(child, percentageBase, out double borderBoxHeight))
            return Math.Max(child.ToBorderBoxHeight(0), borderBoxHeight) + marginHeight;

        // Its longest line's: what is measured is how short its lines can be.
        if (child._lineLengths is { } lengths)
            return child.LineLengthInTheView(lengths) + marginHeight;

        contentHeight ??= MeasureFlexColumnItemContentBorderBoxHeight(g, child);
        return (HeightFromItsRatio(child) ?? contentHeight.Value) + marginHeight;
    }

    /// <summary>
    /// The border-box height that an aspect ratio gives an item of a column at its width, from which it
    /// flexes where nothing else gives it one (CSS Flexbox §9.2 step 3B), or null.
    /// </summary>
    /// <remarks>
    /// <para>
    /// That is before its content makes a box taller, or a <c>min-height</c> or <c>max-height</c> an image:
    /// one of 50px by 40px flexes from 40px with <c>min-height: 100px</c>, too. An image without a width
    /// keeps its ratio within those limits, so its width does not say. Nor does that of a column with
    /// nothing in it but a box with a ratio and a <c>height</c>, from which it should have got one.
    /// </para>
    /// <para>
    /// A box as wide as its content does flex from within those limits: they hold its width, too, through
    /// the ratio (CSS Sizing 4 §5.1). A 20px wide one with a ratio of 1 and <c>min-height: 100px</c> is
    /// 100px wide, and flexes from 100px.
    /// </para>
    /// </remarks>
    private static double? HeightFromItsRatio(CssBox child)
    {
        if (child.IsLaidOutOnItsSide)
            return null;

        bool isAsWideAsItsContent = IsAutoSize(child.Width) && !IsStretchedAcrossItsColumn(child);

        if (child.TryGetNaturalReplacedSize(out SizeF natural))
        {
            double contentHeight = child.ActualBottom - child.Location.Y - child.ToBorderBoxHeight(0);

            // It has that height already where neither limit has held it.
            if (child.ClampToContentHeightBounds(contentHeight - 0.1) < contentHeight
                && child.ClampToContentHeightBounds(contentHeight + 0.1) > contentHeight)
            {
                return null;
            }

            if (!isAsWideAsItsContent)
                return TryGetColumnTransferredSizeSuggestion(child, out double transferred) ? transferred : null;

            child.ResolveReplacedContentSize(
                natural, child.PercentageSizeBasisWidth(), out _, out double height, ignoresHeightLimits: true);
            return child.ToBorderBoxHeight(height);
        }

        if (IsVerticalWritingMode(child.WritingMode)
            || !TryParseAspectRatio(child.AspectRatio, out double ratio) || ratio <= 0)
        {
            return null;
        }

        bool hasWidth = child.TryResolveAspectRatioBlockHeight(out double fromWidth);

        if (isAsWideAsItsContent)
        {
            double contentHeight = hasWidth ? fromWidth - child.ToBorderBoxHeight(0) : 0;
            return child.ToBorderBoxHeight(child.ClampToContentHeightBounds(contentHeight));
        }

        if (hasWidth)
            return fromWidth;

        return IsStretchedAcrossItsColumn(child) && TryGetSpecifiedBlockSizeSuggestion(child, null, out double specified)
            ? specified
            : null;
    }

    /// <summary>
    /// The border-box height an item of a column flexes from: that of its <c>flex-basis</c> or, where that is
    /// <c>auto</c>, of its <c>height</c>. Not where neither is one, and it flexes from its content's.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A percentage of a container whose height comes from its items is <c>content</c> (CSS Flexbox
    /// §7.2.3). In a <c>column-reverse</c> it was taken of what the items came to: with
    /// <c>flex: 0 0 100%</c>, as the full-width columns of a grid framework have it, each of two
    /// items was as tall as both.
    /// </para>
    /// <para>
    /// The captions of a table are in neither, and come on top.
    /// </para>
    /// </remarks>
    private static bool TryGetFlexBasisHeight(CssBox child, double? percentageBase, out double borderBoxHeight)
    {
        if (OwnFlexBasis(child) is not { } basis)
            return TryGetSpecifiedBlockSizeSuggestion(child, percentageBase, out borderBoxHeight);

        borderBoxHeight = 0;

        if (basis.Equals("content", StringComparison.OrdinalIgnoreCase)
            || IsIntrinsicSizingHeightKeyword(basis)
            || IsPercentageOfNothing(basis, percentageBase))
        {
            return false;
        }

        borderBoxHeight = child.CaptionsHeight + child.ResolveSpecifiedHeightToBorderBox(
            ParseFlexLengthOrZero(child, basis, percentageBase ?? 0));
        return true;
    }

    /// <summary>The <c>flex-basis</c> of an item of a column, or null where that is <c>auto</c>.</summary>
    private static string? OwnFlexBasis(CssBox child) =>
        child.UsedFlexBasis(isWidth: false) is { Length: > 0 } basis
        && !basis.Equals("auto", StringComparison.OrdinalIgnoreCase)
            ? basis
            : null;

    /// <summary>
    /// Whether an item of a column flexes from another height than the one it is stacked at: from the length
    /// its <c>flex-basis</c> gives it, or from its content's where it has a <c>height</c> of its own.
    /// </summary>
    private static bool HasFlexBasisOfItsOwn(CssBox child, double? percentageBase) =>
        OwnFlexBasis(child) is not null
        && (TryGetFlexBasisHeight(child, percentageBase, out _)
            || TryGetSpecifiedBlockSizeSuggestion(child, percentageBase, out _));

    /// <summary>
    /// Whether the height an item of a column is flexed to is definite where the column's own is not, as
    /// browsers have it: where the item flexes from a length, or has an <c>aspect-ratio</c>. And that of an
    /// item with vertical text always is, which is as long as its lines (§9.8).
    /// </summary>
    private static bool HasDefiniteFlexedHeight(CssBox child) =>
        child.IsLaidOutOnItsSide
        || TryGetFlexBasisHeight(child, percentageBase: null, out _)
        || TryParseAspectRatio(child.AspectRatio, out double ratio) && ratio > 0;

    /// <summary>
    /// Whether the height of this column flex container is definite, and its items' are by that (CSS Flexbox §9.8).
    /// One that comes from the items is, too, where the column's row stretches it, or where the column is an item of
    /// another that has a definite height or flexes it from a length (<see cref="HasDefiniteFlexedHeight"/>). So is the one
    /// that an aspect ratio gives it, even if the items make it taller.
    /// </summary>
    private bool HasDefiniteMainSize() =>
        TryGetContentHeightOfItsRatio(out _)
        || (_flexedHeightIsDefinite
            ?? (TryGetDefiniteMainAxisContentHeight() is not null || IsStretchedByItsRow()
                || IsColumnItem() && (HasDefiniteFlexedHeight(this) || ParentBox!.HasDefiniteMainSize())));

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
    /// <c>min-height</c> or <c>max-height</c> in percent is no limit then (CSS2.1 §10.7), but for the lines of vertical
    /// text (<see cref="TryGetLineLengthInAnAutoHeight"/>).</param>
    private static double ClampFlexColumnItemBorderBoxHeight(
        ILayoutEnvironment g, CssBox child, double borderBoxHeight, double? percentageBase,
        ref double? contentHeight)
    {
        double? measured = contentHeight;

        double ContentHeight() => measured ??= MeasureFlexColumnItemContentBorderBoxHeight(g, child);

        double? limitBase = percentageBase;

        if (limitBase is null && child.IsTurnedInItsContainingBlock() && child.TryGetLineLengthInAnAutoHeight(out double length))
            limitBase = length;

        // The maximum, which caps the automatic minimum below too.
        double? maxBorderBoxHeight = null;

        if (!string.IsNullOrEmpty(child.MaxHeight) && !child.MaxHeight.Equals("none", StringComparison.OrdinalIgnoreCase)
            && !IsPercentageOfNothing(child.MaxHeight, limitBase))
        {
            // An intrinsic `max-height` is a content measurement, not a length: parsing it as one
            // yields 0 and caps the item at nothing.
            double maxHeight = IsIntrinsicSizingHeightKeyword(child.MaxHeight)
                ? ContentHeight()
                : child.ResolveSpecifiedHeightToBorderBox(
                    ParseFlexLengthOrZero(child, child.MaxHeight, limitBase ?? 0));

            if (borderBoxHeight > maxHeight)
                borderBoxHeight = maxHeight;

            maxBorderBoxHeight = maxHeight;
        }

        if (HasAutomaticMinHeight(child))
        {
            if (IsScrolled(child.OverflowY))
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
            && !IsPercentageOfNothing(child.MinHeight, limitBase))
        {
            bool goesByContent = IsIntrinsicSizingHeightKeyword(child.MinHeight);
            double minHeight = goesByContent
                ? ContentHeight()
                : child.ResolveSpecifiedHeightToBorderBox(
                    ParseFlexLengthOrZero(child, child.MinHeight, limitBase ?? 0));

            // Where that is the height by a ratio, from a width that the item has by its height, the maximum holds it, too (see
            // HoldToHeightLimits).
            if (goesByContent && maxBorderBoxHeight is { } most && GetsItsWidthFromItsRatio(child))
                minHeight = Math.Min(minHeight, most);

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
            .ToContentBoxBounds(child.WidthBoundsOnThePage(), inlineEdges)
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

    /// <summary>The border-box width around a content width, as <see cref="ToBorderBoxHeight"/> has it for heights.</summary>
    private protected double ToBorderBoxWidth(double contentWidth) =>
        contentWidth + ActualPaddingLeft + ActualPaddingRight + ActualBorderLeftWidth + ActualBorderRightWidth;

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

        borderBoxHeight = child.CaptionsHeight + child.ResolveSpecifiedHeightToBorderBox(
            ParseFlexLengthOrZero(child, height, percentageBase ?? 0));
        return true;
    }

    /// <summary>
    /// CSS Flexbox §4.5 <em>content size suggestion</em> in the block axis: the border-box height
    /// the item's content alone produces, measured by laying it out with its own <c>height</c>
    /// declaration suppressed, before its <c>min-height</c> and <c>max-height</c> hold it to them.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An item that declares no height, or <c>fit-content</c> or another that is that of its content, needs no
    /// measurement at all — block flow has already produced exactly this number, and the box is left untouched.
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
        // Its lines can be as short as its longest word, however long they were laid out.
        if (child._lineLengths is { Shortest: var shortest })
            return shortest;

        string height = child.SpecifiedHeight;

        if (!child.WaitsForItsColumn
            && (IsHeightOfContent(height) || child.HeightPercentageResolvesToAuto()))
        {
            return child.LaidOutContentHeight();
        }

        if (child.TryGetContentHeight(out double known))
            return known;

        var stated = child.StatedSizes;
        double borderBoxWidth = child.Size.Width;

        child.StateBorderBoxWidth(borderBoxWidth);
        child.StateHeight(CssConstants.Auto);
        child._columnItemLayout = ColumnItemLayout.Measure;
        child._isMeasuredForItsColumn = !IsIntrinsicSizingHeightKeyword(height);
        child.PerformLayout(g);
        child._isMeasuredForItsColumn = false;
        child._columnItemLayout = ColumnItemLayout.Stack;
        child.StatedSizes = stated;
        child.KeepContentHeight(borderBoxWidth);

        return child.LaidOutContentHeight();
    }

    /// <summary>
    /// The border-box height that its content gave this item of a column in its last layout, before its
    /// <c>min-height</c> and <c>max-height</c> held it to them.
    /// </summary>
    private double LaidOutContentHeight()
    {
        double height = ActualBottom - Location.Y;

        // A grid's `min-height` is its content's height, too, where it has rows that stretch to it.
        if (HeightBeforeItsLimits is { } before && !(before < height && StretchesItsRows()))
            height = before;

        return Math.Max(0, height);
    }

    /// <summary>
    /// Whether this is a grid with rows that stretch to a <c>min-height</c>: those sized <c>auto</c>, unless
    /// <c>align-content</c> aligns them instead (CSS Grid 2 §12.8).
    /// </summary>
    private bool StretchesItsRows() =>
        Display is "grid" or "inline-grid"
        && NormalizeBoxAlignment(AlignContent) is "" or "auto" or "normal" or "stretch"
        && (IsNoneOrEmptyTemplate(GridTemplateRows) || GridTemplateRows.Contains("auto", StringComparison.OrdinalIgnoreCase))
        && Boxes.Exists(IsInFlowFlexItem);

    /// <summary>The height of an item of a column without one of its own, and the widths it and the column had.</summary>
    /// <param name="IsWithinLimits">Whether that is within the limits the item had then.</param>
    private sealed record ContentHeight(
        long LayoutPass, double Width, double ColumnWidth, double Height, bool IsWithinLimits);

    private ContentHeight? _contentHeight;

    /// <summary>
    /// Keeps the height this item of a column has just been laid out at, <paramref name="width"/> wide and
    /// without a height of its own, for <see cref="TryGetContentHeight"/>.
    /// </summary>
    private void KeepContentHeight(double width)
    {
        bool isWithinLimits = HeightBeforeItsLimits is null || StretchesItsRows();

        _contentHeight = isWithinLimits && !HeightBoundsOnThePage().IsUnconstrained
            ? null
            : new(LayoutPass, width, ParentBox!.Size.Width, LaidOutContentHeight(), isWithinLimits);
    }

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
            && (!kept.IsWithinLimits || HeightBoundsOnThePage().IsUnconstrained);
    }

    private sealed class FlexColumnLine
    {
        public List<CssBox> Items { get; init; } = [];

        /// <summary>Sum of the items' outer heights and the gaps between them.</summary>
        public double MainSize { get; set; }

        /// <summary>The line's extent across the inline axis.</summary>
        public double CrossSize { get; set; }

        /// <summary>
        /// The items' flex base sizes as outer heights (CSS Flexbox §9.2 step 3), as the line was last
        /// measured (<see cref="MeasureFlexColumnLine"/>).
        /// </summary>
        public double[] FlexBases { get; set; } = [];

        /// <summary>Their hypothetical main sizes: those, held to the items' min and max heights.</summary>
        public double[] HypotheticalSizes { get; set; } = [];

        /// <summary>
        /// Their §4.5 content size suggestions, memoized where one was asked for: reading it lays an item
        /// out again, and each clamp of an item reads it.
        /// </summary>
        public double?[] ContentHeights { get; set; } = [];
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
    /// The lines are broken at the container's <c>height</c> or, without one, at its <c>max-height</c>
    /// (<see cref="FlexColumnLineLimit"/>). It is then as tall as the longest of them, within its limits,
    /// and flexes and aligns the items of each in that. They all used to stay on one line there, which ran
    /// out of the container: with <c>max-height: 50px</c>, two 40px items were at 0 and 40, where browsers
    /// put them side by side in a 40px column. Without a <c>max-height</c> either, nothing breaks a line.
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

        bool reverse = IsReversedColumn();
        bool wrap = FlexWrap is "wrap" or "wrap-reverse";
        double? definiteMain = TryGetDefiniteMainAxisContentHeight();
        double rowGap = ResolveFlexColumnRowGap(definiteMain);
        double columnGap = ResolveFlexGap(ColumnGap, contentWidth);

        var lines = CollectFlexColumnLines(g, items, definiteMain, rowGap);

        bool lineFillsContainer = !wrap
            || (NormalizeBoxAlignment(AlignContent) is "" or "auto" or "normal" or "stretch"
                && !items.Exists(child => OuterWidthInItsLine(g, child, definiteMain) > contentWidth));

        if (lines.Count == 1 && !reverse && lineFillsContainer)
            return false;

        using var trace = LayoutWorkTrace.Measure(LayoutWorkTrace.Ops.Flex);

        var crossAxis = FlexColumnCrossAxis(contentWidth);
        ResolveFlexColumnLineCrossSizes(
            g, lines, wrap, definiteMain, crossAxis, columnGap, out double lineOffset, out double lineGap);
        FlexBaselineItem = lines[crossAxis.Reversed ? ^1 : 0].Items[reverse ? ^1 : 0];

        StretchFlexColumnLineItems(g, lines);

        // Each line is laid out against the container's own main size: that is what an item's `flex-grow`
        // share and `justify-content`'s free space are measured from.
        double mainSize = ResolveFlexColumnMainSizes(g, lines, definiteMain, rowGap, out double contentSize);

        foreach (var line in lines)
        {
            line.MainSize = FlexColumnLineLength(line.Items, rowGap);
            PlaceFlexColumnLineItems(line, mainSize - line.MainSize,
                rowGap, reverse, crossAxis, crossAxis.NearEdge(lineOffset, line.CrossSize));

            lineOffset += line.CrossSize + lineGap;
        }

        // This pass owns the container's in-flow content extent now: without this the block flow's
        // one-item-per-line stack would still be the height reported, which for a wrapped
        // container is every line's content added up rather than the tallest line's.
        double usedMain = Math.Max(0,
            HasHeightLimitsByContent ? contentSize : Math.Min(definiteMain ?? contentSize, contentSize));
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
    /// CSS Flexbox §9.3: the most that a line of this column flex container has room for, where it breaks
    /// its items into lines: <paramref name="definiteMain"/>, the height it has, or without one the most it
    /// can have, its <c>max-height</c> or a larger <c>min-height</c>. Infinite without a <c>max-height</c>
    /// either, and where the container does not wrap.
    /// </summary>
    private double FlexColumnLineLimit(double? definiteMain) =>
        FlexWrap is "wrap" or "wrap-reverse"
            ? definiteMain ?? HeightItsRatioBreaksLinesAt() ?? ClampToContentHeightBounds(double.PositiveInfinity)
            : double.PositiveInfinity;

    /// <summary>
    /// CSS Flexbox §9.3 step 5: collects the items into flex lines, breaking before an item that
    /// would not fit in the main size still available on the current line
    /// (<see cref="FlexColumnLineLimit"/>).
    /// </summary>
    /// <param name="definiteMain">The height the container has, or null where that comes from its items.
    /// Percentages refer to it, or to that of an aspect ratio, and not to a <c>max-height</c>.</param>
    private List<FlexColumnLine> CollectFlexColumnLines(
        ILayoutEnvironment g, List<CssBox> items, double? definiteMain, double rowGap)
    {
        var lines = new List<FlexColumnLine>();
        var current = new FlexColumnLine();
        double limit = FlexColumnLineLimit(definiteMain);
        double? percentageBase = HeightForPercentages(definiteMain);

        foreach (var child in items)
        {
            double outerHeight = double.IsPositiveInfinity(limit)
                ? GetFlexItemOuterHeight(child)
                : HypotheticalOuterHeight(g, child, percentageBase);

            if (current.Items.Count > 0 && current.MainSize + rowGap + outerHeight > limit + 0.5)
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
    /// The hypothetical main size (CSS Flexbox §9.3) of an item of a column, with its margins: it is stacked at
    /// that unless its <c>flex-basis</c> says otherwise.
    /// </summary>
    private static double HypotheticalOuterHeight(ILayoutEnvironment g, CssBox child, double? percentageBase)
    {
        if (!HasFlexBasisOfItsOwn(child, percentageBase))
            return GetFlexItemOuterHeight(child);

        double? contentHeight = null;
        double flexBase = ResolveFlexItemBaseOuterHeight(g, child, percentageBase, ref contentHeight);
        return ClampFlexColumnItemOuterHeight(g, child, flexBase, percentageBase, ref contentHeight);
    }

    /// <summary>
    /// CSS Flexbox §9.4 step 8 and §9.6 step 15/16: sizes each line across the cross (inline) axis
    /// — the widest item's margin box — and then distributes the container's leftover cross space
    /// per <c>align-content</c>. The one line of a container that does not wrap is as wide as the
    /// container, whatever is in it (step 15).
    /// </summary>
    private void ResolveFlexColumnLineCrossSizes(
        ILayoutEnvironment g, List<FlexColumnLine> lines, bool wrap, double? definiteMain, FlexAxis crossAxis,
        double columnGap, out double lineOffset, out double lineGap)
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
                cross = Math.Max(cross, OuterWidthInItsLine(g, child, definiteMain));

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
    /// How wide an item makes its line in this column, which wraps, with its margins. One that gets its width from
    /// its height by an aspect ratio (<see cref="GetsItsWidthFromItsRatio"/>) has been laid out as wide as its
    /// content, and is as wide as its hypothetical height makes it.
    /// </summary>
    private double OuterWidthInItsLine(ILayoutEnvironment g, CssBox child, double? definiteMain)
    {
        double width = child.Size.Width;

        if (GetsItsWidthFromItsRatio(child))
        {
            double height = HypotheticalOuterHeight(g, child, HeightForPercentages(definiteMain));
            width = WidthFromItsRatio(child, Math.Max(0, height - child.ActualMarginTop - child.ActualMarginBottom));
        }

        return width + child.ActualMarginLeft + child.ActualMarginRight;
    }

    /// <summary>
    /// CSS Flexbox §9.4 step 11 for the lines of a column: stretches each <c>auto</c>-width item
    /// across its line's cross size.
    /// </summary>
    /// <remarks>
    /// Before the items are flexed, as in the single-line pass, because an item's height, which it flexes
    /// from, can change with its width; and a column among the items leaves its own passes to the layout
    /// that stretches it (<see cref="WillStretchColumnItem"/>), and has no row gaps before. Flexed from
    /// the height it had without them, one with a 10px gap was 10px too short. The main-axis half is
    /// <see cref="ResolveFlexColumnMainSizes"/>, shared with that pass so a wrapped container flexes
    /// by the same rules an unwrapped one does.
    /// </remarks>
    private void StretchFlexColumnLineItems(ILayoutEnvironment g, List<FlexColumnLine> lines)
    {
        double longest = double.NegativeInfinity;

        foreach (var line in lines)
            longest = Math.Max(longest, line.MainSize);

        foreach (var line in lines)
        {
            _stackedLine = (line.MainSize, longest);

            foreach (var child in line.Items)
            {
                if (ShouldStretchFlexColumnItemAcrossLine(child, line.CrossSize) && !WaitsAcrossItsLine(child, line.CrossSize))
                    LayoutFlexItemAtTargetWidth(g, child, line.CrossSize);
            }
        }

        _stackedLine = null;
    }

    /// <summary>
    /// CSS Flexbox §9.4 step 11 on the axis a column container crosses: whether an item's
    /// <c>auto</c> cross size should be stretched to its line.
    /// </summary>
    /// <remarks>
    /// The one line of a container that does not wrap is as wide as the container, whatever is in it
    /// (step 15), and so is an item stretched across it, whose content overflows it where that is
    /// wider. Line layout makes an item no narrower than its content, and it stayed that wide. A
    /// container with vertical text is laid out on its side together with its items, and does the same.
    /// </remarks>
    private bool ShouldStretchFlexColumnItemAcrossLine(CssBox child, double lineCrossSize)
    {
        if (!IsStretchedAcrossFlexColumn(child))
            return false;

        double room = lineCrossSize - child.Size.Width - child.ActualMarginLeft - child.ActualMarginRight;
        bool narrows = FlexWrap is not ("wrap" or "wrap-reverse");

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
    internal bool IsLaidOutOnItsSide =>
        IsVerticalWritingMode(WritingMode) && VerticalFlowPrototype.Enabled
        && ParentBox is { } parent && !IsVerticalWritingMode(parent.WritingMode);

    /// <summary>
    /// The width and the height this box declares, as they are on the page (<see cref="IsLaidOutOnItsSide"/>). In a container
    /// with vertical text, which is laid out on its side with this box, they are those the two are laid out with.
    /// </summary>
    /// <remarks>
    /// To state another one for a layout, there is <see cref="StateWidth"/>. <see cref="CssBoxProperties.Width"/> always sets
    /// the width, but gives the height of vertical text.
    /// </remarks>
    private string WidthOnThePage => IsLaidOutOnItsSide ? Height : Width;

    /// <inheritdoc cref="WidthOnThePage"/>
    private string HeightOnThePage => IsLaidOutOnItsSide ? Width : Height;

    /// <summary><see cref="WidthOnThePage"/> and <see cref="HeightOnThePage"/> as the author gave them.</summary>
    private string SpecifiedWidthOnThePage => IsLaidOutOnItsSide ? SpecifiedHeight : SpecifiedWidth;

    /// <inheritdoc cref="SpecifiedWidthOnThePage"/>
    private string SpecifiedHeightOnThePage => IsLaidOutOnItsSide ? SpecifiedWidth : SpecifiedHeight;

    /// <summary>
    /// The limits of <see cref="WidthOnThePage"/>, those of the height where that is given for it
    /// (<see cref="CssBoxProperties.FrameMinWidth"/>).
    /// </summary>
    /// <remarks>
    /// One that goes by the content, as <c>max-content</c>, is none across the lines of vertical text. How wide they are side
    /// by side, only layout tells, and the length of the lines is not it: an item of a flex row with <c>width: 50px;
    /// min-width: max-content</c> was as wide as its text is high.
    /// </remarks>
    internal string MinWidthOnThePage =>
        !IsLaidOutOnItsSide ? FrameMinWidth : IsSizeByContent(MinWidth) ? "0" : MinWidth;

    /// <inheritdoc cref="MinWidthOnThePage"/>
    internal string MaxWidthOnThePage =>
        !IsLaidOutOnItsSide ? FrameMaxWidth : IsSizeByContent(MaxWidth) ? "none" : MaxWidth;

    /// <summary>The limits of <see cref="HeightOnThePage"/>, as <see cref="MinWidthOnThePage"/> has those of the width.</summary>
    private string MinHeightOnThePage => IsLaidOutOnItsSide ? MinHeight : FrameMinHeight;

    /// <inheritdoc cref="MinHeightOnThePage"/>
    private string MaxHeightOnThePage => IsLaidOutOnItsSide ? MaxHeight : FrameMaxHeight;

    /// <summary>
    /// Whether those are the limits of the other side: whether the container is laid out on its side with this box.
    /// </summary>
    private bool HasLimitsTurnedWithItsContainer => HasTurnedLimits() && !IsLaidOutOnItsSide;

    /// <summary>
    /// Whether the author gave the box the minimum that <see cref="MinWidthOnThePage"/> or <see cref="MinHeightOnThePage"/> is.
    /// </summary>
    private bool IsMinWidthOnThePageSpecified =>
        HasLimitsTurnedWithItsContainer ? IsMinHeightSpecified : IsMinWidthSpecified;

    /// <inheritdoc cref="IsMinWidthOnThePageSpecified"/>
    private bool IsMinHeightOnThePageSpecified =>
        HasLimitsTurnedWithItsContainer ? IsMinWidthSpecified : IsMinHeightSpecified;

    /// <summary>
    /// What the limits of <see cref="WidthOnThePage"/> and of <see cref="HeightOnThePage"/> come to, as
    /// <see cref="ResolveInlineSizeBounds"/> and <see cref="ResolveBlockSizeBounds"/> have them for the sizes the box is laid
    /// out with.
    /// </summary>
    private ReplacedBoxSizing.Bounds WidthBoundsOnThePage(double? percentBasis = null) =>
        IsLaidOutOnItsSide && HasTurnedLimits() ? ResolveBlockSizeBounds(percentBasis) : ResolveInlineSizeBounds(percentBasis);

    /// <inheritdoc cref="WidthBoundsOnThePage"/>
    private ReplacedBoxSizing.Bounds HeightBoundsOnThePage(double? percentBasis = null) =>
        IsLaidOutOnItsSide && HasTurnedLimits() ? ResolveInlineSizeBounds(percentBasis) : ResolveBlockSizeBounds(percentBasis);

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

        item._isMeasuredForItsColumn = WillLayOutColumnItemAgain(item);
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
    /// it declares, or its longest line's, within its limits.
    /// </summary>
    private double LineLengthInAColumn((double Shortest, double Longest) lengths)
    {
        if (!TryGetSpecifiedBlockSizeSuggestion(this, percentageBase: null, out double height))
            height = LineLengthInTheView(lengths);

        double edges = ToBorderBoxHeight(0);
        return edges + ToContentBoxBounds(HeightBoundsOnThePage(), edges).Clamp(height - edges);
    }

    /// <summary>The longest of its lines, no taller than the view (CSS Writing Modes 4 §7.3).</summary>
    private double LineLengthInTheView((double Shortest, double Longest) lengths) =>
        Math.Min(lengths.Longest, Math.Max(lengths.Shortest, LayoutEnvironment?.ViewportSize.Height ?? lengths.Longest));

    private static bool IsAutoSize(string size) => string.IsNullOrEmpty(size) || size == CssConstants.Auto;

    /// <summary>Whether <paramref name="height"/> is that of what is in a box: <c>auto</c>, or <c>fit-content</c> and the like.</summary>
    internal static bool IsHeightOfContent(string height) => IsAutoSize(height) || IsIntrinsicSizingHeightKeyword(height);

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
    /// <param name="heightIsDefinite">Whether percentages in the item resolve against the target height
    /// (see <see cref="_flexedHeightIsDefinite"/>).</param>
    /// <param name="isFirstLayout">Whether the item has no width to keep yet.</param>
    /// <param name="isFinal">Whether the item keeps the height it has, where it is given none here: a column can
    /// still flex one that it lays out at the width of its line.</param>
    private static void LayoutFlexItemAtTargetSize(
        ILayoutEnvironment g, CssBox child, double? targetOuterWidth, double? targetOuterHeight,
        bool heightIsDefinite = true, bool isFirstLayout = false, bool isFinal = false)
    {
        // The lines of vertical text are as long as its box is tall, and block layout makes them as long as
        // the column is wide unless the box has a height.
        if (targetOuterHeight is null && child._lineLengths is { } lengths)
            targetOuterHeight = child.LineLengthInAColumn(lengths) + child.ActualMarginTop + child.ActualMarginBottom;

        double? borderBoxHeight = targetOuterHeight is { } outerHeight
            ? Math.Max(0, outerHeight - child.ActualMarginTop - child.ActualMarginBottom)
            : null;
        double? borderBoxWidth = targetOuterWidth is { } outerWidth
            ? Math.Max(0, outerWidth - child.ActualMarginLeft - child.ActualMarginRight)
            : isFinal || !isFirstLayout && (FillsItsContainerWhenLaidOutAsABlock(child) || IsStretchedAcrossItsColumn(child))
                ? child.Size.Width
                : GetsItsWidthFromItsRatio(child) ? WidthFromItsRatio(child, borderBoxHeight ?? 0) : null;

        // An item of a column that is as wide as its content gets another width where an image in it does.
        bool fitsItsContent = targetOuterWidth is null && borderBoxHeight is not null && heightIsDefinite
            && child.HoldsUnresolvedPercentages && HoldsWidthsFromTheHeightOf(child)
            && FillsItsContainerWhenLaidOutAsABlock(child) && !IsStretchedAcrossItsColumn(child);

        var stated = child.StatedSizes;

        if (fitsItsContent)
            child.StateWidth("fit-content");
        else if (borderBoxWidth is { } width)
            child.StateBorderBoxWidth(width);

        if (borderBoxHeight is { } height)
            child.StateBorderBoxHeight(height);

        child._columnItemLayout = isFinal || targetOuterHeight is not null ? ColumnItemLayout.Finish : ColumnItemLayout.Stack;
        double? heightBeforeItsLimits = child.HeightBeforeItsLimits;

        child._flexedHeightIsDefinite = borderBoxHeight is not null ? heightIsDefinite : null;
        child.PerformLayout(g);
        child._columnItemLayout = ColumnItemLayout.Stack;
        child._flexedHeightIsDefinite = null;

        child.StatedSizes = stated;

        if (borderBoxHeight is not null)
            child.HeightBeforeItsLimits = heightBeforeItsLimits;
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
    /// height the layouts before have found, or, for the percentages in it, as tall as those have made it
    /// (<see cref="WillResolvePercentages"/>). Were each of these to finish the grids in the item, one nested in
    /// ten others with a <c>flex: 1</c> item around each would be laid out over 1,000 times.
    /// </remarks>
    private bool IsLaidOutAgainByItsColumn => _columnItemLayout switch
    {
        ColumnItemLayout.Measure => true,
        ColumnItemLayout.Finish => false,
        _ => !IsFlowedWithItsContainer && ParentBox is { } container
            && (container.IsFindingItsLines || container.MayStretchColumnItem(this) || container.MayFlexColumnItem(this)
                || WillResolvePercentages()),
    };

    /// <summary>
    /// The same for the row flex container this item is in, which lays it out again at the height it stretches it to
    /// (<see cref="WillStretchRowItem"/>).
    /// </summary>
    private bool IsLaidOutAgainByItsRow =>
        _columnItemLayout != ColumnItemLayout.Finish && !IsFlowedWithItsContainer && ParentBox is { } container
        && container.WillStretchRowItem(this);

    /// <summary>
    /// Whether this column flex container can give <paramref name="item"/> another height than it has by its
    /// content: by a <c>flex-basis</c>, or where the container has a height, a <c>min-height</c> or a
    /// <c>max-height</c>, or its row stretches it, by growing or shrinking it. One with
    /// a <c>height</c> is laid out without that, too, to find its automatic minimum
    /// (<see cref="ClampFlexColumnItemBorderBoxHeight"/>).
    /// </summary>
    private bool MayFlexColumnItem(CssBox item)
    {
        if (!IsColumnFlexContainer() || IsVerticalWritingMode(WritingMode) || !IsInFlowFlexItem(item))
            return false;

        string? basis = item.UsedFlexBasis(isWidth: false);

        if (IsGiven(basis) || GetsASizeFromItsRatio(item))
            return true;

        return (IsPercentage(basis) || IsGiven(item.Height) || IsPercentage(item.Height)
                || ParseFlexFactor(item.FlexGrow, 0) > 0
                || ParseFlexFactor(item.FlexShrink, 1) > 0 && !item.IsAsTallAsItsContentAtLeast)
            && (TryGetDefiniteMainAxisContentHeight() is not null || FlexesIntoItsLimits() || IsStretchedByItsRow());
    }

    /// <summary>
    /// Whether this item of a column flex container has the automatic minimum height (CSS Flexbox §4.5), and
    /// nothing makes that less than the height of its content.
    /// </summary>
    private bool IsAsTallAsItsContentAtLeast =>
        !IsMinHeightSpecified && !IsScrolled(OverflowY) && (string.IsNullOrEmpty(Height) || Height == CssConstants.Auto);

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
        definite ??= HeightForPercentages(null);
        contentHeight = definite ?? 0;
        return definite is not null;
    }

    /// <summary>
    /// Whether an aspect ratio gives <paramref name="child"/>, an item of a column, one of its sizes from the other:
    /// not a table, which has those its own layout gives it, nor a replaced box, which has settled both.
    /// </summary>
    private static bool IsSizedByItsRatio(CssBox child) =>
        !IsVerticalWritingMode(child.WritingMode)
        && child.Display is not (CssConstants.Table or CssConstants.InlineTable)
        && TryParseAspectRatio(child.AspectRatio, out double ratio) && ratio > 0
        && !child.TryGetNaturalReplacedSize(out _);

    /// <summary>
    /// Whether nothing but an aspect ratio gives <paramref name="child"/>, an item of a column, its width: it
    /// has none of its own, or one by its content, as <c>max-content</c>, and the column does not stretch it.
    /// </summary>
    private static bool GetsItsWidthFromItsRatio(CssBox child) =>
        (IsAutoSize(child.Width) || IsIntrinsicSizingWidthKeyword(child.Width))
        && IsSizedByItsRatio(child) && !IsStretchedAcrossItsColumn(child);

    /// <summary>
    /// Whether an aspect ratio may have a column lay <paramref name="child"/> out again: as wide as its height makes it
    /// (<see cref="GetsItsWidthFromItsRatio"/>), or at the height its width gives it (<see cref="NoteHeightOfItsRatio"/>).
    /// </summary>
    private static bool GetsASizeFromItsRatio(CssBox child) =>
        IsSizedByItsRatio(child) && (IsHeightOfContent(child.Height) || child.HeightPercentageResolvesToAuto())
        || GetsItsWidthFromItsRatio(child);

    /// <summary>
    /// The border-box width that its aspect ratio gives <paramref name="child"/> from the height it is laid
    /// out at (<see cref="GetsItsWidthFromItsRatio"/>).
    /// </summary>
    /// <remarks>
    /// None but its <c>min-width</c> of no height: laid out as a block then, it filled its container. And no less than its content
    /// needs (CSS Sizing 4 §5.2.2.1), unless it scrolls or has a <c>min-width</c>, but only, as browsers have
    /// it, where it has a <c>height</c>: 80px of content make an item flexed to 20px with a ratio of 1 80px
    /// wide with a <c>height: 50px</c>, and overflow a 20px one without.
    /// </remarks>
    private static double WidthFromItsRatio(CssBox child, double borderBoxHeight)
    {
        if (!child.TryResolveAspectRatioInlineWidth(borderBoxHeight, out double borderBoxWidth))
            borderBoxWidth = child.ResolveSpecifiedWidthToBorderBox(child.ResolveInlineSizeBounds().Min);

        return IsAutoSize(child.Height) ? borderBoxWidth : child.AtLeastAsWideAsItsContent(borderBoxWidth);
    }

    /// <summary>
    /// The column flex container's definite main-axis content height — its specified
    /// <c>height</c> clamped by <c>min-height</c>/<c>max-height</c> — or <c>null</c> when
    /// <c>height</c> is <c>auto</c>, or a keyword for the height of the content, and the main size is
    /// therefore content-based. While its own container lays it out at a height, it is that one,
    /// whether or not percentages resolve against it (<see cref="_flexedHeightIsDefinite"/>).
    /// </summary>
    /// <remarks>
    /// <see cref="TryGetDefiniteContentHeight()"/> answers a narrower question and cannot be reused:
    /// it drops a zero result, and <c>height: 0</c> under a <c>min-height</c> is precisely the
    /// definite-but-clamped case this exists to catch.
    /// </remarks>
    private double? TryGetDefiniteMainAxisContentHeight()
    {
        if (string.IsNullOrEmpty(Height) || Height == CssConstants.Auto || IsIntrinsicSizingHeightKeyword(Height)
            || HeightPercentageResolvesToAuto())
        {
            // §9.2 reads "definite", not "declared": an out-of-flow container with an auto height
            // and both insets set has its main size solved by CSS2.1 §10.6.4, already clamped.
            return TryGetInsetDerivedContentHeight(out double insetHeight) ? insetHeight : null;
        }

        double specified = ParseUsedHeight(Height, PercentageHeightContainingBlockHeight());
        double height = ResolveSpecifiedHeightToBorderBox(specified)
            - ActualPaddingTop - ActualPaddingBottom
            - ActualBorderTopWidth - ActualBorderBottomWidth;

        if (double.IsNaN(height) || double.IsInfinity(height))
            return null;

        height = ClampToContentHeightBounds(height);

        // A percentage of a height that is not known yet comes to nothing; no height at all is a main
        // size only where it is declared, or where a column has been flexed or stretched to it.
        return height > 0 || IsSizeConstraintLength(Height) && !Height.Contains('%') ? Math.Max(0, height) : null;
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
            line.CrossSize = definiteContentHeight is { } definite
                ? ClampToContentHeightBounds(definite)
                : HeightAroundItsContent(line.CrossSize);
            return new FlexAxis(contentTop, line.CrossSize, StartIsFar: false, Reversed: false);
        }

        double used = Math.Max(0, lines.Count - 1) * rowGap;

        foreach (var line in lines)
            used += line.CrossSize;

        double crossSize = HeightAroundItsContent(used, definiteContentHeight);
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
        // The height that a container lays this box out at is within them already, and they can go by what is not known here: the
        // height of a grid area, or of what is in the box. The width that one with vertical text is laid out at need not be.
        if (IsStated(StatedSizes.Height) && !IsLaidOutOnItsSide)
            return contentHeight;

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

    private static void LayoutFlexItemAtTargetHeight(
        ILayoutEnvironment g, CssBox child, double targetOuterHeight, bool isDefinite) =>
        LayoutFlexItemAtTargetSize(g, child, targetOuterWidth: null, targetOuterHeight, isDefinite);

    /// <summary>
    /// Lays those of a column's items out again as they are in which an earlier layout has left something unfinished
    /// (<see cref="HasUnfinishedContent"/>), once they have their heights, and returns whether there were any.
    /// </summary>
    private static bool FinishFlexColumnItems(ILayoutEnvironment g, List<CssBox> items)
    {
        bool anyFinished = false;

        foreach (var child in items)
        {
            if (!child.HasUnfinishedContent)
                continue;

            LayoutFlexItemAtTargetSize(g, child, targetOuterWidth: null, targetOuterHeight: null, isFinal: true);
            anyFinished = true;
        }

        return anyFinished;
    }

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

    /// <summary>
    /// The gap between the items or the lines of this flex container. A length has its zoom, and a percentage none of
    /// its own, as <paramref name="percentBase"/>, the size of this container, has it.
    /// </summary>
    private double ResolveFlexGap(string value, double percentBase)
    {
        if (string.IsNullOrEmpty(value) || value.Equals("normal", StringComparison.OrdinalIgnoreCase))
            return 0;

        try
        {
            // A calculation that comes out below 0 counts as 0 (CSS Values 4 §10.12).
            return Math.Max(0, ParseUsedLength(value, percentBase));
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
    /// It is held to the lengths among <c>min-height</c> and <c>max-height</c>: in a row with <c>height: 40px;
    /// max-height: 20px</c>, an image of 40px by 20px was as wide as 40px of height make it, 80px by 20px.
    /// <para>
    /// Read from the <c>height</c> declaration rather than from <see cref="CssBoxProperties.Size"/>,
    /// which is content-derived at this point: the specified height is only pre-resolved into
    /// <c>Size</c> for percentage values. For the same reason a percentage is not one of the parent's
    /// <c>Size</c>, which it was: a row with <c>height: 100%</c> in a block of 80px had its items at the
    /// top, whatever its <c>align-items</c>.
    /// </para>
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

        double length = ParseUsedHeight(Height, PercentageHeightContainingBlockHeight());
        double contentHeight = ResolveSpecifiedHeightToBorderBox(length)
            - ActualPaddingTop - ActualPaddingBottom
            - ActualBorderTopWidth - ActualBorderBottomWidth;

        return contentHeight > 0 ? ClampToContentHeightBounds(contentHeight) : null;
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

        // How wide a table with a `min-width` or a `max-width` is shows only in its own layout: it is no
        // narrower than its cells, for one.
        if (item.Display is CssConstants.Table or CssConstants.InlineTable
            && !item.ResolveInlineSizeBounds().IsUnconstrained)
        {
            return false;
        }

        double contentWidth = Math.Max(0, Size.Width
            - ActualBorderLeftWidth - ActualBorderRightWidth
            - ActualPaddingLeft - ActualPaddingRight);

        return contentWidth > 0 && ShouldStretchFlexColumnItemAcrossLine(item, contentWidth);
    }

    /// <summary>
    /// Whether this column flex container lays <paramref name="item"/> out again after the layout the item is
    /// in: at the height it flexes it to, as far as can be said yet, or in the item's own.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An item without a height of its own that grows, in a column with a definite one or that its row
    /// stretches to one (<see cref="IsStretchedByItsRow"/>). In a column with a <c>min-height</c>, or a
    /// <c>max-height</c>, one that grows, if there is anything to grow into, be it only a longer line beside
    /// its own, and in each of them one that can shrink, if there is too little. That is known from when the
    /// items are stretched across the column (<see cref="_stackedLine"/>), and taken to be so before: an item
    /// that turns out to keep its height is laid out again nevertheless, for what has been left to that
    /// (<see cref="NeedsLayoutAtItsHeight"/>). On a page with a <c>min-height</c> and more on it than that,
    /// it would be the whole of its main part.
    /// </para>
    /// <para>
    /// And an item with a height of its own that is not being laid out in it as a block is
    /// (<see cref="HasContentLaidOutInItsHeight"/>), or not as tall as that, or that flexes from another, or whose content
    /// is measured without it (<see cref="IsHeldToContentWithoutItsHeight"/>).
    /// </para>
    /// </remarks>
    private bool WillLayOutColumnItemAgain(CssBox item)
    {
        if (!IsColumnFlexContainer() || IsVerticalWritingMode(WritingMode)
            || !IsInFlowFlexItem(item) || item._flexedHeightIsDefinite is not null)
        {
            return false;
        }

        double? definiteMain = TryGetDefiniteMainAxisContentHeight();
        bool isStretched = IsStretchedByItsRow();
        bool hasHeight = definiteMain is not null || isStretched;
        bool hasLimits = !hasHeight && FlexesIntoItsLimits();

        if ((hasHeight || hasLimits || IsReversedColumn())
            && !item.IsLaidOutOnItsSide
            && TryGetSpecifiedBlockSizeSuggestion(item, definiteMain, out double specified))
        {
            double contentHeight = specified - item.ToBorderBoxHeight(0);

            if (!item.LaidOutAtItsHeight || Math.Abs(item.ClampToContentHeightBounds(contentHeight) - contentHeight) > 0.1)
                return true;
        }

        bool grows = ParseFlexFactor(item.FlexGrow, 0) > 0;

        if (hasHeight && grows && IsAutoSize(item.HeightOnThePage))
            return true;

        if (!hasHeight && HasFlexBasisOfItsOwn(item, percentageBase: null) || item.IsHeldToContentWithoutItsHeight)
            return true;

        double least = _stackedLine?.Length ?? 0;
        double most = _stackedLine?.Length ?? double.PositiveInfinity;

        // Where the column has its height from an aspect ratio, its items are likely to hold boxes that have, too. Those are
        // taller at the width that the column stretches an item to than they were as the items were stacked.
        if (TryGetContentHeightOfItsRatio(out _))
            most = double.PositiveInfinity;

        // An item of a column that breaks its lines at its `max-height` can be on one shorter than another.
        double longest = _stackedLine?.Longest
            ?? (double.IsPositiveInfinity(FlexColumnLineLimit(definiteMain)) ? least : most);

        if (hasLimits && grows && HeightAroundItsContent(longest) > least + 0.5)
            return true;

        // At the least, a row that stretches this column makes it as short as the limits of both do.
        double shortest = definiteMain ?? HeightAroundItsContent(
            isStretched ? ParentBox!.ClampToContentHeightBounds(most) : most);

        return (hasHeight || hasLimits) && CanShrinkBelowItsHeight(item) && shortest < most - 0.5;
    }

    /// <summary>
    /// Whether this column flex container lays <paramref name="item"/> out again after the layout the item is in,
    /// because of its aspect ratio (<see cref="GetsASizeFromItsRatio"/>), as far as can be said before that is over.
    /// In the later layout the item has both its sizes, and the ratio none to give it.
    /// </summary>
    private bool WillFitColumnItemToItsRatio(CssBox item) =>
        IsColumnFlexContainer() && !IsVerticalWritingMode(WritingMode)
        && IsInFlowFlexItem(item) && GetsASizeFromItsRatio(item);

    /// <summary>
    /// Has the column that this box is an item of lay it out again, where its aspect ratio has made it
    /// <paramref name="height"/> tall and what is in it has been laid out without that, and came to
    /// <paramref name="contentHeight"/>.
    /// </summary>
    internal void NoteHeightOfItsRatio(double height, double contentHeight)
    {
        if (Math.Abs(height - contentHeight) > 0.1 && Boxes.Count > 0 && !IsReplaced
            && IsSizedByItsRatio(this) && IsFlexItem() && !IsFlowedWithItsContainer
            && ParentBox!.IsColumnFlexContainer() && !IsVerticalWritingMode(ParentBox.WritingMode))
        {
            NeedsLayoutAtItsHeight = true;
        }
    }

    /// <summary>
    /// What this column's items came to as they were stacked, with the gaps between them, while they are laid
    /// out again across it: those on the line being laid out, and those on the longest one. Otherwise null.
    /// </summary>
    private (double Length, double Longest)? _stackedLine;

    /// <summary>
    /// Whether an item of a column that is too short for it can be made shorter than it is laid out. It
    /// cannot shrink below its content (CSS Flexbox §4.5), which is as tall as it is unless it has a
    /// height or a minimum height of its own, scrolls, or is as tall as its lines are long.
    /// </summary>
    private static bool CanShrinkBelowItsHeight(CssBox item) =>
        ParseFlexFactor(item.FlexShrink, 1) > 0
        && (!HasAutomaticMinHeight(item) || IsScrolled(item.OverflowY) || item.IsLaidOutOnItsSide
            || TryGetFlexBasisHeight(item, percentageBase: null, out _));

    /// <summary>
    /// Whether this column flex container is an item that its row stretches. It has a height then, and
    /// flexes its items into it, once the row has laid it out (<see cref="StretchFlexLineItems"/>). Not
    /// in the layout that the row does for that (<see cref="FinishStretchedFlexColumnLayout"/>).
    /// </summary>
    private bool IsStretchedByItsRow() =>
        Display == "flex" && !IsFlowedWithItsContainer && _columnItemLayout != ColumnItemLayout.Finish
        && ParentBox is { } row && row.IsRowFlexContainer() && row.StretchesFlexOrGridContainer(this);

    /// <summary>
    /// Whether this column, which has no height, leaves laying its items out at their flexed heights to a
    /// later layout: to its row, which gives it a height, or to the one that an item it is, or is in, gets
    /// from its own container (<see cref="LeavesHeightsToALaterLayout"/>). The column is no taller or
    /// shorter for it. One with a height does not lay them out at all before that
    /// (<see cref="LeavesItsContentToALaterLayout"/>).
    /// </summary>
    /// <param name="haveTheirHeights">Whether the items have their heights, and are laid out again only for what follows
    /// from those: the widths that their ratios give them, and what is in them.</param>
    private bool LeavesItemsToALaterLayout(bool haveTheirHeights = false)
    {
        if (!IsStretchedByItsRow())
            return LeavesHeightsToALaterLayout(haveTheirHeights);

        NeedsLayoutAtItsHeight = true;
        return true;
    }

    /// <summary>
    /// Whether this row flex container lays <paramref name="item"/>, a row too, a grid or a table, out again at the
    /// height it stretches it to, which it finds only by laying its items out: not where it has a definite
    /// height and one line. A column gets its height without that (<see cref="FinishStretchedFlexColumnLayout"/>).
    /// </summary>
    private bool WillStretchRowItem(CssBox item) =>
        IsRowFlexContainer()
        && (item.Display is "flex" or "grid" && !item.IsColumnDownThePage && StretchesFlexOrGridContainer(item)
            || StretchesTable(item))
        && (FlexWrap is "wrap" or "wrap-reverse" || TryGetDefiniteContentHeight() is null);

    /// <summary>
    /// Whether this row flex container lays <paramref name="item"/>, a column that it stretches, out again once it has laid
    /// its items out: one that wraps, and has broken its lines at its <c>max-height</c> or at the height of its aspect ratio
    /// until then. It breaks them at the height of the line it is on after.
    /// </summary>
    private bool WillBreakLinesOfItemAgain(CssBox item) =>
        IsRowFlexContainer() && item.IsStretchedByItsRow() && item.IsColumnFlexContainer() && item.BreaksItsLinesWithoutAHeight;

    private bool BreaksItsLinesWithoutAHeight => !double.IsPositiveInfinity(FlexColumnLineLimit(definiteMain: null));

    /// <summary>
    /// Whether the flex container of this item has to lay it out when it has settled the item's height,
    /// even where the item has that height already: it was not laid out before
    /// (<see cref="WaitsForItsColumn"/>), or a flex container, the item itself or one in it, left items of its
    /// own at the height of their content, for that layout: a row the flex containers and the tables it stretches
    /// (<see cref="LeavesHeightsToALaterLayout"/>), and a column those it flexes
    /// (<see cref="LeavesItemsToALaterLayout"/>). What waits in the item can come to that, too:
    /// see <see cref="StillNeedsLayoutAtItsHeight"/>. The same goes for a cell and its table.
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
    /// flexed height at once: the item has a height or a <c>flex-basis</c>, from which it can be flexed before,
    /// and the column a height, a <c>min-height</c> or a <c>max-height</c> to flex it into.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It was laid out on its line, again at its stretched width, and again at the height it was flexed to. In a
    /// nest of eight such columns 58,503 boxes were laid out, and it is 19 now. One that may not be shorter
    /// than its content is still laid out for the height of that first.
    /// </para>
    /// <para>
    /// Not in a column that wraps, whose lines are as wide as their items, and not a table, which has the
    /// width its own layout gives it. Nor, in a column without a height, an item with an aspect ratio: it may be
    /// no shorter than that makes it, and has to have been laid out by itself for that.
    /// </para>
    /// </remarks>
    internal bool FlexesBeforeLayout(CssBox item)
    {
        if (!IsColumnFlexContainer() || IsVerticalWritingMode(WritingMode) || FlexWrap is "wrap" or "wrap-reverse"
            || !IsInFlowFlexItem(item) || item.Display is CssConstants.Table or CssConstants.InlineTable)
        {
            return false;
        }

        double? definiteMain = TryGetDefiniteMainAxisContentHeight();
        double? percentageBase = HeightForPercentages(definiteMain);

        return (TryGetFlexBasisHeight(item, percentageBase, out _)
                || TryGetSpecifiedBlockSizeSuggestion(item, percentageBase, out _))
            && (definiteMain is not null
                || !HasAspectRatio(item) && (FlexesIntoItsLimits() || HasFlexBasisOfItsOwn(item, percentageBase)));
    }

    /// <summary>
    /// Gives an item that is flexed before it is laid out (<see cref="FlexesBeforeLayout"/>) the width of its
    /// line, <paramref name="lineCrossSize"/>, and returns whether it is one.
    /// </summary>
    private bool WaitsAcrossItsLine(CssBox item, double lineCrossSize)
    {
        if (!FlexesBeforeLayout(item))
            return false;

        double width = lineCrossSize - item.ActualMarginLeft - item.ActualMarginRight;
        item.Size = new SizeF((float)Math.Max(0, width), item.Size.Height);
        item.WaitsForItsColumn = true;
        return true;
    }

    /// <summary>
    /// Whether this item of a column is being laid out for the height of its content alone
    /// (<see cref="MeasureFlexColumnItemContentBorderBoxHeight"/>), and again after for the one it
    /// declares or is flexed to. One that declares the height of its content keeps that layout.
    /// </summary>
    private bool _isMeasuredForItsColumn;

    /// <summary>
    /// Whether this item of a column has a <c>height</c> that is that of its content, <c>fit-content</c> say, and is
    /// being laid out without it to find that.
    /// </summary>
    private bool IsMeasuredForAHeightOfItsContent =>
        _columnItemLayout == ColumnItemLayout.Measure && !_isMeasuredForItsColumn;

    /// <summary>
    /// While a flex container lays this item out at the height it gives it: whether that height is
    /// definite, so that percentages in the item resolve against it. Null in any other layout.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Flexbox §9.8: an item's flexed size is definite where the container's main size is. That of a
    /// column with a <c>min-height</c> or a <c>max-height</c> and no height is not: with
    /// <c>min-height: 100px</c>, half of an item that grows to 80px in it is <c>auto</c>. What needs no
    /// percentage does without: the item is 80px tall, and if it is a flex container, its own items flex,
    /// stretch and align in that.
    /// </para>
    /// <para>
    /// Browsers take the size of an item that flexes from a definite one for definite, too: with
    /// <c>height: 40px</c> it is laid out in the column at the same 80px, and half of it is 40px
    /// (<see cref="HasDefiniteFlexedHeight"/>).
    /// </para>
    /// </remarks>
    private bool? _flexedHeightIsDefinite;

    /// <summary>
    /// The height of this box's border box in its last layout before its <c>min-height</c> and
    /// <c>max-height</c> held it to them; for an item of a column, not counting the layouts at a height
    /// the column gave it. Null where its layout does not say.
    /// </summary>
    internal double? HeightBeforeItsLimits { get; set; }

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
    /// Whether something in this flex item refers to the item's height in percent and had none to refer to in the
    /// item's last layout, so that it came to <c>auto</c>. Set as each layout of the item begins
    /// (<see cref="NoteReferencesToItsHeight"/>).
    /// </summary>
    /// <remarks>
    /// A height that comes from the content is known after the layout, and definite in a column that has a height
    /// (CSS Flexbox §9.8). The item was laid out in it only where flexing had made it taller or shorter: in one that
    /// a 60px box makes 60px tall, <c>height: 50%</c> came to nothing, where browsers have 30px, and the 60px box
    /// below that.
    /// </remarks>
    internal bool HoldsUnresolvedPercentages => _heightReferences == HeightReferences.Unresolved;

    /// <summary>What in a flex item refers to the item's height.</summary>
    private enum HeightReferences
    {
        /// <summary>Nothing.</summary>
        None,

        /// <summary>
        /// Something that comes to another size or place only if the item gets another height than it had in its last
        /// layout: a percentage of that, or what browsers resolve in no other case. That is <c>stretch</c> in a block, and
        /// a percentage in a multi-column item.
        /// </summary>
        IfItChanges,

        /// <summary>A percentage that came to <c>auto</c> in the item's last layout.</summary>
        Unresolved,
    }

    private HeightReferences _heightReferences;

    /// <summary>
    /// Whether this is the anonymous block around an image that is an item of a column, and the column had a height when the
    /// block was laid out for the height of the image.
    /// </summary>
    private bool _holdsImageOfItsColumn;

    /// <summary>
    /// Finds what refers to the height of this box, if it is a flex item, for the layout of the box that begins.
    /// </summary>
    /// <remarks>
    /// An <c>aspect-ratio</c> gives an item a height from the start, and the percentages in it refer to that. But a
    /// column flexes the item from there, and makes it no shorter than its content, and they refer to what comes of
    /// it. Not so if the item's own <c>height</c> is a percentage that has nothing to refer to: it is as tall as its
    /// ratio has it, then. Nor in vertical text, where they refer to its width, which the column does not flex. What is in
    /// a table or a grid has other heights to refer to, except for the gaps between the grid's rows. Nor does an image refer
    /// to the anonymous block that is an item of a column in its place, if the column has a height by now
    /// (<see cref="FirstBlockForPercentageHeights"/>).
    /// </remarks>
    internal void NoteReferencesToItsHeight()
    {
        _heightReferences = HeightReferences.None;

        if (!IsFlexItem() || IsFlowedWithItsContainer || !HasIndefiniteHeight
            || Display is CssConstants.Table or CssConstants.InlineTable)
        {
            return;
        }

        // That is found in the layout for the height of the image, and stays as it is in the one at the height that the column
        // flexes the block to, which has returned above.
        _holdsImageOfItsColumn = CssLayoutEngine.WrappedImageOf(this) is not null && IsColumnItem()
            && (ParentBox!.TryGetDefiniteMainAxisContentHeight() is not null || ParentBox.TryGetContentHeightOfItsRatio(out _));

        if (_holdsImageOfItsColumn)
            return;

        bool isGrid = Display is "grid" or "inline-grid";

        var found = (isGrid || IsColumnFlexContainer()) && IsPercentage(RowGap) ? HeightReferences.Unresolved
            : isGrid ? HeightReferences.None
            : FindReferencesToTheHeightOf(this);

        bool isResolved = IsMultiColumnItem || TryGetHeightInItsRow(out _)
            || TryParseAspectRatio(AspectRatio, out double ratio) && ratio > 0
                && !(IsColumnItem() && !IsLaidOutOnItsSide && IsHeightOfContent(Height));

        _heightReferences = found == HeightReferences.Unresolved && isResolved ? HeightReferences.IfItChanges : found;
    }

    /// <summary>
    /// Whether this is an item of a column that is held to the height of its content, and something in it refers to a height of
    /// the item's own. The column lays the content out without that to find how tall it is, as browsers do.
    /// </summary>
    private bool IsHeldToContentWithoutItsHeight =>
        HasHeightLimitsByContent && IsColumnItem() && !HasIndefiniteHeight
        && FindReferencesToTheHeightOf(this) != HeightReferences.None;

    /// <summary>
    /// How the sizes and the places of the boxes in <paramref name="container"/> refer to the container's height. An
    /// anonymous block, or an inline box, is not what the boxes in it refer to.
    /// </summary>
    private static HeightReferences FindReferencesToTheHeightOf(CssBox container)
    {
        bool isFlex = container.IsFlexContainer();
        bool isColumn = container.IsColumnFlexContainer();
        bool holdsStretch = false;

        // Browsers leave `stretch` at auto in a block, though not in a flex container.
        bool GoesByIt(string? size)
        {
            bool isStretch = IsStretch(size);
            holdsStretch |= isStretch;
            return IsPercentage(size) || isFlex && isStretch;
        }

        foreach (var child in container.Boxes)
        {
            if (!IsInFlowFlexItem(child) || child.IsLaidOutOnItsSide)
                continue;

            if (GoesByIt(child.SpecifiedHeight) || GoesByIt(child.SpecifiedMinHeight) || GoesByIt(child.SpecifiedMaxHeight)
                || isColumn && GoesByIt(child.FlexBasis) && !container.FlexesAsFromItsContent(child)
                || child.Position == CssConstants.Relative && (IsPercentage(child.Top) || IsPercentage(child.Bottom)))
            {
                return HeightReferences.Unresolved;
            }

            if (!child.HasNoHeightForPercentages)
                continue;

            var found = FindReferencesToTheHeightOf(child);

            if (found == HeightReferences.Unresolved)
                return found;

            // The one of a box in an anonymous block is the height of that block, which is that of its content.
            holdsStretch |= found == HeightReferences.IfItChanges && child.Display == CssConstants.Inline;
        }

        return holdsStretch ? HeightReferences.IfItChanges : HeightReferences.None;
    }

    /// <summary>
    /// Whether what is in this box refers to the height of the box around it: in an inline box, also one that is a block
    /// here for the blocks in it, and in an anonymous block.
    /// </summary>
    private bool HasNoHeightForPercentages =>
        Display == CssConstants.Inline || Display == CssConstants.Block && (HtmlTag is null || IsBlockifiedInlineSplit);

    /// <summary>
    /// Whether <paramref name="item"/>, an item of this column, is as tall by the <c>flex-basis: 0%</c> that
    /// <c>flex: 1</c> gives it as by its content: it is no shorter than that, and the column is as tall as its items
    /// come to, with nothing left for them to share.
    /// </summary>
    private bool FlexesAsFromItsContent(CssBox item) =>
        item.FlexBasis == "0%" && item.IsAsTallAsItsContentAtLeast && ResolveBlockSizeBounds().IsUnconstrained;

    /// <summary>
    /// Whether the column of this item lays it out again for the percentages in it, however tall it flexes it: they
    /// had no height to refer to in the last layout (<see cref="HoldsUnresolvedPercentages"/>), and the item's is
    /// definite.
    /// </summary>
    private bool WillResolvePercentages() =>
        HoldsUnresolvedPercentages && IsColumnItem()
        && (HasDefiniteFlexedHeight(this) || ParentBox!.HasDefiniteMainSize());

    /// <summary>
    /// Whether this layout of a flex container is a first one, because the container is, or is in, an
    /// item that its own container lays out again: a column at its stretched width
    /// (<see cref="WillStretchColumnItem"/>), at its flexed height (<see cref="WillLayOutColumnItemAgain"/>), as
    /// its ratio has it (<see cref="WillFitColumnItemToItsRatio"/>), for the percentages in it
    /// (<see cref="WillResolvePercentages"/>) or after measuring its content or finding its lines
    /// (<see cref="IsFindingItsLines"/>), or a row at its stretched height (<see cref="WillStretchRowItem"/>), and a
    /// column that breaks its lines at that (<see cref="WillBreakLinesOfItemAgain"/>). Or it is in a cell that its table
    /// lays out again at the height of its row (<see cref="FinishInItsRow"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The flex containers a row stretches flex their own items in the height that gives them, and
    /// wait with it for the layout that counts, as the row is no taller or shorter for it. So do the
    /// items of a column with a <c>min-height</c> or a <c>max-height</c>. Done in both layouts, it doubled
    /// the work at every level of a nest of rows and columns: 12,288 boxes laid out for twelve levels,
    /// where this takes 171. The later layout sets the item's width or height while it lasts, so that the
    /// item no longer reads as one to stretch or to flex.
    /// </para>
    /// <para>
    /// A positioned box that is laid out again for the height of its containing block
    /// (<see cref="LayOutAbsposAgainstResolvedHeight"/>) is so after the item it is in: only a later layout
    /// of the containing block comes back to it. In a <c>top: 0; bottom: 0</c> box in the growing part of a
    /// page, placed against the page, a row waited for a layout of that part, and a column in it never
    /// pushed its last item to its bottom. The document in a frame is laid out after the whole page, and in a
    /// frame in such a part, columns with a <c>min-height</c> did not either.
    /// </para>
    /// <para>
    /// An item that is laid out again for its ratio, or for the percentages in it, keeps the height that this layout
    /// gives it, as such a cell does, and a line in it is as tall as the baselines on it make it, which go by the
    /// heights in a flex container that is on it. And a column breaks its lines at the heights that its items have as
    /// it finds them.
    /// </para>
    /// </remarks>
    /// <param name="haveTheirHeights">See <see cref="LeavesItemsToALaterLayout"/>.</param>
    private bool LeavesHeightsToALaterLayout(bool haveTheirHeights = false)
    {
        if (FindItemLaidOutAgain(haveTheirHeights) is not { } item)
            return false;

        item.NeedsLayoutAtItsHeight = true;
        return true;
    }

    /// <summary>
    /// The nearest flex item or table cell, of this box and those it is in, that its container lays out again after the
    /// layout it is in (see <see cref="LeavesHeightsToALaterLayout"/>), or null.
    /// </summary>
    /// <remarks>
    /// What has waited in a column for such an item (<see cref="LeavesItsContentToALaterLayout"/>) is laid out as
    /// in the layout of the item that it was left out of.
    /// </remarks>
    /// <param name="haveTheirHeights">See <see cref="LeavesItemsToALaterLayout"/>.</param>
    /// <param name="orACell">Whether to look for a table cell, too.</param>
    private CssBox? FindItemLaidOutAgain(bool haveTheirHeights = false, bool orACell = true)
    {
        bool isOnALine = false;

        for (var item = this; item.LaidOutIn is { } container; item = container)
        {
            if (item._hasWaitedFor is { } waitedFor)
                return waitedFor;

            if (!item.IsFlowedWithItsContainer
                && (item._isMeasuredForItsColumn
                    || item._columnItemLayout != ColumnItemLayout.Finish
                    && (container.WillStretchColumnItem(item) || container.WillLayOutColumnItemAgain(item)
                        || container.WillStretchRowItem(item) || container.WillBreakLinesOfItemAgain(item)
                        || (haveTheirHeights || !isOnALine)
                            && (container.WillFitColumnItemToItsRatio(item) || item.WillResolvePercentages()
                                || container.WillStretchItemForPercentages(item) || container.IsFindingItsLines
                                || orACell && item._awaitsItsRow))))
            {
                return item;
            }

            isOnALine |= CssBoxHelper.IsAtomicInlineLevel(item.Display);
        }

        return null;
    }

    /// <summary>
    /// The box whose layout that of this box is a part of: its parent, or the containing block of a positioned box
    /// that is laid out again for the height of that (<see cref="LayOutAbsposAgainstResolvedHeight"/>), or the block around
    /// the inline element that one has waited for (<see cref="LayOutAfterItsInline"/>). Null for the
    /// one that the whole layout is of (<see cref="_layoutRoot"/>).
    /// </summary>
    private CssBox? LaidOutIn => this == _layoutRoot ? null : _laidOutIn ?? ParentBox;

    /// <summary>
    /// The nearest of this box and the flex items it is in that its column flex container will lay out again at
    /// its stretched width, so that this layout of the box is a first one the stretch redoes, or null.
    /// </summary>
    /// <remarks>
    /// Inside such an item as well as for the item itself, the column passes wait for the layout
    /// that counts. They stretch the items of the container they run for, and each stretch lays an
    /// item out again; run in a first layout too, they doubled the work at every stretched level of
    /// a nest, 65 layouts for twelve levels aligned in turn <c>flex-start</c> and <c>stretch</c>,
    /// and eight times as many for every six more. The stretch sets the item's width while it lays
    /// it out again, so in that layout the item no longer reads as one to stretch. Nor does one that a
    /// positioned box laid out after it is in (see <see cref="LeavesHeightsToALaterLayout"/>).
    /// <para>
    /// Not in an item of a grid that is in such an item: the grid keeps the height that this layout gives its item for the
    /// later one (<see cref="GridItemLayout"/>). In a <c>column-reverse</c> with a height, a column with a 20px gap in a grid
    /// was measured without the gap, and 20px too short.
    /// </para>
    /// </remarks>
    internal CssBox? ItemLaidOutAgainByAStretch()
    {
        for (var item = this; item.LaidOutIn is { } container; item = container)
        {
            if (item._gridItemLayout is { IsInProgress: true })
                return null;

            // The item that this has waited for has been stretched by now.
            if (item._hasWaitedFor is { } waitedFor)
                container = waitedFor.ParentBox!;
            else if (!item.IsFlowedWithItsContainer && container.WillStretchColumnItem(item))
                return item;
        }

        return null;
    }

    /// <summary>
    /// While this item of a flex container is laid out on a line: whether that is not a line of the container,
    /// but of a block around both. What is in an inline box is flowed with it, and a flex container there is not
    /// laid out as one: it does not lay its items out again.
    /// </summary>
    internal bool IsFlowedWithItsContainer { get; set; }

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
    /// at the block-start, which is exactly what stretching means. Only the positioned boxes in it are
    /// placed by its height.
    /// </para>
    /// <para>
    /// Except in a column flex container, whose main axis that is: its items flex into its height and
    /// are aligned in it. It never learned the height it was stretched to, so in a 100px row a column
    /// with <c>justify-content: space-between</c> kept its two 10px items at 0 and 10, where browsers
    /// put them at 0 and 90 (see <see cref="FinishStretchedFlexColumnLayout"/>). And except in a row,
    /// which aligns its items across that height: a 20px link centred in one beside a 64px logo stood at
    /// the top, where browsers put it 22px down. And where something in the box refers to the height, which
    /// is definite now (<see cref="GoesByItsStretchedHeight"/>).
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

            if (StretchesTable(child))
            {
                StretchTableAcrossItsLine(g, item, line.CrossSize);
                continue;
            }

            bool settles = settlesHeights || item.IsLeftNoHeight;

            // A line can be shorter than the item too, when its container's definite height or
            // max-height makes it so (ResolveFlexRowLineCrossSizes), and the item is then as short
            // as the line, its content overflowing it. Where the line leaves it nothing, it stays as tall as its
            // content, but not where its own items are still to be laid out in that, or something in it refers to it.
            double target = StretchedFlexItemHeight(child, line.CrossSize)
                ?? (item.IsLeftNoHeight && child.NeedsLayoutAtItsHeight
                    || child._heightReferences != HeightReferences.None && GoesByItsStretchedHeight(child) ? 0 : child.Size.Height);

            // One with vertical text is as large as its cells need at the least, and so as it has been laid out.
            if (child.IsTable && !child.StretchesHeight)
                target = Math.Max(target, child.Size.Height);

            bool changes = Math.Abs(target - child.Size.Height) > 0.5;

            // An item that was laid out in the height that an aspect ratio gives the line has had one for what refers to its
            // own. It is to be another now, where the line is taller.
            if (settles && changes)
                child.NoteReferencesToItsHeight();

            // A column that has the height already, by a `min-height` or `max-height` of its own, has it
            // for good only now: being stretched to it makes it definite. And one that has left flexing its
            // items to this, or with an item that waits for its flexed height or has a percentage for it,
            // gives them theirs, even if they are the ones they have.
            if (settles && child.IsColumnDownThePage && StretchesFlexOrGridContainer(child)
                && (changes || !child.ResolveBlockSizeBounds().IsUnconstrained
                    || child.HoldsUnresolvedPercentages || child.StillNeedsLayoutAtItsHeight(g, container: this)
                    || child.Boxes.Exists(columnItem => columnItem.NeedsLayoutAtItsHeight || columnItem.HasUnfinishedContent)))
            {
                child.FinishStretchedFlexColumnLayout(g, target);
            }

            // A row aligns and stretches its items in the height as it lays them out, and a grid sizes its
            // rows in it. Both are laid out again for that, and so is any other item in which something
            // refers to its height, or in which a grid has waited for this layout.
            else if (settles && !child.IsColumnDownThePage && GoesByItsStretchedHeight(child)
                && (changes || child.HoldsUnresolvedPercentages || child.StillNeedsLayoutAtItsHeight(g, container: this)
                    || child.HasUnfinishedContent))
            {
                LayoutFlexItemAtTargetSize(
                    g, child, item.TargetOuterWidth,
                    child.IsStretchedTo(target) ? target + child.ActualMarginTop + child.ActualMarginBottom : null, isFinal: true);
            }

            // One that is held to the height of its content is so last: a percentage in it refers to the height that it is
            // stretched to, and the rows of a grid stretch with it.
            if (child.HasHeightLimitsByContent && StretchesAcrossRow(child))
            {
                target = HoldStretchedItemToItsContent(child, target);
                changes |= Math.Abs(target - child.Size.Height) > 0.5;
            }

            if (changes)
            {
                child.Size = new SizeF(child.Size.Width, (float)target);
                child.LayOutAbsposAgainstResolvedHeight(g);
            }
        }
    }

    /// <summary>
    /// Lays the table that <paramref name="item"/> is out again at the height it stretches to across a line
    /// <paramref name="lineCrossSize"/> tall, unless it has that already, and no grid in it has waited for this layout.
    /// </summary>
    /// <remarks>
    /// Its rows share the height out (<see cref="TableRowHeights"/>), and the cells are aligned in what they get of it. Resized
    /// alone, a table was as tall as its line and its cells ended where their content did. And it is as tall as its rows need
    /// at the least (CSS2.1 §17.5.3), also where the line is shorter, but no taller than that for its <c>aspect-ratio</c>.
    /// </remarks>
    private void StretchTableAcrossItsLine(ILayoutEnvironment g, FlexItemLayout item, double lineCrossSize)
    {
        var table = item.Box;
        double margins = table.ActualMarginTop + table.ActualMarginBottom;
        double height = table.LeastHeight + margins;

        // A `stretch` height has been worked out from the container, which can be taller than the line.
        if (StretchedFlexItemHeight(table, lineCrossSize, table.CaptionsHeight) + margins is { } stretched
            && (stretched > height || table.StretchesHeight && !item.IsLaidOutAtItsStretchedHeight))
        {
            height = stretched;
        }

        bool changes = Math.Abs(height - GetFlexItemOuterHeight(table)) > 0.1;

        if ((changes || table.StillNeedsLayoutAtItsHeight(g, container: this) || table.HasUnfinishedContent)
            && !LeavesHeightsToALaterLayout())
        {
            LayoutFlexItemAtTargetSize(g, table, item.TargetOuterWidth, height);
        }
    }

    /// <summary>
    /// The border-box height that a row stretches <paramref name="child"/> to, held to that of what is in it by a
    /// <c>min-height</c> or a <c>max-height</c> that goes by it. The rows of a grid stretch with it.
    /// </summary>
    private static double HoldStretchedItemToItsContent(CssBox child, double height) =>
        child.HasHeightLimitsByContent && !child.IsLaidOutOnItsSide
            ? child.HoldToHeightLimits(height, child.StretchesItsRows() ? Math.Max(height, child.HeightOfContent) : child.HeightOfContent)
            : height;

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
    /// Whether this item of a row is a column that has its items one below another on the page. One with vertical text,
    /// which its row has not, has them side by side, and the height of the row across them.
    /// </summary>
    private bool IsColumnDownThePage => IsColumnFlexContainer() && !IsLaidOutOnItsSide;

    /// <summary>
    /// Whether <paramref name="child"/> is a flex container or a grid that this row stretches, and that
    /// lays its own items out in the height it is stretched to: a column, which flexes and aligns them
    /// down it, a row, which stretches and aligns them across it, or a grid, which sizes its rows in it.
    /// </summary>
    private bool StretchesFlexOrGridContainer(CssBox child) =>
        InlineFloats.IsFlexOrGridContainer(child) && IsInFlowFlexItem(child) && StretchesAcrossRow(child);

    /// <summary>
    /// When <paramref name="child"/> is laid out in a line that its items can make taller: first what does not go by the height
    /// of the line (0), then tables (1), which do, but are as tall as their rows at least, and last all else that does (2).
    /// </summary>
    private int TurnInAGrowingLine(CssBox child) => StretchesTable(child) ? 1 : GoesByItsStretchedHeight(child) ? 2 : 0;

    /// <summary>
    /// Whether <paramref name="child"/> is a table that this row stretches, and that gives its rows the height it is stretched
    /// to. Not one with vertical text, which is laid out on its side.
    /// </summary>
    private bool StretchesTable(CssBox child) =>
        child.IsTable && IsInFlowFlexItem(child) && StretchesAcrossRow(child) && !IsVerticalWritingMode(child.WritingMode);

    /// <summary>
    /// The border-box height a flex item stretches to across a line <paramref name="lineCrossSize"/>
    /// tall, or <see langword="null"/> where it is not stretched.
    /// </summary>
    /// <param name="captionsHeight">How tall the captions of a table are, which its limits do not hold.</param>
    private double? StretchedFlexItemHeight(CssBox child, double lineCrossSize, double captionsHeight = 0)
    {
        if (!StretchesAcrossRow(child))
            return null;

        double target = lineCrossSize - child.ActualMarginTop - child.ActualMarginBottom;

        // §9.4 step 11 stretches "subject to the item's min/max cross size". Without the clamp
        // an item was stretched straight past its own `max-height`: every `max-height: 10px`
        // image in css-flexbox/image-as-flexitem-size-003 came out 40px tall, the full line.
        double blockEdges = child.ActualBorderTopWidth + child.ActualBorderBottomWidth
                          + child.ActualPaddingTop + child.ActualPaddingBottom;
        target = captionsHeight + blockEdges + child
            .ToContentBoxBounds(child.HeightBoundsOnThePage(), blockEdges)
            .Clamp(target - blockEdges - captionsHeight);

        // One that goes by the content is the height of an aspect ratio, where the item has one, and is known before what
        // is in the item is laid out.
        if (HasAspectRatio(child))
            target = HoldStretchedItemToItsContent(child, target);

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
    /// that height, or have a percentage of it: it breaks them into lines by the sizes they had before
    /// they were stretched across it, and only another layout gives them those. So does one that has broken its
    /// lines without that height, as what is in its items has waited for this (<see cref="WillBreakLinesOfItemAgain"/>).
    /// That is at the width the row has flexed the column to, and not the one it declares.
    /// </para>
    /// </remarks>
    private void FinishStretchedFlexColumnLayout(ILayoutEnvironment g, double borderBoxHeight)
    {
        bool isUnfinished = NeedsLayoutAtItsHeight && BreaksItsLinesWithoutAHeight;
        NeedsLayoutAtItsHeight = false;

        double contentHeight = Math.Max(0, borderBoxHeight
            - ActualPaddingTop - ActualPaddingBottom
            - ActualBorderTopWidth - ActualBorderBottomWidth);

        // If it is not, it still breaks its lines at the height that its aspect ratio gives it, and percentages refer to that.
        // Otherwise, they have had nothing to refer to yet, or another height.
        bool isStretched = IsStretchedTo(borderBoxHeight);
        double? definiteMain = isStretched ? contentHeight : null;
        var stated = StatedSizes;

        StateBorderBoxHeight(borderBoxHeight);
        _flexedHeightIsDefinite = isStretched ? null : false;

        bool isLaidOutAgain = FlexWrap is "wrap" or "wrap-reverse"
            && (isUnfinished || isStretched && _heightReferences != HeightReferences.None
                || CollectFlexColumnLines(g, CollectFlexColumnItems(), definiteMain, ResolveFlexColumnRowGap(definiteMain)).Count > 1);

        if (!isLaidOutAgain)
            FinishFlexColumnLayout(g);

        StatedSizes = stated;
        _flexedHeightIsDefinite = null;

        if (isLaidOutAgain)
        {
            LayoutFlexItemAtTargetSize(
                g, this, Size.Width + ActualMarginLeft + ActualMarginRight,
                isStretched ? borderBoxHeight + ActualMarginTop + ActualMarginBottom : null, isFinal: true);
            return;
        }

        HeightOfContent = ActualBottom - Location.Y;
        ActualBottom = Location.Y + borderBoxHeight;
        LayOutAbsposAgainstResolvedHeight(g);
    }

    /// <summary>
    /// Whether the row of this item gives it a height by stretching it to <paramref name="borderBoxHeight"/>. Not if that is the
    /// one it has already by its aspect ratio, or by its content beside that: browsers leave it as it is then.
    /// </summary>
    private bool IsStretchedTo(double borderBoxHeight) =>
        !TryGetContentHeightOfItsRatio(out _) || Math.Abs(borderBoxHeight - Size.Height) > 0.5;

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

        double stacked = FlexColumnLineLength(
            CollectFlexColumnItems(), ResolveFlexColumnRowGap(TryGetDefiniteMainAxisContentHeight()));
        _stackedLine = (stacked, stacked);

        foreach (var child in Boxes)
        {
            // A column item reaches here shrink-wrapped — the column path lays items out as
            // inline-blocks — so an empty one is zero wide and paints nothing until it is stretched.
            if (!IsInFlowFlexItem(child) || IsCollapsibleWhitespaceItem(child)
                || !ShouldStretchFlexColumnItemAcrossLine(child, contentWidth))
            {
                continue;
            }

            if (WaitsAcrossItsLine(child, contentWidth))
                continue;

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

        _stackedLine = null;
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
