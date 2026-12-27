using System.Collections.Generic;
using System.Linq;

namespace Broiler.Layout.Engine;

internal partial class CssBox
{
    private CssRect[]? _uncutWords;

    /// <summary>Whether one of the words is not drawn as its text is (<see cref="CssRectWord.DrawnText"/>).</summary>
    internal bool DrawsOtherText { get; set; }

    /// <summary>
    /// Puts the pieces that run one way each in the place of the word at <paramref name="index"/>, which has been laid out
    /// (<see cref="BidiParagraphs"/>). The next layout needs the word again: lines do not break between its pieces.
    /// </summary>
    internal CssRectWord[] ReplaceWordByPieces(ILayoutEnvironment environment, int index, List<BidiPiece> pieces)
    {
        var word = (CssRectWord)Words[index];
        _uncutWords ??= [.. Words];

        // They stay the same when the page is laid out again, and so does what is selected of them.
        var words = word.BidiPieces;
        if (words == null || !words.Select(piece => piece.Text).SequenceEqual(pieces.Select(piece => word.Text[piece.Start..piece.End])))
        {
            words = pieces.ConvertAll(piece => new CssRectWord(this, word.Text[piece.Start..piece.End],
                piece.Start == 0 && word.HasSpaceBefore, piece.End == word.Text.Length && word.HasSpaceAfter)).ToArray();
            word.BidiPieces = words;
        }

        bool isVertical = HasVerticalLines();
        double rest = word.Width;
        for (int i = 0; i < words.Length; i++)
        {
            words[i].SetDrawnText(pieces[i].DrawnText, pieces[i].IsRightToLeft);
            MeasureWord(environment, words[i], isVertical);

            // Kerning can make the word a little wider or narrower than its pieces are, and the line has room for the word.
            if (i == words.Length - 1 && !isVertical)
                words[i].Width = rest;

            rest -= words[i].Width;
        }

        Words.RemoveAt(index);
        Words.InsertRange(index, words);
        return words;
    }

    private void RestoreUncutWords()
    {
        if (_uncutWords is not null)
        {
            Words.Clear();
            Words.AddRange(_uncutWords);
            _uncutWords = null;
        }

        DrawWordsAsTheyAre();
    }

    private void DrawWordsAsTheyAre()
    {
        if (!DrawsOtherText)
            return;

        foreach (CssRect word in Words)
            (word as CssRectWord)?.SetDrawnText(null);

        DrawsOtherText = false;
    }
}
