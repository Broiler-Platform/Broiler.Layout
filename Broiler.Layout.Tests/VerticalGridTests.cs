using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Grids with vertical text: the rows stand side by side, each as wide as the lines in it, and the columns run
/// down the page.
/// </summary>
/// <remarks>
/// <para>
/// A grid with vertical text is laid out on its side, with what is in it, and turned after. It states the size
/// of an item for the pass that lays it out, and there the width it stated was read as the item's height. The
/// rows were sized from that, or from the 0px that the item's height had been read as before, and were 0px wide.
/// Where a column was narrower than the text in it, the whole grid was laid out as one column.
/// </para>
/// <para>
/// The boxes are those of the markup, in its order, each as <c>left,top,width,height</c> from the top left of the
/// page, where the grid is. Every number is Chromium 159's, in a font whose characters are 8px wide and whose lines
/// are 16px. Each page is laid out twice, and comes out the same.
/// </para>
/// </remarks>
public sealed class VerticalGridTests
{
    private const string Aa = "<div>aa</div>";
    private const string Bb = "<div>bb</div>";
    private const string TwoWords = "<div>bbbb cccc</div>";
    private const string ThreeLetters = "<div>a b c</div>";

    /// <summary>
    /// A row is as wide as its lines, and the rows share what the width of the grid leaves, unless
    /// <c>align-content</c> says otherwise. Those of <c>vertical-rl</c> begin at the right.
    /// </summary>
    [Theory]
    [InlineData("height:50px", Aa + Bb, "0,0,32,50 0,0,16,50 16,0,16,50")]
    [InlineData("width:90px;height:50px;align-content:start", Aa + Bb, "0,0,90,50 0,0,16,50 16,0,16,50")]
    [InlineData("width:90px;height:50px", Aa + TwoWords, "0,0,90,50 0,0,37,50 37,0,53,50")]
    [InlineData("width:90px;height:50px", Aa + Bb, "0,0,90,50 0,0,45,50 45,0,45,50")]
    [InlineData("", Aa + TwoWords, "0,0,32,72 0,0,16,72 16,0,16,72")]
    [InlineData("height:50px", TwoWords + ThreeLetters, "0,0,48,50 0,0,32,50 32,0,16,50")]
    [InlineData("width:90px;height:50px;grid-template-rows:30px auto", Aa + TwoWords, "0,0,90,50 0,0,30,50 30,0,60,50")]
    [InlineData("height:50px;padding:1px 2px 3px 4px", Aa + TwoWords, "0,0,54,54 4,1,16,50 20,1,32,50")]
    [InlineData("writing-mode:vertical-rl;height:50px", TwoWords + ThreeLetters, "0,0,48,50 16,0,32,50 0,0,16,50")]
    [InlineData("writing-mode:vertical-rl;width:90px;height:50px;align-content:end;row-gap:4px", Aa + TwoWords,
        "0,0,90,50 36,0,16,50 0,0,32,50")]
    public void Rows_Are_As_Wide_As_Their_Lines(string grid, string items, string expected) =>
        Assert.Equal(expected, Lay(Grid(grid, items)));

    /// <summary>
    /// The columns share the height of the grid, and without one it is as tall as they are together. Text wraps in
    /// its column, and as many columns are repeated as fit in the height, or in its limit.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:1fr 1fr", Aa + TwoWords, "0,0,16,144 0,0,16,72 0,72,16,72")]
    [InlineData("grid-template-columns:auto auto;column-gap:5px", Aa + TwoWords, "0,0,16,93 0,0,16,16 0,21,16,72")]
    [InlineData("height:80px;width:90px;grid-template-columns:30px 1fr", Aa + TwoWords + ThreeLetters,
        "0,0,90,80 0,0,45,30 0,30,45,50 45,0,45,30")]
    [InlineData("height:60px;grid-auto-flow:column", Aa + TwoWords, "0,0,32,60 0,0,32,16 0,16,32,44")]
    [InlineData("height:100px;grid-template-columns:repeat(auto-fill,30px);column-gap:5px", Aa + Aa + Aa + Aa,
        "0,0,32,100 0,0,16,30 0,35,16,30 0,70,16,30 16,0,16,30")]
    [InlineData("max-height:100px;grid-template-columns:repeat(auto-fill,30px)", Aa + Aa + Aa + Aa,
        "0,0,32,90 0,0,16,30 0,30,16,30 0,60,16,30 16,0,16,30")]
    public void Columns_Run_Down_The_Page(string grid, string items, string expected) =>
        Assert.Equal(expected, Lay(Grid(grid, items)));

    /// <summary>
    /// The <c>width</c> of an item is its size across the page, and its <c>inline-size</c> the one down it. A percentage
    /// is one of its area.
    /// </summary>
    [Theory]
    [InlineData("width:90px;height:50px", "<div style=\"width:20px;height:30px\">aa</div><div style=\"inline-size:50%\">bbbb cccc</div>",
        "0,0,90,50 0,0,20,30 39,0,51,25")]
    [InlineData("width:90px;height:50px", "<div style=\"justify-self:end\">aa</div><div style=\"align-self:start\">bbbb cccc</div>",
        "0,0,90,50 0,34,37,16 37,0,32,50")]
    [InlineData("height:50px;grid-template-columns:1fr 1fr", "<div style=\"inline-size:100%\">x</div><div style=\"height:50%\">aa</div>",
        "0,0,16,50 0,0,16,25 0,25,16,12.5")]
    public void Items_Have_Sizes_Of_Their_Own(string grid, string items, string expected) =>
        Assert.Equal(expected, Lay(Grid(grid, items)));

    /// <summary>
    /// Layout reads the limits of a size, and an <c>aspect-ratio</c>, as they are on the page, also where it has the box
    /// on its side. A <c>max-width</c> does not hold the height of an item with that, nor is the ratio taken the wrong
    /// way round.
    /// </summary>
    [Theory]
    [InlineData("height:50px", "<div style=\"max-width:20px\">aa</div><div>bbbb cccc</div>", "0,0,48,50 0,0,16,50 16,0,32,50")]
    [InlineData("", "<div style=\"aspect-ratio:2 / 1;width:20px\">aa</div>", "0,0,20,16 0,0,20,16")]
    public void Limits_Do_Not_Hold_The_Other_Size(string grid, string items, string expected) =>
        Assert.Equal(expected, Lay(Grid(grid, items)));

    /// <summary>
    /// What is in an item is laid out in the size its area gives it: a flex container, another grid, and boxes with
    /// percentages.
    /// </summary>
    [Theory]
    [InlineData("width:90px;height:50px",
        "<div style=\"display:flex\"><div>aa</div><div>b</div></div><div style=\"display:grid\"><div>bbbb cccc</div></div>",
        "0,0,90,50 0,0,37,50 0,0,37,16 0,16,37,8 37,0,53,50 37,0,53,50")]
    [InlineData("width:90px;height:50px", "<div><div style=\"width:50%\">aa</div><div style=\"height:50%\">b</div></div>",
        "0,0,90,50 0,0,90,50 0,0,45,50 45,0,16,25")]
    public void Items_Lay_Out_What_They_Hold_In_Their_Areas(string grid, string items, string expected) =>
        Assert.Equal(expected, Lay(Grid(grid, items)));

    /// <summary>
    /// A flex column with vertical text does not stack its items again once it has stretched them, and what comes after
    /// a grid in it stands beside the grid. It would be drawn over it, were the grid to leave its size to that.
    /// </summary>
    [Fact]
    public void A_Box_After_A_Grid_In_A_Flex_Column_Is_Beside_It() =>
        Assert.Equal("0,0,92,40 0,0,76,40 0,0,16,40 16,0,60,40 76,0,16,40", Lay(
            "<div style=\"writing-mode:vertical-lr;display:flex;flex-direction:column\">"
            + "<div style=\"display:grid\"><div>x</div><div style=\"width:60px\">x</div></div><div>a b c</div></div>"));

    /// <summary>
    /// An absolutely positioned child is placed in the grid as wide as its rows make it, or between the lines it names
    /// (CSS Grid §9), and without an inset where the first item is, not after the last.
    /// </summary>
    [Theory]
    [InlineData("height:50px", Aa + TwoWords, "right:0;width:50%;height:10px", "24,0,24,10")]
    [InlineData("height:50px", Aa + TwoWords, "left:0;right:0;top:0;bottom:0", "0,0,48,50")]
    [InlineData("height:50px", Aa + TwoWords, "width:10px;height:10px", "0,0,10,10")]
    [InlineData("height:50px;grid-template-columns:20px 30px", Aa + TwoWords, "grid-column:2;left:0;right:0;top:0;bottom:0",
        "0,20,32,30")]
    [InlineData("writing-mode:vertical-rl;height:50px;grid-template-rows:20px 40px", Aa + Bb,
        "grid-row:1 / 2;left:0;right:0;top:0;bottom:0", "40,0,20,50")]
    public void Positioned_Children_Go_By_The_Grid(string grid, string items, string child, string expected) =>
        Assert.Equal(expected, Lay(
            Grid("position:relative;" + grid, items + $"<div style=\"position:absolute;{child}\"></div>")).Split(' ')[^1]);

    private static string Grid(string style, string items) =>
        $"<div style=\"writing-mode:vertical-lr;display:grid;{style}\">{items}</div>";

    /// <summary>Where the boxes of <paramref name="markup"/> are, alone on a page that is 800px wide and laid out twice.</summary>
    private static string Lay(string markup)
    {
        var page = new LayoutTestPage("800px");
        MarkupBoxes.Add(page.Block, markup);
        page.Layout();
        string once = Boxes([.. Elements(page.Block)]);
        page.Layout();

        Assert.Equal(once, Boxes([.. Elements(page.Block)]));
        return once;
    }

    private static IEnumerable<CssBox> Elements(CssBox box) => box.Boxes.SelectMany(child =>
        child.HtmlTag is null ? Elements(child) : Elements(child).Prepend(child));
}
