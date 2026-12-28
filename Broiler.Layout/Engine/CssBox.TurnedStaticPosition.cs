using Broiler.CSS;
using System.Drawing;


namespace Broiler.Layout.Engine;

// The static position of an absolutely or fixed positioned box in vertical text (CSS Position 3, the static position rectangle).
//
// The text is laid out on its side and turned afterwards (ApplyVerticalWritingModeFlow), and the box is not turned with it: it is as
// wide and as high as it is on the page from the start. So what is turned is the rectangle it is aligned in, and it is aligned there
// then. It stayed where the flow had come to on its side: in a vertical-rl block after 70px of other content, it was 70px down, and not
// at the top and 70px from the right.
internal partial class CssBox
{
    /// <summary>
    /// How far the static position rectangle of this absolutely or fixed positioned box is below the top of its containing block in the
    /// flow, where it is not on a line.
    /// </summary>
    private double _staticTopInBlock;

    /// <summary>The static position rectangle of this box on the page, once the vertical text around it is turned.</summary>
    private TurnedStaticPosition? _turnedStaticPosition;

    /// <summary>A static position rectangle on the page.</summary>
    /// <param name="Block">The block it is measured from, and goes with.</param>
    /// <param name="FromBlock">The rectangle, from the top left of that.</param>
    /// <param name="StartsAtRight">Whether the first line is the one at the right.</param>
    /// <param name="StartsAtBottom">Whether the lines start at the bottom.</param>
    /// <param name="IsAligned">Whether <c>justify-self</c> and <c>align-self</c> align the box there.</param>
    private readonly record struct TurnedStaticPosition(
        CssBox Block, RectangleF FromBlock, bool StartsAtRight, bool StartsAtBottom, bool IsAligned);

    /// <summary>Notes where the static position rectangle of this box will be on the page. The text is still on its side.</summary>
    private void TurnStaticPosition(VerticalTurn turn)
    {
        // Text in vertical text that is turned on its own, and turned already.
        if (_turnedStaticPosition != null || ParentBox is not { } parent)
            return;

        var block = ContainingBlock;
        bool isRightToLeft = block.Direction == CssConstants.Rtl;
        bool isAligned = true;
        RectangleF rectangle;

        if (parent.IsFlexContainer())
        {
            // The place of the box itself, which is as wide here as it will be high.
            block = parent;
            double height = ActualMarginTop + OwnHeightOnThePage + ActualMarginBottom;
            rectangle = new RectangleF((float)parent.OutOfFlowFlexChildOuterLeft(this, height), (float)parent.ClientTop, (float)height, 0);
            isRightToLeft = isAligned = false;
        }
        else if (parent.Display is "grid" or "inline-grid")
        {
            block = parent;
            isRightToLeft = parent.Direction == CssConstants.Rtl;
            rectangle = parent.AreaOfOnlyItemOnItsSide(this);
        }
        else if (InlineStaticPosition is { } place)
        {
            block = place.Block;
            isRightToLeft = place.IsRightToLeft;
            isAligned = place.IsAligned;
            rectangle = new RectangleF((float)place.X, (float)place.Y, 0, (float)place.Height);
        }
        else
        {
            rectangle = RectangleF.FromLTRB((float)block.ClientLeft, (float)(block.Location.Y + _staticTopInBlock),
                (float)block.ClientRight, (float)(block.Location.Y + _staticTopInBlock));
        }

        var blockOnThePage = turn.Turn(new RectangleF(block.Location, new SizeF(block.Size.Width, (float)(block.ActualBottom - block.Location.Y))));
        rectangle = turn.Turn(rectangle);
        rectangle.Offset(-blockOnThePage.X, -blockOnThePage.Y);

        _turnedStaticPosition = new TurnedStaticPosition(
            block, rectangle, turn.Mirror, StartsAtBottom: isRightToLeft != turn.SidewaysLr, isAligned);
    }

    /// <summary>
    /// The area an out-of-flow child of this grid would have as its only item (<see cref="AreaOfOnlyItem"/>), while the grid is on its
    /// side.
    /// </summary>
    private RectangleF AreaOfOnlyItemOnItsSide(CssBox child)
    {
        if (child.Position != CssConstants.Absolute || !IsPositioned)
            return ClientRectangle;

        var lines = child.AbsposGridLines;
        return RectangleF.FromLTRB(
            (float)(Location.X + (lines?.Left ?? ActualBorderLeftWidth)),
            (float)(Location.Y + (lines?.Top ?? ActualBorderTopWidth)),
            (float)(lines?.Right is { } right ? Location.X + right : ActualRight - ActualBorderRightWidth),
            (float)(lines?.Bottom is { } bottom ? Location.Y + bottom : ActualBottom - ActualBorderBottomWidth));
    }

    /// <summary>How high this box is, which is not turned with the text around it.</summary>
    private double OwnHeightOnThePage => ActualBottom - Location.Y;

    /// <summary>
    /// Moves this box to its static position in vertical text that has been turned, along the axes on which both its insets are
    /// <c>auto</c>. Without vertical text around it, or before that is turned, it stays.
    /// </summary>
    private void MoveToTurnedStaticPosition()
    {
        // An anchor has the box where its position-area says.
        if (_turnedStaticPosition is not { } place || PositionArea is not (null or "" or "none"))
            return;

        double left = place.Block.Location.X + place.FromBlock.X;
        double top = place.Block.Location.Y + place.FromBlock.Y;

        if (!IsSpecifiedInset(Left) && !IsSpecifiedInset(Right))
        {
            double width = ActualMarginLeft + Size.Width + ActualMarginRight;
            double dx = left + AlignAtTurnedStaticPosition(place, place.FromBlock.Width - width, isAcross: true)
                + ActualMarginLeft - Location.X;

            if (dx != 0)
                OffsetLeft(dx);
        }

        if (!IsSpecifiedInset(Top) && !IsSpecifiedInset(Bottom))
        {
            double height = ActualMarginTop + OwnHeightOnThePage + ActualMarginBottom;
            double dy = top + AlignAtTurnedStaticPosition(place, place.FromBlock.Height - height, isAcross: false)
                + ActualMarginTop - Location.Y;

            if (dy != 0)
                OffsetTop(dy);
        }
    }

    /// <summary>
    /// How far from the left of its static position rectangle, or from the top, the alignment of this box has it, which leaves
    /// <paramref name="free"/> of that.
    /// </summary>
    private double AlignAtTurnedStaticPosition(TurnedStaticPosition place, double free, bool isAcross)
    {
        bool startIsFar = isAcross ? place.StartsAtRight : place.StartsAtBottom;
        bool selfStartIsFar = isAcross ? StartsAtRight : StartsAtBottom;

        if (!place.IsAligned)
            return startIsFar ? free : 0;

        // A grid aligns its children along its own axes, and anything else along those of the containing block.
        if (ParentBox is { Display: "grid" or "inline-grid" } grid)
        {
            return isAcross
                ? GridAxisAlignmentOffset(AlignSelf, grid.AlignItems, free, startIsFar, selfStartIsFar)
                : GridAxisAlignmentOffset(JustifySelf, grid.JustifyItems, free, startIsFar, selfStartIsFar);
        }

        bool isAlongLines = isAcross != IsVerticalWritingMode(FindPositionedContainingBlock().WritingMode);
        string alignment = (isAlongLines ? JustifySelf : AlignSelf)?.Trim().ToLowerInvariant() ?? CssConstants.Auto;

        if (alignment is CssConstants.Auto or CssConstants.Normal or "stretch" or "anchor-center")
            alignment = "start";

        return ResolveAbsposSelfAlignment("unsafe " + StripSafeUnsafe(alignment), 0, free, 0, free, 0,
            isRtl: startIsFar, startIsLow: !startIsFar, selfStartIsHigh: selfStartIsFar);
    }

    /// <summary>Whether the box's own start down the page is its bottom: where its lines start, if they are vertical.</summary>
    private bool StartsAtBottom => IsVerticalWritingMode(WritingMode)
        && (Direction == CssConstants.Rtl) != (WritingMode.Trim().ToLowerInvariant() == "sideways-lr");
}
