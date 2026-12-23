using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.Layout.Tests;

/// <summary>
/// With native zoom, a replaced box has the <c>zoom</c> in its width, its height, its limits and its natural size, and an
/// <c>&lt;hr&gt;</c> has it in its width, once.
/// </summary>
/// <remarks>
/// <para>
/// They were resolved without it: in a block with <c>zoom: 2</c>, an image or a canvas with <c>width: 20px;
/// height: 10px</c>, or of that natural size, was 20 × 10, where browsers make it 40 × 20, and an <c>&lt;hr&gt;</c> with
/// <c>width: 50px</c> was 50px wide.
/// </para>
/// <para>
/// The block here has <c>zoom: 2; width: 200px; height: 100px</c>, so it is 400 × 200, and an image or a canvas is
/// 20 × 10 by nature, unless a test says otherwise. Each page is laid out twice, to the same sizes. They are Chromium
/// 159's.
/// </para>
/// </remarks>
public sealed class ZoomReplacedTests
{
    private const string Zoomed = "zoom:2;width:200px;height:100px;";

    private static readonly Uri BaseUrl = new("file:///zoom-replaced.html");

    private readonly LayoutTestPage _page = new("1000px", scalesFont: true);

    /// <summary>Wherever it is, an image or a canvas has the zoom in both of its sizes, stated or natural.</summary>
    [Theory]
    [MemberData(nameof(ElementsAndPlaces))]
    public void A_Replaced_Box_Is_Zoomed(string element, string size, string place)
    {
        var (container, style) = Places[place];
        var parent = Add(_page.Block, "div", Zoomed + container);

        if (place == "a cell")
            parent = Add(Add(Add(parent, "div", "display:table"), "div", "display:table-row"), "div", "display:table-cell");

        // With a size of its own, it is 30 × 30 by nature, so neither can pass for the other.
        var box = Add(parent, element, style + size, natural: size.Length > 0 ? "30x30" : "20x10");

        AssertSize(40, 20, box);
    }

    public static TheoryData<string, string, string> ElementsAndPlaces
    {
        get
        {
            var data = new TheoryData<string, string, string>();

            foreach (string element in new[] { "img", "canvas" })
            {
                foreach (string size in new[] { "width:20px;height:10px", "" })
                {
                    foreach (string place in Places.Keys)
                        data.Add(element, size, place);
                }
            }

            return data;
        }
    }

    private static readonly Dictionary<string, (string Container, string Style)> Places = new()
    {
        ["a line"] = ("", ""),
        ["a block"] = ("", "display:block;"),
        ["a float"] = ("", "float:left;"),
        ["a positioned box"] = ("position:relative", "position:absolute;left:5px;top:5px;"),
        ["a cell"] = ("", ""),
        ["a row"] = ("display:flex;align-items:flex-start", ""),
        ["a column"] = ("display:flex;flex-direction:column;align-items:flex-start", ""),
        ["a grid"] = ("display:grid;justify-items:start;align-items:start", ""),
        ["a positioned box in a grid"] = ("display:grid;position:relative", "position:absolute;left:5px;top:5px;"),
    };

    /// <summary>
    /// A length is zoomed in any unit, and each term of a calculation by itself. The natural ratio gives the other side, of a
    /// width, a height or a limit, and a percentage is one of the block as it is.
    /// </summary>
    [Theory]
    [InlineData("width:30px", 60, 30)]
    [InlineData("width:15pt", 40, 20)]
    [InlineData("width:1.5rem", 48, 24)]
    [InlineData("width:calc(1em + 4px)", 40, 20)] // (16 + 4) × 2
    [InlineData("width:2em", 64, 32)]             // by the zoomed font, and so right before
    [InlineData("height:30px", 120, 60)]
    [InlineData("height:calc(1em + 4px)", 80, 40)]
    [InlineData("max-width:15px", 30, 15)]
    [InlineData("max-width:calc(1em - 1px)", 30, 15)]
    [InlineData("min-width:40px", 80, 40)]
    [InlineData("max-height:5px", 20, 10)]
    [InlineData("min-height:20px", 80, 40)]
    [InlineData("width:50%", 200, 100)]
    [InlineData("width:calc(50% + 10px)", 220, 110)]
    [InlineData("max-width:5%", 20, 10)]
    [InlineData("height:25%", 100, 50)]
    [InlineData("max-height:5%", 20, 10)]
    [InlineData("width:stretch;margin-left:10px", 380, 190)]
    [InlineData("aspect-ratio:1;width:30px", 60, 60)]
    [InlineData("padding-left:3px;border-top-width:2px;border-top-style:solid;width:20px;height:10px", 46, 24)]
    [InlineData("box-sizing:border-box;padding-left:3px;border-top-width:2px;border-top-style:solid;width:20px;height:10px", 40, 20)]
    public void Each_Length_Of_A_Replaced_Box_Is_Zoomed(string style, double width, double height)
    {
        var block = Add(_page.Block, "div", Zoomed);
        var image = Add(block, "img", style);
        var canvas = Add(block, "canvas", style);

        AssertSize(width, height, image, canvas);
    }

    /// <summary>
    /// A replaced box has its own zoom and that of everything it is in. Its own is not in a percentage, which is one of the
    /// block as it is.
    /// </summary>
    [Theory]
    [InlineData("", "zoom:2", 40, 20)]
    [InlineData("zoom:3", "zoom:0.5", 30, 15)]
    [InlineData("zoom:200%", "zoom:1.5", 60, 30)]
    [InlineData("zoom:0.5", "zoom:4;height:15px", 60, 30)]
    [InlineData("", "zoom:2;width:50%", 100, 50)]
    [InlineData("", "zoom:2;height:50%", 100, 50)]
    public void A_Replaced_Box_Has_Each_Zoom_In_It(string block, string style, double width, double height)
    {
        var parent = Add(_page.Block, "div", "width:200px;height:100px;" + block);
        var image = Add(parent, "img", style);
        var canvas = Add(parent, "canvas", style);

        AssertSize(width, height, image, canvas);
    }

    /// <summary>
    /// Flex and grid state the size they give an item as its own and lay it out again. It has the zoom in it, and the item puts
    /// that in once more when it resolves it, so it is stated without. The limits of the item, its natural size and the height
    /// of the container have it, too: a canvas of 80 × 40 in a row 50px wide is held at its 160 zoomed pixels, unless it has
    /// <c>min-width: 0</c>.
    /// </summary>
    [Theory]
    [InlineData("display:flex;height:30px", "", "20x10", 120, 60)]
    [InlineData("display:flex;align-items:flex-start", "flex-grow:1", "20x10", 400, 200)]
    [InlineData("display:flex;align-items:flex-start", "flex-basis:30px", "20x10", 60, 30)]
    [InlineData("display:flex;align-items:flex-start;width:50px", "", "80x40", 160, 80)]
    [InlineData("display:flex;align-items:flex-start;width:50px", "min-width:0", "80x40", 100, 50)]
    [InlineData("display:flex;flex-direction:column", "", "20x10", 400, 200)]
    [InlineData("display:flex;flex-direction:column", "width:20px;height:10px;flex-grow:1", "30x30", 40, 200)]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "flex-grow:1", "20x10", 400, 200)]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "min-height:0", "80x160", 100, 200)]
    [InlineData("display:grid", "justify-self:stretch", "20x10", 400, 200)]
    [InlineData("display:grid", "justify-self:stretch;align-self:stretch", "20x10", 400, 200)]
    public void A_Canvas_Is_As_Large_As_Its_Container_Makes_It(string container, string style, string natural, double width, double height)
    {
        var canvas = Add(Add(_page.Block, "div", Zoomed + container), "canvas", style, natural);
        var specified = (canvas.Width, canvas.Height);

        AssertSize(width, height, canvas);
        Assert.Equal(specified, (canvas.Width, canvas.Height));
    }

    /// <summary>The same for an image, which a row lays out itself, and a column in the anonymous block around it.</summary>
    [Theory]
    [InlineData("display:flex;height:30px", "", "20x10", 120, 60)]
    [InlineData("display:flex;align-items:flex-start", "flex-grow:1", "20x10", 400, 200)]
    [InlineData("display:flex;align-items:flex-start;width:50px", "", "80x40", 160, 80)]
    [InlineData("display:flex;align-items:flex-start;width:50px", "min-width:0", "80x40", 100, 50)]
    [InlineData("display:flex;flex-direction:column", "", "20x10", 400, 200)]
    public void An_Image_Is_As_Large_As_Its_Container_Makes_It(string container, string style, string natural, double width, double height)
    {
        var image = Add(Add(_page.Block, "div", Zoomed + container), "img", style, natural);

        AssertSize(width, height, image);
    }

    /// <summary>A column its row stretches places replaced boxes and a rule by their zoomed sizes, in the height that gives it.</summary>
    [Theory]
    [InlineData("height:100px")]
    [InlineData("min-height:100px")]
    [InlineData("height:100px;flex-wrap:wrap")]
    [InlineData("")]
    public void A_Column_Its_Row_Stretches_Places_Them_By_Their_Zoomed_Sizes(string row)
    {
        var parent = Add(_page.Block, "div", $"zoom:2;display:flex;{row}");
        var column = Add(parent, "div", "width:100px;display:flex;flex-direction:column;align-items:flex-start;justify-content:space-between");
        CssBox[] boxes =
        [
            Add(column, "img"),
            Add(column, "img", "width:20px;height:10px", natural: "8x8"),
            Add(column, "canvas"),
            Add(column, "hr", "width:50px;height:5px"),
        ];

        if (row.Length == 0)
            Add(parent, "div", "width:10px;height:100px");

        for (int layout = 1; layout <= 2; layout++)
        {
            Lay();
            Assert.Equal([(40, 20), (40, 20), (40, 20), (100, 10)], boxes.Select(SizeOf));
            Assert.Equal([0, 63.3, 126.7, 190], boxes.Select(box => Math.Round(Rectangle(box).Y - column.Location.Y, 1)));
        }
    }

    /// <summary>
    /// The box fix-up wraps a block-level image in an anonymous block and hands that the image's width, limits and side margins.
    /// The zoom of the image is in them as in its height, whether it is its own or that of the block around it: with
    /// <c>zoom: 2</c> of its own, a centred image was as wide as its wrapper without it, 20px, and 20px tall.
    /// </summary>
    [Theory]
    [InlineData("margin-left:auto;margin-right:auto", "", "zoom:2", 80, 40)]
    [InlineData("margin-left:auto;margin-right:auto", "zoom:2", "", 180, 40)]
    [InlineData("margin-left:auto;margin-right:auto", "zoom:0.5", "zoom:4", 30, 40)]
    [InlineData("margin-left:auto", "", "zoom:2", 160, 40)]
    [InlineData("margin-left:15px;margin-right:auto", "", "zoom:2", 30, 40)]
    [InlineData("margin-left:auto;margin-right:auto;max-width:15px", "", "zoom:2", 85, 30)]
    [InlineData("margin:0 auto;padding:0 5px", "", "zoom:2", 70, 60)]
    [InlineData("margin:0 auto;padding:0 5px", "zoom:2", "", 170, 60)]
    [InlineData("margin:0 auto;padding:0 15px;box-sizing:border-box", "", "zoom:2", 70, 60)]
    public void A_Centred_Image_Has_Its_Zoom_In_Both_Of_Its_Sizes(string style, string block, string image, double x, double width)
    {
        var parent = Add(_page.Block, "div", "width:200px;" + block);
        var box = Add(parent, "img", $"display:block;width:20px;height:10px;{style};{image}", natural: "30x30");

        AssertSize(width, 20, box);
        Assert.Equal(x, Rectangle(box).X - parent.Location.X, 1);
    }

    /// <summary>A floated image is wrapped as well, and was 20 × 20 before.</summary>
    [Fact]
    public void A_Floated_Block_Image_Has_Its_Zoom_In_Both_Of_Its_Sizes()
    {
        var image = Add(Add(_page.Block, "div", "width:200px"), "img", "zoom:2;display:block;float:right;width:20px;height:10px;margin-left:auto");

        AssertSize(40, 20, image);
    }

    /// <summary>
    /// The natural size of an image from a <c>srcset</c> is that of its bitmap, over the density it is chosen for, and zoomed.
    /// </summary>
    [Theory]
    [InlineData("40x20 2x", 40, 20)]
    [InlineData("20x10 1x", 40, 20)]
    [InlineData("20x10 0.5x", 80, 40)]
    public void The_Density_Of_An_Image_Counts_Beside_The_Zoom(string sources, double width, double height)
    {
        var block = Add(_page.Block, "div", Zoomed);
        var image = new CssBoxImage(block, new HtmlTag("img", true, new Dictionary<string, string> { ["srcset"] = sources }), BaseUrl);

        AssertSize(width, height, image);
    }

    /// <summary>An image that is only a part of its bitmap is zoomed like a whole one.</summary>
    [Fact]
    public void A_Part_Of_A_Bitmap_Is_Zoomed()
    {
        var image = Add(Add(_page.Block, "div", Zoomed), "img", natural: "30x30");

        Lay();
        ((CssRectImage)image.Words[0]).ImageRectangle = new RectangleF(5, 5, 20, 10);

        AssertSize(40, 20, image);
    }

    /// <summary>
    /// The painter places an image by <c>object-fit</c>, for which it needs the natural size the box has been given, zoom and all:
    /// with <c>none</c>, the image is drawn in that size, and was drawn half as large as in browsers.
    /// </summary>
    [Theory]
    [InlineData("src", "20x10", 40, 20)]
    [InlineData("srcset", "40x20 2x", 40, 20)]
    public void The_Painter_Gets_The_Zoomed_Natural_Size(string attribute, string source, float width, float height)
    {
        var block = Add(_page.Block, "div", Zoomed);
        var image = new CssBoxImage(block, new HtmlTag("img", true, new Dictionary<string, string> { [attribute] = source }), BaseUrl);

        AssertSize(width, height, image);
        var fragment = Assert.Single(WithNativeZoom(() => Fragments(FragmentTreeBuilder.Build(_page.Root)).Where(f => f.ImageHandle != null).ToList()));
        Assert.Equal(new SizeF(width, height), fragment.ImageIntrinsicSize);
    }

    /// <summary>
    /// The size that stands in for the natural one of an image under <c>contain: size</c> is zoomed as well, and so is the one
    /// the engine makes up for an image it does not have, 20 × 22.8.
    /// </summary>
    [Theory]
    [InlineData("contain:size;contain-intrinsic-size:30px 40px", "20x10", 60, 80)]
    [InlineData("", "none", 40, 45.6)]
    [InlineData("width:0", "none", 0, 45.6)]
    public void What_Stands_In_For_A_Natural_Size_Is_Zoomed(string style, string natural, double width, double height)
    {
        var image = Add(Add(_page.Block, "div", Zoomed), "img", style, natural);

        // Not by its rectangle: nothing 0px wide has one.
        for (int layout = 1; layout <= 2; layout++)
        {
            Lay();
            Assert.Equal((width, height), (Math.Round(image.Words[0].Width, 1), Math.Round(image.Words[0].Height, 1)));
        }
    }

    /// <summary>A box as wide as its content is 40px wide around a replaced box 20px wide.</summary>
    [Theory]
    [InlineData("img", "display:inline-block")]
    [InlineData("img", "float:left")]
    [InlineData("canvas", "display:inline-block")]
    [InlineData("canvas", "float:left")]
    [InlineData("canvas", "position:absolute")]
    public void A_Box_As_Wide_As_Its_Content_Has_The_Zoom_Of_A_Replaced_Box_In_It(string element, string style)
    {
        var box = Add(_page.Block, "div", "zoom:2;" + style);
        Add(box, element);

        for (int layout = 1; layout <= 2; layout++)
        {
            Lay();
            Assert.Equal(40, box.Size.Width, 1);
        }
    }

    /// <summary>
    /// A replaced element without a natural size here is laid out as an inline-block. It was as wide as browsers make it, but
    /// not as tall.
    /// </summary>
    [Theory]
    [InlineData("svg")]
    [InlineData("video")]
    [InlineData("iframe")]
    public void Other_Replaced_Elements_Are_Zoomed(string element)
    {
        var box = Add(Add(_page.Block, "div", Zoomed), element, "width:20px;height:10px");

        AssertSize(40, 20, box);
    }

    /// <summary>
    /// The width of an <c>&lt;hr&gt;</c> is zoomed in any unit, each term of a calculation by itself, and a percentage is one of the
    /// block as it is. An item gets the width of its container.
    /// </summary>
    [Theory]
    [InlineData(Zoomed, "width:50px", 100)]
    [InlineData(Zoomed, "width:1.5rem", 48)]
    [InlineData(Zoomed, "width:calc(1em + 4px)", 40)]
    [InlineData(Zoomed, "width:50%", 200)]
    [InlineData(Zoomed, "width:calc(50% + 10px)", 220)]
    [InlineData(Zoomed, "width:stretch;margin-left:10px", 380)]
    [InlineData("", "zoom:2;width:50px", 100)]
    [InlineData(Zoomed, "width:50px;float:left", 100)]
    [InlineData(Zoomed + "position:relative", "width:50px;position:absolute;left:5px", 100)]
    [InlineData(Zoomed + "display:flex", "width:50px", 100)]
    [InlineData(Zoomed + "display:flex", "width:50px;flex-grow:1", 400)]
    [InlineData(Zoomed + "display:flex;flex-direction:column", "width:50px", 100)]
    [InlineData(Zoomed + "display:flex;flex-direction:column", "", 400)]
    [InlineData(Zoomed + "display:grid", "width:50px", 100)]
    [InlineData(Zoomed + "display:grid", "", 400)]
    [InlineData(Zoomed + "display:grid;position:relative", "width:50px;position:absolute", 100)]
    public void A_Rule_Has_Its_Width_Zoomed(string block, string style, double width)
    {
        var rule = Add(Add(_page.Block, "div", block), "hr", "height:3px;" + style);

        for (int layout = 1; layout <= 2; layout++)
        {
            Lay();
            Assert.Equal(width, Rectangle(rule).Width, 1);
        }
    }

    /// <summary>
    /// A rule without a height or a border is drawn 2px tall by the engine, of borders of its own. Those have the zoom, so the
    /// height needs it as well: the rule was 2px tall in the first layout and 4px in the second.
    /// </summary>
    [Theory]
    [InlineData("", 4)]
    [InlineData("height:3px", 6)]
    [InlineData("height:1px", 2)]
    public void A_Rule_Is_As_Tall_In_The_Second_Layout(string style, double height)
    {
        var rule = Add(Add(_page.Block, "div", "zoom:2"), "hr", style);

        for (int layout = 1; layout <= 2; layout++)
        {
            Lay();
            Assert.Equal(height, rule.ActualBottom - rule.Location.Y, 1);
        }
    }

    /// <summary>
    /// The engine draws a rule without a border by one of its own, if it is no taller than 2px. A zoomed one is as well, though
    /// it is taller than that then.
    /// </summary>
    [Theory]
    [InlineData("height:0.75px", CssConstants.Solid)]
    [InlineData("height:2px", CssConstants.Solid)]
    [InlineData("height:3px", CssConstants.None)]
    public void A_Rule_Is_Drawn_As_It_Is_Without_The_Zoom(string style, string border)
    {
        var plain = Add(_page.Block, "hr", style);
        var zoomed = Add(Add(_page.Block, "div", "zoom:2"), "hr", style);

        Lay();

        Assert.Equal((border, border), (plain.BorderTopStyle, zoomed.BorderTopStyle));
        Assert.Equal(2 * (plain.ActualBottom - plain.Location.Y), zoomed.ActualBottom - zoomed.Location.Y, 1);
    }

    /// <summary>
    /// Without native zoom, which is the default, <c>zoom</c> has no part in any of these sizes, nor in those flex and grid state.
    /// </summary>
    [Theory]
    [InlineData("img", "display:block", 20, 10)]
    [InlineData("img", "display:block;margin-left:auto;width:30px", 30, 15)]
    [InlineData("canvas", "max-width:15px", 15, 7.5)]
    [InlineData("svg", "width:20px;height:10px", 20, 10)]
    [InlineData("hr", "width:50px;height:3px", 50, 3)]
    public void Control_Nothing_Is_Zoomed_Without_Native_Zoom(string element, string style, double width, double height)
    {
        var box = Add(Add(_page.Block, "div", Zoomed), element, "zoom:3;" + style);
        var stretched = Add(Add(_page.Block, "div", Zoomed + "display:flex"), "canvas", "zoom:3");

        for (int layout = 1; layout <= 2; layout++)
        {
            Lay(zoom: false);
            Assert.Equal((width, height), SizeOf(box));
            Assert.Equal((200, 100), SizeOf(stretched));
        }
    }

    /// <summary>
    /// A box for an element, with the declarations of <paramref name="style"/>, as the renderer makes it: an <c>&lt;img&gt;</c> has an image
    /// of the <paramref name="natural"/> size, and a <c>&lt;canvas&gt;</c> its attributes.
    /// </summary>
    private static CssBox Add(CssBox parent, string element, string style = "", string natural = "20x10")
    {
        var tag = new HtmlTag(element, element is "img" or "hr", element == "img" ? new Dictionary<string, string> { ["src"] = natural } : null);

        CssBox box = element switch
        {
            "img" => new CssBoxImage(parent, tag, BaseUrl) { Display = CssConstants.Inline },
            "hr" => new CssBoxHr(parent, tag, BaseUrl),
            "div" => new CssBox(parent, tag, BaseUrl) { Display = CssConstants.Block },
            _ => new CssBox(parent, tag, BaseUrl) { Display = CssConstants.InlineBlock },
        };

        if (element == "canvas" && natural.Split('x') is [var width, var height])
            box.IntrinsicReplacedSize = new SizeF(int.Parse(width), int.Parse(height));

        LayoutTestPage.Style(box, style);
        return box;
    }

    /// <summary>Prepares the page as the renderer does, and lays it out.</summary>
    private void Lay(bool zoom = true)
    {
        FlexGridItemBlockification.Generate(_page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(_page.Root);

        if (zoom)
            WithNativeZoom(() => { _page.Layout(); return 0; });
        else
            _page.Layout();
    }

    /// <summary>Lays the page out twice, and each time compares the size of each of <paramref name="boxes"/>.</summary>
    private void AssertSize(double width, double height, params CssBox[] boxes)
    {
        for (int layout = 1; layout <= 2; layout++)
        {
            Lay();
            Assert.All(boxes, box => Assert.Equal((width, height), SizeOf(box)));
        }
    }

    private static (double, double) SizeOf(CssBox box) =>
        (Math.Round(Rectangle(box).Width, 1), Math.Round(Rectangle(box).Height, 1));

    /// <summary>The border box a script reads: that of the box, or where it is inline, its rectangle on the line.</summary>
    private static RectangleF Rectangle(CssBox box) =>
        box.Bounds is { Width: 0, Height: 0 } && box.Rectangles.Count > 0 ? box.Rectangles.Values.Single() : box.Bounds;

    private static IEnumerable<Fragment> Fragments(Fragment root) => root.Children.SelectMany(Fragments).Prepend(root);

    private static T WithNativeZoom<T>(Func<T> body)
    {
        bool previous = NativeZoom.Enabled;
        NativeZoom.Enabled = true;
        try { return body(); }
        finally { NativeZoom.Enabled = previous; }
    }
}
