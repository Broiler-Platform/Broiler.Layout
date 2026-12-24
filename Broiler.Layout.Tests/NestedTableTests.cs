using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// What is in a cell, and refers to the height of its row, is laid out for that only once the boxes around the table that
/// may be laid out again themselves are done. It is in its place all the same.
/// </summary>
/// <remarks>
/// <para>
/// It was laid out for that in every layout of its table. In a nest of tables with a height, that was twice as often with
/// every level.
/// </para>
/// <para>
/// All places are measured in Chromium 159, and asserted after a second layout, too. The cells are aligned at the top.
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

    /// <summary>
    /// Ten tables with a height, each in a cell of the one around it and beside a taller one, take about four times the work
    /// of five, and not 32 times as much or more. What fills a cell is as tall as the cell at every level.
    /// </summary>
    /// <param name="between">The boxes that each table is in, in its cell.</param>
    [Theory(Timeout = 600000)]
    [InlineData("height:100%")]
    [InlineData("height:100%;overflow:auto")]
    [InlineData("height:100%;position:relative")]
    [InlineData("height:100%;position:relative;top:3px")]
    [InlineData("height:100%;float:left")]
    [InlineData("height:100%;display:inline-block")]
    [InlineData("height:100%;display:list-item")]
    [InlineData("height:100%;display:flex")]
    [InlineData("height:100%;display:flex", "flex:1")]
    [InlineData("height:100%;display:flex;flex-wrap:wrap", "height:100%")]
    [InlineData("height:100%;display:grid")]
    [InlineData("height:100%;display:grid", "")]
    [InlineData("height:100%;" + Column)]
    [InlineData("height:100%;" + Column, "flex:1")]
    [InlineData("height:100%;" + Column, "", "height:100%;display:inline-block")]
    [InlineData("height:100%", Column + "height:100px")]
    [InlineData("height:100%;position:relative;top:3px", Column + "height:100px")]
    [InlineData("height:100%", Column + "height:100px;flex-wrap:wrap")]
    [InlineData("height:100%", Column + "height:100px", "flex:1")]
    public void A_Nest_Is_Not_Twice_The_Work_Per_Level(params string[] between) =>
        AssertGrows(4.5, levels => Nest("height:1px", "", between, levels, areBesideTallerCells: true));

    /// <summary>
    /// The same for a row around a column with a growing item, and for tables by themselves in cells with a height of their
    /// own, with up to six times the work.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:1px", "", true, "height:100%;display:flex", Column, "flex:1")]
    [InlineData("height:1px", "", true, "min-height:100%;display:flex", Column, "flex:1")]
    [InlineData("", "height:1px", false, "min-height:100%;display:flex", Column, "flex:1")]
    [InlineData("", "height:1px", false, "height:100%")]
    [InlineData("", "height:1px;position:relative;top:3px", false, "height:100%")]
    [InlineData("", "height:1px;position:relative;top:3px", false, "height:100%;display:flex", "display:flex")]
    public void Another_Nest_Is_Not_Twice_The_Work_Per_Level(
        string table, string cell, bool areBesideTallerCells, params string[] between) =>
        AssertGrows(6, levels => Nest(table, cell, between, levels, areBesideTallerCells));

    /// <summary>
    /// And for inline tables and tables in inline flex containers, with up to twelve times the work. What is in their cells
    /// cannot wait for a cell or a flex item around, whose height goes by it. So it is finished in the first layouts of two of
    /// those in one another, but not in more.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:inline-table;height:1px", "", true, "height:100%")]
    [InlineData("display:inline-table", "height:1px", false, "height:100%")]
    [InlineData("height:1px", "", true, "height:100%;display:inline-flex")]
    [InlineData("", "height:1px", true, "min-height:100%;display:inline-flex")]
    [InlineData("height:1px", "", true, "height:100%;display:inline-flex;flex-direction:column")]
    [InlineData("display:inline-table;height:1px", "", true, "display:flex", Column, "flex:1")]
    public void A_Nest_Of_Inline_Tables_Is_Not_Twice_The_Work_Per_Level(
        string table, string cell, bool areBesideTallerCells, params string[] between) =>
        AssertGrows(12, levels => Nest(table, cell, between, levels, areBesideTallerCells));

    /// <summary>
    /// What is in a cell that awaits its row is laid out for that and at the height of the row, but the latter only in the last
    /// layout of the boxes around. There is another before that for a column that stretches an item with an inline table, for a
    /// positioned box that goes by the height of the block it is in, and for a cell around a grid that its row makes taller.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(2, "", "")]
    [InlineData(3, "display:inline-table", Column, "")]
    [InlineData(3, "", "position:relative;height:100px", "position:absolute;bottom:0")]
    [InlineData(3, "", "display:table;height:200px", "display:table-row", "display:table-cell", "display:grid;height:100%", "")]
    [InlineData(2, "", "display:table;height:1px", "display:table-row", "display:table-cell", "display:grid;height:100%", "")]
    public void What_Is_In_A_Cell_Is_Not_Laid_Out_For_Nothing(int times, string table, params string[] around)
    {
        Assert.Equal(times * 10, BoxesLaidOut(WithBlocks(10), _ => { }) - BoxesLaidOut(WithBlocks(0), _ => { }));

        Action<CssBox> WithBlocks(int blocks) => In(around, TableOf("height:1px;" + table,
            Cell("", Item("height:100%", [.. Enumerable.Repeat(Item("width:9px;height:1px"), blocks)])),
            Cell("", Item("width:5px;height:60px"))));
    }

    /// <summary>
    /// The line that an inline table is on goes by where the text in it is, below a box that is as tall as half of the inner
    /// table. So does the height of the cell around, also in the first layout of the flex item that the whole is in.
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
    /// In more than two boxes that may be laid out again, a cell in an inline flex container is left to the next layout of the
    /// inner one. There is one, then, though the row of the cell in between is no taller than its content.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Cell_That_Is_Left_To_A_Later_Layout_Gets_One() =>
        AssertPlaces("0,0 800x190(0,0 19x190(0,0 19x190(0,0 19x190(0,0 19x190(0,0 19x190(0,0 19x190(0,0 19x190("
                + $"0,0 14x190(0,0 14x60({InnerPlaces})) 14,0 5x190(14,0 5x190)))))))))",
            Item("display:flex", Table("", Table("height:90px", Item("height:100%",
                Item("display:inline-flex;vertical-align:top", Table("",
                    Item("display:inline-flex;vertical-align:top", Inner), Item("width:5px;height:190px"))))))));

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

    /// <summary>
    /// The outer cell is not laid out again, as its row does not make it taller, and finishes the one in it where that is.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("0,0 14x60(0,0 14x60(0,0 7x0 {0}))")]
    [InlineData("0,0 14x60(0,0 14x60(0,0 7x0 0,0 14x60(0,0 14x60({0}))))", Column + "align-items:flex-start", "")]
    [InlineData("0,0 14x20(0,0 14x20(0,0 7x0 0,0 14x20(0,0 14x20(0,0 14x60({0})))))",
        "display:flex;height:20px", Column, "flex:1")]
    public void A_Cell_Is_Finished_In_One_That_Keeps_Its_Height(string places, params string[] between) =>
        AssertPlaces(string.Format(places, InnerPlaces), Table("height:1px", All(Half, In(between, Inner))));

    /// <summary>
    /// The cell between the two has nothing in it that refers to its own height, and leaves the inner one to the outer.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Cell_Is_Finished_Two_Tables_Down() =>
        AssertPlaces($"0,0 14x60(0,0 14x60(0,0 7x0 0,0 14x60(0,0 14x60({InnerPlaces}))))",
            Table("height:1px", All(Half, Table("", Inner))));

    /// <summary>
    /// A column does not lay an item out again that is as tall as the column makes it: here, one that is no shorter than
    /// what is in it. The box that fills its row was 0px tall in the first of these, and in the second.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("0,0 800x40(0,0 800x60({0}))", Column + "height:40px", "flex:1")]
    [InlineData("0,0 800x40(0,0 14x60(0,0 14x60(0,0 14x60({0}))))",
        Column + "height:40px;align-items:flex-start", "flex:1", "float:left", "")]
    [InlineData("0,0 800x40({0})", Column + "height:40px;align-items:flex-start")]
    [InlineData("0,0 800x60(0,0 800x60({0}))", Column, "flex:1")]
    [InlineData("0,0 800x300(0,0 800x300({0}))", Column + "height:300px", "flex:1")]
    [InlineData("0,0 800x100(0,0 14x100(0,0 14x100({0})))", "display:flex;height:100px", Column, "flex:1")]
    public void A_Cell_Is_Finished_In_A_Flex_Item(string places, params string[] around) =>
        AssertPlaces(string.Format(places, InnerPlaces), In(around, Inner));

    /// <summary>
    /// Neither does a grid, unless the height of the row is another than that of the item. Nor does it do so for the cell:
    /// what else is in the item is laid out once.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("0,0 800x60(0,0 100x60({0}))", "display:grid;grid-template-columns:100px", "")]
    [InlineData("0,0 800x100(0,0 800x50({0}))", "display:grid;grid-template-rows:100px", "height:50%")]
    [InlineData("0,0 800x60(0,0 800x60(0,0 800x60({0})))", "display:grid", "display:grid", "")]
    [InlineData("0,0 800x60(0,0 800x60(0,0 800x60({0})))", "display:grid", Column, "")]
    [InlineData("0,0 800x100(0,0 800x60({0}))", Column + "flex-wrap:wrap;height:100px", "")]
    [InlineData("0,0 800x100(0,0 14x60({0}))", Column + "flex-wrap:wrap;height:100px;align-content:flex-start", "")]
    public void A_Cell_Is_Finished_In_A_Grid_Item(string places, params string[] around) =>
        AssertPlaces(string.Format(places, InnerPlaces), In(around, Inner));

    [Theory(Timeout = 600000)]
    [InlineData("display:grid")]
    [InlineData(Column + "flex-wrap:wrap;height:100px;align-content:flex-start")]
    public void An_Item_Is_Not_Laid_Out_Again_For_A_Cell(string container)
    {
        Assert.Equal(10, BoxesLaidOut(WithBlocks(10), _ => { }) - BoxesLaidOut(WithBlocks(0), _ => { }));

        Action<CssBox> WithBlocks(int blocks) =>
            Item(container, Item("", All([.. Enumerable.Repeat(Item("width:9px;height:1px"), blocks)]), Inner));
    }

    /// <summary>
    /// So is one in a cell that is only finished then itself. It does not wait for the item once more, which is done, nor does
    /// what is in it. And so is one in a column with a height in a cell, which has left out what is in it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Cell_Is_Finished_Two_Tables_Down_In_A_Flex_Item()
    {
        AssertPlaces("0,0 800x40(0,0 800x60(0,0 19x60("
                + "0,0 14x60(0,0 14x30(0,0 14x20(0,0 9x20(0,0 9x20) 9,0 5x20(9,0 5x20)))) 14,0 5x60(14,0 5x60))))",
            Item(Column + "height:40px", Item("flex:1", Table("height:1px",
                Item("height:50%", Table("height:1px", Item("height:100%;width:9px"), Item("width:5px;height:20px"))),
                Item("width:5px;height:60px")))));

        AssertPlaces("0,0 800x100(0,0 19x100(0,0 19x100("
                + $"0,0 14x100(0,0 14x100(0,0 14x60(0,0 14x60({InnerPlaces})))) 14,0 5x100(14,0 5x100))))",
            Item("display:flex", Item(Column, Table("height:1px",
                Item("height:100%", Table("", Inner)), Item("width:5px;height:100px")))));

        AssertPlaces("0,0 800x30(0,0 14x70(0,0 14x70(0,0 14x70("
                + "0,0 7x35 0,35 14x20(0,35 9x20(0,35 9x20(0,35 9x20)) 9,35 5x20(9,35 5x20))))))",
            Item(Column + "height:30px;align-items:flex-start", Item("flex:1", TableOf("", Cell("height:70px", Half, TableOf("",
                Cell("height:1px", Item(Column + "height:100%", Item("flex:1;width:9px"))),
                Cell("", Item("width:5px;height:20px"))))))));

        AssertPlaces($"0,0 800x40(0,0 14x80(0,0 14x80(0,0 14x80(0,0 14x80(0,0 14x70({InnerPlaces}) 0,70 3x10)))))",
            Item(Column + "align-items:flex-start;height:40px", Item("flex:1",
                Table("", Item(Column + "height:80px", Item("flex:1", Inner), Item("height:10px;width:3px"))))));

        AssertPlaces($"0,0 800x30(0,0 14x30(0,0 14x30(0,0 14x30(0,0 14x30(0,0 14x30({InnerPlaces}))))))",
            Item("display:flex", Item(Column, Item("flex:1",
                Table("", Item(Column + "height:30px;align-items:flex-start", Inner))))));
    }

    /// <summary>
    /// The columns and the grid in a cell that is finished late are laid out for good. It is no item of the column around its
    /// table, which would lay it out once more: the inner of the two columns had no gap between its boxes.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Nothing_In_A_Cell_That_Has_Waited_Is_Left_To_Another_Layout()
    {
        AssertPlaces("0,0 800x40(0,0 800x60(0,0 14x60(0,0 9x60(0,0 9x60(0,0 9x20(0,0 9x5 0,15 9x5))) 9,0 5x60(9,0 5x60))))",
            Item(Column + "height:40px", Item("flex:1", Table("height:1px",
                Item(Column + "height:100%;align-items:flex-start",
                    Item(Column + "row-gap:10px", Item("width:9px;height:5px"), Item("width:9px;height:5px"))),
                Item("width:5px;height:60px")))));

        AssertPlaces("0,0 800x40(0,0 800x60(0,0 14x60(0,0 9x60(0,0 9x30(0,0 9x30(0,0 9x30)) 0,30 7x30) 9,0 5x60(9,0 5x60))))",
            Item(Column + "height:40px", Item("flex:1", TableOf("height:1px",
                Cell("", Item("display:grid", Item("", Item("width:9px;height:30px"))), Half),
                Cell("", Item("width:5px;height:60px"))))));
    }

    /// <summary>
    /// The baseline of an inline table, and that of an inline flex or grid container around a table, is the one of the first
    /// line in it, which is below a box that fills half of the row. So the table is finished before the line that it is on is
    /// aligned. An inline-block stands on its bottom, whatever line is in a table in it.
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
    /// A box that goes by the lines in it in another way is laid out in a cell that awaits its row as it is outside of one:
    /// where it cuts them into columns or turns them. So is one that counts its lines, which leaves out those in a table, and
    /// a grid that aligns its items by their baselines, which it only estimates. Not all of these are as in Chromium.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:grid;grid-template-columns:100px 100px;align-items:baseline")]
    [InlineData("columns:2;column-gap:0;height:40px")]
    [InlineData("display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:1;overflow:hidden")]
    [InlineData("writing-mode:vertical-rl;height:100px")]
    public void A_Box_That_Goes_By_Its_Lines_Is_As_Outside_Of_A_Cell(string style)
    {
        CssBox? alone = null, inACell = null;
        var page = new LayoutTestPage("800px");
        Box(box => alone = box)(page.Block);
        page.Layout();

        page = new LayoutTestPage("800px");
        Table("height:1px", All(Half, Box(box => inACell = box)))(page.Block);
        page.Layout();

        Assert.Equal(PlacesOnThePage(alone!), PlacesOnThePage(inACell!));

        Action<CssBox> Box(Action<CssBox> result) => Item("width:200px;" + style, result,
            TableOf("height:1px;writing-mode:horizontal-tb",
                Cell("", Item("height:50%"), Item("", Text)), Cell("", Item("width:5px;height:60px"))),
            Item("", Text));
    }

    /// <summary>The box in the inner cell is as tall as half of its row, and at its bottom.</summary>
    [Fact(Timeout = 600000)]
    public void A_Cell_That_Has_Waited_Aligns_Its_Content() =>
        AssertPlaces("0,0 14x60(0,0 14x60(0,0 7x0 0,0 14x60(0,0 9x60(0,30 9x30) 9,0 5x60(9,0 5x60))))",
            Table("height:1px", All(Half, TableOf("height:1px",
                Cell("vertical-align:bottom", Item("height:50%;width:9px")), Cell("", Item("width:5px;height:60px"))))));

    /// <summary>
    /// A positioned box in the inner cell is at the top of the outer one, or of a block between the two, and as tall as half
    /// of it. It does not go along with the box that it is in, which <c>align-content</c> moves down.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position:relative", "", "0,0 14x60(0,0 14x60(0,0 7x0 0,0 14x60({0})))")]
    [InlineData("", "position:relative", "0,0 14x60(0,0 14x60(0,0 7x0 0,0 14x60({0})))")]
    public void A_Positioned_Box_In_A_Cell_That_Has_Waited_Is_In_Its_Place(string outer, string between, string places) =>
        AssertPlaces(string.Format(places, "0,0 14x60(0,0 9x60(0,0 9x60(0,50 9x10(0,0 3x30))) 9,0 5x60(9,0 5x60))"),
            TableOf("height:1px", Cell(outer, Half, Item(between, Table("height:1px",
                Item("height:100%;align-content:end",
                    Item("width:9px;height:10px", Item("position:absolute;top:0;height:50%;width:3px"))),
                Item("width:5px;height:60px"))))));

    /// <summary>
    /// A table in such a box, which is laid out once more for the block around the inner cell, does not wait for the flex item
    /// again that the cell has waited for.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Table_In_A_Positioned_Box_In_A_Cell_That_Has_Waited_Is_Finished() =>
        AssertPlaces("0,0 800x100(0,0 12x100(0,0 12x100(0,0 12x100("
                + "0,0 7x100(0,40 14x60(0,40 14x60(0,40 9x60(0,40 9x60) 9,40 5x60(9,40 5x60))) 0,0 7x50) 7,0 5x100(7,0 5x100)))))",
            Item("display:flex", Item("display:flex", Item("position:relative", TableOf("",
                Cell("height:1px", Item("position:absolute;bottom:0", Inner), Half), Cell("", Item("width:5px;height:100px")))))));

    /// <summary>
    /// The same for a table that is the item, in a column that its row has not stretched. The column has been through with it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Table_In_A_Positioned_Box_In_A_Table_That_Is_An_Item_Is_Finished() =>
        AssertPlaces("0,0 800x160(0,0 12x160(0,0 12x160("
                + "0,0 7x160(0,0 7x160 0,90 9x70(0,90 9x70(0,90 9x70(0,90 9x70)))) 7,0 5x160(7,0 5x160))))",
            Item("display:flex", Item(Column, TableOf("height:90px;position:relative",
                Cell("", Item("height:100%;width:7px"),
                    Item("position:absolute;bottom:0", TableOf("", Cell("height:70px", Item("height:100%;width:9px"))))),
                Cell("", Item("width:5px;height:160px"))))));

    /// <summary>
    /// A positioned box is laid out again for the height of the block that it is placed by, unless that turns out to have none.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Table_In_A_Positioned_Box_Is_Finished_In_A_Block_Without_A_Height() =>
        AssertPlaces("0,0 800x0(0,-60 14x60(0,-60 14x60(0,-60 9x60(0,-60 9x60) 9,-60 5x60(9,-60 5x60))))",
            Item("position:relative", Item("position:absolute;bottom:0", Inner)));

    /// <summary>
    /// A positioned box in a link is laid out once the lines that the link is on are aligned. The flex containers and the
    /// tables in between are done with then, and what is in the box does not wait for them: here, the last box in a column
    /// with <c>margin-top: auto</c>, and one that fills its cell.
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
    /// Such a box is laid out with the inner cell, once more with that when it is finished, and for the height of the block
    /// around it, but not for that in between.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Positioned_Box_In_A_Cell_That_Waits_Is_Not_Laid_Out_For_Nothing()
    {
        Assert.Equal(3 * 10, BoxesLaidOut(WithBlocks(10), _ => { }) - BoxesLaidOut(WithBlocks(0), _ => { }));

        static Action<CssBox> WithBlocks(int blocks) =>
            Table("height:1px", All(Half, Item("position:relative", TableOf("height:1px",
                Cell("", Item("height:100%;width:9px"),
                    Item("position:absolute;bottom:0;height:50%", [.. Enumerable.Repeat(Item("height:1px"), blocks)])),
                Cell("", Item("width:5px;height:60px"))))));
    }

    /// <summary>
    /// The content of the inner cell is taller than the cell, which stays as tall as its row. So the box at its bottom is 51px
    /// down, and not 71px.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Positioned_Box_Goes_By_The_Height_Of_The_Cell_That_Has_Waited() =>
        AssertPlaces("0,0 14x60(0,0 14x60(0,0 7x0 0,0 14x60(0,0 9x60(0,0 9x60 0,60 9x20 0,51 3x9) 9,0 5x60(9,0 5x60))))",
            Table("height:1px", All(Half, TableOf("height:1px",
                Cell("position:relative", Item("height:100%;width:9px"), Item("height:20px"),
                    Item("position:absolute;bottom:0;width:3px;height:9px")),
                Cell("", Item("width:5px;height:60px"))))));

    /// <summary>
    /// A relative offset moves a table with all that is in it: also a positioned box that stands below the one before it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position:relative;top:4px", "", "0,4 14x60(0,4 14x60({0}))")]
    [InlineData("", "position:relative;top:4px", "0,0 14x60(0,4 14x60({0}))")]
    public void A_Cell_Moves_With_The_Boxes_Around_Its_Table(string between, string table, string places) =>
        AssertPlaces($"0,0 14x60(0,0 14x60(0,0 7x0 {string.Format(places, "0,4 9x60(0,4 9x60 0,64 3x30) 9,4 5x60(9,4 5x60)")}))",
            Table("height:1px", All(Half, Item(between, TableOf("height:1px;" + table,
                Cell("", Item("height:100%;width:9px"), Item("position:absolute;height:50%;width:3px")),
                Cell("", Item("width:5px;height:60px")))))));

    /// <summary>The same for the offset of a column that its row does not make any taller.</summary>
    [Fact(Timeout = 600000)]
    public void A_Cell_Moves_With_The_Column_Around_Its_Table() =>
        AssertPlaces("0,0 800x60(0,4 14x60(0,4 14x60(0,4 14x60(0,4 9x60(0,4 9x60) 9,4 5x60(9,4 5x60)))))",
            Item("display:flex", Item(Column + "position:relative;top:4px", Item("flex:1", Inner))));

    /// <summary>
    /// The marker of a list item is beside its first line, which is in a table in it, below a box that fills half of the row.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void The_Marker_Of_A_List_Item_Is_Beside_A_Line_In_A_Cell_That_Has_Waited()
    {
        var page = new LayoutTestPage("800px");
        CssBox? item = null, text = null;

        Table("height:1px", All(Half, Item("display:list-item;margin-left:20px", box => item = box,
            Table("height:1px", All(Item("height:50%"), box => text = Words(box, "x")), Item("width:5px;height:60px")))))(page.Block);

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal(30, text!.Words[0].Top, 1);
            Assert.Equal(30, item!.ListItemMarkerBox!.Words[0].Top, 1);
        }
    }

    /// <summary>
    /// What is in a column with a height is laid out where a table around it has moved by then, and so is a cell in that.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Cell_In_A_Column_That_Has_Waited_Is_Where_The_Table_Around_It_Has_Moved() =>
        AssertPlaces("0,0 800x30(0,4 9x30(0,4 9x30(0,4 9x30(0,4 9x30(0,4 9x30(0,4 3x3 0,4 9x30))))))",
            Item("display:flex", TableOf("position:relative;top:4px", Cell("", Item(Column + "height:30px", TableOf("height:90px",
                Cell("", Item("position:absolute;top:0;width:3px;height:3px"), Item("height:100%;width:9px"))))))));

    /// <summary>
    /// It does not wait for a cell, as only a flex container comes back to it: this cell is no taller than its content, and is
    /// not laid out again.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Column_Does_Not_Wait_For_A_Cell() =>
        AssertPlaces("0,0 9x30(0,0 9x30(0,0 7x0 0,0 9x30(0,0 9x10 0,20 9x10)))",
            Table("height:1px", All(Half, Item(Column + "height:30px",
                Item("width:9px;height:10px"), Item("width:9px;height:10px;margin-top:auto")))));

    private static readonly Action<CssBox> Text = box => Words(box, "x");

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

    /// <summary>A table with <paramref name="cells"/> beside each other.</summary>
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
