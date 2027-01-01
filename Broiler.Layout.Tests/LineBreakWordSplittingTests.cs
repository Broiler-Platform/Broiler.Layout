using System;
using System.Linq;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// Covers the character-level word splitting <see cref="CssBox.ParseToWords"/>
/// performs for <c>word-break: break-all</c> (CSS Text 3 §5.1) and
/// <c>line-break: anywhere</c> (§5.4): both introduce a soft-wrap opportunity
/// between every typographic character unit, so each character becomes its own
/// word. The splitting is pure (no font metrics), so the produced word list is
/// asserted directly.
/// </summary>
public sealed class LineBreakWordSplittingTests
{
    private static readonly Uri BaseUrl = new("file:///line-break.html");

    private static string[] SplitToWords(string text, string? lineBreak = null, string? wordBreak = null)
    {
        var box = new CssBox(null, null, BaseUrl);
        if (lineBreak != null) box.LineBreak = lineBreak;
        if (wordBreak != null) box.WordBreak = wordBreak;
        box.Text = text.AsMemory();
        box.ParseToWords();
        return box.Words.Select(w => w.Text!).ToArray();
    }

    [Fact(Timeout = 600000)]
    public void Normal_Keeps_Runs_As_Single_Words()
    {
        Assert.Equal(new[] { "XXXX" }, SplitToWords("XXXX"));
    }

    [Fact(Timeout = 600000)]
    public void LineBreak_Anywhere_Splits_Every_Character()
    {
        Assert.Equal(new[] { "X", "X", "X", "X" }, SplitToWords("XXXX", lineBreak: "anywhere"));
    }

    [Fact(Timeout = 600000)]
    public void WordBreak_BreakAll_Splits_Every_Character()
    {
        Assert.Equal(new[] { "X", "X", "X", "X" }, SplitToWords("XXXX", wordBreak: "break-all"));
    }

    [Fact(Timeout = 600000)]
    public void LineBreak_Anywhere_Splits_Beside_A_Zero_Width_Character()
    {
        // U+FEFF (WORD JOINER / ZWNBSP) has no room of its own, but is a unit like
        // any other. The parser made it of the &#xFEFF; that a page writes for it.
        Assert.Equal(new[] { "X", "X", "\uFEFF", "X", "X" },
            SplitToWords("XX\uFEFFXX", lineBreak: "anywhere"));
    }

    [Fact(Timeout = 600000)]
    public void LineBreak_Anywhere_Keeps_Surrogate_Pairs_Intact()
    {
        // U+1F600 GRINNING FACE is one typographic unit spanning two UTF-16 units.
        string emoji = char.ConvertFromUtf32(0x1F600);
        Assert.Equal(new[] { "A", emoji, "B" },
            SplitToWords("A" + emoji + "B", lineBreak: "anywhere"));
    }
}
