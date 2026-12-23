using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// How the rows of a table share out a height that is more than they need: that of the table, or of a cell that spans them
/// (<see cref="TableRowHeights"/>).
/// </summary>
/// <remarks>
/// <para>
/// All rows took the same of a table's, and the last row took all that a cell needed. So a row with a height of its own did
/// not keep it: in a 300px table, one of <c>height: 50px</c> above a row of 16px was 167px tall.
/// </para>
/// <para>
/// A row is written as the <c>height</c> of its cell and that of the block in it, <c>50px/10</c>, either of which may be
/// missing. All sizes are those of Chromium 159, given by where a cell is and how tall it is.
/// </para>
/// </remarks>
public sealed class TableRowHeightsTests
{
    /// <summary>The rows of a 300px table.</summary>
    [Theory]
    // Those without a height take it, in proportion to how tall they are.
    [InlineData("/16 /16", "0+150 150+150")]
    [InlineData("/16 /48", "0+75 75+225")]
    [InlineData("50px/10 /16", "0+50 50+250")]
    [InlineData("/16 50px/10", "0+250 250+50")]
    [InlineData("50px/10 50px/10 /16", "0+50 50+50 100+200")]
    [InlineData("/16 /48 50px/10", "0+62.5 62.5+187.5 250+50")]
    // The empty ones do if there is no other, those without a height before those with one.
    [InlineData("/16 /", "0+300 300+0")]
    [InlineData("50px/10 / /", "0+50 50+125 175+125")]
    [InlineData("50px/10 / 0/", "0+50 50+250 300+0")]
    [InlineData("50px/10 0/", "0+50 50+250")]
    [InlineData("/ /", "0+150 150+150")]
    // Where all have a height and content, they all grow.
    [InlineData("50px/10 20px/20", "0+214.3 214.3+85.7")]
    [InlineData("30px/ 30px/", "0+150 150+150")]
    public void Rows_Without_A_Height_Take_The_Height_Of_The_Table(string rows, string places) =>
        AssertRows(places, "height:300px", $"body {rows}");

    /// <summary>
    /// A percentage is one of the table's height, which no other row has to give way for: the percentages get no more than is
    /// left, and 100% together. A row of <c>100%</c> was as tall as the table, wherever it was in it.
    /// </summary>
    [Theory]
    [InlineData("50%/10 /16", "0+150 150+150")]
    [InlineData("10%/10 /16", "0+30 30+270")]
    [InlineData("10%/10 50px/10", "0+112.5 112.5+187.5")]
    [InlineData("50px/10 100%/10 /16", "0+50 50+234 284+16")]
    [InlineData("100%/10 100%/10", "0+290 290+10")]
    [InlineData("50%/200 /16", "0+200 200+100")]
    [InlineData("calc(100%/4)/10 /16", "0+75 75+225")]
    [InlineData("calc(50%-10px)/16 /16", "0+150 150+150")]
    public void A_Percentage_Takes_What_The_Table_Has_Left(string rows, string places)
    {
        AssertRows(places, "height:300px", $"body {rows}");
        AssertRows(places, "min-height:300px", $"body {rows}");
    }

    /// <summary>
    /// Rows with a length, a percentage and neither beside each other, in a 200px table with 10px in each cell. All of them
    /// grew by the same, and one of <c>100%</c> ran out of the table.
    /// </summary>
    [Theory]
    [InlineData("30px/10 /10 20px/10", "0+30 30+150 180+20")]
    [InlineData("30px/10 100%/10 20px/10", "0+30 30+150 180+20")]
    [InlineData("30px/10 50%/10 20px/10", "0+40 40+133.3 173.3+26.7")]
    [InlineData("60%/10 60%/10", "0+120 120+80")]
    [InlineData("100%/10 100%/10", "0+190 190+10")]
    [InlineData("10%/10 /10 /10", "0+20 20+90 110+90")]
    public void Rows_Of_Every_Kind_Come_To_The_Height_Of_The_Table(string rows, string places) =>
        AssertRows(places, "height:200px", $"body {rows}");

    /// <summary>The spacing between the rows is part of the table's height, and of what a percentage is one of.</summary>
    [Theory]
    [InlineData("50px/10 /16", "6+50 62+232")]
    [InlineData("50%/10 /16", "6+144 156+138")]
    [InlineData("/16 /48", "6+70.5 82.5+211.5")]
    public void Spacing_Is_Left_Out(string rows, string places) =>
        AssertRows(places, "height:300px;border-spacing:6px", $"body {rows}");

    /// <summary>
    /// The body of the table grows, and not its header and footer, which only do without one. Several groups in it grow in
    /// proportion to how tall they are, whatever is in them, and a percentage is one of the height of its group.
    /// </summary>
    [Theory]
    [InlineData("head /16 body /16 foot /16", "0+16 16+268 284+16")]
    [InlineData("head /16 body 50px/10", "0+16 16+284")]
    [InlineData("head 50%/10 body /16", "0+10 10+290")]
    [InlineData("head /16 foot 50px/10", "0+72.7 72.7+227.3")]
    [InlineData("body /16 body /48", "0+75 75+225")]
    [InlineData("body /16 50px/10 body /16", "0+191.5 191.5+50 241.5+58.5")]
    [InlineData("head /48 body 50%/10 /16", "0+48 48+126 174+126")]
    [InlineData("body / body /", "0+150 150+150")]
    public void The_Body_Of_The_Table_Grows(string groups, string places) => AssertRows(places, "height:300px", groups);

    /// <summary>
    /// A body without a row takes what a table is taller than its header and its footer, too, and counts as one that is 0px
    /// tall beside others. The header of a table that waits for its data was as tall as the table.
    /// </summary>
    [Theory]
    [InlineData("head /16 body", "0+16")]
    [InlineData("body foot /16", "284+16")]
    [InlineData("head /16 body foot /16", "0+16 284+16")]
    [InlineData("head 50%/16 body body", "0+16")]
    [InlineData("body foot /16", "272+16", "border-spacing:6px")]
    [InlineData("head /16 body foot /16", "6+16 272+16", "border-spacing:6px")]
    [InlineData("head body /16 foot", "6+276", "border-spacing:6px")]
    [InlineData("body /16 body", "0+300")]
    [InlineData("body body /16 body /48", "0+75 75+225")]
    [InlineData("body body / body /", "100+100 200+100")]
    public void So_Does_A_Body_Without_Rows(string groups, string places, string table = "")
    {
        AssertRows(places, "height:300px;" + table, groups);
        AssertRows(places, "min-height:300px;" + table, groups);
    }

    /// <summary>
    /// The rows that a 200px cell spans, here in the first column, share in what it needs more than they have. Those without
    /// a height take it, a percentage being none here, and an empty row only does if they all are.
    /// </summary>
    [Theory]
    [InlineData("/16 /16", "0+100 100+100")]
    [InlineData("/16 /48", "0+50 50+150")]
    [InlineData("/16 50px/10", "0+150 150+50")]
    [InlineData("50px/10 /16", "0+50 50+150")]
    [InlineData("50px/10 20px/20", "0+142.9 142.9+57.1")]
    [InlineData("50px/10 /", "0+200 200+0")]
    [InlineData("/ /", "0+0 0+200")]
    [InlineData("50%/10 50px/10", "0+150 150+50")]
    [InlineData("50px/10 /16 50px/10", "0+50 50+100 150+50")]
    public void Rows_Without_A_Height_Take_What_A_Spanning_Cell_Needs(string rows, string places) =>
        AssertRows("0+200 " + places, "", $"body {rows}", (0, 0, "/200"));

    /// <summary>
    /// A cell spanning rows is as tall as its content needs, by <c>height</c> or not, and grows with its rows in a table with
    /// a height. It was as tall as its <c>height</c>, and stayed as tall in a taller table.
    /// </summary>
    [Theory]
    [InlineData("20px/60", "", "0+60 0+30 30+30")]
    [InlineData("100px/60", "", "0+100 0+50 50+50")]
    [InlineData("20px/10", "", "0+32 0+16 16+16")]
    [InlineData("50%/60", "", "0+60 0+30 30+30")]
    [InlineData("20px/60", "height:200px", "0+200 0+100 100+100")]
    [InlineData("/60", "height:200px;border-spacing:6px", "6+188 6+91 103+91")]
    public void A_Spanning_Cell_Is_As_Tall_As_Its_Content_And_Its_Rows(string cell, string table, string places) =>
        AssertRows(places, table, "body /16 /16", (0, 0, cell));

    /// <summary>
    /// Of cells that span rows among the same ones, those with fewer rows go first. A row in which another starts to span,
    /// after the first, takes all that one needs.
    /// </summary>
    [Fact]
    public void Several_Spanning_Cells()
    {
        AssertRows("0+200 0+172.4 0+86.2 86.2+86.2 172.4+27.6", "", "body /16 /16 /16", (0, 3, "/200"), (0, 2, "/100"));
        AssertRows("0+200 0+16 16+184 16+134 150+50", "", "body /16 /16 /16", (0, 3, "/200"), (1, 2, "/100"));
        AssertRows("0+100 0+50 50+50 100+60 100+30 130+30", "", "body /16 /16 /16 /16", (0, 2, "/100"), (2, 2, "/60"));
    }

    /// <summary>It is so in the header, too. The rows there did not grow for one at all.</summary>
    [Fact]
    public void A_Spanning_Cell_In_The_Header() =>
        AssertRows("0+100 0+50 50+50 100+16", "", "head /16 /16 body /16", (0, 2, "/100"));

    /// <summary>
    /// What is in a cell moves with its row. The text of the second row stayed where the row was without the height of the
    /// table, 16px down.
    /// </summary>
    [Theory]
    [InlineData("vertical-align:top", "0", "50")]
    [InlineData("vertical-align:middle", "17", "67")]
    [InlineData("vertical-align:bottom", "34", "84")]
    public void What_Is_In_A_Row_Moves_With_It(string alignment, string first, string second)
    {
        string cell = TableTestPage.Cell(alignment, "x");
        var page = new TableTestPage(TableTestPage.TableOf("height:100px", TableTestPage.Row(cell), TableTestPage.Row(cell)));

        Assert.Equal((first, second), (page.TextTop(page.Cells[0]), page.TextTop(page.Cells[1])));
    }

    /// <summary>
    /// Lays out a table with the row groups of <paramref name="groups"/> and, before the cell of the row that each of
    /// <paramref name="spans"/> starts in, a cell that spans that many rows, or all of them for 0. The rows have to be where
    /// their cells are, too (<see cref="CssBox.RowBounds"/>), after one layout and after two.
    /// </summary>
    private static void AssertRows(string places, string table, string groups, params (int Row, int Rows, string Cell)[] spans)
    {
        const string reset = "padding:0;vertical-align:top;";
        int row = 0, rows = groups.Split(' ').Count(part => part.Contains('/'));

        string Cell(string cell, string span = "")
        {
            int slash = cell.LastIndexOf('/');
            string height = cell[..slash].Replace("-", " - "), block = cell[(slash + 1)..];
            string style = height.Length > 0 ? $"height:{height}" : "", content = block.Length > 0 ? TableTestPage.Block(int.Parse(block)) : "";
            return $"<td{span} style='display:table-cell;{reset}{style}'>{content}</td>";
        }

        string markup = string.Concat(System.Text.RegularExpressions.Regex.Split(groups, " (?=body|head|foot)").Select(group =>
        {
            string[] parts = group.Split(' ');
            string display = parts[0] switch { "head" => "table-header-group", "foot" => "table-footer-group", _ => "table-row-group" };
            string content = string.Concat(parts.Skip(1).Select(cell =>
            {
                string before = string.Concat(spans.Where(span => span.Row == row).Select(span =>
                    Cell(span.Cell, $" rowspan='{(span.Rows == 0 ? rows : span.Rows)}'")));
                row++;
                return $"<tr style='display:table-row'>{before}{Cell(cell)}</tr>";
            }));
            return $"<t{parts[0]} style='display:{display}'>{content}</t{parts[0]}>";
        }));

        foreach (int layouts in (int[])[1, 2])
        {
            var page = new TableTestPage($"<table style='display:table;border-spacing:0;width:300px;{table}'>{markup}</table>", layouts);
            Assert.Equal((layouts, places), (layouts, page.Rows()));
            Assert.Equal(page.Table.ActualBottom, page.Next.Location.Y, 1);

            foreach (CssBox cell in page.Cells.Where(static cell => HtmlTableSpans.GetRowSpan(cell) == 1))
            {
                var bounds = Assert.NotNull(cell.ParentBox!.RowBounds);
                Assert.Equal(cell.Location.Y, bounds.Top, 1);
                Assert.Equal(cell.ActualBottom, bounds.Bottom, 1);
            }
        }
    }
}
