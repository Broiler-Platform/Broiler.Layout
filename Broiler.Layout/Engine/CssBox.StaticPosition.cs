using Broiler.CSS;
using System;


namespace Broiler.Layout.Engine;

internal partial class CssBox
{
    /// <summary>
    /// The sides of the rectangle this absolutely or fixed positioned box is aligned in across the page
    /// while its <c>left</c> and <c>right</c> are both <c>auto</c>, and whether it starts at the right one
    /// (CSS2.1 §10.3.7; CSS Position 3, the static position rectangle): for a box among inline content its
    /// place on its line, where both are the same, and for any other the content box of the block it is
    /// in. The direction is that of the line or the block, not of the box or its containing block.
    /// </summary>
    /// <remarks>
    /// It was the content box of the box's parent. Layout gives an inline box no place or size, so a box
    /// with <c>justify-self</c> in a <c>&lt;span&gt;</c> was aligned at the left edge of the page, or
    /// wherever moving what the span is in had taken it since, further with each layout.
    /// </remarks>
    private (double Left, double Right, bool StartsAtRight) StaticPositionSides()
    {
        var block = ContainingBlock;

        if (InlineStaticPosition is { } place && !InlineFloats.IsFlexOrGridContainer(block))
            return (place.X, place.X, place.IsRightToLeft);

        // In vertical text the direction is down the page. And a page of no given width is laid out in
        // unbounded space first, where nothing is at the right.
        bool startsAtRight = block.Direction == CssConstants.Rtl
            && !IsVerticalWritingMode(block.WritingMode)
            && block.ActualRight < 90999;

        return (block.ClientLeft, block.ClientRight, startsAtRight);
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
    /// <c>justify-self</c> says how far down the page it goes.
    /// </remarks>
    private double AlignAtStaticPosition(double rectangleWidth, double width, bool startsAtRight)
    {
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
    private bool StartsAtRight => WritingMode switch
    {
        "vertical-rl" => true,
        "vertical-lr" => false,
        _ => Direction == CssConstants.Rtl,
    };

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
