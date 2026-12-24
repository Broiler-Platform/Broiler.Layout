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
/// and one that does not fit where it is any more has the first of its places that it fits in. Where it fits nowhere it is
/// moved back into what contains it, unless that can be scrolled on.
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
                new AxisInArea(box.Width, 0, new(block.Left, block.Right, GoesOn: true), default, areas[i].Inline, anchor.Left, anchor.Right, null, null),
                new AxisInArea(box.Height, 0, new(block.Top, block.Bottom, GoesOn: true), default, areas[i].Block, anchor.Top, anchor.Bottom, null, null));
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

/// <summary>What contains a box that an anchor places, on one axis: for one that is fixed the window, unless something around it holds that.</summary>
/// <param name="Start">Where it starts.</param>
/// <param name="End">Where it ends. What can be scrolled ends with what is in its flow.</param>
/// <param name="GoesOn">Whether a box may go over the end, as that can be scrolled to: in the window, if the page goes on there.</param>
internal readonly record struct AnchoredBlock(double Start, double End, bool GoesOn = false)
{
    /// <summary>
    /// All of the grid, for a box between the lines of one. The box is kept in this when it has too little room between them.
    /// </summary>
    public (double Start, double End)? Grid { get; init; }

    public double Length => End - Start;
}

/// <summary>What <c>align-self</c> or <c>justify-self</c> says of a box, on the axis that it is for.</summary>
/// <param name="Keyword">Its value, or null for <c>normal</c>.</param>
/// <param name="StartIsHigh">Whether what contains the box starts at the end of the axis, as with text from right to left.</param>
/// <param name="OwnStartIsHigh">The same for the box itself: <c>self-start</c> is about that.</param>
internal readonly record struct SelfAlignment(string? Keyword, bool StartIsHigh = false, bool OwnStartIsHigh = false)
{
    public const string AnchorCenter = "anchor-center";

    /// <summary>Whether the style does not say. The box is next to its anchor then, or at its insets.</summary>
    public bool IsNormal => Keyword is null;
}

/// <summary>How a box is placed on one axis, by an anchor that may have gone somewhere else.</summary>
/// <param name="Length">How long the box is, with its margins.</param>
/// <param name="Margin">The margin before it.</param>
/// <param name="Block">What contains it.</param>
/// <param name="Self">How it is aligned in its room.</param>
internal abstract record AnchoredAxis(double Length, double Margin, AnchoredBlock Block, SelfAlignment Self)
{
    // Positions are in floats, and Chromium's in 1/64 of a pixel.
    private const double Tolerance = 1 / 64.0;

    // As far as a length in Chromium can go.
    private const double Endless = 1 << 25;

    /// <summary>Where the border box starts, whether the box fits into its room, and how much of that there is.</summary>
    /// <param name="moved">How far the anchor is from where the layout has it.</param>
    public (double Start, bool Fits, double Room) With(double moved)
    {
        var (from, to, start) = Place(moved);
        return (start + Margin, AlwaysFits || Length <= to - from + Tolerance, to - from);
    }

    /// <summary>Whether the box is where it is to be however little room it has.</summary>
    protected virtual bool AlwaysFits => false;

    /// <summary>Where the room of the box starts and ends (CSS calls that its inset-modified containing block), and where in it the box starts.</summary>
    protected abstract (double From, double To, double Start) Place(double moved);

    /// <summary>
    /// Where the box starts that is aligned in its room. With too little of that it is moved back into the block, as far as its
    /// start is still in there, unless it is to be <c>safe</c> or <c>unsafe</c> (CSS Box Alignment 3 §4.4).
    /// </summary>
    /// <param name="first">Where the block starts: it reaches as far as the anchor does, where that has left it.</param>
    /// <param name="last">Where it ends.</param>
    protected double Aligned(string keyword, double from, double to, double first, double last)
    {
        (first, last) = Limits(first, last);
        return from + Engine.CssBox.ResolveAbsposSelfAlignment(
            keyword, from, to - from, first, last - first, Length, isRtl: Self.StartIsHigh, startIsLow: !Self.StartIsHigh, Self.OwnStartIsHigh);
    }

    /// <summary>The same for one with its middle at <paramref name="middle"/>, or as near as it can be in a room that it fits in.</summary>
    protected double Centred(double middle, double from, double to, double first, double last)
    {
        double start = middle - Length / 2;
        if (Length <= to - from + Tolerance)
            return Math.Max(from, Math.Min(start, to - Length));

        (first, last) = Limits(first, last);
        return Math.Max(first, Math.Min(start, last - Length));
    }

    private (double First, double Last) Limits(double first, double last)
    {
        if (Block.Grid is { } grid)
            (first, last) = (Math.Min(first, grid.Start), Math.Max(last, grid.End));
        return !Block.GoesOn ? (first, last) : Self.StartIsHigh ? (first - Endless, last) : (first, last + Endless);
    }
}

/// <summary>An axis on which a <c>position-area</c> places the box: next to the anchor, or centred on it, if its style has no other alignment.</summary>
/// <param name="Span">Which part of the block the box is in.</param>
/// <param name="AnchorStart">Where the layout has the start of the anchor.</param>
/// <param name="AnchorEnd">Where it has the end of that.</param>
/// <param name="InsetStart">How far the box stays away from the start of that part, or null for <c>auto</c>.</param>
/// <param name="InsetEnd">The same for its end.</param>
internal sealed record AxisInArea(
    double Length, double Margin, AnchoredBlock Block, SelfAlignment Self, PositionAreaSpan Span,
    double AnchorStart, double AnchorEnd, double? InsetStart, double? InsetEnd) : AnchoredAxis(Length, Margin, Block, Self)
{
    protected override (double From, double To, double Start) Place(double moved)
    {
        var (anchorStart, anchorEnd) = (AnchorStart + moved, AnchorEnd + moved);
        var (first, last) = (Math.Min(Block.Start, anchorStart), Math.Max(Block.End, anchorEnd));

        double from = (InsetStart ?? 0) + Span switch
        {
            PositionAreaSpan.End => anchorEnd,
            PositionAreaSpan.Center or PositionAreaSpan.SpanEnd => anchorStart,
            _ => first,
        };
        double to = -(InsetEnd ?? 0) + Span switch
        {
            PositionAreaSpan.Start => anchorStart,
            PositionAreaSpan.Center or PositionAreaSpan.SpanStart => anchorEnd,
            _ => last,
        };

        // One inset alone has the box at that.
        if (Self.IsNormal && InsetStart is null != InsetEnd is null)
            return (from, to, InsetStart is null ? to - Length : from);

        string keyword = Self.Keyword ?? Span switch
        {
            PositionAreaSpan.Start or PositionAreaSpan.SpanStart => "right",
            PositionAreaSpan.Center => "center",
            PositionAreaSpan.SpanAll => SelfAlignment.AnchorCenter,
            _ => "left",
        };
        return (from, to, keyword == SelfAlignment.AnchorCenter
            ? Centred((anchorStart + anchorEnd) / 2, from, to, first, last)
            : Aligned(keyword, from, to, first, last));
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

    /// <summary>In the middle of it, with margins that are both <c>auto</c>.</summary>
    Middle,

    /// <summary>As its style says, by its <see cref="SelfAlignment"/>.</summary>
    Self,
}

/// <summary>An axis on which the insets of the box place it, which it may have from an anchor.</summary>
/// <param name="From">Where its room starts.</param>
/// <param name="To">Where that ends.</param>
/// <param name="At">Where in it the box is.</param>
/// <param name="AnchorMiddle">Where the layout has the middle of the anchor.</param>
/// <param name="HasOneAutoMargin">Whether one of its margins is <c>auto</c>. That is less than nothing where there is no room.</param>
internal sealed record AxisByInsets(
    double Length, double Margin, AnchoredBlock Block, SelfAlignment Self, AnchoredEdge From, AnchoredEdge To,
    AnchoredAlignment At = AnchoredAlignment.Start, double AnchorMiddle = 0, bool HasOneAutoMargin = false) : AnchoredAxis(Length, Margin, Block, Self)
{
    protected override bool AlwaysFits => HasOneAutoMargin;

    protected override (double From, double To, double Start) Place(double moved)
    {
        double from = From.With(moved), to = To.With(moved);
        return (from, to, At switch
        {
            AnchoredAlignment.End => to - Length,
            AnchoredAlignment.Middle => Math.Max(from, (from + to - Length) / 2),
            AnchoredAlignment.Self when Self.Keyword == SelfAlignment.AnchorCenter => Centred(AnchorMiddle + moved, from, to, Block.Start, Block.End),
            AnchoredAlignment.Self => Aligned(Self.Keyword!, from, to, Block.Start, Block.End),
            _ => from,
        });
    }
}
