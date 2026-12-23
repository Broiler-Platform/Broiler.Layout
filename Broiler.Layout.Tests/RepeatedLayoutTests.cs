namespace Broiler.Layout.Tests;

/// <summary>
/// A page comes out the same however often it is laid out: again when the window changes its size, and twice before it is
/// drawn on an image that is as large as the page.
/// </summary>
/// <remarks>
/// <para>
/// Text and a <c>&lt;br&gt;</c> on a line have no place of their own but that of their words and lines. Their boxes are moved
/// with what is around them all the same, and kept what the layouts before had moved them by. The next one took that for
/// the end of what is in a table cell, a clamped block or a column: with a <c>&lt;br&gt;</c> in it, a cell in a flex
/// container got taller each time, and its text went up.
/// </para>
/// <para>
/// Each page is laid out three times. The cases say how far down its words are, in the order of the markup. The font is 16px
/// and so are the lines, and the characters are 8px wide. The numbers are those of Chromium 159 for the same markup.
/// </para>
/// </remarks>
public sealed class RepeatedLayoutTests
{
    /// <summary>In a cell of 100px, aligned to the middle and to the bottom.</summary>
    [Theory]
    [InlineData("aa" + Break + "bb", "34 50", "68 84")]
    [InlineData("aa" + Break, "42", "84")]
    [InlineData("aa" + Break + EmptyLine + "bb", "26 58", "52 84")]
    [InlineData("<b>aa" + Break + "bb</b> cc", "34 50 50", "68 84 84")]
    [InlineData("<p style='display:block'>aa" + Break + "bb</p>", "34 50", "68 84")]
    [InlineData("<u style='display:table'><q style='display:table-cell'>aa" + Break + "bb</q></u>", "34 50", "68 84")]
    [InlineData("aa", "42", "84")]
    [InlineData("<b>aa <i>bb</i></b>", "42 42", "84 84")]
    [InlineData("<p style='display:block;margin:6px 0 10px'>aa</p>", "40", "74")]
    [InlineData("aa<p style='display:block'>bb</p>cc", "26 42 58", "52 68 84")]
    [InlineData("<s style='display:block;float:left'>aa</s>", "42", "84")]
    [InlineData("<b style='display:inline-block'>aa</b> bb", "42 42", "84 84")]
    [InlineData("<u style='display:table'><q style='display:table-cell;height:60px;vertical-align:middle'>aa</q></u>", "42", "62")]
    [InlineData("aa<b style='display:none'>bb</b>", "42", "84")]
    public void Text_Stays_Where_Its_Cell_Aligns_It(string content, string middle, string bottom)
    {
        AssertTops(middle, Cell("height:100px;vertical-align:middle", content));
        AssertTops(bottom, Cell("height:100px;vertical-align:bottom", content));
    }

    /// <summary>
    /// The cell is moved once it is laid out: in a flex container that aligns its item to the bottom of 300px, in a grid area
    /// that has it in its middle, and by the margin of a block in the one around it.
    /// </summary>
    [Theory]
    [InlineData("<p style='display:flex;align-items:flex-end;height:300px'><i style='display:block'>CELL</i></p>", "234 250", "268 284")]
    [InlineData("<p style='display:grid;align-items:center;height:300px'><i style='display:block'>CELL</i></p>", "134 150", "168 184")]
    [InlineData("<p style='display:block;overflow:hidden'><i style='display:block'><b style='display:block;margin-top:30px'>CELL</b></i></p>", "64 80", "98 114")]
    public void Text_Stays_In_A_Cell_That_Is_Moved(string content, string middle, string bottom)
    {
        AssertTops(middle, content.Replace("CELL", Cell("height:100px;vertical-align:middle", "aa" + Break + "bb")));
        AssertTops(bottom, content.Replace("CELL", Cell("height:100px;vertical-align:bottom", "aa" + Break + "bb")));
    }

    /// <summary>
    /// A cell grows with its text. One that is only as tall as that stays so, and its row and its table with it.
    /// </summary>
    [Fact]
    public void A_Cell_Does_Not_Get_Taller()
    {
        var page = new InlineTestBlock("<p style='display:flex;align-items:flex-end;height:300px'><i style='display:block'>"
            + Cell("vertical-align:middle", "aa" + Break + "bb") + "</i></p>", "line-height:16px");

        for (int layout = 1; layout <= 3; layout++, page.Layout())
            Assert.Equal("0,0,151,300 0,0,151,300 0,268,16,32 0,268,16,32 0,268,16,32", page.Boxes[..page.Boxes.LastIndexOf(' ')]);
    }

    /// <summary>A page in a window that is made narrower, and wider again, is as one that had that width from the start.</summary>
    [Fact]
    public void Text_Is_Where_It_Belongs_When_The_Window_Has_Another_Width()
    {
        var page = new InlineTestBlock(Cell("height:100px;vertical-align:bottom", "aa bb" + Break + "cc dd ee"), "line-height:16px");

        foreach (var (width, tops) in new[] { ("50px", "52 52 68 68 84"), ("151px", "68 68 84 84 84"), ("50px", "52 52 68 68 84") })
        {
            page.Block.Width = width;
            page.Layout();
            Assert.Equal(tops, page.Tops);
        }
    }

    /// <summary>
    /// A block clamped to two lines, and two columns, are 32px tall, in a cell and in a flex item at the bottom of the
    /// container. In the second layout the first two were as tall as all their lines, and the columns as if one had it all.
    /// The text of the second one goes on in another box, which starts below the lines that it keeps. Broiler.HTML takes the
    /// <c>&lt;br&gt;</c> in the last one out of an element, as in <c>&lt;b&gt;aa&lt;br&gt;bb&lt;/b&gt;</c>, and puts it between
    /// two blocks that have a line each. They are parts of the element: after a block of its own, the <c>&lt;br&gt;</c> would
    /// make a third line, in browsers too.
    /// </summary>
    [Theory]
    [InlineData("<p style='" + Clamped + "'>aa bb cc dd ee ff</p>")]
    [InlineData("<p style='" + Clamped + "'>aa bb cc dd ee ff gg hh <b style='display:none'>x</b>ii</p>")]
    [InlineData("<p style='" + Columns + "'><q style='display:block'>aa bb cc</q><q style='display:block'>dd</q><q style='display:block'>ee</q></p>")]
    [InlineData("<p style='" + Columns + "'><b style='display:block'>aa</b><br> </br><b style='display:block'>bb</b><q style='display:block'>cc</q><q style='display:block'>dd</q></p>")]
    public void Clamped_Blocks_And_Columns_Stay_As_Tall_As_They_Are(string content)
    {
        foreach (string moved in (string[])[Cell("height:200px;vertical-align:middle", content), $"<u style='display:flex;align-items:flex-end;height:200px'><i style='display:block'>{content}</i></u>"])
        {
            var page = new InlineTestBlock(moved, "line-height:16px", prepare: page =>
            {
                foreach (var part in MarkupBoxes.InDocumentOrder(page.Block).Where(box => box.HtmlTag?.Name == "b" && box.IsBlock))
                    part.IsBlockifiedInlineSplit = true;
            });

            for (int layout = 1; layout <= 3; layout++, page.Layout())
                Assert.Equal((layout, 32), (layout, page.Element("p").Size.Height));
        }
    }

    /// <summary>
    /// The content of a block with <c>align-content</c> begins at its top, wherever on the page that is, and not where text
    /// in it was left. In the first case the words were 35px higher in the first layout, and in another place in each one after it.
    /// </summary>
    [Theory]
    [InlineData("<p style='display:block;height:50px'/>BLOCK", "center", "105 105")]
    [InlineData("<p style='display:block;height:50px'/>BLOCK", "end", "140 140")]
    [InlineData("<p style='display:flex;align-items:flex-end;height:300px'><i style='display:block'>BLOCK</i></p>", "center", "235 235")]
    public void Text_Stays_Where_Its_Block_Aligns_It(string content, string alignment, string tops) => AssertTops(tops, content.Replace("BLOCK",
        $"<q style='display:block;height:100px;padding-top:20px;align-content:{alignment}'>aa <b style='display:inline-block;vertical-align:top;height:30px'>bb</b></q>"));

    private const string Break = "<br style='display:block'/>";
    private const string EmptyLine = "<br style='display:block;height:.95em'/>";
    private const string Clamped = "width:40px;overflow:hidden;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2";
    private const string Columns = "display:block;width:88px;column-count:2;column-gap:8px";

    private static string Cell(string style, string content) =>
        $"<u style='display:table'><q style='display:table-cell;{style}'>{content}</q></u>";

    private static void AssertTops(string expected, string content)
    {
        var page = new InlineTestBlock(content, "line-height:16px");

        for (int layout = 1; layout <= 3; layout++, page.Layout())
            Assert.Equal((layout, expected), (layout, page.Tops));
    }
}
