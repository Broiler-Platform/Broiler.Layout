using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The lines between which <c>grid-column</c> and <c>grid-row</c> put an item (CSS Grid §8), and where the tracks are that
/// they are the edges of.
/// </summary>
/// <remarks>
/// A box is given as <c>left,top,width,height</c>, from the top left of the page, where the grid is, and every number is
/// Chromium 159's.
/// </remarks>
public sealed class GridLineTests
{
    /// <summary>
    /// A line is one by its name, from either end of the grid, and a span counts the lines of a name (§8.3). Where the grid
    /// has fewer of the name, the implicit lines have it: the third <c>x</c> is the first line after the grid, and there is
    /// one of them before the grid for a third last <c>y</c>. An item names them with the edges of an area as well, by
    /// <c>z-start</c> and <c>z-end</c>. A name that was not there placed nothing, and one in a span was no name.
    /// </summary>
    [Theory]
    [InlineData("x / y", "0,0,50,20")]
    [InlineData("y", "50,0,60,20")]
    [InlineData("2 x", "110,0,70,20")]
    [InlineData("x 2", "110,0,70,20")]
    [InlineData("-1 x", "110,0,70,20")]
    [InlineData("3 x", "250,0,30,20")]
    [InlineData("-3 y", "0,0,30,20")]
    [InlineData("z", "50,0,130,20")]
    [InlineData("1 / span y", "0,0,50,20")]
    [InlineData("1 / span 2 y", "0,0,180,20")]
    [InlineData("1 / span 3 y", "0,0,250,20")]
    [InlineData("x / span x", "0,0,110,20")]
    [InlineData("span x / -1", "110,0,110,20")]
    [InlineData("span 2 y / 1", "0,0,60,20")]
    [InlineData("span x", "0,0,50,20")]
    [InlineData("span 2 x", "0,0,50,20")]
    public void An_Item_Is_Between_The_Lines_It_Names(string column, string expected) =>
        Assert.Equal(expected, GridItems(
            "width:400px;grid-template-columns:[x] 50px [y z-start] 60px [x] 70px [y z-end] 40px;grid-auto-columns:30px",
            "grid-column:" + column));

    /// <summary>
    /// Lines in the wrong order change places, and between two that are the same there is one track (§8.3.1). Of two spans,
    /// the first counts. An item before the first line adds a column there, which an item without a line, as the second here,
    /// can be in or after: a grid with one of each was laid out as one column.
    /// </summary>
    [Theory]
    [InlineData("3 / 1", "0,0,110,20 110,0,70,20")]
    [InlineData("4 / 2", "50,0,130,20 0,20,50,20")]
    [InlineData("2 / 2", "50,0,60,20 110,0,70,20")]
    [InlineData("span 2 / span 3", "0,0,110,20 110,0,70,20")]
    [InlineData("span 2 / 2", "0,0,80,20 80,0,60,20")]
    [InlineData("-5", "0,0,30,20 30,0,50,20")]
    [InlineData("-5 / 1", "0,0,30,20 30,0,50,20")]
    [InlineData("auto / -4", "0,0,30,20 30,0,50,20")]
    public void Two_Sides_Make_An_Area(string column, string expected) =>
        Assert.Equal(expected, GridItems(
            "width:400px;grid-template-columns:50px 60px 70px;grid-auto-columns:30px", "grid-column:" + column, ""));

    /// <summary>
    /// Items without a line fill the cells of all columns there are (§8.5): one that a row alone puts after its last column
    /// makes a column for those as well, and one before the first line, too. The fourth item went below both rows.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:50px 60px;grid-template-rows:auto auto", "0,0,50,20 50,0,60,20 50,20,60,20 110,0,40,20 110,20,40,20",
        "grid-row:1 / 3;grid-column:1", "", "grid-row:2;grid-column:2", "", "grid-row:2")]
    [InlineData("grid-template-columns:50px 60px", "0,0,40,20 40,0,50,20 90,0,60,20 0,20,40,20", "grid-column:-4", "", "", "")]
    public void Items_Without_A_Line_Fill_The_Cells_That_Are_Left(string grid, string expected, params string[] items) =>
        Assert.Equal(expected, GridItems("width:300px;grid-auto-columns:40px;" + grid, items));

    /// <summary>
    /// A row before the first is an implicit one, 30px tall. Without a template it is all there is, and there was a second
    /// one of 30px after it.
    /// </summary>
    [Theory]
    [InlineData("grid-auto-rows:30px", "0,0,300,30 0,0,300,30")]
    [InlineData("grid-auto-rows:30px;grid-template-rows:20px", "0,0,300,50 0,0,300,30")]
    public void Rows_Before_The_First_Are_Implicit(string rows, string expected)
    {
        var page = new LayoutTestPage("300px");
        var grid = Styled(page.Block, "display:grid;" + rows);
        var item = Styled(grid, "grid-row:-3");
        page.Layout();

        Assert.Equal(expected, Boxes(grid, item));
    }

    /// <summary>
    /// Two columns of 200px in a grid that is 300px wide are aligned like narrower ones, and reach out of it at the left with
    /// <c>center</c> and <c>end</c>. The keywords that share out space, and <c>safe</c>, have them start where the grid does.
    /// <c>left</c> and <c>right</c> are the same sides in right-to-left text.
    /// </summary>
    [Theory]
    [InlineData("ltr", "center", "-50,0,200,20 150,0,200,20")]
    [InlineData("ltr", "end", "-100,0,200,20 100,0,200,20")]
    [InlineData("ltr", "right", "-100,0,200,20 100,0,200,20")]
    [InlineData("ltr", "safe center", "0,0,200,20 200,0,200,20")]
    [InlineData("ltr", "space-between", "0,0,200,20 200,0,200,20")]
    [InlineData("rtl", "center", "150,0,200,20 -50,0,200,20")]
    [InlineData("rtl", "end", "200,0,200,20 0,0,200,20")]
    [InlineData("rtl", "left", "200,0,200,20 0,0,200,20")]
    [InlineData("rtl", "right", "100,0,200,20 -100,0,200,20")]
    [InlineData("rtl", "start", "100,0,200,20 -100,0,200,20")]
    public void Columns_Wider_Than_The_Grid_Are_Aligned(string direction, string alignment, string expected) =>
        Assert.Equal(expected, GridItems(
            $"width:300px;grid-template-columns:200px 200px;direction:{direction};justify-content:{alignment}",
            "direction:" + direction, "direction:" + direction));

    /// <summary>So are two rows of 60px in a grid that is 100px tall.</summary>
    [Theory]
    [InlineData("center", "0,-10,300,20 0,50,300,20")]
    [InlineData("end", "0,-20,300,20 0,40,300,20")]
    [InlineData("space-evenly", "0,0,300,20 0,60,300,20")]
    public void Rows_Taller_Than_The_Grid_Are_Aligned(string alignment, string expected) =>
        Assert.Equal(expected, GridItems("width:300px;height:100px;grid-template-rows:60px 60px;align-content:" + alignment, "", ""));

    /// <summary>
    /// A grid with nothing in it is as tall as the rows of its template and the gutters between them, or those of its areas.
    /// It was 0px tall.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:50px 60px;grid-template-rows:20px 30px;row-gap:5px", 55)]
    [InlineData("grid-template-areas:\"a b\" \"c d\" \"e f\";grid-auto-rows:15px;row-gap:5px", 55)]
    [InlineData("grid-template-columns:50px 60px", 0)]
    public void An_Empty_Grid_Is_As_Tall_As_Its_Rows(string style, int height)
    {
        var page = new LayoutTestPage("300px");
        var grid = Styled(page.Block, "display:grid;" + style);
        page.Layout();

        Assert.Equal($"0,0,300,{height}", Boxes(grid));
    }

    /// <summary>
    /// A line beyond all that a grid can have does no harm, however large its number, and one is not taken for a number by
    /// its name.
    /// </summary>
    [Theory]
    [InlineData("99999999999")]
    [InlineData("-99999999999 x")]
    [InlineData("2147483647 / -2147483648")]
    [InlineData("-2147483648 x")]
    [InlineData("span 2147483647 / -1")]
    [InlineData("1 / span 99999999999 x")]
    public void A_Line_Can_Have_Any_Number(string column)
    {
        const string Grid = "width:300px;grid-template-columns:[x] 50px [infinity] 60px [x] 70px;";
        Assert.StartsWith("0,0,", GridItems(Grid, "grid-column:" + column), StringComparison.Ordinal);
        Assert.Equal("50,0,60,20", GridItems(Grid, "grid-column:infinity"));
    }
}
