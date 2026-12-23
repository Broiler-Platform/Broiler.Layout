using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A percentage in the <c>min-width</c> of an image or a canvas does not widen a box around it that is as wide as its
/// content: it is one of the very width that is being measured, and taken of nothing there (CSS Sizing 3 §5.2.1). The
/// image has it of the width that the box comes to.
/// </summary>
/// <remarks>
/// <para>
/// A float, a positioned box and one with <c>width: fit-content</c> take the width they have room for before they measure
/// their content, and the percentage was taken of that. A float around an image with <c>min-width: 100%</c> was 400px wide
/// here, and the image 400 × 200, where browsers make them 100px and 100 × 50.
/// </para>
/// <para>
/// The image and the canvas are 100 × 50 by nature, in a block 400px wide. Each page is laid out twice, to the same sizes:
/// that of the image, and the width of the box around it. They are Chromium 159's.
/// </para>
/// </remarks>
public sealed class ImagePercentageMinimumTests
{
    private static readonly Uri BaseUrl = new("file:///image-percentage-minimum.html");

    private const string Centred = "display:block;margin:0 auto;";

    private static readonly string[] BoxesAsWideAsTheirContent =
        ["float:left", "float:right", "position:absolute", "width:fit-content", "width:max-content", "width:min-content"];

    /// <summary>The box is as wide as the image is without the minimum, whatever gives the image its size.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-width:82%", "100x50 in 100")]
    [InlineData("min-width:100%", "100x50 in 100")]
    [InlineData("min-width:120%", "120x60 in 100")]
    [InlineData("min-inline-size:82%", "100x50 in 100")]
    [InlineData("width:30px;min-width:50%", "30x15 in 30")]
    [InlineData("height:20px;min-width:50%", "40x20 in 40")]
    [InlineData("min-width:50%;padding:10px", "120x70 in 120")]
    [InlineData("min-width:50%;padding:10px;box-sizing:border-box", "120x70 in 120")]
    public void It_Does_Not_Widen_The_Box_Around_The_Image(string image, string expected) =>
        AssertInEach(BoxesAsWideAsTheirContent, image, expected);

    /// <summary>
    /// What else is in a function counts there: 130px of <c>calc(50% + 130px)</c> make the box as wide, and the image half of
    /// that and 130px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-width:calc(50% + 40px)", "100x50 in 100")]
    [InlineData("min-width:calc(50% + 130px)", "195x97.5 in 130")]
    [InlineData("min-width:calc(100% - 40px)", "100x50 in 100")]
    [InlineData("min-width:max(40%, 150px)", "150x75 in 150")]
    public void A_Function_Counts_Without_Its_Percentage(string image, string expected) =>
        AssertInEach(BoxesAsWideAsTheirContent, image, expected);

    /// <summary>The lengths have the zoom of the image, once.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("zoom:2;min-width:82%", "200x100 in 200")]
    [InlineData("zoom:2;min-width:calc(50% + 130px)", "390x195 in 260")]
    [InlineData("zoom:2;min-width:max(40%, 150px)", "300x150 in 300")]
    public void The_Lengths_Are_Zoomed(string image, string expected)
    {
        NativeZoom.Enabled = true;

        try
        {
            AssertInEach(["float:left"], image, expected);
        }
        finally
        {
            NativeZoom.Enabled = false;
        }
    }

    /// <summary>
    /// A maximum holds the image, and the box with it, where the percentage does not come to more. It did as long as it won
    /// over any minimum of an image. Once a larger minimum won, that was the one of the wrong width: the float with
    /// <c>min-width: 100%; max-width: 60px</c> was 400px wide, and the image 400 × 200.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-width:50%;max-width:60px", "60x30 in 60")]
    [InlineData("min-width:100%;max-width:60px", "60x30 in 60")]
    public void A_Maximum_Holds_The_Image_And_The_Box(string image, string expected) =>
        AssertInEach(BoxesAsWideAsTheirContent, image, expected);

    /// <summary>
    /// The limits of an image that is centred as a block, with a width that goes by its content, are those of the anonymous
    /// block that Broiler.HTML puts around it. The percentage counts for nothing there, too.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:fit-content;min-width:100%", "100x50 in 100")]
    [InlineData("width:max-content;min-width:50%", "100x50 in 100")]
    [InlineData("width:fit-content;min-width:100%;max-width:100%", "100x50 in 100")]
    public void Nor_Does_That_Of_A_Centred_Image(string image, string expected) =>
        AssertInEach(["float:left", "position:absolute", "width:fit-content"], Centred + image, expected, canvasesToo: false);

    /// <summary>
    /// Control, which passes before and after: with a percentage for its maximum as well, such an image still gives way to a
    /// box that has less room than it is wide (<see cref="CssBox.GivesWayToItsContainer"/>), here 80px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:fit-content;min-width:50%;max-width:100%")]
    [InlineData("width:max-content;min-width:100%;max-width:100%")]
    public void Control_A_Centred_Image_Still_Gives_Way(string image) =>
        AssertInEach(["float:left", "width:fit-content", "display:flex > "], Centred + image, "80x40 in 80", canvasesToo: false, room: "80px");

    /// <summary>
    /// Controls, which pass before and after: a box with a width of its own has the percentage of that, and one without any
    /// width while its content is measured took it of nothing already.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "min-width:50%", "200x100 in 400")]
    [InlineData("float:left;width:300px", "min-width:50%", "150x75 in 300")]
    [InlineData("float:left;width:300px", "min-width:calc(50% + 30px)", "180x90 in 300")]
    [InlineData("display:inline-block", "min-width:82%", "100x50 in 100")]
    [InlineData("float:left", "min-width:120px", "120x60 in 120")]
    public void Control_Other_Widths_Are_As_They_Were(string box, string image, string expected) =>
        AssertInEach([box], image, expected);

    /// <summary>
    /// Asserts the size of an image, and of a canvas, in each of <paramref name="boxes"/>, and how wide that is. A box can be
    /// in another one, as <c>outer &gt; inner</c>. The page is prepared as the renderer does it.
    /// </summary>
    private static void AssertInEach(string[] boxes, string image, string expected, bool canvasesToo = true, string room = "400px")
    {
        foreach (string box in boxes)
        {
            foreach (bool isCanvas in canvasesToo ? (bool[])[false, true] : [false])
            {
                var page = new LayoutTestPage(room);
                var parent = box.Split(" > ").Aggregate(page.Block, Styled);
                var replaced = Add(parent, image, isCanvas);
                string name = $"{(isCanvas ? "canvas" : "img")} in {box}: ";
                FlexGridItemBlockification.Generate(page.Root);
                BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);

                for (int pass = 0; pass < 2; pass++)
                {
                    page.Layout();
                    Assert.Equal(name + expected, $"{name}{SizeOf(replaced)} in {Rounded(parent.Size.Width)}");
                }
            }
        }
    }

    /// <summary>An image, or a canvas, as Broiler.HTML makes its box, with the declarations of <paramref name="style"/>.</summary>
    private static CssBox Add(CssBox parent, string style, bool isCanvas)
    {
        CssBox box = isCanvas
            ? new CssBox(parent, new HtmlTag("canvas", false, null), BaseUrl)
            {
                Display = CssConstants.InlineBlock,
                IntrinsicReplacedSize = new SizeF(100, 50),
            }
            : new CssBoxImage(parent, new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "100x50" }), BaseUrl)
            {
                Display = CssConstants.Inline,
            };

        Style(box, style);
        return box;
    }

    /// <summary>The size a script reads: that of the box, or where it is inline, that of its rectangle on the line.</summary>
    private static string SizeOf(CssBox box)
    {
        var bounds = box.Bounds is { Width: 0, Height: 0 } && box.Rectangles.Count > 0 ? box.Rectangles.Values.Single() : box.Bounds;

        return $"{Rounded(bounds.Width)}x{Rounded(bounds.Height)}";
    }
}
