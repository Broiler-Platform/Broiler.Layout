using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>text-indent</c> indents the first line of an element, and not the lines that a <c>&lt;br&gt;</c> or a block in the element
/// begins (CSS Text 3 §8.1).
/// </summary>
/// <remarks>
/// <para>
/// The text before and after a <c>&lt;br&gt;</c> is in anonymous blocks, and each of them was indented: the second line of
/// "aaa", <c>&lt;br&gt;</c>, "bbb" in a block with an indent of 20px started 20px in as well.
/// </para>
/// <para>
/// The numbers are how far each word is from the left of the block's content, as measured in Chromium 159 in a font of the same
/// metrics: a character is 8px wide, and a line 16px tall.
/// </para>
/// </remarks>
public sealed class TextIndentFirstLineTests
{
    [Theory]
    [InlineData("aaa<br>bbb", "aaa 20, bbb 0")]
    [InlineData("<br>bbb<br>ccc", "bbb 0, ccc 0")]
    [InlineData("<i style='float:left;width:10px;height:10px'></i>aaa<br>bbb", "aaa 30, bbb 0")]
    [InlineData("<i style='position:absolute'></i>aaa<br>bbb", "aaa 20, bbb 0")]
    [InlineData("aaa<br><b style='display:inline-block;text-indent:0'>bbb</b>", "aaa 20, bbb 0")]
    [InlineData("aaa<br><b style='display:inline-block;text-indent:0;width:100%'>bbb</b>", "aaa 20, bbb 0")]
    [InlineData("aaa<br>bbbbbbbbbbbbbb ccccccccccccc", "aaa 20, bbbbbbbbbbbbbb 0, ccccccccccccc 0")]
    public void A_Line_After_A_Line_Break_Is_Not_Indented(string markup, string expected) => AssertLefts(expected, markup);

    /// <summary>Nor is one after a block, even an empty one. The block's own first line is.</summary>
    [Theory]
    [InlineData("<div>aaa</div>bbb", "aaa 20, bbb 0")]
    [InlineData("<div></div>bbb", "bbb 0")]
    [InlineData("aaa<div>bbb</div>ccc<div>ddd<br>eee</div>", "aaa 20, bbb 20, ccc 0, ddd 20, eee 0")]
    public void Nor_Is_A_Line_After_A_Block(string markup, string expected) => AssertLefts(expected, markup);

    /// <summary>
    /// Browsers have the content of a fieldset or a <c>&lt;details&gt;</c> in a box of its own, after the legend or the first
    /// summary. It has a first line, too, which was not indented. The last two are controls: after a second summary or another block,
    /// there is none.
    /// </summary>
    [Theory]
    [InlineData("<fieldset style='display:block'><legend style='display:block'>aaa</legend>bbb<br>ccc</fieldset>", "aaa 20, bbb 20, ccc 0")]
    [InlineData("<details style='display:block'><summary style='display:block'>aaa</summary>bbb<br>ccc</details>", "aaa 20, bbb 20, ccc 0")]
    [InlineData("<details style='display:block'><summary style='display:block'>aaa</summary><summary style='display:block'>bbb</summary>ccc</details>", "aaa 20, bbb 20, ccc 0")]
    [InlineData("<fieldset style='display:block'><div>aaa</div>bbb</fieldset>", "aaa 20, bbb 0")]
    public void The_Content_After_A_Legend_Or_A_Summary_Has_A_First_Line(string markup, string expected) => AssertLefts(expected, markup);

    /// <summary>
    /// Broiler.HTML breaks an inline element around a block in it. What is before the block and what is after it are in an anonymous
    /// block each, and in one more together where the element has other blocks beside it. The first of them is the first there, and
    /// was indented, whatever is before the element.
    /// </summary>
    [Theory]
    [InlineData("<div>zzz</div>", "zzz 20, aaa 0, bbb 20, ccc 0")]
    [InlineData("zzz<br>", "zzz 20, aaa 0, bbb 20, ccc 0")]
    [InlineData("", "aaa 20, bbb 20, ccc 0")] // Control.
    public void A_Broken_Element_Goes_On_With_What_Is_Before_It(string before, string expected) =>
        AssertBroken(expected, before, "aaa", "<div>bbb</div>", "ccc");

    /// <summary>
    /// An empty block in an inline element collapses away, and a positioned image is out of the flow, though the element is broken
    /// around it, too. The text after them is on the first line, and was not indented. The others are controls.
    /// </summary>
    [Theory]
    [InlineData("", "<div></div>", "ccc 20")]
    [InlineData("", "<img src='10x10' style='position:absolute'/>", "ccc 20")]
    [InlineData("aaa", "<div></div>", "aaa 20, ccc 0")]
    [InlineData("", "<div style='height:10px'></div>", "ccc 0")]
    [InlineData("", "<div style='display:flow-root'></div>", "ccc 0")]
    public void What_Collapses_Away_In_An_Element_Leaves_It_The_First_Line(string text, string broken, string expected) =>
        AssertBroken(expected, "", text, broken, "ccc");

    /// <summary>An image that is alone on its line is where a word would be.</summary>
    [Theory]
    [InlineData("aaa<br><img src='32x16'/>", 0)]
    [InlineData("<div>aaa</div><img src='32x16'/>", 0)]
    [InlineData("<img src='32x16'/><br>aaa", 20)]
    public void Nor_Is_An_Image_After_A_Line_Break(string markup, double expected)
    {
        var block = Layout(markup);
        var image = MarkupBoxes.WordsIn(block).Single(word => word.IsImage);

        Assert.Equal(expected, image.Left - block.ClientLeft, 0.01);
    }

    /// <summary>
    /// A float that begins such a line has nothing before it, so it stays on the line however wide it is, and the text goes below
    /// it. The left padding of a link does come before it, and the float goes below the line then.
    /// </summary>
    [Theory]
    [InlineData("<a><i style='float:left;width:170px;height:10px'></i>bbb</a>", "0,16", "0,26")]
    [InlineData("<a style='padding-left:20px'><i style='float:left;width:170px;height:10px'></i>bbb</a>", "0,32", "20,16")]
    public void Nothing_Is_Before_A_Float_That_Begins_Such_A_Line(string line, string expectedFloat, string expectedText)
    {
        var block = Layout($"aaa<br>{line}");
        var text = MarkupBoxes.WordsIn(block).Single(word => word.Text == "bbb");

        Assert.Equal(expectedFloat, Place(block, MarkupBoxes.Find(block, "i").Location));
        Assert.Equal(expectedText, Place(block, new PointF((float)text.Left, (float)text.Top)));
    }

    /// <summary>Controls, which pass before and after: the first line, and the others of the same block.</summary>
    [Theory]
    [InlineData("aaa bbb", "aaa 20, bbb 52")]
    [InlineData("aaaaaaaaaaaa bbbbbbbbbbbb", "aaaaaaaaaaaa 20, bbbbbbbbbbbb 0")]
    [InlineData("<div style='display:none'>x</div>aaa", "aaa 20")]
    [InlineData("<div>aaa</div><div>bbb</div>", "aaa 20, bbb 20")]
    [InlineData("<div style='display:inline-block'>aaa<br>bbb</div>", "aaa 40, bbb 20")]
    public void Control_The_First_Line_Is_Indented(string markup, string expected) => AssertLefts(expected, markup);

    /// <summary>
    /// Controls, which pass before and after: what is loose in a flex or grid container is an item with a first line of its own,
    /// and generated content is a box like an element's.
    /// </summary>
    [Theory]
    [InlineData("flex")]
    [InlineData("grid")]
    public void Control_An_Anonymous_Item_And_Generated_Content_Have_A_First_Line(string container)
    {
        AssertLefts("aaa 20, bbb 20, ccc 20", "aaa<div>bbb</div>ccc", $"display:{container};flex-direction:column");

        var page = new LayoutTestPage("600px");
        var block = MarkupBoxes.Add(page.Block, "<div style='text-indent:20px'><div>aaa</div></div>");
        var after = CssBoxHelper.CreateBlock(block, new Uri("file:///text-indent.html"));
        after.Content = "'bbb'";
        LayoutTestPage.Words(after, "bbb");
        page.Layout();

        Assert.Equal("aaa 20, bbb 20", Lefts(block));
    }

    /// <summary>
    /// Asserts where the words are in the boxes that Broiler.HTML makes of <paramref name="before"/> and, after it, an inline
    /// element with <paramref name="text"/>, <paramref name="broken"/> and <paramref name="after"/> in it, which it breaks around
    /// the second.
    /// </summary>
    private static void AssertBroken(string expected, string before, string text, string broken, string after)
    {
        var url = new Uri("file:///text-indent.html");
        var page = new LayoutTestPage("600px");
        var block = MarkupBoxes.Add(page.Block, $"<div style='width:160px;text-indent:20px'>{before}</div>");
        var parts = before.Length == 0 ? block : CssBoxHelper.CreateBlock(block, url);

        MarkupBoxes.Add(CssBoxHelper.CreateBlock(parts, url), $"<b>{text}</b>");
        var part = CssBoxHelper.CreateBlock(parts, url, new HtmlTag("b", false, null));
        part.IsBlockifiedInlineSplit = true;
        MarkupBoxes.Add(part, broken);
        MarkupBoxes.Add(CssBoxHelper.CreateBlock(parts, url), $"<b>{after}</b>");
        page.Layout();

        Assert.Equal(expected, Lefts(block));
    }

    private static void AssertLefts(string expected, string markup, string style = "display:block") =>
        Assert.Equal(expected, Lefts(Layout(markup, style)));

    private static CssBox Layout(string markup, string style = "display:block")
    {
        var page = new LayoutTestPage("600px");
        var block = MarkupBoxes.Add(page.Block, $"<div style='width:160px;text-indent:20px;{style}'>{markup}</div>");
        page.Layout();
        return block;
    }

    private static string Place(CssBox block, PointF point) =>
        $"{LayoutTestPage.Rounded(point.X - block.ClientLeft)},{LayoutTestPage.Rounded(point.Y - block.ClientTop)}";

    private static string Lefts(CssBox block) => string.Join(", ", MarkupBoxes.WordsIn(block)
        .Where(word => word.Text != "x" && !word.IsSpaces && !word.IsLineBreak)
        .Select(word => $"{word.Text} {LayoutTestPage.Rounded(word.Left - block.ClientLeft)}"));
}
