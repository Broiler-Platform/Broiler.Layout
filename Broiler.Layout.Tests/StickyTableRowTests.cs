using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>position: sticky</c> on the rows of a table and on groups of them: the header, footer or row stays where browsers
/// have it, however far the box or the page around the table is scrolled.
/// </summary>
/// <remarks>
/// <para>
/// The table layout gives boxes to the cells alone, and the sticky pass went by the empty box of the row or group. It
/// counted as one at the top left corner of the page, was moved from there to the edge, and took its cells along by as
/// much: in a box 100px down the page, a header with <c>top: 0</c> lay 100px too low, over the rows, scrolled or not.
/// </para>
/// <para>
/// In the markup, <c>[20]</c> stands for 20 rows of two cells, each cell 100px wide and 50px tall, and <c>[]</c> for the
/// two cells of a row, 40px tall. In braces they are the same made of <c>div</c>s. Of the two cells the first is looked
/// at, or else each with the id <c>c</c>. The tables have no border spacing and the cells no padding unless they say so.
/// All expected places are Chromium 159's, in a window of 1024 by 768 pixels.
/// </para>
/// </remarks>
public sealed class StickyTableRowTests
{
    private static readonly Uri BaseUrl = new("file:///sticky-table-rows.html");

    /// <summary>How far down the page the cells are, in a box of 300 by 200 pixels at (20, 100).</summary>
    /// <param name="scrolled">How far down the box is scrolled, one after the other.</param>
    /// <param name="expected">The top of the cell then, or the tops of all, between slashes.</param>
    [Theory]
    [InlineData("<table><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[20]</tbody></table>", "0 300 840", "100 100 100")]
    [InlineData("<table style='border-collapse:collapse'><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[20]</tbody></table>", "0 300 840", "100 100 100")]
    [InlineData("<table><thead style='position:sticky;top:0'><tr>[]</tr><tr>[]</tr></thead><tbody>[20]</tbody></table>", "0 300 880", "100/140 100/140 100/140")]
    [InlineData("<table><thead><tr style='position:sticky;top:0'>[]</tr></thead><tbody>[20]</tbody></table>", "0 300 840", "100 100 100")]
    [InlineData("<table><tbody>[3]<tr style='position:sticky;top:0'>[]</tr>[17]</tbody></table>", "0 100 150 200 300 840", "250 150 100 100 100 100")]
    [InlineData("<table><tbody>[20]</tbody><tfoot style='position:sticky;bottom:0'><tr>[]</tr></tfoot></table>", "0 300 840", "260 260 260")]
    // A cell was right before.
    [InlineData("<table><thead><tr><th id='c' style='position:sticky;top:0;width:100px;height:40px'/></tr></thead><tbody>[20]</tbody></table>", "0 300 840", "100 100 100")]
    public void In_A_Box(string content, string scrolled, string expected) =>
        AssertPlaces(content, scrolled, expected, Top);

    /// <summary>The same for a table that is 300px down the page, as the page itself is scrolled: below a toolbar, or without one.</summary>
    [Theory]
    [InlineData("top:50px", "0 200 250 260 600 1250 1300", "300 100 50 50 50 50 0")]
    [InlineData("top:0", "0 200 300 310 600 1300 1310 1400", "300 100 0 0 0 0 -10 -100")]
    public void On_The_Page(string style, string scrolled, string expected) => AssertPlaces(
        $"<div style='height:300px'/><table><thead style='position:sticky;{style}'><tr>[]</tr></thead><tbody>[20]</tbody></table><div style='height:900px'/>",
        scrolled, expected, Top, onThePage: true);

    /// <summary>
    /// What a header stays in is its table, with the captions, and between its borders and its padding; border spacing does
    /// not count. That goes for a row, too, and not the row group that it is in.
    /// </summary>
    [Theory]
    [InlineData("<table><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[20]</tbody></table><div style='height:500px'/>", "1000 1010 1030 1200", "100 90 70 -100")]
    [InlineData("<table><thead><tr style='position:sticky;top:0'>[]</tr></thead><tbody>[20]</tbody></table><div style='height:500px'/>", "1000 1010 1030 1200", "100 90 70 -100")]
    [InlineData("<table><tbody><tr style='position:sticky;top:0'>[]</tr>[2]</tbody><tbody>[18]</tbody></table><div style='height:500px'/>", "100 1000 1010 1200", "100 100 90 -100")]
    [InlineData("<div style='height:500px'/><table><tbody>[20]</tbody><tfoot style='position:sticky;bottom:0'><tr>[]</tr></tfoot></table>", "0 300 340 350 1300", "600 300 260 260 260")]
    [InlineData("<table><caption style='height:30px;caption-side:bottom'/><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[20]</tbody></table><div style='height:500px'/>", "0 1000 1030 1040 1060", "100 100 100 90 70")]
    [InlineData("<div style='height:500px'/><table><caption style='height:30px'/><tbody>[20]</tbody><tfoot style='position:sticky;bottom:0'><tr>[]</tr></tfoot></table>", "0 330 340 360 400", "600 270 260 260 260")]
    [InlineData("<table style='border-spacing:10px'><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[20]</tbody></table><div style='height:500px'/>", "0 5 10 300 1220 1240 1260", "110 105 100 100 100 80 60")]
    [InlineData("<table style='border-spacing:6px 14px;padding:7px;border:5px solid'><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[20]</tbody></table><div style='height:500px'/>", "0 20 26 300 1300 1320 1340", "126 106 100 100 100 100 80")]
    [InlineData("<div style='height:500px'/><table style='border-spacing:10px;padding:7px;border:5px solid'><tbody>[20]</tbody><tfoot style='position:sticky;bottom:0'><tr>[]</tr></tfoot></table>", "0 340 350 360 400", "612 272 262 260 260")]
    public void It_Stays_In_Its_Table(string content, string scrolled, string expected) =>
        AssertPlaces(content, scrolled, expected, Top);

    /// <summary>
    /// A cell that goes on in the rows below its own sticks with it, and out of the table at the end: it is the row that stays
    /// in there. One that comes from a row above stays where it is.
    /// </summary>
    [Theory]
    [InlineData("<table><tbody>[1]<tr style='position:sticky;top:0'><td id='c' rowspan='3'/>[]</tr>[2][12]</tbody></table><div style='height:500px'/>", "0 50 300 750 800", "150/150 100/100 100/100 100/100 50/50")]
    [InlineData("<table><tbody>[8]<tr style='position:sticky;bottom:0'><td id='c' rowspan='3'/>[]</tr>[5]</tbody></table><div style='height:500px'/>", "0 100 240 300", "260/260 260/260 260/260 200/200")]
    [InlineData("<table><tbody>[1]<tr><td id='c' rowspan='2' style='width:100px'/><td style='height:50px'/></tr><tr style='position:sticky;top:0'>[]</tr>[12]</tbody></table>", "0 100 150 300", "150/200 50/100 0/100 -150/100")]
    // A row of which all cells go on has no height of its own.
    [InlineData("<table><tbody>[1]<tr style='position:sticky;top:0'><td id='c' rowspan='2' style='width:100px;height:90px'/></tr><tr><td/></tr>[12]</tbody></table><div style='height:500px'/>", "0 60 600 690 700", "150 100 100 100 100")]
    [InlineData("<table><thead style='position:sticky;top:0'><tr><td id='c' rowspan='9' style='width:100px'/>[]</tr></thead><tbody>[20]</tbody></table><div style='height:500px'/>", "0 300 1000 1030", "100/100 100/100 100/100 70/70")]
    public void Cells_That_Span_Rows(string content, string scrolled, string expected) =>
        AssertPlaces(content, scrolled, expected, Top);

    /// <summary>Rows with the same inset lie over each other, those with different ones below each other, and one in a header that sticks goes along with it first.</summary>
    [Theory]
    [InlineData("<table><tbody><tr style='position:sticky;top:0'>[]</tr>[3]<tr style='position:sticky;top:0'>[]</tr>[14]</tbody></table>", "0 100 190 300", "100/290 100/190 100/100 100/100")]
    [InlineData("<table><tbody><tr style='position:sticky;top:0'>[]</tr><tr style='position:sticky;top:40px'>[]</tr>[3]<tr style='position:sticky;top:80px'>[]</tr>[12]</tbody></table><div style='height:500px'/>", "0 100 150 780 800 860", "100/140/330 100/140/230 100/140/180 100/140/150 100/130/130 70/70/70")]
    [InlineData("<table><tbody>[8]<tr style='position:sticky;bottom:40px'>[]</tr>[4]<tr style='position:sticky;bottom:0'>[]</tr></tbody></table>", "0 260 300 480", "220/260 220/260 200/260 20/260")]
    [InlineData("<table><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[20]</tbody><tfoot style='position:sticky;bottom:0'><tr>[]</tr></tfoot></table>", "0 300 880", "100/260 100/260 100/260")]
    [InlineData("<table><thead style='position:sticky;top:10px'><tr style='position:sticky;top:30px'>[]</tr></thead><tbody>[20]</tbody></table><div style='height:300px'/>", "0 300 1000 1010", "130 130 100 90")]
    [InlineData("<table><thead style='position:sticky;top:0'><tr><td id='c' style='position:sticky;top:0;width:100px;height:40px'/><td id='c' style='position:sticky;top:20px;width:100px'/></tr></thead><tbody>[20]</tbody></table>", "0 300", "100/120 100/120")]
    [InlineData("<table><tbody>[2]<tr><td><table><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[8]</tbody></table></td><td/></tr>[8]</tbody></table>", "0 90 120 500 530 600", "200 110 100 100 70 0")]
    public void Several_Of_Them(string content, string scrolled, string expected) =>
        AssertPlaces(content, scrolled, expected, Top);

    /// <summary>
    /// A percentage is one of the height of the box, and <c>auto</c> is no inset. Of two that the header does not fit between,
    /// the upper one counts.
    /// </summary>
    [Theory]
    [InlineData("top:10%", "0 10 300", "120 120 120")]
    [InlineData("top:20px", "0 10 300", "120 120 120")]
    [InlineData("top:-10px", "0 5 300", "100 95 90")]
    [InlineData("top:auto", "0 300", "100 -200")]
    [InlineData("top:110px;bottom:70px", "0 300", "210 210")]
    public void Its_Insets(string style, string scrolled, string expected) => AssertPlaces(
        $"<table><thead style='position:sticky;{style}'><tr>[]</tr></thead><tbody>[20]</tbody></table>", scrolled, expected, Top);

    /// <summary>
    /// To the side, a row is as wide as its table between the border spacing, whatever cells it has, so that it moves by no
    /// more than that. The box is scrolled to the right here.
    /// </summary>
    [Theory]
    [InlineData("left:0", "", "0 20 300", "20 0 -280")]
    [InlineData("left:0", "border-spacing:10px", "0 20 150", "30 20 -110")]
    [InlineData("left:30px", "border-spacing:10px", "0 20 150", "40 20 -110")]
    [InlineData("right:0", "border-spacing:10px", "0 20 300", "20 0 -270")]
    [InlineData("right:30px", "border-spacing:10px", "0 20 300", "20 0 -280")]
    [InlineData("left:30px", "border-spacing:10px;padding:7px;border:5px solid", "0 20 150", "50 32 -98")]
    // It goes by the right inset first, and by the left one from there.
    [InlineData("left:20px;right:20px", "border-spacing:10px;padding:7px;border:5px solid", "0 20 150", "40 32 -98")]
    public void To_The_Side(string style, string table, string scrolled, string expected) => AssertPlaces(
        $"<table style='width:600px;{table}'><tbody>[1]<tr style='position:sticky;{style}'><td id='c' style='height:40px'/></tr>[1]</tbody></table>",
        scrolled, expected, Left);

    /// <summary>The same in a table that has been moved by the alignment of the line it is in.</summary>
    [Fact]
    public void In_A_Centred_Table() => AssertPlaces(
        "<div style='width:900px;text-align:center'><table style='display:inline-table;width:600px;border-spacing:10px'><tbody>[1]<tr style='position:sticky;left:0'><td id='c' style='height:40px'/></tr></tbody></table></div>",
        "0 155 165 200", "180 25 20 -10", Left);

    /// <summary>
    /// A table that runs from right to left is no different. The layout has its cells from left to right, so these are the
    /// left edge of the first and the right edge of the last, which are Chromium's the other way round.
    /// </summary>
    [Theory]
    [InlineData("left:0", "0 20 150", "30/610 20/600 -110/470")]
    [InlineData("right:0", "0 20 300", "20/600 0/580 -270/310")]
    public void In_A_Table_From_Right_To_Left(string style, string scrolled, string expected)
    {
        var places = scrolled.Split(' ').Select(to =>
        {
            var cells = Cells(
                $"<table style='direction:rtl;width:600px;border-spacing:10px'><thead style='position:sticky;{style}'><tr><td id='c' style='height:40px'/><td id='c'/></tr></thead><tbody>[8]</tbody></table>",
                to, onThePage: false, sideways: true);
            return $"{Rounded(cells[0].Location.X)}/{Rounded(cells[1].ActualRight)}";
        });

        Assert.Equal(expected, string.Join(" ", places));
    }

    /// <summary>
    /// What makes a row or a row group is its <c>display</c>. One without a table around it sticks in the block that it is
    /// in, though layout puts a table around it, and so does a cell.
    /// </summary>
    [Theory]
    [InlineData("<div style='display:table'><div style='display:table-header-group;position:sticky;top:0'><div style='display:table-row'>{}</div></div>{20}</div><div style='height:500px'/>", "0 300 1010", "100 100 90")]
    [InlineData("<div style='display:table'><div style='display:table-header-group;position:sticky;top:0'>{}</div>{20}</div><div style='height:500px'/>", "0 300 1010", "100 100 90")]
    [InlineData("<div style='display:table'>{3}<div style='display:table-row;position:sticky;top:0'>{}</div>{17}</div><div style='height:500px'/>", "0 100 300 1010", "250 150 100 90")]
    [InlineData("<div style='height:300px'><div style='height:60px'/><div style='display:table-row;position:sticky;top:0'>{}</div></div><div style='height:700px'/>", "0 60 100 260 280 400", "160 100 100 100 80 -40")]
    [InlineData("<div style='height:300px'><div style='height:60px'/><div style='display:table-row-group;position:sticky;top:0'><div style='display:table-row'>{}</div></div></div><div style='height:700px'/>", "0 60 100 260 280 400", "160 100 100 100 80 -40")]
    [InlineData("<div style='height:300px'><div style='height:60px'/><div id='c' style='display:table-cell;position:sticky;top:0;width:80px;height:40px'/></div><div style='height:700px'/>", "0 60 100 260 280 400", "160 100 100 100 80 -40")]
    // As a block that scrolls, a table has another in it, which does not.
    [InlineData("<table style='display:block;height:200px;overflow:auto'><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[20]</tbody></table>", "0", "100")]
    public void By_Their_Display(string content, string scrolled, string expected) =>
        AssertPlaces(content, scrolled, expected, Top);

    /// <summary>
    /// A group is as high as its rows, also those without cells, or taller ones than their cells need, and wherever the cells
    /// themselves have been moved to.
    /// </summary>
    [Theory]
    [InlineData("<table><thead style='position:sticky;top:0'><tr style='height:25px'/><tr>[]</tr></thead><tbody>[20]</tbody></table><div style='height:500px'/>", "0 300 1005 1100", "125 125 120 25")]
    [InlineData("<table><tbody>[20]</tbody><tfoot style='position:sticky;bottom:0'><tr>[]</tr><tr style='height:25px'/></tfoot></table>", "0 300 865", "235 235 235")]
    [InlineData("<table style='border-spacing:10px'><thead style='position:sticky;top:0'><tr style='height:25px'/><tr>[]</tr><tr/></thead><tbody>[20]</tbody></table><div style='height:300px'/>", "0 20 300 1200 1300", "145 135 135 135 55")]
    [InlineData("<table><thead style='position:sticky;top:0'><tr style='visibility:collapse'><td/></tr><tr>[]</tr></thead><tbody>[20]</tbody></table><div style='height:500px'/>", "0 300 1020", "100 100 80")]
    [InlineData("<table><tbody>[1]<tr style='position:sticky;top:0;height:70px'>[]</tr>[12]</tbody></table><div style='height:500px'/>", "0 60 600 660", "150 100 100 90")]
    [InlineData("<table><thead style='position:sticky;top:0'><tr><td id='c' style='position:relative;top:5px;width:100px;height:40px'/></tr></thead><tbody>[20]</tbody></table>", "0 300", "105 105")]
    public void As_High_As_Its_Rows(string content, string scrolled, string expected) =>
        AssertPlaces(content, scrolled, expected, Top);

    /// <summary>The rows of a table that is taller than they need stick where they are then, down to its end.</summary>
    [Fact]
    public void In_A_Table_With_A_Height()
    {
        const string Table = "<table style='height:1500px'><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[8]</tbody></table><div style='height:500px'/>";
        AssertPlaces(Table, "0 300", "100 100", Top);

        // At 1500 the table ends 100px down the page, and so does the header, however much of the height it got.
        Assert.Equal(100, Assert.Single(Cells(Table, "1500")).ActualBottom, 1);
    }

    /// <summary>
    /// The rows of vertical text stand beside each other, so they stick to the side. In <c>vertical-rl</c> the first one is on
    /// the right.
    /// </summary>
    [Theory]
    [InlineData("vertical-rl", "right:0", "0 100 250", "270 270 270")]
    [InlineData("vertical-rl", "left:0", "0 100 250", "620 520 370")]
    [InlineData("vertical-lr", "left:0", "0 100 250", "20 20 20")]
    public void In_Vertical_Text(string mode, string style, string scrolled, string expected)
    {
        const string Cell = "<td style='width:50px;height:60px'/>";
        string rows = string.Concat(Enumerable.Repeat($"<tr>{Cell}{Cell}</tr>", 12));
        AssertPlaces(
            $"<table style='writing-mode:{mode}'><thead style='position:sticky;{style}'><tr>{Cell.Replace("<td", "<td id='c'")}{Cell}</tr></thead><tbody>{rows}</tbody></table>",
            scrolled, expected, Left);
    }

    /// <summary>A row or a group is no scroll container, whatever its <c>overflow</c>, and what is in it sticks to the box that the table is in.</summary>
    [Theory]
    [InlineData("<table><thead style='overflow:hidden'><tr style='position:sticky;top:0'>[]</tr></thead><tbody>[20]</tbody></table>")]
    [InlineData("<table><thead><tr style='overflow:hidden'><th id='c' style='position:sticky;top:0;width:100px;height:40px'/></tr></thead><tbody>[20]</tbody></table>")]
    public void In_What_Does_Not_Scroll(string content) => AssertPlaces(content, "0 300", "100 100", Top);

    /// <summary>
    /// Any other box that does not fit between its insets goes by the end one first, too, and by the start one from there. This
    /// one was drawn above its <c>top</c>, by 10px to 90px, until it was scrolled as far as that.
    /// </summary>
    [Fact]
    public void A_Block_Between_Two_Insets() => AssertPlaces(
        "<div><div style='height:100px'/><div id='c' style='position:sticky;top:10px;bottom:20px;height:260px'/><div style='height:700px'/></div><div style='height:300px'/>",
        "0 50 150 800 900", "110 110 110 100 0", Top);

    /// <summary>
    /// Where the rows lie: from the first column to the last, whatever cells they have, and to their own end, though a cell
    /// goes on below it. In Chromium that is <c>getBoundingClientRect()</c> of the row.
    /// </summary>
    [Fact]
    public void Where_The_Rows_Lie()
    {
        var page = Page(
            "<table style='border-spacing:10px'><thead><tr>[]</tr></thead><tbody><tr><td rowspan='2' style='width:100px'/>[]</tr><tr><td style='height:50px'/></tr>[1]<tr style='height:20px'/></tbody></table>",
            "0", onThePage: false, sideways: false);
        string[] places = [.. Tree(page.Root)
            .Where(box => box.HtmlTag?.Name is "thead" or "tbody" or "tr")
            .Select(box => box.RowBounds is { } rows ? $"{box.HtmlTag!.Name} {rows.Left},{rows.Top} {rows.Right},{rows.Bottom}" : box.HtmlTag!.Name)];

        Assert.Equal(
            [
                "thead 30,110 310,150", "tr 30,110 310,150",
                "tbody 30,160 310,350", "tr 30,160 310,200", "tr 30,210 310,260", "tr 30,270 310,320", "tr 30,330 310,350",
            ],
            places);
    }

    /// <summary>
    /// The boxes of the rows themselves stay empty and at the corner of the page, whatever moves the table and wherever they
    /// stick. Broiler.HtmlBridge tells scripts where a row is by its cells only as long as its box is that.
    /// </summary>
    /// <remarks>
    /// The margin of a heading moves what comes after it before that is laid out, so nearly every page had them elsewhere.
    /// </remarks>
    [Theory]
    [InlineData("", "")]
    [InlineData("", "position:sticky;bottom:0")]
    [InlineData("display:inline-table", "position:sticky;bottom:0")]
    [InlineData("writing-mode:vertical-rl", "position:sticky;left:0")]
    public void Their_Own_Boxes_Stay_Empty(string table, string footer)
    {
        var page = Page(
            $"<div><div style='margin-top:30px;height:20px'/><div style='margin-top:40px;height:200px;overflow:auto;text-align:center' data-broiler-scroll-top='100'><table style='{table}'><tbody>[20]</tbody><tfoot style='{footer}'><tr>[]</tr></tfoot></table></div></div>",
            "0", onThePage: true, sideways: false);
        var rows = Tree(page.Root).Where(box => box.HtmlTag?.Name is "tbody" or "tfoot" or "tr").ToList();

        Assert.Equal(23, rows.Count);
        Assert.All(rows, row => Assert.Equal(RectangleF.Empty, row.Bounds));
        Assert.All(rows, row => Assert.NotNull(row.RowBounds));
    }

    /// <summary>
    /// So the box of a positioned row does not say how far a relative offset around the table has moved its text. The cell
    /// around them is aligned as without an offset, and the text is not taken for as much lower.
    /// </summary>
    [Fact]
    public void In_An_Aligned_Cell() => AssertPlaces(
        "<table><tr><td style='height:200px;vertical-align:middle'><div style='position:relative;top:30px'><table><tr style='position:relative'><td id='c' style='height:20px'>text</td></tr></table></div></td></tr></table>",
        "0", "220", Top);

    /// <summary>A page that is laid out again, as in a window of another size, has its header where it was.</summary>
    [Fact]
    public void Laid_Out_Again()
    {
        var page = Page("<table><thead style='position:sticky;top:0'><tr>[]</tr></thead><tbody>[20]</tbody></table>", "300", onThePage: false, sideways: false);
        var cell = Tree(page.Root).First(box => box.HtmlTag?.TryGetAttribute("id") == "c");

        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(100, cell.Location.Y, 1);
            LayOut(page);
        }
    }

    private static double Top(CssBox cell) => cell.Location.Y;

    private static double Left(CssBox cell) => cell.Location.X;

    private static void AssertPlaces(string content, string scrolled, string expected, Func<CssBox, double> place, bool onThePage = false) =>
        Assert.Equal(expected, string.Join(" ", scrolled.Split(' ').Select(to =>
            string.Join("/", Cells(content, to, onThePage, sideways: place == Left).Select(cell => Rounded(place(cell)))))));

    /// <summary>The cells that are looked at, once the box around <paramref name="content"/> or the page is scrolled to <paramref name="to"/>.</summary>
    private static List<CssBox> Cells(string content, string to, bool onThePage = false, bool sideways = false) =>
        [.. Tree(Page(content, to, onThePage, sideways).Root).Where(box => box.HtmlTag?.TryGetAttribute("id") == "c")];

    private static LayoutTestPage Page(string content, string to, bool onThePage, bool sideways)
    {
        content = Regex.Replace(content, @"\[(\d*)\]", cells => Expand(cells, "<tr>", "td style='", "</tr>"));
        content = Regex.Replace(content, @"\{(\d*)\}", cells => Expand(cells, "<div style='display:table-row'>", "div style='display:table-cell;", "</div>"));

        string box = onThePage ? "" : "position:absolute;left:20px;top:100px;width:300px;height:200px;overflow:auto";
        var page = new LayoutTestPage("1024px");
        Add(page.Block, XElement.Parse($"<markup><div style='{box}' data-broiler-scroll-{(sideways ? "left" : "top")}='{to}'>{content}</div></markup>"));

        // As Broiler.HTML does with what it parses.
        AnonymousTableBoxes.Generate(page.Root, BaseUrl);
        LayOut(page);
        return page;

        static string Expand(Match match, string row, string cell, string end) => match.Groups[1] is { Length: > 0 } count
            ? string.Concat(Enumerable.Repeat($"{row}<{cell}width:100px;height:50px'/><{cell}width:100px;height:50px'/>{end}", int.Parse(count.Value, CultureInfo.InvariantCulture)))
            : $"<{cell.Replace(" ", " id='c' ")}width:100px;height:40px'/><{cell}width:100px;height:40px'/>";
    }

    /// <summary>Lays a page out for a host that has the boxes on it scrolled by the layout, as Broiler.HtmlBridge has.</summary>
    private static void LayOut(LayoutTestPage page)
    {
        try
        {
            NativeAnchorPlacement.Enabled = true;
            page.Layout();
        }
        finally
        {
            NativeAnchorPlacement.Enabled = false;
        }
    }

    private static void Add(CssBox parent, XElement markup)
    {
        foreach (var node in markup.Nodes())
        {
            if (node is not XElement element)
            {
                LayoutTestPage.Words(parent, ((XText)node).Value);
                continue;
            }

            var tag = new HtmlTag(element.Name.LocalName, false, element.Attributes().ToDictionary(a => a.Name.LocalName, a => a.Value));
            var box = CssBoxHelper.CreateBox(parent, BaseUrl, tag);
            box.Display = tag.Name switch
            {
                "table" => CssConstants.Table,
                "caption" => CssConstants.TableCaption,
                "thead" => CssConstants.TableHeaderGroup,
                "tbody" => CssConstants.TableRowGroup,
                "tfoot" => CssConstants.TableFooterGroup,
                "tr" => CssConstants.TableRow,
                "td" or "th" => CssConstants.TableCell,
                _ => CssConstants.Block,
            };
            LayoutTestPage.Style(box, tag.TryGetAttribute("style", ""));
            Add(box, element);
        }
    }

    private static IEnumerable<CssBox> Tree(CssBox box) => box.Boxes.SelectMany(Tree).Prepend(box);

    private static string Rounded(double value) => LayoutTestPage.Rounded(value);
}
