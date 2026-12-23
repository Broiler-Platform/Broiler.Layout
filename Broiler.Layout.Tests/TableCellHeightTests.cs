using static Broiler.Layout.Tests.TableTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The <c>height</c> of a table cell is the least its row is tall (CSS 2.1 §17.5.3): the row is as tall as the content of
/// its cells needs, and the table as its rows do.
/// </summary>
/// <remarks>
/// <para>
/// A cell was exactly as tall as its <c>height</c> or <c>max-height</c>, as a block is, and its row and the table with it.
/// With <c>height: 20px</c> around a 60px block, the table was 20px tall, and what came after it was drawn over the block.
/// </para>
/// <para>
/// All sizes are those of Chromium 159, for the markup of the tests in a font as that of the test page. A line is 16px tall.
/// The heights are given as <see cref="Heights"/> has them, that of the table before those of its cells.
/// </para>
/// </remarks>
public sealed class TableCellHeightTests
{
    /// <summary>
    /// A cell around a 60px block. The first three were as tall as they are told to be, and the next two are controls, which
    /// pass before and after.
    /// </summary>
    [Theory]
    [InlineData("height:20px", "60: 60")]
    [InlineData("max-height:20px", "60: 60")]
    [InlineData("height:20px;padding:5px;box-sizing:border-box", "70: 70")]
    [InlineData("min-height:20px", "60: 60")]
    [InlineData("height:80px", "80: 80")]
    [InlineData("height:0", "60: 60")]
    [InlineData("height:20px;padding:5px", "70: 70")]
    [InlineData("height:20px;border:3px solid", "66: 66")]
    [InlineData("height:80px;padding:5px", "90: 90")]
    [InlineData("height:80px;padding:5px;box-sizing:border-box", "80: 80")]
    [InlineData("height:calc(10px + 10px)", "60: 60")]
    [InlineData("height:calc(40px + 40px)", "80: 80")]
    [InlineData("height:2em", "60: 60")]
    [InlineData("height:5em", "80: 80")]
    [InlineData("block-size:20px", "60: 60")]
    [InlineData("block-size:80px", "80: 80")]
    [InlineData("height:max-content", "60: 60")]
    [InlineData("height:50%", "60: 60")]
    public void A_Row_Is_As_Tall_As_The_Content_Needs(string cell, string heights) =>
        Assert.Equal(heights, Heights(TableOf("", Row(Cell(cell, Block(60))))));

    /// <summary>
    /// Nor do the limits of a cell hold it, either of them, as CSS 2.1 §10.7 leaves open. A cell with
    /// <c>min-height: 80px</c> was 80px tall.
    /// </summary>
    [Theory]
    [InlineData("min-height:80px", "60: 60")]
    [InlineData("height:80px;min-height:100px", "80: 80")]
    [InlineData("height:100px;max-height:80px", "100: 100")]
    [InlineData("height:40px;max-height:20px", "60: 60")]
    [InlineData("max-block-size:20px", "60: 60")]
    public void The_Limits_Of_A_Cell_Do_Not_Hold_It(string cell, string heights) =>
        Assert.Equal(heights, Heights(TableOf("", Row(Cell(cell, Block(60))))));

    /// <summary>
    /// Every kind of content makes the row as tall as it needs, whether the cell clips it or not: lines, down to those that
    /// hold no text, margins, floats and what is in a table in the cell.
    /// </summary>
    [Theory]
    [InlineData("height:8px", "x", 16)]
    [InlineData("height:8px", "<span>x</span>", 16)]
    [InlineData("height:8px;overflow:hidden", "x", 16)]
    [InlineData("height:8px;overflow:auto", "x<br>x", 32)]
    [InlineData("max-height:8px;overflow:scroll", "x", 16)]
    [InlineData("height:20px;overflow:hidden", "<div style='height:60px'></div>", 60)]
    [InlineData("height:20px;line-height:30px", "x", 30)]
    [InlineData("height:8px;line-height:30px", "<div style='display:inline-block;width:5px;height:5px'></div>", 30)]
    [InlineData("height:8px", "<div style='margin:10px 0'>x</div>", 36)]
    [InlineData("height:20px", "<div style='float:left;width:30px;height:60px'></div>", 60)]
    [InlineData("height:20px;padding:3px", "<div style='float:left;width:30px;height:60px;margin:7px'></div>x", 80)]
    [InlineData("height:20px", "<div><div style='float:left;width:30px;height:60px'></div></div>", 60)]
    [InlineData("height:20px", "<div style='float:left;width:30px;height:60px'></div><div style='height:30px'></div>", 60)]
    [InlineData("height:20px;column-count:2;column-gap:0", "<div style='height:30px'></div><div style='height:30px'></div><div style='height:30px'></div><div style='height:30px'></div>", 60)]
    // What runs out of a block in the cell does not count.
    [InlineData("height:20px", "<div style='height:30px'><div style='height:90px'></div></div>", 30)]
    public void It_Is_So_With_Any_Content(string cell, string content, double height)
    {
        var page = new TableTestPage(TableOf("", Row(Cell(cell, content))));

        Assert.Equal((height, height), (page.Cells[0].Size.Height, page.Table.Size.Height));
        Assert.Equal(page.Table.ActualBottom, page.Next.Location.Y, 1);
    }

    /// <summary>A table in the cell is as tall as its own rows need, and so is the row around it.</summary>
    [Fact]
    public void So_Is_The_Row_Around_A_Table()
    {
        string inner = TableOf("width:100%", Row(Cell("height:10px", Block(60))));

        Assert.Equal("60: 60 60", Heights(TableOf("", Row(Cell("height:20px", inner)))));
    }

    /// <summary>
    /// A row is as tall as the tallest of its cells, by content or by <c>height</c>, and the others with it; and the next
    /// row starts below that. The first was 40px tall, and so was the text of the last 8px.
    /// </summary>
    [Fact]
    public void Cells_In_A_Row_Are_As_Tall_As_The_Tallest_Needs()
    {
        Assert.Equal("60: 60 60", Heights(TableOf("", Row(Cell("height:20px", Block(60)), Cell("height:40px")))));

        var page = new TableTestPage(TableOf("border-spacing:4px",
            Row(Cell("height:20px", Block(60)), Cell("", Block(10))),
            Row(Cell("height:20px", Block(30)), Cell("height:50px", Block(10))),
            Row(Cell("height:8px", "x"), Cell(""))));
        Assert.Equal("4+60 4+60 68+50 68+50 122+16 122+16", page.Rows());
        Assert.Equal(142, page.Table.Size.Height, 1);
    }

    /// <summary>Collapsed borders take half of theirs from the cell, as with a row that is tall enough by its height.</summary>
    [Fact]
    public void It_Is_So_With_Collapsed_Borders() =>
        Assert.Equal("68: 64", Heights(TableOf("border-collapse:collapse", Row(Cell("height:20px;border:4px solid", Block(60))))));

    /// <summary>
    /// <c>position: relative</c> moves the cell, and not what is around it: neither the end of its row nor the next cell.
    /// The first row was 5px taller for it.
    /// </summary>
    [Fact]
    public void A_Cell_That_Is_Moved_Moves_Nothing_Else()
    {
        var page = new TableTestPage(TableOf("",
            Row(Cell("position:relative;top:5px;left:7px;width:100px;height:20px", Block(60)), Cell("")),
            Row(Cell("", Block(10)), Cell(""))));

        Assert.Equal("5+60 0+60 60+10 60+10", page.Rows());
        Assert.Equal(100, page.Cells[1].Location.X, 1);
        Assert.Equal(70, page.Table.Size.Height, 1);
    }

    /// <summary>
    /// The cells are in the table wherever it is, also above the page or beside it. They began at the edge of the page there,
    /// where they were in sight, and a table as tall as they need would reach down to them.
    /// </summary>
    [Theory]
    [InlineData("top:-300px")]
    [InlineData("top:-20px")]
    [InlineData("top:0;left:-9999px")]
    public void It_Is_So_Out_Of_Sight(string inset)
    {
        string table = TableOf("height:100px", Row(Cell("height:20px", Block(60))), Row(Cell("", Block(60))));
        var page = new TableTestPage($"<div style='position:relative;height:50px'><div style='position:absolute;width:500px;{inset}'>{table}</div></div>");

        Assert.Equal((120, "0+60 60+60"), (page.Table.Size.Height, page.Rows()));
        Assert.Equal(page.Table.Location.X, page.Cells[0].Location.X);
    }

    /// <summary>
    /// A table that avoids breaks takes a row that does not fit on its page to the next, and goes by the height that the row
    /// needs. A page is 200px high here, and the table begins 90px down the first one, where its first row alone would fit:
    /// that goes on with the second. All five were 20px tall, and stayed.
    /// </summary>
    [Fact]
    public void Rows_Go_On_To_The_Next_Page_By_Their_Height()
    {
        string row = Row(Cell("height:20px", Block(60)));
        var page = new TableTestPage($"<div>{Block(90)}{TableOf("page-break-inside:avoid", row, row, row, row, row)}</div>", viewHeight: 200);

        Assert.Equal((90, "111+60 171+60 231+60 311+60 371+60"), (page.Table.Location.Y, page.Rows()));
        Assert.Equal(page.Table.ActualBottom, page.Next.Location.Y, 1);
    }

    /// <summary>The same comes out of a second layout of the page, which starts with the sizes of the first.</summary>
    [Fact]
    public void A_Second_Layout_Comes_To_The_Same()
    {
        string table = TableOf("height:200px",
            Row(Cell("height:20px;vertical-align:middle", Block(60)), Cell("height:40px", "<div style='height:50%'>x</div>")),
            Row(Cell("max-height:8px", "x"), Cell("vertical-align:bottom", "x")));

        var once = new TableTestPage(table);
        var twice = new TableTestPage(table, layouts: 2);

        Assert.Equal(once.Rows(), twice.Rows());
        Assert.Equal(once.Place(once.Content), twice.Place(twice.Content));
        Assert.Equal(once.TextTop(once.Cells[3]), twice.TextTop(twice.Cells[3]));
    }

    private static string Heights(string table) => new TableTestPage(table).Heights();
}
