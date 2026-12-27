using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// The annotations of a <c>ruby</c> stand over or under its text, and not on the line with it (CSS Ruby 1).
/// </summary>
/// <remarks>
/// They were on the line, after the text. All of it is on a <see cref="LayoutTestPage"/> with a font of 16px, whose characters
/// are 8px wide, and annotations of 8px, whose characters are 4px wide. What goes where is as measured in Chrome.
/// </remarks>
public sealed class RubyTests
{
    /// <summary>An annotation that is less wide than its base has room around it, and one that is wider makes room for itself.</summary>
    [Theory]
    [InlineData("base", "an", "x0 base8 an20 y40")]
    // 40px over 8px. It can be 4px over the text at each side, half its font size, so the base has 32px.
    [InlineData("b", "annotation", "x0 b20 annotation4 y40")]
    public void An_Annotation_Is_Over_The_Middle_Of_Its_Base(string text, string annotation, string expected)
    {
        var page = Page();
        Text(page.Block, "x");
        Ruby(page.Block, "", (text, annotation));
        Text(page.Block, "y");
        LayOut(page);

        Assert.Equal(expected, Lefts(page));
    }

    /// <summary>It is not over a space, and so the base is as wide as the annotation there.</summary>
    [Fact]
    public void An_Annotation_Is_Not_Over_The_Edge_Of_The_Block()
    {
        var page = Page();
        Ruby(page.Block, "", ("b", "annotation"));
        LayOut(page);

        Assert.Equal("b16 annotation0", Lefts(page));
    }

    [Theory]
    [InlineData("start", "\u6F220 \u5B578 \u6F2216 \u5B5724 a0 b8")]
    [InlineData("center", "\u6F220 \u5B578 \u6F2216 \u5B5724 a10 b18")]
    [InlineData("space-between", "\u6F220 \u5B578 \u6F2216 \u5B5724 a0 b28")]
    [InlineData("space-around", "\u6F220 \u5B578 \u6F2216 \u5B5724 a5 b23")]
    public void The_Words_Of_An_Annotation_Go_By_Ruby_Align(string align, string expected)
    {
        var page = Page("ruby-align:" + align);
        Ruby(page.Block, "", ("\u6F22\u5B57\u6F22\u5B57", "a b"));
        LayOut(page);

        Assert.Equal(expected, Lefts(page));
    }

    /// <summary>Each part of a text has the annotation after it.</summary>
    [Fact]
    public void A_Ruby_Has_As_Many_Bases_As_Annotations()
    {
        var page = Page();
        Ruby(page.Block, "", ("aaaa", "1"), ("bbbb", "2"));
        LayOut(page);

        Assert.Equal("aaaa0 114 bbbb32 246", Lefts(page));
    }

    /// <summary>The em box of the annotation is right on that of the base, over it or under it.</summary>
    [Theory]
    [InlineData("over", -8)]
    [InlineData("under", 16)]
    public void An_Annotation_Is_On_The_Side_Of_Ruby_Position(string position, double expected)
    {
        var page = Page("ruby-position:" + position);
        Text(page.Block, "x");
        Ruby(page.Block, "", ("base", "an"));
        LayOut(page);

        Assert.Equal(expected, TopOf(page, "an") - TopOf(page, "base"), 0);
        Assert.Equal(TopOf(page, "x"), TopOf(page, "base"), 3);
    }

    /// <summary>A ruby in the base of another is on the inside.</summary>
    [Fact]
    public void An_Annotation_Around_A_Ruby_Is_Over_Its_Annotation()
    {
        var page = Page();
        var outer = Tagged(page.Block, "ruby", "");
        Ruby(outer, "", ("base", "in"));
        Text(Tagged(outer, "ruby-text", "font-size:8px"), "out");
        LayOut(page);

        Assert.Equal(-8, TopOf(page, "in") - TopOf(page, "base"), 0);
        Assert.Equal(-16, TopOf(page, "out") - TopOf(page, "base"), 0);
    }

    /// <summary>
    /// A line moves down only by what is not free above it. Above the first line of the page there is nothing to keep clear of, and
    /// in a formatting context of its own, all of the annotation has to be in the box.
    /// </summary>
    [Theory]
    [InlineData("", 0)]
    [InlineData("overflow:hidden", 8)]
    [InlineData("overflow:hidden;padding:5px 0", 3)]
    [InlineData("overflow:hidden;padding:10px 0", 0)]
    [InlineData("border:1px solid", 8)]
    public void The_First_Line_Makes_Room_For_What_Is_Over_It(string style, double expected)
    {
        var page = Page(style);
        Ruby(page.Block, "", ("base", "an"));
        LayOut(page);

        Assert.Equal(expected, TopOf(page, "base") - page.Block.ClientTop, 0);
    }

    /// <summary>It is as far from its base on the baseline, however much of the font is above that.</summary>
    [Theory]
    [InlineData(0.5)]
    [InlineData(0.8)]
    [InlineData(0.9)]
    public void An_Annotation_Keeps_Its_Baseline_With_Another_Ascent(double ascent)
    {
        var page = Page("overflow:hidden");
        page.Ascent = ascent;
        Ruby(page.Block, "", ("base", "an"));
        LayOut(page);

        // The em box is 0.776em above the baseline and 0.224em below it: 12.4px of the base, and 1.8px of the annotation.
        Assert.Equal(14.2, TopOf(page, "base") + 16 * ascent - (TopOf(page, "an") + 8 * ascent), 1);
    }

    /// <summary>With 24px, 4px are free under the text above, and 4px over that of the line itself.</summary>
    [Theory]
    [InlineData("16px", 24)]
    [InlineData("20px", 24)]
    [InlineData("24px", 24)]
    [InlineData("32px", 32)]
    public void A_Line_Takes_The_Free_Room_Of_The_One_Above_It(string lineHeight, double expected)
    {
        var page = Page("white-space:pre-line;line-height:" + lineHeight);
        Text(page.Block, "word\n");
        Ruby(page.Block, "", ("base", "an"));
        LayOut(page);

        Assert.Equal(expected, TopOf(page, "base") - TopOf(page, "word"), 0);
    }

    [Theory]
    [InlineData("", 24)]
    [InlineData("padding-bottom:8px", 24)]
    [InlineData("line-height:32px", 32)]
    public void The_Last_Line_Makes_Room_For_What_Is_Under_It(string style, double expected)
    {
        var page = Page("ruby-position:under;" + style);
        Ruby(page.Block, "", ("base", "an"));
        LayOut(page);

        Assert.Equal(expected, page.Block.Size.Height, 0);
    }

    /// <summary>The words of an annotation go on with its base, each to the line that has as much of the base.</summary>
    [Fact]
    public void An_Annotation_Goes_On_With_Its_Base_On_The_Next_Line()
    {
        var page = Page("", "40px");
        Ruby(page.Block, "", ("base text", "one two"));
        LayOut(page);

        Assert.True(TopOf(page, "text") > TopOf(page, "base"));
        Assert.Equal(-8, TopOf(page, "one") - TopOf(page, "base"), 0);
        Assert.Equal(-8, TopOf(page, "two") - TopOf(page, "text"), 0);
    }

    /// <summary>What cannot be divided stays on one line, and so does the base that is less wide.</summary>
    [Fact]
    public void A_Base_Does_Not_Break_Under_An_Annotation_That_Is_Wider_And_Cannot()
    {
        var page = Page("", "30px");
        Ruby(page.Block, "", ("a b", "annotation"));
        LayOut(page);

        Assert.Equal(TopOf(page, "a"), TopOf(page, "b"));
    }

    /// <summary>Where a box with a ruby in it shrinks to its content, the annotation counts by its own width and not as text.</summary>
    [Theory]
    [InlineData("base", "an", 32)]
    [InlineData("b", "annotation", 40)]
    public void A_Box_Around_It_Is_As_Wide_As_The_Wider_One(string text, string annotation, double expected)
    {
        var page = Page();
        var box = LayoutTestPage.Styled(page.Block, "float:left");
        Ruby(box, "", (text, annotation));
        LayOut(page);

        Assert.Equal(expected, box.Size.Width, 0);
    }

    /// <summary>Without a ruby around it, it is text like other text.</summary>
    [Fact]
    public void An_Annotation_Outside_A_Ruby_Is_On_The_Line()
    {
        var page = Page();
        Text(page.Block, "x");
        Text(Tagged(page.Block, "ruby-text", ""), "an");
        LayOut(page);

        Assert.Equal("x0 an8", Lefts(page));
        Assert.Equal(TopOf(page, "x"), TopOf(page, "an"));
    }

    [Fact]
    public void Another_Layout_Leaves_It_As_It_Is()
    {
        var page = Page("", "40px");
        Ruby(page.Block, "", ("base text", "one two"), ("b", "annotation"));
        LayOut(page);
        string places = Places(page);
        LayOut(page);

        Assert.Equal(places, Places(page));
    }

    // A host pairs the annotations with their bases as it builds the boxes.
    private static void LayOut(LayoutTestPage page)
    {
        FlexGridItemBlockification.Generate(page.Root);
        page.Layout();
    }

    private static LayoutTestPage Page(string style = "", string width = "300px")
    {
        var page = new LayoutTestPage(width, scalesFont: true);
        LayoutTestPage.Style(page.Block, "font-size:16px;line-height:16px;" + style);
        return page;
    }

    private static void Ruby(CssBox parent, string style, params (string Text, string Annotation)[] parts)
    {
        var ruby = Tagged(parent, "ruby", style);
        foreach (var (text, annotation) in parts)
        {
            Text(ruby, text);
            Text(Tagged(ruby, "ruby-text", "font-size:8px;line-height:normal"), annotation);
        }
    }

    private static CssBox Tagged(CssBox parent, string display, string style)
    {
        var box = new CssBox(parent, new HtmlTag("span", false, null), parent.BaseUrl);
        box.InheritStyle();
        box.Display = display;
        LayoutTestPage.Style(box, style);
        return box;
    }

    private static void Text(CssBox parent, string text)
    {
        var box = new CssBox(parent, null, parent.BaseUrl);
        box.InheritStyle();
        box.Display = CssConstants.Inline;
        box.Text = text.AsMemory();
        box.ParseToWords();
    }

    private static string Lefts(LayoutTestPage page) => string.Join(" ", Words(page).Select(word =>
        word.Text + LayoutTestPage.Rounded(word.Left - page.Block.ClientLeft)));

    private static string Places(LayoutTestPage page) => string.Join(" ", Words(page).Select(word =>
        string.Create(CultureInfo.InvariantCulture, $"{word.Text}{word.Left:0.##},{word.Top:0.##}")));

    private static double TopOf(LayoutTestPage page, string text) => Words(page).Single(word => word.Text == text).Top;

    private static IEnumerable<CssRect> Words(LayoutTestPage page) =>
        Inside(page.Block).SelectMany(box => box.Words).Where(word => !word.IsLineBreak);

    private static IEnumerable<CssBox> Inside(CssBox box) => box.Boxes.SelectMany(child => Inside(child).Prepend(child));
}
