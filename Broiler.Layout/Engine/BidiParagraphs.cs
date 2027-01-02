using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;

using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// The inline content of a block as the paragraphs that the Unicode Bidirectional Algorithm (UAX #9) orders, and the order
/// it gives the lines (CSS Writing Modes 4 §2.4).
/// </summary>
/// <remarks>
/// <para>
/// The flow lays each line out in the order of its text, one that runs from right to left as its mirror image. All the words
/// of such a line were mirrored, whatever they say, and those of a left-to-right one stayed: "English line" was "line
/// English" with <c>direction: rtl</c>, "ABC 123 DEF" in a <c>&lt;bdo dir="rtl"&gt;</c> was "DEF 123 ABC" where browsers
/// have "FED 321 CBA", and two Hebrew words in an English line stood in the order of English ones.
/// </para>
/// <para>
/// Levels belong to characters, and a word can hold several: in "שלום!" from left to right, the exclamation mark is at the
/// right. Such a word is cut into pieces that each run one way (<see cref="CssBox.ReplaceWordByPieces"/>), once its line is
/// laid out.
/// </para>
/// </remarks>
internal sealed class BidiParagraphs
{
    private const char Object = '\uFFFC';

    private readonly CssBox _block;
    private readonly StringBuilder _text = new();
    private readonly List<Item> _items = [];
    private readonly List<int> _starts = [0];
    private readonly Dictionary<CssLineBox, List<int>> _lines = [];
    private readonly Dictionary<CssBox, int> _addedWords = [];
    private readonly List<CssBox> _open = [];
    private bool[] _areRightToLeft = [];
    private byte[] _levels = [];
    private int _spaceAt = -1;

    private BidiParagraphs(CssBox block) => _block = block;

    /// <summary>
    /// The paragraphs of <paramref name="block"/>, whose words are on its lines, or null where all of it runs from left to
    /// right.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <param name="isRightToLeft">
    /// Whether it runs from right to left. With <c>unicode-bidi: plaintext</c> that goes for a first paragraph that has no
    /// letters to say so, and each paragraph has its own direction.
    /// </param>
    /// <param name="isPlaintext">Whether it has that.</param>
    internal static BidiParagraphs? Of(CssBox block, bool isRightToLeft, bool isPlaintext)
    {
        // The items of a flex or grid container are not text, though they are laid out on lines.
        if (InlineFloats.IsFlexOrGridContainer(block)
            || !(isRightToLeft || isPlaintext || RunsFromRightToLeft(block)))
        {
            return null;
        }

        var paragraphs = new BidiParagraphs(block);
        paragraphs.Read(isRightToLeft, isPlaintext);
        return paragraphs;
    }

    /// <summary>Whether anything in the inline content of <paramref name="box"/> can run from right to left.</summary>
    private static bool RunsFromRightToLeft(CssBox box)
    {
        if (box.Direction == CssConstants.Rtl && !Is(box.UnicodeBidi, "normal"))
            return true;

        foreach (var word in box.Words)
        {
            if (word.Text is { } text && HoldsRightToLeft(text))
                return true;
        }

        foreach (var child in box.Boxes)
        {
            if (IsReadThrough(child) && RunsFromRightToLeft(child))
                return true;
        }

        return false;
    }

    private static bool HoldsRightToLeft(string text)
    {
        // Everything before is from left to right.
        if (!text.AsSpan().ContainsAnyInRange('\u0590', '\uFFFF'))
            return false;

        foreach (Rune character in text.EnumerateRunes())
        {
            if (BidiCharacters.ClassOf(character.Value) is BidiClass.R or BidiClass.AL or BidiClass.AN or BidiClass.RLE or BidiClass.RLO or BidiClass.RLI)
                return true;
        }

        return false;
    }

    private static bool Is(string? value, string keyword) => string.Equals(value, keyword, StringComparison.OrdinalIgnoreCase);

    private static bool IsInFlow(CssBox box) => box.Display != CssConstants.None && box.Float == CssConstants.None
        && !CssBoxHelper.IsOffTheLines(box);

    /// <summary>Whether what is in the box is on the lines of the block. An image is a word on them.</summary>
    private static bool IsReadThrough(CssBox box) => IsInFlow(box) && (box.IsImage || !CssBoxHelper.IsAtomicInlineLevel(box.Display));

    /// <summary>
    /// Whether the paragraph that <paramref name="line"/> is in runs from right to left. Null for a line with nothing on it.
    /// </summary>
    internal bool? IsRightToLeft(CssLineBox line) =>
        _lines.TryGetValue(line, out var items) ? _areRightToLeft[_items[items[0]].Paragraph] : null;

    private void Read(bool isRightToLeft, bool isPlaintext)
    {
        // What is placed whole has a rectangle on its line by now, and nothing else has.
        var placed = new Dictionary<CssBox, (ItemKind Kind, CssLineBox Line)>();
        foreach (var line in _block.LineBoxes)
        {
            _lines.Add(line, []);

            foreach (var box in line.Rectangles.Keys)
                placed[box] = (ItemKind.Box, line);
            foreach (var empty in line.EmptyInlineBoxes)
                placed[empty.Box] = (ItemKind.Empty, line);
            foreach (var box in line.OutOfFlowBoxes)
                placed[box.Box] = (ItemKind.OutOfFlow, line);
        }

        Enter(_block);
        ReadContent(_block, placed);

        foreach (var line in _block.LineBoxes)
        {
            if (_lines[line].Count == 0)
                _lines.Remove(line);
        }

        string text = _text.ToString();
        _levels = new byte[text.Length];
        _areRightToLeft = new bool[_starts.Count];
        for (int i = 0; i < _starts.Count; i++)
        {
            Range paragraph = _starts[i]..(i + 1 < _starts.Count ? _starts[i + 1] : text.Length);
            if (isPlaintext)
                isRightToLeft = BidiAlgorithm.IsRightToLeft(text.AsSpan()[paragraph]) ?? isRightToLeft;

            _areRightToLeft[i] = isRightToLeft;
            BidiAlgorithm.Resolve(text.AsSpan()[paragraph], isRightToLeft, _levels.AsSpan()[paragraph]);
        }
    }

    private void ReadContent(CssBox box, Dictionary<CssBox, (ItemKind Kind, CssLineBox Line)> placed)
    {
        for (int i = 0; i < box.Words.Count; i++)
        {
            var word = box.Words[i];
            if (word.HasSpaceBefore)
                AddSpace();

            // The break is on the line that it begins, if on any.
            if (word.IsLineBreak)
                BeginParagraph();

            string text = word.IsLineBreak ? string.Empty : word.IsImage || string.IsNullOrEmpty(word.Text) ? Object.ToString() : word.Text;
            Add(new Item(ItemKind.Word, word, box, i, _text.Length, text.Length, _starts.Count - 1, _spaceAt), word.Line);
            _text.Append(text);

            if (text.Length > 0)
                _spaceAt = -1;
            if (word.HasSpaceAfter)
                AddSpace();
        }

        if (box.Words.Count == 0 && box.Boxes.Count == 0 && box.HtmlTag == null && box.Text.Length > 0 && box.Text.Span.IsWhiteSpace())
            AddSpace();

        foreach (var child in box.Boxes)
        {
            if (placed.TryGetValue(child, out var place) && !(place.Kind == ItemKind.Box && IsReadThrough(child) && child.Boxes.Count + child.Words.Count > 0))
            {
                string text = place.Kind == ItemKind.Box ? Object.ToString() : string.Empty;
                Add(new Item(place.Kind, null, child, 0, _text.Length, text.Length, _starts.Count - 1, _spaceAt), place.Line);
                _text.Append(text);

                if (text.Length > 0)
                    _spaceAt = -1;
            }
            else if (child.IsBrElement)
            {
                BeginParagraph();
            }
            else if (IsReadThrough(child))
            {
                int controls = Enter(child);
                ReadContent(child, placed);
                Leave(child, controls);
            }
        }
    }

    private void Add(Item item, CssLineBox? line)
    {
        _items.Add(item);

        if (line != null && _lines.TryGetValue(line, out var items))
            items.Add(_items.Count - 1);
    }

    /// <summary>A space, but for one that comes after another one and collapses.</summary>
    private void AddSpace()
    {
        if (_spaceAt >= 0)
            return;

        _spaceAt = _text.Length;
        _text.Append(' ');
    }

    /// <summary>The boxes that are open go on in the next paragraph.</summary>
    private void BeginParagraph()
    {
        _starts.Add(_text.Length);
        _spaceAt = -1;

        foreach (var box in _open)
            _text.Append(ControlsOf(box).Before);
    }

    private int Enter(CssBox box)
    {
        string before = ControlsOf(box).Before;
        if (before.Length > 0)
        {
            _open.Add(box);
            _text.Append(before);
        }

        return before.Length;
    }

    private void Leave(CssBox box, int controls)
    {
        if (controls == 0)
            return;

        _open.RemoveAt(_open.Count - 1);
        _text.Append(ControlsOf(box).After);
    }

    /// <summary>The control characters that <c>unicode-bidi</c> stands for (CSS Writing Modes 4 §2.4.2).</summary>
    private (string Before, string After) ControlsOf(CssBox box)
    {
        bool isRightToLeft = box.Direction == CssConstants.Rtl;
        string forced = isRightToLeft ? "\u202E" : "\u202D";

        // The block's own direction is that of its paragraphs.
        if (box == _block)
            return Is(box.UnicodeBidi, "bidi-override") || Is(box.UnicodeBidi, "isolate-override") ? (forced, "\u202C") : ("", "");

        return box.UnicodeBidi?.Trim().ToLowerInvariant() switch
        {
            "embed" => (isRightToLeft ? "\u202B" : "\u202A", "\u202C"),
            "bidi-override" => (forced, "\u202C"),
            "isolate" => (isRightToLeft ? "\u2067" : "\u2066", "\u2069"),
            "isolate-override" => ((isRightToLeft ? "\u2067" : "\u2066") + forced, "\u202C\u2069"),
            "plaintext" => ("\u2068", "\u2069"),
            _ => ("", ""),
        };
    }

    /// <summary>
    /// Puts what is on <paramref name="line"/>, which the flow has laid out in the order of its text and alignment has moved
    /// along, in the order in which it is seen (UAX #9, L2).
    /// </summary>
    /// <param name="environment">What measures the pieces of a word.</param>
    /// <param name="line">The line.</param>
    /// <param name="edges">
    /// What the positions of the two edges of a line that runs from right to left add up to. It is laid out as its mirror
    /// image, from left to right.
    /// </param>
    /// <returns>
    /// Whether it did. It does nothing where the order of the text is that of the line, or on a line from right to left the
    /// other way round.
    /// </returns>
    internal bool Reorder(ILayoutEnvironment environment, CssLineBox line, double edges)
    {
        // Where a line is laid out twice, what is on it is in its place already (CssLineBox.AssignRectanglesToBoxes).
        if (line.IsReordered)
            return true;

        if (!_lines.TryGetValue(line, out var items) || items.FindAll(item => _items[item].Word != null).Count != line.Words.Count)
            return false;

        byte lineLevel = line.IsRightToLeft ? (byte)1 : (byte)0;
        bool isMixed = false;
        var parts = new List<Part>();

        // The white space that a line ends with runs as the line does (L1).
        int hanging = items.Count;
        while (hanging > 0 && _items[items[hanging - 1]] is var last && (last.Length == 0 || last.Word is { IsImage: false, IsSpaces: true }))
            hanging--;

        for (int i = 0; i < items.Count; i++)
        {
            var item = _items[items[i]];
            switch (item.Kind)
            {
                case ItemKind.Word when i >= hanging || item.Length == 0:
                    parts.Add(new Part(item, item.Word, item.Word!.Left, item.Word.Width, lineLevel));
                    break;

                case ItemKind.Word:
                    int count = parts.Count;
                    AddWord(environment, line, item, parts);
                    isMixed |= parts.Count > count + 1;
                    break;

                case ItemKind.Box:
                    var place = line.Rectangles[item.Box];
                    var (left, right) = MarginsOf(item.Box);
                    parts.Add(new Part(item, null, place.X - (line.IsRightToLeft ? right : left), place.Width + left + right, _levels[item.Start]));
                    break;

                case ItemKind.Empty:
                    // It goes with what comes after it.
                    parts.Add(new Part(item, null, item.Box.Location.X, 0, i >= hanging ? lineLevel : LevelAfter(item)));
                    break;
            }

            isMixed |= parts.Count > 0 && parts[^1].Level != lineLevel;
        }

        if (!isMixed)
            return false;

        Place(line, parts, lineLevel, edges);
        line.IsReordered = true;
        return true;
    }

    /// <summary>The level of the text after <paramref name="item"/>, of which there is some in the paragraph.</summary>
    private byte LevelAfter(Item item)
    {
        int at = item.Start;
        while (at < _text.Length - 1 && BidiCharacters.ClassOf(_text[at]) is BidiClass.BN or >= BidiClass.LRE)
            at++;

        return _levels[at];
    }

    private static (double Left, double Right) MarginsOf(CssBox box) => (OrNone(box.ActualMarginLeft), OrNone(box.ActualMarginRight));

    private static double OrNone(double margin) => double.IsNaN(margin) ? 0 : margin;

    /// <summary>Adds the pieces of a word that run one way, and puts them on the line in its place.</summary>
    private void AddWord(ILayoutEnvironment environment, CssLineBox line, Item item, List<Part> parts)
    {
        if (item.Word is not CssRectWord word || word.IsImage)
        {
            parts.Add(new Part(item, item.Word, item.Word!.Left, item.Word.Width, _levels[item.Start]));
            return;
        }

        var levels = _levels.AsSpan(item.Start, item.Length);
        var pieces = PiecesOf(word.Text, levels);
        if (pieces.Count == 1)
        {
            word.SetDrawnText(pieces[0].DrawnText, pieces[0].IsRightToLeft);
            parts.Add(new Part(item, word, word.Left, word.Width, levels[0]));
            return;
        }

        _addedWords.TryGetValue(item.Box, out int added);
        CssRectWord[] words = item.Box.ReplaceWordByPieces(environment, item.Index + added, pieces);
        _addedWords[item.Box] = added + words.Length - 1;

        int place = line.Words.IndexOf(word);
        if (place >= 0)
        {
            line.Words.RemoveAt(place);
            line.Words.InsertRange(place, words);
        }

        double left = word.Left;
        for (int i = 0; i < words.Length; i++)
        {
            words[i].Line = line;
            words[i].Left = left;
            words[i].Top = word.Top;
            parts.Add(new Part(item, words[i], left, words[i].Width, levels[pieces[i].Start]));
            left += words[i].Width;
        }
    }

    /// <summary>
    /// Cuts a word where its characters change direction, and gives the characters of each piece in the order they are drawn
    /// in where that is not the one of the text.
    /// </summary>
    /// <remarks>
    /// Whatever draws text has right-to-left letters in their order by itself, and joins the Arabic ones. It knows nothing of
    /// what is around the piece, nor of an override. So letters that run against their nature, and digits that it may take
    /// for such letters, are drawn one by one, and all else that runs from right to left is given to it the other way round,
    /// with the mirror images of its characters (L4).
    /// </remarks>
    internal static List<BidiPiece> PiecesOf(string text, ReadOnlySpan<byte> levels)
    {
        var pieces = new List<BidiPiece>();
        int start = 0;
        var kind = PieceKind.Letters;
        for (int at = 0; at < text.Length;)
        {
            bool isOdd = (levels[at] & 1) != 0;
            Rune.DecodeFromUtf16(text.AsSpan(at), out Rune character, out _);
            BidiClass type = BidiCharacters.ClassOf(character.Value);
            bool isRightToLeft = type is BidiClass.R or BidiClass.AL;

            // Punctuation is in its place after right-to-left letters, if it looks the same there.
            bool goesWithLetters = kind == PieceKind.Letters && at > 0 && type is not (BidiClass.L or BidiClass.EN or BidiClass.AN)
                && BidiCharacters.MirrorOf(character.Value) == character.Value;
            PieceKind next = isOdd && (isRightToLeft || goesWithLetters) ? PieceKind.Letters
                : isRightToLeft || type == BidiClass.AN ? PieceKind.Single
                : isOdd ? PieceKind.Reversed : PieceKind.Text;

            // A joiner or a mark goes with what is before it.
            bool goesOn = at > 0 && levels[at] == levels[at - 1]
                && (type is BidiClass.NSM or BidiClass.BN || (next == kind && kind != PieceKind.Single));
            if (at > 0 && !goesOn)
            {
                Add(start, at, (levels[start] & 1) != 0);
                start = at;
            }

            if (!goesOn)
                kind = next;

            at += StringInfo.GetNextTextElementLength(text, at);
        }

        Add(start, text.Length, start < text.Length && (levels[start] & 1) != 0);
        return pieces;

        void Add(int from, int to, bool runsFromRight)
        {
            string piece = text[from..to];
            string? drawn = kind == PieceKind.Reversed ? Reverse(piece) : null;
            pieces.Add(new BidiPiece(from, to, drawn == piece ? null : drawn, runsFromRight));
        }
    }

    /// <summary>
    /// Puts a text that stands by itself, and not on the line of a block, in the order that it is seen in. It is the one word of
    /// <paramref name="box"/>, as the marker beside a list item is. Where it runs both ways, its pieces take its place.
    /// </summary>
    /// <param name="box">The box, whose word has been measured.</param>
    /// <param name="isRightToLeft">Whether the text runs from right to left as a whole.</param>
    internal static void PutInOrder(CssBox box, bool isRightToLeft)
    {
        var word = (CssRectWord)box.Words[0];
        string text = word.Text;
        if (!isRightToLeft && !HoldsRightToLeft(text))
            return;

        var levels = new byte[text.Length];
        BidiAlgorithm.Resolve(text, isRightToLeft, levels);
        var pieces = PiecesOf(text, levels);
        if (pieces.Count == 1)
        {
            word.SetDrawnText(pieces[0].DrawnText, pieces[0].IsRightToLeft);
            return;
        }

        double left = word.Left;
        var words = box.ReplaceWordByPieces(box.LayoutEnvironment, 0, pieces);
        var order = new List<(int Part, double Width, byte Level)>(words.Length);
        for (int i = 0; i < words.Length; i++)
            order.Add((i, words[i].Width, levels[pieces[i].Start]));

        PutInVisualOrder(order);
        foreach (var (part, width, _) in order)
        {
            words[part].Left = left;
            left += width;
        }
    }

    private static string Reverse(string text)
    {
        var reversed = new StringBuilder(text.Length);
        for (int at = 0; at < text.Length;)
        {
            int length = StringInfo.GetNextTextElementLength(text, at);
            var element = new StringBuilder(length);
            foreach (Rune character in text.AsSpan(at, length).EnumerateRunes())
                element.Append(new Rune(BidiCharacters.MirrorOf(character.Value)));

            reversed.Insert(0, element);
            at += length;
        }

        return reversed.ToString();
    }

    /// <summary>Puts <paramref name="parts"/> on the line, from left to right in the order that they are seen in.</summary>
    /// <remarks>
    /// The left side of an inline box is left of all that is in it, and its right side right of that (CSS Writing Modes 4
    /// §2.4.5), though other text may be between. So these sides are taken out of the distances that the flow has put
    /// between the parts. What is left of those is white space.
    /// </remarks>
    private void Place(CssLineBox line, List<Part> parts, byte lineLevel, double edges)
    {
        // The inline boxes each part is in, from the inside out, and which part of each comes first and last.
        var around = new List<CssBox>[parts.Count];
        var ends = new Dictionary<CssBox, (int First, int Last)>();
        for (int i = 0; i < parts.Count; i++)
        {
            around[i] = [];
            var item = parts[i].Item;
            for (var box = item.Kind == ItemKind.Box ? item.Box.ParentBox : item.Box; box != null && box != line.OwnerBox; box = box.ParentBox)
            {
                around[i].Add(box);
                ends[box] = (ends.TryGetValue(box, out var end) ? end.First : i, i);
            }
        }

        var order = new List<(int Part, double Width, byte Level)>();
        double start = parts[0].Start - SidesOf(0, isFirst: true, isRight: line.IsRightToLeft, ends);
        double flowEnd = start;
        for (int i = 0; i < parts.Count; i++)
        {
            double partStart = parts[i].Start - SidesOf(i, isFirst: true, isRight: line.IsRightToLeft, ends);
            double gap = partStart - flowEnd;
            if (i > 0 && Math.Abs(gap) > 0.001)
            {
                var item = parts[i].Item;
                bool isSpace = item.SpaceAt >= 0 && !ReferenceEquals(parts[i - 1].Item, item);
                byte level = isSpace ? _levels[item.SpaceAt] : Math.Min(parts[i - 1].Level, parts[i].Level);
                order.Add((-1, gap, level));
            }

            order.Add((i, parts[i].Width, parts[i].Level));
            flowEnd = parts[i].Start + parts[i].Width + SidesOf(i, isFirst: false, isRight: !line.IsRightToLeft, ends);
        }

        PutInVisualOrder(order);

        // Now the first and the last part of each box are the leftmost and the rightmost.
        ends.Clear();
        for (int place = 0; place < order.Count; place++)
        {
            if (order[place].Part < 0)
                continue;

            foreach (var box in around[order[place].Part])
                ends[box] = (ends.TryGetValue(box, out var end) ? end.First : place, place);
        }

        var lefts = new double[parts.Count];
        var contentEdges = new Dictionary<CssBox, double>();
        double x = lineLevel == 0 ? start : edges - flowEnd;
        for (int place = 0; place < order.Count; place++)
        {
            var (part, width, _) = order[place];
            if (part < 0)
            {
                x += width;
                continue;
            }

            for (int i = around[part].Count - 1; i >= 0; i--)
            {
                var box = around[part][i];
                if (ends[box].First != place)
                    continue;

                x += SideOf(box, isRight: false);
                if (!line.IsRightToLeft)
                    contentEdges[box] = x;
            }

            lefts[part] = x;
            x += width;

            foreach (var box in around[part])
            {
                if (ends[box].Last != place)
                    continue;

                if (line.IsRightToLeft)
                    contentEdges[box] = x;
                x += SideOf(box, isRight: true);
            }
        }

        PlaceBoxesWithoutParts(line, parts, lefts, contentEdges, edges);

        for (int i = 0; i < parts.Count; i++)
        {
            var (item, word, _, _, _) = parts[i];
            if (word != null)
            {
                word.Left = lefts[i];
            }
            else if (item.Kind == ItemKind.Box)
            {
                CssLayoutEngine.MoveAlongLine(line, item.Box, lefts[i] + MarginsOf(item.Box).Left);
            }
        }

        // What is on this side of a box, where that is on the line.
        double SideOf(CssBox box, bool isRight)
        {
            var (hasLeft, hasRight) = line.SidesOnLine(box);
            return (isRight ? hasRight : hasLeft) || box.IsImage ? CssLineBox.SideEdges(box, isRight) : 0;
        }

        double SidesOf(int part, bool isFirst, bool isRight, Dictionary<CssBox, (int First, int Last)> ends)
        {
            double sides = 0;
            foreach (var box in around[part])
            {
                if ((isFirst ? ends[box].First : ends[box].Last) == part)
                    sides += SideOf(box, isRight);
            }

            return sides;
        }
    }

    /// <summary>
    /// Moves the empty inline boxes and those that the flow opened on the line, and the places of the boxes out of the flow.
    /// Those places are not among the text that is put in another order: in browsers they are as far from where the line
    /// starts as the flow has them, whatever is seen there.
    /// </summary>
    private static void PlaceBoxesWithoutParts(
        CssLineBox line, List<Part> parts, double[] lefts, Dictionary<CssBox, double> contentEdges, double edges)
    {
        var moved = new HashSet<CssBox>();
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].Item.Kind == ItemKind.Empty && moved.Add(parts[i].Item.Box))
                Move(parts[i].Item.Box, lefts[i]);
        }

        foreach (var opening in line.Openings)
        {
            var box = opening.Box;
            if (box.FirstHostingLineBox != line || !moved.Add(box))
                continue;

            if (contentEdges.TryGetValue(box, out double edge))
                Move(box, edge);
            else if (line.IsRightToLeft)
                Move(box, edges - box.Location.X);
        }

        if (line.IsRightToLeft)
            InlineStaticPositions.Mirror(line, edges);

        static void Move(CssBox box, double x) => box.Location = new PointF((float)x, box.Location.Y);
    }

    /// <summary>L2: from the highest level to the lowest odd one, turns round each run of that level or a higher one.</summary>
    private static void PutInVisualOrder(List<(int Part, double Width, byte Level)> order)
    {
        int highest = 0;
        foreach (var part in order)
            highest = Math.Max(highest, part.Level);

        for (int level = highest; level > 0; level--)
        {
            for (int start = 0; start < order.Count; start++)
            {
                int end = start;
                while (end < order.Count && order[end].Level >= level)
                    end++;

                if (end > start + 1)
                    order.Reverse(start, end - start);

                start = end;
            }
        }
    }

    private enum ItemKind { Word, Box, Empty, OutOfFlow }

    private enum PieceKind { Letters, Reversed, Single, Text }

    /// <summary>Something that the flow has put on a line.</summary>
    /// <param name="Kind">What it is.</param>
    /// <param name="Word">The word, if it is one.</param>
    /// <param name="Box">The box, or the one that the word is in.</param>
    /// <param name="Index">Which of the words of its box it is.</param>
    /// <param name="Start">Where its text is.</param>
    /// <param name="Length">How long that is. A box placed whole is one character, and an empty box has none.</param>
    /// <param name="Paragraph">Which paragraph it is in.</param>
    /// <param name="SpaceAt">Where the space before it is in the text, or -1 if there is none.</param>
    private sealed record Item(ItemKind Kind, CssRect? Word, CssBox Box, int Index, int Start, int Length, int Paragraph, int SpaceAt);

    /// <summary>A part of a line that runs one way: a word or a piece of one, a box placed whole with its margins, or an empty box.</summary>
    private readonly record struct Part(Item Item, CssRect? Word, double Start, double Width, byte Level);
}

/// <summary>A piece of a word that runs one way, what is drawn of it if that is not its text, and which way it runs.</summary>
internal readonly record struct BidiPiece(int Start, int End, string? DrawnText, bool IsRightToLeft = false);
