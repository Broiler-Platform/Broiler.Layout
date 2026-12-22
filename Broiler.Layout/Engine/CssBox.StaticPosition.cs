using System.Drawing;

using Broiler.CSS;

namespace Broiler.Layout.Engine;

partial class CssBox
{
    /// <summary>
    /// Where the last layout of this absolutely or fixed positioned box found it would stand in the
    /// flow (CSS 2.1 §10.3.7, §10.6.4). It is placed there, first by the size it has before its content
    /// is laid out, and again by the one it comes to (<see cref="PlaceByUsedWidth"/>).
    /// </summary>
    /// <remarks>
    /// Held as it is from the corner of the block whose flow that is, with which it moves.
    /// </remarks>
    private StaticPosition _staticPosition;

    private StaticPosition StaticPositionInFlow
    {
        get
        {
            var block = ContainingBlock.Location;
            return _staticPosition.Moved(block.X, block.Y);
        }

        set
        {
            var block = ContainingBlock.Location;
            _staticPosition = value.Moved(-block.X, -block.Y);
        }
    }

    /// <summary>
    /// The static position of this out-of-flow box: where a line has it, or a flex container, or else
    /// the start of its containing block, below what is before it.
    /// </summary>
    /// <param name="left">Where its border box starts in a containing block that starts at the left.</param>
    /// <param name="top">Where its border box starts below what is before it.</param>
    /// <remarks>
    /// <para>
    /// The containing block here is the one the box would have in the flow, and in right-to-left text
    /// that starts at its right (§10.3.7: "the direction of the element establishing the
    /// static-position containing block"). Every box was put at its left: in a right-to-left 300px
    /// block, a 100px one stood 0px in, where browsers put it 200px in, and one of 2,000px reached out
    /// at its right, where browsers have it reach out at its left.
    /// </para>
    /// <para>
    /// A flex container gives an out-of-flow child its static position (CSS Flexbox §4.1). Asked here,
    /// every layout of the child finds it there, and not only the container's own
    /// (<see cref="LayoutOutOfFlowFlexChildren"/>): the line an inline-flex container is on lays the
    /// container's out-of-flow children out again (LayoutOutOfFlowInlineDescendants), and put them after
    /// the items before them, as it would in a block.
    /// </para>
    /// <para>
    /// So does a grid container: the start of its content, or of the child's grid area where that is its
    /// containing block (CSS Grid §9.2).
    /// </para>
    /// </remarks>
    private StaticPosition FindStaticPosition(double left, double top)
    {
        if (_isOutOfTurnedFlow)
            return StaticPositionInFlow;

        var position = new StaticPosition(left - ActualMarginLeft, top - ActualMarginTop);

        if (InlineStaticPosition is { } inline)
            position = inline;
        else if (StaticRightEdge() is { } right)
            position = position with { X = right, FromRight = true };

        if (ParentBox is { } flexContainer && flexContainer.IsFlexContainer())
        {
            position = new StaticPosition(
                flexContainer.OutOfFlowFlexChildLeft(this) - ActualMarginLeft,
                flexContainer.IsRowFlexContainer() ? flexContainer.ClientTop : position.Y);
        }

        if (ParentBox is { Display: "grid" or "inline-grid" } grid)
        {
            var area = GridArea ?? RectangleF.FromLTRB(
                (float)grid.ClientLeft, (float)grid.ClientTop, (float)(grid.ClientLeft + grid.AvailableWidth), (float)grid.ClientTop);
            bool fromRight = area.Right <= 90999 && grid.StartsAtRight();

            position = new StaticPosition(fromRight ? area.Right : area.Left, area.Top, fromRight);
        }

        return position;
    }

    /// <summary>
    /// The grid area of this absolutely positioned child of a grid container, where that is its
    /// containing block (<see cref="CssBoxProperties.GridAreaContainingBlock"/>), as it is on the page.
    /// </summary>
    private RectangleF? GridArea
    {
        get
        {
            if (GridAreaContainingBlock is not { } area || ParentBox is not { } grid)
                return null;

            area.Offset(grid.Location);
            return area;
        }

        set
        {
            if (value is { } area && ParentBox is { } grid)
            {
                area.Offset(-grid.Location.X, -grid.Location.Y);
                GridAreaContainingBlock = area;
            }
        }
    }

    /// <summary>
    /// The right edge of the content of this box's containing block in the flow, where that starts at
    /// its right; null where it starts at its left, or is laid out in unbounded space, to find the width
    /// of its content.
    /// </summary>
    private double? StaticRightEdge()
    {
        var containing = ContainingBlock;
        double right = containing.ClientLeft + containing.AvailableWidth;

        return right <= 90999 && containing.StartsAtRight() ? right : null;
    }

    /// <summary>
    /// Where the border box of this out-of-flow box starts at its static position, at the size given.
    /// </summary>
    private (double Left, double Top) AtStaticPosition(double width, double height)
    {
        var position = StaticPositionInFlow;

        return (position.FromRight ? position.X - ActualMarginRight - width : position.X + ActualMarginLeft,
            position.FromBottom ? position.Y - ActualMarginBottom - height : position.Y + ActualMarginTop);
    }

    /// <summary>
    /// Whether, in the tree of which this box is the root, a box out of the flow may be too wide for
    /// where it is (see <see cref="FitBoxesEndingAtTheText"/>).
    /// </summary>
    private bool _holdsBoxesEndingAtTheText;

    /// <summary>
    /// Whether the width this box takes as wide as its content is held to the room beside its static
    /// position.
    /// </summary>
    private bool _fitsStaticPosition;

    /// <summary>
    /// Lays the boxes in this one again that are out of the flow, as wide as their content, and reach
    /// out of their containing block at the left from a static position at their right: no wider than
    /// the room there is up to it.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.3.7 takes the static position off the width such a box may have. That position is
    /// known only once each box around it has its place, which one on a line, in a row or in a table gets
    /// after it is laid out with what is in it. Until then the box may take the whole of its containing
    /// block: a note with a line of text in it, in a right-to-left column 300px from the left of the
    /// page, was as wide as the page and began 724px left of it, where nothing can be scrolled to and
    /// browsers wrap it within the 300px.
    /// </remarks>
    private void FitBoxesEndingAtTheText(ILayoutEnvironment g)
    {
        foreach (var child in Boxes)
        {
            if (child.Display == CssConstants.None)
                continue;

            if (child.ReachesOutFromStaticPosition())
            {
                child._fitsStaticPosition = true;

                try
                {
                    child.PerformLayout(g);
                }
                finally
                {
                    child._fitsStaticPosition = false;
                }
            }

            child.FitBoxesEndingAtTheText(g);
        }
    }

    private bool ReachesOutFromStaticPosition()
    {
        // The lines of a box of vertical text do not take their length from the room across the page.
        if (!CssBoxHelper.IsOutOfFlowPositioned(this) || !_staticPosition.FromRight
            || !IsAuto(Left) || !IsAuto(Right)
            || !(string.IsNullOrEmpty(Width) || Width == CssConstants.Auto || IsIntrinsicSizingWidthKeyword(Width))
            || WillBeVerticalTransposed())
        {
            return false;
        }

        GetPositioningArea(out double areaLeft, out _, out _, out _);

        return Location.X - ActualMarginLeft < areaLeft - 0.5;
    }

    /// <summary>The root of the tree this box is in.</summary>
    private CssBox Root
    {
        get
        {
            var root = this;
            while (root.ParentBox is { } parent)
                root = parent;

            return root;
        }
    }

    private static bool IsAuto(string? inset) => inset is null or CssConstants.Auto;

    /// <summary>
    /// Where the left edge of this out-of-flow box's border box, <paramref name="width"/> wide, goes by
    /// its <c>left</c> and <c>right</c> in the area it is positioned in, which starts at
    /// <paramref name="areaLeft"/> and is <paramref name="areaWidth"/> wide; null where both are
    /// <c>auto</c>.
    /// </summary>
    private double? LeftByInsets(double areaLeft, double areaWidth, double width)
    {
        if (KeepsToRightInset())
            return areaLeft + areaWidth - ParseUsedLength(Right, areaWidth) - ActualMarginRight - width;

        return IsAuto(Left) ? null : areaLeft + ParseUsedLength(Left, areaWidth) + ActualMarginLeft;
    }

    /// <summary>
    /// Whether it is its <c>right</c> this out-of-flow box is placed by, and not its <c>left</c>.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.3.7: of two insets and a width, one gives way, <c>right</c> in a containing block of
    /// left-to-right text and <c>left</c> in one of right-to-left text, or of vertical text whose lines go
    /// from right to left (CSS Writing Modes 4 §7.1), unless an <c>auto</c> margin
    /// takes what is left on its side. The box was always placed by its <c>left</c>: with
    /// <c>left: 5px; right: 15px; width: 100px</c> in a right-to-left 300px block it stood 5px in, where
    /// browsers put it 185px in.
    /// </remarks>
    private bool KeepsToRightInset()
    {
        if (IsAuto(Left) || IsAuto(Right))
            return !IsAuto(Right);

        return IsSpecifiedMarginLeftAuto != IsSpecifiedMarginRightAuto
            ? IsSpecifiedMarginLeftAuto
            : FindPositioningBox().StartsAtRightAcrossPage();
    }

    /// <summary>
    /// Whether it is its <c>bottom</c> this out-of-flow box is placed by, and not its <c>top</c>: the
    /// same down the page (§10.6.4), where only vertical text can start at the bottom.
    /// </summary>
    private bool KeepsToBottomInset()
    {
        if (IsAuto(Top) || IsAuto(Bottom))
            return !IsAuto(Bottom);

        return IsSpecifiedMarginTopAuto != IsSpecifiedMarginBottomAuto
            ? IsSpecifiedMarginTopAuto
            : FindPositioningBox().StartsAtBottom();
    }

    /// <summary>
    /// Places this absolutely or fixed positioned box by its width, which is known by now, where its
    /// <c>right</c> or its static position holds its right edge.
    /// </summary>
    private void PlaceByUsedWidth()
    {
        if (IsAuto(Right) && !(IsAuto(Left) && _staticPosition.FromRight))
            return;

        double width = ActualRight - Location.X;
        if (width <= 0)
            width = Size.Width;

        GetPositioningArea(out double areaLeft, out _, out double areaWidth, out _);

        float dx = (float)(LeftByInsets(areaLeft, areaWidth, width) ?? AtStaticPosition(width, 0).Left) - Location.X;
        if (dx != 0)
            OffsetLeftInFlow(dx);
    }

    /// <summary>
    /// Places this absolutely or fixed positioned box by its height, which is known by now, where its
    /// <c>bottom</c> or its static position holds its bottom edge.
    /// </summary>
    private void PlaceByUsedHeight()
    {
        bool byBottom = KeepsToBottomInset();
        if (!byBottom && !(IsAuto(Top) && _staticPosition.FromBottom))
            return;

        double height = ActualBottom - Location.Y;
        if (height <= 0)
            height = Size.Height;

        GetPositioningArea(out _, out double areaTop, out _, out double areaHeight);

        double top = byBottom
            ? areaTop + areaHeight - ParseUsedLength(Bottom, areaHeight) - ActualMarginBottom - height
            : AtStaticPosition(0, height).Top;

        // The bottom edge goes with it: ActualBottom is Location.Y and the height.
        float dy = (float)top - Location.Y;
        if (dy != 0)
            OffsetTopInFlow(dy);
    }

    /// <summary>
    /// The area this absolutely or fixed positioned box is positioned in: the padding box of its
    /// containing block, or the viewport.
    /// </summary>
    private void GetPositioningArea(out double left, out double top, out double width, out double height)
    {
        if (Position == CssConstants.Fixed)
        {
            var viewport = FixedPositioningViewport();
            (left, top, width, height) = (viewport.X, viewport.Y, viewport.Width, viewport.Height);
            return;
        }

        GetAbsoluteContainingBlockPaddingBox(FindPositionedContainingBlock(), out left, out top, out width, out height);
    }

    /// <summary>
    /// The box whose text says where the area this absolutely or fixed positioned box is positioned in
    /// starts: the one that establishes its containing block, or that of its whole page.
    /// </summary>
    private CssBox FindPositioningBox() =>
        Position == CssConstants.Fixed ? FindFixedContainingBlock() : FindPositionedContainingBlock();
}
