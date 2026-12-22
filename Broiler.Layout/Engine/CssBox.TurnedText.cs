using Broiler.CSS;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace Broiler.Layout.Engine;

/// <summary>
/// What follows from the turn of vertical text (<see cref="ApplyVerticalWritingModeFlow"/>): the box it is
/// in has another width, and the absolutely and fixed positioned boxes in it have another place.
/// </summary>
partial class CssBox
{
    /// <summary>
    /// The boxes out of the flow of the vertical text in this box, once it has been turned.
    /// </summary>
    private List<CssBox>? _boxesOutOfTurnedFlow;

    /// <summary>
    /// Whether this box is out of the flow of vertical text that has been turned since: its static
    /// position is where the turned text has it.
    /// </summary>
    private bool _isOutOfTurnedFlow;

    /// <summary>
    /// The boxes out of the flow of the vertical text in this box, each with where the text has it and
    /// its grid area, if it has one.
    /// </summary>
    private List<(CssBox Box, StaticPosition Position, RectangleF? GridArea)> FindBoxesOutOfFlow()
    {
        var found = new List<(CssBox, StaticPosition, RectangleF?)>();
        Find(this);
        return found;

        void Find(CssBox parent)
        {
            foreach (var child in parent.Boxes)
            {
                if (child.Display == CssConstants.None)
                    continue;

                if (CssBoxHelper.IsOutOfFlowPositioned(child))
                    found.Add((child, child.StaticPositionInFlow, child.GridArea));
                else
                    Find(child);
            }
        }
    }

    /// <summary>
    /// Lays the boxes out of the flow of the vertical text in this box out again, now that the text has
    /// been turned.
    /// </summary>
    /// <param name="turn">Takes a place in the text from before it was turned to where it is now.</param>
    /// <remarks>
    /// Vertical text is laid out as horizontal text, turned by a right angle after that. A box out of its
    /// flow is not turned with it: its insets and its size are the page's, and so is what it holds. But
    /// the box it is positioned in is turned, and what it was laid out against was that box from before.
    /// In <c>vertical-rl</c> text, whose lines and blocks go from right to left, a block of 2,000px in one
    /// of 300px reaches out at its left, from -1700px to 300px, and a box in it with <c>left: 900px</c>
    /// is at -800px; it was 900px in, where it would have been had the block reached out at its right. One
    /// without insets was at the left of its container, where such text ends.
    /// </remarks>
    private void LayOutBoxesOutOfTurnedFlow(
        ILayoutEnvironment g, List<(CssBox Box, StaticPosition Position, RectangleF? GridArea)> boxes,
        Func<StaticPosition, StaticPosition> turn)
    {
        if (boxes.Count == 0)
            return;

        // Each has its place in the turned text before any is laid out: one may hold another's.
        foreach (var (box, position, gridArea) in boxes)
        {
            box.StaticPositionInFlow = turn(position);
            box.GridArea = gridArea is { } area ? Turned(area) : null;
            box._isOutOfTurnedFlow = true;
            (_boxesOutOfTurnedFlow ??= []).Add(box);
        }

        foreach (var (box, _, _) in boxes)
            box.PerformLayout(g);

        RectangleF Turned(RectangleF area)
        {
            var start = turn(new StaticPosition(area.Left, area.Top));
            var end = turn(new StaticPosition(area.Right, area.Bottom));

            return RectangleF.FromLTRB((float)Math.Min(start.X, end.X), (float)Math.Min(start.Y, end.Y),
                (float)Math.Max(start.X, end.X), (float)Math.Max(start.Y, end.Y));
        }
    }

    /// <summary>
    /// Places this box, whose vertical text has been turned, by the size it has now, where its place in the
    /// horizontal text around it goes by its size.
    /// </summary>
    /// <remarks>
    /// The box was laid out as if its text were horizontal, as wide as its lines are long. That is its
    /// height now, and by that it was placed: a box 60px wide and 80px high in a right-to-left 300px block
    /// was at 220px, as an 80px wide one is, where browsers put it at 240px.
    /// </remarks>
    private void PlaceTurnedBox()
    {
        if (CssBoxHelper.IsOutOfFlowPositioned(this))
        {
            var (_, _, width, height) = PositionedContainingBlockBox();
            ResolveOverconstrainedAutoMargins(width, height);

            // One that is aligned was, by the size it was going to have (PositionAbsoluteBox).
            if (!IsAligned(JustifySelf))
                PlaceByUsedWidth(Size.Width, Size.Width);
            if (!IsAligned(AlignSelf))
                PlaceByUsedHeight();
        }
        else if (Display == CssConstants.Table)
        {
            ResolveTableSideMargins();
        }
        else if (Float == CssConstants.None && (IsBlock || Display == CssConstants.ListItem)
            && ParentBox is { Display: not ("grid" or "inline-grid") } && !CssBoxHelper.IsRootElement(this) && !IsBodyElement)
        {
            double left = Location.X - RelativePositionOffset().X, contentLeft = ContainingBlock.ClientLeft;
            double contentWidth = ContainingBlock.AvailableWidth;

            if (LeftBesideFloats is { } spaceLeft && WidthBesideFloats is { } spaceWidth)
            {
                // As PlaceBesideFloats does.
                bool autoRight = IsSpecifiedMarginRightAuto;

                if (IsSpecifiedMarginLeftAuto || (!autoRight && LeftMarginGivesWay()))
                {
                    left = PlaceInSpaceByAutoMargins(spaceLeft, spaceWidth - Size.Width, autoLeft: true, autoRight,
                        contentLeft, contentLeft + contentWidth, Size.Width);
                }
            }
            else
            {
                double marginBefore = ActualMarginLeft;

                SetSolvedSideMargins(null, null);
                SolveSideMargins(contentWidth);
                left += ActualMarginLeft - marginBefore;
            }

            OffsetLeftInFlow(left + RelativePositionOffset().X - Location.X);
        }

        static bool IsAligned(string? selfAlignment) =>
            selfAlignment?.Trim().ToLowerInvariant() is not (null or "" or "auto" or "normal" or "stretch");
    }

    /// <summary>
    /// Begins a new layout of the vertical text in this box: its boxes out of the flow are where that
    /// has them, and no longer where the last one did.
    /// </summary>
    internal void ForgetBoxesOutOfTurnedFlow()
    {
        if (_boxesOutOfTurnedFlow is null)
            return;

        foreach (var box in _boxesOutOfTurnedFlow)
            box._isOutOfTurnedFlow = false;

        _boxesOutOfTurnedFlow = null;
    }
}
