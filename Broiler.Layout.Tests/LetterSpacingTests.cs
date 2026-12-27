using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>letter-spacing</c> puts its space after each character of a text, spaces and the last one too (CSS Text 3 §8.2).
/// </summary>
/// <remarks>
/// It had no effect. All of it is on a <see cref="LayoutTestPage"/>, whose characters are 8px wide in a 16px font. Which
/// characters have the space, and at which side, is measured in Chrome.
/// </remarks>
public sealed class LetterSpacingTests
{
    [Theory]
    [InlineData("normal", "abc", 24)]
    [InlineData("0", "abc", 24)]
    [InlineData("10px", "abc", 54)]
    [InlineData("-3px", "abc", 15)]
    [InlineData(".5em", "abc", 48)]
    [InlineData("50%", "abc", 48)]
    [InlineData("calc(1em + 4px)", "abc", 84)]
    // An accent, a zero width space and a soft hyphen (all 8px wide here) have none.
    [InlineData("10px", "e\u0301", 26)]
    [InlineData("10px", "a\u200Bb", 44)]
    [InlineData("10px", "a\u00ADb", 44)]
    // Arabic letters are joined, and stay so.
    [InlineData("10px", "\u0633\u0644\u0627\u0645", 32)]
    [InlineData("10px", "\u05E9\u05DC", 36)]
    public void A_Word_Is_Wider_By_It_For_Each_Character(string spacing, string text, double expected)
    {
        var page = Page("letter-spacing:" + spacing);
        Text(page.Block, text);
        page.Layout();

        Assert.Equal(expected, Words(page).Sum(word => word.Width), 3);
    }

    /// <summary>The space between two words is a character as well, and has the word spacing besides.</summary>
    [Theory]
    [InlineData("letter-spacing:10px", 36)]
    [InlineData("letter-spacing:10px;word-spacing:7px", 43)]
    [InlineData("letter-spacing:10px;white-space:pre", 36)]
    [InlineData("letter-spacing:10px;white-space:pre-wrap;word-spacing:7px", 43)]
    public void A_Space_Has_It(string style, double expected)
    {
        var page = Page(style);
        Text(page.Block, "a b");
        page.Layout();

        Assert.Equal(expected, Words(page).Single(word => word.Text == "b").Left - page.Block.Location.X, 3);
    }

    /// <summary>An <c>em</c> is of the element that declares it.</summary>
    [Fact]
    public void An_Element_Inside_Inherits_The_Length()
    {
        var page = new LayoutTestPage("300px", scalesFont: true);
        LayoutTestPage.Style(page.Block, "font-size:16px;letter-spacing:.5em");
        var inside = Span(page.Block);
        CssUtils.SetPropertyValue(inside, "font-size", "32px");
        Text(inside, "a");
        page.Layout();

        Assert.Equal(16 + 8, Words(page).Single().Width, 3);
    }

    /// <summary>"ab cd" is 40px wide, and 90px with it, the last space of which does not count.</summary>
    [Theory]
    [InlineData("normal", 0)]
    [InlineData("10px", 16)]
    public void Lines_Break_By_It(string spacing, double expected)
    {
        var page = Page("letter-spacing:" + spacing, "45px");
        Text(page.Block, "ab cd");
        page.Layout();

        Assert.Equal(expected, Words(page).Single(word => word.Text == "cd").Top - page.Block.Location.Y, 3);
    }

    [Fact]
    public void A_Word_That_Is_Broken_Keeps_It()
    {
        var page = Page("letter-spacing:10px;overflow-wrap:anywhere", "40px");
        Text(page.Block, "abcde");
        page.Layout();

        Assert.Equal(["ab", "cd", "e"], Words(page).Select(word => word.Text));
        Assert.Equal([36, 36, 18], Words(page).Select(word => word.Width));
    }

    /// <summary>
    /// What is drawn, and how far from the left of the word. The space is at the right of each letter, also in Hebrew and in a
    /// text turned round by an override.
    /// </summary>
    [Theory]
    [InlineData("", "abc", "a0 b18 c36")]
    [InlineData("", "ab\u0633\u0644", "a0 b18")]
    [InlineData("", "\u05E9\u05DC", "\u05DC0 \u05E918")]
    [InlineData("direction:rtl;unicode-bidi:bidi-override", "ab(", ")0 b18 a36")]
    [InlineData("", "\u0633\u0644", "")]
    [InlineData("letter-spacing:0", "abc", "")]
    public void Its_Letters_Are_Drawn_One_By_One(string style, string text, string expected)
    {
        var page = Page("letter-spacing:10px;" + style);
        Text(page.Block, text);
        page.Layout();

        var drawn = FragmentTreeBuilder.Build(page.Root)!;
        Assert.Equal(expected, string.Join(" ", Inlines(drawn).SelectMany(inline => inline.Letters ?? [])
            .Select(letter => letter.Text + letter.Offset.ToString(CultureInfo.InvariantCulture))));
    }

    /// <summary>In a vertical line each letter is a piece of its own, and in one that runs upwards the space is above it.</summary>
    [Theory]
    [InlineData("vertical-rl", "a0+18@0 \u5B5718+26@1.3 b44+18@0")]
    [InlineData("sideways-lr", "a282+18@2 \u5B57264+18@2 b246+18@2")]
    public void A_Vertical_Line_Has_It_Below_Each_Letter(string mode, string expected)
    {
        var page = Page($"letter-spacing:10px;height:300px;writing-mode:{mode}");
        Text(page.Block, "a\u5B57b");
        page.Layout();

        Assert.Equal(expected, string.Join(" ", Words(page).Select(word => string.Create(CultureInfo.InvariantCulture,
            $"{word.Text}{word.Top - page.Block.Location.Y:0.#}+{word.Height:0.#}@{word.Vertical!.Value.GlyphOffset.Y:0.#}"))));
    }

    private static LayoutTestPage Page(string style, string width = "300px")
    {
        var page = new LayoutTestPage(width);
        LayoutTestPage.Style(page.Block, style);
        return page;
    }

    private static CssBox Span(CssBox parent)
    {
        var span = new CssBox(parent, new HtmlTag("span", false, null), parent.BaseUrl);
        span.InheritStyle();
        span.Display = CssConstants.Inline;
        return span;
    }

    private static void Text(CssBox parent, string text)
    {
        var box = new CssBox(parent, null, parent.BaseUrl);
        box.InheritStyle();
        box.Display = CssConstants.Inline;
        box.Text = text.AsMemory();
        box.ParseToWords();
    }

    private static IEnumerable<CssRect> Words(LayoutTestPage page) => Inside(page.Block).SelectMany(box => box.Words);

    private static IEnumerable<CssBox> Inside(CssBox box) => box.Boxes.SelectMany(child => Inside(child).Prepend(child));

    private static IEnumerable<InlineFragment> Inlines(Fragment fragment) =>
        (fragment.Lines ?? []).SelectMany(line => line.Inlines).Concat(fragment.Children.SelectMany(Inlines));
}
