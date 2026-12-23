using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>max-width</c> and <c>min-width</c> hold a table, in either table layout, and a box as wide as its content
/// counts a table in it the way they hold it.
/// </summary>
/// <remarks>
/// <para>
/// <c>min-width</c> did nothing for a table, and <c>max-width</c> nothing for one with <c>table-layout: fixed</c>. In a
/// 400px block, a table of two empty cells was 0px wide with <c>min-width: 200px</c>, where browsers make it 200px.
/// </para>
/// <para>
/// Each table is in a block 400px wide unless stated, and has no border spacing unless it says so. Its rows are written
/// as <c>width:20px[50] | [30] / |</c>: a cell with a width of 20px and a block 50px wide in it, one with a 30px block,
/// and below them two empty ones. The widths are those of the table and then of its cells, and Chromium 159's. Each
/// page is laid out twice, to the same ones.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch.
/// </para>
/// </remarks>
[Collection(nameof(TableWidthLimitsTests))]
[CollectionDefinition(nameof(TableWidthLimitsTests), DisableParallelization = true)]
public sealed class TableWidthLimitsTests
{
    private static readonly Uri BaseUrl = new("file:///table-width-limits.html");

    /// <summary>A 2px border and 3px of padding on the left and the right.</summary>
    private const string Edges = "border-left-width:2px;border-left-style:solid;padding-left:3px;"
        + "border-right-width:2px;border-right-style:solid;padding-right:3px;";

    private readonly LayoutTestPage _page = new("400px");

    /// <summary>
    /// <c>min-width</c> widens a table with a narrower <c>width</c>, or with none, as a length, a percentage or a function.
    /// It did not count.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", "|", "200 100 100")]
    [InlineData("min-width:75%", "|", "300 150 150")]
    [InlineData("width:50px;min-width:200px", "|", "200 100 100")]
    [InlineData("table-layout:fixed;width:50px;min-width:200px", "|", "200 100 100")]
    [InlineData("table-layout:fixed;min-width:200px", "[10] | [30]", "200 50 150")] // laid out automatically, having no width
    [InlineData("min-width:5em", "|", "80 40 40")]
    [InlineData("min-width:calc(50% + 10px)", "|", "210 105 105")]
    [InlineData("min-width:min(50%, 150px)", "|", "150 75 75")]
    [InlineData("min-width:stretch", "|", "400 200 200")]
    [InlineData("min-width:500px", "|", "500 250 250")]
    [InlineData("min-width:200px;border-spacing:4px", "|", "200 94 94")]
    [InlineData("min-width:200px", "[10] | / | [30]", "200 50 150 50 150")]
    public void Min_Width_Widens_A_Table(string style, string rows, string widths) =>
        Assert.Equal(widths, LayOut(style, rows));

    /// <summary>
    /// <c>max-width</c> narrows a table with <c>table-layout: fixed</c>, and the columns without a width share what the
    /// others leave of that. The table kept its <c>width</c>.
    /// </summary>
    [Theory]
    [InlineData("width:300px;max-width:100px", "|", "100 50 50")]
    [InlineData("width:100%;max-width:100px", "|", "100 50 50")]
    [InlineData("width:100%;max-width:50%", "|", "200 100 100")]
    [InlineData("width:300px;max-width:calc(50% - 40px)", "|", "160 80 80")]
    [InlineData("width:300px;max-width:100px", "width:20px |", "100 20 80")]
    [InlineData("width:300px;max-width:100px", "width:25% |", "100 25 75")]
    [InlineData("width:300px;max-width:100px", "[130] | [50]", "100 50 50")]
    [InlineData("width:300px;max-width:100px;border-spacing:4px", "|", "100 44 44")]
    [InlineData("width:300px;max-width:0;border-spacing:4px", "[30] |", "12 0 0")]
    public void Max_Width_Narrows_A_Fixed_Table(string style, string rows, string widths) =>
        Assert.Equal(widths, LayOut("table-layout:fixed;" + style, rows));

    /// <summary>
    /// <c>min-width</c> wins over <c>max-width</c> (CSS 2.1 §10.4), and neither makes a table narrower than its columns
    /// need (CSS Tables 3): by the automatic layout for what they hold, and by the fixed one for the widths they are given.
    /// </summary>
    [Theory]
    [InlineData("width:300px;max-width:100px;min-width:200px", "|", "200 100 100")]
    [InlineData("table-layout:fixed;width:300px;max-width:100px;min-width:200px", "|", "200 100 100")]
    [InlineData("min-width:200px;max-width:100px", "|", "200 100 100")]
    [InlineData("width:300px;max-width:60px;min-width:70px", "[30] | [50]", "80 30 50")]
    [InlineData("width:300px;max-width:0", "[30] | [50]", "80 30 50")]
    [InlineData("table-layout:fixed;width:100%;max-width:100px", "width:80px | width:80px", "160 80 80")]
    [InlineData("table-layout:fixed;width:20px;min-width:100px", "width:80px | width:80px", "160 80 80")]
    public void Min_Width_Wins_And_The_Columns_Keep_What_They_Need(string style, string rows, string widths) =>
        Assert.Equal(widths, LayOut(style, rows));

    /// <summary>The columns share the width that <c>min-width</c> gives the table as they share any other.</summary>
    [Theory]
    [InlineData("[10] | [30]", "300 75 225")]
    [InlineData("width:60px | [20]", "300 60 240")]
    [InlineData("width:60px | width:40px", "300 180 120")]
    [InlineData("width:25%[20] | [20]", "300 75 225")]
    [InlineData("width:25% | width:60px | [20]", "300 75 60 165")]
    public void The_Columns_Share_The_Added_Width(string rows, string widths) =>
        Assert.Equal(widths, LayOut("min-width:300px", rows));

    /// <summary>
    /// The <c>box-sizing</c> says what a width is of (CSS Sizing 3 §3.3). That of a <c>&lt;table&gt;</c> is
    /// <c>border-box</c> by browsers' default style, unless its own says otherwise, and that of a <c>&lt;div&gt;</c> with
    /// <c>display: table</c> is not. Either was taken for the border box's, and <c>min-width</c> was not taken at all.
    /// </summary>
    [Theory]
    [InlineData("table", "", 200, 100)]
    [InlineData("table", "box-sizing:border-box;", 200, 100)]
    [InlineData("table", "box-sizing:content-box;", 210, 110)]
    [InlineData("div", "", 210, 110)]
    [InlineData("div", "box-sizing:border-box;", 200, 100)]
    public void A_Table_Element_Counts_Its_Border_Into_Its_Widths(string tag, string boxSizing, double width, double maximum)
    {
        foreach (string layout in new[] { "", "table-layout:fixed;" })
        {
            string style = Edges + boxSizing + layout;

            Assert.Equal(width, LayOutTable(style + "width:200px", tag));
            Assert.Equal(width, LayOutTable(style + "min-width:200px", tag));
            Assert.Equal(width, LayOutTable(style + "width:50px;min-width:50%", tag));
            Assert.Equal(maximum, LayOutTable(style + "width:300px;max-width:100px", tag));
            Assert.Equal(maximum, LayOutTable(style + "width:100%;max-width:25%", tag));
            Assert.Equal(400, LayOutTable(style + "min-width:stretch", tag));
        }
    }

    /// <summary>
    /// A <c>&lt;table&gt;</c> counts its border and padding into its height as well: 100px, where it was 110px tall.
    /// </summary>
    [Theory]
    [InlineData("table", 100)]
    [InlineData("div", 110)]
    public void A_Table_Element_Counts_Its_Border_Into_Its_Height(string tag, double height)
    {
        var table = Table(_page.Block, "height:100px;border-top-width:2px;border-top-style:solid;padding-top:3px;"
            + "border-bottom-width:2px;border-bottom-style:solid;padding-bottom:3px", "|", tag);

        Assert.Equal($"{height}", Twice(() => Format(table.Size.Height)));
    }

    /// <summary>A table without rows has its widths and its limits, too, and is as wide as its captions need.</summary>
    [Theory]
    [InlineData("min-width:200px", "200")]
    [InlineData(Edges + "min-width:200px", "200")]
    [InlineData("width:50px;min-width:200px", "200")]
    [InlineData("width:300px;max-width:100px;min-width:200px", "200")]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", "100")]
    public void A_Table_Without_Rows_Has_Them_Too(string style, string width) =>
        Assert.Equal(width, LayOut(style, ""));

    /// <summary>
    /// A caption is as wide as its table comes to, and the table at least as wide as the caption needs, whatever its limits.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", 30, 200)]
    [InlineData("min-width:20px", 90, 90)]
    [InlineData("table-layout:fixed;width:50px;min-width:200px", 30, 200)]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", 30, 100)]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", 150, 150)]
    public void A_Caption_Goes_By_The_Width_The_Table_Ends_Up_With(string style, int content, double width)
    {
        var table = Table(_page.Block, style, "");
        var caption = Styled(table, "display:table-caption");
        Styled(caption, $"width:{content}px;height:5px");
        var cell = Styled(Styled(table, "display:table-row"), "display:table-cell");

        Assert.Equal($"{width} {width} {width}", Widths(table, caption, cell));
    }

    /// <summary><c>auto</c> margins centre the table, or push it to the end, by the width it ends up with.</summary>
    [Theory]
    [InlineData("margin-left:auto;margin-right:auto;min-width:200px", "100+200")]
    [InlineData("margin-left:auto;min-width:100px", "300+100")]
    [InlineData("margin-left:auto;margin-right:auto;table-layout:fixed;width:300px;max-width:100px", "150+100")]
    [InlineData("margin-left:auto;margin-right:auto;min-width:500px", "0+500")]
    public void Auto_Margins_Go_By_The_Width_The_Table_Ends_Up_With(string style, string place)
    {
        var table = Table(_page.Block, style);

        Assert.Equal(place, Places(table));
    }

    /// <summary>
    /// After a 200px float, a table goes below it where <c>min-width</c> makes it too wide for the room beside, and
    /// stays there where <c>max-width</c> lets it. A limit of <c>stretch</c> is that room.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", "200+200", 0)]
    [InlineData("min-width:300px", "0+300", 20)]
    [InlineData("min-width:75%", "0+300", 20)]
    [InlineData("table-layout:fixed;width:100px;min-width:300px", "0+300", 20)]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", "200+100", 0)]
    [InlineData("min-width:stretch", "200+200", 0)]
    [InlineData("width:300px;max-width:stretch", "200+200", 0)]
    public void A_Table_Fits_Beside_A_Float_By_The_Width_It_Ends_Up_With(string style, string place, double top)
    {
        Float(_page.Block, "left", 200, 20);
        var table = Table(_page.Block, style);

        Assert.Equal(place, Places(table));
        Assert.Equal(top, table.Location.Y, 1);
    }

    /// <summary>
    /// A box as wide as its content is as wide as the table in it, with its limits. It was as wide as what the cells
    /// hold, or as the table's <c>width</c>. A percentage counts for nothing there, as it is one of the width that is
    /// being measured (CSS Sizing 3 §5.2.1), and holds the table in what comes out.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", "|", "200 200")]
    [InlineData("width:50px;min-width:200px", "|", "200 200")]
    [InlineData("width:50%;min-width:200px", "[30] | [50]", "200 200")]
    [InlineData("width:300px;max-width:100px", "[30] | [50]", "100 100")]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", "[130] | [50]", "100 100")]
    [InlineData("table-layout:fixed;width:50px;min-width:200px", "|", "200 200")]
    [InlineData("min-width:75%", "[30] | [50]", "80 80")]
    [InlineData("width:300px;max-width:50%", "|", "300 150")]
    // As wide as its columns need, whatever its width and its limits: for what they hold, for that in each of their rows,
    // for the widths they are given.
    [InlineData("width:20px", "[30] | [50]", "80 80")]
    [InlineData("table-layout:fixed;width:20px", "width:80px | width:80px", "160 160")]
    [InlineData("max-width:60px", "[30] | [50]", "80 80")]
    [InlineData("width:300px;max-width:60px", "[30] | [50]", "80 80")]
    [InlineData("width:300px;max-width:0", "[30] | [50]", "80 80")]
    [InlineData("width:300px;max-width:60px", "[50] | [10] / [10] | [50]", "100 100")]
    [InlineData("max-width:60px", "[50] | [10] / [10] | [50]", "100 100")]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", "width:80px | width:80px", "160 160")]
    [InlineData("table-layout:fixed;width:100%;max-width:100px", "width:80px | width:80px", "160 160")]
    // By its box-sizing, too: the boxes around it counted its border and padding twice.
    [InlineData(Edges + "width:150px;min-width:100px", "|", "150 150")]
    [InlineData(Edges + "box-sizing:content-box;min-width:200px", "|", "210 210")]
    public void A_Box_Around_A_Table_Counts_Its_Limits(string style, string rows, string widths)
    {
        foreach (var kind in Containers)
        {
            var page = new LayoutTestPage("400px");
            var container = kind.Value(page.Block);
            var table = Table(container, style, rows);

            Assert.Equal($"{kind.Key}: {widths}", $"{kind.Key}: {Widths(page, container, table)}");
        }
    }

    /// <summary>The kinds of boxes that are as wide as their content.</summary>
    private static readonly Dictionary<string, Func<CssBox, CssBox>> Containers = new()
    {
        ["float"] = block => Styled(block, "float:left"),
        ["inline-block"] = block => Styled(block, "display:inline-block"),
        ["positioned"] = block => Styled(block, "position:absolute"),
        ["max-content"] = block => Styled(block, "width:max-content"),
        ["min-content"] = block => Styled(block, "width:min-content"),
        ["fit-content"] = block => Styled(block, "width:fit-content"),
        ["flex item"] = block => Styled(Styled(block, "display:flex"), ""),
        ["cell"] = block => Styled(Styled(Table(block, "", ""), "display:table-row"), "display:table-cell"),
    };

    /// <summary>
    /// The box and the table agree on a limit, whatever it comes to. The style engine cannot read each function that browsers
    /// know, and one it cannot read comes to nothing. A table takes that for no limit.
    /// </summary>
    [Theory]
    [InlineData("width:300px;max-width:clamp(100px, 10em, 200px)")]
    [InlineData("width:300px;max-width:calc(20px - 40px)")]
    [InlineData("table-layout:fixed;width:300px;max-width:clamp(100px, 10em, 200px)")]
    [InlineData("width:50px;min-width:clamp(100px, 10em, 200px)")]
    public void A_Box_Around_A_Table_Is_As_Wide_Whatever_A_Function_Comes_To(string style)
    {
        var container = Styled(_page.Block, "float:left");
        var table = Table(container, style, "[30] | [50]");

        string[] widths = Widths(container, table).Split(' ');
        Assert.Equal(widths[1], widths[0]);
    }

    /// <summary>
    /// A caption counts for what a table needs, and so does a column element with a length, by the fixed layout. One with a
    /// percentage needs nothing there, whatever width the cell in its column has.
    /// </summary>
    [Theory]
    [InlineData("width:300px;max-width:60px", 90, "", "90 90")]
    [InlineData("max-width:60px", 90, "", "90 90")]
    [InlineData("table-layout:fixed;width:300px;max-width:60px", 90, "", "90 90")]
    [InlineData("table-layout:fixed;width:50px;max-width:200px", 10, "width:60px", "60 60")]
    [InlineData("table-layout:fixed;width:50px;max-width:200px", 10, "width:25%", "50 50")]
    public void Captions_And_Column_Elements_Count_For_What_A_Table_Needs(string style, int caption, string column, string widths)
    {
        var container = Styled(_page.Block, "float:left");
        var table = Table(container, style, "");
        Styled(Styled(table, "display:table-caption"), $"width:{caption}px;height:5px");
        Styled(table, "display:table-column;" + column);
        var row = Styled(table, "display:table-row");
        Styled(row, "display:table-cell;width:80px");
        Styled(row, "display:table-cell");

        Assert.Equal(widths, Widths(container, table));
    }

    /// <summary>
    /// A box as narrow as its content can be is as narrow as a fixed table in it can be, which does not go by what its cells
    /// hold. With a percentage for its <c>width</c>, the table counted as wide as that, 130px.
    /// </summary>
    [Theory]
    [InlineData("table-layout:fixed;width:50%;min-width:20px", "20 20")]
    [InlineData("table-layout:fixed;width:100%;min-width:20px", "20 20")]
    public void A_Fixed_Table_Can_Be_Narrower_Than_What_It_Holds(string style, string widths)
    {
        var container = Styled(_page.Block, "width:min-content");
        var table = Table(container, style, "[130]");

        Assert.Equal(widths, Widths(container, table));
    }

    /// <summary>What a table needs is measured again in the next layout, by then for other content.</summary>
    [Fact(Timeout = 600000)]
    public void A_Table_Goes_By_What_It_Holds_In_Each_Layout()
    {
        var container = Styled(_page.Block, "float:left");
        var table = Table(container, "max-width:60px", "[80]");
        var content = CellsOf(table).Single().Boxes.Single();

        Assert.Equal("80 80", Widths(container, table));
        content.Width = "120px";
        Assert.Equal("120 120", Widths(container, table));
        content.Width = "30px";
        Assert.Equal("30 30", Widths(container, table));
    }

    /// <summary>
    /// An inline table counts so as well. Its own <c>width</c> and <c>max-width</c> did not go by its limits, nor by
    /// what its columns need.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", "|", "200 200")]
    [InlineData("width:50px;min-width:200px", "|", "200 200")]
    [InlineData("width:300px;max-width:100px", "|", "100 100")]
    [InlineData("width:300px;max-width:100px;min-width:200px", "|", "200 200")]
    [InlineData("width:300px;max-width:60px", "[30] | [50]", "80 80")]
    public void An_Inline_Table_Counts_Its_Limits(string style, string rows, string widths)
    {
        var container = Styled(_page.Block, "float:left");
        var table = Table(container, "display:inline-table;" + style, rows);

        Assert.Equal(widths, Widths(container, table));
    }

    /// <summary>
    /// An inline table goes to the next line where it does not fit beside a 250px box, by the width it ends up with. So
    /// does an inline-block, whose <c>max-width</c> won over its <c>min-width</c>.
    /// </summary>
    [Theory]
    [InlineData("inline-table", "min-width:150px", "", "250+150")]
    [InlineData("inline-table", "min-width:200px", "", "0+200")]
    [InlineData("inline-table", "width:300px;max-width:100px;min-width:200px", "", "0+200")]
    [InlineData("inline-table", "width:20px", "[200]", "0+200")]
    [InlineData("inline-table", "width:300px;max-width:100px", "[200]", "0+200")]
    [InlineData("inline-block", "min-width:200px;max-width:100px", "", "0+200")]
    [InlineData("inline-block", "width:300px;max-width:100px;min-width:120px", "", "250+120")]
    public void An_Inline_Table_Fits_On_Its_Line_By_The_Width_It_Ends_Up_With(string display, string style, string content, string place)
    {
        Styled(_page.Block, "display:inline-block;width:250px;height:30px");
        var box = display == "inline-table"
            ? Table(_page.Block, "display:inline-table;" + style, content)
            : Styled(_page.Block, $"display:{display};height:5px;{style}");

        Assert.Equal(place, Places(box));
    }

    /// <summary>
    /// A float or a positioned table at the right has its right edge there, whatever its columns need: it was placed by its
    /// <c>width</c> and its limits. Where it reaches out past the left edge of the page, its cells are in it still.
    /// </summary>
    [Theory]
    [InlineData("float:right;min-width:200px", "[30] | [50]", "200+200 200+75 275+125")]
    [InlineData("float:right;max-width:60px", "[30] | [50]", "320+80 320+30 350+50")]
    [InlineData("float:right;width:300px;max-width:60px", "[30] | [50]", "320+80 320+30 350+50")]
    [InlineData("float:right;width:50px", "[30] | [50]", "320+80 320+30 350+50")]
    [InlineData("float:right;table-layout:fixed;width:300px;max-width:100px", "|", "300+100 300+50 350+50")]
    [InlineData("position:absolute;right:0;min-width:200px", "[30] | [50]", "200+200 200+75 275+125")]
    [InlineData("position:absolute;right:0;min-width:500px", "|", "-100+500 -100+250 150+250")]
    [InlineData("position:absolute;right:0;width:300px;max-width:60px", "[30] | [50]", "320+80 320+30 350+50")]
    public void A_Table_At_The_Right_Is_Placed_By_The_Width_It_Ends_Up_With(string style, string rows, string places)
    {
        _page.Block.Position = "relative";
        var table = Table(_page.Block, style, rows);

        Assert.Equal(places, Places([table, .. CellsOf(table)]));
    }

    /// <summary>
    /// A percentage of a positioned table is one of the padding box of its containing block, here 340px wide, and not of
    /// the 100px block it is in. So is that of its <c>width</c>, which was one of the block, too.
    /// </summary>
    [Theory]
    [InlineData("min-width:50%", 170)]
    [InlineData("min-width:100%", 340)]
    [InlineData("width:50%", 170)]
    [InlineData("width:100%;max-width:50%", 170)]
    [InlineData("table-layout:fixed;width:100%;max-width:50%", 170)]
    public void A_Percentage_Refers_To_The_Containing_Block_Of_A_Positioned_Table(string style, double width)
    {
        var containingBlock = Styled(_page.Block, "position:relative;width:300px;padding-left:20px;padding-right:20px");
        var table = Table(Styled(containingBlock, "width:100px"), "position:absolute;" + style);

        Assert.Equal($"{width}", Widths(table));
    }

    /// <summary>
    /// A flex or a grid container gives its item a border box, and the table has it, with its border and padding inside. In a
    /// row, those of a <c>&lt;table&gt;</c> came on top of its widths, and in a column, both kinds ended short of it by them.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "min-width:200px", 200, 210)]
    [InlineData("display:flex", "width:50px;min-width:200px", 200, 210)]
    [InlineData("display:flex", "table-layout:fixed;width:300px;max-width:100px", 100, 110)]
    [InlineData("display:flex", "flex-grow:1;min-width:200px", 400, 400)]
    [InlineData("display:flex;flex-direction:column", "min-width:200px", 400, 400)]
    [InlineData("display:flex;flex-direction:column", "width:50px;min-width:200px", 200, 210)]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "min-width:200px", 200, 210)]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "min-width:50%", 200, 210)]
    [InlineData("display:grid", "min-width:200px", 400, 400)]
    [InlineData("display:grid", "table-layout:fixed;width:300px;max-width:100px", 100, 110)]
    [InlineData("display:grid;justify-items:start", "min-width:200px", 200, 210)]
    public void An_Item_Is_As_Wide_As_Its_Limits_Say(string container, string style, double table, double div)
    {
        foreach (var (tag, width) in new[] { ("table", table), ("div", div) })
        {
            var page = new LayoutTestPage("400px");
            var item = Table(Styled(page.Block, container), Edges + style, "", tag);
            var cell = Styled(Styled(item, "display:table-row"), "display:table-cell");

            Assert.Equal($"{tag}: {width} {width - 10}", $"{tag}: {Widths(page, item, cell)}");
        }
    }

    /// <summary>
    /// A flex row does not make a table narrower than its columns need either. It was as wide there as its <c>width</c> or
    /// its <c>max-width</c>, and its cells ran out of it.
    /// </summary>
    [Theory]
    [InlineData("max-width:60px", "[30] | [50]", "80 30 50")]
    [InlineData("width:300px;max-width:60px", "[30] | [50]", "80 30 50")]
    [InlineData("width:20px", "[30] | [50]", "80 30 50")]
    [InlineData("flex-basis:20px;min-width:60px", "[30] | [50]", "80 30 50")]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", "width:80px | width:80px", "160 80 80")]
    public void An_Item_Of_A_Flex_Row_Is_As_Wide_As_Its_Columns_Need(string style, string rows, string widths)
    {
        var table = Table(Styled(_page.Block, "display:flex"), style, rows);

        Assert.Equal(widths, Widths([table, .. CellsOf(table)]));
    }

    /// <summary>
    /// The items of a flex row grow from their border and padding at the least, here 10px of a table's, which its widths have
    /// in them, and not from what its columns need. The other item has none, and grows from nothing.
    /// </summary>
    [Theory]
    [InlineData("flex-grow:1;flex-basis:0", "205 195")]
    [InlineData("flex-grow:1;flex-basis:20px", "210 190")]
    [InlineData("flex-grow:1;width:20px", "210 190")]
    public void An_Item_Grows_From_Its_Border_And_Padding(string style, string widths)
    {
        var row = Styled(_page.Block, "display:flex");
        var table = Table(row, Edges + style, "[30] | [50]");
        var other = Styled(row, "flex-grow:1;flex-basis:0");

        Assert.Equal(widths, Widths(table, other));
    }

    /// <summary>
    /// A table with <c>table-layout: fixed</c> and no width is laid out automatically (CSS 2.1 §17.5.2.1), whatever width a
    /// flex or a grid container finds for it. That one counted as its own, and its columns shared it evenly. One with a width
    /// has the fixed layout, also where the container leaves it none.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "flex-grow:1", "400 150 250")]
    [InlineData("display:flex", "min-width:200px", "200 75 125")]
    [InlineData("display:flex", "max-width:60px", "80 30 50")]
    [InlineData("display:flex;flex-direction:column", "min-width:200px", "400 150 250")]
    [InlineData("display:grid", "min-width:200px", "400 150 250")]
    [InlineData("display:flex", "flex-grow:1;width:200px", "400 200 200")]
    [InlineData("display:flex", "width:200px;max-width:0", "0 0 0")]
    [InlineData("display:grid", "width:200px", "200 100 100")]
    [InlineData("display:block", "width:stretch", "400 200 200")]
    public void The_Layout_Of_A_Table_Goes_By_A_Width_Of_Its_Own(string container, string style, string widths)
    {
        var table = Table(Styled(_page.Block, container), "table-layout:fixed;" + style, "[30] | [50]");

        Assert.Equal(widths, Widths([table, .. CellsOf(table)]));
    }

    /// <summary>
    /// In the collapsing border model, a table has half of the borders its cells share with it, and no padding, from the
    /// first layout on. What is around it was measured before that was settled, and was another width in the next one.
    /// </summary>
    [Theory]
    [InlineData("min-width:100px", 102)]
    [InlineData("max-width:60px", 54)]
    [InlineData("width:150px;max-width:100px", 102)]
    [InlineData("width:100px", 102)]
    public void Collapsed_Borders_Count_From_The_First_Layout_On(string style, double width)
    {
        foreach (var kind in Containers)
        {
            var page = new LayoutTestPage("400px");
            var container = kind.Value(page.Block);
            var table = Table(container, Edges + "border-collapse:collapse;box-sizing:content-box;" + style, "[50]");

            Assert.Equal($"{kind.Key}: {width} {width}", $"{kind.Key}: {Widths(page, container, table)}");
        }
    }

    /// <summary>
    /// Vertical text is laid out on its side, and its lines are as long as the table is tall. So it is the limits of the
    /// height that hold them, and not those of the width, which lie across them.
    /// </summary>
    [Theory]
    [InlineData("height:300px;max-height:100px", 100)]
    [InlineData("table-layout:fixed;height:300px;max-height:100px", 100)]
    [InlineData("min-height:200px", 200)]
    [InlineData("height:300px;max-width:100px", 300)]
    [InlineData("min-width:200px", 60)]
    // Of a height that is not known, as that of the page's block around the table.
    [InlineData("height:300px;max-height:50%", 300)]
    public void The_Height_Limits_Of_A_Table_With_Vertical_Text_Hold_Its_Lines(string style, double height)
    {
        const string Vertical = "writing-mode:vertical-rl;";
        var table = Table(_page.Block, Vertical + style, "");
        var cell = Styled(Styled(table, Vertical + "display:table-row"), Vertical + "display:table-cell");
        Styled(cell, Vertical + "width:10px;height:60px");

        Assert.Equal($"{height}", Twice(() => Format(table.Size.Height)));
    }

    /// <summary>
    /// A control: the columns of a table with vertical text lie one below another, so what they need is no width, neither for
    /// a box around the table nor for the table in a flex row.
    /// </summary>
    [Theory]
    [InlineData("float:left", "20 20")]
    [InlineData("display:flex", "400 20")]
    public void Control_The_Columns_Of_A_Table_With_Vertical_Text_Need_No_Width(string container, string widths)
    {
        const string Vertical = "writing-mode:vertical-rl;";
        var around = Styled(_page.Block, container);
        var table = Table(around, Vertical + "width:20px;height:20px", "");
        var cell = Styled(Styled(table, Vertical + "display:table-row"), Vertical + "display:table-cell");
        Styled(cell, Vertical + "width:10px;height:60px");

        Assert.Equal(widths, Widths(around, table));
    }

    /// <summary>With native zoom, a table's limits are zoomed like its <c>width</c>, and percentages are not.</summary>
    [Theory]
    [InlineData("min-width:50px", 100)]
    [InlineData("min-width:25%", 100)]
    [InlineData("min-width:calc(25% + 10px)", 120)]
    [InlineData("width:20px;min-width:50px", 100)]
    [InlineData("table-layout:fixed;width:150px;max-width:50px", 100)]
    [InlineData("table-layout:fixed;width:100%;max-width:25%", 100)]
    [InlineData(Edges + "min-width:50px", 100)]
    [InlineData(Edges + "box-sizing:content-box;min-width:50px", 120)]
    public void The_Limits_Are_Zoomed(string style, double width)
    {
        bool previous = NativeZoom.Enabled;
        NativeZoom.Enabled = true;
        try
        {
            Assert.Equal($"{width}", Widths(Table(_page.Block, "zoom:2;" + style)));
        }
        finally
        {
            NativeZoom.Enabled = previous;
        }
    }

    /// <summary>
    /// What a table's columns need is measured once in a layout, however many tables it is in: with twice as many around
    /// it, each with limits, there are no more than about twice as many boxes to visit at every level. Measured again for
    /// each, they would double with every table.
    /// </summary>
    [Theory]
    [InlineData("max-width:300px")]
    [InlineData("width:350px;max-width:300px")]
    [InlineData("table-layout:fixed;width:100%;max-width:300px")]
    public void Nested_Tables_Are_Not_Measured_Over_And_Over(string style)
    {
        long shallow = Visits(style, depth: 8), deep = Visits(style, depth: 16);

        Assert.True(deep <= 5 * shallow, $"{deep} visits for 16 tables, {shallow} for 8");
    }

    private static long Visits(string style, int depth)
    {
        var page = new LayoutTestPage("400px");
        var parent = page.Block;
        for (int i = 0; i < depth; i++)
            parent = Styled(Styled(Table(parent, style, ""), "display:table-row"), "display:table-cell");

        Styled(parent, "width:30px;height:5px");

        bool previous = LayoutWorkTrace.Enabled;
        LayoutWorkTrace.Enabled = true;
        LayoutWorkTrace.Reset();
        try
        {
            page.Layout();
            return LayoutWorkTrace.Counts()[LayoutWorkTrace.Counters.IntrinsicVisits];
        }
        finally
        {
            LayoutWorkTrace.Reset();
            LayoutWorkTrace.Enabled = previous;
        }
    }

    /// <summary>Controls, which were right before: limits that the table keeps to by itself, and what is no limit.</summary>
    [Theory]
    [InlineData("width:300px;max-width:100px", "|", "100 50 50")]
    [InlineData("width:100%;max-width:100px", "|", "100 50 50")]
    [InlineData("width:300px;min-width:200px", "|", "300 150 150")]
    [InlineData("table-layout:fixed;width:100px;max-width:300px", "|", "100 50 50")]
    [InlineData("min-width:60px", "[30] | [50]", "80 30 50")]
    [InlineData("min-width:0", "|", "0 0 0")]
    [InlineData("min-width:auto", "[30] | [50]", "80 30 50")]
    [InlineData("table-layout:fixed;width:300px;max-width:none", "|", "300 150 150")]
    public void Control_Limits_That_Do_Not_Hold(string style, string rows, string widths) =>
        Assert.Equal(widths, LayOut(style, rows));

    /// <summary>
    /// A table with the given style, after what <paramref name="parent"/> holds, and with rows as the remarks on this class
    /// describe them.
    /// </summary>
    private static CssBox Table(CssBox parent, string style, string rows = "|", string tag = "table")
    {
        var table = new CssBox(parent, new HtmlTag(tag, false, null), BaseUrl) { Display = CssConstants.Table, BorderSpacing = "0" };
        Style(table, style);

        foreach (string row in rows.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var rowBox = Styled(table, "display:table-row");

            foreach (string cell in row.Split('|', StringSplitOptions.TrimEntries))
            {
                string[] parts = cell.Split('[', ']');
                var cellBox = Styled(rowBox, "display:table-cell;" + parts[0]);

                if (parts.Length > 1)
                    Styled(cellBox, $"width:{parts[1]}px;height:5px");
            }
        }

        return table;
    }

    private static IEnumerable<CssBox> CellsOf(CssBox table) =>
        table.Boxes.SelectMany(static row => row.Boxes).Where(static box => box.Display == CssConstants.TableCell);

    /// <summary>The widths of a table in the page's block, and of its cells.</summary>
    private string LayOut(string style, string rows)
    {
        var table = Table(_page.Block, style, rows);
        return Widths([table, .. CellsOf(table)]);
    }

    /// <summary>The width of a table in a page of its own.</summary>
    private static double LayOutTable(string style, string tag)
    {
        var page = new LayoutTestPage("400px");
        return double.Parse(Widths(page, Table(page.Block, style, "|", tag)), CultureInfo.InvariantCulture);
    }

    private string Widths(params CssBox[] boxes) => Widths(_page, boxes);

    private static string Widths(LayoutTestPage page, params CssBox[] boxes) =>
        Twice(page, () => string.Join(' ', boxes.Select(static box => Format(box.Size.Width))));

    /// <summary>Where each box begins in the page, and how wide it is, as <c>200+100</c>.</summary>
    private string Places(params CssBox[] boxes) =>
        Twice(() => string.Join(' ', boxes.Select(static box => $"{Format(box.Location.X)}+{Format(box.Size.Width)}")));

    private string Twice(Func<string> measure) => Twice(_page, measure);

    /// <summary>What <paramref name="measure"/> gives after a layout, which has to be what it gives after another one.</summary>
    private static string Twice(LayoutTestPage page, Func<string> measure)
    {
        page.Layout();
        string first = measure();
        page.Layout();

        Assert.Equal(first, measure());
        return first;
    }

    private static string Format(double length) => Math.Round(length, 1).ToString("0.#", CultureInfo.InvariantCulture);
}
