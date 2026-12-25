using System.Text.RegularExpressions;

namespace Broiler.Layout.Tests;

/// <summary>
/// A table stands on a line with its first row, be it an inline one, or the first item of an inline grid or flex container
/// (CSS 2.1 §17.5.3, CSS Grid §10.6, CSS Flexbox §8.5).
/// </summary>
/// <remarks>
/// <para>
/// A cell or an item is given as its declarations and, after a <c>|</c>, what is in it: a box of a size, as <c>20x10</c>, a
/// text, or nothing. The number of a case is how far below the top of the table or grid its baseline is, where an x before it
/// stands.
/// </para>
/// <para>
/// All are measured in Chromium 159, and asserted after a second layout, too. It is to half a pixel, as the baseline of a text
/// is 13px down there, and 12.8px here.
/// </para>
/// </remarks>
public sealed class TableBaselineTests
{
    /// <summary>
    /// The baseline of the first row is that of the text in its cells aligned by theirs, or the bottom of what is in them,
    /// however tall the row is. Where there is nothing in any such cell, it is the bottom of the row, above the padding and the
    /// border that its cells have there at the least. Those did not count, and an empty cell did. In a grid or a flex
    /// container, it was the first text in the table, or else the bottom of the table.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "", 16, "vertical-align:top|text")]
    [InlineData("", "", 16, "vertical-align:middle|text")]
    [InlineData("", "", 19, "vertical-align:top;padding:3px|text")]
    [InlineData("", "", 17, "vertical-align:middle;padding:1px|text")]
    [InlineData("", "", 16, "vertical-align:bottom;padding:0 0 9px|text")]
    [InlineData("", "", 20, "vertical-align:top;border:4px solid|text")]
    [InlineData("", "", 10, "vertical-align:top|20x10")]
    [InlineData("", "", 22, "vertical-align:top;padding:3px|text", "vertical-align:top|text")]
    [InlineData("", "", 30, "vertical-align:top;padding:3px|text", "vertical-align:top;height:30px|")]
    [InlineData("", "", 13, "|text")]
    [InlineData("", "", 16, "padding:3px|text")]
    [InlineData("", "", 16, "padding:3px|text", "vertical-align:top;height:40px|a")]
    [InlineData("", "", 10, "|20x10")]
    [InlineData("", "", 13, "padding:3px|20x10", "vertical-align:top;height:30px|a")]
    [InlineData("", "", 18, "|", "vertical-align:top;padding:1px|text")]
    [InlineData("", "", 18, "| ", "vertical-align:middle;padding:1px|text")]
    [InlineData("", "", 10, "padding:2px|", "|20x10")]
    [InlineData("", "", 0, "|")]
    [InlineData("", "padding:5px", 21, "vertical-align:top|text")]
    [InlineData("", "padding:5px", 18, "|text")]
    [InlineData("", "padding:5px", 15, "vertical-align:top|20x10")]
    [InlineData("", "height:60px", 10, "|20x10")]
    [InlineData("", "height:60px", 59, "vertical-align:top;padding:1px|text")]
    [InlineData("height:60px", "", 57, "vertical-align:top;padding:3px|text")]
    [InlineData("height:60px", "", 13, "|text")]
    [InlineData("height:60px", "", 13, "padding:3px|20x10")]
    [InlineData("height:60px", "padding:5px", 55, "vertical-align:top|20x10")]
    public void A_Table_Stands_On_Its_First_Row(string container, string table, double baseline, params string[] cells)
    {
        string rows = Row(cells.Select(cell => Box("div", "display:table-cell;", cell)));

        if (container.Length == 0)
            AssertBaseline(baseline, $"<div style='display:inline-table;{table}'>{rows}</div>");

        foreach (string display in (string[])["inline-grid", "inline-flex"])
            AssertBaseline(baseline, $"<div style='display:{display};{container}'><div style='display:table;{table}'>{rows}</div></div>");
    }

    /// <summary>
    /// A cell over two rows counts in the first of them, as if it ended with that. It did not, and one aligned by its baseline
    /// had the bottom of the second row for it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(15, "vertical-align:top|20x10", "vertical-align:top;padding-bottom:5px|20x10")]
    [InlineData(13, "vertical-align:top;padding-bottom:2px|20x10", "vertical-align:top;padding-bottom:5px|20x10")]
    [InlineData(10, "vertical-align:top;padding-bottom:12px|20x10", "vertical-align:top;padding-bottom:5px|20x10")]
    [InlineData(40, "vertical-align:top;height:60px|20x10", "vertical-align:top;padding:3px|20x10")]
    [InlineData(13, "vertical-align:baseline|text", "vertical-align:top;padding:3px|20x10")]
    [InlineData(10, "vertical-align:baseline|20x10", "vertical-align:top;padding:4px|")]
    [InlineData(8, "vertical-align:baseline|", "vertical-align:baseline;padding:4px|")]
    public void A_Cell_Over_Two_Rows_Counts_In_The_First(double baseline, string overBoth, string beside)
    {
        string rows = Row([Box("td rowspan='2'", "display:table-cell;", overBoth), Box("td", "display:table-cell;", beside)])
            + Row([Box("td", "display:table-cell;", "height:20px|")]);

        AssertBaseline(baseline, $"<div style='display:inline-table'>{rows}</div>");
        AssertBaseline(baseline, $"<div style='display:inline-grid'><div style='display:table'>{rows}</div></div>");
    }

    /// <summary>
    /// The first item of a grid is the first in the first row that has any (CSS Grid §10.6), and not the first in the document.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 20, "grid-row:2|10x8", "grid-row:1|10x20")]
    [InlineData("grid-auto-flow:column", 20, "grid-column:2|10x8", "|10x20")]
    [InlineData("", 20, "grid-row:2;grid-column:1|10x8", "grid-row:1;grid-column:2|10x20")]
    [InlineData("", 8, "grid-row:1;grid-column:2|10x8", "grid-row:2;grid-column:1|10x20")]
    [InlineData("", 8, "grid-row:1;grid-column:2|10x20", "grid-row:1 / span 2;grid-column:1|10x8")]
    [InlineData("grid-template-columns:auto auto", 20, "order:1|10x8", "|10x20")]
    [InlineData("grid-template-rows:30px auto", 38, "grid-row:2|10x8")]
    [InlineData("", 8, "grid-area:1 / 1|10x8", "grid-area:1 / 1|10x20")]
    public void A_Grid_Stands_On_The_First_Item_In_Its_Rows(string grid, double baseline, params string[] items) =>
        AssertBaseline(baseline, $"<div style='display:inline-grid;align-items:start;{grid}'>"
            + string.Concat(items.Select(item => Box("div", "", item))) + "</div>");

    private static void AssertBaseline(double expected, string box)
    {
        var page = new LayoutTestPage("800px");
        var line = MarkupBoxes.Add(page.Block, $"<div>x{box}</div>");
        var x = MarkupBoxes.WordsIn(line).First();

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal(expected, x.Top + 12.8 - line.Boxes[1].Location.Y, 0.5);
        }
    }

    private static string Row(IEnumerable<string> cells) => $"<div style='display:table-row'>{string.Concat(cells)}</div>";

    private static string Box(string tag, string style, string box)
    {
        int bar = box.IndexOf('|');
        string content = box[(bar + 1)..];

        if (Regex.Match(content, @"^(\d+)x(\d+)$") is { Success: true } size)
            content = $"<div style='width:{size.Groups[1]}px;height:{size.Groups[2]}px'></div>";

        return $"<{tag} style='{style}{box[..bar]}'>{content}</{tag.Split(' ')[0]}>";
    }
}
