using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A cell with something in it that refers to the height of its row, as <c>height: 100%</c> does, is laid out to find how tall
/// that is, and then at the height. It leaves the latter to the next layout of a box around its table, if there is one.
/// </summary>
/// <remarks>
/// <para>
/// In some nests of tables with a height, both were done in every layout of the cell around, and so twice as often with each
/// level.
/// </para>
/// <para>
/// All places are measured in Chromium 159, and asserted after a second layout, too. Serialized, because the tests of the work
/// take <see cref="LayoutWorkTrace"/>'s process-wide latch.
/// </para>
/// </remarks>
[Collection(nameof(NestedTableTests))]
[CollectionDefinition(nameof(NestedTableTests), DisableParallelization = true)]
public sealed class NestedTableTests
{
    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>A table with a box that fills its row, 60px tall for the cell beside it, and where that is.</summary>
    private static readonly Action<CssBox> Inner =
        Table("height:1px", Item("height:100%;width:9px"), Item("width:5px;height:60px"));

    private const string InnerPlaces = "0,0 14x60(0,0 9x60(0,0 9x60) 9,0 5x60(9,0 5x60))";

    /// <summary>A box that has its cell await the height of its row.</summary>
    private static readonly Action<CssBox> Half = Item("height:50%;width:7px");

    private static readonly Action<CssBox> Text = box => Words(box, "x");

    /// <summary>
    /// Ten tables, each in a cell of the one around it, take about four times the work of five, and not 32 times as much or
    /// more. What fills a cell is as tall as the cell at every level.
    /// </summary>
    /// <param name="table">The style of the tables.</param>
    /// <param name="cell">The style of the cells that the next one is in.</param>
    /// <param name="areBesideTallerCells">Whether these are beside taller ones.</param>
    /// <param name="between">The boxes that each table is in, in its cell.</param>
    [Theory(Timeout = 600000)]
    [InlineData("height:1px", "", true, "height:100%")]
    [InlineData("height:1px", "", true, "height:100%;position:relative;top:3px")]
    [InlineData("height:1px", "", true, "height:100%;float:left")]
    [InlineData("height:1px", "", true, "height:100%;display:inline-block")]
    [InlineData("height:1px", "", true, "height:100%;display:flex")]
    [InlineData("height:1px", "", true, "height:100%;display:flex", Column, "flex:1")]
    [InlineData("height:1px", "", true, "min-height:100%;display:flex", Column, "flex:1")]
    [InlineData("height:1px", "", true, "height:100%;display:grid", "")]
    [InlineData("height:1px", "", true, "height:100%;" + Column, "flex:1")]
    [InlineData("height:1px", "", true, "height:100%;" + Column, "", "height:100%;display:inline-block")]
    [InlineData("height:1px", "", true, "height:100%", Column + "height:100px")]
    [InlineData("height:1px", "", true, "height:100%", Column + "height:100px;flex-wrap:wrap")]
    [InlineData("height:1px", "", true, "height:100%", Column + "height:100px", "flex:1")]
    [InlineData("", "height:1px", false, "height:100%")]
    [InlineData("", "height:1px", false, "min-height:100%;display:flex", Column, "flex:1")]
    public void A_Nest_Is_Not_Twice_The_Work_Per_Level(
        string table, string cell, bool areBesideTallerCells, params string[] between) =>
        AssertGrows(4.5, levels => Nest(table, cell, between, levels, areBesideTallerCells));

    /// <summary>
    /// Inline tables, and tables in inline flex containers, take up to ten times the work. The height of a cell or a flex item
    /// around goes by what is in their cells. So these are laid out for good in the first layout of that, but not in one that is
    /// part of the first layout of another.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:inline-table;height:1px", "", true, "height:100%")]
    [InlineData("display:inline-table", "height:1px", false, "height:100%")]
    [InlineData("height:1px", "", true, "height:100%;display:inline-flex")]
    [InlineData("", "height:1px", true, "min-height:100%;display:inline-flex")]
    [InlineData("height:1px", "", true, "height:100%;display:inline-flex;flex-direction:column")]
    public void A_Nest_Of_Inline_Tables_Is_Not_Twice_The_Work_Per_Level(
        string table, string cell, bool areBesideTallerCells, params string[] between) =>
        AssertGrows(10, levels => Nest(table, cell, between, levels, areBesideTallerCells));

    /// <summary>
    /// What is in a cell that awaits its row is laid out for that and at the height of the row, but the latter only in the last
    /// layout of the boxes around. There is another before that for a column that stretches an item with an inline table, for a
    /// cell around a grid or an inline block, and for an item that a row stretches around something that refers to its height, but
    /// not for a positioned box that goes by the height of the block it is in.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(2, "", "")]
    [InlineData(3, "display:inline-table", Column, "")]
    [InlineData(2, "", "position:relative;height:100px", "position:absolute;bottom:0")]
    [InlineData(3, "", "display:table;height:200px", "display:table-row", "display:table-cell", "display:grid;height:100%", "")]
    [InlineData(3, "", "display:table;height:200px", "display:table-row", "display:table-cell", "display:inline-block;height:100%")]
    [InlineData(3, "", "display:flex", "", "height:100%")]
    public void What_Is_In_A_Cell_Is_Not_Laid_Out_For_Nothing(int times, string table, params string[] around)
    {
        Assert.Equal(times * 10, BoxesLaidOut(WithBlocks(10), _ => { }) - BoxesLaidOut(WithBlocks(0), _ => { }));

        Action<CssBox> WithBlocks(int blocks) => In(around, TableOf("height:1px;" + table,
            Cell("", Item("height:100%", [.. Enumerable.Repeat(Item("width:9px;height:1px"), blocks)])),
            Cell("", Item("width:5px;height:60px"))));
    }

    /// <summary>
    /// The baseline of an inline table, and that of an inline flex or grid container around a table, is the one of the first
    /// line in it, which is below a box that fills half of the row. So the cell is laid out for good before the line that the
    /// table is on is aligned. An inline-block stands on its bottom, whatever line is in a table in it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("inline-table", 67.2, 0, "18,7.2 13x60({0})")]
    [InlineData("inline-flex", 67.2, 0, "18,7.2 13x60(18,7.2 13x60({0}))")]
    [InlineData("inline-grid", 67.2, 0, "18,7.2 13x60(18,7.2 13x60({0}))")]
    [InlineData("inline-block", 63.2, 10, "18,0 13x60(18,0 13x60({0}))")]
    public void A_Table_Is_On_A_Line_By_What_Is_In_It(string display, double line, int boxTop, string places)
    {
        string size = FormattableString.Invariant($"0,0 31x{line}");
        string cells = display == "inline-block"
            ? "18,0 8x60(18,0 8x30 18,30 8x16) 26,0 5x60(26,0 5x60)"
            : "18,7.2 8x60(18,7.2 8x30 18,37.2 8x16) 26,7.2 5x60(26,7.2 5x60)";

        var table = TableOf("height:1px" + (display == "inline-table" ? ";display:inline-table" : ""),
            Cell("vertical-align:baseline", Item("height:50%"), Item("", Text)), Cell("", Item("width:5px;height:60px")));

        AssertPlaces($"{size}({size}(0,0 7x0 {size}(8,{boxTop} 10x50 {string.Format(places, cells)})))",
            Table("height:1px", All(Half, Item("", Text, Item("display:inline-block;width:10px;height:50px"),
                display == "inline-table" ? table : Item("display:" + display, table)))));
    }

    /// <summary>
    /// The same in an item that a column measures before it flexes it. The line was 167.2px tall, and left no room for the
    /// second item.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(40, "117.2", "0,117.2 800x0")]
    [InlineData(150, "141", "0,141 800x9")]
    public void An_Inline_Table_In_A_Flex_Item_Is_On_Its_Line_By_What_Is_In_It(int height, string item, string next) =>
        AssertPlaces($"0,0 800x{height}(0,0 800x{item}(8,0 10x80 18,17.2 8x100(18,17.2 8x100(18,17.2 8x50))) {next})",
            Item($"{Column}height:{height}px", Item("flex:1", Text, Item("display:inline-block;width:10px;height:80px"),
                TableOf("display:inline-table;height:100px", Cell("vertical-align:baseline", Item("height:50%"), Text))),
                Item("height:9px")));

    /// <summary>
    /// The height of a cell goes by that, too, also in the first layout of the flex item that the whole is in.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void The_Height_Of_A_Cell_Goes_By_The_Text_In_An_Inline_Table()
    {
        const string baseline = "vertical-align:baseline", places = "0,0 8x90(0,0 8x90(0,0 8x60 0,60 8x45))";
        var table = TableOf("height:90px", Cell(baseline, Item("height:60px"), Item("height:50%"), Text));

        AssertPlaces($"0,0 8x121(0,0 8x121(0,0 8x121(0,0 8x121({places}))))",
            TableOf("", Cell("height:1px", TableOf("display:inline-table;height:100%", Cell(baseline, table)))));

        AssertPlaces($"0,0 80x121(0,0 80x121(0,0 80x121(0,0 80x121(0,0 8x121(0,0 8x121(0,0 8x90({places})))))))",
            TableOf("", Cell("", Item("display:flex", Item("width:80px", TableOf("height:1px;min-height:100%",
                Cell("", Item("display:inline-flex;min-height:100%", table))))))));
    }

    /// <summary>
    /// In a first layout that is part of another, a cell in an inline flex container is left to the next layout of the box
    /// around that. There is one then, though the row of the cell in between is no taller than its content.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Cell_That_Is_Left_To_A_Later_Layout_Gets_One() =>
        AssertPlaces("0,0 800x190(0,0 19x190(0,0 19x190(0,0 19x190(0,0 19x190(0,0 19x190(0,0 19x190(0,0 19x190("
                + $"0,0 14x190(0,0 14x60({InnerPlaces})) 14,0 5x190(14,0 5x190)))))))))",
            Item("display:flex", Table("", Table("height:90px", Item("height:100%",
                Item("display:inline-flex;vertical-align:top", Table("",
                    Item("display:inline-flex;vertical-align:top", Inner), Item("width:5px;height:190px"))))))));

    /// <summary>
    /// So does one in an item, whether its container would have laid that out again without it or not, as an item with
    /// <c>flex: 1</c> that is no shorter than its content.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("0,0 800x40(0,0 800x60({0}))", Column + "height:40px", "flex:1")]
    [InlineData("0,0 800x40({0})", Column + "height:40px;align-items:flex-start")]
    [InlineData("0,0 800x300(0,0 800x300({0}))", Column + "height:300px", "flex:1")]
    [InlineData("0,0 800x100(0,0 14x100(0,0 14x100({0})))", "display:flex;height:100px", Column, "flex:1")]
    [InlineData("0,0 800x60(0,0 800x60({0}))", "display:grid", "")]
    [InlineData("0,0 800x100(0,0 800x50({0}))", "display:grid;grid-template-rows:100px", "height:50%")]
    public void What_Fills_A_Cell_In_An_Item_Is_As_Tall_As_It(string places, params string[] around) =>
        AssertPlaces(string.Format(places, InnerPlaces), In(around, Inner));

    /// <summary>
    /// What is in columns with a height is left out of the first layouts of an item around the table that they are in, and laid
    /// out for that item. So is a cell in the inner one, and not for the inner one, which has its height by then.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Cell_In_Columns_In_A_Cell_Is_Laid_Out_For_The_Item_Around()
    {
        AssertPlaces($"0,0 800x70(0,0 14x70(0,0 14x70(0,0 14x70(0,0 14x70({InnerPlaces})))))",
            Item("display:flex", Table("", Item(Column + "height:70px", Item(Column + "height:200px", Inner)))));

        AssertPlaces("0,0 800x30(0,4 9x30(0,4 9x30(0,4 9x30(0,4 9x30(0,4 9x30(0,4 3x3 0,4 9x30))))))",
            Item("display:flex", TableOf("position:relative;top:4px", Cell("", Item(Column + "height:30px", TableOf("height:90px",
                Cell("", Item("position:absolute;top:0;width:3px;height:3px"), Item("height:100%;width:9px"))))))));
    }

    /// <summary>
    /// What is in a column does not wait for a cell, as only a flex container comes back to it: this cell is no taller than its
    /// content, and is not laid out again.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Column_Does_Not_Wait_For_A_Cell() =>
        AssertPlaces("0,0 9x30(0,0 9x30(0,0 7x0 0,0 9x30(0,0 9x10 0,20 9x10)))",
            Table("height:1px", All(Half, Item(Column + "height:30px",
                Item("width:9px;height:10px"), Item("width:9px;height:10px;margin-top:auto")))));

    /// <summary>
    /// A positioned box in a link is laid out once the lines that the link is on are aligned. The flex containers and the
    /// tables in between are done with then, and what is in the box is not left to them: here, the last box in a column with
    /// <c>margin-top: auto</c>, and one that fills its cell.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Nothing_In_A_Positioned_Box_In_A_Link_Is_Left_To_Another_Layout()
    {
        AssertPlaces("0,0 800x40(0,0 60x40(0,0 60x40(0,0 20x40(0,0 50x80(0,0 50x80(0,0 30x80(0,0 10x10 0,70 10x10)))) 20,0 10x40)))",
            InALink(Item("display:flex;width:60px", Item("width:20px", Item("position:absolute;top:0;left:0;width:50px",
                Item("display:flex;height:80px", Item(Column + "width:30px",
                    Item("width:10px;height:10px"), Item("width:10px;height:10px;margin-top:auto"))))),
                Item("width:10px;height:40px"))));

        AssertPlaces($"0,0 800x30(0,0 20x30(0,0 20x30(0,0 20x30(0,0 20x30 0,0 14x60({InnerPlaces})))))",
            InALink(TableOf("", Cell("", Item("width:20px;height:30px"), Item("position:absolute;top:0;left:0", Inner)))));

        static Action<CssBox> InALink(Action<CssBox> content) =>
            Item("", Item("display:inline;position:relative", Item("display:inline-flex;vertical-align:top", content)));
    }

    /// <summary>
    /// Tables in each other, <paramref name="levels"/> of them, each in the boxes <paramref name="between"/> in a cell.
    /// </summary>
    private static Action<CssBox> Nest(string table, string cell, string[] between, int levels, bool areBesideTallerCells) =>
        levels == 0 ? Item("width:10px;height:10px") : TableOf(table,
            areBesideTallerCells ? Cell("", Item($"width:5px;height:{30 + 100 * levels}px")) : All(),
            Cell(cell, In(between, Nest(table, cell, between, levels - 1, areBesideTallerCells))));

    /// <summary>Asserts that ten tables take at most so many <paramref name="times"/> the work of five.</summary>
    private static void AssertGrows(double times, Func<int, Action<CssBox>> nest)
    {
        long five = BoxesLaidOut(nest(5), AssertFillTheirCells), ten = BoxesLaidOut(nest(10), AssertFillTheirCells);
        Assert.True(ten <= times * five, $"{five} boxes laid out for 5 tables, {ten} for 10");
    }

    /// <summary><paramref name="content"/> in a box with the first of <paramref name="styles"/>, around one with the next.</summary>
    private static Action<CssBox> In(string[] styles, Action<CssBox> content) =>
        styles.Reverse().Aggregate(content, (inner, style) => Item(style, inner));

    /// <summary>All of <paramref name="content"/>, one after the other.</summary>
    private static Action<CssBox> All(params Action<CssBox>[] content) => parent =>
    {
        foreach (var add in content)
            add(parent);
    };

    /// <summary>A table with each of <paramref name="content"/> in a cell of its own, beside each other.</summary>
    private static Action<CssBox> Table(string style, params Action<CssBox>[] content) =>
        TableOf(style, [.. content.Select(item => Cell("", item))]);

    /// <summary>A table with <paramref name="cells"/> beside each other, which are aligned at the top.</summary>
    private static Action<CssBox> TableOf(string style, params Action<CssBox>[] cells) =>
        Item("display:table;" + style, Item("display:table-row", cells));

    private static Action<CssBox> Cell(string style, params Action<CssBox>[] content) =>
        Item("display:table-cell;vertical-align:top;" + style, content);

    /// <summary>
    /// How many boxes the first layout of a page with <paramref name="content"/> lays out, which
    /// <paramref name="check"/> gets after that.
    /// </summary>
    private static long BoxesLaidOut(Action<CssBox> content, Action<CssBox> check)
    {
        var page = new LayoutTestPage("800px");
        content(page.Block);

        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;

        try
        {
            page.Layout();
            check(page.Block);
            page.AssertNothingWaits();
            return LayoutWorkTrace.Counts()[LayoutWorkTrace.Counters.BoxesLaidOut];
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }

    private static void AssertFillTheirCells(CssBox box)
    {
        foreach (var child in box.Boxes)
        {
            if (box.Display == CssConstants.TableCell && child.Height == "100%")
                Assert.Equal(box.Size.Height, child.Size.Height, 1);

            AssertFillTheirCells(child);
        }
    }
}
