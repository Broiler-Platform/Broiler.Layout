using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A percentage <c>min-width</c> of an image or a canvas in a box that is as wide as its content: it is resolved against zero
/// while the box is measured, and against the width that comes to after that (CSS Sizing 3 §5.2.1).
/// </summary>
/// <remarks>
/// <para>
/// It was one of the width that the box had when it was measured: all there is room for in a float, a positioned box and one
/// with <c>width: fit-content</c>, and in any box the one of the layout before. In a block 400px wide, a float around an image
/// of 100px by 50px with <c>min-width: 82%</c> was 328px wide and the image 269px by 134.5px, where browsers make the float
/// 100px wide and leave the image as it is. With <c>min-width: 150%</c>, an inline-block and the image in it were half as
/// large again after every layout.
/// </para>
/// <para>
/// The image and the canvas are 100px by 50px by nature here, and each page is laid out three times, to the same sizes. They
/// are Chromium 159's.
/// </para>
/// </remarks>
public sealed class PercentageMinWidthTests
{
    private static readonly Uri BaseUrl = new("file:///percentage-min-width.html");

    /// <summary>A link or a span that is positioned, which is a block then (CSS 2.1 §9.7), but still reads <c>inline</c>.</summary>
    private const string Link = "display:inline;position:absolute;";

    /// <summary>Boxes as wide as their content: the styles of each box and of those in it, down to the one around the element.</summary>
    private static readonly string[][] ContentSized =
    [
        ["float:left"],
        ["position:absolute;left:0;top:0"],
        ["width:fit-content"],
        ["width:max-content"],
        ["width:min-content"],
        ["display:inline-block"],
        ["display:table", "display:table-row", "display:table-cell"],
        ["float:left", ""],
        ["display:grid;justify-items:center", ""],
        [Link],
    ];

    /// <summary>The size of the element, and how wide the box around it is.</summary>
    [Theory]
    [InlineData("min-width:50%", 100, 50, 100)]
    [InlineData("min-width:82%", 100, 50, 100)]
    [InlineData("min-width:100%", 100, 50, 100)]
    [InlineData("min-width:150%", 150, 75, 100)]
    [InlineData("min-width:50%;max-width:60px", 60, 30, 60)]
    [InlineData("min-width:82%;max-width:200px", 100, 50, 100)]
    [InlineData("min-width:82%;width:30px", 30, 15, 30)]
    [InlineData("min-width:82%;height:20px", 40, 20, 40)]
    [InlineData("min-width:82%;padding:5px", 110, 60, 110)]
    [InlineData("min-width:calc(50% + 10px)", 100, 50, 100)]
    [InlineData("min-width:calc(50% + 120px)", 180, 90, 120)] // the 120px count, and half of what they make of the box
    [InlineData("min-width:120px", 120, 60, 120)] // right before, as it is no percentage
    public void It_Is_Resolved_Against_Zero_While_The_Box_Around_It_Is_Measured(string style, double width, double height, double around)
    {
        var cases = from element in new[] { "img", "canvas" } from boxes in ContentSized select (element, boxes);

        Assert.All(cases, test => Assert.All(Lay(test.element, test.boxes, style), size => Assert.Equal((width, height, around), size)));
    }

    /// <summary>A control: where the box around it has a width of its own, the percentage is one of that, in a float as well.</summary>
    [Theory]
    [InlineData("min-width:50%", 100, 50)]
    [InlineData("min-width:82%", 164, 82)]
    [InlineData("min-width:150%", 300, 150)]
    [InlineData("min-width:82%;width:30px", 164, 82)]
    [InlineData("min-width:calc(50% + 10px)", 110, 55)]
    public void Control_It_Is_One_Of_A_Width_That_Is_Given(string style, double width, double height)
    {
        var cases = from element in new[] { "img", "canvas" } from outer in new[] { "", "float:left", "display:inline-block" } select (element, outer);

        Assert.All(cases, test => Assert.All(Lay(test.element, [test.outer, "width:200px"], style), size => Assert.Equal((width, height, 200), size)));
    }

    /// <summary>
    /// In a positioned link, the limits of the element are percentages of the width of the link, whether that has one or is as
    /// wide as its content, and with another inline element in between as well. They were ones of the width of the block around
    /// the link: in a link 200px wide in a block of 400px, <c>min-width: 82%</c> made the element 328px wide.
    /// </summary>
    [Theory]
    [InlineData("width:200px", "min-width:82%", 164, 82, 200)]
    [InlineData("width:200px", "min-width:50%;max-width:60px", 100, 50, 200)]
    [InlineData("width:200px", "max-width:25%", 50, 25, 200)]
    [InlineData("left:0;right:100px", "min-width:82%", 246, 123, 300)]
    [InlineData("right:0", "min-width:150%", 150, 75, 100)]
    public void In_A_Positioned_Link_It_Is_One_Of_The_Width_Of_The_Link(
        string link, string style, double width, double height, double around)
    {
        foreach (string element in new[] { "img", "canvas" })
        {
            Assert.All(Lay(element, ["position:relative", Link + link], style), size => Assert.Equal((width, height, around), size));
            Assert.All(Lay(element, ["position:relative", Link + link, "display:inline"], style),
                size => Assert.Equal((width, height), (size.Width, size.Height)));
        }
    }

    /// <summary>
    /// So the element stays in a card that has the link at its right. The link was as wide as the element should be, and the
    /// element was 82% of the card, and stuck out of that by 228px.
    /// </summary>
    [Theory]
    [InlineData("img")]
    [InlineData("canvas")]
    public void In_A_Link_At_The_Right_Of_A_Card_It_Stays_In_The_Card(string element)
    {
        var page = new LayoutTestPage("400px");
        var card = LayoutTestPage.Styled(page.Block, "position:relative");
        var box = Add(LayoutTestPage.Styled(card, Link + "right:0;top:0"), element, "min-width:82%");
        page.Layout();

        Assert.Equal((300, 400), (Math.Round(BorderBox(box).Left, 1), Math.Round(BorderBox(box).Right, 1)));
    }

    /// <summary>
    /// A page scrolls as far as the image on it reaches, 1536px on one of 1024px, which goes by what it is laid out as and not
    /// by what it counts for in a box around it.
    /// </summary>
    [Fact]
    public void Control_A_Page_Is_As_Wide_As_The_Image_On_It_Reaches()
    {
        var page = new LayoutTestPage("1024px");
        Add(page.Block, "img", "min-width:150%");
        page.Layout();

        Assert.Equal(1536, page.Root.LayoutEnvironment.ActualSize.Width, 1);
    }

    /// <summary>
    /// The size of an <paramref name="element"/> in <paramref name="boxes"/> in a block 400px wide, and the width of the last of
    /// them, in each of three layouts.
    /// </summary>
    private static List<(double Width, double Height, double Around)> Lay(string element, string[] boxes, string style)
    {
        var page = new LayoutTestPage("400px");
        var parent = boxes.Aggregate(page.Block, LayoutTestPage.Styled);
        var box = Add(parent, element, style);

        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);

        var sizes = new List<(double Width, double Height, double Around)>();
        for (int layout = 1; layout <= 3; layout++)
        {
            page.Layout();

            // An image is drawn as large as its word.
            var border = BorderBox(box);
            if (element == "img")
                Assert.Equal(border.Width - box.ActualPaddingLeft - box.ActualPaddingRight, box.Words[0].Width, 1);

            sizes.Add((Math.Round(border.Width, 1), Math.Round(border.Height, 1), Math.Round(parent.Size.Width, 1)));
        }

        return sizes;
    }

    /// <summary>The border box of an element. An image on a line has it in its rectangle there.</summary>
    private static RectangleF BorderBox(CssBox box) =>
        box.Bounds is { Width: 0, Height: 0 } ? box.Rectangles.Values.Single() : box.Bounds;

    /// <summary>A box for an element of 100px by 50px, as Broiler.HTML makes it.</summary>
    private static CssBox Add(CssBox parent, string element, string style)
    {
        CssBox box = element == "img"
            ? new CssBoxImage(parent, new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "100x50" }), BaseUrl)
                { Display = CssConstants.Inline }
            : new CssBox(parent, new HtmlTag("canvas", false, null), BaseUrl)
                { Display = CssConstants.InlineBlock, IntrinsicReplacedSize = new SizeF(100, 50) };

        LayoutTestPage.Style(box, style);
        return box;
    }
}
