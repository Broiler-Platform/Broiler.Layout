using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS 2.1 §17.5.2 and §17.5.3: the <c>width</c> and the <c>height</c> of a table are minimums, and so is the
/// <c>height</c> of a cell. Browsers make neither smaller than what is in it needs, and what sizes or places a table goes
/// by that.
/// </summary>
/// <remarks>
/// <para>
/// The layout of the table keeps to it, but grids, flex columns and insets went by the height that they or the table say:
/// in a row of 20px, a table around 40px was 20px tall.
/// </para>
/// <para>
/// All sizes and places are measured in Chromium 159, and asserted after a second layout, too.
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
    /// Controls, which pass before and after: a table with vertical text is laid out on its side. How tall it is there, 50px
    /// around a block of 50px by 10px, is how wide it is, and does not make it that tall in the area of a grid. Its captions
    /// are beside its rows, and in a column, they neither make it taller nor take room from the rows.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:grid;grid-template-columns:20px;grid-template-rows:20px", "width:5px;height:1px", "",
        "0,0 800x20(0,0 50x10(0,0 50x10(0,0 50x10)))")]
    [InlineData("display:flex;flex-direction:column;height:120px", "width:60px", "width:7px;height:7px",
        "0,0 800x120(0,0 67x10(60,0 7x7 0,0 60x10(10,0 50x10)))")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start;height:120px", "height:90px", "width:7px;height:7px",
        "0,0 800x120(0,0 57x90(50,0 7x7 0,0 50x90(0,0 50x10)))")]
    public void Control_A_Table_With_Vertical_Text_Is_On_Its_Side(string container, string table, string caption, string places)
    {
        const string vertical = "writing-mode:vertical-rl;";
        var row = Item(vertical + "display:table-row", Cell(vertical + "vertical-align:top", Item(vertical + "width:50px;height:10px")));

        AssertPlaces(places, Item(container, caption.Length == 0
            ? Table(vertical + table, row)
            : Table(vertical + table, Item(vertical + "display:table-caption;" + caption), row)));
    }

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
