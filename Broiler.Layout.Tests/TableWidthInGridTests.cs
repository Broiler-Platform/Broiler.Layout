using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A table in a grid is as wide as its <c>width</c>, its limits and its columns make it in its grid area, and is aligned
/// there by that. The columns of the grid go by the same widths.
/// </summary>
/// <remarks>
/// <para>
/// A table was as wide as its column, whatever its limits said, was measured without the percentages of its own columns, and
/// had a grid to itself: with <c>1fr 1fr</c>, what came after it stood below it.
/// </para>
/// <para>
/// Each grid is 400px wide unless stated, and a place is <c>left+width</c>. All of them are measured in Chromium 159, and
/// asserted after a second layout, too. The rows of tables in grids are in <see cref="TableHeightFromItsContainerTests"/>.
/// </para>
/// </remarks>
public sealed class TableWidthInGridTests
{
    private const string Next = "<div style='height:20px'></div>";

    /// <summary>
    /// A percentage in a limit is one of the area, and goes along with a length for the other limit. A column grows to a table
    /// that is wider by a length, as far as it can grow, and not to one that is wider by a percentage.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "min-width:440px", 440, "0+440")]
    [InlineData("", "max-width:60px", 60, "0+400")]
    [InlineData("", "min-width:75%;max-width:150px", 300, "0+400")]
    [InlineData("", "min-width:20px;max-width:75%", 300, "0+400")]
    [InlineData("", "width:440px", 440, "0+440")]
    [InlineData("", "width:120%", 480, "0+400")]
    [InlineData("", "min-width:110%", 440, "0+400")]
    [InlineData("grid-template-columns:1fr 1fr", "min-width:440px", 440, "440+0")]
    [InlineData("grid-template-columns:1fr 1fr", "max-width:60px", 60, "200+200")]
    [InlineData("grid-template-columns:1fr 1fr", "min-width:75%;max-width:150px", 150, "200+200")]
    [InlineData("grid-template-columns:1fr 1fr", "min-width:20px;max-width:75%", 150, "200+200")]
    [InlineData("grid-template-columns:1fr 1fr", "width:440px", 440, "440+0")]
    [InlineData("grid-template-columns:1fr 1fr", "width:120%", 240, "200+200")]
    [InlineData("grid-template-columns:1fr 1fr", "min-width:110%", 220, "200+200")]
    [InlineData("grid-template-columns:200px 100px", "min-width:440px", 440, "200+100")]
    [InlineData("grid-template-columns:200px 100px", "max-width:60px", 60, "200+100")]
    [InlineData("grid-template-columns:200px 100px", "min-width:75%;max-width:150px", 150, "200+100")]
    [InlineData("grid-template-columns:200px 100px", "width:440px", 440, "200+100")]
    [InlineData("grid-template-columns:200px 100px", "min-width:110%", 220, "200+100")]
    [InlineData("grid-template-columns:auto 100px", "min-width:440px", 440, "440+100")]
    [InlineData("grid-template-columns:auto 100px", "max-width:60px", 60, "300+100")]
    [InlineData("grid-template-columns:auto 100px", "min-width:75%;max-width:150px", 225, "300+100")]
    [InlineData("grid-template-columns:auto 100px", "width:120%", 360, "300+100")]
    [InlineData("grid-template:20px 20px / 1fr 200px", "min-width:440px", 440, "440+200")]
    [InlineData("grid-template:20px 20px / 1fr 200px", "min-width:75%;max-width:150px", 150, "200+200")]
    [InlineData("grid-template:20px 20px / 1fr 200px", "min-width:110%", 220, "200+200")]
    public void Its_Limits_Hold_It_In_Its_Area(string tracks, string table, int width, string next)
    {
        var page = new LayoutTestPage("800px");
        var grid = MarkupBoxes.Add(page.Block, $"<div style='display:grid;width:400px;{tracks}'>{Table(table, Cell("", 30))}{Next}</div>");

        AssertInEachLayout(page, $"0+{width}, its cell {width}, {next}", () =>
            $"{At(grid.Boxes[0])}, its cell {Rounded(Cells(grid)[0].Size.Width)}, {At(grid.Boxes[1])}");
    }

    /// <summary>
    /// A table that is wider than the grid starts where its column does, whatever its alignment, as an <c>auto</c> or a flexible
    /// column grows to it. It only runs out of its column at the left where that does not. In one that is as wide as the grid,
    /// or wider than its column by 40px here, it was 20px or 40px left of where browsers have it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("center", "auto", 0)]
    [InlineData("center", "1fr", 0)]
    [InlineData("center", "auto 1fr", 0)]
    [InlineData("center", "400px", -20)]
    [InlineData("center", "minmax(0,1fr)", -20)]
    [InlineData("end", "auto", 0)]
    [InlineData("end", "1fr", 0)]
    [InlineData("end", "auto 1fr", 0)]
    [InlineData("end", "400px", -40)]
    [InlineData("end", "minmax(0,1fr)", -40)]
    [InlineData("start", "auto", 0)]
    [InlineData("start", "400px", 0)]
    [InlineData("stretch", "auto", 0)]
    [InlineData("stretch", "400px", 0)]
    public void One_Wider_Than_The_Grid_Is_Aligned_In_Its_Column(string alignment, string columns, int left)
    {
        foreach (string style in (string[])["min-width:440px", "width:440px", "width:20px;min-width:440px;max-width:50px"])
        {
            var page = new LayoutTestPage("800px");
            var grid = MarkupBoxes.Add(page.Block,
                $"<div style='display:grid;width:400px;grid-template-columns:{columns};justify-items:{alignment}'>{Table(style, Cell("", 30))}</div>");

            AssertInEachLayout(page, $"{style}: {left}+440, its cell {left}+440", () =>
                $"{style}: {At(grid.Boxes[0])}, its cell {At(Cells(grid)[0])}");
        }
    }

    /// <summary>
    /// A table that does not stretch is as wide as its own columns make it, wide enough for each percentage of those to hold
    /// what is in its column: with a <c>&lt;col&gt;</c> of 25% around 80px, 320px. It was measured by its rows, and was 80px
    /// wide. The columns of the grid do not go by the percentages, though: they are as wide as what is in the table.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "25%", "", false, "40+320", "320")]
    [InlineData("", null, "width:25%", false, "40+320", "320")]
    [InlineData("", "10%", "", false, "0+400", "400")]
    [InlineData("", "50%", "", true, "120+160", "80 80")]
    [InlineData("", "60px", "", false, "160+80", "80")]
    [InlineData("", "100px", "", true, "135+130", "100 30")]
    [InlineData("grid-template-columns:1fr 1fr", "25%", "", false, "0+200", "200")]
    [InlineData("grid-template-columns:1fr 1fr", "50%", "", true, "20+160", "80 80")]
    [InlineData("grid-template-columns:auto auto;justify-content:start", "50%", "", true, "0+110", "80 30")]
    public void The_Percentages_Of_Its_Columns_Count(string tracks, string? column, string cell, bool hasSecondCell, string table, string cells)
    {
        string content = (column is null ? "" : $"<div style='display:table-column;width:{column}'></div>")
            + Row(Cell(cell, 80), hasSecondCell ? Cell("", 30) : "");
        var page = new LayoutTestPage("800px");
        var grid = MarkupBoxes.Add(page.Block,
            $"<div style='display:grid;width:400px;justify-items:center;{tracks}'><div style='display:table'>{content}</div></div>");

        AssertInEachLayout(page, $"{table}, its cells {cells}", () =>
            $"{At(grid.Boxes[0])}, its cells {string.Join(' ', Cells(grid).Select(box => Rounded(box.Size.Width)))}");
    }

    /// <summary>The tables that <see cref="Typical_Tables_Are_Where_Browsers_Have_Them"/> puts in each grid, in this order.</summary>
    private static readonly string[] TypicalTables =
    [
        "", "width:100%", "width:50%", "width:150px", "width:max-content", "min-width:100%", "min-width:440px", "min-width:75%;max-width:150px",
        "max-width:60px", "max-width:100%", "max-width:50%", "margin:0 auto", "margin:0 10px", "width:100%;table-layout:fixed",
        "border-spacing:4px;padding:5px;border:2px solid", "width:100%;max-width:250px;margin:0 auto",
    ];

    /// <summary>
    /// Typical templates, with <see cref="TypicalTables"/> in each of them, one at a time, around a 30px box and "some words", and
    /// with a box after it.
    /// </summary>
    /// <param name="columns">The <c>grid-template-columns</c>.</param>
    /// <param name="tables">Where each of the tables is.</param>
    /// <param name="next">Where the box after each of them is, or one place for all.</param>
    [Theory(Timeout = 600000)]
    [InlineData("auto", "0+400 0+400 0+200 0+150 0+110 0+400 0+440 0+300 0+70 0+400 0+200 145+110 10+380 0+400 0+400 75+250",
        "0+400 0+400 0+400 0+400 0+400 0+400 0+440 0+400 0+400 0+400 0+400 0+400 0+400 0+400 0+400 0+400")]
    [InlineData("1fr", "0+400 0+400 0+200 0+150 0+110 0+400 0+440 0+300 0+70 0+400 0+200 145+110 10+380 0+400 0+400 75+250",
        "0+400 0+400 0+400 0+400 0+400 0+400 0+440 0+400 0+400 0+400 0+400 0+400 0+400 0+400 0+400 0+400")]
    [InlineData("1fr 1fr", "0+200 0+200 0+100 0+150 0+110 0+200 0+440 0+150 0+70 0+200 0+100 45+110 10+180 0+200 0+200 0+200",
        "200+200 200+200 200+200 200+200 200+200 200+200 440+0 200+200 200+200 200+200 200+200 200+200 200+200 200+200 200+200 200+200")]
    [InlineData("200px 1fr", "0+200 0+200 0+100 0+150 0+110 0+200 0+440 0+150 0+70 0+200 0+100 45+110 10+180 0+200 0+200 0+200", "200+200")]
    [InlineData("1fr 200px", "0+200 0+200 0+100 0+150 0+110 0+200 0+440 0+150 0+70 0+200 0+100 45+110 10+180 0+200 0+200 0+200",
        "200+200 200+200 200+200 200+200 200+200 200+200 440+200 200+200 200+200 200+200 200+200 200+200 200+200 200+200 200+200 200+200")]
    [InlineData("auto auto", "0+255 0+255 0+127.5 0+150 0+110 0+255 0+440 0+191.3 0+70 0+255 0+127.5 72.5+110 10+245 0+400 0+268 2.5+250",
        "255+145 255+145 255+145 275+125 255+145 255+145 440+0 255+145 235+165 255+145 255+145 255+145 265+135 400+0 268+132 255+145")]
    [InlineData("auto 1fr", "0+110 0+110 0+70 0+150 0+110 0+110 0+440 0+110 0+70 0+110 0+70 0+110 10+110 0+400 0+136 0+110",
        "110+290 110+290 110+290 150+250 110+290 110+290 440+0 110+290 70+330 110+290 110+290 110+290 130+270 400+0 136+264 110+290")]
    [InlineData("repeat(3,1fr)", "0+133.3 0+133.3 0+70 0+150 0+110 0+133.3 0+440 0+133.3 0+70 0+133.3 0+70 11.7+110 10+113.3 0+133.3 0+133.3 0+133.3",
        "133.3+133.3 133.3+133.3 133.3+133.3 150+125 133.3+133.3 133.3+133.3 440+0 133.3+133.3 133.3+133.3 133.3+133.3 133.3+133.3 133.3+133.3 "
        + "133.3+133.3 133.3+133.3 133.3+133.3 133.3+133.3")]
    [InlineData("minmax(0,1fr) auto", "0+400 0+400 0+200 0+150 0+110 0+400 0+440 0+300 0+70 0+400 0+200 145+110 10+380 0+400 0+400 75+250", "400+0")]
    [InlineData("repeat(auto-fit,minmax(150px,1fr))",
        "0+200 0+200 0+100 0+150 0+110 0+200 0+440 0+150 0+70 0+200 0+100 45+110 10+180 0+200 0+200 0+200", "200+200")]
    [InlineData("25% 75%", "0+100 0+100 0+70 0+150 0+110 0+100 0+440 0+100 0+70 0+100 0+70 0+100 10+80 0+100 0+100 0+100", "100+300")]
    public void Typical_Tables_Are_Where_Browsers_Have_Them(string columns, string tables, string next)
    {
        string[] places = tables.Split(' '), nextPlaces = next.Split(' ');
        Assert.Equal(TypicalTables.Length, places.Length);

        for (int i = 0; i < places.Length; i++)
        {
            string style = TypicalTables[i];
            var page = new LayoutTestPage("800px");
            var grid = MarkupBoxes.Add(page.Block, $"<div style='display:grid;width:400px;grid-template-columns:{columns}'>"
                + Table(style, Cell("", 30), "<div style='display:table-cell;vertical-align:top'>some words</div>") + $"{Next}</div>");

            AssertInEachLayout(page, $"'{style}': {places[i]} {nextPlaces[i % nextPlaces.Length]}", () =>
                $"'{style}': {At(grid.Boxes[0])} {At(grid.Boxes[1])}");
        }
    }

    /// <summary>
    /// A table follows the width of the grid when that changes and comes back, which nothing it had in the layout before holds up:
    /// at 600px, 100px and 600px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "min-width:75%;max-width:150px", "0+450 0+100 0+450")]
    [InlineData("", "width:50%", "0+300 0+70 0+300")]
    [InlineData("", "max-width:60px", "0+70 0+70 0+70")]
    [InlineData("", "min-width:440px", "0+600 0+440 0+600")]
    [InlineData("", "", "0+600 0+100 0+600")]
    [InlineData("grid-template-columns:1fr 1fr", "min-width:75%;max-width:150px", "0+225 0+70 0+225")]
    [InlineData("grid-template-columns:1fr 1fr", "min-width:440px", "0+440 0+440 0+440")]
    [InlineData("grid-template-columns:1fr 1fr", "", "0+300 0+70 0+300")]
    [InlineData("justify-items:center", "min-width:75%;max-width:150px", "75+450 0+100 75+450")]
    [InlineData("justify-items:center", "width:50%", "150+300 15+70 150+300")]
    [InlineData("justify-items:center", "min-width:440px", "80+440 0+440 80+440")]
    [InlineData("justify-items:center", "width:max-content", "245+110 0+110 245+110")]
    [InlineData("justify-items:center", "", "245+110 0+100 245+110")]
    public void Its_Width_Follows_That_Of_The_Grid(string grid, string table, string places)
    {
        var page = new LayoutTestPage("800px");
        var box = MarkupBoxes.Add(page.Block, $"<div style='display:grid;{grid}'>"
            + Table(table, Cell("", 30), "<div style='display:table-cell;vertical-align:top'>some words</div>") + $"{Next}</div>");
        var found = new List<string>();

        foreach (string width in (string[])["600px", "100px", "600px"])
        {
            box.Width = width;
            page.Layout();
            found.Add(At(box.Boxes[0]));
        }

        Assert.Equal(places, string.Join(' ', found));
    }

    /// <summary>
    /// An inline grid stands on the line with the first row of a table that is its first item, and so does an inline flex
    /// container (CSS 2.1 §17.5.3, CSS Grid §10.6): with the text in the row, or with its bottom edge where no cell of it is
    /// aligned by its baseline. It stood on the first text there, or on the bottom border edge of the table. An x is before it
    /// on the line, and <paramref name="height"/> is that of the block around both, to half a pixel, as fonts round.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "", "vertical-align:top", "", 16, 3)]
    [InlineData("", "", "vertical-align:top", "text", 19, 0)]
    [InlineData("", "", "", "text", 16, 0)]
    [InlineData("", "padding:5px", "vertical-align:top", "", 20, 0)]
    [InlineData("", "padding:5px", "vertical-align:top", "text", 26, 0)]
    [InlineData("height:60px", "", "vertical-align:top", "", 63, 0)]
    [InlineData("height:60px", "", "vertical-align:top", "text", 63, 0)]
    [InlineData("height:60px", "", "", "text", 60, 0)]
    [InlineData("height:60px", "padding:5px", "vertical-align:top", "", 60, 0)]
    [InlineData("height:60px", "padding:5px", "vertical-align:top", "text", 60, 0)]
    public void An_Inline_Container_Stands_On_The_First_Row_Of_A_Table(
        string container, string table, string cell, string text, double height, double top)
    {
        string content = text.Length > 0 ? text : "<div style='width:20px;height:10px'></div>";

        foreach (string display in (string[])["inline-grid", "inline-flex"])
        {
            var page = new LayoutTestPage("800px");
            var block = MarkupBoxes.Add(page.Block, $"<div>x<div style='display:{display};{container}'><div style='display:table;{table}'>"
                + Row($"<div style='display:table-cell;{cell}'>{content}</div>") + "</div></div></div>");

            for (int layout = 0; layout < 2; layout++)
            {
                page.Layout();
                Assert.Equal(height, block.Size.Height, 0.5);
                Assert.Equal(top, block.Boxes[1].Location.Y, 0.5);
            }
        }
    }

    private static string Table(string style, params string[] cells) => $"<div style='display:table;{style}'>{Row(cells)}</div>";

    private static string Row(params string[] cells) => $"<div style='display:table-row'>{string.Concat(cells)}</div>";

    /// <summary>A cell with a box in it that is <paramref name="content"/> px wide and 10px tall.</summary>
    private static string Cell(string style, int content) =>
        $"<div style='display:table-cell;vertical-align:top;{style}'><div style='width:{content}px;height:10px'></div></div>";

    private static List<CssBox> Cells(CssBox box) =>
        MarkupBoxes.InDocumentOrder(box).Where(static child => child.Display == CssConstants.TableCell).ToList();

    private static string At(CssBox box) => $"{Rounded(box.Location.X)}+{Rounded(box.Size.Width)}";

    private static void AssertInEachLayout(LayoutTestPage page, string expected, Func<string> found)
    {
        foreach (string layout in (string[])["first", "second"])
        {
            page.Layout();
            Assert.Equal($"{layout} layout: {expected}", $"{layout} layout: {found()}");
        }
    }
}
