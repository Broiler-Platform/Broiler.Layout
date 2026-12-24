using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A button in a grid is laid out in its area, as other items are: its text wraps in its column, and its height there
/// sizes the row.
/// </summary>
/// <remarks>
/// <para>
/// It was measured on the lines of the grid first. Where its column was narrower than its text on one line, and where the
/// grid had no template for its rows, the grid gave up its columns, and all of its items were below one another.
/// </para>
/// <para>
/// The grid is 400px wide, and a word 32px. Boxes are given as <c>left,top,width,height</c>, and every number is Chromium
/// 159's.
/// </para>
/// </remarks>
public sealed class GridButtonItemTests
{
    private const string Rows = "grid-template-rows:auto auto;";

    /// <summary>
    /// Twenty words take 792px in one line, and the ten in the item beside them 392px. Both items are as tall as the
    /// taller, whether the grid has a template for its rows or not.
    /// </summary>
    [Theory]
    [InlineData("auto auto", "", "0,0,200,64 200,0,200,64")]
    [InlineData("auto auto", "width:100%", "0,0,200,64 200,0,200,64")]
    [InlineData("auto auto", "width:stretch", "0,0,200,64 200,0,200,64")]
    [InlineData("100px auto", "", "0,0,100,160 100,0,300,160")]
    [InlineData("1fr 1fr", "", "0,0,200,64 200,0,200,64")]
    [InlineData("auto 1fr", "", "0,0,368,160 368,0,32,160")]
    [InlineData("fit-content(120px) auto", "", "0,0,120,112 120,0,280,112")]
    [InlineData("minmax(0,1fr) 300px", "", "0,0,100,160 100,0,300,160")]
    public void Its_Text_Wraps_In_Its_Column(string columns, string style, string expected)
    {
        foreach (string rows in (string[])["", Rows])
            Assert.Equal((rows, expected), (rows, Lay($"{rows}grid-template-columns:{columns}", style, 20, 10)));
    }

    /// <summary>So it does in a list, the plainest of grids, with the next item below it.</summary>
    [Fact]
    public void Its_Text_Wraps_In_A_Grid_Without_Columns() =>
        Assert.Equal("0,0,400,32 0,42,400,16", Lay("row-gap:10px", "", 20, 1));

    /// <summary>
    /// So it does in a grid with vertical text, whose columns lie one below another. The items are as tall as those.
    /// </summary>
    [Theory]
    [InlineData("200px 200px", "0,0,64,200 0,200,64,200")]
    [InlineData("100px auto", "0,0,160,100 0,100,160,300")]
    public void Its_Text_Wraps_In_A_Vertical_Grid(string columns, string expected)
    {
        const string Vertical = "writing-mode:vertical-lr;";

        foreach (string rows in (string[])["", Rows])
        {
            var grid = $"{Vertical}height:400px;{rows}grid-template-columns:{columns}";
            Assert.Equal((rows, expected), (rows, Lay(grid, Vertical, 20, 10, Vertical)));
        }
    }

    /// <summary>
    /// It costs a grid neither its named areas nor as many columns as fit.
    /// </summary>
    [Fact]
    public void A_Grid_Keeps_Its_Areas_And_The_Columns_That_Fit()
    {
        var (page, grid) = Grid("grid-template-areas:\"head head\" \"side main\";grid-template-columns:100px auto");
        var main = Add(grid, "div", "grid-area:main", 20);
        var side = Add(grid, "button", "grid-area:side", 10);
        var head = Add(grid, "div", "grid-area:head", 1);
        page.Layout();

        Assert.Equal("0,0,400,16 0,16,100,80 100,16,300,80", Boxes(head, side, main));
        Assert.Equal("0,0,200,64 200,0,200,64", Lay("grid-template-columns:repeat(auto-fit,minmax(100px,1fr))", "", 20, 1));
    }

    /// <summary>
    /// One that is not stretched is as wide as its text on one line where that fits, 112px of a 200px column, and
    /// otherwise as wide as the column, or as its longest word, 32px of 20px. Where the rows have heights of their
    /// own, it was as wide as the grid, and lay over the item beside it.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:200px auto", "start", 20, "0,0,200,64")]
    [InlineData("grid-template-columns:200px auto", "center", 20, "0,0,200,64")]
    [InlineData("grid-template-columns:200px auto", "end", 20, "0,0,200,64")]
    [InlineData("grid-template-columns:200px auto;grid-template-rows:40px", "center", 20, "0,0,200,64")]
    [InlineData("grid-template-columns:200px auto;grid-template-rows:40px", "end", 20, "0,0,200,64")]
    [InlineData("grid-template-columns:200px auto", "center", 3, "44,0,112,16")]
    [InlineData("grid-template-columns:20px auto", "center", 3, "-6,0,32,48")]
    public void One_That_Is_Aligned_Is_No_Wider_Than_Its_Column(string style, string alignment, int words, string expected)
    {
        var (page, grid) = Grid(style);
        var item = Add(grid, "button", $"align-self:start;justify-self:{alignment}", words);
        Add(grid, "div", "", 1);
        page.Layout();

        Assert.Equal(expected, Boxes(item));
    }

    /// <summary>
    /// It is as wide in a column of 100px as it says, with its padding, which browsers' default style counts in. The next
    /// column begins where it does, even if the button reaches over it.
    /// </summary>
    [Theory]
    [InlineData("width:50%", "0,0,50,320 100,0,300,320")]
    [InlineData("width:150px", "0,0,150,112 100,0,300,112")]
    [InlineData("min-width:150px", "0,0,150,112 100,0,300,112")]
    [InlineData("max-width:60px", "0,0,60,320 100,0,300,320")]
    [InlineData("width:min-content", "0,0,32,320 100,0,300,320")]
    [InlineData("width:100%;padding:0 10px", "0,0,100,160 100,0,300,160")]
    [InlineData("min-width:100%;padding:0 10px", "0,0,100,160 100,0,300,160")]
    [InlineData("width:150px;padding:0 10px", "0,0,150,112 100,0,300,112")]
    [InlineData("width:150px;padding:0 10px;box-sizing:content-box", "0,0,170,112 100,0,300,112")]
    public void It_Is_As_Wide_As_It_Says(string style, string expected) =>
        Assert.Equal(expected, Lay("grid-template-columns:100px auto", style, 20, 1));

    /// <summary>
    /// It is as tall as it says, too, in a row of 60px, and in one that the item beside it makes 96px tall. Its borders
    /// are counted in as well.
    /// </summary>
    [Theory]
    [InlineData("", "0,0,100,60", "0,0,100,96")]
    [InlineData("height:50%", "0,0,100,30", "0,0,100,48")]
    [InlineData("max-height:50%", "0,0,100,30", "0,0,100,48")]
    [InlineData("height:100%;border:5px solid", "0,0,100,60", "0,0,100,96")]
    [InlineData("min-height:100%;border:5px solid", "0,0,100,60", "0,0,100,96")]
    [InlineData("height:30px;border:5px solid", "0,0,100,30", "0,0,100,30")]
    [InlineData("align-self:center", "0,22,100,16", "0,40,100,16")]
    [InlineData("align-self:end", "0,44,100,16", "0,80,100,16")]
    [InlineData("margin:auto", "34,22,32,16", "34,40,32,16")]
    public void It_Is_As_Tall_As_It_Says(string style, string inFixedRow, string inAutoRow)
    {
        Assert.Equal(inFixedRow + " 100,0,300,60", Lay("grid-template-columns:100px auto;grid-template-rows:60px", style, 1, 1));
        Assert.Equal(inAutoRow + " 100,0,300,96", Lay("grid-template-columns:100px auto", style, 1, 40));
    }

    /// <summary>
    /// CSS Grid §6.6: over a flexible column and another, its words ask for no more than the two have. Three of 120px
    /// in a grid of 100px leave them the 30px that an item in the first needs, and 70px. The second was 90px wide.
    /// </summary>
    [Fact]
    public void Over_A_Flexible_Column_Its_Words_Do_Not_Widen_It()
    {
        var (page, grid) = Grid("width:100px;grid-template-columns:auto 1fr");
        Words(Tagged(grid, "button", "grid-column:span 2"), string.Join(' ', Enumerable.Repeat(new string('a', 15), 3)));
        CssBox[] items = [Styled(grid, ""), Styled(grid, "")];
        Styled(items[0], "width:30px;height:10px");
        Styled(items[1], "width:5px;height:10px");
        page.Layout();

        Assert.Equal("0,48,30,10 30,48,70,10", Boxes(items));
    }

    /// <summary>
    /// An item that is measured on the lines of the grid still costs it its columns if they are narrower than its text, as
    /// its height is not known there, and the next item begins below it. If the grid kept its columns, a subgrid with
    /// twenty words in the first, 100px wide, would be 160px tall in a row of the 32px that they take in 400px, and
    /// the next item would stand across its text.
    /// </summary>
    [Theory]
    [InlineData("div", "display:grid;grid-template-columns:subgrid;grid-column:span 2")]
    [InlineData("button", "display:grid;grid-template-columns:subgrid;grid-column:span 2")]
    [InlineData("select", "")]
    public void Nothing_Stands_Across_An_Item_That_Is_Not_Laid_Out_In_Its_Area(string kind, string style)
    {
        var (page, grid) = Grid(Rows + "grid-template-columns:100px auto");
        bool isSubgrid = style.Contains("subgrid");
        var item = isSubgrid ? Tagged(grid, kind, style) : Add(grid, kind, style, 20);
        if (isSubgrid)
            Add(item, "div", "", 20);

        var next = Add(grid, "div", "", 1);
        page.Layout();

        Assert.Equal(0, item.Location.Y);
        Assert.Equal((0, item.Size.Height), (next.Location.X, next.Location.Y));
    }

    /// <summary>
    /// Where a button with this <paramref name="style"/> and so many <paramref name="words"/> is in a grid, and where the
    /// item after it.
    /// </summary>
    private static string Lay(string gridStyle, string style, int words, int wordsInNext, string nextStyle = "")
    {
        var (page, grid) = Grid(gridStyle);
        CssBox[] items = [Add(grid, "button", style, words), Add(grid, "div", nextStyle, wordsInNext)];
        page.Layout();
        return Boxes(items);
    }

    private static (LayoutTestPage Page, CssBox Grid) Grid(string style)
    {
        var page = new LayoutTestPage("400px");
        return (page, Styled(page.Block, "display:grid;" + style));
    }

    /// <summary>An item with so many words of four letters.</summary>
    private static CssBox Add(CssBox parent, string kind, string style, int words)
    {
        var item = Tagged(parent, kind, style);
        Words(item, string.Join(' ', Enumerable.Repeat("aaaa", words)));
        return item;
    }
}
