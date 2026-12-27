namespace Broiler.Layout.Engine;

internal sealed class CssRectWord(CssBox owner, string text, bool hasSpaceBefore, bool hasSpaceAfter) : CssRect(owner)
{
    /// <summary>
    /// The pieces that the word is drawn in where its line is vertical (<see cref="VerticalText"/>). They stay the same
    /// when the page is laid out again, and so does what is selected of them.
    /// </summary>
    internal CssRectWord[]? VerticalPieces { get; set; }

    /// <summary>The pieces that the word was last cut into because they run different ways (<see cref="CssBox.ReplaceWordByPieces"/>).</summary>
    internal CssRectWord[]? BidiPieces { get; set; }

    private string? _drawnText;

    internal override string DrawnText => _drawnText ?? text;

    /// <summary>Sets what is drawn of the word, null for its text (<see cref="BidiParagraphs"/>).</summary>
    internal void SetDrawnText(string? drawnText)
    {
        if (drawnText == _drawnText)
            return;

        _drawnText = drawnText;
        VerticalPieces = null;
        OwnerBox.DrawsOtherText |= drawnText != null;
    }

    public override bool HasSpaceBefore => hasSpaceBefore;
    public override bool HasSpaceAfter => hasSpaceAfter;

    public override bool IsSpaces
    {
        get
        {
            foreach (var c in Text)
            {
                if (!char.IsWhiteSpace(c))
                    return false;
            }

            return true;
        }
    }

    public override bool IsLineBreak => Text == "\n";
    public override string Text => text;
    public override string ToString() => $"{Text.Replace(' ', '-').Replace("\n", "\\n")} ({Text.Length} char{(Text.Length != 1 ? "s" : string.Empty)})";
}