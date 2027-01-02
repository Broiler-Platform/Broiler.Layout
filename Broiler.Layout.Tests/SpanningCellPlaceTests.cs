using System.Text.RegularExpressions;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A cell that spans rows keeps its columns free in each of them, and the cells there begin in the first column that none from above
/// takes (HTML §4.9.12). All places are Chromium's.
/// </summary>
/// <remarks>
/// <para>
/// It kept one column free, however many it spans. So the next row was over it where it spans two. And it kept none in the header and
/// the footer of a table.
/// </para>
/// <para>
/// A cell is given here by how many columns it spans, and after a slash, how many rows. It holds a box of 20px for each column, or as
/// wide as it says after a colon. The rows are between bars. Each place is how far the cell is from the left of the table, and how wide.
/// </para>
/// </remarks>
public sealed class SpanningCellPlaceTests
{
    [Theory]
    [InlineData("2/2 1|1|1 1 1", "0+40 40+20|40+20|0+20 20+20 40+20")]
    [InlineData("1 2/2|1|1 1 1", "0+20 20+40|0+20|0+20 20+20 40+20")]
    [InlineData("1 2/2 1|1 1|1 1 1 1", "0+20 20+40 60+20|0+20 60+20|0+20 20+20 40+20 60+20")]
    [InlineData("3/3 1|1|1|1 1 1 1", "0+60 60+20|60+20|60+20|0+20 20+20 40+20 60+20")]
    [InlineData("2/2 2/2 1|1|1 1 1 1 1", "0+40 40+40 80+20|80+20|0+20 20+20 40+20 60+20 80+20")]
    [InlineData("2/2 1 1/2|1|1 1 1 1", "0+40 40+20 60+20|40+20|0+20 20+20 40+20 60+20")]
    // One that begins in a row that another reaches down into.
    [InlineData("2/2 1 1|2/2|1 1|1 1 1 1", "0+40 40+20 60+20|40+40|0+20 20+20|0+20 20+20 40+20 60+20")]
    // Wide cells to the left of it, in the rows that it reaches.
    [InlineData("1 1 1/3|2|1 1", "0+20 20+20 40+20|0+40|0+20 20+20")]
    [InlineData("1 1 1 1/3|3|1 1 1", "0+20 20+20 40+20 60+20|0+60|0+20 20+20 40+20")]
    // A wide cell runs into it where there is a free column before it, and the next one begins after both.
    [InlineData("1 2/2 1|2 1|1 1 1 1", "0+20 20+40 60+20|0+40 60+20|0+20 20+20 40+20 60+20")]
    [InlineData("1 1/2 1|2 1|1 1 1", "0+20 20+20 40+20|0+40 40+20|0+20 20+20 40+20")]
    public void The_Next_Rows_Are_Beside_It(string cells, string places) => AssertPlaces(places, Group("table-row-group", cells));

    [Theory]
    [InlineData("table-header-group")]
    [InlineData("table-row-group")]
    [InlineData("table-footer-group")]
    public void So_They_Are_In_Each_Group_Of_Rows(string display)
    {
        AssertPlaces("0+20 20+40|20+20 40+20", Group(display, "1/2 2|1 1"));
        AssertPlaces("0+40 40+20|40+20|0+20 20+20 40+20", Group(display, "2/2 1|1|1 1 1"));
    }

    /// <summary>A cell ends with its group, whatever it says, and the next group begins in the first column.</summary>
    [Theory]
    [InlineData("1/3 1|1", "1 1")]
    [InlineData("1/0 1|1", "1 1")]
    public void It_Does_Not_Reach_Into_The_Next_Group(string header, string body) =>
        AssertPlaces("0+20 20+20|20+20|0+20 20+20", Group("table-header-group", header), Group("table-row-group", body));

    /// <summary>A <c>rowspan</c> of 0 stands for all the rows that are left of the group. Each is 10px high.</summary>
    [Theory]
    [InlineData("1/0 1|1|1", "0+20 20+20|20+20|20+20", 0, 30)]
    [InlineData("1 1|1/0 1|1", "0+20 20+20|0+20 20+20|20+20", 2, 20)]
    [InlineData("2/0 1|1", "0+40 40+20|40+20", 0, 20)]
    [InlineData("1/0 1", "0+20 20+20", 0, 10)]
    public void A_Rowspan_Of_0_Reaches_To_The_End_Of_The_Group(string cells, string places, int spanning, int height)
    {
        var table = AssertPlaces(places, Group("table-row-group", cells));

        Assert.Equal(height, CellsIn(table).ElementAt(spanning).Size.Height, 1);
    }

    /// <summary>
    /// A column that no cell begins in and that has no width of its own has no spacing either, which is 10px here. By the fixed
    /// algorithm, it is as wide as the others, and has.
    /// </summary>
    /// <remarks>Each of them made the table wider by it.</remarks>
    [Theory]
    [InlineData("1|3:20", "", "", 40, "10+20|10+20")]
    [InlineData("1 1|5:20", "", "", 70, "10+20 40+20|10+50")]
    [InlineData("1 2:20|5:20", "", "", 70, "10+20 40+20|10+50")]
    [InlineData("2:20 2:20|2:20 2:20", "", "", 70, "10+20 40+20|10+20 40+20")]
    [InlineData("2:20 1", "width:300px", "", 300, "10+135 155+135")]
    [InlineData("3:20", "", "auto 30px auto", 60, "10+40")]
    [InlineData("3:20", "", "30px 30px 30px", 130, "10+110")]
    // A cell begins in each.
    [InlineData("2:20 1|1 2:20", "", "", 80, "10+30 50+20|10+20 40+30")]
    [InlineData("2:20 1", "table-layout:fixed;width:300px", "", 300, "10+183.3 203.3+86.7")]
    public void Only_Columns_That_Hold_Something_Have_Spacing(string cells, string style, string columns, int width, string places)
    {
        string elements = string.Concat(columns.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(static column => $"<div style='display:table-column;width:{column}'></div>"));
        var table = AssertPlacesIn($"border-spacing:10px;{style}", places, elements + Group("table-row-group", cells));

        Assert.Equal(width, table.Size.Width, 1);
    }

    /// <summary>
    /// By the fixed algorithm, a cell in the first row is as wide as it says, with the spacing between its columns. A percentage has
    /// its padding added only where it is for the content box, and the cell is in one column.
    /// </summary>
    /// <remarks>The spacing came on top, and so did the padding.</remarks>
    [Theory]
    [InlineData("2:20 1", "width:100px", "10+100 120+170")]
    [InlineData("3:20 1", "width:100px", "10+100 120+170")]
    [InlineData("2:20 1", "width:25%;padding:0 10px", "10+75 95+195")]
    [InlineData("2:20 1", "width:25%;padding:0 10px;box-sizing:border-box", "10+75 95+195")]
    [InlineData("1:20 1", "width:25%;padding:0 10px", "10+87.5 107.5+182.5")]
    [InlineData("1:20 1", "width:25%;padding:0 10px;box-sizing:border-box", "10+67.5 87.5+202.5")]
    public void In_A_Fixed_Table_It_Is_As_Wide_As_It_Says(string cells, string firstCell, string places)
    {
        string group = Group("table-row-group", cells);
        int style = group.IndexOf("table-cell;", StringComparison.Ordinal) + "table-cell;".Length;
        AssertPlacesIn("border-spacing:10px;table-layout:fixed;width:300px", places, group.Insert(style, firstCell));
    }

    private static string Group(string display, string cells) => $"<div style='display:{display}'>{string.Concat(cells.Split('|').Select(static row =>
        $"<div style='display:table-row'>{string.Concat(row.Split(' ').Select(static cell =>
        {
            var parts = Regex.Match(cell, @"^(\d+)(?:/(\d+))?(?::(\d+))?$").Groups;
            string width = parts[3].Success ? parts[3].Value : $"{20 * int.Parse(parts[1].Value)}";
            return $"<div colspan='{parts[1]}' rowspan='{(parts[2].Success ? parts[2].Value : "1")}' style='display:table-cell;'><div style='width:{width}px;height:10px'></div></div>";
        }))}</div>"))}</div>";

    private static CssBox AssertPlaces(string places, params string[] groups) => AssertPlacesIn("", places, string.Concat(groups));

    /// <summary>Lays a table out twice, for what the first layout adds to its rows.</summary>
    private static CssBox AssertPlacesIn(string style, string places, string content)
    {
        var page = new LayoutTestPage("500px");
        var table = MarkupBoxes.Add(page.Block, $"<div style='display:table;{style}'>{content}</div>");

        for (int i = 0; i < 2; i++)
        {
            page.Layout();
            Assert.Equal(places, string.Join('|', CellsIn(table).GroupBy(static cell => cell.ParentBox).Select(row =>
                string.Join(' ', row.Select(cell => $"{Rounded(cell.Location.X - table.Location.X)}+{Rounded(cell.Size.Width)}")))));
        }

        return table;
    }

    private static IEnumerable<CssBox> CellsIn(CssBox table) => MarkupBoxes.InDocumentOrder(table).Where(static box => box.Display == "table-cell");
}
