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
    [InlineData("height:100%", Column + "height:100px;flex-wrap:wrap")]
    [InlineData("height:100%", Column + "height:100px", "flex:1")]
    public void A_Nest_Is_Not_Twice_The_Work_Per_Level(params string[] between) =>
        AssertGrows(4.5, levels => Nest("height:1px", "", between, levels, areBesideTallerCells: true));

    /// <summary>
    /// The same for a row around a column with a growing item, and for tables by themselves in cells with a height of their
    /// own, with up to six times the work. Such cells are sure to be laid out again, and what is in a cell in them is not
    /// before that, even where it cannot wait for one of them, as in an inline table.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:1px", "", true, "height:100%;display:flex", Column, "flex:1")]
    [InlineData("", "height:1px", false, "min-height:100%;display:flex", Column, "flex:1")]
    [InlineData("", "height:1px", false, "height:100%")]
    [InlineData("display:inline-table", "height:1px", false, "height:100%")]
    [InlineData("", "height:1px;position:relative;top:3px", false, "height:100%")]
    [InlineData("", "height:1px;position:relative;top:3px", false, "height:100%;display:flex", "display:flex")]
    public void Another_Nest_Is_Not_Twice_The_Work_Per_Level(
        string table, string cell, bool areBesideTallerCells, params string[] between) =>
        AssertGrows(6, levels => Nest(table, cell, between, levels, areBesideTallerCells));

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

    /// <summary>The same in an item that a column only measures. The line was 167.2px tall.</summary>
    [Fact(Timeout = 600000)]
    public void An_Inline_Table_In_A_Flex_Item_Is_On_Its_Line_By_What_Is_In_It() =>
        AssertPlaces("0,0 800x40(0,0 800x117.2(8,0 10x80 18,17.2 8x100(18,17.2 8x100(18,17.2 8x50))))",
            Item(Column + "height:40px", Item("flex:1", Text, Item("display:inline-block;width:10px;height:80px"),
                TableOf("display:inline-table;height:100px", Cell("vertical-align:baseline", Item("height:50%"), Text)))));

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
