using System;
using System.Collections.Generic;

using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// The horizontal space each line box in one block has left after the floats in its block
/// formatting context have taken theirs (CSS2.1 §9.5, §9.4.2).
/// </summary>
/// <remarks>
/// <para>
/// A float is out of flow but not out of the way: line boxes beside it are shortened, which is
/// the whole point of floating something. Line layout used one <c>startx</c> and one
/// <c>limitRight</c> for the entire block, so nothing was shortened and text ran straight under
/// every float on the page — on <c>www.mediawiki.org</c> the article ran the full column width
/// underneath the thumbnail instead of stopping beside it, so no line after the first wrapped
/// where Chromium wrapped it and the rest of the page was displaced.
/// </para>
/// <para>
/// The band is only ever consulted for the vertical slice one line occupies, so it does not need
/// the full float geometry: it needs the innermost left and right margin edges among the floats
/// that overlap that slice, and the next float bottom to drop to when even the empty band is too
/// narrow for the word that has to go on the line.
/// </para>
/// </remarks>
internal sealed class LineFloatBands
{
    /// <summary>
    /// The least height that a line and a float beside it share, or two floats beside each other, in
    /// pixels. Those that share less only touch, and leave each other the whole width.
    /// </summary>
    /// <remarks>
    /// A box keeps its place and its size in single precision, so a float put right below a line can
    /// come out a millionth of a pixel above the line's bottom, and one as tall as a line can reach
    /// as far below it. Taken for beside a line it only touches, a float shortened the line: after
    /// 224px of text in a 500px block with lines of 18.4px, a 450px by 40px float had that text wrap
    /// in the 50px beside it and went where the text then ended, 73.6px down, where browsers put it
    /// 18.4px down. Browsers place boxes in steps of 1/64 or 1/60 of a pixel, and what overlaps there
    /// overlaps by more than this.
    /// </remarks>
    internal const double LeastOverlap = 0.01;

    private static readonly LineFloatBands EmptyBands = new([]);

    private readonly List<CssBox> _floats;
    private readonly bool _anyAbove;

    private LineFloatBands(List<CssBox> floats, bool anyAbove = false)
    {
        _floats = floats;
        _anyAbove = anyAbove;
    }

    internal static LineFloatBands Empty => EmptyBands;

    /// <summary>Whether there is no float before the block's lines at all, beside them or above.</summary>
    internal bool IsEmpty => _floats.Count == 0 && !_anyAbove;

    /// <summary>
    /// The floats that shorten <paramref name="blockBox"/>'s lines from the first: the ones earlier in
    /// its block formatting context.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The floats among its inline content are not there yet. They take room from the line their
    /// content reached and the ones below it, and never from the lines before (CSS 2.1 §9.5.1, rule 7),
    /// so each joins these (<see cref="With"/>) when the flow has come to it
    /// (<see cref="InlineFloats.Place"/>).
    /// </para>
    /// <para>
    /// The floated children of a flex or grid container are not placed on its lines, which hold its
    /// items, and count from the start once they have been laid out.
    /// </para>
    /// </remarks>
    internal static LineFloatBands For(CssBox blockBox)
    {
        // The block's lines start at its top and go down: a float that ends above it is beside none.
        // Those outside a formatting context do not reach the lines of its root (CSS2.1 §9.4.1).
        bool anyAbove = false;
        var before = CssBoxHelper.EstablishesBfc(blockBox)
            ? NoFloats
            : CssBoxHelper.CollectPrecedingFloatsInBfc(blockBox, below: blockBox.Location.Y, sizedOnly: true, out anyAbove);
        List<CssBox>? floats = before.Count > 0 ? before : null;

        if (InlineFloats.IsFlexOrGridContainer(blockBox))
        {
            foreach (var child in InlineFloats.Of(blockBox))
                Add(ref floats, child);
        }

        return floats == null && !anyAbove ? EmptyBands : new LineFloatBands(floats ?? NoFloats, anyAbove);
    }

    private static readonly List<CssBox> NoFloats = [];

    /// <summary>These bands with <paramref name="floatBox"/> among the floats, if it takes any room.</summary>
    internal LineFloatBands With(CssBox floatBox)
    {
        // An empty list may be a shared one.
        List<CssBox>? floats = _floats.Count > 0 ? _floats : null;
        Add(ref floats, floatBox);

        return floats == null || floats == _floats ? this : new LineFloatBands(floats, _anyAbove);
    }

    /// <summary>
    /// Lets go of <paramref name="floatBox"/>, the last float that <see cref="With"/> added or one of
    /// the last: the line it was put on broke before it.
    /// </summary>
    internal void Remove(CssBox floatBox)
    {
        int last = _floats.LastIndexOf(floatBox);

        if (last >= 0)
            _floats.RemoveAt(last);
    }

    /// <summary>The bands <paramref name="floats"/> leave, those of them that have been placed.</summary>
    internal static LineFloatBands Of(IEnumerable<CssBox> floats)
    {
        List<CssBox>? placed = null;

        foreach (var candidate in floats)
            Add(ref placed, candidate);

        return placed == null ? EmptyBands : new LineFloatBands(placed);
    }

    private static void Add(ref List<CssBox>? floats, CssBox candidate)
    {
        if (candidate.Float == CssConstants.None
            || candidate.Display == CssConstants.None
            || candidate.Size.Width <= 0
            || candidate.Size.Height <= 0)
        {
            return;
        }

        (floats ??= []).Add(candidate);
    }

    /// <summary>
    /// The leftmost x a line occupying <c>[top, top + height)</c> may use, given that it may not
    /// start before <paramref name="contentLeft"/>.
    /// </summary>
    internal double LeftAt(double top, double height, double contentLeft)
    {
        double edge = contentLeft;

        foreach (var floatBox in _floats)
        {
            if (floatBox.Float == CssConstants.Left && Overlaps(floatBox, top, height))
                edge = Math.Max(edge, floatBox.OuterRight);
        }

        return edge;
    }

    /// <summary>
    /// The rightmost x a line occupying <c>[top, top + height)</c> may use, given that it may not
    /// end after <paramref name="contentRight"/>.
    /// </summary>
    internal double RightAt(double top, double height, double contentRight)
    {
        double edge = contentRight;

        foreach (var floatBox in _floats)
        {
            if (floatBox.Float == CssConstants.Right && Overlaps(floatBox, top, height))
                edge = Math.Min(edge, floatBox.OuterLeft);
        }

        return edge;
    }

    /// <summary>
    /// The next y below <paramref name="top"/> at which the band gets wider — the bottom margin
    /// edge of the shallowest float still overlapping the line — or <see cref="double.NaN"/> when
    /// no float does. CSS2.1 §9.5: a line that cannot fit its first word beside the floats is
    /// moved down past them rather than overflowing.
    /// </summary>
    internal double NextBandBottom(double top, double height)
    {
        double next = double.NaN;

        foreach (var floatBox in _floats)
        {
            if (!Overlaps(floatBox, top, height))
                continue;

            double bottom = floatBox.OuterBottom;

            if (bottom > top && (double.IsNaN(next) || bottom < next))
                next = bottom;
        }

        return next;
    }

    /// <summary>Whether a float begins further down than <paramref name="top"/>.</summary>
    internal bool AnyBeginsBelow(double top) => _floats.Exists(floatBox => floatBox.OuterTop > top + LeastOverlap);

    /// <summary>
    /// Whether a float's margin box shares any of the vertical slice <c>[top, top + height)</c>, and
    /// does not only touch it (<see cref="LeastOverlap"/>). A zero-height line still occupies its own
    /// y, so an empty slice is treated as a hairline — otherwise a line whose height is not known yet
    /// would see no float at all.
    /// </summary>
    private static bool Overlaps(CssBox floatBox, double top, double height)
    {
        double floatTop = floatBox.OuterTop;
        double floatBottom = floatBox.OuterBottom;

        return floatTop < top + Math.Max(height - LeastOverlap, LeastOverlap) && floatBottom > top + LeastOverlap;
    }
}
