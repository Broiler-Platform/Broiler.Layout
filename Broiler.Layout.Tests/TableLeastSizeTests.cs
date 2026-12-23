using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS 2.1 §17.5.2 and §17.5.3: the <c>width</c> and the <c>height</c> of a table are minimums, and so is the
/// <c>height</c> of a cell. Browsers make neither smaller than what is in it needs, and what is around a table or beside
/// it goes by that.
/// </summary>
/// <remarks>
/// <para>
/// The layout of the table keeps to it, but what sizes or places the table went by its <c>width</c>. With
/// <c>width: 5px</c> around 30px, a table was 5px wide as an item of a row, and so was a float around one. In a grid, a
/// table was as small as its area.
/// </para>
/// <para>
/// All sizes and places are measured in Chromium 159. They are asserted after a second layout, too: a table that
/// collapses its borders had them whole before the first, and halved from then on.
/// </para>
/// </remarks>
public sealed class TableLeastSizeTests
{
    /// <summary>
    /// The borders that tables are tested with, how far in they put the cell, and what they add to the size of the
    /// table and of the cell.
    /// </summary>
    private static readonly (string Style, int Inset, int OfTable, int OfCell)[] Borders =
    [
        ("", 0, 0, 0),
        ("border:3px solid;", 3, 6, 0),
        ("border:3px solid;border-spacing:5px;padding:4px;", 12, 24, 0),
        ("border:6px solid;border-collapse:collapse;", 3, 12, 6),
    ];

    /// <summary>The style of a container, and that of the table in it, for each way that a table is laid out.</summary>
    public static TheoryData<string, string> Ways => new()
    {
        { "", "" },
        { "", "float:left" },
        { "", "position:absolute" },
        { "", "position:fixed" },
        { "", "display:inline-table" },
        { "float:left", "" },
        { "display:inline-block", "" },
        { "display:flex", "" },
        { "display:inline-flex", "" },
        { "display:flex;flex-direction:column;align-items:flex-start", "" },
        { "display:flex;flex-direction:column;align-items:flex-start;height:20px", "" },
        { "display:grid;justify-items:start;align-items:start", "" },
        { "display:grid;grid-template-columns:20px 20px;grid-template-rows:20px 20px", "" },
    };

    /// <summary>A table around 30px by 40px is that large and its borders more, whatever size it and its cell have.</summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Ways))]
    public void A_Table_Is_As_Large_As_Its_Cells_Need(string container, string way)
    {
        (string Table, string Cell)[] sizes =
            [("height:1px", ""), ("", "height:1px"), ("width:5px;height:1px", "height:1px"), ("width:1%;height:1%", "height:1%")];

        foreach (var (borders, inset, ofTable, ofCell) in Borders)
        foreach (string sizing in (string[])["box-sizing:content-box;", "box-sizing:border-box;"])
        foreach (var (tableSize, cellSize) in sizes)
        {
            var page = new LayoutTestPage("800px");
            var table = Add(Styled(page.Block, container), Table($"{sizing}{borders}{tableSize};{way}", sizing + cellSize));
            var cell = table.Boxes[0].Boxes[0];

            AssertTwice(page, $"{sizing}{borders}{tableSize} around {cellSize}",
                $"{30 + ofTable}x{40 + ofTable} around {30 + ofCell}x{40 + ofCell} at {inset},{inset}",
                () => $"{SizeOf(table)} around {SizeOf(cell)} at "
                    + $"{Rounded(cell.Location.X - table.Location.X)},{Rounded(cell.Location.Y - table.Location.Y)}");
        }
    }

    /// <summary>What comes after a table starts where the table ends. Beside one, it started 5px along.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "", "", false)]
    [InlineData("", "float:left", "float:left", true)]
    [InlineData("", "float:left", "clear:both", false)]
    [InlineData("", "float:left", "float:left;clear:left", false)]
    [InlineData("", "display:inline-table;vertical-align:top", "display:inline-block;vertical-align:top", true)]
    [InlineData("display:flex", "", "", true)]
    [InlineData("display:flex;width:20px", "", "", true)]
    [InlineData("display:flex", "flex-basis:5px", "", true)]
    [InlineData("display:flex", "min-width:0", "", true)]
    [InlineData("display:inline-flex", "", "", true)]
    [InlineData("display:flex;flex-direction:column", "", "", false)]
    [InlineData("display:grid", "", "", false)]
    public void What_Comes_Next_Starts_Where_A_Table_Ends(string container, string way, string next, bool isBeside)
    {
        foreach (var (borders, _, ofTable, _) in Borders)
        {
            var page = new LayoutTestPage("800px");
            var parent = Styled(page.Block, container);
            Add(parent, Table($"width:5px;height:1px;{borders}{way}", ""));
            var second = Styled(parent, "width:10px;height:10px;" + next);

            AssertTwice(page, borders, isBeside ? $"{30 + ofTable},0" : $"0,{40 + ofTable}",
                () => $"{Rounded(second.Location.X)},{Rounded(second.Location.Y)}");
        }
    }

    /// <summary>A box as wide as what is in it has room for a table in it. It was as wide as that is told to be.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("float:left")]
    [InlineData("display:inline-block")]
    [InlineData("position:absolute")]
    [InlineData("display:inline-flex")]
    [InlineData("width:min-content")]
    [InlineData("width:max-content")]
    [InlineData("width:fit-content")]
    public void A_Box_As_Wide_As_Its_Content_Has_Room_For_A_Table(string box)
    {
        foreach (var (borders, _, ofTable, _) in Borders)
        {
            var page = new LayoutTestPage("800px");
            var around = Styled(page.Block, box);
            Add(around, Table($"width:5px;height:1px;{borders}", ""));

            AssertTwice(page, borders, $"{30 + ofTable}x{40 + ofTable}", () => SizeOf(around));
        }
    }

    /// <summary>A table is placed by the size that its cells give it, and not by the one that it is told to have.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("float:right", 1, 0)]
    [InlineData("position:absolute;right:0;bottom:0", 1, 1)]
    [InlineData("position:absolute;top:0;right:0;bottom:0;left:0;margin:auto", 0.5, 0.5)]
    public void A_Table_Is_Placed_By_The_Size_Of_Its_Cells(string way, double across, double down)
    {
        foreach (var (borders, _, ofTable, _) in Borders)
        {
            var page = new LayoutTestPage("800px");
            var table = Add(Styled(page.Block, "position:relative;width:200px;height:200px"),
                Table($"width:5px;height:1px;{borders}{way}", ""));

            AssertTwice(page, borders,
                $"{Rounded((170 - ofTable) * across)},{Rounded((160 - ofTable) * down)} {30 + ofTable}x{40 + ofTable}",
                () => $"{Rounded(table.Location.X)},{Rounded(table.Location.Y)} {SizeOf(table)}");
        }
    }

    /// <summary>
    /// A floated table that has no room beside another float goes below it. It was put beside it by the 5px that it is
    /// told to be wide.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Floated_Table_Goes_Below_A_Float_That_It_Has_No_Room_Beside() =>
        AssertPlaces("0,0 35x0(0,0 20x3 0,3 30x40(0,3 30x40(0,3 30x40)))",
            Item("width:35px", Item("float:left;width:20px;height:3px"), Table("float:left;width:5px", "")));

    /// <summary>
    /// A table on a line goes to the next one where there is no room for it beside what is before it. With
    /// <c>width: 5px</c> it stayed on the line, and ran out of its container.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Table_Goes_To_The_Next_Line_Where_It_Has_No_Room()
    {
        const string onALine = "display:inline-table;vertical-align:top;width:5px";
        var before = Item("display:inline-block;vertical-align:top;width:20px;height:20px");

        AssertPlaces("0,0 35x60(0,0 20x20 0,20 30x40(0,20 30x40(0,20 30x40)))", Item("width:35px", before, Table(onALine, "")));
        AssertPlaces("0,0 35x68(0,0 20x20 0,20 24x48(0,20 24x48))", Item("width:35px", before, Table(onALine, Row(Text))));
    }

    /// <summary>A table with words in it is placed by the widest of them, in the first layout, too.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("float:right")]
    [InlineData("position:absolute;top:0;right:0")]
    public void A_Table_Is_Placed_By_The_Words_In_It(string way) =>
        AssertPlaces("0,0 200x50(176,0 24x48(176,0 24x48))",
            Item("position:relative;width:200px;height:50px", Table("width:5px;" + way, Row(Text))));

    /// <summary>
    /// Each column is as wide as its widest cell. So a table with a 30px cell in each of two columns, in one row and in
    /// the other, is 60px wide, where neither row is wider than 40px, and so is the box around it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("float:left", "width:5px")]
    [InlineData("display:inline-flex;vertical-align:top", "width:5px")]
    [InlineData("display:inline-flex;vertical-align:top", "width:50%")]
    public void A_Table_Is_As_Wide_As_Its_Columns_Together(string around, string table) =>
        AssertPlaces($"0,0 60x10({Staggered})", Item(around, StaggeredTable(table)));

    /// <summary>A container as wide as its items has room for the box beside such a table, too.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:5px")]
    [InlineData("width:50%")]
    public void A_Box_Beside_A_Table_Keeps_Its_Width(string table) =>
        AssertPlaces($"0,0 70x10({Staggered} 60,0 10x5)",
            Item("display:inline-flex;vertical-align:top", StaggeredTable(table), Item("width:10px;height:5px")));

    /// <summary>
    /// With <c>table-layout: fixed</c>, the cells say how wide a table is with the widths they have, and not with what is
    /// in them, which runs out of it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 5)]
    [InlineData("width:20px", 20)]
    public void A_Fixed_Table_Is_As_Wide_As_Its_Cells_Are_Told_To_Be(string cell, int width)
    {
        const string fixedTable = "table-layout:fixed;width:5px";

        AssertPlaces($"0,0 {width}x40(0,0 {width}x40(0,0 {width}x40(0,0 30x40)))",
            Item("float:left", Table(fixedTable, cell)));
        AssertPlaces($"0,0 800x40(0,0 {width}x40(0,0 {width}x40(0,0 30x40)) {width},0 10x10)",
            Item("display:flex", Table(fixedTable, cell), Item("width:10px;height:10px")));
    }

    /// <summary>A table is as wide as its caption needs, and as tall as its captions and its rows.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("float:left")]
    [InlineData("display:inline-flex;vertical-align:top")]
    [InlineData("display:inline-grid;vertical-align:top")]
    public void A_Table_Is_As_Large_As_Its_Captions_Need(string around)
    {
        AssertPlaces("0,0 50x52(0,0 50x52(0,0 50x5(0,0 50x5) 0,5 50x40(0,5 30x40) 0,45 50x7))",
            Item(around, Table("width:5px;height:1px", Item("display:table-caption", Item("width:50px;height:5px")),
                Row(Cell("", Content)), Item("display:table-caption;caption-side:bottom;height:7px"))));
    }

    /// <summary>A table without cells is as wide in a row as its borders and the spacing inside of them.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("border-spacing:5px", 10)]
    [InlineData("border-spacing:5px;border:3px solid", 16)]
    [InlineData("border:3px solid;padding:4px", 14)]
    public void A_Table_Without_Cells_Is_As_Wide_As_Its_Spacing(string borders, int width) =>
        AssertPlaces($"0,0 800x20(0,0 {width}x20 {width},0 10x20)",
            Item("display:flex", Table("box-sizing:border-box;width:5px;" + borders), Item("width:10px;height:20px")));

    /// <summary>
    /// A positioned table does not fill its insets, as any other box does without a height. It is as tall as its rows, and
    /// centred by that. It was as tall as its containing block, also where that is shorter than its rows.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 20, 0)]
    [InlineData("", 100, 0)]
    [InlineData("margin:auto;", 100, 30)]
    [InlineData("height:1px;margin:auto;", 100, 30)]
    public void A_Positioned_Table_Does_Not_Fill_Its_Insets(string table, int height, int top) =>
        AssertPlaces($"0,0 800x{height}(0,{top} 30x40(0,{top} 30x40(0,{top} 30x40)))",
            Item($"position:relative;height:{height}px", Table("position:absolute;top:0;bottom:0;left:0;" + table, "")));

    /// <summary>A table runs out of its area in a grid where that is smaller, and is aligned in it by its own size.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(20, "", 0, 0)]
    [InlineData(20, "width:5px;height:1px", 0, 0)]
    [InlineData(20, "width:100%;height:100%", 0, 0)]
    [InlineData(20, "justify-self:center;align-self:center", -5, -10)]
    [InlineData(20, "width:5px;height:1px;justify-self:end;align-self:end", -10, -20)]
    [InlineData(80, "width:5px;height:1px;justify-self:center;align-self:center", 25, 20)]
    [InlineData(80, "width:5px;height:1px;justify-self:end;align-self:end", 50, 40)]
    public void A_Grid_Has_A_Table_As_Large_As_Its_Cells_Need(int area, string table, int left, int top) =>
        AssertPlaces($"0,0 800x{area + 20}({left},{top} 30x40({left},{top} 30x40({left},{top} 30x40)) {area},0 10x10)",
            Item($"display:grid;grid-template-columns:{area}px 20px;grid-template-rows:{area}px 20px",
                Table(table, ""), Item("width:10px;height:10px")));

    /// <summary>
    /// Control, which passes before and after: a table with <c>height: 100%</c> is as tall as its area, and not as the
    /// grid, which it is laid out in before that has areas.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Table_Has_A_Percentage_Of_The_Height_Of_Its_Area()
    {
        var page = new LayoutTestPage("800px");
        var table = Add(Styled(page.Block, "display:grid;height:200px;grid-template-columns:100px 100px;grid-template-rows:100px 100px"),
            Table("height:100%", ""));

        AssertTwice(page, "height:100%", "100x100", () => SizeOf(table));
    }

    /// <summary>
    /// A table grows in a row from its <c>flex-basis</c>, or from its borders where they are more, and not from what its
    /// cells need, which is only the least that it comes to.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 200, 100, 100)]
    [InlineData("padding-left:50px;padding-right:50px;", 300, 200, 100)]
    [InlineData("border-collapse:collapse;border:100px solid;", 400, 250, 150)]
    [InlineData("", 40, 30, 10)]
    [InlineData("padding-left:50px;padding-right:50px;", 200, 150, 50)]
    public void A_Table_Grows_From_Its_Borders(string edges, int row, int table, int other)
    {
        var page = new LayoutTestPage("800px");
        var container = Styled(page.Block, $"display:flex;width:{row}px");
        var item = Add(container, Table("box-sizing:border-box;flex-grow:1;flex-basis:0px;" + edges, ""));
        var beside = Styled(container, "flex-grow:1;flex-basis:0px");

        AssertTwice(page, edges, $"{table} {other}", () => $"{Rounded(item.Size.Width)} {Rounded(beside.Size.Width)}");
    }

    /// <summary>
    /// What grows in a column has the room that the rows of a table in it leave, whatever the table is told to be.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("max-height:10px")]
    [InlineData("height:1px")]
    [InlineData("height:100px;max-height:10px")]
    public void A_Column_Has_The_Rows_Of_A_Table_In_It(string table) =>
        AssertPlaces("0,0 800x100(0,0 30x40(0,0 30x40(0,0 30x40)) 0,40 10x60)",
            Item("display:flex;flex-direction:column;align-items:flex-start;height:100px",
                Table(table, ""), Item("width:10px;height:10px;flex-grow:1")));

    /// <summary>
    /// The height that a column flexes a table to is that of all of it, and its rows have what its captions leave. It
    /// flexes it from its <c>height</c>, or its <c>flex-basis</c>, and its captions on top of that. Its limits have the
    /// captions in them.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:1px", 40)]
    [InlineData("height:1px;flex-grow:1", 98)]
    [InlineData("flex-grow:1", 98)]
    [InlineData("height:80px", 80)]
    [InlineData("height:100px;flex-shrink:0", 100)]
    [InlineData("flex-basis:100px;flex-shrink:0", 100)]
    [InlineData("height:100px;max-height:60px", 48)]
    public void A_Column_Flexes_A_Table_With_Its_Captions(string table, int rows) =>
        AssertPlaces($"0,0 800x120(0,0 30x{rows + 12}(0,0 30x5 0,5 30x{rows}(0,5 30x40) 0,{rows + 5} 30x7) 0,{rows + 12} 10x10)",
            Item("display:flex;flex-direction:column;align-items:flex-start;height:120px",
                Table(table, Item("display:table-caption;height:5px"), Row(Cell("vertical-align:top", Content)),
                    Item("display:table-caption;caption-side:bottom;height:7px")),
                Item("width:10px;height:10px;flex-shrink:0")));

    /// <summary>
    /// Controls, which pass before and after: the cells of a table with vertical text are above each other, here 40px and
    /// 20px tall. Those 60px are none that a row or a grid is to make it wide. Its captions are beside its rows, and in a
    /// column, they neither make it taller nor take room from the rows.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex;width:20px", "min-width:40px", "",
        "0,0 20x60(0,0 40x60(0,0 40x40(10,0 30x40) 0,40 40x20(30,40 10x20)))")]
    [InlineData("display:grid;grid-template-columns:20px;grid-template-rows:20px", "width:5px;height:1px", "",
        "0,0 800x20(0,0 30x60(0,0 30x40(0,0 30x40) 0,40 30x20(20,40 10x20)))")]
    [InlineData("display:flex;flex-direction:column;height:120px", "width:60px", "width:7px;height:7px",
        "0,0 800x120(0,0 67x60(60,0 7x7 0,0 60x40(30,0 30x40) 0,40 60x20(50,40 10x20)))")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start;height:120px", "height:90px", "width:7px;height:7px",
        "0,0 800x120(0,0 37x90(30,0 7x7 0,0 30x60(0,0 30x40) 0,60 30x30(20,60 10x20)))")]
    public void Control_The_Cells_Of_Vertical_Text_Are_Above_Each_Other(
        string container, string table, string caption, string places)
    {
        const string vertical = "writing-mode:vertical-rl;", cell = vertical + "vertical-align:top";
        var row = Item(vertical + "display:table-row",
            Cell(cell, Item(vertical + "width:30px;height:40px")), Cell(cell, Item(vertical + "width:10px;height:20px")));

        AssertPlaces(places, Item(container, caption.Length == 0
            ? Table(vertical + table, row)
            : Table(vertical + table, Item(vertical + "display:table-caption;" + caption), row)));
    }

    /// <summary>The places of a <see cref="StaggeredTable"/> and its cells at the top left of the page.</summary>
    private const string Staggered =
        "0,0 60x10(0,0 30x5(0,0 30x5) 30,0 30x5(30,0 10x5) 0,5 30x5(0,5 10x5) 30,5 30x5(30,5 30x5))";

    /// <summary>A table with 30px and 10px in the cells of its first row, and 10px and 30px in those of its second.</summary>
    private static Action<CssBox> StaggeredTable(string style)
    {
        Action<CssBox> wide = Item("width:30px;height:5px"), narrow = Item("width:10px;height:5px");
        return Table(style, Row(Cell("", wide), Cell("", narrow)), Row(Cell("", narrow), Cell("", wide)));
    }

    /// <summary>A cell with three words in it, each 24px wide and on a line of 16px where there is no more room.</summary>
    private static Action<CssBox> Text => Cell("", parent => Words(parent, "one two six"));

    /// <summary>A block of 30px by 40px.</summary>
    private static Action<CssBox> Content => Item("width:30px;height:40px");

    /// <summary>A table with a cell around 30px by 40px.</summary>
    private static Action<CssBox> Table(string style, string cell) => Table(style, Row(Cell(cell, Content)));

    private static Action<CssBox> Table(string style, params Action<CssBox>[] content) => Item("display:table;" + style, content);

    private static Action<CssBox> Row(params Action<CssBox>[] cells) => Item("display:table-row", cells);

    private static Action<CssBox> Cell(string style, params Action<CssBox>[] content) => Item("display:table-cell;" + style, content);

    /// <summary>Puts <paramref name="item"/> in <paramref name="parent"/>, and returns its box.</summary>
    private static CssBox Add(CssBox parent, Action<CssBox> item)
    {
        item(parent);
        return parent.Boxes[^1];
    }

    /// <summary>Asserts what <paramref name="actual"/> finds on a page after one layout, and after another.</summary>
    private static void AssertTwice(LayoutTestPage page, string name, string expected, Func<string> actual)
    {
        foreach (string layout in (string[])["first", "second"])
        {
            page.Layout();
            Assert.Equal($"{name}, {layout} layout: {expected}", $"{name}, {layout} layout: {actual()}");
        }
    }

    private static string SizeOf(CssBox box) =>
        $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";
}
