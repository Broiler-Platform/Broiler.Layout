using System.Globalization;

namespace Broiler.Layout.Engine;

internal partial class CssBox
{
    private CssRect[]? _unwrappedWords;

    /// <summary>
    /// Whether <c>overflow-wrap</c> lets a line break after any character of the box's text, in a word that does not fit on a line
    /// (CSS Text 3 §5.5).
    /// </summary>
    internal bool BreaksWordsAnywhere => OverflowWrap is "break-word" or "anywhere" && SoftWrapTracker.Wraps(this) && !IsImage;

    internal void RestoreUnwrappedWords()
    {
        if (_unwrappedWords is null) return;
        _unturnedWords = null;
        _uncutWords = null;
        Words.Clear();
        Words.AddRange(_unwrappedWords);
        DrawWordsAsTheyAre();
        _unwrappedWords = null;
        _wordsSizeMeasured = false;
    }

    /// <summary>
    /// Breaks the word at <paramref name="index"/>, which does not fit on its line: as much of it as fits in <paramref name="room"/>
    /// stays there, but one character at least, and the rest is the next word.
    /// </summary>
    internal void BreakWord(ILayoutEnvironment environment, int index, double room)
    {
        var word = Words[index];

        if (word.Text is not { Length: > 0 } text)
            return;

        // A character goes along with the marks that combine with it. More are added as long as they fit, twice as many each time,
        // and then half as many, so that no more of a very long word is measured than about fits. The last one is never added: if
        // all of them fit, what ends after the word does not, and goes to the next line with that one.
        bool isVertical = HasVerticalLines();
        bool allFitted = true;
        int end = StringInfo.GetNextTextElementLength(text);

        for (int count = 1; count > 0; count = allFitted ? count * 2 : count / 2)
        {
            int next = end;

            for (int i = 0; i < count && next < text.Length; i++)
                next += StringInfo.GetNextTextElementLength(text, next);

            if (next < text.Length && Piece(0, next).Width <= room)
                end = next;
            else
                allFitted = false;
        }

        if (end == text.Length)
            return;

        _unwrappedWords ??= [.. Words];
        Words[index] = Piece(0, end);
        Words.Insert(index + 1, Piece(end, text.Length));

        CssRectWord Piece(int from, int to)
        {
            var piece = new CssRectWord(this, text[from..to], from == 0 && word.HasSpaceBefore, to == text.Length && word.HasSpaceAfter);
            MeasureWord(environment, piece, isVertical);
            return piece;
        }
    }

    /// <summary>
    /// How much room <paramref name="word"/> needs on a line at least: that of its first character, and if that is all of it, of what
    /// ends after the word, <paramref name="closing"/> wide.
    /// </summary>
    internal double LeastWidth(ILayoutEnvironment environment, CssRect word, double closing)
    {
        string text = word.Text ?? string.Empty;
        var first = new CssRectWord(this, StringInfo.GetNextTextElement(text), hasSpaceBefore: false, hasSpaceAfter: false);
        MeasureWord(environment, first, HasVerticalLines());
        return first.Text.Length < text.Length ? first.Width : first.Width + closing;
    }
}
