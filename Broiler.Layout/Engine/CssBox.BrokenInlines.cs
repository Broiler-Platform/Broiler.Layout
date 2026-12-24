using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

// What is positioned in an inline element that is broken around a block (CSS 2.1 §9.2.1.1).
//
// The element is its containing block, and reaches from the start of its first piece to the end of its last one. The pieces are on
// lines before and after the block, and the last is laid out after the block. So what is positioned in the element waits until all
// that is in the block around the pieces is laid out.
//
// It was laid out with the block before. A badge in a card in a link was placed by what is before the card in the link, and in the next
// layout also by where the text after the card had been in this one. So it moved when the page was laid out again: below the card, or
// anywhere else if the box around the link had been moved since, as an item of a flex container is.
internal partial class CssBox
{
    /// <summary>Whether the children of this box are being laid out, and what waits for a broken inline element comes after them.</summary>
    private bool _laysOutChildren;

    private List<CssBox>? _waitingForInlines;

    /// <summary>
    /// While this box waits for the inline element it is placed by, where it was when it began to, and where the block of its static
    /// position was.
    /// </summary>
    private (PointF Own, PointF Block)? _waitsSince;

    /// <summary>The children of this box are laid out from here on, up to <see cref="EndLayoutOfChildren"/>.</summary>
    internal void BeginLayoutOfChildren() => _laysOutChildren = true;

    /// <summary>The children of this box are laid out. Lays out what waits for the broken inline elements among them.</summary>
    internal void EndLayoutOfChildren(ILayoutEnvironment g)
    {
        _laysOutChildren = false;

        if (_waitingForInlines is not { } waiting)
            return;

        _waitingForInlines = null;

        foreach (var box in waiting)
            box.LayOutAfterItsInline(g, block: this);
    }

    /// <summary>
    /// Whether this box is placed by an inline element that is broken around a block, and is not laid out yet as a whole. The box waits for
    /// that, and is laid out by <see cref="EndLayoutOfChildren"/>.
    /// </summary>
    private bool WaitsForItsInline()
    {
        if (Position != CssConstants.Absolute || FindPositionedContainingBlock() is not { SplitFragments: not null } inline
            || !IsInlineContainingBlock(inline) || BlockAroundPiecesOf(inline) is not { _laysOutChildren: true } block)
        {
            return false;
        }

        (block._waitingForInlines ??= []).Add(this);
        _waitsSince = (Location, StaticPositionBlock.Location);
        return true;
    }

    /// <summary>Lays this box out, which has waited for its inline element, in the layout of <paramref name="block"/>.</summary>
    private void LayOutAfterItsInline(ILayoutEnvironment g, CssBox block)
    {
        // The lines around it can have been laid out several times, and it is by now.
        if (_waitsSince is not { } then)
            return;

        // At its static position, the box goes where what is around it goes. That can have moved in its block since: with the
        // relative offset of the element, or as the content of a table cell with `vertical-align: middle`.
        var now = StaticPositionBlock.Location;
        double dx = Location.X - then.Own.X - (now.X - then.Block.X);
        double dy = Location.Y - then.Own.Y - (now.Y - then.Block.Y);

        _waitsSince = null;
        _laidOutIn = block;

        if (ParentBox is { } container && container.IsFlexContainer())
            container.LayOutOutOfFlowFlexChild(g, this, container.ClientLeft, container.ClientTop);
        else
            PerformLayout(g);

        _laidOutIn = null;

        if (Math.Abs(dx) > 0.01 && Left is null or CssConstants.Auto && Right is null or CssConstants.Auto)
            OffsetLeft(dx);

        if (Math.Abs(dy) > 0.01 && Top is null or CssConstants.Auto && Bottom is null or CssConstants.Auto)
            OffsetTop(dy);
    }

    /// <summary>The block whose place the static position of this box goes by.</summary>
    private CssBox StaticPositionBlock => InlineStaticPosition?.Block ?? ContainingBlock;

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

            // The baseline of the line does not move with a relative offset of the element.
            double shift = piece.RelativeShiftDown - line.OwnerBox.RelativeShiftDown;
            return (left, fontTop + shift, right, fontBottom + shift);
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
    private double RelativeShiftDown => Location.Y - PlacedAt.Y;
}
