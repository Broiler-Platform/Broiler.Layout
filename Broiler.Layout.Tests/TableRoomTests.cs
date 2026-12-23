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
    /// The margins of a table come off its room (§17.5.2.2), and it stuck out by them. An <c>auto</c> one is 0 here. The room is 120px.
    /// </summary>
    [Theory]
    [InlineData("margin:0 15px", 90)]
    [InlineData("margin:0 5px 0 20px", 95)]
    [InlineData("margin:0 auto", 120)]
    [InlineData("margin:0 -10px", 140)]
    [InlineData("margin:0 -10px;max-width:100%", 120)]
    [InlineData("margin:0 15px;width:100%", 120)]
    [InlineData("margin:0 15px;float:left", 90)]
    [InlineData("margin:0 15px;display:inline-table", 90)]
    public void It_Is_Without_The_Margins(string style, double expected)
    {
        var page = new LayoutTestPage("120px");
        var table = Table(page.Block, "display:table;" + style);
        page.Layout();

        Assert.Equal((expected, expected), (Math.Round(table.Size.Width, 1), Math.Round(table.Boxes[0].Boxes[0].Size.Width, 1)));
    }

    /// <summary>
    /// Columns that are given 60px and 80px share out that room as those of any other table do. They kept their widths. The numbers
    /// are the widths of the table and its cells, which hold a box of 20px each.
    /// </summary>
    [Theory]
    [InlineData("300px", "left:0", "140 60 80")]
    [InlineData("120px", "left:0", "120 52 68")]
    [InlineData("120px", "left:50px", "70 32 38")]
    [InlineData("120px", "right:20px", "100 44 56")]
    public void Of_A_Positioned_Table_It_Narrows_The_Columns(string room, string style, string expected)
    {
        var page = new LayoutTestPage("400px");
        var table = Styled(Nested(page.Block, "position:relative;height:100px;width:" + room, "width:50px"), "display:table;position:absolute;" + style);
        var row = Styled(table, "display:table-row");
        var cells = new[] { "60px", "80px" }.Select(width => Styled(row, "display:table-cell;width:" + width)).ToArray();

        foreach (var cell in cells)
            Styled(cell, "display:inline-block;width:20px;height:10px");

        page.Layout();
        Assert.Equal(expected, string.Join(" ", cells.Prepend(table).Select(box => Rounded(box.Size.Width))));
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
                Style(Words(Nested(table, "display:table-caption;" + caption, "display:inline;" + line), text), line);
                Styled(Nested(table, "display:table-row", "display:table-cell"), "width:40px;height:10px");
                page.Layout();

                double width = Math.Round((container == "display:flex" ? table : box).Size.Width, 1);
                Assert.Equal((container, room, expected), (container, room, width));
            }
        }
    }

    /// <summary>
    /// As an item of a flex container or a grid, or where it floats or is positioned, a part of a table is a block (CSS2.1 §9.7, CSS
    /// Display 3 §2.7). Without a table, it had no width, and there was a line for each of the boxes in it, which are 40px by 16px.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "display:table-cell")]
    [InlineData("display:flex", "display:table-row")]
    [InlineData("display:inline-flex", "display:table-caption")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "display:table-cell")]
    [InlineData("display:grid;justify-items:start", "display:table-cell")]
    [InlineData("", "display:table-cell;float:left")]
    [InlineData("", "display:table-row-group;float:right")]
    [InlineData("position:relative", "display:table-cell;position:absolute")]
    [InlineData("display:table", "display:table-caption;float:left")]
    public void A_Part_Of_A_Table_That_Is_In_None_Is_A_Block(string container, string style)
    {
        var page = new LayoutTestPage("300px");
        var box = Styled(Styled(page.Block, container), style);
        Fill(box, 3);
        FlexGridItemBlockification.Generate(page.Root);
        page.Layout();

        Assert.Equal((120.0, 16.0), (Math.Round(box.Size.Width, 1), Math.Round(box.ActualBottom - box.Location.Y, 1)));
    }

    /// <summary>
    /// What is positioned in a cell has the room of the table, a row or the cell, whichever it is positioned against, here 200px each.
    /// The first two had no width yet. It holds four boxes of 40px by 16px, and the numbers are its width and height.
    /// </summary>
    [Theory]
    [InlineData("", 160, 16)]
    [InlineData("left:10px;right:10px", 180, 16)]
    [InlineData("right:90px", 110, 32)]
    [InlineData("width:50%", 100, 32)]
    [InlineData("max-width:25%", 50, 64)]
    public void What_Is_Positioned_In_A_Table_Has_Its_Room(string style, double width, double height)
    {
        string[] table = ["display:table;width:200px", "display:table-row-group", "display:table-row", "display:table-cell"];

        for (int i = 0; i < table.Length; i++)
        {
            var page = new LayoutTestPage("300px");
            var cell = Nested(page.Block, [.. table.Select((part, k) => k == i ? part + ";position:relative" : part)]);
            var box = Styled(cell, "position:absolute;" + style);
            Fill(box, 4);
            page.Layout();

            Assert.Equal((table[i], width, height),
                (table[i], Math.Round(box.Size.Width, 1), Math.Round(box.ActualBottom - box.Location.Y, 1)));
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

    /// <summary>Puts <paramref name="count"/> boxes on a line, 40px wide and 16px tall each.</summary>
    private static void Fill(CssBox box, int count)
    {
        for (int i = 0; i < count; i++)
            Styled(box, "display:inline-block;vertical-align:top;width:40px;height:16px");
    }

    /// <summary>Boxes in one another in <paramref name="parent"/>, one with each of <paramref name="styles"/>, and the innermost of them.</summary>
    private static CssBox Nested(CssBox parent, params string[] styles) => styles.Aggregate(parent, Styled);
}
