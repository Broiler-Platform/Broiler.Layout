using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;

using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// What the flow puts on a line that <c>text-align: justify</c> may stretch, in order, and where on the
/// line each stands: how many justification opportunities come before it (CSS Text 3 §7.3), the places
/// that each take the same share of the room the line has left.
/// </summary>
/// <remarks>
/// <para>
/// The opportunities are those of the text, not the gaps between the words the engine splits it into.
/// Each space is one, on top of the width its font and <c>word-spacing</c> give it. The edge of an element
/// inside a word is none, nor is a hyphen, nor either side of an image or an inline-block.
/// </para>
/// <para>
/// Each side of an ideograph is one too, and two side by side share the one between them, as
/// <c>text-justify: auto</c> has it in browsers. Taken for none, most lines of Chinese and Japanese text,
/// which hold no space, would not be justified at all, and the others would have all their room in the
/// spaces beside their few Latin words.
/// </para>
/// <para>
/// Those inside a word are left out: the text is not split at a no-break space, nor between two kana, and
/// a word is drawn as it is. Browsers stretch them too, so the words after one are not quite where
/// browsers have them. With its room after the word, that gap would be wider than the others on the line.
/// </para>
/// </remarks>
internal sealed class LineJustification
{
    private readonly List<Item> _items = [];

    // Whether the last thing on the line is an opportunity, which the near side of an ideograph then
    // adds nothing to. So is the start of the line, where nothing is stretched.
    private bool _afterOpportunity = true;

    /// <summary>The record for a line of <paramref name="block"/>, or null when it justifies none of its lines.</summary>
    internal static LineJustification? For(CssBox block) =>
        IsJustify(block.TextAlign) || IsJustify(block.TextAlignLast)
            || string.Equals(block.TextAlign, "justify-all", StringComparison.OrdinalIgnoreCase)
            ? new LineJustification()
            : null;

    private static bool IsJustify(string? value) =>
        string.Equals(value, CssConstants.Justify, StringComparison.OrdinalIgnoreCase);

    /// <summary>The words on the line, and the boxes placed on it whole.</summary>
    internal IReadOnlyList<Item> Items => _items;

    /// <summary>How many opportunities are on the line so far, before what the flow puts there next.</summary>
    internal int Opportunities { get; private set; }

    /// <summary>
    /// The room the flow has left on the line, once it is aligned. Like where the flow put things
    /// (<see cref="Item"/>), it is kept because a line can be aligned twice, the second time with some of
    /// what is on it moved (CssLineBox.AssignRectanglesToBoxes).
    /// </summary>
    internal double? Room { get; set; }

    /// <summary>
    /// Notes a space that takes room on the line: not one that collapses into the space before it (CSS
    /// Text 3 §4.1.1). One that <c>break-spaces</c> keeps at the start of the line is left as wide as it is.
    /// </summary>
    internal void AddSpace()
    {
        if (_items.Count > 0)
            AddOpportunities(1);
    }

    /// <summary>Notes a box placed on the line whole, with its left at <paramref name="x"/>.</summary>
    internal void Add(CssBox box, double x) => Add(new Item(null, box, x, Opportunities));

    /// <summary>Notes a word on the line: text, an image, or a space that is a word as it is preserved.</summary>
    internal void Add(CssRect word)
    {
        // The spaces a word can start and end with are no-break ones. A preserved space is nothing else.
        ReadOnlySpan<char> text = word.Text;
        int start = 0, end = text.Length;

        while (end > 0 && IsSpace(text[end - 1]))
            end--;

        while (start < end && IsSpace(text[start]))
            start++;

        // Their room goes before the word, where it starts with them, as they are not seen.
        AddOpportunities(start);

        if (!_afterOpportunity && StartsWithIdeograph(text[start..end]))
            AddOpportunities(1);

        Add(new Item(word, null, word.Left, Opportunities));

        if (EndsWithIdeograph(text[start..end]))
            AddOpportunities(1);

        AddOpportunities(text.Length - end);
    }

    private static bool StartsWithIdeograph(ReadOnlySpan<char> text) =>
        Rune.DecodeFromUtf16(text, out var first, out _) == OperationStatus.Done && IsIdeographOrSymbol(first.Value);

    private static bool EndsWithIdeograph(ReadOnlySpan<char> text) =>
        Rune.DecodeLastFromUtf16(text, out var last, out _) == OperationStatus.Done && IsIdeographOrSymbol(last.Value);

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\u00A0';

    private void Add(Item item)
    {
        _items.Add(item);
        _afterOpportunity = false;
    }

    private void AddOpportunities(int count)
    {
        if (count == 0)
            return;

        Opportunities += count;
        _afterOpportunity = true;
    }

    /// <summary>What the flow has put on the line, to take it back to (<see cref="Restore"/>).</summary>
    internal State Save() => new(_items.Count, Opportunities, _afterOpportunity);

    /// <summary>Forgets what the flow has put on the line since <paramref name="state"/>.</summary>
    internal void Restore(State state)
    {
        _items.RemoveRange(state.Items, _items.Count - state.Items);
        (_, Opportunities, _afterOpportunity) = state;
    }

    /// <summary>
    /// Moves where the flow put things on the line by <paramref name="dx"/>: the line begins beside a float
    /// that came on it after they did (<see cref="CssLineBox.FloatShift"/>).
    /// </summary>
    internal void Shift(double dx)
    {
        for (int i = 0; i < _items.Count; i++)
            _items[i] = _items[i] with { X = _items[i].X + dx };
    }

    /// <summary>
    /// Whether <paramref name="word"/> is white space that <c>white-space</c> preserves. At the end of a
    /// line it hangs (CSS Text 3 §4.1.3): the line is stretched as if it ended before it.
    /// </summary>
    internal static bool IsPreservedSpace(CssRect? word) =>
        word is { Text: [' ' or '\t', ..], OwnerBox.WhiteSpace: CssConstants.Pre or CssConstants.PreWrap };

    /// <summary>
    /// Whether <paramref name="c"/> is an ideograph, a kana, or one of the symbols, forms and pictographs
    /// browsers put with them for justification. Hangul is not: Korean text is stretched at its spaces.
    /// </summary>
    /// <remarks>
    /// As measured in Chromium 159, character by character, but for the symbols it counts below U+2E80,
    /// such as "①" and "★", and a few rare ones past U+FFFF.
    /// </remarks>
    private static bool IsIdeographOrSymbol(int c) => c >= 0x2E80 && c is
        <= 0x2FDF or (>= 0x2FF0 and <= 0x3029) or (>= 0x3031 and <= 0x3098) or (>= 0x309B and <= 0x312F)
        or (>= 0x3190 and <= 0x31EF) or (>= 0x3200 and <= 0x9FFF) or (>= 0xF900 and <= 0xFAFF)
        or (>= 0xFE30 and <= 0xFE6F) or (>= 0xFF00 and <= 0xFF0C) or (>= 0xFF0E and <= 0xFF1A) or 0xFF1D
        or (>= 0xFF1F and <= 0xFF9F) or (>= 0xFFA1 and <= 0xFFEF)
        or (>= 0x16FE0 and <= 0x18AFF) or (>= 0x1B000 and <= 0x1B2FF)
        or (>= 0x1F1E6 and <= 0x1F3FA) or (>= 0x1F400 and <= 0x1F6FF) or (>= 0x1F7E0 and <= 0x1F7F0)
        or (>= 0x1F900 and <= 0x1F9FF) or (>= 0x1FA70 and <= 0x1FAFF) or (>= 0x20000 and <= 0x2FFFF);

    /// <summary>
    /// A word, or a box placed on the line whole; its left, where the flow put it; and how many
    /// opportunities come before it.
    /// </summary>
    internal readonly record struct Item(CssRect? Word, CssBox? Box, double X, int Opportunities);

    /// <summary>What the flow has put on the line (<see cref="Save"/>).</summary>
    internal readonly record struct State(int Items, int Opportunities, bool AfterOpportunity);
}
