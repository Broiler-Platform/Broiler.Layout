using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>word-spacing</c> moves the words of an element's text, and those of the elements in it without a value of their
/// own, by exactly its value (CSS Text 4 §8.1).
/// </summary>
/// <remarks>
/// <para>
/// Text did not inherit it, so it had no effect on a page. A box that did have a value counted it twice, the first time
/// with three quarters of its pixels: 10px moved a word by 17.5px.
/// </para>
/// <para>
/// All of it is on a <see cref="LayoutTestPage"/>, whose characters are 8px wide, spaces too, in a 16px font. Without
/// a word spacing, the "b" of "a b" is 16px along. The expected places are Chromium's. For other font sizes and for
/// <c>zoom</c>, see <see cref="ZoomWordSpacingTests"/>.
/// </para>
/// </remarks>
public sealed class WordSpacingTests
{
    [Theory]
    [InlineData("normal", 16)]
    [InlineData("0", 16)]
    [InlineData("10px", 26)]
    [InlineData("1em", 32)]
    [InlineData("calc(1em + 4px)", 36)]
    [InlineData("-4px", 12)]
    [InlineData("-.25em", 12)]
    [InlineData("1rem", 32)]
    [InlineData("50%", 24)]
    public void The_Words_Of_An_Elements_Text_Stand_Apart_By_It(string spacing, double expected)
    {
        var page = Page(spacing);
        Text(page.Block, "a b");
        page.Layout();

        Assert.Equal(expected, Left(page, "b"), 3);
    }

    /// <summary>The "b" was at 33.5px, 48px and 51px.</summary>
    [Theory]
    [InlineData("10px", 26)]
    [InlineData("1em", 32)]
    [InlineData("calc(1em + 4px)", 36)]
    public void A_Box_With_A_Value_Counts_It_Once(string spacing, double expected)
    {
        var page = new LayoutTestPage("300px");
        LayoutTestPage.Words(page.Block, "a b").WordSpacing = spacing;
        page.Layout();

        Assert.Equal(expected, Left(page, "b"), 3);
    }

    /// <summary>In a block with 10px, "a b" in a span that is in another.</summary>
    [Theory]
    [InlineData(null, 26)]
    [InlineData("20px", 36)]
    [InlineData("normal", 16)]
    public void An_Element_Inside_Has_It_Unless_It_Has_A_Value_Of_Its_Own(string? own, double expected)
    {
        var page = Page("10px");
        var outer = Span(page.Block);
        if (own is not null)
            outer.WordSpacing = own;
        Text(Span(outer), "a b");
        page.Layout();

        Assert.Equal(expected, Left(page, "b"), 3);
    }

    /// <summary>
    /// The space between "a" and "b" is wider wherever it is: at the end of a text, at the start of one, or in between.
    /// </summary>
    [Theory]
    [InlineData("a ", null, "b")]
    [InlineData("a", null, " b")]
    [InlineData("a", " ", "b")]
    public void The_Space_At_The_Edge_Of_An_Element_Has_It_Too(string first, string? between, string second)
    {
        var page = Page("10px");
        Text(Span(page.Block), first);
        if (between is not null)
            Text(page.Block, between);
        Text(page.Block, second);
        page.Layout();

        Assert.Equal(26, Left(page, "b"), 3);
    }

    /// <summary>"aa bb" is 40px wide, and 50px with the spacing.</summary>
    [Theory]
    [InlineData("normal", 24, 0)]
    [InlineData("10px", 0, 16)]
    public void A_Word_That_It_Moves_Past_The_End_Of_The_Line_Goes_To_The_Next(string spacing, double left, double top)
    {
        var page = Page(spacing, width: "45px");
        Text(page.Block, "aa bb");
        page.Layout();

        Assert.Equal(left, Left(page, "bb"), 3);
        Assert.Equal(top, Word(page, "bb").Top - page.Block.Location.Y, 3);
    }

    /// <summary>
    /// Each of the spaces has it that a <c>white-space</c> keeps, and a no-break space between others: there are two of
    /// them here, and three in the last text.
    /// </summary>
    [Theory]
    [InlineData("pre", "a  b", 44)]
    [InlineData("pre-wrap", "a  b", 44)]
    [InlineData("normal", "a \u00A0 b", 62)]
    public void Each_Space_That_Is_Kept_Has_It(string whiteSpace, string text, double expected)
    {
        var page = Page("10px");
        page.Block.WhiteSpace = whiteSpace;
        Text(page.Block, text);
        page.Layout();

        Assert.Equal(expected, Left(page, "b"), 3);
    }

    /// <summary>Its last space ends the line, and is gone there. The three words are 48px wide.</summary>
    [Theory]
    [InlineData("normal", 64)]
    [InlineData("10px", 84)]
    [InlineData("-4px", 56)]
    [InlineData("-10px", 44)]
    public void A_Box_As_Wide_As_Its_Text_Has_Room_For_It(string spacing, double expected)
    {
        var page = Page(spacing);
        var box = Span(page.Block, CssConstants.InlineBlock);
        Text(box, "aa bb cc ");
        page.Layout();

        Assert.Equal(expected, box.Size.Width, 3);
        Assert.Equal(16, box.Size.Height, 3);
    }

    /// <summary>
    /// Pages close the gap between inline-blocks with a negative spacing, often one larger than any space. The boxes
    /// stand against each other then, and do not overlap.
    /// </summary>
    [Theory]
    [InlineData("normal", 58)]
    [InlineData("-4px", 54)]
    [InlineData("-8px", 50)]
    [InlineData("-1em", 50)]
    public void It_Can_Close_The_Gap_Between_Inline_Blocks_But_No_More(string spacing, double expected)
    {
        var page = Page(spacing);
        var menu = Span(page.Block, CssConstants.InlineBlock);
        Item(menu);
        Text(menu, " ");
        var second = Item(menu);
        page.Layout();

        Assert.Equal(expected, second.Location.X - menu.Location.X, 3);
        Assert.Equal(expected + 50, menu.Size.Width, 3);
        Assert.Equal(menu.Location.Y, second.Location.Y, 3);

        static CssBox Item(CssBox menu)
        {
            var item = Span(menu, CssConstants.InlineBlock);
            item.Width = "50px";
            item.Height = "16px";
            return item;
        }
    }

    private static LayoutTestPage Page(string spacing, string width = "300px")
    {
        var page = new LayoutTestPage(width);
        LayoutTestPage.Style(page.Block, "word-spacing:" + spacing);
        return page;
    }

    /// <summary>An element in <paramref name="parent"/> that inherits its style.</summary>
    private static CssBox Span(CssBox parent, string display = CssConstants.Inline)
    {
        var span = new CssBox(parent, new HtmlTag("span", false, null), parent.BaseUrl);
        span.InheritStyle();
        span.Display = display;
        return span;
    }

    /// <summary>The box of a text in <paramref name="parent"/>, which inherits its style.</summary>
    private static void Text(CssBox parent, string text)
    {
        var box = new CssBox(parent, null, parent.BaseUrl);
        box.InheritStyle();
        box.Display = CssConstants.Inline;
        box.Text = text.AsMemory();
        box.ParseToWords();
    }

    private static double Left(LayoutTestPage page, string word) => Word(page, word).Left - page.Block.Location.X;

    private static CssRect Word(LayoutTestPage page, string word) =>
        Inside(page.Block).SelectMany(box => box.Words).Single(rect => rect.Text == word);

    private static IEnumerable<CssBox> Inside(CssBox box) => box.Boxes.SelectMany(child => Inside(child).Prepend(child));
}
