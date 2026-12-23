using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Under <c>box-sizing: border-box</c>, the <c>width</c> and <c>height</c> of an image are those of its border box
/// (CSS Sizing 3 §3.3), and the image has what its padding and borders leave of them.
/// </summary>
/// <remarks>
/// <para>
/// A length was taken for the size of the image itself, and the padding and the borders came on top of it: a thumbnail
/// with <c>width: 100px; padding: 10px</c> was 120px wide on a page with <c>* { box-sizing: border-box }</c>, where
/// browsers make it 100px wide. Percentages and limits were right, and so was an image that floats, is positioned or
/// is the item of a row, which is sized by itself.
/// </para>
/// <para>
/// The image is 30px by 20px here, with 10px of padding on each side, in a block 400px wide. All sizes are Chromium
/// 159's.
/// </para>
/// </remarks>
public sealed class BorderBoxImageTests
{
    private const string Padded = "box-sizing:border-box;padding:10px;";

    private static readonly Uri BaseUrl = new("file:///border-box-image.html");

    /// <summary>The style of a container, and of the image in it.</summary>
    public static TheoryData<string, string> Places => new()
    {
        { "", "" },
        { "", "display:block" },
        { "", "float:left" },
        { "position:relative", "position:absolute;left:5px;top:5px" },
        { "display:inline-block", "" },
        { "float:left", "" },
        { "display:flex;align-items:flex-start", "" },
        { "display:flex;flex-direction:column;align-items:flex-start", "" },
        { "display:grid;justify-items:start;align-items:start", "" },
    };

    /// <summary>A length holds the padding, in any unit, and the ratio gives the other side of what is inside it.</summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void An_Image_Is_As_Large_As_It_Is_Told_To_Be(string container, string image)
    {
        AssertSize("100x73.3", container, image, "width:100px");
        AssertSize("65x50", container, image, "height:50px");
        AssertSize("100x50", container, image, "width:100px;height:50px");
        AssertSize("80x60", container, image, "width:5em");
        AssertSize("42x34.7", container, image, "width:calc(2em + 10px)");
        AssertSize("60x46.7", container, image, "width:100px;max-width:60px");
    }

    /// <summary>
    /// An image is as large as its padding at the least, and a minimum that raises a size with nothing left for the image
    /// in it gives the other side, too, as for any other size.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void An_Image_With_No_Room_In_Its_Padding_Is_As_Large_As_That(string container, string image)
    {
        AssertSize("20x20", container, image, "width:5px");
        AssertSize("20x20", container, image, "width:0;height:0");
        AssertSize("80x60", container, image, "width:12px;min-width:80px");
        AssertSize("80x60", container, image, "height:12px;min-height:60px");
    }

    /// <summary>
    /// A ratio that an image declares is one of its border box, too (CSS Sizing 4 §4): with one of 2, an image 200px wide is
    /// 100px high, padding and all. It was one of what is inside the padding, for a height of 110px, as one with <c>auto</c>
    /// is, like the ratio an image has by nature.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void A_Declared_Ratio_Is_One_Of_The_Border_Box(string container, string image)
    {
        AssertSize("200x100", container, image, "aspect-ratio:2;width:200px");
        AssertSize("100x50", container, image, "aspect-ratio:2;height:50px");
        AssertSize("120x60", container, image, "aspect-ratio:2;width:200px;max-width:120px");
        AssertSize("80x40", container, image, "aspect-ratio:2;height:10px;min-height:40px");
        AssertSize("200x140", container, image, "aspect-ratio:auto 3 / 2;width:200px");
    }

    /// <summary>So is that of a canvas, which is sized by the same rules in a place of its own.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:inline-block")]
    [InlineData("display:block")]
    [InlineData("float:left")]
    [InlineData("position:absolute")]
    public void The_Declared_Ratio_Of_A_Canvas_Is_One_Of_Its_Border_Box(string style)
    {
        foreach (var (size, expected) in ((string, string)[])[("width:200px", "200x100"), ("height:50px", "100x50"),
            ("width:200px;box-sizing:content-box", "220x120")])
        {
            var page = new LayoutTestPage("400px");
            var canvas = Tagged(page.Block, "canvas", $"{Padded}aspect-ratio:2;{style};{size}");
            canvas.IntrinsicReplacedSize = new SizeF(30, 20);
            page.Layout();

            Assert.Equal($"{size}: {expected}", $"{size}: {SizeOf(canvas)}");
        }
    }

    /// <summary>
    /// A box as wide as its content is as wide as the image in it, 100px. It was 120px wide. A percentage padding counts for
    /// nothing in that, and the image has it inside its 100px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("float:left", "")]
    [InlineData("float:left", "display:block")]
    [InlineData("display:inline-block", "")]
    [InlineData("display:inline-block", "display:block")]
    [InlineData("position:absolute", "")]
    [InlineData("width:fit-content", "")]
    [InlineData("display:inline-flex", "")]
    public void A_Box_As_Wide_As_Its_Content_Is_As_Wide_As_The_Image(string container, string style)
    {
        foreach (string padding in (string[])["padding:10px", "padding:5%", "padding:5%;max-width:100px"])
        {
            var page = new LayoutTestPage("400px");
            var box = Styled(page.Block, container);
            var image = Image(box, $"box-sizing:border-box;{padding};width:100px;{style}");

            // The second layout starts from the widths of the first.
            for (int layout = 1; layout <= 2; layout++)
            {
                Lay(page);
                Assert.Equal((padding, 100, 100), (padding, Math.Round(box.Size.Width, 1), Math.Round(Rectangle(image).Width, 1)));
            }
        }
    }

    /// <summary>
    /// The image is drawn as large as it is laid out, also where it is measured after that, as what is in a grid is. The item
    /// around it is as wide as the grid, or as the image, and the padding is 5% of that on each side, 20px or 5px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:grid", "100x80", 60)]
    [InlineData("display:grid;justify-items:center", "100x70", 90)]
    public void Measuring_An_Image_Leaves_It_As_It_Is_Laid_Out(string grid, string size, double width)
    {
        var page = new LayoutTestPage("400px");
        var image = Image(Styled(Styled(page.Block, grid), ""), "box-sizing:border-box;padding:5%;width:100px");

        for (int layout = 1; layout <= 2; layout++)
        {
            Lay(page);
            Assert.Equal((size, width), (SizeOf(image), Math.Round(image.Words[0].Width, 1)));
        }
    }

    /// <summary>What comes after a block-level image starts where its border box ends. It was 13.3px further down.</summary>
    [Fact(Timeout = 600000)]
    public void The_Next_Box_Starts_Below_The_Image()
    {
        var page = new LayoutTestPage("400px");
        Image(page.Block, Padded + "display:block;width:100px");
        var next = Styled(page.Block, "height:10px");
        Lay(page);

        Assert.Equal(73.3, next.Location.Y, 1);
    }

    /// <summary>
    /// In vertical text, which is laid out on its side, the width of an image holds the 20px of padding at its sides, and its
    /// height the 60px above and below it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void An_Image_In_Vertical_Text_Has_The_Padding_Of_Each_Side()
    {
        var page = new LayoutTestPage("400px");
        var image = Image(Styled(page.Block, "writing-mode:vertical-rl;height:200px"),
            "writing-mode:vertical-rl;box-sizing:border-box;padding:30px 10px;display:block;width:100px;height:90px");
        Lay(page);

        Assert.Equal("100x90", SizeOf(image));
    }

    /// <summary>
    /// Controls, which pass before and after: a percentage and a limit held the padding all along, an image without either has
    /// its own size inside the padding, and under <c>content-box</c> the padding is around every size.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "")]
    [InlineData("", "display:block")]
    [InlineData("", "float:left")]
    [InlineData("position:relative", "position:absolute;left:5px;top:5px")]
    [InlineData("display:flex;align-items:flex-start", "")]
    public void Control_Other_Sizes_Of_An_Image(string container, string image)
    {
        AssertSize("50x40", container, image, "");
        AssertSize("200x140", container, image, "width:50%");
        AssertSize("300x206.7", container, image, "width:calc(100% - 100px)");
        AssertSize("35x30", container, image, "max-width:35px");
        AssertSize("110x80", container, image, "min-width:110px");
        AssertSize("120x86.7", container, image, "box-sizing:content-box;width:100px");
        AssertSize("95x70", container, image, "box-sizing:content-box;height:50px");
        AssertSize("25x23.3", container, image, "box-sizing:content-box;width:5px");
        AssertSize("220x120", container, image, "box-sizing:content-box;aspect-ratio:2;width:200px");
    }

    private static void AssertSize(string expected, string container, string style, string size)
    {
        var page = new LayoutTestPage("400px");
        var image = Image(Styled(page.Block, container), $"{Padded}{size};{style}");
        Lay(page);

        Assert.Equal($"{size}: {expected}", $"{size}: {SizeOf(image)}");
    }

    /// <summary>An image of 30px by 20px in <paramref name="parent"/>, after what it holds, with the declarations of <paramref name="style"/>.</summary>
    private static CssBoxImage Image(CssBox parent, string style)
    {
        var tag = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "30x20" });
        var image = new CssBoxImage(parent, tag, BaseUrl) { Display = CssConstants.Inline };
        Style(image, style);
        return image;
    }

    /// <summary>Prepares the page as Broiler.HTML does, which puts a block-level image in an anonymous block, and lays it out.</summary>
    private static void Lay(LayoutTestPage page)
    {
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        page.Layout();
    }

    private static string SizeOf(CssBox image) => $"{Rounded(Rectangle(image).Width)}x{Rounded(Rectangle(image).Height)}";

    /// <summary>The border box of an image: its own, or where it is inline, its rectangle on the line.</summary>
    private static RectangleF Rectangle(CssBox image) =>
        image.Bounds is { Width: 0, Height: 0 } && image.Rectangles.Count > 0 ? image.Rectangles.Values.Single() : image.Bounds;
}
