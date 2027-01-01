using Broiler.CSS;
using System;
using System.Collections.Generic;
using System.Drawing;


namespace Broiler.Layout.Engine;

/// <summary>
/// The sides of a grid area that grid lines give an absolutely positioned child of a grid, from the left and
/// the top border edge of the grid. Null on a side where the child names no line (CSS Grid §9.1).
/// </summary>
internal readonly record struct GridAreaLines(double? Left, double? Top, double? Right, double? Bottom);

/// <summary>
/// CSS Grid §6.2, §11.1: a grid lays its items out in their grid areas, once it has sized its columns.
/// </summary>
/// <remarks>
/// <para>
/// An item used to be laid out first, on a line of the grid and as wide as its content, and was only
/// resized to its area afterwards, or, by the track pass, laid out a second time. Resized alone, it kept
/// its content where the narrow layout had put it: in a 200px grid, the two items of a flex container
/// with <c>justify-content: flex-end</c> stood 0 and 40px in, where browsers have them 130 and 170px in.
/// The columns are sized from what the items measure (<see cref="GetMinMaxWidth"/>), which takes no
/// layout but of what is in a column that wraps (<see cref="TryGetFlexIntrinsicContentWidths"/>), so an
/// item is laid out only where its area is known.
/// </para>
/// <para>
/// Its height sizes the rows, and the rows can then make it taller, which what is in a flex container or
/// a nested grid depends on. So an item is laid out up to twice: for its height, and then for good. Were
/// each of the two layouts to lay the items of a grid nested in the item out twice again, the innermost
/// of ten nested grids would be laid out 1,024 times. Two rules keep it at two for every one of them:
/// </para>
/// <list type="bullet">
/// <item>While an item is laid out for its height alone, the grids in it lay theirs out for their heights
/// alone, too, and leave the rest for the layout that counts (<see cref="IsLaidOutProvisionally"/>).</item>
/// <item>The height an item has at a width holds for the whole layout of the page, and is not found
/// again when its grid is laid out again (<see cref="GridItemLayout"/>).</item>
/// </list>
/// </remarks>
internal partial class CssBox
{
    /// <summary>What the grid that holds this item knows of the item's layout.</summary>
    private sealed class GridItemLayout
    {
        // The heights the item's content has given it in one layout of the page (CssBox._pageLayout), by the
        // width of its area and its own in that, and where its top was.
        public object? PageLayout;
        public List<ItemContentHeight> ContentHeights { get; } = [];

        /// <summary>The one in the item's area, once the grid's layout in progress has found it.</summary>
        public double? ContentHeight;

        /// <summary>
        /// Whether the grid's layout in progress has laid the item out, and the height it stated for that, or
        /// null where it left the item's height to its content.
        /// </summary>
        public bool IsLaidOut;
        public double? StatedHeight;

        /// <summary>
        /// Whether the item is being laid out, and for its height alone, and where the grid has its border box
        /// for that.
        /// </summary>
        public bool IsInProgress;
        public bool IsForItsHeightAlone;
        public PointF Place;

        /// <summary>
        /// For an item with a limit of its height that goes by its content, what its limits come to but for that
        /// (<see cref="HeightLimitsInArea"/>), once the grid knows how tall the item's area is.
        /// </summary>
        public (double Least, double Most)? HeightLimits;
    }

    /// <summary>
    /// How tall an item is by its content in an area <paramref name="AreaWidth"/> wide, <paramref name="Width"/> wide itself and
    /// with its top at <paramref name="Top"/>.
    /// </summary>
    /// <param name="HeightOfContent">What <see cref="CssBox.HeightOfContent"/> was.</param>
    /// <param name="LeastHeight">What <see cref="CssBox.LeastHeight"/> was, for a table.</param>
    /// <param name="CaptionsHeight">What <see cref="CssBox.CaptionsHeight"/> was, for a table.</param>
    private readonly record struct ItemContentHeight(
        double AreaWidth, double Width, double Top, double Height, double HeightOfContent, double LeastHeight, double CaptionsHeight);

    /// <summary>What the layout in progress of a grid is part of.</summary>
    /// <param name="PageLayout">The layout of the page, null outside one.</param>
    /// <param name="ProvisionalBox">The nearest box around the grid, or the grid itself, whose layout in
    /// progress is provisional (<see cref="IsLaidOutProvisionally"/>), or null.</param>
    /// <param name="IsInAGridItem">Whether another grid is laying out an item this one is in.</param>
    /// <param name="IsLaidOutAgain">Whether a column flex container lays the grid out again at another width,
    /// and takes no height from this layout.</param>
    private readonly record struct GridLayoutContext(
        object? PageLayout, CssBox? ProvisionalBox, bool IsInAGridItem, bool IsLaidOutAgain);

    private GridItemLayout? _gridItemLayout;
    private GridLayoutContext _gridLayoutContext;

    // The layout of the page in progress, on its root, and null between two.
    private object? _pageLayout;

    // The same, from any box on the page, also one in a frame, which is laid out by itself (CssBox._layoutRoot).
    private object? PageLayout => ParentBox is { } parent ? parent.PageLayout : _pageLayout;

    // Whether this box is being laid out, and will place the boxes that go by its height again once it has one.
    private bool _awaitsItsHeight;

    /// <summary>
    /// Whether the last layout of this box was provisional and left something in it unfinished, the items of a
    /// grid or the column passes of a flex container, for the layout that follows.
    /// </summary>
    internal bool HasUnfinishedContent { get; set; }

    /// <summary>
    /// Whether the layout in progress of this box is one that finds its height, or its width, and is followed
    /// by another that gives it the size and the place it keeps, if it needs that or this one left something
    /// in it unfinished (<see cref="HasUnfinishedContent"/>).
    /// </summary>
    /// <remarks>
    /// A grid lays an item out for its height first (<see cref="FinishItemLayout"/> follows), a column flex
    /// container lays one out as wide as its content before it stretches and flexes it
    /// (<see cref="IsLaidOutAgainByItsColumn"/>), a row one before it knows how tall its line is
    /// (<see cref="IsLaidOutAgainByItsRow"/>), a table lays a cell with percentages of its height in it out
    /// for its row first (<see cref="FinishInItsRow"/> follows), and a box that goes by the height of its
    /// containing block is laid out before that has one (<see cref="LayOutAbsposAgainstResolvedHeight"/>). Were a
    /// grid in the box to finish its items in both layouts, each box around it of this kind would double the
    /// layouts of what is in it.
    /// </remarks>
    private bool IsLaidOutProvisionally =>
        _gridItemLayout is { IsForItsHeightAlone: true }
        || _awaitsItsRow
        || IsLaidOutAgainByItsColumn || IsLaidOutAgainByItsRow
        || Position == CssConstants.Absolute && DependsOnContainingBlockHeight()
            && FindPositionedContainingBlock()._awaitsItsHeight;

    /// <summary>
    /// Whether this is an item its grid lays out in its grid area, and not on the grid's lines before that.
    /// </summary>
    /// <remarks>
    /// The rest are measured on the lines still. A box with nothing in it has nothing to lay out there, unless
    /// its height follows from its width. A replaced box and a form control have sizes of their own, a
    /// subgrid is laid out into the tracks of the grid around it, and a box with vertical text in a grid without
    /// is laid out turned by a right angle.
    /// <para>
    /// A button is laid out in its area, too. It was measured on the lines as the other form controls are, and wherever its
    /// column was narrower than its text on one line, the grid gave up its columns, as it did not know how tall the button
    /// was in one. A grid without a template for its rows had one column with any button in it.
    /// </para>
    /// </remarks>
    internal bool IsLaidOutInItsGridArea =>
        (Boxes.Count > 0 || TryParseAspectRatio(AspectRatio, out _)) && Words.Count == 0
        && IsSizedByItsGridArea
        && !StartsWithSubgrid(GridTemplateColumns) && !StartsWithSubgrid(GridTemplateRows);

    /// <summary>
    /// Whether this is a grid item whose width and height follow from its declarations and its grid area
    /// alone: a block-level box in the flow that is not replaced or a form control, and has vertical
    /// text only if the grid has. Both are laid out on their sides then, as they would be with horizontal text.
    /// A button is such a box as well.
    /// </summary>
    /// <remarks>
    /// A table is as large as its cells need besides. It was measured on the grid's lines and then only resized: in a 120px
    /// row it was 120px tall, and its cells ended where their content did. And a grid with tracks that it names on one axis
    /// alone was laid out as one column, without those, for a table in it.
    /// </remarks>
    private bool IsSizedByItsGridArea =>
        ParentBox is { Display: "grid" or "inline-grid" } grid
        && (IsBlock || IsTable || Display == CssConstants.ListItem)
        && Float == CssConstants.None
        && Position is not (CssConstants.Absolute or CssConstants.Fixed)
        && !IsReplaced && (!IsFormControl || IsButton)
        && IsVerticalWritingMode(WritingMode) == IsVerticalWritingMode(grid.WritingMode);

    /// <summary>Whether this is an item with nothing in it, which its grid leaves on its lines for that.</summary>
    private bool IsEmptyInItsGridArea => IsSizedByItsGridArea && Boxes.Count == 0 && Words.Count == 0;

    /// <summary>
    /// Gives <paramref name="item"/>, in which there is nothing to lay out in its area (<see cref="IsLaidOutInItsGridArea"/>),
    /// the height that it asks of its row. Where that is one of a percentage, it was one of the grid until now.
    /// </summary>
    /// <remarks>
    /// The item has been laid out on this grid's lines, or in an inline grid as a block of it, and a percentage was one of the
    /// grid there: with <c>height: 100%</c>, an empty item made its row as tall as all of the grid.
    /// </remarks>
    private void TakeHeightWithoutItsArea(CssBox item)
    {
        if (!HasAPercentageForItsHeight(item) && !item.HasPercentagePadding)
            return;

        // Without items, too, a grid has the rows of its template.
        if (item.Display == "grid" && item.IsEmptyInItsGridArea && !item.AppliesSizeContainment)
        {
            RelayoutItem(item, borderBoxWidth: null, borderBoxHeight: null);
        }
        else if (HeightWithoutItsArea(item) is { } height)
        {
            item.Size = new SizeF(item.Size.Width, (float)height);
            item.ActualBottom = item.Location.Y + height;
        }
    }

    /// <summary>
    /// The height that <paramref name="item"/>, in which there is nothing, asks of its row: the one it declares, or none.
    /// Where that or a limit of it is a percentage, it is one of the area, whose height is not known yet. One in its padding
    /// is of the area's width, which is. Null for an item with anything in it, which has to be laid out.
    /// </summary>
    private static double? HeightWithoutItsArea(CssBox item)
    {
        if (!item.IsEmptyInItsGridArea || item.IsLaidOutInItsGridArea || item.AppliesSizeContainment
            || item.Display is not (CssConstants.Block or "flex"))
        {
            return null;
        }

        // With a `max-height` that goes by its content, it has none.
        double edges = item.ToBorderBoxHeight(0);
        double height = IsGiven(item.Height) && !IsSizeByContent(item.FrameMaxHeight)
            ? item.ResolveSpecifiedHeightToBorderBox(item.ParseUsedHeight(item.Height, 0))
            : edges;
        var limits = item.ToContentBoxBounds(item.ResolveBlockSizeBounds(), edges);

        return edges + limits.Clamp(height - edges);
    }

    /// <summary>
    /// Starts a layout of this grid's items: none has been laid out in it yet, and the words in them are
    /// measured, for the widths the columns are sized from.
    /// </summary>
    private void StartGridItemLayout()
    {
        bool any = false;

        foreach (var child in Boxes)
        {
            child.AbsposGridLines = null;
            child.GridAreaHeight = null;

            if (!child.IsLaidOutInItsGridArea)
                continue;

            var layout = child._gridItemLayout ??= new GridItemLayout();
            (layout.IsLaidOut, layout.ContentHeight) = (false, null);
            any = true;
        }

        _gridLayoutContext = FindGridLayoutContext();

        if (any)
            EnsureDescendantWordsMeasured(LayoutEnvironment);
    }

    /// <summary>
    /// How wide a grid is where the room for it has no end, as in a page of no given width, which is laid out in 99999px first:
    /// as wide as its columns ask for (CSS Grid §5.2). 0 for any other box, which is as wide as what is on its lines.
    /// </summary>
    /// <remarks>
    /// So was a grid, but it lays its items out in their areas, and not on its lines (<see cref="IsLaidOutInItsGridArea"/>). It had
    /// no width then, and all text in it broke after every word: the page came out as wide as the longest of those.
    /// </remarks>
    internal double WidthOfGridInUnlimitedSpace()
    {
        if (Display is not ("grid" or "inline-grid"))
            return 0;

        EnsureDescendantWordsMeasured(LayoutEnvironment);
        GetMinMaxWidth(out _, out double maxContent);
        return double.IsNaN(maxContent) ? 0 : maxContent;
    }

    /// <remarks>
    /// <para>
    /// What a grid leaves unfinished moves nothing around it, as its rows are sized. But an inline box stands on
    /// a baseline that comes from what is in it, and the line around it is as tall as that makes it: a grid in
    /// one finishes its items at once, but for a box out of the flow, whose height moves nothing. The cells of a
    /// row would do the same if they were aligned by their baselines, but they are not yet: they stand at the top
    /// of their row then.
    /// </para>
    /// <para>
    /// A column flex container stacks its items by the heights they have after it stretched them, and does not
    /// need those before. One that wraps breaks its lines at them, though, and one that is reversed flexes the
    /// items from them into its height, where it has one, and keeps an item from being less tall than that by
    /// its <c>flex-basis</c>. One with vertical text does not stack them again
    /// (<see cref="ApplyFlexColumnMainAxisSizing"/>).
    /// </para>
    /// </remarks>
    private GridLayoutContext FindGridLayoutContext()
    {
        CssBox? provisionalBox = null;
        bool isInAGridItem = false, setsABaseline = false, isLaidOutAgain = false;
        var box = this;

        while (true)
        {
            // What has waited in a column is laid out as in the layout of the item that it was left out of, but that
            // has been stretched by now.
            var waitedFor = box._hasWaitedFor;
            box = waitedFor ?? box;

            bool isOutOfFlow = box.Position is CssConstants.Absolute or CssConstants.Fixed;

            isInAGridItem |= box._gridItemLayout is { IsInProgress: true };

            if (provisionalBox == null && (isOutOfFlow || !setsABaseline) && box.IsLaidOutProvisionally)
                provisionalBox = box;

            setsABaseline = !isOutOfFlow && (setsABaseline || box.IsInline);

            if (box.LaidOutIn is not { } container)
                return new GridLayoutContext(box.PageLayout, provisionalBox, isInAGridItem, isLaidOutAgain);

            isLaidOutAgain |= waitedFor is null && container.WillStretchColumnItem(box)
                && container.FlexWrap is not ("wrap" or "wrap-reverse")
                && !IsVerticalWritingMode(container.WritingMode)
                && (string.Equals(container.FlexDirection?.Trim(), "column", StringComparison.OrdinalIgnoreCase)
                    || !IsGiven(box.UsedFlexBasis(isWidth: false))
                        && container.TryGetDefiniteMainAxisContentHeight() is null);
            box = container;
        }
    }

    /// <summary>
    /// Records how far right and down in the document this grid's items reach, with what they hold, now that
    /// they are in their areas.
    /// </summary>
    /// <remarks>
    /// Every other box records that as it is laid out, but an item was not in its area then: see
    /// <see cref="RelayoutItem"/>. A grid in an item of another leaves it to that one.
    /// </remarks>
    private void RecordGridItemExtents()
    {
        if (!_gridLayoutContext.IsInAGridItem && !_gridLayoutContext.IsLaidOutAgain)
            RecordExtents(Boxes);
    }

    /// <summary>
    /// Records how far right and down in the document <paramref name="boxes"/> reach, with what they hold.
    /// </summary>
    private void RecordExtents(IReadOnlyList<CssBox> boxes)
    {
        // What is in the window is not on the page, also where the grid is in a box that is fixed there.
        if (IsFixed)
            return;

        float right = 0, bottom = 0;

        foreach (var child in boxes)
            Reach(child);

        var environment = LayoutEnvironment;
        environment.ActualSize = CommonUtils.Max(environment.ActualSize,
            new SizeF(right - environment.RootLocation.X, bottom - environment.RootLocation.Y));

        void Reach(CssBox box)
        {
            if (box.Display == CssConstants.None || box.Position == CssConstants.Fixed)
                return;

            // An inline box is where its lines have it.
            if (box.Display != CssConstants.Inline && box.Size.Width < 90999)
            {
                right = Math.Max(right, box.Location.X + box.Size.Width);
                bottom = Math.Max(bottom, box.Location.Y + box.Size.Height);
            }

            foreach (var child in box.Boxes)
                Reach(child);
        }
    }

    /// <summary>
    /// Finds the height <paramref name="item"/> has by its content in an area
    /// <paramref name="areaWidth"/> wide, and gives the item that and its width there.
    /// </summary>
    /// <param name="left">Where the item's margin box is, as far as the grid knows by now. A line that a page
    /// ends in goes to the next page, and makes the item taller (<see cref="CssRect.BreakPage"/>).</param>
    /// <param name="top">As <paramref name="left"/>.</param>
    private void FindItemContentHeight(CssBox item, double left, double top, double areaWidth)
    {
        var layout = item._gridItemLayout!;
        double width = ItemWidthInArea(item, areaWidth);

        if (_gridLayoutContext.IsLaidOutAgain)
        {
            item.Size = new SizeF((float)width, 0);
            return;
        }

        object? pageLayout = _gridLayoutContext.PageLayout;

        if (pageLayout == null || !ReferenceEquals(layout.PageLayout, pageLayout))
        {
            layout.PageLayout = pageLayout;
            layout.ContentHeights.Clear();
        }

        left += item.ActualMarginLeft;
        top += item.ActualMarginTop;

        int known = layout.ContentHeights.FindIndex(found =>
            Math.Abs(found.Width - width) < 0.01 && Math.Abs(found.AreaWidth - areaWidth) < 0.01
            && (Math.Abs(found.Top - top) < 0.01
                || !IsAcrossPages(found.Top, found.Height) && !IsAcrossPages(top, found.Height)));

        if (known < 0)
        {
            LayOutItem(item, left, top, width, height: null, forItsHeightAlone: true);
            known = layout.ContentHeights.Count;
            layout.ContentHeights.Add(new(
                areaWidth, width, top, item.Size.Height, item.HeightOfContent, item.LeastHeight, item.CaptionsHeight));
        }

        var content = layout.ContentHeights[known];
        layout.ContentHeight = content.Height;
        (item.HeightOfContent, item.LeastHeight, item.CaptionsHeight) =
            (content.HeightOfContent, content.LeastHeight, content.CaptionsHeight);
        item.Size = new SizeF((float)width, (float)content.Height);
    }

    /// <summary>
    /// Finds the height of <paramref name="item"/> as <see cref="FindItemContentHeight"/> does, if it is a block-level image
    /// with a percentage for its height or a limit of that, and returns whether it is. While the rows were sized, that had
    /// nothing to refer to, and now it has the area.
    /// </summary>
    private bool FindImageHeightInItsArea(CssBox item, double left, double top, double areaWidth)
    {
        if (_gridLayoutContext.IsLaidOutAgain
            || CssLayoutEngine.WrappedImageOf(item) is not { } image || !HasAPercentageForItsHeight(image))
        {
            return false;
        }

        LayOutItem(item, left + item.ActualMarginLeft, top + item.ActualMarginTop, ItemWidthInArea(item, areaWidth),
            height: null, forItsHeightAlone: true);
        item._gridItemLayout!.ContentHeight = item.Size.Height;
        return true;
    }

    /// <summary>
    /// Lays <paramref name="item"/> out for good at the size its grid area gives it, where it has not been
    /// laid out in this layout of the grid, or was laid out as if it had another height.
    /// </summary>
    /// <param name="left">Where the grid places the item's border box.</param>
    /// <param name="top">As <paramref name="left"/>.</param>
    /// <param name="isDefinite">Whether the height comes from the area, and not from the item's content.</param>
    private void FinishItemLayout(
        CssBox item, double left, double top, double borderBoxWidth, double borderBoxHeight, bool isDefinite)
    {
        if (_gridLayoutContext.IsLaidOutAgain)
            return;

        var layout = item._gridItemLayout!;

        if (layout.IsLaidOut && !item.HasUnfinishedContent && Math.Abs(item.Size.Width - borderBoxWidth) < 0.5
            && (layout.StatedHeight is { } stated
                ? Math.Abs(stated - borderBoxHeight) < 0.01
                : !ItemReadsItsHeight(item, borderBoxHeight, layout.ContentHeight, isDefinite)))
            return;

        if (_gridLayoutContext.ProvisionalBox is { } provisional)
        {
            provisional.HasUnfinishedContent = true;
            return;
        }

        bool isHeldToALimit = layout.ContentHeight is { } content && Math.Abs(borderBoxHeight - content) > 0.5
            || IsHeldToAHeightLimit(item, borderBoxHeight);

        LayOutItem(item, left, top, borderBoxWidth, isDefinite || isHeldToALimit ? borderBoxHeight : null, forItsHeightAlone: false,
            isDefinite: isDefinite || IsGiven(item.Height) || item.TryGetContentHeightOfItsRatio(out _));
    }

    /// <param name="isDefinite">Whether percentages in the item refer to <paramref name="height"/>, where that is given. One that
    /// comes from the item's content is not definite, also if its <c>min-height</c> or <c>max-height</c> holds it.</param>
    private void LayOutItem(
        CssBox item, double left, double top, double borderBoxWidth, double? height, bool forItsHeightAlone,
        bool isDefinite = true)
    {
        var layout = item._gridItemLayout!;
        layout.Place = new PointF((float)left, (float)top);
        (layout.IsInProgress, layout.IsForItsHeightAlone) = (true, forItsHeightAlone);
        item._flexedHeightIsDefinite = isDefinite ? null : false;
        layout.HeightLimits = !forItsHeightAlone && item.HasHeightLimitsByContent && item.GridAreaHeight is { } areaHeight
            ? HeightLimitsInArea(item, areaHeight) : null;

        try
        {
            RelayoutItem(item, borderBoxWidth, height);
        }
        finally
        {
            (layout.IsInProgress, layout.IsForItsHeightAlone) = (false, false);
            item._flexedHeightIsDefinite = null;
        }

        (layout.IsLaidOut, layout.StatedHeight) = (true, height);
    }

    /// <summary>
    /// Whether a page ends within a box <paramref name="height"/> tall at <paramref name="top"/>.
    /// </summary>
    private bool IsAcrossPages(double top, double height)
    {
        var environment = LayoutEnvironment;
        double pageHeight = environment.PageSize.Height;

        if (pageHeight <= 0 || pageHeight >= UnpaginatedPageExtent)
            return false;

        return Math.Floor((top - environment.MarginTop) / pageHeight)
            != Math.Floor((top + height - environment.MarginTop) / pageHeight);
    }

    /// <summary>
    /// Moves <paramref name="item"/> to where this grid places its border box, from where the item's own
    /// layout left it, and what it holds with it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS2.1 §9.4.3: a relatively positioned item takes up its area and is then shifted by its offset, as
    /// its own layout shifted it. Moved into its area from where that layout left it, it lost the offset.
    /// </para>
    /// <para>
    /// A box in the item that is positioned against something outside it stays where that has it
    /// (<see cref="OffsetLeftInFlow"/>).
    /// </para>
    /// </remarks>
    private void MoveItemTo(CssBox item, double left, double top)
    {
        var (relativeX, relativeY) = item.RelativePositionOffset();
        double dx = left + relativeX - item.Location.X;
        double dy = top + relativeY - item.Location.Y;

        if (Math.Abs(dx) > 0.01)
            item.OffsetLeftInFlow(dx);

        if (Math.Abs(dy) > 0.01)
            item.OffsetTopInFlow(dy);
    }

    /// <summary>
    /// Whether what <paramref name="item"/> holds is laid out by the item's own height, and that is not the
    /// height its content was laid out by when it gave the item <paramref name="contentHeight"/>.
    /// </summary>
    /// <remarks>
    /// The line of a flex container is as tall as the container, and so are the rows of a grid together, and those
    /// of a table; a percentage height of a box in the item refers to it (CSS2.1 §10.5), a grid item that fills its
    /// area having a definite height (CSS Grid §6.2). Anything else stands at the item's top however tall it is.
    /// </remarks>
    /// <param name="isOfItsArea">Whether the height comes from the area, and not from the item's content.</param>
    private static bool ItemReadsItsHeight(CssBox item, double height, double? contentHeight, bool isOfItsArea)
    {
        bool isContainer = item.IsFlexContainer() || item.Display is "grid" or "inline-grid";

        if ((isContainer || item.IsTable) && (contentHeight is not { } content || Math.Abs(height - content) > 0.5))
            return true;

        // Nothing in a table refers to the height of the table itself, but to those of its rows.
        if (item.IsTable)
            return false;

        // Its own height was as definite in that layout as it is now, and so was one that comes from its width by a
        // ratio, unless a limit has made it another since.
        bool isHeldToAnother = contentHeight is { } laidOut && Math.Abs(height - laidOut) > 0.5;

        if (!isHeldToAnother && (IsGiven(item.Height) || item.TryGetContentHeightOfItsRatio(out _)))
            return false;

        if (isContainer && (item.HasAreaSizeByRatio
                || IsPercentage(item.RowGap) || IsPercentage(item.GridTemplateRows) || IsPercentage(item.GridAutoRows)))
            return true;

        if (IsHeldToAHeightLimit(item, height))
            return true;

        bool isColumn = item.IsColumnFlexContainer();

        foreach (var child in item.Boxes)
        {
            if (child.Display == CssConstants.None || child.Position is CssConstants.Absolute or CssConstants.Fixed)
                continue;

            if (HasAPercentageForItsHeight(child))
                return true;

            // So does one in an anonymous block, as an image is, or in an inline box. A column flexes that block, though,
            // and what is in it refers to the height it gets.
            if (isOfItsArea && !isColumn && child.HasNoHeightForPercentages
                && FindReferencesToTheHeightOf(child) == HeightReferences.Unresolved)
            {
                return true;
            }

            // A column's items flex into it from a percentage of its height, too, but 0% of it, as `flex: 1`
            // has it, leaves an item as tall as its content. A row's item with an aspect ratio is as wide as its
            // stretched height makes it.
            if (isColumn && IsPercentage(child.FlexBasis)
                    && !(child.IsAsTallAsItsContentAtLeast && ParseFlexLengthOrZero(child, child.FlexBasis, 100) <= 0)
                || item.IsRowFlexContainer() && (child.IsReplaced || TryParseAspectRatio(child.AspectRatio, out _)))
                return true;
        }

        return false;
    }

    private static bool IsPercentage(string? size) => size != null && size.Contains('%');

    /// <summary>Whether <paramref name="size"/> is a length, and no keyword or percentage.</summary>
    private static bool IsGiven(string? size) =>
        !string.IsNullOrEmpty(size) && size is not (CssConstants.Auto or CssConstants.None)
        && !size.Contains('%') && !IsStretch(size)
        && !IsIntrinsicSizingWidthKeyword(size) && !IsIntrinsicSizingHeightKeyword(size);

    /// <summary>
    /// Whether <paramref name="item"/> is a column flex container that is <paramref name="height"/> tall by its
    /// <c>min-height</c> or <c>max-height</c>. That is applied to the height its items give it once they are
    /// laid out, where they share the height it leaves. The line of a row flex container is held to the limits
    /// as it is laid out, and so are the rows of a grid.
    /// </summary>
    private static bool IsHeldToAHeightLimit(CssBox item, double height)
    {
        if (!item.IsColumnFlexContainer())
            return false;

        var (least, most) = BorderBoxHeightLimits(item);
        return item.IsMinHeightOnThePageSpecified && height <= least + 0.5 || height >= most - 0.5;
    }

    /// <summary>
    /// The width of <paramref name="item"/>'s border box in an area <paramref name="areaWidth"/> wide
    /// (CSS Grid §6.2): the area's where it stretches, and otherwise the one its own <c>width</c> says or
    /// its content fits in, held to its minimum and maximum. A percentage is one of the area.
    /// </summary>
    private double ItemWidthInArea(CssBox item, double areaWidth)
    {
        if (item.IsHorizontalTable)
            return TableWidthInArea(item, areaWidth);

        double filled = areaWidth - item.ActualMarginLeft - item.ActualMarginRight;

        if (!item.IsSizedByItsGridArea)
        {
            if (item.TellsItsSizeByAttributes && !IsStretch(item.SpecifiedWidth) && IsPercentageWidth(item.Width))
            {
                return item.HoldToWidthLimits(
                    item.ResolveSpecifiedWidthToBorderBox(item.ParseUsedWidth(item.Width, areaWidth)), areaWidth);
            }

            bool fills = ItemFillsAreaWidth(item);
            double own = fills && filled > 0 ? filled : item.Size.Width;

            if (!IsVerticalTextHeldInItsArea(item))
                return fills ? own : HoldToStretch(item, own, filled, isWidth: true);

            double edges = item.ToBorderBoxWidth(0);
            double held = edges + item.ToContentBoxBounds(item.WidthBoundsOnThePage(areaWidth), edges).Clamp(own - edges);
            return HoldToStretch(item, held, filled, isWidth: true);
        }

        string width = item.SpecifiedWidth;
        double used;

        // A column can be 0px wide, as in `0fr 1fr`. In a grid that is, and whose columns are not sized, the items are as wide as
        // they need.
        if (ItemFillsAreaWidth(item) && (filled > 0 || _hasColumns || ClientRight > ClientLeft))
        {
            used = Math.Max(0, filled);
        }
        else if ((string.IsNullOrEmpty(width) || width == CssConstants.Auto) && CssLayoutEngine.BlockLevelImageOf(item) is { } image)
        {
            used = image.MeasureAsItem(LayoutEnvironment, filled);
        }
        else if (string.IsNullOrEmpty(width) || width == CssConstants.Auto || IsStretch(width) || IsIntrinsicSizingWidthKeyword(width))
        {
            item.GetMinMaxWidth(out double min, out double max);

            if (item.HasNaturalWidth && IsIntrinsicSizingWidthKeyword(width))
                min = max;

            used = width switch
            {
                "min-content" => min,
                "max-content" => max,
                _ => Math.Min(Math.Max(min, filled), max),
            };
        }
        else
        {
            used = item.ResolveSpecifiedWidthToBorderBox(item.ParseLengthWithLineHeight(item.Width, areaWidth));
        }

        // What the height of an item makes of its `auto` width is found once it has one (ItemWidthFollowsItsHeight).
        used = item.HoldToWidthLimits(
            used, areaWidth, throughItsRatio: !IsAutoSize(width) && !HasHeightGivenInItsArea(item));

        // Here, a table has vertical text, and so has the grid. Both are laid out on their sides, and its columns are beside
        // one another in that.
        double least = item.IsTable ? item.LeastTableWidth() : item.ToBorderBoxWidth(0);
        return Math.Max(HoldToStretch(item, used, filled, isWidth: true), least);
    }

    /// <summary>
    /// The width of <paramref name="table"/>'s border box in an area <paramref name="areaWidth"/> wide: the one its own
    /// <c>width</c> says, the area's where it stretches, or the one its columns fit in, held to its <c>min-width</c> and
    /// <c>max-width</c>, and to what its columns need. A percentage is one of the area.
    /// </summary>
    /// <remarks>
    /// A table was not laid out in its area as other items are (<see cref="IsLaidOutInItsGridArea"/>), but on the lines of the
    /// grid first. Then it was as wide as its area, whatever its limits said, and with a percentage for its width, too: in a
    /// 400px grid, 400px with <c>min-width: 440px</c>, with <c>max-width: 60px</c> and with <c>width: 50%</c>. One that is still
    /// laid out on the lines, has none of them and does not stretch keeps the width that it has there.
    /// </remarks>
    private double TableWidthInArea(CssBox table, double areaWidth)
    {
        double filled = areaWidth - table.ActualMarginLeft - table.ActualMarginRight;
        string width = table.SpecifiedWidth;
        double used;

        if (IsSizeConstraintLength(width))
        {
            used = table.ResolveSpecifiedWidthToBorderBox(table.ParseUsedWidth(width, areaWidth));
        }
        else if (ItemFillsAreaWidth(table) && filled > 0)
        {
            used = filled;
        }
        else if (!table.HasWidthLimits && !table.IsLaidOutInItsGridArea)
        {
            return table.Size.Width;
        }
        else
        {
            var (least, greatest) = CssLayoutEngineTable.GetContentWidths(table, needsEnd: false);
            used = table.WidthByContent(IsSizeByContent(width) ? width : "fit-content", areaWidth, least, greatest) ?? least;
        }

        used = table.HoldToWidthLimits(used, areaWidth, isOnALine: true);
        return Math.Max(HoldToStretch(table, used, filled, isWidth: true), table.WidthForColumns());
    }

    /// <summary>
    /// Whether this is an item of a grid with a natural size, which only a <c>&lt;canvas&gt;</c> has here
    /// (<see cref="CssBoxProperties.IntrinsicReplacedSize"/>): there is nothing in it that wraps, so its size follows from
    /// that and its area's width, and needs no layout.
    /// </summary>
    private bool IsCanvasItem(out SizeF natural)
    {
        natural = default;

        if (IntrinsicReplacedSize is null || Words.Count > 0
            || ParentBox is not { Display: "grid" or "inline-grid" } grid || IsVerticalWritingMode(grid.WritingMode))
            return false;

        return TryGetNaturalReplacedSize(out natural);
    }

    /// <summary>
    /// What a <c>&lt;canvas&gt;</c> asks of the columns it is in: its own width, where a percentage for that or for its
    /// <c>max-width</c>, which is one of theirs, does not let it be as narrow as they are (CSS Sizing 3 §5.2.2).
    /// </summary>
    private bool TryMeasureCanvasItem(out double min, out double max)
    {
        min = max = 0;

        if (!IsCanvasItem(out _))
            return false;

        // A writing mode of its own does not turn it (ResolveCanvasContentSize).
        var stated = StatedSizes;
        if (IsLaidOutOnItsSide)
            StatedSizes = (SpecifiedHeight, SpecifiedWidth);

        bool isMeasured = TryGetReplacedContentWidths(out double least, out double greatest);

        // As for an image (GridItemInlineContribution).
        if (Width == "max-content")
            least = greatest;

        StatedSizes = stated;
        (min, max) = (ToBorderBoxWidth(least), ToBorderBoxWidth(greatest));
        return isMeasured;
    }

    /// <summary>
    /// Gives a <c>&lt;canvas&gt;</c> the size it has in an area <paramref name="areaWidth"/> wide and
    /// <paramref name="areaHeight"/> tall, or null for a height that its row does not have yet, of which a percentage is
    /// <c>auto</c>. One size follows from the other by its ratio, whichever its style or the area gives it.
    /// </summary>
    /// <remarks>
    /// It had the size it was measured with on a line of the grid, where a percentage is one of all the grid's width, and
    /// was as tall as its row. Where it was wider than its column, the whole grid was laid out as one column.
    /// </remarks>
    private bool TrySizeCanvasItem(double areaWidth, double? areaHeight = null)
    {
        if (!IsCanvasItem(out var natural))
            return false;

        var stated = StatedSizes;
        string height = SpecifiedHeightOnThePage;

        if (ParentBox!.ItemFillsAreaWidth(this))
            StateBorderBoxWidth(areaWidth - ActualMarginLeft - ActualMarginRight);

        if (areaHeight is { } filled && ParentBox.ItemFillsAreaHeight(this))
            StateBorderBoxHeight(filled - ActualMarginTop - ActualMarginBottom);
        else if (height?.Contains('%') == true)
            StateHeight(areaHeight is { } basis ? FormatGridPx(StatedHeight(ParseUsedLength(height, basis))) : CssConstants.Auto);

        ResolveCanvasContentSize(natural, areaWidth, limitBasis: areaWidth, out double contentWidth, out double contentHeight);
        StatedSizes = stated;

        Size = new SizeF((float)ToBorderBoxWidth(contentWidth), (float)ToBorderBoxHeight(contentHeight));
        ActualRight = Location.X + Size.Width;
        ActualBottom = Location.Y + Size.Height;
        return true;
    }

    /// <summary>
    /// The content size of a <c>&lt;canvas&gt;</c> by the sizes it has now, which its caller puts back. A writing mode
    /// of its own does not turn what is drawn on it, nor, in a grid without vertical text, its sizes.
    /// </summary>
    private void ResolveCanvasContentSize(
        SizeF natural, double availableWidth, double limitBasis, out double contentWidth, out double contentHeight)
    {
        if (IsLaidOutOnItsSide)
            StatedSizes = (SpecifiedHeight, SpecifiedWidth);

        ResolveReplacedContentSize(natural, availableWidth, out contentWidth, out contentHeight, limitBasis: limitBasis);
    }

    /// <summary>
    /// Gives an <c>&lt;svg&gt;</c>, a frame or a video the size it has in an area <paramref name="areaWidth"/> wide, if its height
    /// goes by its content (<see cref="TryGetHeightOfReplacedContent"/>). One in percent does for as long as its row has none.
    /// </summary>
    private bool TrySizeByContentInArea(double areaWidth)
    {
        if (!TellsItsSizeByAttributes || AppliesSizeContainment || IsGiven(SpecifiedHeight))
            return false;

        Size = new SizeF((float)ParentBox!.ItemWidthInArea(this, areaWidth), Size.Height);
        TryGetHeightOfReplacedContent(out double height);

        var (least, most) = WithLimitsByReplacedContent(BorderBoxHeightLimits(this));
        Size = new SizeF(Size.Width, (float)Math.Max(least, Math.Min(height, most)));
        ActualRight = Location.X + Size.Width;
        ActualBottom = Location.Y + Size.Height;
        return true;
    }

    /// <summary>
    /// The height of <paramref name="item"/>'s border box in an area <paramref name="areaHeight"/> tall, as
    /// <see cref="ItemWidthInArea"/> has its width. The item has the height its content gave it. Where its area gives it
    /// another, a limit that goes by the content is still to hold that, once the item is laid out in it
    /// (<see cref="HoldItemToItsLimits"/>). A table can turn out larger than both have it, where it was not laid out in its area
    /// before.
    /// </summary>
    private double ItemHeightInArea(CssBox item, double areaHeight)
    {
        double filled = areaHeight - item.ActualMarginTop - item.ActualMarginBottom;
        double used = item.Size.Height;
        bool byContent = false;

        if (ItemFillsAreaHeight(item))
        {
            // So can a row, as that of a closed `0fr` fold.
            if (filled > 0 || item.IsSizedByItsGridArea)
                used = Math.Max(0, filled);
        }
        else if ((item.IsSizedByItsGridArea || item.TellsItsSizeByAttributes) && item.SpecifiedHeight?.Contains('%') == true)
        {
            used = item.CaptionsHeight + item.ResolveSpecifiedHeightToBorderBox(item.ParseUsedLength(item.Height, areaHeight));
        }
        else
        {
            // Its own layout has held it to its limits, but for a percentage of the area. What is in it is still to be laid out in
            // the height that such a maximum leaves.
            byContent = !IsPercentage(item.MaxHeightOnThePage);
        }

        used = item.IsSizedByItsGridArea || item.TellsItsSizeByAttributes || IsVerticalTextHeldInItsArea(item)
            ? HoldItemToItsLimits(item, used, areaHeight, byContent)
            : HoldToStretch(item, used, filled, isWidth: false);

        // CSS 2.1 §17.5.3: a table is as tall as its rows need at the least, and runs out of an area that is lower. One that
        // has not been laid out in its area yet tells how tall that is once it is (PlaceItemInArea).
        bool isKnown = !item.IsLaidOutInItsGridArea || item._gridItemLayout?.ContentHeight is not null;
        return item.IsTable && !item.IsLaidOutOnItsSide && isKnown ? Math.Max(used, item.LeastHeight) : used;
    }

    /// <summary>
    /// <paramref name="height"/>, that of the border box of <paramref name="item"/>, held to its <c>min-height</c> and
    /// <c>max-height</c>.
    /// </summary>
    /// <remarks>
    /// One that goes by the content holds the item last, as in a flex row (<see cref="HoldStretchedItemToItsContent"/>): a
    /// percentage in the item refers to the height that it has without, and the rows of a grid stretch to that. An item with
    /// nothing in it is as tall as its padding and borders, unless it is a grid with rows of its own.
    /// </remarks>
    /// <param name="byContent">Whether those that go by the content count, too: the item has been laid out at that height.</param>
    private double HoldItemToItsLimits(CssBox item, double height, double areaHeight, bool byContent)
    {
        var (least, most) = HeightLimitsInArea(item, areaHeight);

        // Where a ratio gives the item its width from its height, it is as tall by that width as it is.
        if (byContent && item.HasHeightLimitsByContent && item.IsSizedByItsGridArea
            && !(item.HasAreaSizeByRatio && ItemWidthFollowsItsHeight(item, height, areaHeight)))
        {
            if (item.IsLaidOutInItsGridArea)
            {
                (least, most) = item.WithLimitsByContent(least, most, item.HeightOfContent);
            }
            else if (item.Boxes.Count == 0 && IsNoneOrEmptyTemplate(item.GridTemplateRows))
            {
                (least, most) = item.WithLimitsByContent(least, most,
                    item.ToBorderBoxHeight(item.AppliesSizeContainment ? item.ContainedIntrinsicContentHeight : 0));
            }
        }

        return Math.Max(least, Math.Min(height, most));
    }

    /// <summary>
    /// The least and the greatest height of the border box of <paramref name="item"/> in an area <paramref name="areaHeight"/>
    /// tall, as far as they do not go by what is in it.
    /// </summary>
    private static (double Least, double Most) HeightLimitsInArea(CssBox item, double areaHeight)
    {
        var (least, most) = item.WithLimitsByReplacedContent(BorderBoxHeightLimits(item, areaHeight));

        // As a maximum, `stretch` is a percentage of the area already, but such a minimum is left to the grid (StretchSize).
        if (IsStretch(item.HasLimitsTurnedWithItsContainer ? item.SpecifiedMinWidth : item.SpecifiedMinHeight))
            least = Math.Max(least, areaHeight - item.ActualMarginTop - item.ActualMarginBottom);

        return (least, most);
    }

    /// <summary>
    /// Whether <paramref name="item"/>, which its area alone does not size, has vertical text, and is held to its limits here
    /// all the same. Where it does not stretch, it is as large as its layout on the grid's lines has made it, but a percentage
    /// was not known there, and one that stretches was not held at all. A table has held itself, as far as its cells let it.
    /// </summary>
    private static bool IsVerticalTextHeldInItsArea(CssBox item) =>
        item.HasTurnedLimits() && item.Display is not (CssConstants.Table or CssConstants.InlineTable);

    /// <summary>
    /// The least and the greatest height the border box of <paramref name="item"/> can have by its
    /// <c>min-height</c> and <c>max-height</c>, percentages of which refer to its area's height. It is never
    /// less tall than its padding and borders. The limits of a table do not hold its captions.
    /// </summary>
    private static (double Least, double Most) BorderBoxHeightLimits(CssBox item, double? areaHeight = null)
    {
        double edges = item.ToBorderBoxHeight(0);
        var content = item.ToContentBoxBounds(item.HeightBoundsOnThePage(areaHeight), edges);

        return (item.CaptionsHeight + edges + content.Min, item.CaptionsHeight + edges + content.Max);
    }

    /// <summary>
    /// Whether this is a table with captions and a limit for its height. That does not hold the captions, so they have to be
    /// laid out before anyone can tell what the two come to.
    /// </summary>
    private bool HasCaptionsBesideItsLimits =>
        IsTable && (MinHeightOnThePage != "0" || MaxHeightOnThePage != "none")
        && Boxes.Exists(static box => box.Display == CssConstants.TableCaption);

    /// <summary>
    /// Whether <paramref name="item"/> is as wide as its grid area, less its margins (CSS Grid §6.2): its
    /// <c>width</c> is <c>auto</c>, <c>justify-self</c> stretches it, and neither side margin is
    /// <c>auto</c>, which takes the space instead (§10.2). A subgrid is, whatever they say (CSS Grid 2 §9).
    /// </summary>
    private bool ItemFillsAreaWidth(CssBox item) =>
        StartsWithSubgrid(item.GridTemplateColumns)
        || ItemFillsArea(item, item.SpecifiedWidthOnThePage, item.JustifySelf, JustifyItems,
            item.IsSpecifiedMarginLeftAuto || item.IsSpecifiedMarginRightAuto);

    /// <summary>
    /// Whether <paramref name="item"/> is as tall as its grid area, as <see cref="ItemFillsAreaWidth"/> has
    /// its width.
    /// </summary>
    /// <remarks>
    /// An item that has a width, by its <c>width</c> or that of its area, and a preferred aspect ratio takes
    /// its height from those instead, unless its own <c>align-self</c> stretches it: <c>normal</c> does not
    /// (CSS Grid §6.2), nor a box with a natural size, as a <c>&lt;canvas&gt;</c>. A grid without an
    /// <c>align-items</c> has <c>stretch</c> here for that <c>normal</c>.
    /// </remarks>
    private bool ItemFillsAreaHeight(CssBox item)
    {
        if (StartsWithSubgrid(item.GridTemplateRows))
            return true;

        if (!ItemFillsArea(item, item.SpecifiedHeightOnThePage, item.AlignSelf, AlignItems,
                item.IsSpecifiedMarginTopAuto || item.IsSpecifiedMarginBottomAuto))
            return false;

        if (item.IsCanvasItem(out _) && !IsStretch(item.SpecifiedHeight) && IsNormalAlignment(item.AlignSelf, CssConstants.Normal))
            return false;

        return !item.HasAreaSizeByRatio
            || IsStretch(item.SpecifiedHeight) || !IsNormalAlignment(item.AlignSelf, CssConstants.Normal)
            || !IsGiven(item.SpecifiedWidth) && !IsPercentage(item.SpecifiedWidth) && !ItemFillsAreaWidth(item);
    }

    /// <summary>
    /// Whether this is a grid item one of whose sizes can follow from the other, by its <c>aspect-ratio</c>.
    /// </summary>
    private bool HasAreaSizeByRatio => IsSizedByItsGridArea && TryParseAspectRatio(AspectRatio, out _);

    /// <summary>
    /// Whether this grid item, whose width follows from its height (<see cref="ItemWidthFollowsItsHeight"/>), is being laid out
    /// as wide as its area, before its grid gives it that width.
    /// </summary>
    private bool HasWidthOfItsAreaUntilPlaced =>
        ParentBox is { Display: "grid" or "inline-grid" } grid && StatedSizes.Width is not null
        && IsNormalAlignment(JustifySelf, grid.JustifyItems);

    /// <summary>
    /// Whether the width of <paramref name="item"/>, <paramref name="height"/> tall in its area, follows from
    /// that height by its <c>aspect-ratio</c>: where its width is <c>auto</c> and nothing stretches it
    /// explicitly, and its height is given, or its area's, or held to a limit. One that comes from the item's
    /// content, or from its width by the ratio, says nothing of the width.
    /// </summary>
    private bool ItemWidthFollowsItsHeight(CssBox item, double height, double areaHeight)
    {
        if (!string.IsNullOrEmpty(item.Width) && item.Width != CssConstants.Auto)
            return false;

        if (!item.IsSizedByItsGridArea)
            return !ItemFillsAreaWidth(item);

        if (ItemFillsAreaWidth(item) && !IsNormalAlignment(item.JustifySelf, JustifyItems))
            return false;

        if (ItemFillsAreaHeight(item) || IsGiven(item.SpecifiedHeight) || IsPercentage(item.SpecifiedHeight))
            return true;

        var (least, most) = BorderBoxHeightLimits(item, areaHeight);
        return item.IsMinHeightOnThePageSpecified && height <= least + 0.01 || height >= most - 0.01;
    }

    /// <summary>
    /// Whether <paramref name="item"/> has its height in its area whatever is in it: by its <c>height</c>, or because its own
    /// <c>align-self</c> stretches it.
    /// </summary>
    private static bool HasHeightGivenInItsArea(CssBox item) =>
        !IsAutoSize(item.SpecifiedHeight) && !IsIntrinsicSizingHeightKeyword(item.SpecifiedHeight)
        || UsedSelfAlignment(item.AlignSelf, CssConstants.Normal).Keyword == "stretch";

    private static bool ItemFillsArea(CssBox item, string size, string self, string items, bool hasAutoMargin)
    {
        if (IsStretch(size))
            return true;

        // Of an item that is measured on the grid's lines, a percentage is known there of the whole grid
        // alone, and is taken for the area's size.
        if (!string.IsNullOrEmpty(size) && size.EndsWith('%'))
            return !item.IsSizedByItsGridArea && !item.IsCanvasItem(out _) && !item.TellsItsSizeByAttributes;

        if (!string.IsNullOrEmpty(size) && size != CssConstants.Auto
            || hasAutoMargin && item.IsSizedByItsGridArea || !SelfAlignmentStretches(self, items))
            return false;

        // CSS Box Alignment §6.1: `normal` — the default — behaves as `start`, not `stretch`, for a
        // *replaced* box with a natural size, so a <canvas> grid item keeps its own size instead of
        // being pulled out to the track. Only the default is overridden; an explicit
        // `justify-self: stretch` still stretches.
        return item.IntrinsicReplacedSize is not { Width: > 0, Height: > 0 } || !IsNormalAlignment(self, items);
    }

    /// <summary>
    /// How far from the left of its area, <paramref name="areaWidth"/> wide, <paramref name="item"/> is with its
    /// margins where its border box is <paramref name="width"/> wide.
    /// </summary>
    private double OffsetInAreaWidth(CssBox item, double areaWidth, double width)
    {
        double free = areaWidth - item.ActualMarginLeft - item.ActualMarginRight - width;

        return OffsetByAutoMargins(free, item.IsSpecifiedMarginLeftAuto, item.IsSpecifiedMarginRightAuto, IsRightToLeft())
            ?? GridAxisAlignmentOffset(item.JustifySelf, JustifyItems, free, IsRightToLeft(), item.IsRightToLeft());
    }

    /// <summary>How far from the top of its area it is, as <see cref="OffsetInAreaWidth"/>.</summary>
    private double OffsetInAreaHeight(CssBox item, double areaHeight, double height)
    {
        double free = areaHeight - item.ActualMarginTop - item.ActualMarginBottom - height;

        return OffsetByAutoMargins(free, item.IsSpecifiedMarginTopAuto, item.IsSpecifiedMarginBottomAuto, startIsFar: false)
            ?? GridAxisAlignmentOffset(item.AlignSelf, AlignItems, free, startIsFar: false, selfStartIsFar: false);
    }

    /// <summary>
    /// CSS Grid §10.2: where an item's <c>auto</c> margins along one axis put it in the space it leaves of its
    /// area. They do so before anything aligns it, and one that leaves none is at the start. Null where neither
    /// margin is <c>auto</c>.
    /// </summary>
    private static double? OffsetByAutoMargins(double free, bool isNearAuto, bool isFarAuto, bool startIsFar) =>
        !isNearAuto && !isFarAuto ? null
        : free <= 0 ? (startIsFar ? free : 0)
        : !isNearAuto ? 0
        : isFarAuto ? free / 2 : free;

    /// <summary>The grid this box is an out-of-flow child of, if that is laid out across the page.</summary>
    private CssBox? GridOfOutOfFlowChild =>
        Position is CssConstants.Absolute or CssConstants.Fixed
        && ParentBox is { Display: "grid" or "inline-grid" } grid && !IsVerticalWritingMode(grid.WritingMode)
            ? grid : null;

    /// <summary>
    /// CSS Grid §9.2: the area an out-of-flow child of this grid would have as its only item, which it stands
    /// in while its insets are <c>auto</c>. It is as large as the grid's content box, or where the grid is the
    /// child's containing block, as its padding box between the lines the child names (§9.1).
    /// </summary>
    /// <remarks>
    /// In a grid on a line, or in another grid or a column flex container, which first lays it out as if it was
    /// on one, the child stood below the items before it, where browsers have it over the first.
    /// </remarks>
    private (double Left, double Top, double Right, double Bottom) AreaOfOnlyItem(CssBox child)
    {
        if (child.Position != CssConstants.Absolute || !IsPositioned)
            return (ClientLeft, ClientTop, ClientRight, ClientBottom);

        child.GetAbsoluteContainingBlockPaddingBox(this, out double left, out double top, out double width, out double height);
        return (left, top, left + width, top + height);
    }
}
