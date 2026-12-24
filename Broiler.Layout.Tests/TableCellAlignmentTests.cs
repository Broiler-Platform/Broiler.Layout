using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;
using static Broiler.Layout.Tests.TableTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The content of a table cell is aligned, by <c>vertical-align</c> or <c>align-content</c>, in the room that its row leaves
/// it: how much taller the row is than the content makes the cell (CSS Box Alignment 3 §6.2).
/// </summary>
/// <remarks>
/// <para>
/// The room was what is below the lowest box or word in the cell, whatever that was, and in a table with a height the
/// content was aligned twice, the second time from where the first had put it. <c>align-content</c> went by the
/// <c>height</c> of the cell, and <c>vertical-align</c> was added to it.
/// </para>
/// <para>
/// All sizes are those of Chromium 159. A line is 16px tall.
/// </para>
/// </remarks>
public sealed class TableCellAlignmentTests
{
    /// <summary>
    /// A text and a 30px block, in a row that is 100px tall by the <c>height</c> of the cell, by the cell beside it and by the
    /// table. The last put them 6px and 2.5px too low in the middle.
    /// </summary>
    [Theory]
    [InlineData("vertical-align:middle", 42, 35)]
    [InlineData("vertical-align:bottom", 84, 70)]
    [InlineData("vertical-align:top", 0, 0)]
    [InlineData("align-content:center", 42, 35)]
    [InlineData("align-content:end", 84, 70)]
    [InlineData("align-content:space-around", 42, 35)]
    [InlineData("align-content:start;vertical-align:bottom", 0, 0)]
    [InlineData("align-content:end;vertical-align:middle", 84, 70)]
    public void Content_Is_Aligned_In_The_Room_Its_Row_Leaves_It(string alignment, double text, double block)
    {
        foreach (var (table, cell, beside) in new[] { ("", "height:100px", 0), ("", "height:20px", 100), ("", "", 100), ("height:100px", "height:40px", 0), ("height:100px", "", 0) })
        {
            var ofText = new TableTestPage(TableOf(table, Row(Cell($"{cell};{alignment}", "x"), Cell("", Block(beside)))));
            var ofBlock = new TableTestPage(TableOf(table, Row(Cell($"{cell};{alignment}", Block(30)), Cell("", Block(beside)))));

            Assert.Equal((table, cell, beside, $"{text}", $"{block}+30"),
                (table, cell, beside, ofText.TextTop(ofText.Cells[0]), ofBlock.Place(ofBlock.Content)));
        }
    }

    /// <summary>
    /// Content that is as tall as the cell, or would be taller, stays where it is: at its top, unless <c>unsafe</c> moves it
    /// above that. A line that is taller than its text was moved down in a cell of its height, by 3.5px here.
    /// </summary>
    [Theory]
    [InlineData("vertical-align:middle;line-height:30px", "x", 7)]
    [InlineData("vertical-align:bottom;line-height:30px", "x", 7)]
    [InlineData("vertical-align:middle;height:8px", "x", 0)]
    [InlineData("vertical-align:bottom;height:8px", "x", 0)]
    [InlineData("align-content:center;height:8px", "x", 0)]
    [InlineData("align-content:unsafe end;height:8px", "x", 0)]
    [InlineData("vertical-align:middle", "<div style='margin:8px 0 14px'>x</div>", 8)]
    public void There_Is_No_Room_In_A_Cell_As_Tall_As_Its_Content(string cell, string content, double top)
    {
        var page = new TableTestPage(TableOf("", Row(Cell(cell, content))));

        Assert.Equal($"{top}", page.TextTop(page.Cells[0]));
    }

    /// <summary>
    /// The room is what the content leaves, not what is below its lowest box: one that runs out of the block it is in, that
    /// is positioned or moved, or a margin at the end.
    /// </summary>
    [Theory]
    [InlineData("<div style='height:30px'><div style='height:90px'></div></div>", "35+30")]
    [InlineData("<div style='position:relative;height:30px'><div style='position:absolute;height:200px;width:5px'></div></div>", "35+30")]
    [InlineData("<div style='position:relative;top:20px;height:30px'></div>", "55+30")]
    [InlineData("<div style='margin:8px 0 14px;height:30px'></div>", "32+30")]
    [InlineData("<div style='float:left;width:20px;height:30px'></div>", "35+30")]
    [InlineData("<div style='height:50%'></div>", "25+50")]
    public void What_Is_Around_The_Content_Takes_No_Part(string content, string place)
    {
        foreach (string alignment in (string[])["vertical-align:middle", "align-content:center"])
        {
            var page = new TableTestPage(TableOf("", Row(Cell("height:100px;" + alignment, content))));

            Assert.Equal((alignment, place), (alignment, page.Place(page.Content)));
        }
    }

    /// <summary>
    /// What its own <c>top</c> or <c>bottom</c> places in the cell does not move with the content, whether it is in the
    /// content or beside it. Without them, a positioned box is where the content has it, and does.
    /// </summary>
    [Theory]
    [InlineData("top:0", "0+10")]
    [InlineData("bottom:0", "90+10")]
    [InlineData("left:0", "58+10")]
    public void What_Is_Positioned_By_Itself_Does_Not_Move_With_The_Content(string inset, string place)
    {
        foreach (string content in (string[])["<div>x</div>{0}", "<div>x{0}</div>"])
        {
            string box = $"<div style='position:absolute;width:10px;height:10px;{inset}'></div>";
            var page = new TableTestPage(TableOf("", Row(Cell("position:relative;height:100px;vertical-align:middle", string.Format(content, box)))));
            var positioned = MarkupBoxes.InDocumentOrder(page.Cells[0]).Single(b => b.Position == "absolute");

            Assert.Equal((content, "42", place), (content, page.TextTop(page.Cells[0]), page.Place(positioned)));
        }
    }

    /// <summary>
    /// All of it at once, after a second layout, too: the content of a row that got a part of the height of the table moves
    /// with the row, 100px down here, it is centred once, 45px down, and what runs out of it takes no part in that.
    /// </summary>
    [Fact]
    public void Content_Is_Where_Its_Row_Is_And_Centred_Once()
    {
        Action<CssBox> ten = Item("height:10px"), fifty = Item("height:50px");

        AssertPlaces("0,0 80x200(0,0 80x100(0,0 80x10) 0,100 80x100(0,100 80x10))",
            Table("height:200px", Row("top", ten), Row("top", ten)));
        AssertPlaces("0,0 80x100(0,0 40x100(0,45 40x10) 40,0 40x100(40,0 40x50))",
            Table("height:100px", Item("display:table-row", Cell("middle", ten), Cell("top", fifty))));
        AssertPlaces("0,0 80x100(0,0 80x100(0,45 80x10(0,45 80x50)))",
            Table("height:100px", Row("middle", Item("height:10px", fifty))));

        static Action<CssBox> Table(string style, params Action<CssBox>[] rows) => Item("display:table;width:80px;" + style, rows);
        static Action<CssBox> Row(string alignment, Action<CssBox> content) => Item("display:table-row", Cell(alignment, content));
        static Action<CssBox> Cell(string alignment, Action<CssBox> content) =>
            Item("display:table-cell;vertical-align:" + alignment, content);
    }
}
