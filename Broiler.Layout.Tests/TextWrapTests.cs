using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>text-wrap</c> and its two longhands: <c>balance</c> makes the lines of a block about as long as one another (CSS Text 4 §6).
/// </summary>
/// <remarks>None of them had an effect. The characters of a <see cref="LayoutTestPage"/> are 8px wide.</remarks>
public sealed class TextWrapTests
{
    // 20 characters are in a line of 160px.
    private const string Text = "aaaa bbbb cccc dddd eeee";

    [Theory]
    [InlineData("", "aaaa bbbb cccc dddd|eeee")]
    [InlineData("text-wrap:balance", "aaaa bbbb cccc|dddd eeee")]
    [InlineData("text-wrap-style:balance", "aaaa bbbb cccc|dddd eeee")]
    [InlineData("text-wrap:balance wrap", "aaaa bbbb cccc|dddd eeee")]
    [InlineData("text-wrap:pretty", "aaaa bbbb cccc dddd|eeee")]
    [InlineData("text-wrap:balance;text-wrap:wrap", "aaaa bbbb cccc dddd|eeee")]
    [InlineData("text-wrap:nowrap", "aaaa bbbb cccc dddd eeee")]
    [InlineData("text-wrap-mode:nowrap;text-wrap-mode:wrap", "aaaa bbbb cccc dddd|eeee")]
    [InlineData("white-space:nowrap;text-wrap:balance", "aaaa bbbb cccc|dddd eeee")]
    public void Lines_Break_By_It(string style, string expected) => Assert.Equal(expected, LinesOf(style, Text));

    [Theory]
    [InlineData("normal", "nowrap", "nowrap")]
    [InlineData("pre-wrap", "nowrap", "pre")]
    [InlineData("pre", "wrap", "pre-wrap")]
    [InlineData("pre-line", "wrap", "pre-line")]
    public void The_Mode_Is_A_Part_Of_White_Space(string whiteSpace, string mode, string expected)
    {
        var page = Page($"white-space:{whiteSpace};text-wrap-mode:{mode}");

        Assert.Equal(expected, page.Block.WhiteSpace);
        Assert.Equal(mode, CssUtils.GetPropertyValue(page.Block, "text-wrap-mode"));
    }

    /// <summary>Each paragraph up to a forced break by itself.</summary>
    [Fact]
    public void A_Forced_Break_Begins_Another_Paragraph() => Assert.Equal(
        "aaaa bbbb cccc|dddd eeee|aaaa bbbb cccc dddd|eeee ffff gggg hhhh",
        LinesOf("text-wrap:balance;white-space:pre-line", Text + "\naaaa bbbb cccc dddd eeee ffff gggg hhhh"));

    /// <summary>Six lines at most, as in Chrome.</summary>
    [Theory]
    [InlineData(21, "aaaa aaaa aaaa aaaa|aaaa aaaa aaaa aaaa|aaaa aaaa aaaa aaaa|aaaa aaaa aaaa aaaa|aaaa aaaa aaaa aaaa|aaaa")]
    [InlineData(25, "aaaa aaaa aaaa aaaa|aaaa aaaa aaaa aaaa|aaaa aaaa aaaa aaaa|aaaa aaaa aaaa aaaa|aaaa aaaa aaaa aaaa|aaaa aaaa aaaa aaaa|aaaa")]
    public void More_Than_Six_Lines_Stay_As_They_Are(int words, string expected) => Assert.Equal(
        expected, LinesOf("text-wrap:balance", string.Join(' ', Enumerable.Repeat("aaaa", words))));

    /// <summary>The lines are aligned in the block, and not in the width that they are broken at.</summary>
    [Fact]
    public void Lines_Are_Aligned_In_The_Whole_Block()
    {
        var page = Page("text-wrap:balance;text-align:right");
        Add(page.Block, Text);
        page.Layout();

        Assert.Equal([160, 160], page.Block.LineBoxes.Select(line => Math.Round(line.Words[^1].Right - page.Block.ClientLeft, 1)));
    }

    /// <summary>Beside a float, a line has less room, and the next one as much as there is.</summary>
    [Fact]
    public void Lines_Beside_A_Float_Are_Balanced_In_What_It_Leaves()
    {
        var page = Page("text-wrap:balance");
        LayoutTestPage.Float(page.Block, "left", 40, 16);
        Add(page.Block, Text);
        page.Layout();

        Assert.Equal("aaaa bbbb|cccc dddd eeee", Lines(page.Block));
        Assert.Equal(40, page.Block.LineBoxes[0].Words[0].Left - page.Block.ClientLeft, 3);
    }

    [Fact]
    public void It_Is_Inherited()
    {
        var page = Page("text-wrap:balance");
        var box = LayoutTestPage.Styled(page.Block, "");
        box.InheritStyle();
        box.Display = CssConstants.Block;
        Add(box, Text);
        page.Layout();

        Assert.Equal("aaaa bbbb cccc|dddd eeee", Lines(box));
    }

    private static LayoutTestPage Page(string style)
    {
        var page = new LayoutTestPage("160px");
        LayoutTestPage.Style(page.Block, style);
        return page;
    }

    private static string LinesOf(string style, string text)
    {
        var page = Page(style);
        Add(page.Block, text);
        page.Layout();
        string lines = Lines(page.Block);
        page.Layout();
        Assert.Equal(lines, Lines(page.Block));
        return lines;
    }

    private static string Lines(CssBox block) => string.Join('|', block.LineBoxes
        .Select(line => string.Join(' ', line.Words.Where(word => !word.IsLineBreak).Select(word => word.Text))).Where(line => line.Length > 0));

    private static void Add(CssBox parent, string text)
    {
        var box = new CssBox(parent, null, parent.BaseUrl);
        box.InheritStyle();
        box.Display = CssConstants.Inline;
        box.Text = text.AsMemory();
        box.ParseToWords();
    }
}
