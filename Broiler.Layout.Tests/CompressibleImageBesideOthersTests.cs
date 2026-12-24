using System.Drawing;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An image that a percentage lets be narrower (see <see cref="CompressibleImageTests"/>), beside other content: in the box around
/// it, and on the line that the box is on.
/// </summary>
/// <remarks>
/// Characters are 8px wide, and images 40px wide and 20px tall by nature. The sizes and places are Chromium 159's.
/// </remarks>
public sealed class CompressibleImageBesideOthersTests
{
    /// <summary>A box on a line, around an image that can be narrower.</summary>
    private const string Thumbnail =
        "<div style='display:inline-block;vertical-align:top;text-indent:0'><img src='40x20' style='vertical-align:top;max-width:100%'/></div>";

    /// <summary>
    /// A box as wide as its content counts the image as wide as it is by nature, with what is beside it, and the image then takes its
    /// percentage of that. In an 800px block with 20px lines, a float around one with <c>width: 50%</c> was 400px wide, and an
    /// inline-block 0px wide. A floated or block-level one was gone, or had its percentage of what is beside it.
    /// </summary>
    [Theory]
    [InlineData("<div id='box' style='float:left'><img src='40x20' style='width:50%'/></div>", "40x20", "20x10")]
    [InlineData("<div id='box' style='display:inline-block'><img src='40x20' style='width:50%'/></div>", "40x20", "20x10")]
    [InlineData("<div id='box' style='float:left'><img src='40x20' style='float:left;width:50%'/></div>", "40x10", "20x10")]
    [InlineData("<div style='display:table'><div style='display:table-row'><div id='box' style='display:table-cell'>"
        + "<img src='40x20' style='float:left;width:50%'/></div></div></div>", "40x10", "20x10")]
    [InlineData("<div style='display:flex'><div id='box'><img src='40x20' style='float:left;width:50%'/></div></div>", "40x10", "20x10")]
    [InlineData("<div id='box' style='float:left'><img src='40x20' style='width:50%'/>aaaa</div>", "72x23", "36x18")]
    [InlineData("<div id='box' style='float:left'><img src='40x20' style='display:block;width:50%'/><div>aa</div></div>", "40x30", "20x10")]
    // These were right.
    [InlineData("<div id='box' style='float:left'><img src='40x20' style='max-width:100%'/></div>", "40x25", "40x20")]
    [InlineData("<div id='box' style='display:inline-block'><img src='40x20' style='max-width:100%'/>aaaa</div>", "72x25", "40x20")]
    [InlineData("<div id='box' style='float:left;width:300px'><img src='40x20' style='width:50%'/></div>", "300x80", "150x75")]
    [InlineData("<div id='box' style='display:inline-block;width:300px'><img src='40x20' style='display:block;width:50%'/></div>", "300x75", "150x75")]
    public void In_A_Box_As_Wide_As_Its_Content(string markup, string box, string image)
    {
        var page = Page("800px", "line-height:20px", markup);

        foreach (string room in new[] { "800px", "300px", "800px" })
        {
            page.Block.Width = room;
            page.Layout();
            Assert.Equal((room, box, image), (room, SizeInWholePixels(Named(page, "box")), SizeInWholePixels(MarkupBoxes.Find(page.Block, "img"))));
        }
    }

    /// <summary>So was any other element with a percentage for its width, and it still has it of the width that its text gives the box.</summary>
    [Theory]
    [InlineData("<div id='box' style='float:left'><div id='half' style='width:50%'>aaaa</div></div>", "32x20", "16x20")]
    [InlineData("<div id='box' style='display:inline-block'><div id='half' style='width:50%'>aaaa</div></div>", "32x20", "16x20")]
    [InlineData("<div id='box' style='float:left'><div id='half' style='display:inline-block;width:50%'>aaaa</div>bb</div>", "48x20", "24x20")]
    public void Control_Another_Element_In_Such_A_Box(string markup, string box, string half)
    {
        var page = Page("800px", "line-height:20px", markup);
        page.Layout();

        Assert.Equal((box, half), (SizeInWholePixels(Named(page, "box")), SizeInWholePixels(Named(page, "half"))));
    }

    /// <summary>
    /// A box on a line has the room of the whole block (see <see cref="CompressibleImageTests.In_A_Row_Of_Inline_Blocks_None_Is_Squeezed"/>),
    /// also after text, beside a float, and with text or another box in it. Where it does not fit, it goes to the next line, or below the
    /// float, and is not squeezed. The places are those of the boxes and the images, in the order of the markup.
    /// </summary>
    [Theory]
    [InlineData("120px", "", "aaaaaaaaaaa" + Thumbnail, "0,16,40,20 0,16,40,20")]
    [InlineData("120px", "", "aaaaaaaaaaaaaaa" + Thumbnail, "0,16,40,20 0,16,40,20")]
    [InlineData("100px", "", "<div style='float:left;width:70px;height:50px'></div>" + Thumbnail, "0,0,70,50 0,50,40,20 0,50,40,20")]
    [InlineData("100px", "", "<div style='float:right;width:70px;height:50px'></div>" + Thumbnail, "30,0,70,50 0,50,40,20 0,50,40,20")]
    // There is room for it beside the float.
    [InlineData("120px", "", "<div style='float:left;width:70px;height:50px'></div>" + Thumbnail, "0,0,70,50 70,0,40,20 70,0,40,20")]
    [InlineData("100px", "", Thumbnail + "<div style='display:inline-block;vertical-align:top'>aa"
        + "<img src='40x20' style='vertical-align:top;width:50%'/></div>", "0,0,40,20 0,0,40,20 40,0,56,16 56,0,28,14")]
    [InlineData("90px", "", Thumbnail + "<div style='display:inline-block;vertical-align:top'>aa"
        + "<img src='40x20' style='vertical-align:top;width:50%'/></div>", "0,0,40,20 0,0,40,20 0,20,56,16 16,20,28,14")]
    [InlineData("70px", "", Thumbnail + "<div style='display:inline-block;vertical-align:top;padding:0 5px;margin:0 3px'>" + Thumbnail + "</div>",
        "0,0,40,20 0,0,40,20 3,20,50,20 8,20,40,20 8,20,40,20")]
    // In an inline box with padding, after the block's indent, and from the right.
    [InlineData("70px", "", "<span style='padding:0 9px'>" + Thumbnail + Thumbnail + "</span>", "9,0,40,20 9,0,40,20 0,20,40,20 0,20,40,20")]
    [InlineData("100px", "text-indent:30px", Thumbnail + Thumbnail, "30,0,40,20 30,0,40,20 0,20,40,20 0,20,40,20")]
    [InlineData("70px", "direction:rtl", Thumbnail + Thumbnail, "30,0,40,20 30,0,40,20 30,20,40,20 30,20,40,20")]
    // The line may not break before it, and it runs out of the block.
    [InlineData("70px", "white-space:nowrap", Thumbnail + Thumbnail, "0,0,40,20 0,0,40,20 40,0,40,20 40,0,40,20")]
    // On a line of its own, it has the width of the block, and the image gives way to that.
    [InlineData("70px", "", Thumbnail + "<div style='display:inline-block;vertical-align:top'>"
        + "<img src='300x200' style='vertical-align:top;max-width:100%'/></div>", "0,0,40,20 0,0,40,20 0,20,70,46.7 0,20,70,46.7")]
    public void A_Box_That_Does_Not_Fit_On_Its_Line(string room, string style, string markup, string expected)
    {
        var page = Page(room, style, markup);

        foreach (string width in new[] { room, "50px", room })
        {
            page.Block.Width = width;
            page.Layout();

            if (width == room)
                Assert.Equal(expected, Places(page, "div", "img"));
        }
    }

    /// <summary>
    /// A page with a block that is <paramref name="room"/> wide around the boxes of <paramref name="markup"/>, prepared as the host does,
    /// which puts a block-level image in an anonymous block.
    /// </summary>
    private static LayoutTestPage Page(string room, string style, string markup)
    {
        var page = new LayoutTestPage(room);
        Style(page.Block, style);
        MarkupBoxes.Add(page.Block, markup);
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        return page;
    }

    private static CssBox Named(LayoutTestPage page, string id) =>
        MarkupBoxes.InDocumentOrder(page.Block).Single(box => box.HtmlTag?.TryGetAttribute("id") == id);

    /// <summary>Where the elements with these tags are in the block, as <c>left,top,width,height</c>.</summary>
    private static string Places(LayoutTestPage page, params string[] tags) => string.Join(" ", MarkupBoxes.InDocumentOrder(page.Block)
        .Where(box => box != page.Block && tags.Contains(box.HtmlTag?.Name))
        .Select(box => Rectangle(box))
        .Select(place => $"{Rounded(place.Left)},{Rounded(place.Top)},{Rounded(place.Width)},{Rounded(place.Height)}"));

    private static string SizeInWholePixels(CssBox box) =>
        $"{Math.Round(Rectangle(box).Width)}x{Math.Round(Rectangle(box).Height)}";

    /// <summary>The border box a script reads: that of the box, or where it is inline, its rectangle on the line.</summary>
    private static RectangleF Rectangle(CssBox box) =>
        box.Bounds is { Width: 0, Height: 0 } && box.Rectangles.Count > 0 ? box.Rectangles.Values.Single() : box.Bounds;
}
