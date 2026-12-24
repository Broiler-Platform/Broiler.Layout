using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A word stays whole where something is in it that is not displayed: lines break where the text lets them (CSS Text 3 §5.1), as
/// they do without it.
/// </summary>
/// <remarks>
/// <para>
/// The line broke there, because the white space beside a box that is not displayed did not reach the layout. So a word with a
/// <c>script</c> or a hidden note in it was on two lines in a narrow column, and a float or a table cell was too narrow for it.
/// </para>
/// <para>
/// The lines are those of Chromium 159 with the same markup in a font of the same metrics: a character is 8px wide, and a line 16px
/// tall. Each line is where it begins, from the left and the top of the block, and its text.
/// </para>
/// </remarks>
public sealed class HiddenInWordTests
{
    /// <summary>What is on no line, with nothing first, and a positioned box last, a control. It stands for each % in a content.</summary>
    private static readonly string[] Boxes =
    [
        "",
        "<i style='display:none'>x</i>",
        "<div style='display:none'>x</div>",
        "<br style='display:none'/>",
        "<wbr style='display:none'/>",
        "<i style='display:none'>x</i><i style='display:none'><b>x</b> x</i>",
        "<img style='display:none' src='8x8'/>",
        "<i style='position:absolute'></i>",
    ];

    [Theory]
    [InlineData(20, "ab%cd", "0,0 abcd")]
    [InlineData(52, "mn ab%cd op", "0,0 mn | 0,16 abcd | 0,32 op")]
    [InlineData(52, "mn ab%cd%ef op", "0,0 mn | 0,16 abcdef | 0,32 op")]
    [InlineData(52, "mn <b>ab%</b>cd op", "0,0 mn | 0,16 abcd | 0,32 op")]
    [InlineData(52, "mn ab<b>%cd</b> op", "0,0 mn | 0,16 abcd | 0,32 op")]
    [InlineData(52, "mn <b>ab</b>%<b>cd</b> op", "0,0 mn | 0,16 abcd | 0,32 op")]
    [InlineData(56, "mn <b style='padding-right:4px'>ab</b>%cd op", "0,0 mn | 0,16 ab cd | 0,32 op")]
    [InlineData(56, "mn ab<b style='padding-left:4px'>%cd</b> op", "0,0 mn | 0,16 ab cd | 0,32 op")]
    [InlineData(52, "mn <b style='white-space:nowrap'>ab</b>%cd op", "0,0 mn | 0,16 abcd | 0,32 op")]
    [InlineData(52, "<b style='white-space:pre-wrap'>mn ab%cd op</b>", "0,0 mn | 0,16 abcd | 0,32 op")]
    [InlineData(68, "mn ab%cd op", "0,0 mn abcd | 0,16 op")]
    public void The_Word_Is_Whole(int width, string content, string lines) => AssertLines(width, content, lines);

    /// <summary>Controls, which pass before and after: where the text does let the line break, it still does.</summary>
    [Theory]
    [InlineData(20, "ab %cd", "0,0 ab | 0,16 cd")]
    [InlineData(20, "ab% cd", "0,0 ab | 0,16 cd")]
    [InlineData(20, "ab % cd", "0,0 ab | 0,16 cd")]
    [InlineData(20, "ab% %cd", "0,0 ab | 0,16 cd")]
    [InlineData(20, "ab%<b> cd</b>", "0,0 ab | 0,16 cd")]
    [InlineData(20, "ab<b>%</b> <b>%cd</b>", "0,0 ab | 0,16 cd")]
    [InlineData(28, "ab-%cd", "0,0 ab- | 0,16 cd")]
    [InlineData(20, "ab%<wbr>cd", "0,0 ab | 0,16 cd")]
    [InlineData(20, "ab<wbr>%cd", "0,0 ab | 0,16 cd")]
    [InlineData(20, "ab%<br>cd", "0,0 ab | 0,16 cd")]
    [InlineData(12, "日%本", "0,0 日 | 0,16 本")]
    [InlineData(28, "ab%<i style='display:inline-block'>cd</i>", "0,0 ab | 0,16 cd")]
    [InlineData(20, "<b style='word-break:break-all'>ab%cd</b>", "0,0 ab | 0,16 cd")]
    public void The_Line_Breaks_Where_The_Text_Lets_It(int width, string content, string lines) => AssertLines(width, content, lines);

    /// <summary>A box that is as narrow as its content can be has room for the whole word. It was as wide as the longer part.</summary>
    [Theory]
    [InlineData("width:min-content", "mn abc%def op", 48)]
    [InlineData("float:left", "mn abc%def op", 48)]
    [InlineData("display:inline-block", "mn <b>abc%</b>def op", 48)]
    [InlineData("position:absolute", "mn abc%<b>def</b> op", 48)]
    [InlineData("float:left", "mn abc% %def op", 24)]
    public void A_Box_As_Wide_As_Its_Content_Has_Room_For_It(string style, string content, int width)
    {
        foreach (string box in Boxes)
        {
            var page = new LayoutTestPage("20px");
            LayoutTestPage.Style(page.Block, "position:relative");
            var shrunk = MarkupBoxes.Add(page.Block, $"<div style='{style}'>{content.Replace("%", box)}</div>");
            page.Layout();
            Assert.Equal((box, width), (box, Math.Round(shrunk.Size.Width, 1)));
        }
    }

    private static void AssertLines(int width, string content, string lines)
    {
        foreach (string box in Boxes)
        {
            var page = new LayoutTestPage(width + "px");
            var block = MarkupBoxes.Add(page.Block, $"<div>{content.Replace("%", box)}</div>");

            for (int layout = 0; layout < 2; layout++)
            {
                page.Layout();
                Assert.Equal((box, lines), (box, MarkupBoxes.Lines(block)));
            }
        }
    }
}
