using System;
using System.Linq;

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

    /// <summary>How many of them opened before the last content or white space before the box.</summary>
    internal int OpeningsBeforeBreak { get; } = line.OpeningsBeforeBreak;

    /// <summary>Whether one of them opened after all the content and white space before the box.</summary>
    internal bool FollowsOpening => OpeningsBefore > OpeningsBeforeBreak;

    /// <summary>How many of them there are up to the last that counts without content.</summary>
    internal int OpeningsThatCount { get; } = line.OpeningsThatCount;

    /// <summary>
    /// Whether an inline box that counts without content comes before the box on its line
    /// (<see cref="CssLineBox.OpeningsThatCount"/>).
    /// </summary>
    internal bool IsAfterInlineBox { get; init; } = line.OpeningsThatCount > 0;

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
        // out of the flow (CssBox.ApplyVerticalWritingModeFlow). In both, the box keeps this place, but for
        // a block in vertical text, which is not on the line, and is put below it all the same.
        if (InlineFloats.IsFlexOrGridContainer(block)
            || (box.IsInline && VerticalFlowPrototype.Enabled && CssBoxProperties.IsVerticalWritingMode(block.WritingMode)))
        {
            SetPlace(box, new InlineStaticPosition(
                block, x + line.FloatShift - block.Location.X, lineTop - block.Location.Y, Height: 0, IsRightToLeft: false, IsAligned: true));
            return;
        }

        line.OutOfFlowBoxes.Add(new OutOfFlowBox(box, line, x, lineTop));
    }

    /// <summary>
    /// The flow has just gone on from <paramref name="line"/> to <paramref name="next"/>: takes along the boxes it
    /// came to after the point where the line broke, those from <paramref name="first"/> on, which are
    /// <paramref name="shift"/> along there. The inline boxes from <paramref name="firstOpening"/> on go along, too.
    /// </summary>
    /// <remarks>
    /// A box right after the white space the line breaks at stays, but an inline box that opens there begins
    /// the next line (<see cref="CssLineBox.StartOfNextLine"/>), and what comes after goes along: the tooltip in
    /// a link that wraps is at the start of the link.
    /// </remarks>
    internal static void Carry(CssLineBox line, CssLineBox next, int firstOpening, int first, double shift)
    {
        foreach (var box in line.OutOfFlowBoxes.Skip(first))
        {
            next.OutOfFlowBoxes.Add(new OutOfFlowBox(box.Box, next, box.X + shift, next.FlowTop ?? box.LineTop)
            {
                IsAfterInlineBox = box.OpeningsThatCount > firstOpening,
            });
        }

        line.OutOfFlowBoxes.RemoveRange(first, line.OutOfFlowBoxes.Count - first);
    }

    /// <summary>
    /// <paramref name="line"/>, which holds nothing in the flow yet, has moved down below floats that left no
    /// room for its first content, and <paramref name="shift"/> along: takes the boxes on it along.
    /// </summary>
    /// <remarks>
    /// Browsers can break the line after a float on it in text that wraps. A box before that, or right after it,
    /// stays where the line would have begun, as one does right after the white space a line breaks at
    /// (<see cref="Carry"/>), and is on its own there (<see cref="Settle"/>). One in an inline box that opens
    /// after the float goes along, and all of them do where there is no such float. They stayed: the tooltip
    /// in a link whose text went below a float was beside the float, away from the link.
    /// </remarks>
    internal static void GoAlong(CssLineBox line, double shift)
    {
        var breakAfter = line.Floats.FindLast(floatOnLine =>
            floatOnLine.Box.ParentBox?.WhiteSpace is not (CssConstants.NoWrap or CssConstants.Pre));

        for (int i = breakAfter?.OutOfFlowBefore ?? 0; i < line.OutOfFlowBoxes.Count; i++)
        {
            var box = line.OutOfFlowBoxes[i];

            if (breakAfter == null || box.OpeningsBefore > breakAfter.OpeningsBefore)
            {
                line.OutOfFlowBoxes[i] = new OutOfFlowBox(box.Box, line, box.X + shift, line.FlowTop ?? box.LineTop)
                {
                    IsAfterInlineBox = box.IsAfterInlineBox,
                };
            }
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
    /// Mirrors the places on <paramref name="line"/>, a right-to-left one, with what else is on it, between its
    /// two edges, whose positions add up to <paramref name="edges"/>.
    /// </summary>
    internal static void Mirror(CssLineBox line, double edges)
    {
        foreach (var box in line.OutOfFlowBoxes)
        {
            if (!box.IsAlone)
                box.X = edges - box.X;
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
                top = bottom = box.ContentBefore > 0 || box.IsAfterInlineBox ? bottom : top;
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
    /// Whether <paramref name="box"/>, an inline box, has a margin, a border or padding where it starts, in the
    /// direction of its own text. Any of them counts, also where a negative margin takes the padding back.
    /// </summary>
    /// <remarks>
    /// This and <see cref="HoldsNothing"/> are what counts before a positioned block in Chromium 159, besides content.
    /// An edge at the end does not, nor the inline box itself, if it holds a float or a positioned box, or goes on. Only
    /// content counted: the block was at the top of the line, over the text, after <c>&lt;a id="top"&gt;&lt;/a&gt;</c>
    /// and in a link with padding.
    /// </remarks>
    internal static bool HasEdgeAtStart(CssBox box) => box.Direction == CssConstants.Rtl
        ? !(IsNothing(box.ActualMarginRight) && IsNothing(box.ActualBorderRightWidth) && IsNothing(box.ActualPaddingRight))
        : !(IsNothing(box.ActualMarginLeft) && IsNothing(box.ActualBorderLeftWidth) && IsNothing(box.ActualPaddingLeft));

    private static bool IsNothing(double width) => width is 0 or double.NaN;

    /// <summary>
    /// Whether <paramref name="box"/>, an inline box with no content, has nothing in it at all, but for hidden boxes and
    /// white space that has collapsed.
    /// </summary>
    internal static bool HoldsNothing(CssBox box) => box.Boxes.TrueForAll(static child =>
        child.Display == CssConstants.None || child is { HtmlTag: null, Words.Count: 0, Boxes.Count: 0 } && child.Text.Length > 0);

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
