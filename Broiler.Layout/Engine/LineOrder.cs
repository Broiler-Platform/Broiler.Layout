using System;
using System.Collections.Generic;
using System.Drawing;

using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>What a <see cref="LineItem"/> notes.</summary>
internal enum LineItemKind
{
    /// <summary>An inline box opens: its start edge is on the line here.</summary>
    Open,

    /// <summary>An inline box closes: its end edge is on the line here.</summary>
    Close,

    /// <summary>A word, or the image of an image box.</summary>
    Word,

    /// <summary>A box placed on the line whole, as an inline-block is.</summary>
    Box,

    /// <summary>The room an inline replaced box without a word, as an <c>&lt;svg&gt;</c> is, takes.</summary>
    Replaced,

    /// <summary>White space between what is on the line.</summary>
    Space,

    /// <summary>A box out of the flow, which would stand here in it.</summary>
    OutOfFlow,
}

/// <summary>One thing the flow put on a line (<see cref="CssLineBox.Items"/>).</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Box">The box it is, or, for a word and white space, the box it is in.</param>
/// <param name="Word">The word.</param>
/// <param name="Width">How wide white space or a replaced box is.</param>
/// <param name="Collapses">Whether white space is removed at the end of a line (CSS Text 3 §4.1.3).</param>
internal readonly record struct LineItem(
    LineItemKind Kind, CssBox Box, CssRect? Word = null, double Width = 0, bool Collapses = true);

/// <summary>
/// Places what is on a line in the order it is seen in, where some of it runs from right to left.
/// </summary>
/// <remarks>
/// <para>
/// The flow (<c>CssLayoutEngine.FlowBox</c>) puts a block's content on its lines in document order,
/// from left to right, and in left-to-right text that is where it stays. A line holding anything that
/// runs from right to left keeps note of what the flow put on it (<see cref="CssLineBox.Items"/>), and
/// is laid out again from that here, once it is known which line holds what: CSS 2.1 §8.6 and §9.10,
/// CSS Writing Modes 4 §2.
/// </para>
/// <para>
/// What an inline box holds runs as what is around it does, unless the box has a <c>unicode-bidi</c>
/// of its own, as one with a <c>dir</c> attribute has: it then runs by the box's <c>direction</c>, and
/// the box stands among what is around it as one thing. Margins, borders and padding keep to their
/// sides, and a box that goes on over several lines has its start edge, the right one in right-to-left
/// text, on the first of them.
/// </para>
/// <para>
/// Only the words were set from right to left, by mirroring them, and the inline-blocks stayed as the
/// flow had put them: three of 50px in a right-to-left 300px block stood 150px, 200px and 250px in,
/// where browsers put the first at the right, 250px in. A line too long for its block overflowed it at
/// the right. And what stood left of a word was put right of it: with <c>padding: 0 7px 0 3px</c> the
/// word of a span stood 7px from the span's right only in left-to-right text.
/// </para>
/// <para>
/// A word goes by the direction it is given, not by its script: words of Latin letters in right-to-left
/// text run from right to left too, as they always have here, where browsers set them from left to right
/// (UAX #9).
/// </para>
/// </remarks>
internal static class LineOrder
{
    /// <summary>
    /// Whether anything on the lines of <paramref name="blockBox"/> may run from right to left. What
    /// is inside a box placed on a line whole is on lines of its own.
    /// </summary>
    internal static bool IsNeeded(CssBox blockBox) =>
        blockBox.IsRightToLeft() || IsPlaintext(blockBox) || HoldsRightToLeftInline(blockBox);

    private static bool HoldsRightToLeftInline(CssBox box)
    {
        foreach (var child in box.Boxes)
        {
            if (child.Display == CssConstants.None
                || child.Float != CssConstants.None
                || CssBoxHelper.IsAtomicInlineLevel(child.Display)
                || CssBoxHelper.IsOutOfFlowPositioned(child))
            {
                continue;
            }

            if (child.IsRightToLeft() || IsPlaintext(child) || HoldsRightToLeftInline(child))
                return true;
        }

        return false;
    }

    private static bool IsPlaintext(CssBox box) =>
        string.Equals(box.UnicodeBidi, "plaintext", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The room the start edge of an inline box takes on its line, its margin, border and padding: the
    /// left one, or in right-to-left text the right one (CSS 2.1 §8.6).
    /// </summary>
    internal static double StartEdge(CssBox box) =>
        Margin(box.IsRightToLeft() ? box.ActualMarginRight : box.ActualMarginLeft) + StartInset(box);

    /// <summary>The room the end edge of an inline box takes on its line; see <see cref="StartEdge"/>.</summary>
    internal static double EndEdge(CssBox box) =>
        Margin(box.IsRightToLeft() ? box.ActualMarginLeft : box.ActualMarginRight) + EndInset(box);

    /// <summary>The start edge of an inline box without its margin; see <see cref="StartEdge"/>.</summary>
    internal static double StartInset(CssBox box) => box.IsRightToLeft() ? RightInset(box) : LeftInset(box);

    /// <summary>The end edge of an inline box without its margin; see <see cref="StartEdge"/>.</summary>
    internal static double EndInset(CssBox box) => box.IsRightToLeft() ? LeftInset(box) : RightInset(box);

    private static double LeftInset(CssBox box) => box.ActualBorderLeftWidth + box.ActualPaddingLeft;

    private static double RightInset(CssBox box) => box.ActualBorderRightWidth + box.ActualPaddingRight;

    private static double LeftEdge(CssBox box) => Margin(box.ActualMarginLeft) + LeftInset(box);

    private static double RightEdge(CssBox box) => Margin(box.ActualMarginRight) + RightInset(box);

    private static double Margin(double margin) => double.IsNaN(margin) ? 0 : margin;

    /// <summary>
    /// Places what is on <paramref name="line"/> between <paramref name="left"/> and
    /// <paramref name="right"/>, aligned as <paramref name="textAlign"/> says: <c>left</c>,
    /// <c>right</c>, <c>center</c> or <c>justify</c>.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="rightToLeft">Whether the line itself runs from right to left.</param>
    /// <param name="left">The left end of the room the line has.</param>
    /// <param name="right">The right end of it.</param>
    /// <param name="textAlign">The side the line keeps to.</param>
    /// <remarks>
    /// CSS Text 3 §7.1: a line too long for its room keeps to its start, whatever its alignment, and
    /// overflows at its end, which in right-to-left text is on the left.
    /// </remarks>
    internal static void Place(CssLineBox line, bool rightToLeft, double left, double right, string textAlign)
    {
        if (line.Items is not { Count: > 0 } items)
            return;

        var content = new Reader(line, rightToLeft).Read(items);
        double free = right - left - content.Measure(line);
        double start = rightToLeft ? free : 0;

        if (free > 0)
        {
            switch (textAlign)
            {
                case CssConstants.Justify when content.CountSpaces() is > 0 and var spaces:
                    content.WidenSpaces(free / spaces);
                    start = 0;
                    break;

                case CssConstants.Justify:
                    break;

                case CssConstants.Right:
                    start = free;
                    break;

                case CssConstants.Center:
                    start = free / 2;
                    break;

                default:
                    start = 0;
                    break;
            }
        }

        line.InlineBoxExtents = [];

        var order = new List<OutOfFlowBox?>();
        content.PlaceAt(left + start, line, order);

        // A block-level box begins a line of its own, below what is before it from where the block's text
        // starts (see InlineStaticPositions.Place). In text that runs the other way than the block, that is
        // what comes after it.
        if (line.OwnerBox.IsRightToLeft())
            order.Reverse();

        bool afterContent = false;

        foreach (var box in order)
        {
            if (box == null)
                afterContent = true;
            else
                box.IsAfterContent = afterContent;
        }
    }

    /// <summary>
    /// Something on a line and the room it takes along it: an inline box, or as much of one as is on
    /// the line, with what it holds; or a word, a box placed whole, or white space.
    /// </summary>
    private sealed class Piece(LineItemKind kind, CssBox? box)
    {
        /// <summary>What it is; an inline box, and the line itself, is an <see cref="LineItemKind.Open"/>.</summary>
        public LineItemKind Kind { get; } = kind;

        /// <summary>The box, or null for the line itself and for words set together.</summary>
        public CssBox? Box { get; } = box;

        public CssRect? Word { get; init; }

        /// <summary>How much of the line it takes, with its margins.</summary>
        public double Width { get; set; }

        /// <summary>What an inline box holds, in document order; null for anything else.</summary>
        public List<Piece>? Pieces { get; init; }

        /// <summary>Whether what it holds runs from right to left.</summary>
        public bool RightToLeft { get; init; }

        /// <summary>
        /// Whether the words in it do. They differ in an inline box with a <c>direction</c> of its own
        /// but no <c>unicode-bidi</c>, which moves nothing but its words.
        /// </summary>
        public bool WordsRightToLeft { get; init; }

        /// <summary>Whether the inline box starts on the line, and does not go on from the one before.</summary>
        public bool Starts { get; init; }

        /// <summary>Whether the inline box ends on the line, and does not go on on the next.</summary>
        public bool Ends { get; set; }

        /// <summary>
        /// CSS 2.1 §8.6: the leftmost piece of an inline box has its left edge, where the box starts on
        /// the line in left-to-right text and where it ends on it in right-to-left text.
        /// </summary>
        private bool HasLeftEdge => Box != null && (Box.IsRightToLeft() ? Ends : Starts);

        private bool HasRightEdge => Box != null && (Box.IsRightToLeft() ? Starts : Ends);

        /// <summary>Finds how much of the line it takes, and returns that.</summary>
        public double Measure(CssLineBox line)
        {
            switch (Kind)
            {
                case LineItemKind.Word:
                    Width = Word!.Width;
                    break;

                case LineItemKind.Box:
                    Width = Margin(Box!.ActualMarginLeft) + Margin(Box.ActualMarginRight)
                        + (line.Rectangles.TryGetValue(Box, out var placed) ? placed.Width : Box.Size.Width);
                    break;

                case LineItemKind.Open:
                    Width = (HasLeftEdge ? LeftEdge(Box!) : 0) + (HasRightEdge ? RightEdge(Box!) : 0);

                    foreach (var piece in Pieces!)
                        Width += piece.Measure(line);
                    break;
            }

            return Width;
        }

        /// <summary>How many stretches of white space there are to justify the line by (CSS Text 3 §7.3).</summary>
        public int CountSpaces()
        {
            if (Kind == LineItemKind.Space)
                return Width > 0 ? 1 : 0;

            int count = 0;
            foreach (var piece in Pieces ?? [])
                count += piece.CountSpaces();

            return count;
        }

        /// <summary>Makes each stretch of white space in it wider, and it with them.</summary>
        public double WidenSpaces(double by)
        {
            double widened = Kind == LineItemKind.Space && Width > 0 ? by : 0;

            foreach (var piece in Pieces ?? [])
                widened += piece.WidenSpaces(by);

            Width += widened;
            return widened;
        }

        /// <summary>
        /// Puts it on the line from <paramref name="x"/> on, and returns where what is to be seen of it
        /// starts and ends there, or null if there is nothing. Adds to <paramref name="order"/> the boxes
        /// out of the flow from left to right, with a null for each thing in the flow between them.
        /// </summary>
        public (double Left, double Right)? PlaceAt(double x, CssLineBox line, List<OutOfFlowBox?> order)
        {
            if (Kind is LineItemKind.Box or LineItemKind.Replaced || Word is { IsLineBreak: false })
                order.Add(null);

            switch (Kind)
            {
                case LineItemKind.Word:
                    Word!.Left = x;
                    return (x, x + Width);

                case LineItemKind.Box:
                    CssLayoutEngine.PlaceWholeBoxAt(line, Box!, x + Margin(Box!.ActualMarginLeft));
                    return (x, x + Width);

                case LineItemKind.OutOfFlow:
                    if (line.OutOfFlowBoxes.Find(placed => placed.Box == Box) is { } outOfFlow)
                    {
                        outOfFlow.IsRightToLeft = RightToLeft;

                        if (!outOfFlow.IsAlone)
                        {
                            outOfFlow.X = x;
                            order.Add(outOfFlow);
                        }
                    }

                    return null;

                case LineItemKind.Open:
                    return PlaceInlineBoxAt(x, line, order);

                case LineItemKind.Replaced:
                    return (x, x + Width);

                default:
                    return null;
            }
        }

        private (double Left, double Right)? PlaceInlineBoxAt(double x, CssLineBox line, List<OutOfFlowBox?> order)
        {
            double contentLeft = x + (HasLeftEdge ? LeftEdge(Box!) : 0);
            double contentRight = x + Width - (HasRightEdge ? RightEdge(Box!) : 0);
            double at = contentLeft;
            (double Left, double Right)? seen = null;

            for (int i = 0; i < Pieces!.Count; i++)
            {
                var piece = Pieces[RightToLeft ? Pieces.Count - 1 - i : i];

                if (piece.PlaceAt(at, line, order) is var (pieceLeft, pieceRight))
                {
                    seen = seen is var (seenLeft, seenRight)
                        ? (Math.Min(seenLeft, pieceLeft), Math.Max(seenRight, pieceRight))
                        : (pieceLeft, pieceRight);
                }

                at += piece.Width;
            }

            if (Box == null)
                return seen;

            if (seen == null)
            {
                if (!Starts || !Ends)
                    return null;

                // The flow leaves an empty inline box at its content's place, at the top of the line.
                Box.Location = new PointF((float)contentLeft, Box.Location.Y);

                // White space that has collapsed is text, and no inline box of its own.
                if (Box.HtmlTag == null && Box.Text.Length > 0)
                    return null;

                seen = (contentLeft, contentRight);
            }

            // White space at an end of the box is no part of what is seen of it, unless its border or
            // padding lies beyond.
            var (left, right) = seen.Value;
            double leftInset = HasLeftEdge ? LeftInset(Box) : 0;
            double rightInset = HasRightEdge ? RightInset(Box) : 0;

            if (leftInset > 0)
                left = contentLeft - leftInset;
            if (rightInset > 0)
                right = contentRight + rightInset;

            line.InlineBoxExtents![Box] = (left, right);

            return (left - (HasLeftEdge ? Margin(Box.ActualMarginLeft) : 0),
                right + (HasRightEdge ? Margin(Box.ActualMarginRight) : 0));
        }
    }

    /// <summary>
    /// Makes a <see cref="Piece"/> of a line out of what the flow noted of it: each inline box around
    /// what it holds there, those that go on from the line before among them.
    /// </summary>
    private sealed class Reader(CssLineBox line, bool rightToLeft)
    {
        private readonly List<Piece> _open =
            [new(LineItemKind.Open, null) { Pieces = [], RightToLeft = rightToLeft, WordsRightToLeft = rightToLeft }];

        public Piece Read(List<LineItem> items)
        {
            // Collapsible white space at the end of the line is removed, with nothing but empty boxes
            // after it (CSS Text 3 §4.1.3).
            int last = items.FindLastIndex(static item =>
                item.Kind is LineItemKind.Word or LineItemKind.Box or LineItemKind.Replaced
                || item is { Kind: LineItemKind.Space, Collapses: false });

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];

                switch (item.Kind)
                {
                    case LineItemKind.Open:
                        Enter(item.Box.ParentBox);
                        Open(item.Box, starts: true);
                        break;

                    case LineItemKind.Close:
                        Enter(item.Box);
                        _open[^1].Ends = true;
                        Close();
                        break;

                    case LineItemKind.Space when i > last:
                        break;

                    case LineItemKind.Word or LineItemKind.Space or LineItemKind.Replaced:
                        Enter(item.Box);
                        _open[^1].Pieces!.Add(new Piece(item.Kind, item.Box) { Word = item.Word, Width = item.Width });
                        break;

                    default:
                        Enter(item.Box.ParentBox);
                        _open[^1].Pieces!.Add(new Piece(item.Kind, item.Box) { RightToLeft = _open[^1].RightToLeft });
                        break;
                }
            }

            while (_open.Count > 1)
                Close();

            return _open[0];
        }

        /// <summary>
        /// Goes to <paramref name="box"/>, an inline box around what comes next on the line or the
        /// block: into the inline boxes it is in that opened on a line before, and out of any it is
        /// not in.
        /// </summary>
        private void Enter(CssBox? box)
        {
            if (box == null || box == line.OwnerBox)
            {
                while (_open.Count > 1)
                    Close();

                return;
            }

            if (_open[^1].Box == box)
                return;

            if (_open.Exists(piece => piece.Box == box))
            {
                while (_open[^1].Box != box)
                    Close();

                return;
            }

            Enter(box.ParentBox);
            Open(box, starts: false);
        }

        private void Open(CssBox box, bool starts)
        {
            var outer = _open[^1];
            bool order = outer.RightToLeft, words = outer.WordsRightToLeft;

            // The box a text node makes takes the unicode-bidi of its parent, but is no box of its own.
            if ((box.HtmlTag != null || box.UnicodeBidi != box.ParentBox?.UnicodeBidi) && RunsByItself(box, out bool own))
                order = words = own;
            else if (box.ParentBox is { } parent && box.IsRightToLeft() != parent.IsRightToLeft())
                words = box.IsRightToLeft();

            var piece = new Piece(LineItemKind.Open, box)
            {
                Pieces = [],
                RightToLeft = order,
                WordsRightToLeft = words,
                Starts = starts,
            };

            outer.Pieces!.Add(piece);
            _open.Add(piece);
        }

        private void Close()
        {
            var piece = _open[^1];
            _open.RemoveAt(_open.Count - 1);

            if (piece.WordsRightToLeft != piece.RightToLeft)
                SetWordsTogether(piece);
        }

        /// <summary>
        /// Sets the words of <paramref name="piece"/>, which run against what is around them, as one
        /// thing in it, with the white space between them but not that around them.
        /// </summary>
        private static void SetWordsTogether(Piece piece)
        {
            int first = piece.Pieces!.FindIndex(static part => part is { Kind: LineItemKind.Word, Word.IsImage: false });
            int last = piece.Pieces.FindLastIndex(static part => part is { Kind: LineItemKind.Word, Word.IsImage: false });

            if (first >= last)
                return;

            var words = new Piece(LineItemKind.Open, null)
            {
                Pieces = piece.Pieces.GetRange(first, last - first + 1),
                RightToLeft = piece.WordsRightToLeft,
            };

            piece.Pieces.RemoveRange(first, last - first + 1);
            piece.Pieces.Insert(first, words);
        }

        /// <summary>
        /// Whether what <paramref name="box"/> holds runs by a direction of its own, whatever is around
        /// it, and which: its <c>unicode-bidi</c> embeds, isolates or overrides (CSS Writing Modes 4
        /// §2.2), or is <c>plaintext</c>, which goes by the first letter in it that has a direction, and
        /// from left to right with none.
        /// </summary>
        private static bool RunsByItself(CssBox box, out bool rightToLeft)
        {
            rightToLeft = box.IsRightToLeft();

            switch (box.UnicodeBidi?.Trim().ToLowerInvariant())
            {
                case "embed" or "isolate" or "bidi-override" or "isolate-override":
                    return true;

                case "plaintext":
                    rightToLeft = CssLayoutEngine.FirstStrongRtl(box) ?? false;
                    return true;

                default:
                    return false;
            }
        }
    }
}
