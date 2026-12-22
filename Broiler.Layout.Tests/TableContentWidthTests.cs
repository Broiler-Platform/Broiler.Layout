namespace Broiler.Layout.Tests;

/// <summary>
/// A table is as wide as its columns, seen from outside as well as inside, and with an auto width it fills
/// its container only as far as its side margins let it (CSS 2.1 §17.5.2).
/// </summary>
/// <remarks>
/// A box around a table measured the table row by row, and so one whose rows have their widest cells in
/// different columns too narrow for it. Every width here is Chromium's.
/// </remarks>
public sealed class TableContentWidthTests
{
    private static LayoutTestPage Page(string width, string markup)
    {
        var page = new LayoutTestPage(width);
        page.Add(markup);
        page.Layout();
        return page;
    }

    /// <summary>
    /// The box and the table in it are as wide as the columns, with the borders, the padding and the spacing
    /// around them, whether there is room for each cell on one line or not.
    /// </summary>
    [Theory]
    [InlineData("", "<tr><td>wwwww w</td><td>w</td></tr><tr><td>w</td><td>w wwww</td></tr>", 104, 72)]
    [InlineData("", "<tr><td>ww w</td></tr><tr><td>w</td><td>wwww</td></tr>", 64, 48)]
    [InlineData("border-spacing:4px;padding:0 3px;border-left-width:5px;border-left-style:solid", "<tr><td>ww w</td><td style='padding:0 6px'>w</td></tr>", 75, 59)]
    [InlineData("", "<caption>wwwwwww w</caption><tr><td>w w</td></tr>", 56, 56)]
    [InlineData("", "<tr><td>www ww </td></tr>", 48, 24)]
    [InlineData("margin:0 10px", "<tr><td>www ww</td><td>w</td></tr>", 56, 32)]
    public void A_Box_Around_A_Table_Is_As_Wide_As_Its_Columns(string style, string rows, float width, float narrow)
    {
        string markup = $"<div id='x' style='float:left'><table id='t' style='{style}'>{rows}</table></div>";
        float margins = style.StartsWith("margin", StringComparison.Ordinal) ? 20 : 0;

        var page = Page("400px", markup);
        Assert.Equal(width, page["t"].Size.Width, 1);
        Assert.Equal(width + margins, page["x"].Size.Width, 1);

        page = Page("0px", markup);
        Assert.Equal(narrow, page["t"].Size.Width, 1);
        Assert.Equal(narrow + margins, page["x"].Size.Width, 1);
    }

    /// <summary>
    /// A table of more text than fits fills its container less its margins: in 100px, with 20px on its left,
    /// it is 80px wide. It was 100px wide, and ran out of its container by its margin.
    /// </summary>
    [Theory]
    [InlineData("0 0 0 20px", 20, 80)]
    [InlineData("0 15px 0 20px", 20, 65)]
    [InlineData("0 0 0 -20px", -20, 120)]
    [InlineData("0 90px 0 0", 0, 24)]
    public void A_Table_Leaves_Its_Margins_Room(string margin, float left, float width)
    {
        var page = Page("100px", $"<table id='t' style='margin:{margin}'><tr><td id='x'>www www www www www www</td></tr></table>");

        Assert.Equal(left, page["t"].Location.X, 1);
        Assert.Equal(width, page["t"].Size.Width, 1);
        Assert.Equal(left, page["x"].Location.X, 1);
        Assert.Equal(width, page["x"].Size.Width, 1);
    }

    /// <summary>
    /// A table is no narrower than its columns need, whatever width it asks for, unless its layout is fixed. The
    /// box around it was as wide as the table asked to be.
    /// </summary>
    [Theory]
    [InlineData("width:0", 32)]
    [InlineData("width:20px", 32)]
    [InlineData("width:100px", 100)]
    [InlineData("width:20px;table-layout:fixed", 20)]
    public void A_Box_Around_A_Table_With_A_Width_Has_Room_For_Its_Columns(string style, float width)
    {
        foreach (string outer in new[] { "float:left", "display:inline-block" })
        {
            var page = Page("400px", $"<div id='x' style='{outer}'><table id='t' style='{style}'><tr><td style='padding:0 4px'>www w</td></tr></table></div>");

            Assert.Equal(width, page["t"].Size.Width, 1);
            Assert.Equal(width, page["x"].Size.Width, 1);
        }
    }

    /// <summary>
    /// The cells of a row are side by side where it is in no table too, as Broiler.HTML leaves some rows in
    /// inline boxes.
    /// </summary>
    [Fact]
    public void A_Row_In_No_Table_Is_As_Wide_As_Its_Cells_Together() =>
        Assert.Equal(40, Page("400px", "<div id='x' style='float:left'><tr><td>www</td><td>ww</td></tr></div>")["x"].Size.Width, 1);
}
