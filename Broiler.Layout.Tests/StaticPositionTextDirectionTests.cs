using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.MeasuredBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// A positioned box without <c>left</c> and <c>right</c> stands where it would in the flow (CSS 2.1
/// §10.3.7), and in right-to-left text that is held at its right: at the right of its container, or left
/// of what is before it on a line, and reaching out at the left if it is too wide.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="InlineStaticPositionTests"/> has such a box on lines of text and among blocks. Here it is in
/// spans that run their own way, in grids, and in what gets its place only once it is laid out, with the
/// positioned boxes in it: a box on a line, an item of a row, the content of a table cell.
/// </para>
/// <para>
/// The numbers are <c>left..right</c> on the page, measured in Chromium 159. The boxes are in a block
/// 300px wide with <c>direction: rtl</c>, at the left of the page.
/// </para>
/// </remarks>
public sealed class StaticPositionTextDirectionTests
{
    /// <summary>
    /// Control, which passes before and after: in a block of its own the box is at the start, one of 100px
    /// and one of 2,000px. Margins keep their sides, and percentages are of the containing block, the page
    /// 1,024px wide here.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "width:100px", "200..300")]
    [InlineData("rtl", "width:2000px", "-1700..300")]
    [InlineData("rtl", "width:100px;margin-left:5px;margin-right:20px", "180..280")]
    [InlineData("rtl", "width:100px;margin-left:auto;margin-right:auto", "200..300")]
    [InlineData("rtl", "width:100px;padding-left:4px;border-right-width:6px;border-right-style:solid", "190..300")]
    [InlineData("rtl", "width:12.5%;margin-right:6.25%", "108..236")]
    [InlineData("rtl", "width:100px;top:7px", "200..300")]
    [InlineData("rtl", "width:100px;bottom:7px", "200..300")]
    [InlineData("rtl", "width:100px;direction:ltr", "200..300")]
    [InlineData("ltr", "width:100px", "0..100")]
    [InlineData("ltr", "width:2000px", "0..2000")]
    [InlineData("ltr", "width:100px;direction:rtl", "0..100")]
    public void Control_In_A_Block_It_Is_At_Its_Start(string direction, string style, string places)
    {
        foreach (string position in (string[])["absolute", "fixed"])
        {
            var (page, block) = Block($"direction:{direction}");
            var box = Add(block, $"position:{position};height:10px;{style}");

            page.Layout();

            Assert.Equal(places, Across(box));
        }
    }

    /// <summary>
    /// Control, which passes before and after: the start is that of the content of the block it is in,
    /// which need not be the one it is positioned in, and has a direction of its own.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("padding-left:11px;padding-right:7px;border-right-width:3px;border-right-style:solid", "190..290")]
    [InlineData("position:relative;left:13px", "213..313")]
    [InlineData("margin-right:20px", "180..280")]
    [InlineData("direction:ltr", "0..100")]
    [InlineData("width:50px", "200..300")]
    public void Control_It_Goes_By_The_Block_It_Is_In(string style, string places)
    {
        var page = new LayoutTestPage("1024px");
        var outer = Add(page.Block, "position:relative;width:300px;direction:rtl");
        var block = Add(outer, style.Contains("width:50px") ? style : "width:300px;" + style);
        var box = Add(block, "position:absolute;width:100px;height:10px");

        page.Layout();

        Assert.Equal(places, Across(box));
    }

    /// <summary>
    /// Control, which passes before and after: as wide as its content, 60px, the box ends at the right,
    /// and what is in it is where the box is.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Box_As_Wide_As_Its_Content_Ends_At_The_Right()
    {
        var (page, block) = Block();
        var box = Add(block, "position:absolute;padding-left:3px;padding-right:5px");
        var inner = Add(box, "width:60px;height:10px");
        var innermost = Add(inner, "width:20px;height:5px");

        page.Layout();

        Assert.Equal("232..300 235..295 275..295", Across(box, inner, innermost));
    }

    /// <summary>
    /// It is no wider than the room there is up to where it ends: seven inline-blocks of 50px are on two
    /// lines in the 300px left of there, though the page is wider. They were on one, and the box began
    /// outside the page, where nothing can be scrolled to.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Box_As_Wide_As_Its_Content_Fits_The_Room_Left_Of_Its_Place()
    {
        var (page, block) = Block();
        var box = Add(block, "position:absolute");
        var words = Enumerable.Range(0, 7).Select(_ => Inline(box, "width:50px")).ToArray();

        page.Layout();

        Assert.Equal("0..300", Across(box));
        Assert.Equal("250..300 0..50 250..300", Across(words[0], words[5], words[6]));
    }

    /// <summary>
    /// An item of a row gets its place there after it is laid out, with what is in it. The room for a
    /// positioned box in it is what the item has then: three inline-blocks of 60px are on one line in an
    /// item at the start of the row, whichever side that is, and each on its own in one 100px from its end.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "", "0..180", "120..180")]
    [InlineData("rtl", "", "120..300", "120..180")]
    [InlineData("ltr", "width:200px;height:5px;flex-shrink:0", "200..300", "200..260")]
    [InlineData("rtl", "width:200px;height:5px;flex-shrink:0", "0..100", "40..100")]
    public void The_Room_Is_That_Of_The_Item_Where_It_Is(string direction, string before, string places, string last)
    {
        var (page, block) = Block($"position:relative;display:flex;direction:{direction}");
        if (before.Length > 0)
            Add(block, before);
        var box = Add(Add(block, "width:100px;height:10px;flex-shrink:0"), "position:absolute");
        var inner = Enumerable.Range(0, 3).Select(_ => Inline(box, "width:60px")).ToArray();

        page.Layout();

        Assert.Equal(places, Across(box));
        Assert.Equal(last, Across(inner[2]));
    }

    /// <summary>
    /// The <c>vertical-align</c> of a table cell moves what is in it, and with it a positioned box: 25px
    /// down with a block of 10px in the middle of 60px, and 50px at the bottom. One as wide as its
    /// content is laid out again in a positioned table, once the table has its width, and stays there.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "top", "0..15", "0..9")]
    [InlineData("ltr", "middle", "0..15", "25..34")]
    [InlineData("rtl", "middle", "285..300", "25..34")]
    [InlineData("rtl", "bottom", "285..300", "50..59")]
    public void It_Goes_With_The_Content_Of_Its_Cell(string direction, string verticalAlign, string across, string down)
    {
        var (page, block) = Block($"direction:{direction}");
        var row = Add(Add(block, "position:relative;display:table;border-spacing:0", "table"), "display:table-row", "tr");
        var cell = Add(row, $"display:table-cell;height:60px;vertical-align:{verticalAlign}", "td");
        var box = Add(cell, "position:absolute");
        Add(box, "width:15px;height:9px");
        Add(cell, "width:40px;height:10px");
        Add(Add(row, "display:table-cell", "td"), "width:30px;height:10px");

        page.Layout();

        Assert.Equal(across, Across(box));
        Assert.Equal(down, Down(box));
    }

    /// <summary>
    /// One that <c>top</c> or <c>bottom</c> places does not go with the content of the cell: 10px from the
    /// top and 3px from the bottom of 40px, of the table around the cell or of the cell, which has its
    /// height from its row only once its own content is laid out. The first was 15px further down in the
    /// table, and the last 16.5px higher than here in the cell.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position:relative;", "", "top:10px", "10..15")]
    [InlineData("position:relative;", "", "bottom:3px", "32..37")]
    [InlineData("", "position:relative;", "top:10px", "10..15")]
    [InlineData("", "position:relative;", "bottom:3px", "32..37")]
    public void One_With_An_Inset_Stays_In_A_Cell(string table, string cell, string inset, string down)
    {
        var (page, block) = Block();
        var row = Add(Add(block, table + "display:table;border-spacing:0", "table"), "display:table-row", "tr");
        Add(Add(row, "display:table-cell", "td"), "width:50px;height:40px");
        var content = Add(Add(row, cell + "display:table-cell;vertical-align:middle", "td"), "width:30px;height:10px");
        var box = Add(content, $"position:absolute;width:10px;height:5px;{inset}");

        for (int i = 0; i < 2; i++)
        {
            page.Layout();
            Assert.Equal("15..25", Down(content));
            Assert.Equal(down, Down(box));
        }
    }

    /// <summary>
    /// In a span it stands where what is before it in the span ends, on the side the span's own text
    /// goes on: left of the 30px box in right-to-left text, right of it in left-to-right.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "rtl", "208..218")]
    [InlineData("rtl", "ltr", "188..198")]
    [InlineData("ltr", "rtl", "100..110")]
    public void In_A_Span_It_Is_By_The_Direction_Of_The_Span(string direction, string own, string places)
    {
        var (page, block) = Block($"direction:{direction}");
        Inline(block, "width:50px");
        var span = Add(block, $"display:inline;direction:{own};unicode-bidi:isolate;padding-right:2px", "span");
        Inline(span, "width:30px");
        var box = Add(span, "display:inline;position:absolute;width:10px;height:5px", "span");
        Inline(span, "width:60px");

        page.Layout();

        Assert.Equal(places, Across(box));
    }

    /// <summary>
    /// A block-level box in a span that runs the other way than its line is below the line if something
    /// on the line is nearer to the line's start than it is, not if something is before it in the
    /// document: the first in a left-to-right span is at the end of a right-to-left line.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "rtl", 0, "200..300", "0..5")]
    [InlineData("rtl", "rtl", 1, "200..300", "16..21")]
    [InlineData("rtl", "ltr", 0, "200..300", "16..21")]
    [InlineData("rtl", "ltr", 1, "200..300", "0..5")]
    [InlineData("ltr", "rtl", 0, "0..100", "16..21")]
    [InlineData("ltr", "rtl", 1, "0..100", "0..5")]
    public void A_Block_In_A_Span_Is_Below_What_Is_Before_It_On_The_Line(
        string direction, string own, int index, string across, string down)
    {
        var (page, block) = Block($"direction:{direction}");
        var span = Add(block, $"display:inline;direction:{own};unicode-bidi:isolate", "span");
        CssBox? box = null;

        for (int i = 0; i < 2; i++)
        {
            if (i == index)
                box = Add(span, "position:absolute;width:100px;height:5px");
            if (i == 0)
                Inline(span, "width:50px");
        }

        page.Layout();

        Assert.Equal(across, Across(box!));
        Assert.Equal(down, Down(box!));
    }

    /// <summary>
    /// Control, which passes before and after. CSS Writing Modes 4 §8: the page, which is what a box
    /// directly in the body is in here, goes by the direction of the <c>body</c>, whatever that of the
    /// <c>html</c> element.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "rtl", "924..1024")]
    [InlineData("ltr", "rtl", "924..1024")]
    [InlineData("rtl", "ltr", "0..100")]
    [InlineData("ltr", "ltr", "0..100")]
    public void Control_On_A_Page_It_Goes_By_The_Body(string html, string body, string places)
    {
        var (page, bodyBox) = Page(html, body);
        var box = Add(bodyBox, "position:absolute;width:100px;height:10px");

        page.Layout();

        Assert.Equal(places, Across(box));
    }

    /// <summary>
    /// In a grid it stands where an item of its own would: at the start of the grid's content, or where
    /// <c>justify-self</c> or the grid's <c>justify-items</c> puts it. It was below the items before it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "", "", "189..289")]
    [InlineData("rtl", "justify-items:center", "", "97.5..197.5")]
    [InlineData("rtl", "justify-items:left", "", "6..106")]
    [InlineData("rtl", "justify-items:left", "justify-self:start", "189..289")]
    [InlineData("rtl", "", "justify-self:end", "6..106")]
    [InlineData("ltr", "", "", "6..106")]
    [InlineData("ltr", "justify-items:end", "", "189..289")]
    public void In_A_Grid_It_Is_Where_An_Item_Would_Be(string direction, string gridStyle, string style, string places)
    {
        var (page, block) = Block($"direction:{direction}");
        var grid = Add(block, $"display:grid;grid-template-columns:70px 80px;padding-left:6px;padding-right:11px;{gridStyle}");
        Add(grid, "height:20px");
        Add(grid, "height:20px");
        var box = Add(grid, $"position:absolute;width:100px;height:10px;{style}");

        page.Layout();

        Assert.Equal(places, Across(box));
        Assert.Equal("0..10", Down(box));
    }

    /// <summary>
    /// A box that is moved after it is laid out takes its positioned boxes along: an inline-block to its
    /// place on the line, a flex item, a table and a grid item to theirs. One that is positioned against
    /// a box outside stays where that has it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("inline-block", "180..190 5..15")]
    [InlineData("flex", "180..190 5..15")]
    [InlineData("grid", "120..130 5..15")]
    [InlineData("table", "180..190 5..15")]
    public void It_Goes_With_The_Box_It_Is_In(string container, string places)
    {
        var (page, block) = Block("position:relative");
        CssBox holder;

        switch (container)
        {
            case "inline-block":
                Inline(block, "width:110px");
                holder = Inline(block, "width:60px");
                break;
            case "table":
                var row = Add(Add(Add(block, "display:table;border-spacing:0"), "display:table-row-group"), "display:table-row");
                Add(Add(row, "display:table-cell"), "width:110px;height:10px");
                holder = Add(row, "display:table-cell;vertical-align:top");
                Add(holder, "width:60px;height:0");
                break;
            default:
                var parent = Add(block, $"display:{container};grid-template-columns:170px 60px;grid-template-rows:20px");
                Add(parent, "width:110px");
                holder = Add(parent, "width:60px");
                break;
        }

        var box = Add(holder, "position:absolute;width:10px;height:5px");
        var outside = Add(holder, "position:absolute;left:5px;top:0;width:10px;height:5px");

        page.Layout();
        Assert.Equal(places, Across(box, outside));

        page.Layout();
        Assert.Equal(places, Across(box, outside));
    }

    /// <summary>
    /// A fixed box without insets goes with the box it is in, too, across the page and down it: a flex
    /// item of 60px by 10px in the middle of a row 50px high. With insets it stays in the viewport.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "120..130", "20..25")]
    [InlineData("rtl", "170..180", "20..25")]
    public void A_Fixed_Box_Goes_With_The_Item_It_Is_In(string direction, string across, string down)
    {
        var (page, block) = Block($"direction:{direction}");
        var item = Add(Add(block, "display:flex;height:50px;justify-content:center;align-items:center"), "width:60px;height:10px");
        var atRest = Add(item, "position:fixed;width:10px;height:5px");
        var inViewport = Add(item, "position:fixed;left:3px;top:4px;width:10px;height:5px");

        page.Layout();

        Assert.Equal(across, Across(atRest));
        Assert.Equal(down, Down(atRest));
        Assert.Equal("3..13", Across(inViewport));
        Assert.Equal("4..9", Down(inViewport));
    }

    private static (LayoutTestPage Page, CssBox Block) Block(string style = "")
    {
        var page = new LayoutTestPage("1024px");
        return (page, Add(page.Block, "width:300px;direction:rtl;" + style));
    }

    /// <summary>A page of an <c>html</c> element and a <c>body</c> with these directions.</summary>
    private static (LayoutTestPage Page, CssBox Body) Page(string html, string body)
    {
        var page = new LayoutTestPage("1024px");
        page.Root.Boxes.Clear();
        return (page, Add(Add(page.Root, $"direction:{html}", "html"), $"direction:{body}", "body"));
    }

    private static CssBox Inline(CssBox parent, string style) =>
        Add(parent, "display:inline-block;vertical-align:top;height:10px;" + style);
}
