using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

// What is positioned in an inline element that is broken around a block (CSS 2.1 §9.2.1.1).
//
// The element is its containing block, and reaches from the start of its first piece to the end of its last one. The pieces are on
// lines before and after the block, and the last is laid out after the block. What is positioned in the element is laid out after all of
// them, as everything out of the flow is (CssBox.OutOfFlow.cs).
internal partial class CssBox
{
    /// <summary>
    /// The block that holds the lines with the pieces of <paramref name="inline"/> and the blocks between them, or null where the
    /// element is not broken.
    /// </summary>
    private static CssBox? BlockAroundPiecesOf(CssBox inline)
    {
        if (inline.SplitFragments is not [var box, ..])
            return null;

        while (box is { Display: CssConstants.Inline, ParentBox: { } parent })
            box = parent;

        return box.ParentBox;
    }

    /// <summary>
    /// The containing block that <paramref name="inline"/>, which is broken around a block, is for what is positioned in it: from the start
    /// of its first piece to the end of its last one, as in browsers, and nothing wide if that is before the start on its line.
    /// </summary>
    /// <remarks>
    /// An empty piece that is alone on its line makes no line there (CSS 2.1 §9.4.2). The element does not end with one, but can start with it,
    /// where a block is the first thing in it. The host leaves no piece after a block that is the last thing, and the element ends before that.
    /// </remarks>
    private static RectangleF GetBoxOfPieces(CssBox inline)
    {
        var pieces = inline.SplitFragments!;
        var last = pieces.FindLast(static piece => piece.Rectangles.Count > 0) ?? pieces[0];
        var start = PaddingBoxOnLine(pieces[0], pieces[0].FirstHostingLineBox);
        var end = PaddingBoxOnLine(last, last.LastHostingLineBox);

        var (left, right) = BlockAroundPiecesOf(inline)?.Direction == CssConstants.Rtl
            ? (Math.Min(end.Left, start.Right), start.Right)
            : (start.Left, Math.Max(start.Left, end.Right));

        return RectangleF.FromLTRB((float)left, (float)start.Top, (float)right, (float)Math.Max(start.Top, end.Bottom));
    }

    /// <summary>
    /// The padding box of <paramref name="piece"/> on <paramref name="line"/>, which is as tall as its font whatever is on the line (CSS 2.1
    /// §10.6.1). Without a rectangle there it is empty, where the flow opened it (<see cref="CssLayoutEngine.FlowBox"/>).
    /// </summary>
    private static (double Left, double Top, double Right, double Bottom) PaddingBoxOnLine(CssBox piece, CssLineBox? line)
    {
        if (line != null && piece.Rectangles.TryGetValue(line, out var rectangle))
        {
            var (hasLeft, hasRight) = line.SidesOnLine(piece);
            double left = rectangle.Left + (hasLeft ? piece.ActualBorderLeftWidth : 0);
            double right = rectangle.Right - (hasRight ? piece.ActualBorderRightWidth : 0);

            if (CssLayoutEngine.InlinePaddingBoxOn(line, piece) is not var (fontTop, fontBottom))
                return (left, rectangle.Top + piece.ActualBorderTopWidth, right, rectangle.Bottom - piece.ActualBorderBottomWidth);

            return (left, fontTop, right, fontBottom);
        }

        double top = piece.Location.Y - piece.ActualPaddingTop, height = 0;

        // The text of the element is on that line in browsers, where the block is only around something positioned.
        if (piece.LastHostingLineBox is { } hosting && CssLayoutEngine.IsBrokenAroundNothing(piece, hosting.OwnerBox))
        {
            top += CssLayoutEngine.HalfLeading(piece);
            height = piece.ActualPaddingTop + piece.ActualFont.Height + piece.ActualPaddingBottom;
        }

        return (piece.Location.X - piece.ActualPaddingLeft, top, piece.Location.X + piece.ActualPaddingRight, top + height);
    }

    /// <summary>How far down relative offsets have moved this box, its own and those of the boxes it is in.</summary>
    internal double RelativeShiftDown => Location.Y - PlacedAt.Y;
}
