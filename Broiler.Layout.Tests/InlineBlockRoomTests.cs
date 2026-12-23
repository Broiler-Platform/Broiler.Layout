using System.Drawing;

namespace Broiler.Layout.Tests;

/// <summary>
/// An inline-block with an auto width has the whole width of its containing block to shrink to fit in,
/// whatever is on its line already, and goes to the next line where it does not fit beside that (CSS 2.1
/// §10.3.9).
/// </summary>
/// <remarks>
/// It had what was left of its line: after "wwww" in a 100px block, one holding "wwwwwww wwwwwww" was
/// squeezed to 60px beside it. Every place here is Chromium's.
/// </remarks>
public sealed class InlineBlockRoomTests
{
    private static LayoutTestPage Page(string width, string markup)
    {
        var page = new LayoutTestPage(width);
        page.Add(markup);
        page.Layout();
        return page;
    }

    [Theory]
    [InlineData("wwww <div id='x' style='display:inline-block'>wwwwwww wwwwwww</div>", 0, 16, 100)]
    [InlineData("wwww <div id='x' style='display:inline-block;margin:0 5px 0 10px;padding:0 3px'>wwwwwww wwwwwww</div>", 10, 16, 85)]
    [InlineData("wwww <div id='x' style='display:inline-block'>ww ww</div>", 40, 0, 40)]
    [InlineData("wwww <div id='x' style='display:inline-block'>www www</div>", 40, 0, 56)]
    [InlineData("wwww <div id='x' style='display:inline-block'>www wwww</div>", 0, 16, 64)]
    public void An_Inline_Block_Has_The_Whole_Line(string markup, float left, float top, float width)
    {
        var box = Page("100px", markup)["x"];

        Assert.Equal(new PointF(left, top), box.Location);
        Assert.Equal(width, box.Size.Width, 1);
    }

    /// <summary>
    /// An indent, or the start of an inline box, is nothing to break the line after: the inline-block stays
    /// beside it, and overflows the line by as much.
    /// </summary>
    [Theory]
    [InlineData("<div style='text-indent:10px'><div id='x' style='display:inline-block;text-indent:0'>wwwwwww wwwwwww</div></div>", 10)]
    [InlineData("<b style='padding-left:4px'><div id='x' style='display:inline-block'>wwwwwww wwwwwww</div></b>", 4)]
    [InlineData("<b style='padding-left:4px'><div id='x' style='display:inline-block;width:100px;height:5px'/></b>", 4)]
    public void An_Inline_Block_First_On_Its_Line_Stays_There(string markup, float left)
    {
        var box = Page("100px", markup)["x"];

        Assert.Equal(left, box.Location.X, 1);
        Assert.Equal(100, box.Size.Width, 1);
    }

    /// <summary>
    /// A box fits where its margins, or those of the inline box it ends, bring it back over the edge of the line,
    /// but not where what comes before it, with the space after that, is past the edge already.
    /// </summary>
    [Theory]
    [InlineData("<b style='margin-right:-16px'>wwwwwwwwwwww<canvas id='x' width='20' height='5'/></b>", 96)]
    [InlineData("<b style='margin-right:-15px'>wwwwwwwwwwww<canvas id='x' width='20' height='5'/></b>", 0)]
    [InlineData("<b style='margin-right:-37px'>wwwwwwwwwwwww<canvas id='x' width='20' height='5'/></b>", 0)]
    [InlineData("<b style='margin-right:-37px'>wwwwwwwwwwww <canvas id='x' width='20' height='5'/></b>", 0)]
    [InlineData("wwwwwwwwwwww<canvas id='x' width='20' height='5' style='margin-left:-50px'/>", 46)]
    [InlineData("wwwwwwwwwwwww<canvas id='x' width='20' height='5' style='margin-left:-50px'/>", -50)]
    public void A_Box_Does_Not_Fit_Behind_What_Is_Past_The_Edge(string content, float left)
    {
        var page = new LayoutTestPage("100px");
        page.Add(content);
        page.Layout();

        Assert.Equal(left, page["x"].Location.X, 1);
    }
}
