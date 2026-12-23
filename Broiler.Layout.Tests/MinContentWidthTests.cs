using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// The min-content width of a box is that of the widest thing in it that cannot be broken, with the margins, the border and the
/// padding around that (CSS Sizing 3 §5.1, §5.2).
/// </summary>
/// <remarks>
/// The margins were left out, so a <c>width: min-content</c> box around a block with side margins was too narrow for its text,
/// and a float with <c>width: min-content</c> had no width at all, its keyword being read as a length. Every width here is the
/// one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px wide.
/// </remarks>
public sealed class MinContentWidthTests
{
    [Theory]
    [InlineData("aa <b>bbb</b> c", 24)]
    [InlineData("aa <b style='margin-left:5px;margin-right:5px'>bb</b> cc", 26)]
    [InlineData("<p style='display:block;margin-left:10px;margin-right:10px'>aaaa bb</p>", 52)]
    [InlineData("<p style='display:block;margin-left:-10px'>aaaa bb</p>", 22)]
    [InlineData("<p style='display:block;margin-left:10px'><b style='display:block;margin-right:6px;padding-left:3px'>aaaa bb</b></p>", 51)]
    [InlineData("<p style='display:block;margin-left:10px;width:30px'>aaaa bb</p>", 40)]
    [InlineData("<p style='display:block;margin-left:10px'><i style='display:inline-block'>aaaa</i> bb</p>", 42)]
    [InlineData("aa<b style='margin-right:5px'>bb</b>cc", 53)]
    [InlineData("c aa<b style='margin-left:5px;margin-right:7px'>b bb</b>cc", 39)]
    public void It_Counts_The_Margins_Around_The_Content(string content, int width)
    {
        Assert.Equal(width, Lay($"<div style='width:min-content'>{content}</div>").Size.Width, 1);
        Assert.Equal(width, Lay($"<div style='float:left;width:min-content'>{content}</div>").Size.Width, 1);
        Assert.Equal(width, Lay($"<section style='display:block;width:0'><div style='float:left'>{content}</div></section>").Size.Width, 1);
        Assert.Equal(width, Lay($"<section style='display:block;width:0'><div style='display:inline-block'>{content}</div></section>").Size.Width, 1);
        Assert.Equal(width, Lay($"<section style='display:flex;width:0'><div>{content}</div></section>").Size.Width, 1);
    }

    /// <summary>
    /// The cells of a table's row are side by side, so its minimum is the sum of theirs, each with the margins in it: 52px and
    /// 16px. The margins around the row count once, also where they take room off.
    /// </summary>
    [Theory]
    [InlineData("10px", 78)]
    [InlineData("-30px", 38)]
    public void It_Counts_The_Margins_In_Each_Cell_Of_A_Row_And_Those_Around_The_Row_Once(string margin, int width)
    {
        var box = Lay($"<div style='float:left;width:min-content'><section style='display:block;margin-left:{margin}'>"
            + "<table style='display:table'><tr style='display:table-row'>"
            + "<td style='display:table-cell'><p style='display:block;margin-left:10px;margin-right:10px'>aaaa bb</p></td>"
            + "<td style='display:table-cell'>cc c</td></tr></table></section></div>");

        Assert.Equal(width, box.Size.Width, 1);
    }

    private static CssBox Lay(string markup)
    {
        var page = new LayoutTestPage("1024px");
        MarkupBoxes.Add(page.Block, markup);
        page.Layout();
        return MarkupBoxes.Find(page.Block.Boxes[0], "div");
    }
}
