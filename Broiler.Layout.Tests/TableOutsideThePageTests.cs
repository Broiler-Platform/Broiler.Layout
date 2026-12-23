using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A table that is moved above the top of the page, or past its left side, has its cells in it there.
/// </summary>
/// <remarks>
/// They were at the top or the left of the page, and the table reached down or across to them: with
/// <c>margin-top: -50px</c>, a 50px table was 100px tall, and what came after it below it all. All numbers are measured
/// in Chromium 159.
/// </remarks>
public sealed class TableOutsideThePageTests
{
    /// <summary>
    /// Rows of 20 and 30px begin at -50 and -30px, and a 10px block after the table where they end, at the top of the
    /// page.
    /// </summary>
    [Fact]
    public void A_Table_Above_The_Page_Has_Its_Rows_There()
    {
        var page = new LayoutTestPage("200px");
        var table = Table(page, "margin-top:-50px");
        var cells = new[] { Cell(table, "width:30px;height:20px"), Cell(table, "width:30px;height:30px") };
        var next = Styled(page.Block, "height:10px");

        page.Layout();

        Assert.Equal((-50, 50), (table.Location.Y, table.Size.Height));
        Assert.Equal([(-50, 20), (-30, 30)], cells.Select(cell => (cell.Location.Y, cell.Size.Height)));
        Assert.Equal(0, next.Location.Y);
    }

    /// <summary>Cells of 30 and 40px begin at -50 and -20px, and the table is 70px wide.</summary>
    [Fact]
    public void A_Table_Left_Of_The_Page_Has_Its_Columns_There()
    {
        var page = new LayoutTestPage("200px");
        var table = Table(page, "margin-left:-50px");
        var row = Styled(table, "display:table-row");
        var cells = new[] { "30px", "40px" }.Select(width =>
        {
            var cell = Styled(row, "display:table-cell");
            Styled(cell, $"width:{width};height:20px");
            return cell;
        }).ToArray();

        page.Layout();

        Assert.Equal((-50, 70), (table.Location.X, table.Size.Width));
        Assert.Equal([(-50, 30), (-20, 40)], cells.Select(cell => (cell.Location.X, cell.Size.Width)));
    }

    private static Engine.CssBox Table(LayoutTestPage page, string style) =>
        Styled(page.Block, "display:table;border-spacing:0;" + style);

    /// <summary>A cell, alone in a new row of <paramref name="table"/>, with a box of <paramref name="style"/> in it.</summary>
    private static Engine.CssBox Cell(Engine.CssBox table, string style)
    {
        var cell = Styled(Styled(table, "display:table-row"), "display:table-cell");
        Styled(cell, style);
        return cell;
    }
}
