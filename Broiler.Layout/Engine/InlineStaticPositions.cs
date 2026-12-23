using System;

using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// The static position (CSS2.1 §10.3.7, §10.6.4) of an absolutely or fixed positioned box among a
/// block's inline content: its place on its line. The box stands to the right of the place, or to the
/// left of it where the line runs from right to left.
/// </summary>
/// <param name="Block">The block the line belongs to, which the place is measured from.</param>
/// <param name="FromLeft">How far the place is from the block's left border edge.</param>
/// <param name="FromTop">How far the top of the line is from the block's top border edge.</param>
/// <param name="Height">
/// The height of the line, in which <c>align-self</c> aligns the box (CSS Position 3, the static
/// position rectangle). 0 for a line that holds nothing else.
/// </param>
/// <param name="IsRightToLeft">Whether the line runs from right to left.</param>
/// <param name="IsAligned">
/// Whether <c>justify-self</c> and <c>align-self</c> align the box there. They do not where the block holds
/// nothing in the flow: it has no lines then, and browsers leave the box where one would start.
/// </param>
/// <remarks>
/// Measured from the block, the place goes where the block goes. It was kept in page coordinates, and
/// a box in an inline-block, which is laid out before the line the inline-block is on is aligned, was
/// then put where the inline-block had been.
/// </remarks>
internal readonly record struct InlineStaticPosition(
    CssBox Block, double FromLeft, double FromTop, double Height, bool IsRightToLeft, bool IsAligned)
{
    internal double X => Block.Location.X + FromLeft;

    internal double Y => Block.Location.Y + FromTop;
}

/// <summary>
/// An absolutely or fixed positioned box the flow came to on a line, and its place there.
/// </summary>
internal sealed class OutOfFlowBox(CssBox box, CssLineBox line, double x, double lineTop)
{
    internal CssBox Box { get; } = box;

    /// <summary>The place: where the flow was, and where aligning the line has moved that since.</summary>
    internal double X { get; set; } = x;

    /// <summary>
    /// The place before the line was aligned. It is kept because a line can be aligned twice
    /// (CssLineBox.AssignRectanglesToBoxes), and stretching it starts from there.
    /// </summary>
    internal double FlowX { get; set; } = x;

    /// <summary>
    /// How many spaces, and other places to stretch, come before that on a line that may be justified
    /// (<see cref="CssLineBox.Justification"/>).
    /// </summary>
    internal int Opportunities { get; } = line.Justification?.Opportunities ?? 0;

    /// <summary>The top of the line when the flow came to the box.</summary>
    internal double LineTop { get; } = lineTop;

    /// <summary>What the flow had put on the line by then, as for an <see cref="EmptyInlineBox"/>.</summary>
    internal int ContentBefore { get; } = line.ContentCount;

    internal double? SpaceBefore { get; set; } = line.TrailingSpace;

    /// <summary>How many inline boxes the flow had opened on the line (<see cref="CssLineBox.Openings"/>).</summary>
    internal int OpeningsBefore { get; } = line.Openings.Count;

    /// <summary>Whether one of them opened after all the content and white space before the box.</summary>
    internal bool FollowsOpening { get; } = line.Openings.Count > line.OpeningsBeforeBreak;

    /// <summary>Whether the box is on a line of its own, whose place the other content does not move.</summary>
    internal bool IsAlone { get; set; }
}

/// <summary>
/// The absolutely and fixed positioned boxes among a block's inline content, and the place each has on
/// its line.
/// </summary>
/// <remarks>
/// <para>
/// A box with <c>left</c> and <c>right</c> both <c>auto</c> goes where it would be in the flow (CSS2.1
/// §10.3.7), and browsers put it at the place the flow has come to on the line. The flow notes that
/// place from left to right, before the line is aligned, a right-to-left one mirrored and the white
/// space at its end removed. The box was left there: after "abc " in a right-to-left 200px block of
/// 16px monospace it was 38px in, where browsers put its right side against the left of "abc", 171px
/// in; and centred, 38px in and not 114px.
/// </para>
/// <para>
/// So a line keeps the boxes the flow came to on it (<see cref="CssLineBox.OutOfFlowBoxes"/>) until it
/// is settled, and what moves its content moves their places, as it moves the empty inline boxes.
/// </para>
/// </remarks>
internal static class InlineStaticPositions
{
    /// <summary>
    /// Notes that the flow of <paramref name="block"/> came to <paramref name="box"/> on
    /// <paramref name="line"/>, at <paramref name="x"/>.
    /// </summary>
    internal static void Note(CssBox box, CssBox block, CssLineBox line, double x, double lineTop)
    {
        // A flex or grid container's lines are not lines of text, but how its items are laid out. And
        // vertical text is laid out in horizontal lines and turned afterwards, without the boxes that are
        // out of the flow (CssBox.ApplyVerticalWritingModeFlow). In both, the box keeps this place.
        if (InlineFloats.IsFlexOrGridContainer(block)
            || (VerticalFlowPrototype.Enabled && CssBoxProperties.IsVerticalWritingMode(block.WritingMode)))
        {
            SetPlace(box, new InlineStaticPosition(
                block, x - block.Location.X, lineTop - block.Location.Y, Height: 0, IsRightToLeft: false, IsAligned: true));
            return;
        }

        line.OutOfFlowBoxes.Add(new OutOfFlowBox(box, line, x, lineTop));
    }

    /// <summary>
    /// The flow has just gone on with <paramref name="content"/> from <paramref name="line"/>, whose right
    /// edge is <paramref name="lineRight"/>, to <paramref name="next"/>, which starts at
    /// <paramref name="nextLeft"/>: takes along the boxes it came to after the point where the line broke.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The line breaks after the white space at its end (CSS Text 3 §5), also after what of it collapses. A
    /// box right after that stays, but an inline box that opens there begins the next line, and what comes
    /// after goes along: the tooltip in a link that wraps is at the start of the link. If the white space
    /// itself does not fit on the line, what follows it does not stay, either.
    /// </para>
    /// <para>
    /// On the next line the box is as far in as the inline boxes it is in that begin there. One that opened
    /// past the end of the line does not (CssLayoutEngine.CarryOpenedInlineBoxes), nor does one that has
    /// ended before the box: after "aaaa " and a padded empty span the box stood as far into that line as
    /// the span is wide, where browsers put it at the start.
    /// </para>
    /// </remarks>
    internal static void Carry(CssBox content, CssLineBox line, CssLineBox next, double lineRight, double nextLeft)
    {
        if (line.OutOfFlowBoxes.Count == 0 || CssLayoutEngine.IsInAbsposSubtree(content, line.OwnerBox))
            return;

        for (int i = line.OutOfFlowBoxes.Count - 1; i >= 0; i--)
        {
            var box = line.OutOfFlowBoxes[i];

            // The first white space after the content is the one the line breaks at, so a box before it stays.
            if (box.ContentBefore != line.ContentCount || (box.SpaceBefore == null && line.TrailingSpace != null))
                break;

            if (!box.FollowsOpening && (box.SpaceBefore == null || box.X <= lineRight))
                break;

            double start = box.X;

            for (int j = box.OpeningsBefore - 1; j >= 0; j--)
            {
                var opening = line.Openings[j];

                if (opening.ContentBefore != box.ContentBefore || opening.SpaceBefore != box.SpaceBefore)
                    break;

                if (opening.X <= lineRight && CssLayoutEngine.IsInside(box.Box, opening.Box))
                    start = opening.X;
            }

            line.OutOfFlowBoxes.RemoveAt(i);
            next.OutOfFlowBoxes.Insert(0, new OutOfFlowBox(box.Box, next, nextLeft + box.X - start, next.FlowTop ?? box.LineTop));
        }
    }

    /// <summary>
    /// Readies the places on <paramref name="line"/> for its alignment. One at the end of the line moves
    /// back over the collapsible white space before it, which is removed there (CSS Text 3 §4.1.3). One on
    /// a line that holds nothing in the flow, or left on its own when the first content did not fit beside
    /// the floats and moved the line down, is aligned by itself.
    /// </summary>
    internal static void Settle(CssLineBox line)
    {
        if (line.OutOfFlowBoxes.Count == 0)
            return;

        bool holdsContent = CssLayoutEngine.HoldsInFlowContent(line, line.OwnerBox);

        foreach (var box in line.OutOfFlowBoxes)
        {
            // Settled already, in a pass over the line before this one (see CssLineBox.AssignRectanglesToBoxes).
            if (box.IsAlone)
                continue;

            if (!holdsContent || box.LineTop != line.FlowTop)
            {
                box.X = AlignAlone(line, box);
                box.IsAlone = true;
            }
            else if (box.SpaceBefore is double space && box.ContentBefore == line.ContentCount)
            {
                box.X -= space;
                box.FlowX -= space;
                box.SpaceBefore = null;
            }
        }
    }

    /// <summary>
    /// Where the alignment of <paramref name="line"/> puts the place of a box that is alone on it: between
    /// the floats beside it, after the indent and the edges of the inline boxes it is in.
    /// </summary>
    private static double AlignAlone(CssLineBox line, OutOfFlowBox box)
    {
        var block = line.OwnerBox;
        double lineHeight = block.ActualLineHeight > 0 ? block.ActualLineHeight : block.ActualFont.Height;
        double left = CssLayoutEngine.BandLeftAt(block, box.LineTop, lineHeight, block.ClientLeft);
        double right = CssLayoutEngine.BandRightAt(block, box.LineTop, lineHeight, block.ClientRight);
        double before = Math.Max(0, box.X - left);
        double free = Math.Max(0, right - left - before);

        double freeAtLeft = CssLayoutEngine.LineAlignment(line, line.IsRightToLeft) switch
        {
            CssConstants.Right => free,
            CssConstants.Center => free / 2,
            CssConstants.Justify when line.IsRightToLeft => free,
            _ => 0,
        };

        return line.IsRightToLeft ? right - before - (free - freeAtLeft) : left + before + freeAtLeft;
    }

    /// <summary>Moves the places on <paramref name="line"/> with its content by <paramref name="dx"/>.</summary>
    internal static void Shift(CssLineBox line, double dx)
    {
        foreach (var box in line.OutOfFlowBoxes)
        {
            if (!box.IsAlone)
                box.X += dx;
        }
    }

    /// <summary>
    /// Mirrors the places on <paramref name="line"/>, a right-to-left one, as its words are mirrored
    /// between <paramref name="left"/> and <paramref name="right"/>. The boxes placed on the line whole
    /// count too: the words leave them where they are, but what comes after them belongs to the left of
    /// them all. What comes first is no further right than the line starts, however far the padding of an
    /// inline box keeps the words from there.
    /// </summary>
    internal static void Mirror(CssLineBox line, double left = double.MaxValue, double right = double.MinValue)
    {
        if (line.OutOfFlowBoxes.Count == 0)
            return;

        foreach (var (box, rect) in line.Rectangles)
        {
            left = Math.Min(left, rect.Left - box.ActualMarginLeft);
            right = Math.Max(right, rect.Right + box.ActualMarginRight);
        }

        double start = Math.Max(right, line.OwnerBox.ClientRight);

        foreach (var box in line.OutOfFlowBoxes)
        {
            if (!box.IsAlone)
                box.X = Math.Min(left + right - box.X, start);
        }
    }

    /// <summary>
    /// Gives each box on <paramref name="line"/>, which is where it stays now and ends at
    /// <paramref name="lineBottom"/>, its static position.
    /// </summary>
    internal static void Place(CssLineBox line, double lineBottom)
    {
        if (line.OutOfFlowBoxes.Count == 0)
            return;

        // A <br> beside the block is in the flow with it: the host puts what is between two of them in
        // anonymous blocks.
        var block = line.OwnerBox;
        bool isAligned = CssLayoutEngine.InlineBoxHasInFlowContent(block)
            || block is { HtmlTag: null, ParentBox: { } parent } && parent.Boxes.Exists(child => child.IsBrElement);

        foreach (var box in line.OutOfFlowBoxes)
        {
            double x = box.X;
            double top = box.LineTop + line.RestackTop;
            double bottom = Math.Max(top, lineBottom);

            // A block-level box would be no part of the line, but a block of its own (§9.2.1.1), below what
            // comes before it there.
            if (!box.Box.IsInline)
            {
                x = line.IsRightToLeft ? block.ClientRight : block.ClientLeft;
                top = bottom = box.ContentBefore > 0 ? bottom : top;
            }

            // Where line-height is 0 a line has no height, though its letters do.
            double height = box.IsAlone || block.ActualLineHeight <= 0 ? 0 : bottom - top;

            SetPlace(box.Box, new InlineStaticPosition(
                block, x - block.Location.X, top - block.Location.Y, height, line.IsRightToLeft, isAligned));

            // Text that the box holds itself is drawn from a line, and goes on this one now that nothing
            // on it is placed any more. An image is drawn from its box.
            if (!box.Box.IsImage)
                box.Box.Words.ForEach(line.ReportExistanceOf);
        }
    }

    /// <summary>
    /// Gives <paramref name="box"/> its static position, and puts it there if it holds words itself, which
    /// the flow has not put on the line.
    /// </summary>
    private static void SetPlace(CssBox box, InlineStaticPosition place)
    {
        box.InlineStaticPosition = place;

        if (box.Words.Count > 0)
            CssLayoutEngine.PlaceAtStaticPosition(box, place);
    }
}
