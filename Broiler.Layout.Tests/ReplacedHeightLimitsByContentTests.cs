using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A <c>min-height</c> or a <c>max-height</c> of <c>max-content</c>, <c>min-content</c> or <c>fit-content</c> holds an image or
/// a <c>&lt;canvas&gt;</c> to the height it has where its <c>height</c> is <c>auto</c>: the one that its ratio makes of its
/// width (CSS Sizing 3 §5.1).
/// </summary>
/// <remarks>
/// <para>
/// Before these tests, such a limit held nothing: with <c>height: 100px; max-height: max-content</c>, an image of 40px by 20px
/// was 200px by 100px.
/// </para>
/// <para>
/// All sizes are those of Chromium 159, of an image and a canvas of 40px by 20px alike, in a block 400px wide. Each test writes
/// <c>max-content</c>, and is run with the other two in its place as well.
/// </para>
/// </remarks>
public sealed class ReplacedHeightLimitsByContentTests
{
    private const string Column = "display:flex;flex-direction:column;";
    private const string Grid = "display:grid;grid-template-columns:200px;grid-template-rows:120px";
    private const string Edges = ";padding:10px;border:2px solid";

    private static readonly string[] Keywords = ["max-content", "min-content", "fit-content"];
    private static readonly Uri PageUrl = new("file:///height-limits.html");

    /// <summary>
    /// The width is the one that the box is given, or its natural width, held to the limits of the width. The padding and the
    /// borders go on top, whichever box <c>box-sizing</c> names, but are in the box that a declared ratio is one of. The minimum
    /// wins over the maximum.
    /// </summary>
    [Theory]
    [InlineData("height:100px;max-height:max-content", "40x20")]
    [InlineData("height:5px;min-height:max-content", "40x20")]
    [InlineData("width:100px;height:100px;max-height:max-content", "100x50")]
    [InlineData("width:20px;height:5px;min-height:max-content", "20x10")]
    [InlineData("width:50%;height:300px;max-height:max-content", "200x100")]
    [InlineData("max-width:20px;height:100px;max-height:max-content", "20x10")]
    [InlineData("min-width:100px;height:300px;max-height:max-content", "100x50")]
    [InlineData("min-height:max-content;max-height:8px", "40x20")]
    [InlineData("height:5px;min-height:max-content;max-height:8px", "40x20")]
    [InlineData("height:300px;max-height:max-content;min-height:60px", "120x60")]
    [InlineData("height:300px;max-height:max-content;aspect-ratio:1", "40x40")]
    [InlineData("height:300px;max-height:max-content" + Edges, "64x44")]
    [InlineData("height:300px;max-height:max-content;box-sizing:border-box" + Edges, "64x44")]
    [InlineData("height:5px;min-height:max-content;box-sizing:border-box" + Edges, "64x44")]
    [InlineData("width:100px;height:300px;max-height:max-content;box-sizing:border-box" + Edges, "100x62")]
    [InlineData("width:100px;height:300px;max-height:max-content;box-sizing:border-box;aspect-ratio:1" + Edges, "100x100")]
    [InlineData("width:100px;height:300px;max-height:max-content;box-sizing:border-box;aspect-ratio:2" + Edges, "100x50")]
    [InlineData("min-height:max-content;aspect-ratio:1", "40x40")]
    [InlineData("min-height:max-content;max-height:8px;aspect-ratio:1", "40x40")]
    public void It_Is_The_Height_That_The_Ratio_Makes_Of_The_Width(string style, string size) => AssertSizes(size, style);

    /// <summary>
    /// Where a limit of the width goes by the content as well, that takes the height as held to the natural one, and the height is
    /// held by the width that comes of it.
    /// </summary>
    [Theory]
    [InlineData("width:300px;height:300px;max-width:max-content;max-height:max-content", "40x20")]
    [InlineData("width:80px;height:10px;max-width:max-content;min-height:max-content", "40x20")]
    [InlineData("width:10px;height:10px;min-width:max-content;max-height:max-content", "20x10")]
    [InlineData("width:5px;height:5px;min-width:max-content;min-height:max-content", "40x20")]
    [InlineData("width:10px;height:300px;min-width:max-content;min-height:max-content;max-height:15px", "40x20")]
    [InlineData("height:300px;min-width:max-content;max-width:15px;max-height:max-content", "40x20")]
    public void Both_Sizes_Can_Be_Held_By_The_Content(string style, string size) => AssertSizes(size, style);

    /// <summary>Controls, which pass before and after: the box is within the limit already.</summary>
    [Theory]
    [InlineData("height:10px;max-height:max-content", "20x10")]
    [InlineData("max-height:max-content", "40x20")]
    [InlineData("height:100px;min-height:max-content", "200x100")]
    [InlineData("max-height:max-content;min-height:60px", "120x60")]
    public void Control_A_Limit_That_Leaves_The_Height_As_It_Is(string style, string size) => AssertSizes(size, style);

    /// <summary>
    /// An item of a flex row or column, or of a grid, is held to it, too, also where its container stretches it, by the width that
    /// it has been flexed to.
    /// </summary>
    [Theory]
    [InlineData("display:flex;height:120px", "max-height:max-content", "40x20")]
    [InlineData("display:flex;height:120px", "height:100px;max-height:max-content", "40x20")]
    [InlineData("display:flex;height:120px", "height:5px;min-height:max-content", "40x20")]
    [InlineData("display:flex;height:120px", "min-height:max-content;max-height:8px", "40x20")]
    [InlineData("display:flex;height:120px", "max-height:max-content;min-height:60px", "120x60")]
    [InlineData("display:flex;height:120px", "width:100px;max-height:max-content", "100x50")]
    [InlineData("display:flex;height:120px", "flex:0 0 100px;max-height:max-content", "100x50")]
    [InlineData("display:flex;height:120px", "flex:0 0 100px;height:5px;min-height:max-content", "100x50")]
    [InlineData("display:flex;height:120px;align-items:flex-start", "height:100px;max-height:max-content", "40x20")]
    [InlineData("display:flex", "height:100px;max-height:max-content", "40x20")]
    [InlineData("display:flex", "min-height:max-content;max-height:8px", "40x20")]
    [InlineData(Column + "height:120px;align-items:flex-start", "height:100px;max-height:max-content", "40x20")]
    [InlineData(Column + "height:120px;align-items:flex-start", "height:5px;min-height:max-content", "40x20")]
    [InlineData(Column + "height:120px;align-items:flex-start", "width:100px;height:100px;max-height:max-content", "100x50")]
    [InlineData(Column + "height:120px", "height:5px;min-height:max-content", "400x200")]
    [InlineData(Column, "width:100px;height:300px;max-height:max-content", "100x50")]
    [InlineData(Grid, "height:100px;max-height:max-content", "40x20")]
    [InlineData(Grid, "height:5px;min-height:max-content", "40x20")]
    [InlineData(Grid, "min-height:max-content;max-height:8px", "40x20")]
    [InlineData(Grid, "width:50%;height:100px;max-height:max-content", "100x50")]
    public void An_Item_Is_Held_To_It(string container, string style, string size) => AssertSize(size, container, "", style);

    /// <summary>
    /// In a row too narrow for it, an item shrinks to its natural width at the most, and is held to what its ratio makes of the
    /// width that it comes to.
    /// </summary>
    [Theory]
    [InlineData("80px", "width:100px;height:300px;max-height:max-content", "80x40")]
    [InlineData("50px", "width:100px;height:300px;max-height:max-content", "50x25")]
    [InlineData("30px", "width:100px;height:300px;max-height:max-content", "40x20")]
    [InlineData("50px", "width:100px;height:5px;min-height:max-content", "50x25")]
    [InlineData("50px", "width:100px;max-height:max-content", "50x25")]
    [InlineData("50px", "width:20px;height:5px;min-height:max-content", "20x10")]
    public void In_A_Narrow_Row(string width, string style, string size) =>
        AssertSize(size, "display:flex;height:120px;width:" + width, "", style);

    /// <summary>
    /// A limit of the width that goes by the content is the width that the ratio makes of the height in a row, which can be the
    /// one that the row stretches the item to. It was the natural width: in a row 120px tall, the image was 40px by 120px.
    /// </summary>
    [Theory]
    [InlineData("height:120px", "max-width:max-content", "240x120")]
    [InlineData("height:120px", "width:5px;min-width:max-content", "240x120")]
    [InlineData("height:120px", "width:300px;max-width:max-content", "240x120")]
    [InlineData("height:120px", "max-width:max-content;min-height:max-content", "240x120")]
    [InlineData("height:120px", "padding:5px;max-width:max-content", "230x120")]
    [InlineData("height:120px", "aspect-ratio:1;max-width:max-content", "120x120")]
    [InlineData("height:40px", "height:fit-content;min-height:40%;width:5px;min-width:max-content", "40x20")]
    [InlineData("height:40px", "height:fit-content;min-height:40%;width:300px;max-width:max-content", "40x20")]
    public void The_Height_In_A_Row_Gives_The_Width_By_The_Content(string row, string style, string size) =>
        AssertSize(size, "display:flex;" + row, "", style);

    /// <summary>
    /// That height is the one that the limits of the row leave it, also for an item without any. It was the <c>height</c> alone: in
    /// a row of 40px held to 20px, the image was 80px by 20px.
    /// </summary>
    [Theory]
    [InlineData("height:40px;max-height:20px", "", "40x20")]
    [InlineData("height:10px;min-height:20px", "", "40x20")]
    [InlineData("height:40px;max-height:20px", "max-width:max-content", "40x20")]
    [InlineData("height:10px;min-height:20px", "width:300px;max-width:max-content", "40x20")]
    [InlineData("height:40px;max-height:20px", "width:5px;min-width:max-content", "40x20")]
    [InlineData("height:60px;max-height:50px;padding:5px;box-sizing:border-box", "", "80x40")]
    public void The_Row_Is_As_Tall_As_Its_Limits_Leave_It(string row, string style, string size) =>
        AssertSize(size, "display:flex;" + row, "", style);

    /// <summary>Controls, which pass before and after: a row that does not stretch the item, or an item with a height.</summary>
    [Theory]
    [InlineData("height:120px;align-items:flex-start", "width:300px;max-width:max-content", "40x20")]
    [InlineData("height:120px;align-items:flex-start", "width:5px;min-width:max-content", "40x20")]
    [InlineData("height:120px", "height:40px;width:300px;max-width:max-content", "80x40")]
    public void Control_Another_Height_In_A_Row(string row, string style, string size) =>
        AssertSize(size, "display:flex;" + row, "", style);

    /// <summary>A box as wide as its content is as wide as the image, and as tall.</summary>
    [Theory]
    [InlineData("height:100px;max-height:max-content")]
    [InlineData("height:5px;min-height:max-content")]
    public void The_Box_Around_It_Is_As_Large(string style)
    {
        foreach (string keyword in Keywords)
        {
            foreach (bool isImage in (bool[])[true, false])
            {
                var page = new LayoutTestPage("400px");
                var around = Styled(page.Block, "float:left");
                Add(around, isImage, "display:block;" + style.Replace("max-content", keyword));
                Lay(page);

                Assert.Equal((keyword, isImage, "40x20"), (keyword, isImage, SizeOf(around.Size)));
            }
        }
    }

    /// <summary>
    /// An image whose size is contained has the size that <c>contain-intrinsic-size</c> gives it, and no ratio. The limits of its
    /// width go by that, too, which held nothing either.
    /// </summary>
    [Theory]
    [InlineData("height:100px;max-height:max-content", "30x15")]
    [InlineData("height:5px;min-height:max-content", "30x15")]
    [InlineData("width:100px;height:100px;max-height:max-content", "100x15")]
    [InlineData("width:100px;max-width:max-content", "30x15")]
    [InlineData("width:5px;min-width:max-content", "30x15")]
    [InlineData("width:100px;height:100px;max-width:max-content", "30x100")]
    public void A_Contained_Image_Is_Held_To_Its_Contained_Size(string style, string size)
    {
        foreach (string place in (string[])["", "display:block;", "float:left;"])
        {
            foreach (string keyword in Keywords)
            {
                var page = new LayoutTestPage("400px");
                var image = Add(page.Block, isImage: true, $"{place}contain:size;contain-intrinsic-width:30px;"
                    + "contain-intrinsic-height:15px;" + style.Replace("max-content", keyword));
                Lay(page);

                Assert.Equal((place, keyword, size), (place, keyword, SizeOf(ScriptSize(image))));
            }
        }
    }

    /// <summary>
    /// A control: a canvas whose size is contained keeps the ratio of its attributes, but has no size of its own that could make it
    /// taller. It is as wide as its height makes it.
    /// </summary>
    [Fact]
    public void Control_A_Contained_Canvas()
    {
        var page = new LayoutTestPage("400px");
        var canvas = new CssBox(page.Block,
            new HtmlTag("canvas", false, new Dictionary<string, string> { ["width"] = "40", ["height"] = "20" }), PageUrl)
        {
            IntrinsicReplacedSize = new SizeF(40, 20),
        };
        Style(canvas, "display:block;float:left;contain:size;height:5px;min-height:max-content");
        page.Layout();

        Assert.Equal("10x5", SizeOf(canvas.Size));
    }

    /// <summary>The natural size is zoomed, and so is the height that it gives.</summary>
    [Fact]
    public void It_Is_Zoomed()
    {
        NativeZoom.Enabled = true;
        try
        {
            AssertSizes("80x40", "zoom:2;height:100px;max-height:max-content");
            AssertSizes("80x40", "zoom:2;height:5px;min-height:max-content");
        }
        finally
        {
            NativeZoom.Enabled = false;
        }
    }

    /// <summary>
    /// A control: in vertical text, it is left as it was. A box is laid out on its side there, and the size of a canvas is not
    /// turned with it, so its width would not give its height.
    /// </summary>
    [Fact]
    public void Control_In_Vertical_Text()
    {
        var page = new LayoutTestPage("400px");
        var canvas = Add(Styled(page.Block, "writing-mode:vertical-rl;height:200px"), isImage: false,
            "writing-mode:vertical-rl;width:200px;height:100px;max-height:max-content");
        page.Layout();

        Assert.Equal("200x100", SizeOf(canvas.Size));
    }

    /// <summary>Asserts it on a line, as a block, centred, floated and positioned.</summary>
    private static void AssertSizes(string size, string style)
    {
        foreach (string place in (string[])["", "display:block;", "display:block;margin:0 auto;", "float:left;", "position:absolute;"])
            AssertSize(size, "position:relative", place, style);
    }

    private static void AssertSize(string size, string container, string place, string style)
    {
        foreach (string keyword in Keywords)
        {
            foreach (bool isImage in (bool[])[true, false])
            {
                var page = new LayoutTestPage("400px");
                string what = $"{(isImage ? "image" : "canvas")} in [{container}] with [{place}{style.Replace("max-content", keyword)}]: ";
                var box = Add(Styled(page.Block, container), isImage, place + style.Replace("max-content", keyword));
                Lay(page);
                Assert.Equal(what + size, what + SizeOf(ScriptSize(box)));

                page.Layout();
                Assert.Equal("again, " + what + size, "again, " + what + SizeOf(ScriptSize(box)));
                page.AssertNothingWaits();
            }
        }
    }

    /// <summary>An image, or a canvas, which its host lays out on a line as an inline-block, of 40px by 20px.</summary>
    private static CssBox Add(CssBox parent, bool isImage, string style)
    {
        if (!isImage)
        {
            var canvas = Tagged(parent, "canvas", "display:inline-block;" + style);
            canvas.IntrinsicReplacedSize = new SizeF(40, 20);
            return canvas;
        }

        var image = new CssBoxImage(parent, new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "40x20" }),
            PageUrl) { Display = CssConstants.Inline };
        Style(image, style);
        return image;
    }

    /// <summary>Lays the page out as its host does, which puts a block around an image that is one.</summary>
    private static void Lay(LayoutTestPage page)
    {
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        page.Layout();
    }

    /// <summary>The size that scripts read. An image on a line has it there.</summary>
    private static SizeF ScriptSize(CssBox box) =>
        box.Rectangles.Count > 0 && box.Bounds is { Width: 0, Height: 0 } ? box.Rectangles.Values.Single().Size : box.Bounds.Size;

    private static string SizeOf(SizeF size) => $"{Rounded(size.Width)}x{Rounded(size.Height)}";
}
