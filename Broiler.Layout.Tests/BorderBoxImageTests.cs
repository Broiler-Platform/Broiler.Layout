using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Under <c>box-sizing: border-box</c>, the <c>width</c> and <c>height</c> of an image have its padding and borders in
/// them, and the image itself has what those leave (CSS Sizing 3 §3.3).
/// </summary>
/// <remarks>
/// <para>
/// A length was the size of the image itself, and the padding and borders went on top, though not with a percentage:
/// with <c>width: 100px; height: 50px; padding: 10px</c>, an image was 120px by 70px. The box of a float, of a
/// positioned image and of an item of a flex row was right all the same, but the image in it was measured too large.
/// </para>
/// <para>
/// The images here are 40 × 20 by nature, with 16px of padding and borders across and 14px down, unless a test says
/// otherwise. Each page is laid out twice, to the same sizes. They are Chromium 159's.
/// </para>
/// </remarks>
public sealed class BorderBoxImageTests
{
    private const string Edges = "box-sizing:border-box;padding:1px 2px 3px 4px;border:5px solid;";

    /// <summary>The style of what an image is in, and one of its own, by which it is laid out one way or another.</summary>
    public static TheoryData<string, string> Places => new()
    {
        { "", "" },
        { "", "display:block" },
        { "", "display:block;margin:0 auto" },
        { "", "display:inline-block" },
        { "", "float:left" },
        { "position:relative", "position:absolute" },
        { "display:inline-block", "" },
        { "float:left", "" },
        { "display:flex", "" },
        { "display:flex;align-items:flex-start", "" },
        { "display:flex;flex-direction:column;align-items:flex-start", "" },
        { "display:grid", "" },
        { "display:grid;justify-items:start;align-items:start", "" },
    };

    /// <summary>
    /// The box is as large as the lengths say. Where one is not given, it comes of the other by the ratio of the image
    /// itself, and not of its box.
    /// </summary>
    [Theory]
    [MemberData(nameof(Places))]
    public void A_Length_Has_The_Padding_And_Borders_In_It(string container, string image)
    {
        AssertSizes("100x50, image 84x36", container, $"{Edges}{image};width:100px;height:50px");
        AssertSizes("100x56, image 84x42", container, $"{Edges}{image};width:100px");
        AssertSizes("88x50, image 72x36", container, $"{Edges}{image};height:50px");
    }

    /// <summary>With 10px of padding on each side, a square image was 120px by 70px, and 120px by 120px.</summary>
    [Theory]
    [InlineData("width:100px;height:50px", "100x50, image 80x30")]
    [InlineData("width:100px", "100x100, image 80x80")]
    public void A_Square_Image_Has_Its_Padding_In_Its_Width(string size, string expected) =>
        AssertSizes(expected, "", $"box-sizing:border-box;padding:10px;{size}", natural: "30x30");

    /// <summary>
    /// It does in any unit, beside a percentage, here of 500px across and 200px down, and within limits. A length with
    /// no more in it than the padding and borders, or less, leaves the image nothing.
    /// </summary>
    [Theory]
    [InlineData("width:10em;height:5em", "160x80, image 144x66")]
    [InlineData("width:calc(50px + 2em)", "82x47, image 66x33")]
    [InlineData("width:100px;height:25%", "100x50, image 84x36")]
    [InlineData("width:20%;height:50px", "100x50, image 84x36")]
    [InlineData("width:100px;max-height:40px", "100x40, image 84x26")]
    [InlineData("height:100px;max-width:60px", "60x100, image 44x86")]
    [InlineData("height:50px;min-width:100px", "100x50, image 84x36")]
    [InlineData("width:16px;height:14px", "16x14, image 0x0")]
    [InlineData("width:5px;height:5px", "16x14, image 0x0")]
    public void So_It_Has_In_Any_Unit_And_With_Limits(string size, string expected) =>
        AssertSizes(expected, "height:200px", $"display:block;{Edges}{size}");

    /// <summary>
    /// A length that leaves the image nothing can be raised by a minimum, which gives the other side by the ratio then, as
    /// for any other length. That side had only the padding and borders.
    /// </summary>
    [Theory]
    [MemberData(nameof(Places))]
    public void A_Minimum_Gives_An_Image_With_Nothing_Left_Both_Of_Its_Sides(string container, string image)
    {
        AssertSizes("100x56, image 84x42", container, $"{Edges}{image};width:10px;min-width:100px");
        AssertSizes("88x50, image 72x36", container, $"{Edges}{image};height:10px;min-height:50px");
    }

    /// <summary>The same goes for a length of nothing under <c>content-box</c>, which left it 20px high.</summary>
    [Theory]
    [InlineData("width:0;min-width:80px", "100x60, image 80x40")]
    [InlineData("height:0;min-height:40px", "100x60, image 80x40")]
    public void So_It_Does_Without_Border_Box(string size, string expected) =>
        AssertSizes(expected, "", $"display:block;padding:10px;{size}");

    /// <summary>
    /// A ratio that the image declares is one of its box, with the padding and borders in it, too (CSS Sizing 4 §4), but one
    /// with <c>auto</c> is one of the image itself, as its natural one is. Every one was: with a ratio of 2, an image 100px
    /// wide was 56px high.
    /// </summary>
    [Theory]
    [MemberData(nameof(Places))]
    public void A_Declared_Ratio_Is_One_Of_The_Box(string container, string image)
    {
        AssertSizes("100x50, image 84x36", container, $"{Edges}{image};aspect-ratio:2;width:100px");
        AssertSizes("100x50, image 84x36", container, $"{Edges}{image};aspect-ratio:2;height:50px");
        AssertSizes("60x30, image 44x16", container, $"{Edges}{image};aspect-ratio:2;width:100px;max-width:60px");
        AssertSizes("80x40, image 64x26", container, $"{Edges}{image};aspect-ratio:2;height:10px;min-height:40px");
        AssertSizes("100x56, image 84x42", container, $"{Edges}{image};aspect-ratio:auto 2;width:100px");
    }

    /// <summary>So is that of a canvas, which is sized in a place of its own. The last is a control, with <c>content-box</c>.</summary>
    [Theory]
    [InlineData("width:100px", "100x50")]
    [InlineData("height:50px", "100x50")]
    [InlineData("width:10px;min-width:100px", "100x50")]
    [InlineData("width:100px;box-sizing:content-box", "116x64")]
    public void The_Declared_Ratio_Of_A_Canvas_Is_One_Of_Its_Box(string size, string expected)
    {
        foreach (string place in (string[])["display:inline-block", "display:block", "float:left", "position:absolute"])
        {
            var page = new LayoutTestPage("500px");
            var canvas = Tagged(page.Block, "canvas", $"{Edges}aspect-ratio:2;{place};{size}");
            canvas.IntrinsicReplacedSize = new SizeF(40, 30);
            page.Layout();

            Assert.Equal($"{place}: {expected}", $"{place}: {SizeOf(canvas.Bounds)}");
        }
    }

    /// <summary>
    /// A box as wide as its content is as wide as the image in it. The image was measured with a percentage padding as it
    /// was at the time, and the box without it, as CSS Sizing 3 §5.2.1 has it: a float around an image 100px wide with
    /// 5% of padding on each side was 50px wide in 500px.
    /// </summary>
    [Theory]
    [InlineData("float:left")]
    [InlineData("position:absolute")]
    [InlineData("width:fit-content")]
    [InlineData("display:inline-block")]
    [InlineData("display:inline-flex")]
    public void A_Percentage_Padding_Is_In_The_Width_A_Box_Around_The_Image_Has(string container)
    {
        foreach (string style in (string[])["padding:5%", "padding:5%;max-width:100px", "padding:0 5% 0 0;display:block"])
        {
            var page = new LayoutTestPage("500px");
            var box = Styled(page.Block, container);
            var image = Image(box, $"box-sizing:border-box;width:100px;{style}");

            // The second layout starts from the widths of the first.
            for (int layout = 1; layout <= 2; layout++)
            {
                Lay(page);
                Assert.Equal((style, 100, 100), (style, Math.Round(box.Size.Width, 1), Math.Round(BoxOf(image).Width, 1)));
            }
        }
    }

    /// <summary>
    /// The image is drawn as large as it is laid out, also where it is measured after that, as what is in a grid is. The item
    /// around it is as wide as the grid, or as the image, and the padding is 5% of that on each side, 25px or 5px.
    /// </summary>
    [Theory]
    [InlineData("display:grid", "100x75, image 50x25")]
    [InlineData("display:grid;justify-items:center", "100x55, image 90x45")]
    public void Measuring_An_Image_Leaves_It_As_It_Is_Laid_Out(string grid, string expected)
    {
        var page = new LayoutTestPage("500px");
        var image = Image(Styled(Styled(page.Block, grid), ""), "box-sizing:border-box;padding:5%;width:100px");

        for (int layout = 1; layout <= 2; layout++)
        {
            Lay(page);
            var word = image.Words[0];
            Assert.Equal(expected, $"{SizeOf(BoxOf(image))}, "
                + $"image {Rounded(word.Width)}x{Rounded(word.Height - image.ActualPaddingTop - image.ActualPaddingBottom)}");
        }
    }

    /// <summary>
    /// A flex row states the width it gives an item as the item's own, which has the padding and borders in it, too. An
    /// image without sizes was measured 56px by 34px in a box of that size.
    /// </summary>
    [Theory]
    [InlineData("display:flex")]
    [InlineData("display:flex;align-items:flex-start")]
    public void An_Image_Keeps_Its_Natural_Size_In_A_Flex_Row(string row) =>
        AssertSizes("56x34, image 40x20", row, Edges);

    /// <summary>
    /// The next box starts where the image ends, beside it on a line and below it as a block. It was 16px further right,
    /// or 14px further down.
    /// </summary>
    [Fact]
    public void The_Next_Box_Starts_Where_The_Image_Ends()
    {
        var page = new LayoutTestPage("500px");
        var line = Box(page.Block);
        Image(line, Edges + "width:100px;height:50px");
        var beside = Image(line, Edges + "width:100px;height:50px");
        var blocks = Box(page.Block);
        Image(blocks, "display:block;" + Edges + "width:100px;height:50px");
        var below = Styled(blocks, "height:10px");
        Lay(page);

        Assert.Equal(100, BoxOf(beside).X, 1);
        Assert.Equal(50, below.Location.Y - blocks.Location.Y, 1);
    }

    /// <summary>In vertical text, which is laid out on its side, each length has the padding and borders of its own axis.</summary>
    [Fact]
    public void An_Image_In_Vertical_Text_Has_Those_Of_Each_Axis()
    {
        var page = new LayoutTestPage("500px");
        var image = Image(MarkupBoxes.Add(page.Block, "<div style='writing-mode:vertical-rl;height:300px'></div>"),
            Edges + "writing-mode:vertical-rl;width:100px;height:50px");
        Lay(page);

        Assert.Equal("100x50", SizeOf(BoxOf(image)));
    }

    /// <summary>Lays out an image in a block, and asserts the size of its box and that of the image in it.</summary>
    private static void AssertSizes(string expected, string container, string style, string natural = "40x20")
    {
        var page = new LayoutTestPage("500px", scalesFont: true);
        var image = Image(Styled(page.Block, container), style, natural);

        for (int layout = 1; layout <= 2; layout++)
        {
            Lay(page);

            var word = image.Words[0];
            double edges = image.ActualPaddingTop + image.ActualPaddingBottom
                + image.ActualBorderTopWidth + image.ActualBorderBottomWidth;
            Assert.Equal($"{style}: {expected}",
                $"{style}: {SizeOf(BoxOf(image))}, image {Rounded(word.Width)}x{Rounded(word.Height - edges)}");
        }
    }

    /// <summary>An image of the <paramref name="natural"/> size in <paramref name="parent"/>, after what it holds.</summary>
    private static CssBoxImage Image(CssBox parent, string style, string natural = "40x20")
    {
        var tag = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = natural });
        var image = new CssBoxImage(parent, tag, new Uri("file:///border-box-image.html")) { Display = CssConstants.Inline };
        Style(image, style);
        return image;
    }

    /// <summary>Prepares the page as the renderer does, and lays it out.</summary>
    private static void Lay(LayoutTestPage page)
    {
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        page.Layout();
    }

    /// <summary>The border box a script reads: that of the box, or where it is inline, its rectangle on the line.</summary>
    internal static RectangleF BoxOf(CssBox box) =>
        box.Bounds is { Width: 0, Height: 0 } && box.Rectangles.Count > 0 ? box.Rectangles.Values.Single() : box.Bounds;

    private static string SizeOf(RectangleF box) => $"{Rounded(box.Width)}x{Rounded(box.Height)}";
}
