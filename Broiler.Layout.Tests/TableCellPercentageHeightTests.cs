using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A percentage of the height of a table cell is <c>auto</c> while the table finds out how tall its rows are (CSS
/// Tables 3, <em>Row layout</em>), so the row is as tall as what is in it. Then it is one of the height that the cell has
/// got, if the cell or the table has a <c>height</c> at all.
/// </summary>
/// <remarks>
/// <para>
/// It was one of the <c>height</c> that the cell is told to have. That is a minimum, and <c>height: 1px</c> on a cell or a
/// table is the usual way to have <c>height: 100%</c> work in it. A box with that was 1px tall, and so was the cell.
/// </para>
/// <para>
/// All sizes and places are measured in Chromium 159, and asserted after a second layout, too.
/// </para>
/// </remarks>
public sealed class TableCellPercentageHeightTests
{
    /// <summary>
    /// A box around 30px by 40px, by itself in its row, and beside a cell with 70px in it. With <c>height: 100%</c> it
    /// fills its cell. With <c>height: 50%</c> it makes the cell as tall as what is in it, and is half of that.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "height:1px", "height:100%", 40, 70)]
    [InlineData("height:1px", "", "height:100%", 40, 70)]
    [InlineData("height:1px", "height:1px", "height:100%", 40, 70)]
    [InlineData("", "height:1px", "height:50%", 20, 35)]
    [InlineData("height:1px", "", "height:50%", 40, 35)]
    [InlineData("", "height:1px", "height:calc(100% - 10px)", 30, 60)]
    [InlineData("", "height:1px", "min-height:100%", 40, 70)]
    [InlineData("", "height:1px", "max-height:50%", 20, 35)]
    [InlineData("", "", "height:50%", 40, 40)]
    [InlineData("", "height:50%", "height:50%", 40, 40)]
    public void A_Box_Has_A_Percentage_Of_The_Height_That_Its_Cell_Has_Got(
        string table, string cell, string box, int byItself, int beside70)
    {
        var filled = Cell(cell, Item(box, Content));

        AssertPlaces($"0,0 30x40(0,0 30x40(0,0 30x{byItself}(0,0 30x40))) 0,40 800x7",
            Table(table, filled), Item("height:7px"));
        AssertPlaces($"0,0 40x70(0,0 30x70(0,0 30x{beside70}(0,0 30x40)) 30,0 10x70(30,0 10x70)) 0,70 800x7",
            Table(table, filled, Cell("", Item("width:10px;height:70px"))), Item("height:7px"));
    }

    /// <summary>
    /// A percentage of a percentage is one of the height of the cell, too, through a table in it and through a flex
    /// container.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("")]
    [InlineData("display:flex;")]
    [InlineData("display:flex;flex-direction:column;")]
    public void A_Percentage_Of_A_Percentage_Is_One_Of_The_Cell(string box)
    {
        var filled = Cell("height:1px", Item(box + "height:100%", Table("height:100%", Cell("", Content))));

        AssertPlaces("0,0 40x70(0,0 30x70(0,0 30x70(0,0 30x70(0,0 30x70(0,0 30x40)))) 30,0 10x70(30,0 10x70))",
            Table("", filled, Cell("", Item("width:10px;height:70px"))));
    }

    /// <summary>
    /// Control, which passes before and after: a cell with a percentage height has one to take a percentage of, too, once it
    /// has got its share of that of the table.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:100%", 100)]
    [InlineData("height:50%", 50)]
    public void Control_A_Box_Has_A_Percentage_Of_A_Cell_With_One(string box, int height) =>
        AssertPlaces($"0,0 30x100(0,0 30x100(0,0 30x{height}(0,0 30x40)))",
            Table("height:100px", Cell("height:100%", Item(box, Content))));

    /// <summary>
    /// The height that a column flexes a table to is none that the table declares. So a percentage in its cells is
    /// <c>auto</c> without one, and with one it is of the height that the cell has got.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:120px", "", "height:100%", 40)]
    [InlineData("height:120px", "", "min-height:100%", 40)]
    [InlineData("height:120px", "min-height:60px", "height:100%", 40)]
    [InlineData("height:120px", "height:1px", "height:100%", 110)]
    [InlineData("height:120px", "height:1px", "height:50%", 55)]
    [InlineData("min-height:120px", "", "height:100%", 40)]
    [InlineData("min-height:120px", "height:50%", "height:100%", 110)]
    public void A_Table_That_A_Column_Flexes_Goes_By_Its_Own_Height(string column, string table, string box, int height) =>
        AssertPlaces($"0,0 800x120(0,0 30x110(0,0 30x110(0,0 30x{height}(0,0 30x40))) 0,110 10x10)",
            Item("display:flex;flex-direction:column;align-items:flex-start;" + column,
                Table("flex-grow:1;" + table, Cell("", Item(box, Content))), Item("width:10px;height:10px")));

    /// <summary>And a pane that scrolls in one with <c>height: 1px</c> does not make that taller, by itself.</summary>
    [Fact(Timeout = 600000)]
    public void A_Pane_Does_Not_Make_A_Table_In_A_Column_As_Tall_As_Its_Content() =>
        AssertPlaces("0,0 800x120(0,0 30x1(0,0 30x1(0,0 30x1(0,0 30x40))) 0,1 10x10)",
            Item("display:flex;flex-direction:column;align-items:flex-start;height:120px",
                Table("height:1px", Cell("", Item("height:100%;overflow:auto", Content))), Item("width:10px;height:10px")));

    /// <summary>
    /// Control, which passes before and after: a pane that scrolls keeps the height of its content in a table whose height is
    /// a percentage of its area in a grid. The grid lays the table out before that has a height, and not again.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Pane_In_The_Area_Of_A_Grid_Has_A_Height() =>
        AssertPlaces("0,0 800x40(0,0 100x40(0,0 100x40(0,0 100x40(0,0 30x40))))",
            Item("display:grid;grid-template-columns:100px;grid-template-rows:40px",
                Table("height:100%;width:100px", Cell("", Item("height:100%;overflow:auto", Content)))));

    /// <summary>
    /// In a table that is in the cell of another, percentages are of the height of its own cells, whether the outer cell is
    /// laid out again for what is in it or, as without a <c>height</c>, is not.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("")]
    [InlineData("height:1px")]
    public void A_Percentage_In_A_Table_In_A_Cell_Is_One_Of_Its_Own_Cell(string outer) =>
        AssertPlaces("0,0 40x70(0,0 40x70(0,0 40x70(0,0 40x70(0,0 30x70(0,0 30x35(0,0 30x40)) 30,0 10x70(30,0 10x70)))))",
            Table("", Cell(outer, Item("height:100%", Table("",
                Cell("height:1px", Item("height:50%", Content)), Cell("", Item("width:10px;height:70px")))))));

    /// <summary>
    /// A cell is as tall as such a box and what is below it in the cell. The box fills it then, and what is below the box
    /// goes on past the cell.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:1px", 60)]
    [InlineData("height:100px", 100)]
    public void A_Box_That_Fills_Its_Cell_Does_Not_Make_The_Cell_Taller(string cell, int height) =>
        AssertPlaces($"0,0 30x{height}(0,0 30x{height}(0,0 30x{height}(0,0 30x40) 0,{height} 30x20)) 0,{height} 800x7",
            Table("", Cell(cell, Item("height:100%", Content), Item("height:20px"))), Item("height:7px"));

    /// <summary>
    /// A box that scrolls has no height at all while the rows are measured, so a pane with <c>height: 100%</c> is as tall
    /// as what is beside it, however much there is to scroll. Its <c>overflow</c> down the page counts, the second of two
    /// values, and only in the flow of a cell that has a height.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("overflow:auto", 1)]
    [InlineData("overflow:scroll", 1)]
    [InlineData("overflow:hidden auto", 1)]
    [InlineData("overflow:auto;position:relative", 1)]
    [InlineData("overflow:auto hidden", 40)]
    [InlineData("overflow:hidden", 40)]
    [InlineData("overflow:auto;float:left", 40)]
    [InlineData("overflow:auto;display:inline-block;vertical-align:top", 40)]
    public void A_Pane_That_Scrolls_Does_Not_Make_Its_Cell_As_Tall_As_Its_Content(string pane, int byItself)
    {
        // So that a pane that is on a line is as tall as the line.
        const string noText = "line-height:0;font-size:0;";

        foreach (var (table, cell) in (ReadOnlySpan<(string, string)>)[("", "height:1px"), ("height:1px", "")])
        {
            var filled = Cell(noText + cell, Item("height:100%;" + pane, Content));

            AssertPlaces($"0,0 30x{byItself}(0,0 30x{byItself}(0,0 30x{byItself}(0,0 30x40))) 0,{byItself} 800x7",
                Table(table, filled), Item("height:7px"));
            AssertPlaces("0,0 40x70(0,0 30x70(0,0 30x70(0,0 30x40)) 30,0 10x70(30,0 10x70)) 0,70 800x7",
                Table(table, filled, Cell("", Item("width:10px;height:70px"))), Item("height:7px"));
        }

        AssertPlaces("0,0 30x40(0,0 30x40(0,0 30x40(0,0 30x40)))",
            Table("", Cell(noText, Item("height:100%;" + pane, Content))));
    }

    /// <summary>
    /// Control, which passes before and after: a percentage height of an image is one of the length that its cell is told
    /// to be tall, however tall the cell gets, and its ratio takes its width from it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:1px", "2x1", 1)]
    [InlineData("height:100px", "200x100", 100)]
    [InlineData("", "20x10", 10)]
    public void Control_An_Image_Has_A_Percentage_Of_The_Declared_Height(string cell, string image, int height)
    {
        string width = image.Split('x')[0];
        int beside70 = Math.Max(70, height);

        AssertPlaces($"0,0 {width}x{height}(0,0 {width}x{height}(0,0 {image}))",
            Table("", Cell(cell, Image("20x10", "display:block;height:100%"))));
        AssertPlaces($"0,0 {int.Parse(width) + 10}x{beside70}(0,0 {width}x{beside70}(0,0 {image}) {width},0 10x{beside70}({width},0 10x70))",
            Table("", Cell(cell, Image("20x10", "display:block;height:100%")), Cell("", Item("width:10px;height:70px"))));
    }

    /// <summary>Text beside such a box, and an inline box around it, do not keep it from the height of its cell.</summary>
    [Fact(Timeout = 600000)]
    public void A_Percentage_Passes_Over_Inline_And_Anonymous_Boxes()
    {
        AssertPlaces("0,0 40x70(0,0 30x70(0,16 30x35) 30,0 10x70(30,0 10x70))",
            Table("", Cell("height:1px", parent => Words(parent, "x"), Item("width:30px;height:50%")),
                Cell("", Item("width:10px;height:70px"))));
        AssertPlaces("0,0 40x70(0,0 30x70(0,0 30x35) 30,0 10x70(30,0 10x70))",
            Table("", Cell("height:1px", parent => MarkupBoxes.Add(parent,
                    "<span><span style='display:inline-block;vertical-align:top;width:30px;height:50%'></span></span>")),
                Cell("", Item("width:10px;height:70px"))));
    }

    /// <summary>
    /// The <c>height</c> of a cell can be a percentage itself. It shares out the height of the table and makes neither
    /// the cell shorter than its lines nor the table taller.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:1px", 16)]
    [InlineData("height:100px", 100)]
    [InlineData("", 16)]
    public void A_Cell_With_A_Percentage_Height_Is_As_Tall_As_Its_Lines(string table, int height) =>
        AssertPlaces($"0,0 24x{height}(0,0 24x{height}) 0,{height} 800x7",
            Table(table, Cell("height:100%", parent => Words(parent, "one"))), Item("height:7px"));

    /// <summary>
    /// Control, which passes before and after: with <c>height: 100%</c> on a cell of the second of three rows, the table is no
    /// taller than it is told to be.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Percentage_Height_Of_A_Cell_Does_Not_Make_The_Table_Taller()
    {
        var page = new LayoutTestPage("800px");
        Item("display:table;height:100px", Row(Cell("height:30px")), Row(Cell("height:100%")), Row(Cell("height:20px")))(page.Block);
        var next = Styled(page.Block, "height:7px");

        for (int pass = 0; pass < 2; pass++)
        {
            page.Layout();
            Assert.Equal(100, page.Block.Boxes[0].Size.Height, 1);
            Assert.Equal(100, next.Location.Y, 1);
        }
    }

    /// <summary>Control, which passes before and after: what is in a cell is aligned in it as tall as its percentages make it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("top", 0, 16)]
    [InlineData("middle", 17, 33)]
    [InlineData("bottom", 34, 50)]
    public void Control_A_Cell_Is_Aligned_With_Its_Percentages(string align, int first, int second)
    {
        string cell = $"vertical-align:{align};width:60px;height:100px";

        AssertPlaces($"0,0 60x100(0,0 60x100(0,{first} 60x16 0,{second} 60x50))",
            Table("", Cell(cell, Item("height:16px"), Item("height:50%"))));
        AssertPlaces($"0,0 60x100(0,0 60x100(0,{second} 60x50))",
            Table("", Cell(cell, parent => Words(parent, "x"), Item("height:50%"))));
        AssertPlaces($"0,0 60x100(0,0 60x100(0,{first} 5x16(0,{first} 5x16(0,{first} 5x16)) 0,{second} 60x50))",
            Table("", Cell(cell, Table("", Cell("", Item("width:5px;height:16px"))), Item("height:50%"))));
    }

    /// <summary>
    /// A second layout aligns a table in a cell, and what is beside a box that is not displayed, where the first one did.
    /// The rows of the table, and what is in that box, stay where the first one has moved them, and counted as content
    /// that goes that far down.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("middle", 45)]
    [InlineData("bottom", 90)]
    public void A_Second_Layout_Aligns_A_Cell_As_The_First(string align, int top)
    {
        string cell = $"vertical-align:{align};width:60px;height:100px";

        AssertPlaces($"0,0 60x100(0,0 60x100(0,{top} 5x10(0,{top} 5x10(0,{top} 5x10))))",
            Table("", Cell(cell, Table("", Cell("", Item("width:5px;height:10px"))))));

        var page = new LayoutTestPage("800px");
        Table("", Cell(cell, Item("height:10px"), Item("display:none", parent => Words(parent, "x"))))(page.Block);
        var box = page.Block.Boxes[0].Boxes[0].Boxes[0].Boxes[0];

        for (int pass = 0; pass < 2; pass++)
        {
            page.Layout();
            Assert.Equal(top, box.Location.Y, 1);
        }
    }

    /// <summary>
    /// A cell with percentages in it is laid out twice, once for its row and once for them. A table in such a cell leaves the
    /// second one of its own cells to that of the cell around it, so 12 of them in each other lay out 274 boxes, and not
    /// the 24,574 that twice as many at each level come to.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Nested_Tables_Do_Not_Double_The_Work_Per_Level()
    {
        var page = new LayoutTestPage("800px");
        var box = page.Block;

        for (int level = 0; level < 12; level++)
        {
            Table("", Cell("height:1px", Item("height:100%")))(box);
            box = box.Boxes[0].Boxes[0].Boxes[0].Boxes[0];
        }

        Content(box);
        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;

        try
        {
            page.Layout();
            long laidOut = LayoutWorkTrace.Counts().GetValueOrDefault(LayoutWorkTrace.Counters.BoxesLaidOut);

            Assert.True(laidOut <= 300, $"{laidOut} boxes laid out for 12 nested tables");
            Assert.Equal(40, box.Size.Height, 1);
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }

    /// <summary>A block of 30px by 40px.</summary>
    private static Action<CssBox> Content => Item("width:30px;height:40px");

    /// <summary>A table with a row of these cells.</summary>
    private static Action<CssBox> Table(string style, params Action<CssBox>[] cells) => Item("display:table;" + style, Row(cells));

    private static Action<CssBox> Row(params Action<CssBox>[] cells) => Item("display:table-row", cells);

    private static Action<CssBox> Cell(string style, params Action<CssBox>[] content) =>
        Item("display:table-cell;vertical-align:top;" + style, content);

    /// <summary>An image of <paramref name="size"/>, as <c>20x10</c>.</summary>
    private static Action<CssBox> Image(string size, string style) => parent =>
        Style(CssBoxHelper.CreateBox(new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = size }),
            new Uri("file:///table-cell-percentage-height.html"), parent), style);
}
