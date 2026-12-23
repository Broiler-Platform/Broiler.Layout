using System;
using System.Drawing;

namespace Broiler.Layout.IR;

/// <summary>
/// How a <c>position: sticky</c> box keeps to the edges of what scrolls it (CSS Positioned Layout 3 §3.4).
/// </summary>
/// <remarks>
/// <para>
/// A host scrolls a page without another layout, and so has to know what a layout knows to have such a box where it is
/// then: where the flow has it, how far it stays away from each edge, and what it does not leave.
/// </para>
/// <para>
/// All of it is where the layout has things while nothing is scrolled. What is around the box may be somewhere else since,
/// with the box and all of this: a block that sticks itself, or one that is fixed in the window. Then the view that
/// <see cref="ShiftIn(RectangleF)"/> is asked for has to be moved the other way.
/// </para>
/// </remarks>
public sealed record StickyPosition
{
    /// <summary>Where the flow has the border box.</summary>
    public required RectangleF InFlow { get; init; }

    /// <summary>What the border box does not leave: the content box of its containing block, less the margins of the box.</summary>
    public required RectangleF Within { get; init; }

    /// <summary>How far from the top edge the box stays, in pixels, or null if it does not stick there (<c>auto</c>).</summary>
    public float? Top { get; init; }

    /// <summary>The same for the right edge.</summary>
    public float? Right { get; init; }

    /// <summary>The same for the bottom edge.</summary>
    public float? Bottom { get; init; }

    /// <summary>The same for the left edge.</summary>
    public float? Left { get; init; }

    /// <summary>
    /// How far from where the flow has it the layout has put the box. It has everything where it is while nothing is
    /// scrolled: a <c>bottom: 0</c> has a box at the end of the window until the page is scrolled to its place.
    /// </summary>
    public SizeF LaidOutBy { get; init; }

    /// <summary>How far from where the flow has it the box is while <paramref name="view"/> shows.</summary>
    /// <param name="view">What shows of the page or of the box that scrolls it: its edges are what the box sticks to.</param>
    /// <remarks>
    /// As Chromium has it, measured. Where there is not enough room for the insets on both sides, those at the top and at
    /// the left win.
    /// </remarks>
    public SizeF ShiftIn(RectangleF view) => new(
        ShiftIn(view.Left, view.Right, Left, Right, InFlow.Left, InFlow.Right, Within.Left, Within.Right),
        ShiftIn(view.Top, view.Bottom, Top, Bottom, InFlow.Top, InFlow.Bottom, Within.Top, Within.Bottom));

    private static float ShiftIn(
        double viewStart, double viewEnd, double? fromStart, double? fromEnd, double start, double end, double first, double last)
    {
        double shift = 0;
        if (fromEnd is { } atEnd)
            shift = Math.Max(Math.Min(0, viewEnd - atEnd - end), Math.Min(0, first - start));
        if (fromStart is { } atStart)
            shift += Math.Min(Math.Max(0, viewStart + atStart - start - shift), Math.Max(0, last - end - shift));

        return (float)shift;
    }
}
