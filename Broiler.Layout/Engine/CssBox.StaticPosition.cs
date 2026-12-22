using System;
using System.Drawing;

using Broiler.CSS;

namespace Broiler.Layout.Engine;

internal partial class CssBox
{
    /// <summary>
    /// The sides of the rectangle this absolutely or fixed positioned box is aligned in across the page
    /// while its <c>left</c> and <c>right</c> are both <c>auto</c>, and whether it starts at the right one
    /// (CSS2.1 §10.3.7; CSS Position 3, the static position rectangle): for a box among inline content its
    /// place on its line, where both are the same, for a child of a grid container its area there
    /// (<see cref="StaticAreaInGrid"/>), and for any other the content box of the block it is in. The
    /// direction is that of the line or the block, not of the box or its containing block.
    /// </summary>
    /// <remarks>
    /// It was the content box of the box's parent. Layout gives an inline box no place or size, so a box
    /// with <c>justify-self</c> in a <c>&lt;span&gt;</c> was aligned at the left edge of the page, or
    /// wherever moving what the span is in had taken it since, further with each layout.
    /// </remarks>
    private (double Left, double Right, bool StartsAtRight) StaticPositionSides()
    {
        if (_isOutOfTurnedFlow)
        {
            var turned = StaticPositionInFlow;
            return (turned.X, turned.X, turned.FromRight);
        }

        var block = ContainingBlock;

        if (InlineStaticPosition is { } place && !InlineFloats.IsFlexOrGridContainer(block))
            return (place.X, place.X, place.IsRightToLeft);

        var (left, right) = (block.ClientLeft, block.ClientRight);

        if (ParentBox is { Display: "grid" or "inline-grid" } grid)
            (left, right, _) = StaticAreaInGrid(grid);

        // A page of no given width is laid out in unbounded space first, where nothing is at the right.
        return (left, right, block.StartsAtRight() && right < 90999);
    }

    /// <summary>
    /// Where this absolutely or fixed positioned box, <paramref name="width"/> wide, has its left border
    /// edge at its static position, aligned there by its <c>justify-self</c>.
    /// </summary>
    private double StaticPositionLeft(double width)
    {
        // A flex container puts its children in their places itself, by their align-self in a column
        // (OutOfFlowFlexChildLeft), and their justify-self says nothing (CSS Flexbox §4.1).
        if (ParentBox is { } parent && parent.IsFlexContainer())
            return StaticPositionInFlow.X + (_staticPosition.FromRight ? -ActualMarginRight - width : ActualMarginLeft);

        var (left, right, startsAtRight) = StaticPositionSides();
        double marginBoxWidth = ActualMarginLeft + width + ActualMarginRight;
        return left + AlignAtStaticPosition(right - left, marginBoxWidth, startsAtRight) + ActualMarginLeft;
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
        // it has; and in vertical text neither the place nor the width is what it will be on the page
        // before that is turned.
        if (InlineFloats.IsFlexOrGridContainer(ContainingBlock)
            || PositionArea is not (null or "" or "none") || JustifySelf is "anchor-center"
            || (IsVerticalWritingMode(ContainingBlock.WritingMode) && !_isOutOfTurnedFlow) || WillBeVerticalTransposed())
        {
            return containingWidth;
        }

        // How much of the box is left of the point it is aligned to: none, all or half of it.
        var (left, right, startsAtRight) = StaticPositionSides();
        double before = -AlignAtStaticPosition(0, 1, startsAtRight);
        double point = left + (right - left) * before + _movedSinceLayout.Width;
        double roomBefore = point - containingLeft;
        double roomAfter = containingLeft + containingWidth - point;

        return Math.Max(0, before == 0 ? roomAfter : before == 1 ? roomBefore : 2 * Math.Min(roomBefore, roomAfter));
    }

    /// <summary>
    /// The room this box was given at its static position in its last layout; null where its width does not
    /// come from its content, or an inset says where it is.
    /// </summary>
    private double? _roomTaken;

    /// <summary>
    /// Whether, in the tree of which this box is the root, a box has taken the room at its static position
    /// (see <see cref="FitBoxesToTheirRoom"/>).
    /// </summary>
    private bool _holdsBoxesTakingRoom;

    private double TakeRoomAtStaticPosition()
    {
        double room = RoomAtStaticPosition();

        if (string.IsNullOrEmpty(Width) || Width == CssConstants.Auto || IsIntrinsicSizingWidthKeyword(Width))
        {
            var root = this;
            while (root.ParentBox is { } parent)
                root = parent;

            root._holdsBoxesTakingRoom = true;
            _roomTaken = room;
        }

        return room;
    }

    /// <summary>
    /// Lays the boxes in this one again that took the room at their static position when that was another
    /// than it is now, and that are too wide for it, or were held to less.
    /// </summary>
    /// <remarks>
    /// What is on a line, in a row or in a table is laid out before it has its place there, with the
    /// positioned boxes in it, and only then moved with them. In a right-to-left row, a box with a line of
    /// text in it was as wide as the room beside its item at the left of the row, and stayed so when the
    /// item was put at the right.
    /// </remarks>
    private void FitBoxesToTheirRoom(ILayoutEnvironment g)
    {
        foreach (var child in Boxes)
        {
            if (child.Display == CssConstants.None)
                continue;

            if (child.HasOtherRoom())
                child.LayOutAgain(g);

            child.FitBoxesToTheirRoom(g);
        }
    }

    private bool HasOtherRoom()
    {
        if (_roomTaken is not { } taken)
            return false;

        _movedSinceLayout = FindMoveSinceLayout();
        double room = RoomAtStaticPosition();
        _movedSinceLayout = default;

        double width = ActualMarginLeft + Size.Width + ActualMarginRight;

        return room < taken - 0.5 && width > room + 0.5 || room > taken + 0.5 && width > taken - 0.5;
    }

    /// <summary>
    /// Where the last layout of this out-of-flow box put it, or the grid container it is in, from the
    /// corner of the block it is in.
    /// </summary>
    private PointF _laidOutAt;

    private void NoteLaidOutHere()
    {
        var block = ContainingBlock.Location;
        _laidOutAt = new PointF(Location.X - block.X, Location.Y - block.Y);
    }

    /// <summary>
    /// How far this out-of-flow box has been moved since its last layout, while it is laid out again
    /// (<see cref="LayOutAgain"/>) to go there once more.
    /// </summary>
    private SizeF _movedSinceLayout;

    private SizeF FindMoveSinceLayout()
    {
        var block = ContainingBlock.Location;
        return new SizeF(Location.X - block.X - _laidOutAt.X, Location.Y - block.Y - _laidOutAt.Y);
    }

    /// <summary>
    /// Lays this absolutely or fixed positioned box out again, now that what is around it has its size or
    /// its place, and moves it as it has been moved since its last layout.
    /// </summary>
    /// <remarks>
    /// Its static position is found from the block it is in, and goes where that goes. But the
    /// <c>vertical-align</c> of a table cell moves what is in the cell and not the cell, and a relatively
    /// positioned inline box takes along what is in it: laid out again, a box in the middle of its cell
    /// was at the top of it.
    /// </remarks>
    private void LayOutAgain(ILayoutEnvironment g)
    {
        var moved = _movedSinceLayout = FindMoveSinceLayout();

        PerformLayout(g);
        _movedSinceLayout = default;

        if (IsAuto(Left) && IsAuto(Right) && Math.Abs(moved.Width) > 0.01)
            OffsetLeftInFlow(moved.Width);
        if (IsAuto(Top) && IsAuto(Bottom) && Math.Abs(moved.Height) > 0.01)
            OffsetTopInFlow(moved.Height);
    }

    /// <summary>
    /// How far from the left side of its static position rectangle, <paramref name="rectangleWidth"/> wide,
    /// <c>justify-self</c> has the margin box of this box, <paramref name="width"/> wide.
    /// </summary>
    /// <remarks>
    /// <c>start</c> and <c>end</c> are those of the text around the box, <c>self-start</c> and
    /// <c>self-end</c> its own. The box is at the start without <c>justify-self</c>, where nothing aligns it
    /// (<see cref="Engine.InlineStaticPosition.IsAligned"/>), and in a vertical containing block, where
    /// <c>justify-self</c> says how far down the page it goes. In a grid container it stands as an item
    /// alone there would (CSS Grid §9.2), and the grid's <c>justify-items</c> say where that is.
    /// </remarks>
    private double AlignAtStaticPosition(double rectangleWidth, double width, bool startsAtRight)
    {
        string alignment = JustifySelf?.Trim().ToLowerInvariant() ?? CssConstants.Auto;

        if (alignment is "" or CssConstants.Auto && ParentBox is { Display: "grid" or "inline-grid" } grid)
            alignment = grid.JustifyItems?.Trim().ToLowerInvariant() ?? CssConstants.Auto;

        if (alignment is "" or CssConstants.Auto or CssConstants.Normal or "stretch" or "legacy" or "anchor-center"
            || InlineStaticPosition is { IsAligned: false }
            || IsVerticalWritingMode(FindPositionedContainingBlock().WritingMode))
        {
            alignment = "start";
        }

        return ResolveAbsposSelfAlignment(
            "unsafe " + StripSafeUnsafe(alignment), 0, rectangleWidth, 0, rectangleWidth, width,
            isRtl: startsAtRight, startIsLow: !startsAtRight, selfStartIsHigh: StartsAtRightAcrossPage());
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

    /// <summary>
    /// Where the last layout of this absolutely or fixed positioned box found it would stand in the flow
    /// (CSS2.1 §10.3.7, §10.6.4), from the corner of the block whose flow that is, with which it moves. For
    /// a box out of the flow of vertical text that is where the text has it once it has been turned
    /// (<see cref="LayOutBoxesOutOfTurnedFlow"/>).
    /// </summary>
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
    /// Notes where this out-of-flow box would stand in the flow: where a line has it, or a flex or grid
    /// container, or else at the start of the block it is in, at <paramref name="top"/>, below what is
    /// before it.
    /// </summary>
    private void NoteStaticPosition(double top)
    {
        if (_isOutOfTurnedFlow)
            return;

        // Asked here, every layout of a flex container's child finds the place the container gives it, and
        // not only the container's own (LayoutOutOfFlowFlexChildren): the line an inline-flex container is
        // on lays the container's out-of-flow children out again (LayoutOutOfFlowInlineDescendants), and
        // put them after the items before them, as it would in a block.
        if (ParentBox is { } flexContainer && flexContainer.IsFlexContainer())
        {
            StaticPositionInFlow = new StaticPosition(
                flexContainer.OutOfFlowFlexChildLeft(this) - ActualMarginLeft,
                flexContainer.IsRowFlexContainer() ? flexContainer.ClientTop : InlineStaticPosition?.Y ?? top);
            return;
        }

        var (left, right, startsAtRight) = StaticPositionSides();

        // A grid container has a child at the top of its area, and not below the items before it.
        if (ParentBox is { Display: "grid" or "inline-grid" } grid)
            top = StaticAreaInGrid(grid).Top;
        else if (InlineStaticPosition is { } place)
            top = place.Y;

        StaticPositionInFlow = new StaticPosition(startsAtRight ? right : left, top, startsAtRight);
    }

    /// <summary>
    /// The part of <paramref name="grid"/>, the container this out-of-flow box is a child of, that it is
    /// aligned in at its static position (CSS Grid §9): its grid area where the container is its containing
    /// block, which is all of it with its padding if the box is given none, and otherwise its content.
    /// </summary>
    private (double Left, double Right, double Top) StaticAreaInGrid(CssBox grid)
    {
        if (GridArea is { } area)
            return (area.Left, area.Right, area.Top);

        return FindPositioningBox() == grid
            ? (grid.Location.X + grid.ActualBorderLeftWidth, grid.ActualRight - grid.ActualBorderRightWidth, grid.Location.Y + grid.ActualBorderTopWidth)
            : (grid.ClientLeft, grid.ClientRight, grid.ClientTop);
    }

    /// <summary>
    /// Where this out-of-flow box, <paramref name="height"/> high, has its top border edge at its static
    /// position.
    /// </summary>
    private double StaticPositionTop(double height)
    {
        double y = StaticPositionInFlow.Y;
        return _staticPosition.FromBottom ? y - ActualMarginBottom - height : y + ActualMarginTop;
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
    /// <c>right</c> or its static position says where that goes.
    /// </summary>
    /// <param name="width">How wide its border box is, for its insets.</param>
    /// <param name="widthAcross">How wide it is on the page, for its static position.</param>
    private void PlaceByUsedWidth(double width, double widthAcross)
    {
        if (IsAuto(Right) && (!IsAuto(Left) || ParentBox is { } parent && parent.IsFlexContainer() && !_isOutOfTurnedFlow))
            return;

        var (areaLeft, _, areaWidth, _) = PositionedContainingBlockBox();

        float dx = (float)(LeftByInsets(areaLeft, areaWidth, width) ?? StaticPositionLeft(widthAcross)) - Location.X;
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

        var (_, areaTop, _, areaHeight) = PositionedContainingBlockBox();

        double top = byBottom
            ? areaTop + areaHeight - ParseUsedLength(Bottom, areaHeight) - ActualMarginBottom - height
            : StaticPositionTop(height);

        // The bottom edge goes with it: ActualBottom is Location.Y and the height.
        float dy = (float)top - Location.Y;
        if (dy != 0)
            OffsetTopInFlow(dy);
    }

    /// <summary>
    /// The box whose text says where the area this absolutely or fixed positioned box is positioned in
    /// starts: the one that establishes its containing block, or that of its whole page.
    /// </summary>
    private CssBox FindPositioningBox() =>
        Position == CssConstants.Fixed ? FindFixedContainingBlock() : FindPositionedContainingBlock();
}
