using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A table or a button with a long text is laid out again as wide as its column in a grid, where the text wraps, and
/// its height there sizes the row.
/// </summary>
/// <remarks>
/// <para>
/// The grid measures both on its lines first. If the column was narrower than the text on one line, and the row as
/// tall as its content, the grid gave up its columns for that, and all of its items were below one another. Now it
/// does so only for items that are not laid out again.
/// </para>
/// <para>
/// Each test is for both, if it does not say otherwise: a table of one cell, and a button. The grid is 400px wide.
/// Boxes are given as <c>left,top,width,height</c>, and every number is Chromium 159's.
/// </para>
/// </remarks>
public sealed class GridTableItemTests
{
    private const string Rows = "grid-template-rows:auto auto;";

    /// <summary>
    /// Twenty words take 792px in one line, and the ten in the item beside them 392px. Both items are as tall as the
    /// taller. Each of these grids had one column.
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
        ForBoth(kind =>
        {
            var (page, grid) = Grid(Rows + "grid-template-columns:" + columns);
            var item = Add(grid, kind, style, 20);
            var other = Add(grid, "div", "", 10);
            page.Layout();

            Assert.Equal((kind, expected), (kind, Boxes(item, other)));
        });
    }

    /// <summary>
    /// So it does in a grid with named areas, and in one with as many columns as fit, which need no rows of their
    /// own for it.
    /// </summary>
    [Fact]
    public void It_Costs_A_Grid_Neither_Its_Areas_Nor_The_Columns_That_Fit()
    {
        ForBoth(kind =>
        {
            var (page, grid) = Grid("grid-template-areas:\"head head\" \"side main\";grid-template-columns:100px auto");
            var main = Add(grid, "div", "grid-area:main", 20);
            var side = Add(grid, kind, "grid-area:side", 10);
            var head = Add(grid, "div", "grid-area:head", 1);
            page.Layout();

            Assert.Equal((kind, "0,0,400,16 0,16,100,80 100,16,300,80"), (kind, Boxes(head, side, main)));

            (page, grid) = Grid("grid-template-columns:repeat(auto-fit,minmax(100px,1fr))");
            var item = Add(grid, kind, "", 20);
            var other = Add(grid, "div", "", 1);
            page.Layout();

            Assert.Equal((kind, "0,0,200,64 200,0,200,64"), (kind, Boxes(item, other)));
        });
    }

    /// <summary>
    /// One that is not stretched is as wide as its text on one line where that fits, 112px of a 200px column, and
    /// otherwise as wide as the column, or as its longest word, 32px of 20px. Where the rows have heights of their
    /// own, it was as wide as the grid, and lay over the item beside it.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:200px auto;" + Rows, "start", 20, 0, 200)]
    [InlineData("grid-template-columns:200px auto;" + Rows, "center", 20, 0, 200)]
    [InlineData("grid-template-columns:200px auto;" + Rows, "end", 20, 0, 200)]
    [InlineData("grid-template-columns:200px auto;grid-template-rows:40px", "center", 20, 0, 200)]
    [InlineData("grid-template-columns:200px auto;grid-template-rows:40px", "end", 20, 0, 200)]
    [InlineData("grid-template-columns:200px auto;" + Rows, "center", 3, 44, 112)]
    [InlineData("grid-template-columns:20px auto;" + Rows, "center", 3, -6, 32)]
    public void One_That_Is_Aligned_Is_No_Wider_Than_Its_Column(string style, string alignment, int words, int left, int width)
    {
        ForBoth(kind =>
        {
            var (page, grid) = Grid(style);
            var item = Add(grid, kind, "justify-self:" + alignment, words);
            Add(grid, "div", "", 1);
            page.Layout();

            Assert.Equal((kind, left, width), (kind, item.Location.X, item.Size.Width));
        });
    }

    /// <summary>
    /// CSS Grid §6.6: over a flexible column and another, its words ask for no more than the two have. Three of 120px
    /// in a grid of 100px leave them the 30px that an item in the first needs, and 70px. The second was 90px wide.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("min-width:auto")]
    public void Over_A_Flexible_Column_Its_Words_Do_Not_Widen_It(string style) =>
        Assert.Equal("0,48,30,10 30,48,70,10", LayBelow(style, words: 3, letters: 15, "100px", "auto 1fr", 30));

    /// <summary>
    /// Nor does a <c>min-width</c> of 150px over two that have more together, 80 and 120px.
    /// </summary>
    [Fact]
    public void Nor_Does_A_Minimum_That_They_Have() =>
        Assert.Equal("0,16,80,10 80,16,120,10", LayBelow("min-width:150px", words: 1, letters: 4, "200px", "1fr 2fr", 80));

    /// <summary>
    /// The cell of a table 220px wide has all that the table's padding or borders leave, 200 or 210px, whatever the
    /// table's <c>box-sizing</c> is. The padding was taken off twice.
    /// </summary>
    [Theory]
    [InlineData("padding:0 10px", "0,0,220,64 10,0,200,64")]
    [InlineData("padding:0 10px;box-sizing:border-box", "0,0,220,64 10,0,200,64")]
    [InlineData("border:5px solid", "0,0,220,74 5,5,210,64")]
    public void The_Cell_Of_A_Table_Has_The_Room_In_It(string style, string expected)
    {
        var (page, grid) = Grid("grid-template-columns:220px auto;" + Rows);
        var table = Add(grid, "table", style, 20);
        Add(grid, "div", "", 1);
        page.Layout();

        Assert.Equal(expected, Boxes(table, table.Boxes[0].Boxes[0]));
    }

    /// <summary>
    /// An item that is not laid out again still costs the grid its columns if they are narrower than its text, as its
    /// height is not known there, and the next item begins below it. If the grid kept its columns, a subgrid with
    /// twenty words in the first, 100px wide, would be 160px tall in a row of the 32px that they take in 400px, and
    /// the next item would stand across its text.
    /// </summary>
    [Theory]
    [InlineData("div", "display:grid;grid-template-columns:subgrid;grid-column:span 2", "100px auto")]
    [InlineData("button", "display:grid;grid-template-columns:subgrid;grid-column:span 2", "100px auto")]
    [InlineData("table", "writing-mode:vertical-rl", "100px auto")]
    [InlineData("table", "width:50%", "100px auto")]
    [InlineData("table", "", "minmax(0,1fr) 400px")]
    [InlineData("select", "", "100px auto")]
    public void Nothing_Stands_Across_An_Item_That_Is_Not_Laid_Out_Again(string kind, string style, string columns)
    {
        var (page, grid) = Grid(Rows + "grid-template-columns:" + columns);
        bool isSubgrid = style.Contains("subgrid");
        var item = isSubgrid ? Tagged(grid, kind, style) : Add(grid, kind, style, 20);
        if (isSubgrid)
            Add(item, "div", "", 20);

        var next = Add(grid, "div", "", 1);
        page.Layout();

        Assert.Equal(0, item.Location.Y);
        Assert.Equal((0, item.Size.Height), (next.Location.X, next.Location.Y));
    }

    private static void ForBoth(Action<string> test)
    {
        test("table");
        test("button");
    }

    /// <summary>
    /// Where two items are in the columns of a grid <paramref name="width"/> wide, below a table over both of them, or
    /// a button, which have to give the same. The first holds a box as wide as <paramref name="first"/> says, and the
    /// second one of 5px.
    /// </summary>
    private static string LayBelow(string style, int words, int letters, string width, string columns, int first)
    {
        var boxes = new List<string>();

        ForBoth(kind =>
        {
            var (page, grid) = Grid($"{Rows}width:{width};grid-template-columns:{columns}");
            Add(grid, kind, "grid-column:span 2;" + style, words, new string('a', letters));
            CssBox[] items = [Styled(grid, ""), Styled(grid, "")];
            Styled(items[0], $"width:{first}px;height:10px");
            Styled(items[1], "width:5px;height:10px");
            page.Layout();
            boxes.Add(Boxes(items));
        });

        return Assert.Single(boxes.Distinct());
    }

    private static (LayoutTestPage Page, CssBox Grid) Grid(string style)
    {
        var page = new LayoutTestPage("400px");
        return (page, Styled(page.Block, "display:grid;" + style));
    }

    /// <summary>
    /// An item with so many words, of 32px if nothing else is said: a <c>table</c> with them in its only cell, or an
    /// element with that name.
    /// </summary>
    private static CssBox Add(CssBox parent, string kind, string style, int words, string word = "aaaa")
    {
        bool isTable = kind == "table";
        var item = isTable ? Styled(parent, "display:table;" + style) : Tagged(parent, kind, style);
        var holder = isTable ? Styled(Styled(item, "display:table-row"), "display:table-cell") : item;
        Words(holder, string.Join(' ', Enumerable.Repeat(word, words)));
        return item;
    }
}
