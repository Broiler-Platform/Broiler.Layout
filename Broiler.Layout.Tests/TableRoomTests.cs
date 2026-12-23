using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The room a table shares out over its columns (CSS2.1 §17.5.2), where that is not the width of the box the table is in.
/// </summary>
/// <remarks>
/// The table here has one cell, with ten boxes on a line that are 20px wide each, so it is 200px wide where there is room for that, and
/// wraps where there is not. The widths are Chromium 159's.
/// </remarks>
public sealed class TableRoomTests
{
    /// <summary>
    /// An inline box has no width of its own. A table on its line has the room of the block around the line, and was as narrow as its
    /// content can be.
    /// </summary>
    [Theory]
    [InlineData("300px", 200)]
    [InlineData("150px", 150)]
    public void In_An_Inline_Box_It_Is_That_Of_The_Block_Around_The_Line(string room, double expected)
    {
        var page = new LayoutTestPage(room);
        var table = Table(Nested(page.Block, "display:inline", "display:inline"), "display:inline-table");
        page.Layout();

        Assert.Equal(expected, table.Size.Width, 1);
    }

    /// <summary>
    /// A positioned table has what its insets and margins leave of what it is positioned against (§10.3.7), here 300px, or of the view,
    /// and not the width of the block it is in, here 100px. Nor is a percentage one of that. The cell is as wide as the table.
    /// </summary>
    [Theory]
    [InlineData("position:absolute", 200)]
    [InlineData("position:absolute;left:150px", 150)]
    [InlineData("position:absolute;left:0;right:180px", 120)]
    [InlineData("position:absolute;left:0;margin:0 0 0 180px", 120)]
    [InlineData("position:absolute;left:0;width:max-content", 200)]
    [InlineData("position:absolute;width:100%", 300)]
    [InlineData("position:absolute;width:50%", 150)]
    [InlineData("position:absolute;max-width:50%", 150)]
    [InlineData("position:fixed;left:0", 200)]
    [InlineData("position:fixed;left:914px", 110)]
    public void Of_A_Positioned_Table_It_Is_That_Of_What_It_Is_Positioned_Against(string style, double expected)
    {
        var page = new LayoutTestPage("300px");
        var table = Table(Nested(page.Block, "position:relative;height:100px", "width:100px"), "display:table;" + style);
        page.Layout();

        Assert.Equal((expected, expected), (Math.Round(table.Size.Width, 1), Math.Round(table.Boxes[0].Boxes[0].Size.Width, 1)));
    }

    /// <summary>
    /// The text of a caption wraps in the width of the table, which only the longest word of it can widen, also where there is no room
    /// for that. A box around the table was as wide as the whole text all the same. Text that does not wrap counts whole, unless the
    /// caption has a width of its own.
    /// </summary>
    [Theory]
    [InlineData("", "", "aaa bbbb cc", 40)]
    [InlineData("", "", "aaa bbbbbbbb cc", 64)]
    [InlineData("padding:0 5px", "", "aaa bbbbbbbb cc", 74)]
    [InlineData("", "white-space:nowrap", "aaa bbbb cc", 88)]
    [InlineData("", "white-space:pre", "aaa bbbb cc", 88)]
    [InlineData("width:64px", "white-space:nowrap", "aaa bbbb cc", 64)]
    public void A_Caption_Asks_For_The_Room_Of_Its_Longest_Word(string caption, string line, string text, double expected)
    {
        foreach (string container in new[] { "float:left", "display:inline-block", "display:flex" })
        {
            foreach (string room in line == "" ? ["300px", "20px"] : new[] { "300px" })
            {
                var page = new LayoutTestPage(room);
                var box = Styled(page.Block, container);
                var table = Styled(box, "display:table");
                Words(Nested(table, "display:table-caption;" + caption, "display:inline;" + line), text);
                Styled(Nested(table, "display:table-row", "display:table-cell"), "width:40px;height:10px");
                page.Layout();

                double width = Math.Round((container == "display:flex" ? table : box).Size.Width, 1);
                Assert.Equal((container, room, expected), (container, room, width));
            }
        }
    }

    /// <summary>
    /// An item of a flex container or a grid is laid out at the width that the container gives it. A table has its padding and
    /// borders in that, and they came off its columns twice: they had 80px less than the table, and the boxes in the cell wrapped.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "padding:20px", 240, 200)]
    [InlineData("display:flex", "border:20px solid", 240, 200)]
    [InlineData("display:flex", "padding:20px;box-sizing:border-box", 240, 200)]
    [InlineData("display:flex", "padding:20px;flex-grow:1", 300, 260)]
    [InlineData("display:flex;flex-direction:column", "padding:20px", 300, 260)]
    [InlineData("display:flex;flex-direction:column;height:200px", "padding:20px;height:20px", 300, 260)]
    [InlineData("display:grid", "padding:20px", 300, 260)]
    [InlineData("display:grid;grid-template-columns:150px 1fr;grid-template-rows:100px", "padding:20px", 150, 110)]
    [InlineData("display:grid;grid-template-columns:150px 1fr;grid-template-rows:100px;align-items:end", "border:20px solid", 150, 110)]
    public void Of_An_Item_It_Has_The_Padding_And_Borders_Once(string container, string style, double width, double column)
    {
        var page = new LayoutTestPage("300px");
        var table = Table(Styled(page.Block, container), "display:table;" + style);
        page.Layout();

        Assert.Equal((width, column), (Math.Round(table.Size.Width, 1), Math.Round(table.Boxes[0].Boxes[0].Size.Width, 1)));
    }

    private static CssBox Table(CssBox parent, string style)
    {
        var table = Styled(parent, style);
        var cell = Nested(table, "display:table-row", "display:table-cell");

        for (int i = 0; i < 10; i++)
            Styled(cell, "display:inline-block;vertical-align:top;width:20px;height:10px");

        return table;
    }

    /// <summary>Boxes in one another in <paramref name="parent"/>, one with each of <paramref name="styles"/>, and the innermost of them.</summary>
    private static CssBox Nested(CssBox parent, params string[] styles) => styles.Aggregate(parent, Styled);
}
