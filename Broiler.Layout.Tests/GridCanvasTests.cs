using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A <c>&lt;canvas&gt;</c> as an item of a grid: its size follows from its natural one, and from its area where its
/// style has a percentage (CSS Grid §6.2, CSS Sizing 3 §5.2.2).
/// </summary>
/// <remarks>
/// <para>
/// It had the size it was measured with on a line of the grid, before that had columns: <c>width: 100%</c> made it as wide
/// as all of them, and as tall as that makes it. Whatever its size, it was then stretched to its row. Where it was wider
/// than its column, as a chart in most dashboards is, the whole grid could be laid out as one column.
/// </para>
/// <para>
/// The canvas is 300px wide and 200px tall in itself, and beside it is a box 90px tall. The grid is 400px wide. A box is
/// given as <c>left,top,width,height</c>, from the top left of the page, and every number is Chromium 159's.
/// </para>
/// </remarks>
public sealed class GridCanvasTests
{
    /// <summary>
    /// A percentage for its width is one of its column, also where that is as wide as what is left, for which such a canvas
    /// can be as narrow as it has to. One without is as wide as it is, and runs out of a narrower column.
    /// </summary>
    [Theory]
    [InlineData("120px 200px", "width:100%", "0,0,120,80 120,0,200,90")]
    [InlineData("120px 200px", "width:100%;height:50px", "0,0,120,50 120,0,200,90")]
    [InlineData("120px 200px", "max-width:100%", "0,0,120,80 120,0,200,90")]
    [InlineData("120px 200px", "", "0,0,300,200 120,0,200,90")]
    [InlineData("1fr 1fr", "width:100%", "0,0,200,133.3 200,0,200,90")]
    [InlineData("1fr 1fr", "max-width:100%", "0,0,200,133.3 200,0,200,90")]
    [InlineData("1fr 1fr", "", "0,0,300,200 300,0,100,90")]
    [InlineData("1fr 1fr", "min-width:80px", "0,0,300,200 200,0,200,90")]
    [InlineData("auto auto", "width:100%", "0,0,350,233.3 350,0,50,90")]
    [InlineData("auto auto", "width:60px;margin-left:10%", "23,0,60,40 230,0,170,90")]
    [InlineData("repeat(auto-fit,minmax(100px,1fr))", "width:100%", "0,0,200,133.3 200,0,200,90")]
    [InlineData("repeat(auto-fit,minmax(100px,1fr))", "width:50%", "0,0,100,66.7 200,0,200,90")]
    [InlineData("repeat(auto-fit,minmax(100px,1fr))", "width:100%;box-sizing:border-box;padding-left:20px", "0,0,200,120 200,0,200,90")]
    [InlineData("repeat(auto-fit,minmax(100px,1fr))", "width:50%;margin-left:10%", "20,0,100,66.7 200,0,200,90")]
    [InlineData("1fr 1fr 1fr 1fr", "grid-column:span 2;width:60px", "0,0,60,40 200,0,100,90")]
    public void Its_Width_Comes_From_Its_Column(string columns, string style, string expected) =>
        Assert.Equal(expected, Lay(columns, style));

    /// <summary>
    /// Its row does not stretch it, unless its <c>align-self</c> says so, and then it is as wide as its ratio makes it. The same
    /// goes for a percentage of the row, here one of 60px, or of the first of two rows, which such a canvas makes as tall as it
    /// is without. It is aligned in the row otherwise, whose other item is 90px tall.
    /// </summary>
    [Theory]
    [InlineData("120px 200px", "width:60px", "0,0,60,40 120,0,200,90")]
    [InlineData("120px 200px", "width:60px;align-self:center", "0,25,60,40 120,0,200,90")]
    [InlineData("120px 200px", "width:60px;align-self:end;justify-self:end", "60,50,60,40 120,0,200,90")]
    [InlineData("120px 200px;grid-auto-rows:60px", "align-self:stretch", "0,0,90,60 120,0,200,90")]
    [InlineData("120px 200px;grid-auto-rows:60px", "height:100%", "0,0,90,60 120,0,200,90")]
    [InlineData("120px 200px;grid-auto-rows:60px", "height:50%;width:100%", "0,0,120,30 120,0,200,90")]
    [InlineData("300px;height:250px", "height:100%", "0,0,300,200 0,200,300,90")]
    [InlineData("120px 200px;grid-auto-rows:60px", "justify-self:stretch", "0,0,120,80 120,0,200,90")]
    public void Its_Height_Is_Its_Own_In_Its_Row(string columns, string style, string expected) =>
        Assert.Equal(expected, Lay(columns, style));

    /// <summary>
    /// A vertical writing mode of its own does not turn it, though layout reads the width of a box with one as its height.
    /// </summary>
    [Theory]
    [InlineData("width:60px", "0,0,60,40 120,0,200,90")]
    [InlineData("height:50px", "0,0,75,50 120,0,200,90")]
    [InlineData("width:100%", "0,0,120,80 120,0,200,90")]
    [InlineData("max-width:100%;width:60px;height:50px", "0,0,60,50 120,0,200,90")]
    public void A_Vertical_Writing_Mode_Does_Not_Turn_It(string style, string expected) =>
        Assert.Equal(expected, Lay("120px 200px", "writing-mode:vertical-lr;" + style));

    private static string Lay(string columns, string style)
    {
        var page = new LayoutTestPage("400px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:" + columns);
        var canvas = new CssBox(grid, new HtmlTag("canvas", false, null), new Uri("file:///grid.html"))
        {
            Display = CssConstants.Block,
            IntrinsicReplacedSize = new SizeF(300, 200),
        };
        Style(canvas, style);
        var other = Styled(grid, "height:90px");
        page.Layout();
        return Boxes(canvas, other);
    }
}
