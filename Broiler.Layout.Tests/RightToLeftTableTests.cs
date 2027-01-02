using System.Text.RegularExpressions;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The first column of a table that runs from right to left is at its right (CSS 2.1 §17.5), and a table in a block that does is at the
/// right of that, as any other block is (§10.3.3). All places are Chromium's.
/// </summary>
/// <remarks>The columns went from left to right in each table, and each stood at the left. So a whole table was the wrong way round.</remarks>
public sealed class RightToLeftTableTests
{
    /// <summary>
    /// How far each cell is from the left of the table, and how wide it is. A cell is given by the width of what is in it, with the columns
    /// it spans after an <c>x</c> and the rows after a slash, and the rows are between bars.
    /// </summary>
    [Theory]
    [InlineData("50 30 20", "", "50+50 20+30 0+20")]
    [InlineData("50 30 20", "border-spacing:10px", "80+50 40+30 10+20")]
    [InlineData("50 30 20", "border-spacing:10px;border:2px solid;border-right-width:5px;padding:0 7px 0 3px", "85+50 45+30 15+20")]
    [InlineData("50 30 20", "width:200px", "100+100 40+60 0+40")]
    [InlineData("50 30|20 40", "", "40+50 0+40 40+50 0+40")]
    [InlineData("80x2 20|50 30 10", "", "20+80 0+20 50+50 20+30 0+20")]
    [InlineData("20 80x2|10 50 30", "", "80+20 0+80 80+20 30+50 0+30")]
    [InlineData("20/2 50|40", "", "50+20 0+50 0+50")]
    [InlineData("50 20/2|40", "", "20+50 0+20 20+50")]
    [InlineData("50 30 20|40", "", "50+50 20+30 0+20 50+50")]
    public void Its_Columns_Go_From_The_Right(string cells, string style, string places)
    {
        var page = new LayoutTestPage("500px");
        MarkupBoxes.Add(page.Block, Markup(cells, $"direction:rtl;{style}"));

        for (int i = 0; i < 2; i++)
        {
            page.Layout();
            Assert.Equal(places, PlacesOfCells(page.Block));
        }
    }

    /// <summary>The direction of the table counts, and not that of a row in it or of a block around it.</summary>
    [Theory]
    [InlineData("ltr", "rtl", "ltr", "20+30 0+20")]
    [InlineData("rtl", "ltr", "rtl", "0+30 30+20")]
    public void The_Direction_Of_The_Table_Counts(string block, string table, string row, string places)
    {
        var page = new LayoutTestPage("500px");
        Style(page.Block, $"direction:{block}");
        MarkupBoxes.Add(page.Block, Markup("30 20", $"direction:{table}").Replace("display:table-row", $"display:table-row;direction:{row}"));
        page.Layout();

        Assert.Equal(places, PlacesOfCells(page.Block));
    }

    /// <summary>Borders that collapse do so with the cell that is beside them, and with the table at its edges.</summary>
    [Theory]
    [InlineData("border:2px solid", "border:10px solid", "", "45+56 5+40")]
    [InlineData("border-left-style:solid;border-left-width:10px", "border-left-style:solid;border-left-width:2px", "", "37+55 1+36")]
    [InlineData("border-right-style:solid;border-right-width:10px", "border-right-style:solid;border-right-width:2px", "", "31+56 0+31")]
    [InlineData("", "", "border:6px solid;border-left-width:14px", "44+53 7+37")]
    public void Its_Borders_Collapse_On_The_Side_Where_They_Meet(string first, string second, string table, string places)
    {
        var page = new LayoutTestPage("500px");
        string cells = Cell(50, first) + Cell(30, second);
        MarkupBoxes.Add(page.Block, $"<div style='display:table;direction:rtl;border-collapse:collapse;{table}'><div style='display:table-row'>{cells}</div></div>");
        page.Layout();

        Assert.Equal(places, PlacesOfCells(page.Block));
    }

    /// <summary>A table of 100px in a block of 500px that runs from right to left: how far it is from the left of that.</summary>
    [Theory]
    [InlineData("", 400)]
    [InlineData("direction:ltr", 400)]
    [InlineData("margin-right:20px", 380)]
    [InlineData("margin-left:20px", 400)]
    [InlineData("margin-left:auto;margin-right:20px", 380)]
    [InlineData("margin-left:20px;margin-right:auto", 20)]
    [InlineData("margin-left:auto;margin-right:auto", 200)]
    [InlineData("width:600px", -100)]
    [InlineData("position:relative;left:10px", 410)]
    public void In_A_Right_To_Left_Block_It_Is_At_The_Right(string style, int left)
    {
        var page = new LayoutTestPage("500px");
        Style(page.Block, "direction:rtl");
        var table = MarkupBoxes.Add(page.Block, Markup("60 40", $"direction:rtl;{style}"));

        for (int i = 0; i < 2; i++)
        {
            page.Layout();
            Assert.Equal(left, table.Location.X, 1);
        }
    }

    /// <summary>Floats take their room first. One that leaves too little has the table below it.</summary>
    [Theory]
    [InlineData("right", 60, 340, 0)]
    [InlineData("left", 60, 400, 0)]
    [InlineData("right", 450, 400, 30)]
    public void Beside_A_Float_It_Is_In_The_Room_That_Is_Left(string side, int width, int left, int top)
    {
        var page = new LayoutTestPage("500px");
        Style(page.Block, "direction:rtl");
        Styled(page.Block, $"float:{side};width:{width}px;height:30px");
        var table = MarkupBoxes.Add(page.Block, Markup("60 40", "direction:rtl"));
        page.Layout();

        Assert.Equal((left, top), ((int)table.Location.X, (int)table.Location.Y));
    }

    /// <summary>
    /// A page without a width is laid out in boundless space first, to find out how wide it is. No margin takes any of that.
    /// </summary>
    /// <remarks>A table in the middle of it made the page 50,060px wide.</remarks>
    [Theory]
    [InlineData("rtl", "")]
    [InlineData("rtl", "margin-left:auto;margin-right:auto")]
    [InlineData("ltr", "margin-left:auto;margin-right:auto")]
    [InlineData("ltr", "margin-left:auto")]
    public void In_Boundless_Space_It_Is_At_The_Left(string direction, string style)
    {
        var page = new LayoutTestPage("99999px");
        Style(page.Block, $"direction:{direction}");
        var table = MarkupBoxes.Add(page.Block, Markup("60 40", $"direction:{direction};{style}"));
        page.Layout();

        Assert.Equal(0, table.Location.X, 1);
    }

    /// <summary>
    /// In a block of vertical text, 200px high, a table of 80px stands where its lines begin, or where its margins along them have it. Those
    /// are its top and bottom ones.
    /// </summary>
    [Theory]
    [InlineData("vertical-rl", "ltr", "", 0)]
    [InlineData("vertical-rl", "ltr", "margin-top:auto", 120)]
    [InlineData("vertical-rl", "ltr", "margin-top:auto;margin-bottom:auto", 60)]
    [InlineData("vertical-rl", "ltr", "margin-left:auto;margin-right:auto", 0)]
    [InlineData("vertical-rl", "rtl", "", 120)]
    [InlineData("vertical-rl", "rtl", "margin-bottom:auto", 0)]
    [InlineData("vertical-rl", "rtl", "margin-top:auto;margin-bottom:auto", 60)]
    [InlineData("vertical-rl", "rtl", "margin-left:auto;margin-right:auto", 120)]
    [InlineData("vertical-lr", "ltr", "margin-top:auto;margin-bottom:auto", 60)]
    [InlineData("vertical-lr", "rtl", "", 120)]
    public void In_Vertical_Text_Its_Place_Is_Along_The_Lines(string writingMode, string direction, string style, int top)
    {
        var page = new LayoutTestPage("500px");
        string inherited = $"writing-mode:{writingMode};direction:{direction}";
        var block = MarkupBoxes.Add(page.Block, $"<div style='{inherited};width:300px;height:200px'><div style='display:table;{inherited};{style}'><div style='display:table-row;{inherited}'><div style='display:table-cell;{inherited}'><div style='{inherited};width:20px;height:80px'></div></div></div></div></div>");
        page.Layout();

        var table = MarkupBoxes.InDocumentOrder(block).First(static box => box.Display == "table");
        Assert.Equal(top, table.Location.Y - block.Location.Y, 1);
    }

    /// <summary>
    /// A table with vertical text of its own is as wide as its rows are high together, 60px here, and has its place by that. Its lines are
    /// 20px long.
    /// </summary>
    /// <remarks>It was placed by those, and stuck out at the right by 40px.</remarks>
    [Theory]
    [InlineData("rtl", "", "", 440)]
    [InlineData("rtl", "margin-right:20px", "", 420)]
    [InlineData("rtl", "margin-right:auto", "", 0)]
    [InlineData("rtl", "margin-left:auto;margin-right:auto", "", 220)]
    [InlineData("rtl", "", "right", 390)]
    [InlineData("rtl", "", "left", 440)]
    [InlineData("ltr", "", "", 0)]
    [InlineData("ltr", "margin-left:auto", "", 440)]
    [InlineData("ltr", "margin-left:auto;margin-right:auto", "", 220)]
    [InlineData("ltr", "margin-left:auto;margin-right:auto", "left", 245)]
    public void With_Vertical_Text_It_Has_Its_Place_By_Its_Width(string direction, string style, string side, int left)
    {
        var page = new LayoutTestPage("500px");
        Style(page.Block, $"direction:{direction}");
        if (side.Length > 0)
            Styled(page.Block, $"float:{side};width:50px;height:100px");

        string inherited = $"writing-mode:vertical-rl;direction:{direction}";
        string row = $"<div style='display:table-row;{inherited}'><div style='display:table-cell;{inherited}'><div style='{inherited};width:30px;height:20px'></div></div></div>";
        var table = MarkupBoxes.Add(page.Block, $"<div style='display:table;{inherited};{style}'>{row}{row}</div>");

        for (int i = 0; i < 2; i++)
        {
            page.Layout();
            Assert.Equal((left, 60), ((int)Math.Round(table.Location.X), (int)Math.Round(table.Size.Width)));
        }
    }

    /// <summary>Lines that run down have the first column at the bottom.</summary>
    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    public void With_Vertical_Text_Its_First_Column_Is_At_The_Bottom(string writingMode)
    {
        var page = new LayoutTestPage("500px");
        string cell = "<div style='display:table-cell;writing-mode:MODE'><div style='writing-mode:MODE;width:10px;height:HEIGHTpx'></div></div>".Replace("MODE", writingMode);
        var table = MarkupBoxes.Add(page.Block, $"<div style='display:table;direction:rtl;writing-mode:{writingMode}'><div style='display:table-row;writing-mode:{writingMode}'>{cell.Replace("HEIGHT", "50")}{cell.Replace("HEIGHT", "30")}</div></div>");
        page.Layout();

        Assert.Equal("30+50 0+30", string.Join(' ', CellsIn(table).Select(box => $"{Rounded(box.Location.Y - table.Location.Y)}+{Rounded(box.Size.Height)}")));
    }

    private static string Markup(string cells, string style) => $"<div style='display:table;{style}'>{string.Concat(cells.Split('|').Select(static row =>
        $"<div style='display:table-row'>{string.Concat(row.Split(' ').Select(static cell =>
        {
            var parts = Regex.Match(cell, @"^(\d+)(?:x(\d+))?(?:/(\d+))?$").Groups;
            string spans = (parts[2].Success ? $" colspan='{parts[2]}'" : "") + (parts[3].Success ? $" rowspan='{parts[3]}'" : "");
            return Cell(int.Parse(parts[1].Value), "", spans);
        }))}</div>"))}</div>";

    private static string Cell(int width, string style, string spans = "") =>
        $"<div{spans} style='display:table-cell;{style}'><div style='width:{width}px;height:10px'></div></div>";

    private static IEnumerable<CssBox> CellsIn(CssBox box) => MarkupBoxes.InDocumentOrder(box).Where(static cell => cell.Display == "table-cell" && cell.HtmlTag is not null);

    private static string PlacesOfCells(CssBox block)
    {
        var table = MarkupBoxes.InDocumentOrder(block).First(static box => box.Display == "table");
        return string.Join(' ', CellsIn(table).Select(cell => $"{Rounded(cell.Location.X - table.Location.X)}+{Rounded(cell.Size.Width)}"));
    }
}
