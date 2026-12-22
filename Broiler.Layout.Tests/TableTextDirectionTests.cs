using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.MeasuredBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// The columns of a right-to-left table go from its right to its left (CSS 2.1 §17.5), and a table in
/// right-to-left text stands at the right of its container, as any other block there (§10.3.3).
/// </summary>
/// <remarks>
/// <para>
/// The first column was at the left whatever the direction, the table was at the left of its container,
/// and one too wide for it reached out at the right.
/// </para>
/// <para>
/// The numbers are <c>left..right</c> on the page, measured in Chromium 159. The tables are in a block
/// 300px wide with <c>direction: rtl</c>, at the left of the page, without spacing between their cells
/// unless a test gives them some, and the cells are as wide as the block in each.
/// </para>
/// </remarks>
public sealed class TableTextDirectionTests
{
    /// <summary>
    /// The tables this was found with, first the table and then the cells of its row: three of 50px, and
    /// three of 200px, which are too wide for the block.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", 50, "150..300 250..300 200..250 150..200")]
    [InlineData("rtl", 200, "-300..300 100..300 -100..100 -300..-100")]
    [InlineData("ltr", 50, "0..150 0..50 50..100 100..150")]
    [InlineData("ltr", 200, "0..600 0..200 200..400 400..600")]
    public void The_Columns_Go_From_The_Start_Of_The_Text(string direction, int width, string places)
    {
        var (page, block) = Block($"direction:{direction}");
        var (table, cells) = Table(block, "", [width, width, width]);

        page.Layout();

        Assert.Equal(places, Across([table, .. cells]));
        Assert.Equal(Across(cells), Across(cells.Select(cell => cell.Boxes[0])));
    }

    /// <summary>
    /// The space between the cells, 4px, and the table's own padding and border, 5 and 2px at its left
    /// and 7 and 3px at its right, stay where they are.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Spacing_And_Padding_Are_Between_And_Around_The_Columns()
    {
        var (page, block) = Block();
        var (table, cells) = Table(block,
            "border-spacing:4px;padding-left:5px;padding-right:7px;border-left-width:2px;border-left-style:solid;border-right-width:3px;border-right-style:solid",
            [50, 60, 70]);

        page.Layout();

        Assert.Equal("87..300 236..286 172..232 98..168", Across([table, .. cells]));
    }

    /// <summary>A cell that spans two columns spans the one after its own, to its left.</summary>
    [Fact(Timeout = 600000)]
    public void A_Cell_Spans_The_Columns_To_Its_Left()
    {
        var (page, block) = Block();
        var (table, first) = Table(block, "", [40, 50, 60]);
        var wide = Cell(Row(table), 0, 2);
        var last = Cell(wide.ParentBox!, 0);
        var one = Cell(Row(table), 0);
        var wideAtTheEnd = Cell(one.ParentBox!, 0, 2);

        page.Layout();

        Assert.Equal("260..300 210..260 150..210", Across(first));
        Assert.Equal("210..300 150..210 260..300 150..260", Across(wide, last, one, wideAtTheEnd));
    }

    /// <summary>
    /// §17.6.2: the borders of neighbouring cells collapse into the wider one, half of it in each. The
    /// left border of the first cell meets the right one of the second.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Borders_Collapse_With_Those_Of_The_Cell_To_The_Left()
    {
        var (page, block) = Block();
        var (table, cells) = Table(block, "border-collapse:collapse", [50, 60, 70]);
        Border(cells[0], left: 8, right: 2);
        Border(cells[1], left: 0, right: 4);
        Border(cells[2], left: 12, right: 6);

        page.Layout();

        Assert.Equal("248..298 180..240 104..174", Across(cells.Select(cell => cell.Boxes[0])));

        static void Border(CssBox cell, int left, int right) => LayoutTestPage.Style(cell,
            $"border-left-width:{left}px;border-left-style:solid;border-right-width:{right}px;border-right-style:solid");
    }

    /// <summary>
    /// §10.3.3: <c>auto</c> margins share what the table leaves of the block. Where it leaves nothing,
    /// or neither is <c>auto</c>, the left one gives way, and a table too wide reaches out at the left.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "200..300", "-200..300")]
    [InlineData("margin-left:20px;margin-right:30px", "170..270", "-230..270")]
    [InlineData("margin-left:10%;margin-right:5%", "185..285", "-215..285")]
    [InlineData("margin-left:auto;margin-right:auto", "100..200", "-200..300")]
    [InlineData("margin-left:auto;margin-right:30px", "170..270", "-230..270")]
    [InlineData("margin-left:20px;margin-right:auto", "20..120", "-200..300")]
    [InlineData("margin-right:-10px", "210..310", "-190..310")]
    public void The_Table_Stands_At_The_Right_By_Its_Margins(string margins, string fits, string tooWide)
    {
        foreach (var (width, places) in ((int, string)[])[(100, fits), (500, tooWide)])
        {
            var (page, block) = Block();
            var (table, _) = Table(block, margins, [width]);

            page.Layout();

            Assert.Equal(places, Across(table));
        }
    }

    /// <summary>
    /// The table's own direction orders its columns, and that of the text around it says where it
    /// stands. What is in a cell starts at the side its own text does.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "ltr", "150..300 150..200 200..300 200..210")]
    [InlineData("ltr", "rtl", "0..150 100..150 0..100 90..100")]
    public void The_Table_Runs_Its_Own_Way_Where_The_Text_Has_It(string around, string own, string places)
    {
        var (page, block) = Block($"direction:{around}");
        var (table, cells) = Table(block, $"direction:{own}", [50, 100]);
        var inner = Add(cells[1], "width:10px;height:5px");

        page.Layout();

        Assert.Equal(places, Across([table, .. cells, inner]));
    }

    /// <summary>A table in a cell goes from the right in it, too.</summary>
    [Fact(Timeout = 600000)]
    public void A_Table_In_A_Cell_Goes_From_Its_Right()
    {
        var (page, block) = Block();
        var (_, cells) = Table(block, "", [50, 120]);
        var (inner, innerCells) = Table(cells[1], "", [20, 30]);

        page.Layout();

        Assert.Equal("130..250 200..250 230..250 200..230", Across([cells[1], inner, .. innerCells]));
    }

    /// <summary>The caption is over the whole table, at the right of it if the table is the wider.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "150..300 250..300")]
    [InlineData("width:40px", "150..300 250..300")]
    public void The_Columns_Are_Under_The_Caption(string caption, string places)
    {
        var (page, block) = Block();
        var (table, cells) = Table(block, "", [50, 100]);
        var box = Add(table, "display:table-caption;height:10px;" + caption);
        table.Boxes.Remove(box);
        table.Boxes.Insert(0, box);

        page.Layout();

        Assert.Equal(places, Across(table, cells[0]));
    }

    /// <summary>In a float, an inline table and a positioned one the columns go from the right as well.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("float:left", "0..110 60..110 0..60")]
    [InlineData("float:right", "190..300 250..300 190..250")]
    [InlineData("display:inline-table", "190..300 250..300 190..250")]
    [InlineData("position:absolute;left:20px", "20..130 80..130 20..80")]
    [InlineData("position:absolute", "190..300 250..300 190..250")]
    public void Any_Table_Goes_From_Its_Right(string style, string places)
    {
        var (page, block) = Block("position:relative");
        var (table, cells) = Table(block, style, [50, 60]);

        page.Layout();

        Assert.Equal(places, Across([table, .. cells]));
    }

    /// <summary>
    /// A positioned box in a positioned table or cell is held by the table's width, which is only known
    /// once its cells are laid out: one with <c>right: 5px</c> was left of the table by the table's
    /// width, in either direction. One without insets is where the text in its cell starts.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "right:5px;width:20px", "275..295")]
    [InlineData("rtl", "left:5px;width:20px", "195..215")]
    [InlineData("rtl", "width:20px", "230..250")]
    [InlineData("rtl", "right:10%;width:50%", "234..289")]
    [InlineData("ltr", "right:5px;width:20px", "85..105")]
    [InlineData("ltr", "left:5px;width:20px", "5..25")]
    [InlineData("ltr", "width:20px", "50..70")]
    [InlineData("ltr", "right:10%;width:50%", "44..99")]
    public void A_Box_Is_Positioned_In_The_Whole_Table(string direction, string style, string places)
    {
        var (page, block) = Block($"direction:{direction}");
        var (_, cells) = Table(block, "position:relative", [50, 60]);
        var box = Add(cells[1], "position:absolute;height:5px;" + style);

        page.Layout();

        Assert.Equal(places, Across(box));
    }

    /// <summary>Laid out again, the table is where it was.</summary>
    [Fact(Timeout = 600000)]
    public void A_Second_Layout_Changes_Nothing()
    {
        var (page, block) = Block();
        var (table, cells) = Table(block, "margin-right:10px;border-spacing:3px", [50, 60]);

        page.Layout();
        string first = Across([table, .. cells]);
        page.Layout();

        Assert.Equal("171..290 237..287 174..234", first);
        Assert.Equal(first, Across([table, .. cells]));
    }

    private static (LayoutTestPage Page, CssBox Block) Block(string style = "")
    {
        var page = new LayoutTestPage("1024px");
        return (page, Add(page.Block, "width:300px;direction:rtl;" + style));
    }

    /// <summary>A table with one row, of cells that each hold a block of one of the widths.</summary>
    private static (CssBox Table, CssBox[] Cells) Table(CssBox parent, string style, int[] widths)
    {
        var table = Add(parent, "display:table;border-spacing:0;" + style);
        var row = Row(table);
        return (table, [.. widths.Select(width => Cell(row, width))]);
    }

    private static CssBox Row(CssBox table)
    {
        var group = table.Boxes.Find(static box => box.Display == "table-row-group") ?? Add(table, "display:table-row-group");
        return Add(group, "display:table-row");
    }

    private static CssBox Cell(CssBox row, int width, int span = 1)
    {
        var cell = Add(row, "display:table-cell;vertical-align:top", "td", ("colspan", $"{span}"));
        Add(cell, $"width:{width}px;height:10px");
        return cell;
    }
}
