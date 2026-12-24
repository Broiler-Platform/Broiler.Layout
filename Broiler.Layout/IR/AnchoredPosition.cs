using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.CSS;

namespace Broiler.Layout.IR;

/// <summary>
/// Where a box goes with its anchor (CSS Anchor Positioning 1): the place that its own style gives it there, and those that
/// its <c>position-try-fallbacks</c> do.
/// </summary>
/// <remarks>
/// <para>
/// A host scrolls a page without another layout. That takes an anchor on the page along, but not the window, which a menu
/// at that anchor is fixed in. So this says where the box is then, to who paints it and to who finds what a press is on.
/// Both ask the same, and so have the box in the same place.
/// </para>
/// <para>
/// It counts as Chromium does, measured: a box that is centred on its anchor is kept in the window as long as the anchor is,
/// and one that does not fit where it is any more has the first of its places that it fits in.
/// </para>
/// </remarks>
public sealed class AnchoredPosition
{
    private readonly IReadOnlyList<AnchoredPlace?> _places;
    private readonly PointF _laidOut;
    private readonly AnchoredOrder _order;

    /// <param name="places">
    /// The places, in the order that they are tried in. One that the box would have another size in is null: it takes a
    /// layout to put it there. The layout has the box in one of them, so not all are.
    /// </param>
    /// <param name="laidOut">Where the layout has the border box.</param>
    /// <param name="order">What <c>position-try-order</c> asks for.</param>
    internal AnchoredPosition(IReadOnlyList<AnchoredPlace?> places, PointF laidOut, AnchoredOrder order = AnchoredOrder.Normal) =>
        (_places, _laidOut, _order) = (places, laidOut, order);

    /// <summary>
    /// The position of a box that is next to an anchor by its <c>position-area</c>, for a layout view
    /// (<see cref="ILayoutView"/>) that does not get it from the layout engine.
    /// </summary>
    /// <param name="box">Where the border box is, in the first of the <paramref name="areas"/>.</param>
    /// <param name="anchor">Where the anchor is.</param>
    /// <param name="block">What contains the box: for one that is fixed, the window.</param>
    /// <param name="areas">The area that the box is in, and those that it falls back to.</param>
    public static AnchoredPosition InAreas(RectangleF box, RectangleF anchor, RectangleF block, params ReadOnlySpan<PositionAreaValue> areas)
    {
        var places = new AnchoredPlace[areas.Length];
        for (int i = 0; i < places.Length; i++)
        {
            places[i] = new AnchoredPlace(
                new AxisInArea(box.Width, 0, areas[i].Inline, anchor.Left, anchor.Right, block.Left, block.Right, null, null),
                new AxisInArea(box.Height, 0, areas[i].Block, anchor.Top, anchor.Bottom, block.Top, block.Bottom, null, null));
        }

        return new AnchoredPosition(places, box.Location);
    }

    /// <summary>Whether the box has more than one place, so that whoever asks has to remember which one it has had.</summary>
    public bool HasFallbacks => _places.Count > 1;

    /// <summary>How far the box is from where the layout has it, while its anchor is somewhere else.</summary>
    /// <param name="anchor">
    /// How far the anchor is from where the layout has that, as seen from what the box is laid out in. For a menu that is fixed
    /// in the window, and has its button on the page, that is how far the page is scrolled, the other way.
    /// </param>
    /// <param name="place">
    /// Which of its places the box has had last, or null for none yet, and which it has now. It keeps one as long as it fits
    /// there, so whoever asks has to remember it.
    /// </param>
    public SizeF ShiftWith(SizeF anchor, ref int? place)
    {
        int now = Choose(_places, anchor, place, _order);
        place = now;

        var at = _places[now]!.With(anchor);
        return new SizeF(at.X - _laidOut.X, at.Y - _laidOut.Y);
    }

    /// <summary>Which of <paramref name="places"/> a box has that had <paramref name="last"/> until now.</summary>
    internal static int Choose(IReadOnlyList<AnchoredPlace?> places, SizeF anchor, int? last, AnchoredOrder order)
    {
        // As they stand, unless the one with the most room is to come first.
        IEnumerable<int> tried = Enumerable.Range(0, places.Count).Where(i => places[i] is not null);
        if (order != AnchoredOrder.Normal)
            tried = tried.OrderByDescending(i => places[i]!.RoomIn(order, anchor));

        bool keepsLast = last is >= 0 && last < places.Count && places[last.Value] is not null;
        if (keepsLast)
            tried = tried.Prepend(last!.Value);

        foreach (int i in tried)
        {
            if (places[i]!.Fits(anchor))
                return i;
        }

        return keepsLast ? last!.Value : tried.Min();
    }
}

/// <summary>Which of the places of a box is tried first (<c>position-try-order</c>): as they stand, or the one with the most room.</summary>
internal enum AnchoredOrder
{
    Normal,
    MostWidth,
    MostHeight,
}

/// <summary>One of the places that a box can have by its anchor.</summary>
internal sealed record AnchoredPlace(AnchoredAxis Across, AnchoredAxis Down)
{
    /// <summary>Where the border box is, while the anchor is <paramref name="anchor"/> from where the layout has it.</summary>
    public PointF With(SizeF anchor) => new((float)Across.With(anchor.Width).Start, (float)Down.With(anchor.Height).Start);

    /// <summary>Whether the box fits there, with its margins.</summary>
    public bool Fits(SizeF anchor) => Across.With(anchor.Width).Fits && Down.With(anchor.Height).Fits;

    public double RoomIn(AnchoredOrder order, SizeF anchor) =>
        order == AnchoredOrder.MostWidth ? Across.With(anchor.Width).Room : Down.With(anchor.Height).Room;
}

/// <summary>How a box is placed on one axis, by an anchor that may have gone somewhere else.</summary>
/// <param name="Length">How long the box is, with its margins.</param>
/// <param name="Margin">The margin before it.</param>
internal abstract record AnchoredAxis(double Length, double Margin)
{
    // Positions are in floats, and Chromium's in 1/64 of a pixel.
    private const double Tolerance = 1 / 64.0;

    /// <summary>Where the border box starts, whether the box fits into its room, and how much of that there is.</summary>
    /// <param name="moved">How far the anchor is from where the layout has it.</param>
    public (double Start, bool Fits, double Room) With(double moved)
    {
        var (from, to, start) = Place(moved);
        return (start + Margin, start >= from - Tolerance && start + Length <= to + Tolerance, to - from);
    }

    /// <summary>Where the room of the box starts and ends (CSS calls that its inset-modified containing block), and where in it the box starts.</summary>
    protected abstract (double From, double To, double Start) Place(double moved);

    /// <summary>Where the box starts to have its middle at <paramref name="middle"/>, or as near as it can be without leaving a room that it fits in.</summary>
    protected double Centred(double middle, double from, double to)
    {
        double start = middle - Length / 2;
        if (Length <= to - from)
            start = Math.Min(start, to - Length);
        return Math.Max(start, from);
    }
}

/// <summary>An axis on which a <c>position-area</c> places the box: next to the anchor, or centred on it.</summary>
/// <param name="Span">Which part of the block the box is in.</param>
/// <param name="AnchorStart">Where the layout has the start of the anchor.</param>
/// <param name="AnchorEnd">Where it has the end of that.</param>
/// <param name="BlockStart">Where the block that contains the box starts: for one that is fixed, the window.</param>
/// <param name="BlockEnd">Where that ends.</param>
/// <param name="InsetStart">How far the box stays away from the start of that part, or null for <c>auto</c>.</param>
/// <param name="InsetEnd">The same for its end.</param>
/// <param name="IsScrolled">Whether what goes over the end of the block can be scrolled to, or could be, as in a window.</param>
internal sealed record AxisInArea(
    double Length, double Margin, PositionAreaSpan Span, double AnchorStart, double AnchorEnd,
    double BlockStart, double BlockEnd, double? InsetStart, double? InsetEnd, bool IsScrolled = true) : AnchoredAxis(Length, Margin)
{
    protected override (double From, double To, double Start) Place(double moved)
    {
        double before = InsetStart ?? 0, after = InsetEnd ?? 0;
        var (anchorStart, anchorEnd) = (AnchorStart + moved, AnchorEnd + moved);

        // The block reaches as far as the anchor does, where that has left it.
        var (first, last) = (Math.Min(BlockStart, anchorStart), Math.Max(BlockEnd, anchorEnd));

        double from = before + Span switch
        {
            PositionAreaSpan.End => anchorEnd,
            PositionAreaSpan.Center or PositionAreaSpan.SpanEnd => anchorStart,
            _ => first,
        };
        double to = -after + Span switch
        {
            PositionAreaSpan.Start => anchorStart,
            PositionAreaSpan.Center or PositionAreaSpan.SpanStart => anchorEnd,
            _ => last,
        };

        // Without enough room next to its anchor the box covers that, to stay in the block, unless it has one inset only.
        bool staysInside = InsetStart is null == InsetEnd is null;
        double start = Span switch
        {
            PositionAreaSpan.Center or PositionAreaSpan.SpanAll => Centred((anchorStart + anchorEnd) / 2, first + before, last - after),
            PositionAreaSpan.Start or PositionAreaSpan.SpanStart => staysInside ? Math.Max(to - Length, from) : to - Length,
            _ => staysInside && !IsScrolled && from + Length > to ? Math.Max(to - Length, first + before) : from,
        };
        return (from, to, start);
    }
}

/// <summary>Where the room of a box starts or ends, and whether that is at its anchor and goes along with it.</summary>
internal readonly record struct AnchoredEdge(double At, bool IsAnchored = false)
{
    public double With(double moved) => IsAnchored ? At + moved : At;
}

/// <summary>Where in its room a box is.</summary>
internal enum AnchoredAlignment
{
    Start,
    End,

    /// <summary>In the middle of it, as with margins that are <c>auto</c>.</summary>
    Middle,

    /// <summary>Centred on the anchor (<c>anchor-center</c>).</summary>
    Anchor,
}

/// <summary>An axis on which the insets of the box place it, which it may have from an anchor.</summary>
/// <param name="From">Where its room starts.</param>
/// <param name="To">Where that ends.</param>
/// <param name="Aligned">Where in it the box is.</param>
/// <param name="AnchorMiddle">Where the layout has the middle of the anchor.</param>
internal sealed record AxisByInsets(
    double Length, double Margin, AnchoredEdge From, AnchoredEdge To,
    AnchoredAlignment Aligned = AnchoredAlignment.Start, double AnchorMiddle = 0) : AnchoredAxis(Length, Margin)
{
    protected override (double From, double To, double Start) Place(double moved)
    {
        double from = From.With(moved), to = To.With(moved);
        return (from, to, Aligned switch
        {
            AnchoredAlignment.End => to - Length,
            AnchoredAlignment.Middle => Math.Max(from, (from + to - Length) / 2),
            AnchoredAlignment.Anchor => Centred(AnchorMiddle + moved, from, to),
            _ => from,
        });
    }
}
