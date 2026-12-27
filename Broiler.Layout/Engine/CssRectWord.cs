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

    /// <summary>
    /// The space between those characters of the word that <c>ruby-align</c> moves apart (<see cref="RubyColumn"/>). It is a part
    /// of the width.
    /// </summary>
    internal double Spread { get; private set; }

    /// <summary>How much of the width that is.</summary>
    internal double SpreadWidth { get; private set; }

    internal void SetSpread(double spread, int gaps)
    {
        Width += spread * gaps - SpreadWidth;
        (Spread, SpreadWidth) = (gaps > 0 ? spread : 0, spread * gaps);
    }

    private string? _drawnText;

    internal override string DrawnText => _drawnText ?? text;

    /// <summary>
    /// Whether what is drawn starts with its last letter, as right-to-left letters do. It is known only of a word with a
    /// <c>letter-spacing</c>: another one is drawn as a whole.
    /// </summary>
    internal bool StartsAtRight { get; private set; }

    /// <summary>Sets what is drawn of the word, null for its text, and which way it runs (<see cref="BidiParagraphs"/>).</summary>
    internal void SetDrawnText(string? drawnText, bool isRightToLeft = false)
    {
        bool startsAtRight = isRightToLeft && drawnText == null && OwnerBox.ActualLetterSpacing != 0;
        if (drawnText == _drawnText && startsAtRight == StartsAtRight)
            return;

        _drawnText = drawnText;
        StartsAtRight = startsAtRight;
        VerticalPieces = null;
        OwnerBox.DrawsOtherText |= drawnText != null || startsAtRight;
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