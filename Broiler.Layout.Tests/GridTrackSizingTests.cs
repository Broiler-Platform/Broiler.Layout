using System.Drawing;
using System.Text.RegularExpressions;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// What the items of a grid ask of its tracks, be they tables or blocks (CSS Grid §11.5), and what the tracks make of the
/// items.
/// </summary>
/// <remarks>
/// <para>
/// An item is given as its declarations and, after a <c>|</c>, what is in it: a box of a size, as <c>120x10</c>, a text, or
/// nothing. One that starts with <c>table:</c> is a table with that in its one cell.
/// </para>
/// <para>
/// All places are measured in Chromium 159, as <c>left,top widthxheight</c> of each item, and asserted after a second layout,
/// too.
/// </para>
/// </remarks>
public sealed class GridTrackSizingTests
{
    /// <summary>
    /// The items over a flexible track, and those in one alone, size those together (§11.5 step 4): each by what the tracks have
    /// before any of them, and a track is as large as the one that asks it for most. The ones over several tracks came after the
    /// others, and only asked for what those had left: beside 120px in the first of two columns, 20px over both asked for
    /// nothing.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:100px;grid-template-columns:1fr 1fr", "0,0 130x10 0,10 120x10", "grid-column:span 2;min-width:20px|0x10", "|120x10")]
    [InlineData("width:100px;grid-template-columns:1fr 1fr", "0,0 120x10 0,10 130x10", "|120x10", "grid-column:span 2;min-width:20px|0x10")]
    [InlineData("width:100px;grid-template-columns:1fr 1fr", "0,0 130x30 0,30 120x10", "table:grid-column:span 2;padding:10px|0x10", "table:|120x10")]
    [InlineData("width:400px;grid-template-columns:1fr 1fr", "0,0 440x10 0,10 220x16", "table:grid-column:span 2;min-width:440px|30x10", "table:padding:3px|0x10")]
    [InlineData("width:100px;grid-template-columns:1fr 2fr", "0,0 223.3x10 0,10 90x10", "grid-column:span 2;min-width:200px|0x10", "|90x10")]
    [InlineData("width:60px;grid-template-columns:1fr 1fr 1fr", "0,0 100x10 50,10 90x10", "grid-column:span 2;min-width:100px|0x10", "grid-column:2 / span 2;min-width:80px|0x10")]
    [InlineData("width:60px;grid-template-columns:1fr 1fr 1fr", "0,0 170x10 0,10 100x10 100,10 70x10", "grid-column:span 3;min-width:120px|0x10", "grid-column:span 2;min-width:100px|0x10", "|70x10")]
    [InlineData("width:100px;grid-template-columns:50px 1fr 1fr", "0,0 215x10 0,10 50x10 50,10 90x10", "grid-column:span 3;min-width:200px|0x10", "|10x10", "|90x10")]
    [InlineData("width:100px;grid-template-columns:1fr 1fr;column-gap:20px", "0,0 230x10 0,10 120x10", "grid-column:span 2;min-width:200px|0x10", "|120x10")]
    [InlineData("width:60px;grid-template-columns:0fr 0fr", "0,0 100x10 0,10 50x10 50,10 50x10", "grid-column:span 2;min-width:100px|0x10", "|30x10", "|5x10")]
    [InlineData("width:60px;grid-template-columns:0fr 1fr", "0,0 130x10 0,10 30x10 30,10 100x10", "grid-column:span 2;min-width:100px|0x10", "|30x10", "|5x10")]
    [InlineData("grid-template-rows:1fr 1fr;height:50px;width:100px", "0,0 50x100 50,0 50x60", "grid-row:span 2;min-height:80px|", "grid-column:2;height:60px|")]
    [InlineData("grid-template-rows:1fr 1fr;width:100px", "0,0 50x120 50,0 50x60", "grid-row:span 2;min-height:80px|", "grid-column:2;height:60px|")]
    public void Items_Over_Flexible_Tracks_Size_Them_Together(string grid, string expected, params string[] items) =>
        AssertItems(grid, expected, items);

    /// <summary>
    /// A flexible track whose minimum is <c>min-content</c> or <c>max-content</c> has room for that much of an item over several,
    /// which an <c>auto</c> one does not. It had not either.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("minmax(min-content,1fr) 1fr", "0,0 100x10 0,10 60x10 60,10 40x10", "grid-column:span 2|100x10", "|30x10", "|40x10")]
    [InlineData("minmax(min-content,1fr) minmax(min-content,1fr)", "0,0 100x10 0,10 50x10 50,10 50x10", "grid-column:span 2|100x10", "|30x10", "|10x10")]
    [InlineData("minmax(max-content,1fr) minmax(min-content,1fr)", "0,0 112x16 0,16 72x10 72,16 40x10", "grid-column:span 2|aaaa aaaa aaaa", "|30x10", "|40x10")]
    public void One_That_Has_Its_Content_For_Its_Minimum_Holds_It(string columns, string expected, params string[] items) =>
        AssertItems("width:60px;grid-template-columns:" + columns, expected, items);

    /// <summary>
    /// The flexible columns of a grid that is as wide as its content share all of that. A column whose content had made the grid so
    /// wide could come out a hair wider than its share, as the grid has its width rounded. It kept that then, and the others got
    /// what their factors, which are less than 1 together, make of the rest.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("minmax(min-content,1fr) 0.5fr auto min-content", "5,5 45x10", "margin:5px;grid-column:span 2|30x10")]
    [InlineData("1fr 0.5fr", "0,0 40x10 40,0 20x10", "|40x10", "|10x10")]
    public void Flexible_Columns_Share_All_Of_The_Width(string columns, string expected, params string[] items)
    {
        foreach (string width in (string[])["fit-content", "max-content"])
            AssertItems($"width:{width};justify-content:center;grid-template-columns:{columns}", expected, items);
    }

    /// <summary>
    /// A track with an <c>auto</c> minimum and a length for its maximum is no larger than that for what is in an item (§6.6). It is
    /// for a size or a least size of the item, and for its padding. It was as large as the content: <c>minmax(auto,80px)</c> 120px
    /// wide around 120px. A table runs out of it then, as it is never smaller than its cells need.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "0,0 80x10 80,0 320x5", "|120x10")]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "0,0 80x10 80,0 320x5", "|50x10")]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "0,0 100x10 100,0 300x5", "min-width:100px|20x10")]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "0,0 90x10 90,0 310x5", "width:90px|20x10")]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "0,0 100x10 100,0 300x5", "padding:0 50px|120x10")]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "0,0 120x10 80,0 320x5", "table:|120x10")]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "0,0 100x10 100,0 300x5", "table:min-width:100px|20x10")]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) minmax(auto,20px)", "0,0 100x10 0,10 80x5", "grid-column:span 2|120x10")]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) minmax(auto,20px)", "0,0 120x10 0,10 80x5", "table:grid-column:span 2|120x10")]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) minmax(auto,20px)", "0,0 110x10 0,10 85x5", "grid-column:span 2;min-width:110px|20x10")]
    [InlineData("width:50px;grid-template-columns:minmax(auto,80px) minmax(auto,20px);column-gap:10px", "0,0 110x10 0,10 80x5", "grid-column:span 2|120x10")]
    [InlineData("width:100px;grid-template-rows:minmax(auto,30px) auto", "0,0 100x30 0,30 100x5", "|20x50")]
    [InlineData("width:100px;grid-template-rows:minmax(auto,30px) auto", "0,0 100x40 0,40 100x5", "min-height:40px|20x50")]
    [InlineData("width:100px;grid-template-rows:minmax(auto,30px) auto", "0,0 100x50 0,30 100x5", "table:|20x50")]
    public void A_Length_For_Its_Maximum_Caps_A_Track(string grid, string expected, string item) =>
        AssertItems(grid, expected, item, "height:5px|");

    /// <summary>
    /// An image that is 120px wide asks for its own width and its own least width. The host puts it in an anonymous block, which is
    /// the item, and that has neither: <c>min-width: 0</c> on the image did not let its column be narrower. <paramref name="next"/>
    /// is where the next column begins.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "", 80)]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "width:120px", 120)]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "width:max-content", 120)]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "width:fit-content", 80)]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "min-width:120px", 120)]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "min-width:100px;margin:0 5px", 110)]
    [InlineData("width:400px;grid-template-columns:minmax(auto,80px) 1fr", "width:90px;margin:0 auto", 90)]
    [InlineData("width:100px;grid-template-columns:auto 20px", "", 120)]
    [InlineData("width:100px;grid-template-columns:auto 20px", "min-width:0", 80)]
    [InlineData("width:100px;grid-template-columns:auto 20px", "min-width:90px;margin:0 5px", 100)]
    [InlineData("width:100px;grid-template-columns:auto 20px", "min-width:90px;margin:0 10%", 90)]
    [InlineData("width:100px;grid-template-columns:auto 20px", "overflow:hidden", 80)]
    [InlineData("width:100px;grid-template-columns:auto 20px", "width:120px;min-width:0", 120)]
    [InlineData("width:100px;grid-template-columns:1fr 20px", "", 120)]
    [InlineData("width:100px;grid-template-columns:1fr 20px", "min-width:0", 80)]
    public void An_Image_Asks_For_Its_Own_Width(string grid, string image, int next)
    {
        var page = new LayoutTestPage("800px");
        var box = MarkupBoxes.Add(page.Block,
            $"<div style='display:grid;{grid}'><img src='120x10' style='display:block;{image}'/><div style='height:5px'/></div>");
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal((layout, next), (layout, Math.Round(box.Boxes[1].Location.X)));
        }
    }

    /// <summary>
    /// An item over several columns has the space in its area that <c>justify-content</c> puts between them, also while its row is
    /// sized. A heading over two 20px columns broke at 40px, and its row was as tall as that made it. A table that does not
    /// stretch was as wide as 40px let it be: it had been right there before it was laid out in its area.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("space-between", "0,0 200x16 0,16 20x5", "|some words of text here")]
    [InlineData("space-around", "40,0 120x32 40,32 20x5", "|some words of text here")]
    [InlineData("space-evenly", "53.3,0 93.3x48 53.3,48 20x5", "|some words of text here")]
    [InlineData("space-between", "0,0 200x30 0,30 20x5", "padding-top:10%|20x10")]
    [InlineData("space-between", "0,0 200x20 0,20 20x5", "padding-top:10%|")]
    [InlineData("space-between", "0,0 40x40 0,40 20x5", "padding:10%;justify-self:start|")]
    [InlineData("space-between", "0,0 80x16 0,16 20x5", "justify-self:start|some words")]
    [InlineData("space-between", "0,0 200x16 0,16 20x5", "table:|some words of text here")]
    [InlineData("space-between", "50,0 100x16 0,16 20x5", "table:justify-self:center;min-width:50%|some words")]
    [InlineData("space-between", "100,0 100x10 0,10 20x5", "table:justify-self:end;max-width:50%;width:100%|20x10")]
    public void The_Space_Between_Columns_Is_In_The_Area_Over_Them(string justifyContent, string expected, string item)
    {
        string over = item.StartsWith("table:", StringComparison.Ordinal) ? "table:grid-column:span 2;" + item[6..] : "grid-column:span 2;" + item;
        AssertItems($"width:200px;grid-template-columns:20px 20px;justify-content:{justifyContent}", expected, over, "height:5px|");
    }

    /// <summary>
    /// A <c>fit-content</c> width goes by the area, as an <c>auto</c> one does, so the column of such an item gives way as far as
    /// its <c>min-width</c> lets it (§6.6). It was as wide as the least width of its content. One of <c>max-content</c> does not, and
    /// the column holds it whole, whatever its <c>max-width</c>: a table did not get it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(400, "0,0 210x10 210,0 190x5", "width:fit-content|210x10")]
    [InlineData(400, "0,0 210x10 200,0 200x5", "width:fit-content;min-width:0|210x10")]
    [InlineData(400, "0,0 210x10 200,0 200x5", "width:fit-content;min-width:50%|210x10")]
    [InlineData(400, "0,0 220x10 220,0 180x5", "width:fit-content;min-width:220px|210x10")]
    [InlineData(400, "0,0 210x10 210,0 190x5", "width:fit-content;min-width:min-content|210x10")]
    [InlineData(400, "0,0 210x10 210,0 190x5", "width:max-content;min-width:0|210x10")]
    [InlineData(200, "0,0 232x16 232,0 0x5", "width:max-content;max-width:fit-content|aaaa aaaa aaaa aaaa aaaa aaaa")]
    [InlineData(200, "0,0 100x48 100,0 100x5", "width:fit-content;min-width:0|aaaa aaaa aaaa aaaa aaaa aaaa")]
    public void A_Width_By_The_Content_Gives_Way_Or_Not(int width, string expected, string item)
    {
        AssertItems($"width:{width}px;grid-template-columns:1fr 1fr", expected, item, "height:5px|");
        AssertItems($"width:{width}px;grid-template-columns:1fr 1fr", expected, "table:" + item, "height:5px|");
    }

    /// <summary>
    /// A <c>fit-content</c> height goes by the area, too, and the row of such an item gives way as far as its <c>min-height</c> lets
    /// it. That of one with <c>max-content</c> does not.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("0,0 100x50 0,30 100x5", "height:fit-content;min-height:0|20x50")]
    [InlineData("0,0 100x50 0,50 100x5", "height:fit-content|20x50")]
    [InlineData("0,0 100x50 0,50 100x5", "height:max-content;min-height:0|20x50")]
    public void So_Does_A_Height_By_The_Content(string expected, string item)
    {
        AssertItems("width:100px;height:60px;grid-template-rows:1fr 1fr", expected, item, "height:5px|");
        AssertItems("width:100px;height:60px;grid-template-rows:1fr 1fr", expected, "table:" + item, "height:5px|");
    }

    /// <summary>
    /// An item with a percentage for its <c>min-width</c> asks for no more of its column than its borders, and a table with
    /// <c>box-sizing: border-box</c> for those, too. It asked for nothing.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("table:min-width:50%;border:2px solid;box-sizing:border-box|0x10")]
    [InlineData("table:min-width:0;border:2px solid;box-sizing:border-box|0x10")]
    [InlineData("min-width:50%;border:2px solid;box-sizing:border-box|0x10")]
    [InlineData("min-width:0;border:2px solid;box-sizing:border-box|0x10")]
    public void A_Percentage_Minimum_Leaves_The_Borders(string item) =>
        AssertItems("width:400px;grid-template-columns:1fr 1fr", "0,0 4x14 4,0 440x14", item, "min-width:440px|");

    /// <summary>
    /// A grid that is 0px wide has its columns and rows like any other, each column as wide as its items need at the least. All of
    /// its items were in one column, and were not stretched or aligned in their rows.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid-template-columns:auto auto", "0,0 20x20 20,0 30x20", "|20x10", "|30x20")]
    [InlineData("", "0,0 20x10 0,10 20x20", "|20x10", "height:20px|")]
    [InlineData("height:50px;align-items:end", "0,10 20x10 0,30 20x20", "|20x10", "height:20px|")]
    [InlineData("height:50px", "0,0 20x27.5 0,27.5 20x5", "table:|20x10", "height:5px|")]
    [InlineData("grid-template-columns:auto auto", "0,0 20x32 20,0 40x32", "table:|20x10", "table:|some words")]
    [InlineData("grid-template-columns:1fr 2fr", "0,0 40x32 40,0 32x32", "|some words", "|of text")]
    [InlineData("grid-template-columns:50% 30px;column-gap:10px", "0,0 0x10 10,0 30x5", "|20x10", "height:5px|")]
    [InlineData("grid-template-columns:50% 50%", "0,0 0x10 0,0 0x10", "|20x10", "|20x10")]
    [InlineData("grid-template-columns:minmax(0,1fr) 1fr", "0,0 0x10 0,0 30x10", "|20x10", "|30x10")]
    [InlineData("grid-template-columns:max-content minmax(auto,50px)", "0,0 20x32 20,0 40x32", "|20x10", "|some words")]
    [InlineData("grid-template-columns:fit-content(50%)", "0,0 40x32 0,32 40x5", "|some words", "height:5px|")]
    [InlineData("align-items:baseline", "0,0 40x32", "|some words")] // its columns are not sized for baselines, but one stands for them
    [InlineData("", "0,0 0x32 0,32 0x5", "min-width:0|some words", "height:5px|")]
    [InlineData("", "0,0 0x32 0,32 0x5", "overflow:hidden|some words", "height:5px|")]
    public void A_Grid_Without_Any_Width_Has_Its_Columns(string grid, string expected, params string[] items) =>
        AssertItems("width:0;" + grid, expected, items);

    /// <summary>So does one that is 0px tall, with its rows. Its height counted for none, and they were as tall as their items.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("1fr 1fr", "0,0 100x0 0,0 100x30", "min-height:0|20x10", "|20x30")]
    [InlineData("minmax(0,1fr) 20px", "0,0 100x0 0,0 100x5", "|20x10", "height:5px|")]
    [InlineData("minmax(10px,1fr) auto", "0,0 100x10 0,10 100x30", "|20x30", "|20x30")]
    [InlineData("50% 50%", "0,0 100x0 0,0 100x0", "|20x10", "|20x30")]
    [InlineData("fit-content(50%) auto", "0,0 100x10 0,10 100x30", "|20x10", "|20x30")]
    public void A_Grid_Without_Any_Height_Has_Its_Rows(string rows, string expected, params string[] items) =>
        AssertItems("width:100px;height:0;grid-template-rows:" + rows, expected, items);

    /// <summary>
    /// A percentage in the margins of an item refers to its area, which the columns make, and counts for nothing in them. In a
    /// second layout, it counted for what it had come to in the first, if the item was empty, and the columns moved.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("420,20 360x0", "margin:5%;grid-column:2|")]
    [InlineData("420,20 360x10", "margin:5%;grid-column:2;height:10px|")]
    [InlineData("410.5,20.5 369x10", "margin:5%;grid-column:2|20x10")]
    [InlineData("410.5,20.5 369x10", "table:margin:5%;grid-column:2|20x10")]
    [InlineData("560,0 240x10", "margin:0 0 0 10%;grid-column:3;height:10px|")]
    public void A_Percentage_Margin_Counts_For_Nothing_In_The_Columns(string expected, string item) =>
        AssertItems("", expected, item);

    /// <summary>
    /// Nor does one in the padding, which an item that is empty has from the last layout when the columns are sized again. It is
    /// not counted twice for that.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("auto auto", "180,0 20x20 200,0 200x5", "padding:5%;justify-self:end|")]
    [InlineData("auto 100px", "0,0 60x70 300,0 100x5", "padding:10% 5%;width:30px;height:10px|")]
    [InlineData("auto 100px", "120,0 60x70 300,0 100x5", "table:padding:10% 5%;justify-self:center|30x10")]
    public void Nor_Does_A_Percentage_In_The_Padding(string columns, string expected, string item) =>
        AssertItems("width:400px;grid-template-columns:" + columns, expected, item, "height:5px|");

    /// <summary>
    /// The <c>order</c> of the items counts when a grid that is as wide as its content is measured, too. It did not in the first
    /// layout of a page, and the grid was as wide as the columns that the items make in the order of the document.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid-template-columns:auto auto", 60, "order:1|50x10", "|20x10", "|10x10")]
    [InlineData("grid-template-columns:auto auto", 70, "|50x10", "|20x10", "order:-1|10x10")]
    [InlineData("grid-template-columns:auto auto", 40, "order:1|30x10", "grid-column:2|20x10", "|10x10")]
    [InlineData("grid-auto-flow:column;grid-template-rows:auto auto", 70, "order:1|50x10", "|20x10", "|10x10")]
    [InlineData("grid-auto-flow:column;grid-template-columns:60px", 100, "order:1;padding:0 20px|0x10", "|0x10")]
    public void A_Width_By_The_Content_Goes_By_The_Order(string grid, int width, params string[] items)
    {
        foreach (string display in (string[])["float:left", "display:inline-grid", "width:max-content"])
        {
            var page = new LayoutTestPage("800px");
            var box = Grid(page, $"{display};{grid}", items);

            for (int layout = 0; layout < 2; layout++)
            {
                page.Layout();
                Assert.Equal((display, layout, width), (display, layout, Math.Round(box.Size.Width)));
            }
        }
    }

    /// <summary>
    /// A page of no given width is as wide as what is in it, and so are the grids there: as their columns ask for. It is laid out
    /// in 99999px first to find that, and its grids had no width then, so that each text in them broke after every word: here,
    /// the page was 40px wide, as "table" is.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 104, 120)]
    [InlineData("grid-template-columns:auto auto", 104, 120)]
    [InlineData("grid-template-columns:1fr 1fr", 208, 240)]
    [InlineData("grid-template-columns:max-content 1fr", 104, 120)]
    [InlineData("grid-template-columns:repeat(2,50px)", 100, 120)]
    [InlineData("justify-items:start", 104, 120)]
    [InlineData("padding:5px", 114, 130)]
    [InlineData("margin:0 10px", 124, 140)]
    [InlineData("max-width:80px", 80, 120)]
    [InlineData("width:60px", 60, 120)]
    public void A_Page_Of_No_Given_Width_Is_As_Wide_As_Its_Grids(string grid, int aroundText, int aroundBox)
    {
        foreach (var (item, expected) in ((string, int)[])
            [("|the table the", aroundText), ("table:|the table the", aroundText), ("|120x20", aroundBox), ("table:|120x20", aroundBox)])
        {
            var page = new LayoutTestPage("auto");
            var environment = page.Root.LayoutEnvironment;
            Grid(page, grid, item, "height:5px|");

            page.Root.Size = new SizeF(99999, 0);
            page.Layout();
            Assert.Equal((item, expected), (item, Math.Round(environment.ActualSize.Width)));

            page.Root.Size = new SizeF(environment.ActualSize.Width, 0);
            environment.ActualSize = SizeF.Empty;
            page.Layout();
            Assert.Equal((item, expected), (item, Math.Round(environment.ActualSize.Width)));
        }
    }

    private static void AssertItems(string grid, string expected, params string[] items)
    {
        var page = new LayoutTestPage("800px");
        var box = Grid(page, grid, items);

        foreach (string layout in (string[])["first", "second"])
        {
            page.Layout();
            Assert.Equal($"{layout} layout: {expected}", $"{layout} layout: {string.Join(' ', box.Boxes.Select(Place))}");
        }
    }

    private static CssBox Grid(LayoutTestPage page, string style, params string[] items) =>
        MarkupBoxes.Add(page.Block, $"<div style='display:grid;{style}'>{string.Concat(items.Select(Item))}</div>");

    private static string Item(string item)
    {
        int bar = item.IndexOf('|');
        string style = item[..bar], content = item[(bar + 1)..];

        if (Regex.Match(content, @"^(\d+)x(\d+)$") is { Success: true } size)
            content = $"<div style='width:{size.Groups[1]}px;height:{size.Groups[2]}px'></div>";

        return style.StartsWith("table:", StringComparison.Ordinal)
            ? $"<div style='display:table;{style[6..]}'><div style='display:table-row'><div style='display:table-cell;vertical-align:top'>{content}</div></div></div>"
            : $"<div style='{style}'>{content}</div>";
    }

    private static string Place(CssBox box) =>
        $"{Rounded(box.Location.X)},{Rounded(box.Location.Y)} {Rounded(box.Size.Width)}x{Rounded(box.Size.Height)}";
}
