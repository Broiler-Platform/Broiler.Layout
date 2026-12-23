using System;
using System.Drawing;

namespace Broiler.Layout.Engine;

/// <summary>
/// What a <c>position: sticky</c> box goes by (CSS Positioned Layout 3 §6.3), so that where it sticks can be told for
/// wherever its scroll container is scrolled to, without another layout.
/// </summary>
/// <remarks>
/// <para>
/// As Chromium has it, measured: the insets keep the box that far inside of what is shown, and it does not leave the block
/// that it is in for that. Where the insets of both sides want it, the one at the top or at the left wins.
/// </para>
/// <para>
/// It is a class, as few boxes stick, and every box of a page has a place for it in its geometry, which is looked up for all
/// of them with each move of the pointer.
/// </para>
/// </remarks>
/// <param name="Box">Where the flow has the box, on the page as it was laid out: without what it sticks by itself.</param>
/// <param name="Room">Where it may go: the content box of the block that it is in, less its own margins.</param>
/// <param name="Shown">How much its scroll container shows: the size of the window.</param>
/// <param name="Left">How far from the left edge of that it is kept, or null if it does not stick there.</param>
/// <param name="Top">The same for the top.</param>
/// <param name="Right">The same for the right edge.</param>
/// <param name="Bottom">The same for the bottom.</param>
internal sealed record StickyRange(
    RectangleF Box, RectangleF Room, SizeF Shown, double? Left, double? Top, double? Right, double? Bottom)
{
    /// <summary>How far the layout has moved the box already, for a page that is not scrolled.</summary>
    public SizeF LaidOutBy { get; init; }

    /// <summary>How far the box goes from where it has been laid out, besides <paramref name="along"/>.</summary>
    /// <param name="window">Where the corner of the window is on the page.</param>
    /// <param name="along">How far what is around it takes it along, with the block that it is in.</param>
    public SizeF MoveIn(PointF window, SizeF along) => ShiftIn(window, along) - LaidOutBy;

    /// <summary>How far the box is from where the flow has it.</summary>
    /// <param name="corner">Where the corner of what is shown is on the page.</param>
    /// <param name="along">How far what is around it takes it along, with the block that it is in.</param>
    public SizeF ShiftIn(PointF corner, SizeF along = default)
    {
        var (box, room) = (Box, Room);
        box.Offset(along.ToPointF());
        room.Offset(along.ToPointF());
        return new SizeF(
            (float)OnAxis(box.Left, box.Right, room.Left, room.Right, corner.X + Left, corner.X + Shown.Width - Right),
            (float)OnAxis(box.Top, box.Bottom, room.Top, room.Bottom, corner.Y + Top, corner.Y + Shown.Height - Bottom));
    }

    /// <param name="first">Where the box may start at the earliest.</param>
    /// <param name="last">Where it may end at the latest.</param>
    private static double OnAxis(double start, double end, double roomStart, double roomEnd, double? first, double? last)
    {
        double shift = 0;
        if (last is { } latest)
            shift = Math.Max(Math.Min(0, latest - end), Math.Min(0, roomStart - start));
        if (first is { } earliest)
            shift += Math.Min(Math.Max(0, earliest - start - shift), Math.Max(0, roomEnd - end - shift));

        return shift;
    }
}
