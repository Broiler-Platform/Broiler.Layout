using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// An inline element that is positioned, as a link or a badge, is a block (CSS 2.1 §9.7), and what is in it is laid out as in
/// any other: it is the containing block of that (§10.1).
/// </summary>
/// <remarks>
/// <para>
/// Its <c>display</c> still reads <c>inline</c>, and several parts of layout went by that. Percentages in it were ones of the
/// block around it, and so were the sides that a block or a float in it went to: in a link 200px wide in a block of 400px, an
/// image with <c>width: 50%</c> was 200px wide. A box positioned in it went by the lines in it, its padding and borders
/// did not count around a block, and text beside a block was not laid out at all.
/// </para>
/// <para>
/// Each test shows the markup in a block 400px wide, and where the link is and what is in it, as left, top, width and height,
/// but for the <c>&lt;b&gt;</c>. The lines are as tall as what is on them. Each page is laid out three times, to the same places. They
/// are Chromium 159's.
/// </para>
/// </remarks>
public sealed class PositionedInlineContentTests
{
    /// <summary>A link with a width of its own, or between two sides. All goes by its width, as it does in a <c>&lt;div&gt;</c>.</summary>
    [Theory]
    [InlineData("<a style='position:absolute;width:200px'><img src='100x50' style='width:50%'/></a>", "0,0,200,50 0,0,100,50")]
    [InlineData("<a style='position:absolute;width:200px;height:80px'><img src='100x50' style='height:50%'/></a>", "0,0,200,80 0,0,80,40")]
    [InlineData("<a style='position:absolute;left:0;right:100px'><img src='100x50' style='width:20%;padding-left:10%;margin-left:5%'/></a>", "0,0,300,30 15,0,90,30")]
    [InlineData("<a style='position:absolute;width:200px'><b><img src='100x50' style='width:50%'/></b></a>", "0,0,200,50 0,0,100,50")]
    [InlineData("<a style='position:absolute;width:200px'><i style='display:block;width:50%;height:10px;margin-left:10%'></i></a>", "0,0,200,10 20,0,100,10")]
    [InlineData("<a style='position:absolute;width:200px'><i style='display:block;height:10px'></i></a>", "0,0,200,10 0,0,200,10")]
    [InlineData("<a style='position:absolute;left:100px;width:200px'><i style='float:right;width:25%;height:10px'></i></a>", "100,0,200,10 250,0,50,10")]
    [InlineData("<a style='position:absolute;width:50%'><i style='display:inline-block;width:50%;height:10px;padding-top:10%'></i></a>", "0,0,200,30 0,0,100,30")]
    public void Percentages_And_Sides_Are_Those_Of_The_Link(string markup, string expected)
    {
        AssertPlaces(expected, markup);
        AssertPlaces(expected, markup.Replace("<a ", "<div ").Replace("</a>", "</div>"));
    }

    /// <summary>
    /// A link without a width is as wide as an image or a canvas in it is by itself, or as there is room for, and the percentage is
    /// one of that (CSS Sizing 3 §5.2). The image does not hold the link open, but its <c>min-width</c> does, as another box beside
    /// it. The first and the ninth were right before. Measured by the width that the link has before the image does, they would be
    /// gone.
    /// </summary>
    [Theory]
    [InlineData("<a style='position:absolute'><img src='1200x600' style='width:100%'/></a>", "0,0,400,200 0,0,400,200")]
    [InlineData("<a style='position:absolute'><img src='300x150' style='width:50%'/></a>", "0,0,300,75 0,0,150,75")]
    [InlineData("<a style='position:absolute'><img src='60x30' style='width:100%;display:block'/></a>", "0,0,60,30 0,0,60,30")]
    [InlineData("<a style='position:absolute'><img src='1200x600' style='max-width:50%'/></a>", "0,0,400,100 0,0,200,100")]
    [InlineData("<a style='position:absolute'><i style='display:block'><img src='300x150' style='width:50%'/></i></a>", "0,0,300,75 0,0,300,75 0,0,150,75")]
    [InlineData("<a style='position:absolute'><i style='display:inline-block'><img src='1200x600' style='width:100%'/></i></a>", "0,0,400,200 0,0,400,200 0,0,400,200")]
    [InlineData("<a style='position:absolute'><i style='float:left'><img src='300x150' style='max-width:50%'/></i></a>", "0,0,300,75 0,0,300,75 0,0,150,75")]
    [InlineData("<a style='position:absolute;right:0'><b><img src='300x150' style='width:50%;height:30px'/></b></a>", "340,0,60,30 340,0,30,30")]
    [InlineData("<a style='position:absolute;left:340px'><img src='300x150' style='width:10%;min-width:80px'/></a>", "340,0,80,40 340,0,80,40")]
    [InlineData("<a style='position:absolute;left:340px'><img src='300x150' style='width:10%;height:30px'/><i style='display:inline-block;width:70px;height:20px'></i></a>", "340,0,70,50 340,0,7,30 340,30,70,20")]
    public void A_Link_Is_As_Wide_As_The_Image_In_It_Is_By_Itself(string markup, string expected)
    {
        AssertPlaces(expected, markup);
        AssertPlaces(expected, markup.Replace("<img src=", "<canvas size="));
    }

    /// <summary>The padding and the borders of the link are around a block in it as they are around a line.</summary>
    [Theory]
    [InlineData("<a style='position:absolute;padding:0 10px;border:2px solid'><i style='display:block;width:50px;height:10px'></i></a>", "0,0,74,14 12,2,50,10")]
    [InlineData("<a style='position:absolute;padding:5px'><img src='300x150' style='width:100%;display:block'/></a>", "0,0,310,160 5,5,300,150")]
    public void A_Link_Is_As_Wide_As_A_Block_In_It_With_Its_Edges(string markup, string expected) => AssertPlaces(expected, markup);

    /// <summary>
    /// A box positioned in the link goes by its padding box, and not by the lines in it, of which there are none here. So it does in
    /// a link in a link.
    /// </summary>
    [Theory]
    [InlineData("<a style='position:absolute;width:200px;height:50px;padding:0 10px'><i style='position:absolute;right:0;bottom:0;width:30%;height:20%'></i></a>", "0,0,220,50 154,40,66,10")]
    [InlineData("<a style='position:absolute;left:20px;width:200px;border:2px solid'><b style='position:absolute;left:50%;width:50%'><i style='position:absolute;right:0;width:50%;height:10px'></i></b></a>", "20,0,204,4 122,2,100,0 172,2,50,10")]
    public void A_Box_Positioned_In_The_Link_Goes_By_Its_Padding_Box(string markup, string expected) => AssertPlaces(expected, markup);

    /// <summary>What is beside a block in the link is on lines of its own, above and below it (CSS 2.1 §9.2.1.1).</summary>
    [Theory]
    [InlineData("<a style='position:absolute'><i style='display:inline-block;width:30px;height:20px'></i><i style='display:block;width:50px;height:10px'></i><i style='display:inline-block;width:40px;height:20px'></i></a>", "0,0,50,50 0,0,30,20 0,20,50,10 0,30,40,20")]
    [InlineData("<a style='position:absolute;width:200px'><img src='100x50'/><i style='display:block;width:50%;height:10px'></i></a>", "0,0,200,60 0,0,100,50 0,50,100,10")]
    [InlineData("<a style='position:absolute;padding:0 10px'><i style='display:inline-block;width:30px;height:20px'></i><i style='display:block;width:50px;height:10px'></i></a>", "0,0,70,30 10,0,30,20 10,20,50,10")]
    public void What_Is_Beside_A_Block_In_The_Link_Has_Lines_Of_Its_Own(string markup, string expected) => AssertPlaces(expected, markup);

    /// <summary>So is text, which was not to be seen at all. A character is 8px wide here, and a line 16px tall.</summary>
    [Fact]
    public void So_Has_Text_Beside_A_Block_In_The_Link()
    {
        var page = new LayoutTestPage("400px");
        var link = MarkupBoxes.Add(page.Block, "<a style='position:absolute'>Menu<i style='display:block;width:50px;height:10px'></i>More</a>");
        page.Layout();

        Assert.Equal("0,0,32 0,26,32", string.Join(" ", MarkupBoxes.WordsIn(link).Select(word => $"{word.Left},{word.Top},{word.Width}")));
        Assert.Equal((50, 42), (link.Size.Width, link.Size.Height));
    }

    /// <summary>A control: a link on a line is no block, and what is in it goes by the block around the link.</summary>
    [Theory]
    [InlineData("<a><img src='100x50' style='width:50%'/></a>")]
    [InlineData("<a style='position:relative'><img src='100x50' style='width:50%'/></a>")]
    public void Control_In_A_Link_On_A_Line_It_Is_The_Block_Around_That(string markup) => AssertPlaces("0,0,200,100", markup);

    private static void AssertPlaces(string expected, string markup)
    {
        var page = new LayoutTestPage("400px");
        LayoutTestPage.Style(page.Block, "position:relative;line-height:0");
        var boxes = MarkupBoxes.InDocumentOrder(MarkupBoxes.Add(page.Block, markup)).Where(box => box.HtmlTag is not null).ToList();

        foreach (var box in boxes)
        {
            box.VerticalAlign = "top";

            if (box.HtmlTag!.TryGetAttribute("size")?.Split('x') is [var width, var height])
                (box.Display, box.IntrinsicReplacedSize) = (CssConstants.InlineBlock, new SizeF(int.Parse(width), int.Parse(height)));
        }

        for (int layout = 1; layout <= 3; layout++)
        {
            FlexGridItemBlockification.Generate(page.Root);
            BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
            page.Layout();

            Assert.Equal($"{markup}: {expected}", $"{markup}: {string.Join(" ", boxes.Where(HasAPlace).Select(Place))}");
        }
    }

    /// <summary>Whether a box has a place of its own, as all but the inline elements on a line, which are as tall as their font.</summary>
    private static bool HasAPlace(CssBox box) => box.Display != CssConstants.Inline || box.IsImage || box.IsPositionedInline;

    private static string Place(CssBox box)
    {
        // An image on a line has its place in its rectangle there.
        var border = box.Bounds is { Width: 0, Height: 0 } && box.Rectangles.Count > 0 ? box.Rectangles.Values.Single() : box.Bounds;
        return string.Join(",", new[] { border.Left, border.Top, border.Width, border.Height }.Select(value => LayoutTestPage.Rounded(value)));
    }
}
