using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Absolutely and fixed positioned boxes are laid out last, when the flow of the page is laid out, and once: all that they go by has its
/// size and its place then.
/// </summary>
/// <remarks>
/// They were laid out in the flow, and again once their containing block had a height, both in every layout of the boxes around. So
/// the work doubled with each level of a nest. All places are measured in Chromium 159, and asserted after a second layout, too.
/// Serialized, because the tests of the work take <see cref="LayoutWorkTrace"/>'s process-wide latch.
/// </remarks>
[Collection(nameof(OutOfFlowLayoutTests))]
[CollectionDefinition(nameof(OutOfFlowLayoutTests), DisableParallelization = true)]
public sealed class OutOfFlowLayoutTests
{
    private const string Column = "display:flex;flex-direction:column;", Cell = "display:table-cell;position:relative;";

    /// <summary>
    /// What is in a positioned box is laid out once, also in the fourth of a nest, and whatever lays out what is around each of them more
    /// than once: to find its height, to stretch it or to flex it, to find the lines of a column, or for the row that a cell is in.
    /// </summary>
    /// <param name="positioned">The style of the positioned boxes.</param>
    /// <param name="around">The boxes that each of them is in, in the one before.</param>
    [Theory(Timeout = 600000)]
    [InlineData("position:absolute;bottom:0")]
    [InlineData("position:absolute;height:100%;display:flex;flex-direction:column")]
    [InlineData("position:absolute;top:0;bottom:0;display:flex", "position:relative")]
    [InlineData("position:absolute;bottom:0", "position:relative")]
    [InlineData("position:absolute;top:50%", "position:relative", "")]
    [InlineData("position:absolute;height:50%", "position:relative;height:90px")]
    [InlineData("position:absolute;bottom:0", "position:relative;float:left")]
    [InlineData("position:absolute;top:0", "position:relative;display:inline-block")]
    [InlineData("position:absolute;bottom:0", "display:flex;height:90px", "position:relative")]
    [InlineData("position:absolute;bottom:0", Column + "height:90px", "position:relative;flex:1")]
    [InlineData("position:absolute;top:0", Column + "height:90px", "", "height:100%")]
    [InlineData("position:absolute;bottom:0", "float:left", Column + "flex-wrap:wrap;height:90px", "position:relative")]
    [InlineData("position:absolute;bottom:0", "display:grid;height:90px", "position:relative")]
    [InlineData("position:absolute;bottom:0", "display:table;height:90px", "display:table-row", Cell)]
    [InlineData("position:absolute;height:100%", "display:table", "display:table-row", Cell + "height:1px", "height:100%")]
    [InlineData("position:fixed;top:0", "display:inline-block")]
    [InlineData("position:fixed;bottom:0", Column + "height:90px", "flex:1")]
    public void What_Is_In_A_Positioned_Box_Is_Laid_Out_Once(string positioned, params string[] around)
    {
        Assert.Equal(10, BoxesLaidOut(blocks: 10) - BoxesLaidOut(blocks: 0));

        long BoxesLaidOut(int blocks)
        {
            var page = new LayoutTestPage("800px");
            var box = Styled(page.Block, "position:relative");

            for (int level = 0; level < 4; level++)
            {
                foreach (string style in around)
                    box = Styled(box, style);

                Styled(box, "width:5px;height:20px");
                box = Styled(box, positioned);
            }

            for (int i = 0; i < blocks; i++)
                Styled(box, "width:9px;height:1px");

            LayoutWorkTrace.Reset();
            LayoutWorkTrace.Enabled = true;

            try
            {
                page.Layout();
                page.AssertNothingWaits();
                return LayoutWorkTrace.Counts()[LayoutWorkTrace.Counters.BoxesLaidOut];
            }
            finally
            {
                LayoutWorkTrace.Enabled = false;
                LayoutWorkTrace.Reset();
            }
        }
    }

    /// <summary>
    /// A box without an inset down the page is where the flow has come to it, and goes along with what is around it from there: with the
    /// content of a cell or a block that is aligned, with an item, and with a relative offset. So does a fixed one, which stayed where the
    /// flow had come to it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<div style='display:table;height:100px'><div style='display:table-row'><div style='display:table-cell;vertical-align:middle;"
        + "position:relative'><div style='position:absolute;width:5px;height:50%'></div><div style='width:9px;height:20px'></div></div></div></div>",
        "0,0 9x100(0,0 9x100(0,40 5x50 0,40 9x20))")]
    [InlineData("<div style='display:table;height:100px'><div style='display:table-row'><div style='display:table-cell;vertical-align:middle;"
        + "position:relative'><div style='width:9px;height:20px'></div><div style='position:absolute;width:5px;height:50%'></div></div></div></div>",
        "0,0 9x100(0,0 9x100(0,40 9x20 0,60 5x50))")]
    [InlineData("<div style='display:flex;height:100px'><div style='position:relative'><div style='display:table'><div style='display:table-row'>"
        + "<div style='display:table-cell;height:40px;vertical-align:middle'><div style='position:absolute;width:5px;height:50%'></div>"
        + "<div style='width:9px;height:20px'></div></div></div></div></div></div>",
        "0,0 800x100(0,0 9x100(0,0 9x40(0,0 9x40(0,10 5x50 0,10 9x20))))")]
    [InlineData("<div style='display:table;height:200px'><div style='display:table-row'><div style='display:table-cell'><div style='display:table;height:100%'>"
        + "<div style='display:table-row'><div style='display:table-cell;height:50px;vertical-align:middle'><b>aa<div style='position:absolute;width:5px;height:9px'>"
        + "</div></b></div></div></div></div></div></div>",
        "0,0 16x200(0,0 16x200(0,0 16x200(0,0 16x200(0,108 5x9))))")]
    [InlineData("<div style='height:100px;align-content:center'><div style='width:9px;height:20px'></div>"
        + "<div style='position:absolute;width:5px;height:5px'></div></div>", "0,0 800x100(0,40 9x20 0,60 5x5)")]
    [InlineData("<div style='height:100px;align-content:end;position:relative'><div style='position:absolute;width:5px;height:50%'></div>"
        + "<div style='width:9px;height:20px'></div></div>", "0,0 800x100(0,80 5x50 0,80 9x20)")]
    [InlineData("<div style='display:flex;justify-content:center;align-items:end;height:100px'><div style='width:30px'><div style='height:20px'></div>"
        + "<div style='position:fixed;width:5px;height:5px'></div></div></div>", "0,0 800x100(385,80 30x20(385,80 30x20 385,100 5x5))")]
    [InlineData("<div style='position:relative;top:10px;left:10px'><div style='height:20px'></div><div style='position:fixed;width:5px;height:5px'></div></div>",
        "10,10 800x20(10,10 800x20 10,30 5x5)")]
    [InlineData("<div style='position:relative'><div style='height:100px'></div><div style='position:absolute;bottom:0;width:30px'><div style='height:20px'>"
        + "</div><div style='position:fixed;width:5px;height:5px'></div></div></div>", "0,0 800x100(0,0 800x100 0,80 30x20(0,80 30x20 0,100 5x5))")]
    [InlineData("<div style='display:flex;flex-direction:column;height:100px'><div style='height:20px'></div><div style='position:absolute'><div style='height:10px'>"
        + "</div><div style='position:fixed;width:5px;height:5px'></div></div></div>", "0,0 800x100(0,0 800x20 0,0 0x10(0,0 0x10 0,10 5x5))")]
    [InlineData("<div style='position:relative;left:10px'><b style='position:relative;left:5px;top:3px'>aa<div style='position:absolute;width:5px;height:5px'></div></b></div>",
        "10,0 800x16(15,19 5x5)")]
    public void A_Box_At_Its_Static_Position_Goes_Along(string markup, string places) => AssertPlaces(places, block => MarkupBoxes.Add(block, markup));

    /// <summary>
    /// A box after text that is clamped to two lines is below all three, as if they were shown, and one after a block with such text below what
    /// is left of the block.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<div>aa bb cc dd ee ff<i style='display:block;position:absolute;width:5px;height:9px'></i></div>", 48)]
    [InlineData("<div>aa bb cc dd ee ff</div><i style='display:block;position:absolute;width:5px;height:50%'></i>", 32)]
    public void A_Box_After_Clamped_Text_Is_Below_It(string content, int top)
    {
        var page = new LayoutTestPage("800px");
        var clamp = MarkupBoxes.Add(page.Block, $"<div style='width:40px;overflow:hidden;position:relative'>{content}</div>");
        clamp.LineClamp = "2";
        page.Layout();

        Assert.Equal(32, clamp.Size.Height);
        Assert.Equal(top, MarkupBoxes.Find(clamp, "i").Location.Y);
    }

    /// <summary>
    /// A positioned box is no float, whatever its <c>float</c> is (CSS 2.1 §9.7). What comes after it was beside or below it, and it was not below
    /// the text before it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("x<div style='position:absolute;float:left;width:20px;height:9px'></div>", "0,0 800x16(0,16 20x9)")]
    [InlineData("<div style='position:absolute;float:right;top:0;width:20px;height:9px'></div><div style='height:5px;overflow:hidden'></div>", "0,0 800x5(0,0 20x9 0,0 800x5)")]
    [InlineData("<div style='position:fixed;float:left;width:20px;height:9px'></div><div style='clear:left;height:5px'></div>", "0,0 800x5(0,0 20x9 0,0 800x5)")]
    public void A_Positioned_Box_Is_No_Float(string markup, string places) => AssertPlaces(places, block => MarkupBoxes.Add(block, $"<div>{markup}</div>"));

    /// <summary>
    /// What its insets place goes by its containing block alone, however what is around it is moved: into a column, with aligned content, or with
    /// a line that has another baseline.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<div style='columns:2;height:50px;position:relative'><div style='height:50px'></div><div style='height:50px'>"
        + "<div style='position:absolute;bottom:0;left:0;width:5px;height:9px'></div></div></div>", "0,0 800x50(0,0 392x50 408,0 392x50(0,41 5x9))")]
    [InlineData("<div style='position:relative;height:40px'><div style='height:60px;align-content:end'><div style='height:10px'>"
        + "<div style='position:absolute;bottom:0;left:0;width:5px;height:9px'></div></div></div></div>",
        "0,0 800x40(0,0 800x60(0,50 800x10(0,31 5x9)))")]
    [InlineData("<div style='display:flex;flex-direction:column;height:100px'><div style='flex:1;position:relative'><div style='display:flex;height:100%'>"
        + "<div style='position:absolute;bottom:0;width:5px;height:9px'></div></div></div><div style='height:20px'></div></div>",
        "0,0 800x100(0,0 800x80(0,0 800x80(0,71 5x9)) 0,80 800x20)")]
    [InlineData("<div style='position:relative;top:5px'>x <b style='position:relative;left:2px;top:3px'>aa<div style='position:absolute;top:0;left:0;width:5px;height:50%'></div></b></div>",
        "0,5 800x16(18,8 5x8)")]
    [InlineData("<b style='position:relative'><b style='display:grid'><b style='display:block'><div style='position:absolute;top:3px;left:0;width:5px;height:9px'></div></b></b>x</b>",
        "0,0 0x0(0,0 0x0(0,3 5x9))")]
    [InlineData("<div style='position:relative'><div style='float:left'><div style='display:flex;flex-direction:column;flex-wrap:wrap;height:100px'>"
        + "<div style='width:20px;height:60px'><div style='position:absolute;bottom:0;left:0;width:5px;height:9px'></div></div>"
        + "<div style='width:30px;height:60px'></div></div></div><div style='height:200px'></div></div>",
        "0,0 800x200(0,0 50x100(0,0 50x100(0,0 20x60(0,191 5x9) 20,0 30x60)) 0,0 800x200)")]
    public void Insets_Place_A_Box_In_Its_Containing_Block(string markup, string places) => AssertPlaces(places, block => MarkupBoxes.Add(block, markup));

    /// <summary>
    /// The insets of a box in a positioned inline element go by the line of that, which is moved with the content of the cell or the block it is
    /// in.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<div style='display:table;height:100px'><div style='display:table-row'><div style='display:table-cell;vertical-align:bottom'>*</div></div></div>", 84)]
    [InlineData("<div style='height:100px;align-content:end'>*</div>", null)]
    public void A_Box_In_An_Inline_Element_Goes_By_Its_Line(string around, int? line)
    {
        var page = new LayoutTestPage("800px");
        MarkupBoxes.Add(page.Block, around.Replace("*", "<b style='position:relative'>aa<i style='position:absolute;top:0;right:0;width:5px;height:5px'></i></b>"));
        page.Layout();

        var word = MarkupBoxes.WordsIn(page.Block).Single(static word => word.Text == "aa");
        var icon = MarkupBoxes.Find(page.Block, "i");

        Assert.Equal(FormattableString.Invariant($"11,{line ?? word.Top},5,5"), Boxes(icon));
    }

    /// <summary>
    /// A box that waits in an inline table in a positioned inline element goes along with the content of its cell, though the flow comes by again
    /// after the line is placed.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Box_In_A_Cell_On_A_Line_Goes_Along() => AssertPlaces("0,0 800x33.2(24,0 8x30(24,0 8x30(24,7 5x9)))", block => MarkupBoxes.Add(block,
        "<div>aa <b style='position:relative'><b style='display:inline-table'><b style='display:table-row'><b style='display:table-cell;height:30px;"
        + "vertical-align:middle'><div style='position:absolute;width:5px;height:9px'></div>b</b></b></b></b></div>"));

    /// <summary>
    /// Vertical text is turned after its layout, without the positioned boxes in it. One at its static position is beside the block before it
    /// then, or below the text before it on its line, or where a flex container or a grid has its first item, and was where the flow had come
    /// to it with the text on its side.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical-lr;height:60px", "<div style='width:20px'></div><div style='width:10px'></div><div style='*'></div>", "30,0,5,9")]
    [InlineData("vertical-rl;height:60px;width:100px", "<div style='width:20px'></div><div style='*'></div>", "75,0,5,9")]
    [InlineData("vertical-rl;height:60px;width:100px;padding:3px 7px", "<div style='*'></div><div style='width:20px'></div>", "102,3,5,9")]
    [InlineData("vertical-lr;height:60px", "aa<i style='*'></i>", "0,16,5,9")]
    [InlineData("vertical-rl;height:60px", "aa<i style='*'></i>", "11,16,5,9")]
    [InlineData("vertical-lr;height:60px", "<div style='writing-mode:horizontal-tb'><div style='width:20px;height:20px'></div><div style='*'></div></div>", "0,20,5,9")]
    [InlineData("vertical-lr;height:60px;width:80px;position:relative", "<div style='*;bottom:0;right:0'></div>", "75,51,5,9")]
    [InlineData("vertical-rl;height:60px;position:relative", "<div style='width:20px'></div><div style='*;height:50%'></div>", "-5,0,5,30")]
    [InlineData("vertical-rl;width:100px;height:60px;padding:3px 7px;display:flex", "<div style='width:20px'></div><div style='*'></div>", "102,3,5,9")]
    [InlineData("vertical-lr;width:100px;height:60px;padding:3px 7px;position:relative;display:flex;flex-direction:column",
        "<div style='width:20px'></div><div style='*'></div>", "7,3,5,9")]
    [InlineData("vertical-rl;width:100px;height:60px;padding:3px 7px;display:grid", "<div style='width:20px'></div><div style='*'></div>", "102,3,5,9")]
    [InlineData("vertical-rl;width:100px;height:60px;padding:3px 7px;position:relative;display:grid", "<div style='width:20px'></div><div style='*'></div>", "109,0,5,9")]
    public void A_Box_In_Vertical_Text_Is_Where_That_Has_It(string style, string content, string place)
    {
        var page = new LayoutTestPage("800px");
        MarkupBoxes.Add(page.Block, $"<div style='writing-mode:{style}'>{content.Replace("*", "position:absolute;width:5px;height:9px")}</div>");

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal(place, Boxes(MarkupBoxes.InDocumentOrder(page.Block).Single(static box => box.IsOutOfFlow)));
        }
    }

    /// <summary>
    /// A rule has a layout of its own, which places it in the flow alone, also a positioned one. It goes along with a relative offset from there.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Positioned_Rule_Stays_In_The_Flow()
    {
        var page = new LayoutTestPage("800px");
        var block = Styled(page.Block, "position:relative;top:10px");
        Styled(block, "height:20px");
        var rule = new CssBoxHr(block, new HtmlTag("hr", true, null), block.BaseUrl);
        Style(rule, "position:absolute;width:30px;margin:5px");
        page.Layout();

        Assert.Equal("5,35,30,2", Boxes(rule));
    }

    /// <summary>
    /// The page is as long as what is on it: a footer at the bottom of it makes it no longer, though it is laid out below what is before it, until
    /// its height is known. The page got a scroll bar for that, or one page more.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position:relative;min-height:768px", "height:700px", "position:absolute;bottom:0", 768)]
    [InlineData("position:relative", "height:1000px", "position:absolute;bottom:0", 1000)]
    [InlineData("position:relative", "height:1000px", "position:absolute;bottom:-30px", 1030)]
    [InlineData("position:relative", "height:1000px", "position:absolute;top:100%", 1100)]
    [InlineData("position:relative", "height:1000px", "position:absolute;top:950px;height:20px", 1050)]
    [InlineData("display:grid;position:relative", "height:1000px", "position:absolute;bottom:0", 1000)]
    [InlineData("", "height:1000px", "position:fixed;top:950px", 1000)]
    public void The_Page_Is_As_Long_As_The_Boxes_On_It(string around, string before, string positioned, int length)
    {
        var page = new LayoutTestPage("800px");
        var box = Styled(page.Block, around);
        Styled(box, before);
        Styled(Styled(box, positioned + ";width:100px"), "height:100px");

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal(new SizeF(1024, length), page.Extent);
        }
    }

    /// <summary>
    /// A grid records how far down its items reach, with what is in them, once they are in their places. A box out of the flow in one still waits then,
    /// where it was in the last layout, and further down by as much as the item has been moved since. It does not count before it is laid out.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Box_In_A_Grid_Counts_Where_It_Ends_Up()
    {
        var page = new LayoutTestPage("800px");
        var item = Styled(Styled(page.Block, "display:grid;height:1000px;align-content:end"), "");
        Styled(item, "height:20px");
        var box = Styled(item, "position:absolute;width:5px;height:5px");

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal("0,1000,5,5", Boxes(box));
            Assert.Equal(1005, page.Extent.Height);
        }
    }

    /// <summary>
    /// Where a host has left a block in an inline element, the lines go through it, and through a positioned box in it. They come to a box in that one
    /// before they come to that one itself. It is laid out after it all the same, and not in another place before, which the page kept as its length.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Box_Is_Laid_Out_After_The_Positioned_Box_Around_It()
    {
        var page = new LayoutTestPage("800px");
        MarkupBoxes.Add(page.Block, "<div>aa <b style='position:relative'>x<div><div style='position:absolute;top:-300px;left:0'><b style='display:inline-block'>a"
            + "<i style='display:block;position:absolute;top:350px;left:0;width:5px;height:9px'></i></b></div></div></b></div>");
        page.Layout();

        Assert.Equal("24,50,5,9", Boxes(MarkupBoxes.Find(page.Block, "i")));
        Assert.Equal(59, page.Extent.Height);
        page.AssertNothingWaits();
    }

    /// <summary>A word that runs out of a positioned box makes the page wider, as in any other box.</summary>
    [Fact(Timeout = 600000)]
    public void The_Page_Is_As_Wide_As_A_Word_On_It()
    {
        var page = new LayoutTestPage("800px");
        Words(Styled(page.Block, "position:absolute;top:0;left:0;width:10px"), new string('a', 200));
        page.Layout();
        Assert.Equal(1600, page.Extent.Width);
    }

    /// <summary>
    /// The document in a frame is laid out after the page, with the boxes out of its flow last: <paramref name="display"/> is that of the document
    /// while the page is laid out, <c>none</c> in an <c>iframe</c>, and <c>block</c> in an <c>object</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("none", "position:absolute")]
    [InlineData("block", "position:absolute")]
    [InlineData("none", "position:fixed")]
    [InlineData("block", "position:fixed")]
    public void A_Box_In_A_Frame_Goes_By_That(string display, string positioned)
    {
        var page = new LayoutTestPage("800px");
        Styled(page.Block, "height:20px");
        var document = Styled(Styled(page.Block, "width:200px;height:100px"), $"display:{display}");
        document.IsNestedBrowsingContextRoot = true;
        var box = Styled(Styled(document, ""), positioned + ";right:0;bottom:0;width:5px;height:9px");

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal("195,111,5,9", Boxes(box));
            page.AssertNothingWaits();
        }
    }
}
