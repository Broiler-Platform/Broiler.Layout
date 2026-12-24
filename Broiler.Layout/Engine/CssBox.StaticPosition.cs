using Broiler.CSS;
using System;


namespace Broiler.Layout.Engine;

internal partial class CssBox
{
    /// <summary>
    /// The sides of the rectangle this absolutely or fixed positioned box is aligned in across the page
    /// while its <c>left</c> and <c>right</c> are both <c>auto</c>, and whether it starts at the right one
    /// (CSS2.1 §10.3.7; CSS Position 3, the static position rectangle): for a box among inline content its
    /// place on its line, where both are the same, for a child of a grid what would be its area as the
    /// grid's only item, and for any other the content box of the block it is in. The direction is that of
    /// the line or the block, not of the box or its containing block.
    /// </summary>
    /// <remarks>
    /// It was the content box of the box's parent. Layout gives an inline box no place or size, so a box
    /// with <c>justify-self</c> in a <c>&lt;span&gt;</c> was aligned at the left edge of the page, or
    /// wherever moving what the span is in had taken it since, further with each layout.
    /// </remarks>
    private (double Left, double Right, bool StartsAtRight) StaticPositionSides()
    {
        if (StaticPositionInVerticalText() is var (side, _, isAtRight))
            return (side, side, isAtRight);

        var block = ContainingBlock;
        double moved = _movedWhileWaiting.Along;

        if (InlineStaticPosition is { } place && !InlineFloats.IsFlexOrGridContainer(block))
            return (place.X + moved, place.X + moved, place.IsRightToLeft);

        // A page of no given width is laid out in unbounded space first, where nothing is at the right.
        bool startsAtRight = block.Direction == CssConstants.Rtl && block.ActualRight < 90999;

        if (GridOfOutOfFlowChild is { } grid)
        {
            var area = grid.AreaOfOnlyItem(this);
            return (area.Left, area.Right, startsAtRight);
        }

        return (block.ClientLeft + moved, block.ClientRight + moved, startsAtRight);
    }

    /// <summary>
    /// The static position of this box in vertical text, and null in any other: across the page the side where the next line or block
    /// would begin, and whether that is its right one, and down the page where the text before it on its line ends. In a flex container
    /// or a grid it is where these have their first item.
    /// </summary>
    /// <remarks>
    /// The block has been laid out on its side, and turned without this box (<see cref="TransformVerticalSubtree"/>).
    /// </remarks>
    private (double Side, double Top, bool IsAtRight)? StaticPositionInVerticalText()
    {
        var block = InlineStaticPosition?.Block ?? ContainingBlock;

        if (!IsVerticalWritingMode(block.WritingMode))
            return null;

        bool isAtRight = block.IsMirroredVerticalWritingMode();

        if (block.IsFlexContainer())
            return (isAtRight ? block.ClientRight : block.ClientLeft, block.ClientTop, isAtRight);

        if (InlineFloats.IsFlexOrGridContainer(block))
        {
            var area = block.AreaOfOnlyItem(this);
            return (isAtRight ? area.Right : area.Left, area.Top, isAtRight);
        }

        // The place on its line was noted while the block was on its side: lines ran along it, and went down.
        if (InlineStaticPosition is { } place)
            return (isAtRight ? block.ActualRight - place.FromTop : block.Location.X + place.FromTop, block.Location.Y + place.FromLeft, isAtRight);

        double side = LayoutBoxUtils.GetPreviousInFlowSibling(this) is { } before
            ? isAtRight ? before.OuterLeft : before.OuterRight
            : isAtRight ? block.ClientRight : block.ClientLeft;

        return (side, block.ClientTop, isAtRight);
    }

    /// <summary>
    /// Where this absolutely or fixed positioned box, as wide as it is now, has its left border edge at
    /// its static position, aligned there by its <c>justify-self</c>.
    /// </summary>
    private double StaticPositionLeft()
    {
        var (left, right, startsAtRight) = StaticPositionSides();
        double width = ActualMarginLeft + WidthAcross() + ActualMarginRight;
        return left + AlignAtStaticPosition(right - left, width, startsAtRight) + ActualMarginLeft;
    }

    /// <summary>
    /// Where this out-of-flow child of a grid has its top border edge while its <c>top</c> and <c>bottom</c>
    /// are both <c>auto</c>: aligned by its <c>align-self</c>, or the grid's <c>align-items</c>, in the height
    /// the grid has now.
    /// </summary>
    private double StaticPositionTop(CssBox grid)
    {
        var area = grid.AreaOfOnlyItem(this);
        double height = ActualMarginTop + (WillBeVerticalTransposed() ? Size.Width : Size.Height) + ActualMarginBottom;

        return area.Top + ActualMarginTop + GridAxisAlignmentOffset(
            AlignSelf, grid.AlignItems, area.Bottom - area.Top - height,
            startIsFar: false, selfStartIsFar: IsVerticalWritingMode(WritingMode) && Direction == CssConstants.Rtl);
    }

    /// <summary>
    /// Moves this out-of-flow child of a grid, laid out already, to where its alignment has it down the page
    /// while its <c>top</c> and <c>bottom</c> are both <c>auto</c>.
    /// </summary>
    private void AlignInItsGridAreaHeight()
    {
        if (GridOfOutOfFlowChild is not { } grid
            || Top is not (null or CssConstants.Auto) || Bottom is not (null or CssConstants.Auto))
        {
            return;
        }

        double dy = StaticPositionTop(grid) - Location.Y;

        if (Math.Abs(dy) > 0.01)
            OffsetTop(dy);
    }

    /// <summary>
    /// How wide the box is on the page: one in a vertical writing mode is laid out on its side, and its
    /// height there is what will be its width.
    /// </summary>
    private double WidthAcross() => WillBeVerticalTransposed() ? GetShrinkToFitHeight() : Size.Width;

    /// <summary>
    /// The width this absolutely or fixed positioned box may take of its containing block while its
    /// <c>left</c> and <c>right</c> are both <c>auto</c> (CSS2.1 §10.3.7): from its static position to the
    /// side of the containing block it extends to, which is the other one with <c>justify-self: end</c>,
    /// and as much on both sides as there is on the smaller with <c>center</c>.
    /// </summary>
    /// <remarks>
    /// It was the whole containing block, so that text in a box after a word near the end of its line ran
    /// out of the containing block, where browsers wrap it.
    /// </remarks>
    private double RoomAtStaticPosition()
    {
        var (containingLeft, _, containingWidth, _) = PositionedContainingBlockBox();

        // A flex or grid container puts its children in their places itself, and so does an anchor the box
        // it has; and in vertical text neither the place nor the width is what it will be on the page.
        if (InlineFloats.IsFlexOrGridContainer(ContainingBlock)
            || PositionArea is not (null or "" or "none") || JustifySelf is "anchor-center"
            || IsVerticalWritingMode(ContainingBlock.WritingMode) || WillBeVerticalTransposed())
        {
            return containingWidth;
        }

        // How much of the box is left of the point it is aligned to: none, all or half of it.
        var (left, right, startsAtRight) = StaticPositionSides();
        double before = -AlignAtStaticPosition(0, 1, startsAtRight);
        double point = left + (right - left) * before;
        double roomBefore = point - containingLeft;
        double roomAfter = containingLeft + containingWidth - point;

        return Math.Max(0, before == 0 ? roomAfter : before == 1 ? roomBefore : 2 * Math.Min(roomBefore, roomAfter));
    }

    /// <summary>
    /// How far from the left side of its static position rectangle, <paramref name="rectangleWidth"/> wide,
    /// <c>justify-self</c> has the margin box of this box, <paramref name="width"/> wide.
    /// </summary>
    /// <remarks>
    /// <c>start</c> and <c>end</c> are those of the text around the box, <c>self-start</c> and
    /// <c>self-end</c> its own. The box is at the start without <c>justify-self</c>, where nothing aligns it
    /// (<see cref="Engine.InlineStaticPosition.IsAligned"/>), and in a vertical containing block, where
    /// <c>justify-self</c> says how far down the page it goes. A child of a grid is aligned as its items are,
    /// by the grid's <c>justify-items</c> where it has no <c>justify-self</c>.
    /// </remarks>
    private double AlignAtStaticPosition(double rectangleWidth, double width, bool startsAtRight)
    {
        if (GridOfOutOfFlowChild is { } grid)
        {
            return GridAxisAlignmentOffset(
                JustifySelf, grid.JustifyItems, rectangleWidth - width, startsAtRight, selfStartIsFar: StartsAtRight);
        }

        string alignment = JustifySelf?.Trim().ToLowerInvariant() ?? CssConstants.Auto;

        if (alignment is CssConstants.Auto or CssConstants.Normal or "stretch" or "anchor-center"
            || InlineStaticPosition is { IsAligned: false }
            || IsVerticalWritingMode(FindPositionedContainingBlock().WritingMode))
        {
            alignment = "start";
        }

        return ResolveAbsposSelfAlignment(
            "unsafe " + StripSafeUnsafe(alignment), 0, rectangleWidth, 0, rectangleWidth, width,
            isRtl: startsAtRight, startIsLow: !startsAtRight, selfStartIsHigh: StartsAtRight);
    }

    /// <summary>
    /// Whether the box's own start across the page, for <c>self-start</c>, is its right side: where its text
    /// starts, or, if that is vertical, its first line.
    /// </summary>
    private bool StartsAtRight =>
        IsVerticalWritingMode(WritingMode) ? IsMirroredVerticalWritingMode() : Direction == CssConstants.Rtl;

    /// <summary>
    /// Whether the containing block of this absolutely or fixed positioned box, which is <paramref name="width"/> wide, has its
    /// start across the page at the right (<see cref="StartsAtRight"/>), as in right-to-left text.
    /// </summary>
    /// <remarks>
    /// The viewport has its start where the <c>&lt;body&gt;</c> has it, or the root element of a page without one (CSS Writing
    /// Modes 4 §8). A page of no given width is laid out in unbounded space first, where nothing is at the right.
    /// </remarks>
    private bool ContainingBlockStartsAtRight(double width)
    {
        if (width > 90999)
            return false;

        CssBox block;

        if (Position == CssConstants.Fixed && LayoutEnvironment != null)
            FixedPositioningViewport(out block);
        else
            block = FindPositionedContainingBlock();

        if (block.ParentBox is null || block.IsNestedViewportRoot)
        {
            block = block.Boxes.Find(static box => box.IsRootElement) ?? block;
            block = block.Boxes.Find(static box => box.IsBody) ?? block;
        }

        return block.StartsAtRight;
    }

    /// <summary>
    /// The box this absolutely or fixed positioned one is placed against: the padding box of its containing
    /// block, or for a fixed one the viewport.
    /// </summary>
    private (double Left, double Top, double Width, double Height) PositionedContainingBlockBox()
    {
        if (Position == CssConstants.Fixed && LayoutEnvironment != null)
        {
            var viewport = FixedPositioningViewport();
            return (viewport.X, viewport.Y, viewport.Width, viewport.Height);
        }

        GetAbsoluteContainingBlockPaddingBox(
            FindPositionedContainingBlock(), out double left, out double top, out double width, out double height);
        return (left, top, width, height);
    }
}
