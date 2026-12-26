using System.Drawing;
using System.Globalization;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// What a grid item holds is laid out in the item's grid area (CSS Grid §6.2), whichever of its axes the
/// grid has a template for.
/// </summary>
/// <remarks>
/// <para>
/// A grid laid its items out on a line first, each as wide as its content. A grid with sizes for its
/// columns and its rows then laid them out again in their areas. Any other only made an item as wide as
/// its column, so what was in it stayed where the narrow layout had it: the two items of a flex container
/// with <c>justify-content: flex-end</c> were 0 and 40px in, where browsers have them 130 and 170px in.
/// Nor did such a grid make an item as tall as its row, or place it in one of two columns.
/// </para>
/// <para>
/// Each grid is 200px wide, and holds one item unless a test says otherwise. A box is given as
/// <c>left,top,width,height</c>, from the top left of the grid, and every number is Chromium 159's.
/// </para>
/// </remarks>
public sealed class GridItemContentTests
{
    /// <summary>
    /// A grid with a template for no axis, for either, and for both, with the size of the one item in it,
    /// which is 10px tall by its content.
    /// </summary>
    private static readonly (string Style, int Width, int Height)[] Grids =
    [
        ("", 200, 10),
        ("grid-template-columns:1fr", 200, 10),
        ("grid-template-columns:200px", 200, 10),
        ("grid-template-columns:1fr 1fr", 100, 10),
        ("grid-template-rows:auto", 200, 10),
        ("grid-template-rows:30px", 200, 30),
        ("grid-auto-rows:30px", 200, 30),
        ("height:60px", 200, 60),
        ("grid-template-columns:1fr;grid-template-rows:30px", 200, 30),
    ];

    /// <summary>
    /// A flex container places its items, 40 and 30px wide, in the width of the grid's area. They were at 0
    /// and 40, and at 30 and 0 in a row that runs from right to left, in every grid but the last.
    /// </summary>
    [Theory]
    [InlineData("justify-content:flex-end", "130,0,40,10 170,0,30,10", "30,0,40,10 70,0,30,10")]
    [InlineData("justify-content:center", "65,0,40,10 105,0,30,10", "15,0,40,10 55,0,30,10")]
    [InlineData("justify-content:space-between", "0,0,40,10 170,0,30,10", "0,0,40,10 70,0,30,10")]
    [InlineData("direction:rtl", "160,0,40,10 130,0,30,10", "60,0,40,10 30,0,30,10")]
    [InlineData("flex-direction:row-reverse", "160,0,40,10 130,0,30,10", "60,0,40,10 30,0,30,10")]
    public void A_Row_Places_Its_Items_In_The_Items_Width(string style, string in200Px, string in100Px) =>
        AssertInEachGrid("display:flex;" + style,
            ["width:40px;height:10px;flex:none", "width:30px;height:10px;flex:none"], in200Px, in100Px);

    /// <summary>
    /// An item with <c>flex: 1 1 40px</c> grows into what the other leaves of the area. It was 0px wide.
    /// </summary>
    [Fact]
    public void A_Flexible_Item_Grows_Into_The_Items_Width() =>
        AssertInEachGrid("display:flex",
            ["flex:1 1 40px;height:10px", "width:30px;height:10px;flex:none"],
            "0,0,170,10 170,0,30,10", "0,0,70,10 70,0,30,10");

    /// <summary>
    /// A column container with <c>align-items: flex-end</c> puts its items at the right of the area. They
    /// were 0 and 10px in.
    /// </summary>
    [Fact]
    public void A_Column_Aligns_Its_Items_In_The_Items_Width() =>
        AssertInEachGrid("display:flex;flex-direction:column;align-items:flex-end",
            ["width:40px;height:10px", "width:30px;height:10px"],
            "160,0,40,10 170,10,30,10", "60,0,40,10 70,10,30,10", contentHeight: 20);

    /// <summary>
    /// A block with <c>margin-left: auto</c> is at the right of the item it is in, and a nested grid with
    /// <c>justify-content: end</c> has its column there. The column was at the left in every grid but the
    /// last, and the block in one with <c>grid-template-rows: auto</c>.
    /// </summary>
    [Theory]
    [InlineData("display:block", "width:40px;height:10px;margin-left:auto")]
    [InlineData("display:grid;grid-template-columns:40px;justify-content:end", "height:10px")]
    public void Blocks_And_Nested_Grids_Go_By_The_Items_Width(string item, string child) =>
        AssertInEachGrid(item, [child], "160,0,40,10", "60,0,40,10");

    /// <summary>
    /// An item fills the height of its row, and a flex container puts its items at the bottom of that with
    /// <c>align-items: flex-end</c>. Unless the grid had a template for both axes, the container was 10px tall
    /// and had them at its top.
    /// </summary>
    [Theory]
    [InlineData("", 10, "0,0,40,10 40,4,30,6")]
    [InlineData("grid-template-rows:30px", 30, "0,20,40,10 40,24,30,6")]
    [InlineData("grid-auto-rows:30px", 30, "0,20,40,10 40,24,30,6")]
    [InlineData("height:60px", 60, "0,50,40,10 40,54,30,6")]
    [InlineData("grid-template-columns:1fr;grid-template-rows:30px", 30, "0,20,40,10 40,24,30,6")]
    public void A_Row_Aligns_Its_Items_In_The_Items_Height(string grid, int height, string expected)
    {
        var (item, children) = Lay(grid, "display:flex;align-items:flex-end", ["width:40px;height:10px", "width:30px;height:6px"]);

        Assert.Equal(height, item.Size.Height, 1);
        Assert.Equal(expected, Boxes(children));
    }

    /// <summary>
    /// A child with <c>height: 50%</c> is half as tall as the item, whose height is as definite as its area
    /// (CSS Grid §6.2). It had no height.
    /// </summary>
    [Theory]
    [InlineData("", 5)]
    [InlineData("grid-template-rows:30px", 15)]
    [InlineData("height:60px", 30)]
    public void A_Percentage_Height_Refers_To_The_Items_Height(string grid, int height)
    {
        var (_, children) = Lay(grid, "", ["width:40px;height:10px", "width:50%;height:50%"]);

        Assert.Equal($"0,0,40,10 0,10,100,{height}", Boxes(children));
    }

    /// <summary>
    /// So it does where a limit that is a percentage of its row, 60px tall, gives the item another height than its own:
    /// 30px. A child with <c>height: 100%</c> was as tall as the item was to be without it.
    /// </summary>
    [Theory]
    [InlineData("height:14px;min-height:50%")]
    [InlineData("height:44px;max-height:50%")]
    public void A_Percentage_Height_Refers_To_The_Height_That_A_Limit_Gives_The_Item(string style)
    {
        var (item, children) = Lay("height:60px", style, ["width:10px;height:100%"]);

        Assert.Equal(30, item.Size.Height, 1);
        Assert.Equal("0,0,10,30", Boxes(children));
    }

    /// <summary>
    /// A column container flexes its items into the height its row or its own <c>min-height</c> gives it, 60px:
    /// one with <c>flex: 1</c> takes the 50px the other leaves. It had no height.
    /// </summary>
    [Theory]
    [InlineData("height:60px", "")]
    [InlineData("grid-template-rows:60px", "")]
    [InlineData("", "min-height:60px")]
    public void A_Column_Flexes_Its_Items_Into_The_Items_Height(string grid, string item)
    {
        var (_, children) = Lay(grid, "display:flex;flex-direction:column;" + item, ["flex:1", "width:40px;height:10px"]);

        Assert.Equal("0,0,200,50 0,50,40,10", Boxes(children));
    }

    /// <summary>
    /// A column container and a nested grid lay two boxes, 18 and 12px tall, out in the 40px their
    /// <c>min-height</c> or the 20px their <c>max-height</c> makes them, stretched or not. The boxes were where
    /// they are with no limit, one after the other.
    /// </summary>
    [Theory]
    [InlineData("display:flex;flex-direction:column-reverse;min-height:40px", "0,22,30,18 0,10,20,12")]
    [InlineData("display:flex;flex-direction:column;max-height:20px", "0,0,30,12 0,12,20,8")]
    [InlineData("display:grid;align-content:end;min-height:40px", "0,10,30,18 0,28,20,12")]
    [InlineData("display:grid;grid-template-rows:1fr;min-height:40px", "0,0,30,18 0,28,20,12")]
    public void A_Height_Limit_Is_The_Height_Its_Content_Is_Laid_Out_In(string item, string expected)
    {
        foreach (string grid in (string[])["", "align-items:center", "grid-template-columns:1fr;grid-template-rows:60px;align-items:start"])
        {
            var (_, children) = Lay(grid, item, ["width:30px;height:18px", "width:20px;height:12px"]);

            Assert.Equal((grid, expected), (grid, Boxes(children)));
        }
    }

    /// <summary>
    /// A row gap of 10% is 4px in an item its content makes 40px tall, which is a definite height once the item
    /// has it. It was nothing.
    /// </summary>
    [Theory]
    [InlineData("display:flex;flex-direction:column;row-gap:10%")]
    [InlineData("display:grid;row-gap:10%")]
    public void A_Percentage_Gap_Refers_To_The_Items_Height(string item)
    {
        var (_, children) = Lay("", item, ["width:40px;height:20px;flex:none", "width:30px;height:20px;flex:none"]);

        Assert.Equal("0,0,40,20 0,24,30,20", Boxes(children));
    }

    /// <summary>
    /// A grid in a column has its item fill the height it is flexed to, 60, 35, 40 or 30px, or has by its row of
    /// 40px, however often the column lays it out before, and the item, a flex container, has a box of 30px at its
    /// bottom right. The grid shrinks to 28px where it scrolls, and is as tall as its content, 39px, where its
    /// <c>flex-basis</c> is less.
    /// </summary>
    [Theory]
    [InlineData("display:grid;grid-template-rows:70px", "", "flex:1", "height:10px", 12, "0,0,200,60 0,0,200,60 170,48,30,12")]
    [InlineData("display:grid;grid-template-rows:70px", "", "flex:0 0 50%", "height:10px", 12, "0,0,200,35 0,0,200,35 170,23,30,12")]
    [InlineData("display:grid;grid-template-rows:60px", "", "height:30px", "flex:none;height:12px", 12, "0,0,200,30 0,0,200,30 170,18,30,12")]
    [InlineData("display:grid;grid-template-rows:40px", "", "overflow:hidden", "flex:none;height:12px", 50, "0,0,200,28 0,0,200,50 170,0,30,50")]
    [InlineData("display:grid;grid-template-rows:70px", "align-items:flex-start", "flex:1;width:60px", "height:10px", 12, "0,0,60,60 0,0,60,60 30,48,30,12")]
    [InlineData("display:grid;grid-template-rows:70px", "flex-direction:column-reverse", "flex:1", "height:10px", 12, "0,10,200,60 0,10,200,60 170,58,30,12")]
    [InlineData("display:grid;grid-template-rows:70px", "flex-direction:column-reverse;align-items:flex-start", "flex:1;width:60px", "height:10px", 12, "0,10,60,60 0,10,60,60 30,58,30,12")]
    [InlineData("display:grid", "flex-direction:column-reverse", "flex:0 1 22px", "height:10px", 39, "0,10,200,39 0,10,200,39 170,10,30,39")]
    [InlineData("display:grid", "", "flex:0 0 40px", "height:10px", 12, "0,0,200,40 0,0,200,40 170,28,30,12")]
    [InlineData("display:grid", "height:50px", "flex:1", "height:10px", 12, "0,0,200,40 0,0,200,40 170,28,30,12")]
    [InlineData("display:grid", "height:50px", "flex:1;grid-template-rows:40px", "height:10px", 12, "0,0,200,40 0,0,200,40 170,28,30,12")]
    [InlineData("", "height:50px", "flex:1;grid-template-rows:40px", "height:10px", 12, "0,0,200,40 0,0,200,40 170,28,30,12")]
    [InlineData("", "height:50px", "flex:none;grid-template-rows:40px", "flex:1", 12, "0,0,200,40 0,0,200,40 170,28,30,12")]
    [InlineData("display:grid", "height:50px;align-items:flex-start", "flex:1;width:60px;grid-template-rows:40px", "height:10px", 12, "0,0,60,40 0,0,60,40 30,28,30,12")]
    [InlineData("display:grid", "height:40px;align-items:flex-start", "flex:1;width:60px;grid-template-rows:40px", "", 12, "0,0,60,40 0,0,60,40 30,28,30,12")]
    [InlineData("display:grid", "height:50px;flex-direction:column-reverse", "flex:1;grid-template-rows:40px", "height:10px", 12, "0,10,200,40 0,10,200,40 170,38,30,12")]
    [InlineData("display:grid", "", "flex:1;grid-template-rows:40px", "height:10px", 12, "0,0,200,40 0,0,200,40 170,28,30,12")]
    public void A_Grid_In_A_Column_Goes_By_The_Height_It_Is_Flexed_To(
        string outer, string column, string grid, string other, int height, string expected)
    {
        var page = new LayoutTestPage("200px");
        var columnBox = Styled(Styled(page.Block, outer), "display:flex;flex-direction:column;" + column);
        var gridBox = Styled(columnBox, "display:grid;" + grid);
        var item = Styled(gridBox, "display:flex;justify-content:flex-end;align-items:flex-end");
        var box = Styled(item, $"width:30px;height:{height}px");
        Styled(columnBox, other);
        page.Layout();

        Assert.Equal(expected, LayoutTestPage.Boxes(gridBox, item, box));
    }

    /// <summary>
    /// Control: a column that goes up from its bottom places a grid by the height that it has found for it, while the grid was
    /// only as wide as its content. The gap in the column in it counts in that.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("align-items:flex-start")]
    public void Control_A_Grid_In_A_Reversed_Column_Is_As_Tall_As_The_Gaps_In_It_Make_It(string style)
    {
        var page = new LayoutTestPage("200px");
        var grid = Styled(Styled(page.Block, "display:flex;flex-direction:column-reverse;height:200px"), "display:grid;grid-template-columns:50px");
        var item = Styled(grid, "display:flex;flex-direction:column;row-gap:20px;" + style);
        CssBox first = Styled(item, "width:10px;height:10px"), second = Styled(item, "width:10px;height:10px");
        page.Layout();

        Assert.Equal("0,160,200,40 0,160,50,40 0,160,10,10 0,190,10,10", LayoutTestPage.Boxes(grid, item, first, second));
    }

    /// <summary>
    /// A column with vertical text, which no pass flexes, leaves no grid in it unfinished: the box stands in the
    /// bottom right corner of the item.
    /// </summary>
    [Fact]
    public void A_Grid_In_A_Vertical_Column_Is_Finished()
    {
        var page = new LayoutTestPage("200px");
        var column = Styled(page.Block, "writing-mode:vertical-lr;display:flex;flex-direction:column;width:150px;height:50px");
        var grid = Styled(column, "writing-mode:horizontal-tb;display:grid;flex:1;grid-template-rows:40px");
        var item = Styled(grid, "display:flex;justify-content:flex-end;align-items:flex-end");
        var box = Styled(item, "width:30px;height:12px");
        page.Layout();

        Assert.Equal((item.ActualRight, item.ActualBottom), (box.ActualRight, box.ActualBottom));
        Assert.True(item.Size.Height > box.Size.Height);
    }

    /// <summary>
    /// The area's size goes down through three nested grids, 200 by 60px each, to a flex container that has
    /// its item at the bottom right. All but the outermost were 10px tall, and the inner two 20px wide.
    /// </summary>
    [Fact]
    public void Nested_Grids_Fill_One_Another()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;height:60px");
        var inner = Styled(Styled(grid, "display:grid"), "display:grid");
        var row = Styled(inner, "display:flex;justify-content:flex-end;align-items:flex-end");
        var box = Styled(row, "width:20px;height:10px");
        page.Layout();

        Assert.Equal("0,0,200,60 0,0,200,60 180,50,20,10", Boxes([inner, row, box]));
    }

    /// <summary>
    /// CSS2.1 §9.4.3: a relatively positioned item is in its area and shifted from there, 5 and 3px here,
    /// and what is in it goes with it. It lost the shift where the grid moved it into its area.
    /// </summary>
    [Theory]
    [InlineData("", "5,3,200,10 165,3,40,10")]
    [InlineData("grid-template-columns:1fr 1fr", "5,3,100,10 65,3,40,10")]
    [InlineData("grid-template-rows:30px", "5,3,200,30 165,3,40,10")]
    public void A_Relatively_Positioned_Item_Keeps_Its_Shift(string grid, string expected)
    {
        var (item, children) = Lay(grid, "display:flex;justify-content:flex-end;position:relative;left:5px;top:3px",
            ["width:40px;height:10px"]);

        Assert.Equal(expected, Boxes([item, .. children]));
    }

    /// <summary>
    /// An absolutely positioned box with <c>right: 1px; bottom: 2px</c> stands at the bottom right of its
    /// item, which its row makes 50px tall. It was 3px from the top, by the 10px the item's content is tall.
    /// </summary>
    [Fact]
    public void An_Absolutely_Positioned_Box_Stands_At_The_Bottom_Of_Its_Item()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:1fr 1fr");
        Styled(grid, "width:20px;height:50px");
        var item = Styled(grid, "position:relative");
        Styled(item, "width:10px;height:10px");
        var box = Styled(item, "position:absolute;right:1px;bottom:2px;width:20px;height:5px");
        page.Layout();

        Assert.Equal("100,0,100,50 179,43,20,5", Boxes([item, box], grid));
    }

    /// <summary>
    /// A box in an item that is positioned from outside the grid stays where that has it, 17px from the left,
    /// when <c>justify-items</c> has the item at the right. It went along with the item, 160px.
    /// </summary>
    [Fact]
    public void A_Box_Positioned_From_Outside_Does_Not_Move_With_Its_Item()
    {
        var page = new LayoutTestPage("800px");
        var outer = Styled(page.Block, "position:relative;width:300px");
        var item = Styled(Styled(outer, "display:grid;width:200px;justify-items:end"), "");
        Styled(item, "width:40px;height:10px");
        var box = Styled(item, "position:absolute;left:17px;top:3px;width:5px;height:5px");
        page.Layout();

        Assert.Equal("160,0,40,10 17,3,5,5", Boxes([item, box]));
    }

    /// <summary>
    /// A grid in a box that is positioned by the bottom of its containing block places its items, whether that
    /// block has its height from the start, and lays the box out once, or gets it from its content, and does so
    /// twice: 3px above the bottom of 50px, a flex container fills a row of 30px and has its item at the right
    /// and the bottom of it.
    /// </summary>
    [Theory]
    [InlineData("height:50px", "height:1px")]
    [InlineData("", "height:50px")]
    public void A_Grid_In_An_Absolutely_Positioned_Box_Places_Its_Items(string style, string content)
    {
        var page = new LayoutTestPage("800px");
        var container = Styled(page.Block, "position:relative;width:200px;" + style);
        Styled(container, content);
        var box = Styled(container, "position:absolute;bottom:3px;left:2px;width:100px");
        var row = Styled(Styled(box, "display:grid;grid-template-rows:30px"), "display:flex;justify-content:flex-end;align-items:flex-end");
        var child = Styled(row, "width:40px;height:10px");
        page.Layout();

        Assert.Equal("2,17,100,30 2,17,100,30 62,37,40,10", Boxes([box, row, child]));
    }

    /// <summary>
    /// A subgrid lays its items out in rows of its own first, and then in those of the grid around it. A flex
    /// container beside a 50px box has its 20px box at the bottom of 50px at first, and in a row of 20px at the
    /// top, though it is as tall there as its content.
    /// </summary>
    [Fact]
    public void An_Item_Of_A_Subgrid_Is_Laid_Out_For_The_Row_It_Ends_Up_In()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:200px;grid-template-rows:20px 60px");
        var subgrid = Styled(grid, "display:grid;grid-row:span 2;grid-template-columns:100px 100px;grid-template-rows:subgrid");
        var item = Styled(subgrid, "display:flex;align-items:flex-end");
        var box = Styled(item, "width:40px;height:20px");
        Styled(subgrid, "width:20px;height:50px");
        page.Layout();

        Assert.Equal("0,0,100,20 0,0,40,20", Boxes([item, box]));
    }

    /// <summary>
    /// A line in an item stands on the baselines of what is on it once that is laid out for good: a nested grid
    /// has its text at the bottom of its 40px row, and the 30px box on the line beside it reaches no further
    /// down, so the line and the item are 40px tall. They were 33px, with the grid as tall as its text.
    /// </summary>
    [Theory]
    [InlineData("display:inline-block")]
    [InlineData("display:inline-flex")]
    [InlineData("display:inline-grid")]
    public void A_Line_Is_As_Tall_As_A_Grid_On_It_Makes_It(string style)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px");
        var item = Styled(grid, "");
        Styled(item, "display:inline-block;width:10px;height:30px");
        var nested = Styled(Styled(item, style), "display:grid;grid-template-rows:40px");
        var text = Styled(Styled(nested, "display:flex;align-items:flex-end"), "");
        Words(text, "y");
        var next = Styled(grid, "height:5px");
        page.Layout();

        Assert.Equal("0,0,200,40 10,0,8,40 10,24,8,16 0,40,200,5", Boxes([item, nested, text, next]));
    }

    /// <summary>
    /// Laid out again and again with the grid 200, 120 and 200px wide, a flex container has its items at the
    /// right of each width, and as tall as the text in it makes its row.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("grid-template-columns:1fr")]
    [InlineData("grid-template-columns:1fr;grid-template-rows:auto")]
    public void Each_Layout_Is_For_Its_Own_Width(string style)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;" + style);
        var row = Styled(grid, "display:flex;justify-content:flex-end");
        var box = Styled(row, "width:40px;flex:none");
        var text = Styled(Styled(grid, ""), "");
        Words(text, "aaaaaa bbbbbb cccccc");
        var seen = new List<string>();

        foreach (string width in (string[])["200px", "120px", "120px", "200px"])
        {
            grid.Width = width;
            page.Layout();
            seen.Add(Boxes([box, text]));
        }

        Assert.Equal(["160,0,40,0 0,0,200,16", "80,0,40,0 0,0,120,32", "80,0,40,0 0,0,120,32", "160,0,40,0 0,0,200,16"], seen);
    }

    /// <summary>
    /// An item that is measured on a line of the grid, here an empty box, is painted where the grid then has it:
    /// with baseline alignment, which takes a grid without a template for one column, too.
    /// </summary>
    [Theory]
    [InlineData("", 0)]
    [InlineData("align-items:baseline", 0)]
    [InlineData("direction:rtl", 170)]
    [InlineData("direction:rtl;align-items:baseline", 170)]
    public void An_Item_Is_Painted_Where_It_Stands(string style, int left)
    {
        var page = new LayoutTestPage("200px");
        var item = Styled(Styled(page.Block, "display:grid;" + style), "width:30px;height:12px");
        page.Layout();

        var fragment = FragmentTreeBuilder.Build(page.Root).Children[0].Children[0].Children[0];
        var painted = fragment.InlineRects is { Count: > 0 } onLines ? onLines[0] : fragment.Bounds;

        Assert.Equal($"{left},0,30,12", LayoutTestPage.Boxes(item));
        Assert.Equal(new RectangleF(left, 0, 30, 12), painted);
    }

    /// <summary>
    /// What reaches past the bottom of its item makes the document that tall: 100px of content in the second
    /// of two 20px rows ends 120px down. The document ended at 100px, as if that were in the first row.
    /// </summary>
    [Fact]
    public void What_Overflows_An_Item_Is_In_The_Documents_Extent()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-rows:20px 20px");
        Styled(grid, "height:5px");
        Styled(Styled(grid, ""), "width:1100px;height:100px");
        page.Layout();

        var extent = page.Root.LayoutEnvironment.ActualSize;
        Assert.Equal((40, 1100, 120), (grid.Size.Height, extent.Width, extent.Height));
    }

    /// <summary>
    /// A column container lays an item out at its content's width before it stretches it, and a grid in the item
    /// has no part in the document's extent there: made 300px wide after a layout at 1500px, it reaches no
    /// further right than the page.
    /// </summary>
    [Fact]
    public void A_Grid_That_Is_Stretched_Later_Is_Not_In_The_Extent_Before()
    {
        var page = new LayoutTestPage("1500px");
        var item = Styled(Styled(page.Block, "display:flex;flex-direction:column"), "display:grid");
        Styled(Styled(item, "display:flex;justify-content:flex-end"), "width:40px;height:10px");
        page.Layout();
        Assert.Equal(1500, page.Root.LayoutEnvironment.ActualSize.Width);

        page.Block.Width = "300px";
        page.Root.LayoutEnvironment.ActualSize = SizeF.Empty;
        page.Layout();
        Assert.Equal(1024, page.Root.LayoutEnvironment.ActualSize.Width);
    }

    /// <summary>
    /// An item with <c>zoom: 2</c> fills its area, 200px wide, with everything in it twice as large, and its
    /// 40px box is 80px wide at the right of it. In a grid with both templates it was 320px in, the area's
    /// width doubled as well.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("grid-template-columns:1fr;grid-template-rows:20px")]
    public void A_Zoomed_Item_Fills_Its_Area_Once(string grid)
    {
        NativeZoom.Enabled = true;

        try
        {
            var (item, children) = Lay(grid, "zoom:2;display:flex;justify-content:flex-end", ["width:40px;height:10px;flex:none"]);

            Assert.Equal("0,0,200,20 120,0,80,20", Boxes([item, .. children]));
        }
        finally
        {
            NativeZoom.Enabled = false;
        }
    }

    /// <summary>
    /// A line that a page ends in goes to the next page and makes its block taller, and so it does in a grid
    /// item: 64px of text from 8px above the end of a page takes 73px, there as in a block of that width.
    /// </summary>
    [Theory]
    [InlineData("display:block;width:100px")]
    [InlineData("display:grid;width:200px;grid-template-columns:1fr 1fr")]
    [InlineData("display:grid;width:100px")]
    [InlineData("display:grid;width:100px;align-items:end")]
    public void An_Item_Is_As_Tall_As_The_Page_End_In_It_Makes_It(string style)
    {
        var page = new LayoutTestPage("800px");
        Styled(page.Block, "height:760px");
        var outer = Styled(page.Block, style);
        var block = Styled(outer, "");
        Words(block, "aaaaaa bbbbbb cccccc dddddd");
        page.Layout();

        Assert.Equal((100, 73), (block.Size.Width, block.Size.Height));
        Assert.Equal(760, block.Location.Y, 1);
    }

    /// <summary>
    /// The end of a page counts where the item is in the end: a nested grid that was measured at 700px, where its
    /// text took 64px, is laid out again at 740px, as tall as the 80px box beside it, and there its text takes
    /// 77px.
    /// </summary>
    [Fact]
    public void A_Grid_Laid_Out_Again_Measures_Its_Items_Where_They_Are_Then()
    {
        var page = new LayoutTestPage("800px");
        Styled(page.Block, "height:700px");
        var grid = Styled(page.Block, "display:grid;width:200px;height:120px;grid-template-columns:1fr 1fr;grid-template-rows:1fr auto");
        Styled(grid, "grid-row:2;height:80px");
        var nested = Styled(grid, "grid-row:2;display:grid;align-content:start");
        var text = Styled(nested, "");
        Words(text, "aaaaaa bbbbbb cccccc dddddd");
        page.Layout();

        Assert.Equal("100,740,100,80 100,740,100,77", Boxes([nested, text]));
    }

    /// <summary>
    /// Lays the item of each of <see cref="Grids"/> out with a child in each of <paramref name="children"/>'s
    /// styles, and compares the item with its area and the children with what is expected of them in one
    /// that is 200px wide, or 100px.
    /// </summary>
    private static void AssertInEachGrid(string item, string[] children, string in200Px, string in100Px, int contentHeight = 10)
    {
        foreach (var (grid, width, height) in Grids)
        {
            var (laidOut, boxes) = Lay(grid, item, children);
            string expected = $"0,0,{width},{Math.Max(height, contentHeight)}: {(width == 200 ? in200Px : in100Px)}";

            Assert.Equal((grid, expected), (grid, $"{Boxes([laidOut])}: {Boxes(boxes)}"));
        }
    }

    /// <summary>
    /// A 200px wide grid in <paramref name="grid"/>'s style with an item in <paramref name="item"/>'s, and in
    /// that a box in each of <paramref name="children"/>'s, laid out.
    /// </summary>
    private static (CssBox Item, List<CssBox> Children) Lay(string grid, string item, string[] children)
    {
        var page = new LayoutTestPage("800px");
        var itemBox = Styled(Styled(page.Block, "display:grid;width:200px;" + grid), item);
        List<CssBox> boxes = [.. children.Select(style => Styled(itemBox, style))];
        page.Layout();
        return (itemBox, boxes);
    }

    /// <summary>
    /// Where each of <paramref name="boxes"/> is, from the top left of <paramref name="origin"/>, or of the
    /// page.
    /// </summary>
    private static string Boxes(IEnumerable<CssBox> boxes, CssBox? origin = null) => string.Join(" ", boxes.Select(box =>
        string.Create(CultureInfo.InvariantCulture,
            $"{box.Location.X - (origin?.Location.X ?? 0):0.#},{box.Location.Y - (origin?.Location.Y ?? 0):0.#},{box.Size.Width:0.#},{box.Size.Height:0.#}")));
}
