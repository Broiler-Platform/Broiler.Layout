using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An <c>&lt;svg&gt;</c>, an <c>&lt;iframe&gt;</c> or a <c>&lt;video&gt;</c> with <c>max-content</c>, <c>min-content</c> or
/// <c>fit-content</c> for its <c>width</c>, or for a limit of that, has the width that a replaced element has by itself
/// (CSS 2.1 §10.3.2).
/// </summary>
/// <remarks>
/// <para>
/// There is nothing in such a box here that could be measured, so it was 0px wide: an icon with <c>width: fit-content</c> was
/// gone. And <c>max-width: max-content</c> held nothing. With <c>auto</c>, the host gives the box a length, and it was right.
/// </para>
/// <para>
/// The markup is what Broiler.HTML makes of the element, which has its <c>height</c>, or the ratio of its <c>viewBox</c>, in
/// its style by then. All sizes are Chromium 159's.
/// </para>
/// </remarks>
public sealed class ReplacedWidthByContentTests
{
    /// <summary>What comes to 40px, 300px or 90px by the content.</summary>
    private const string Svg = "svg width='40' height='20'", Frame = "iframe", Video = "video width='90' height='30'";

    /// <summary>
    /// The width is the <c>width</c> attribute of an <c>&lt;svg&gt;</c> in any unit but a percentage, or 300px. But where the
    /// element has a ratio, by both attributes, by a <c>viewBox</c> or by <c>aspect-ratio</c>, its height gives it one.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "height:20px", "40x20")]
    [InlineData("svg width='40px' height='20'", "height:20px", "40x20")]
    [InlineData("svg width='2em' height='1em'", "height:1em", "32x16")]
    [InlineData("svg width='40'", "height:150px", "40x150")]
    [InlineData("svg width='40' viewBox='0 0 80 20'", "aspect-ratio:4", "40x10")]
    [InlineData("svg width='40' height='20' viewBox='0 0 80 20'", "height:50px", "100x50")]
    [InlineData("svg height='20' viewBox='0 0 80 20'", "height:20px", "80x20")]
    [InlineData("svg width='50%' height='20' viewBox='0,0,80,20'", "height:20px", "80x20")]
    [InlineData("svg viewBox='0 0 80 20'", "height:30px", "120x30")]
    [InlineData("svg width='0' height='20'", "height:20px", "0x20")]
    [InlineData("svg width='50%'", "height:20px", "300x20")]
    [InlineData("svg viewBox='0 0 0 20'", "height:20px", "300x20")]
    [InlineData("svg", "height:150px", "300x150")]
    [InlineData(Svg, "height:20px;max-height:10px", "20x10")]
    [InlineData(Svg, "height:20px;min-height:30px", "60x30")]
    [InlineData(Svg, "height:50px;aspect-ratio:3", "150x50")]
    [InlineData(Frame, "height:20px", "300x20")]
    [InlineData("iframe width='90' height='40'", "height:40px", "300x40")]
    [InlineData(Frame, "height:50px;aspect-ratio:3", "150x50")]
    [InlineData("video", "height:20px", "300x20")]
    [InlineData("video width='90'", "height:20px", "300x20")]
    [InlineData(Video, "height:30px", "90x30")]
    [InlineData(Video, "height:50px", "150x50")]
    public void The_Box_Is_As_Wide_As_The_Element_By_Itself(string element, string style, string size)
    {
        string[] places = ["display:inline-block", "display:block", "display:block;float:left", "display:block;position:absolute"];

        foreach (string width in (string[])["max-content", "min-content", "fit-content"])
        {
            foreach (string place in places)
            {
                // A positioned box of any width gets no height by a ratio here.
                if (place.EndsWith("absolute", StringComparison.Ordinal) && !style.StartsWith("height", StringComparison.Ordinal))
                    continue;

                foreach (string room in (string[])["500px", "100px"])
                {
                    var box = Lay(room, "position:relative", element, $"{place};width:{width};{style}");
                    Assert.Equal((width, place, room, size), (width, place, room, SizeOf(box)));
                }
            }
        }
    }

    /// <summary>
    /// The padding and the borders go on top of it, whichever box <c>box-sizing</c> names. Those above and below are in the
    /// height under <c>border-box</c>, and the ratio is that of what they leave.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "height:20px;padding:0 10px", "60x20", "60x20")]
    [InlineData(Svg, "height:20px;padding:0 10%", "140x20", "140x20")]
    [InlineData(Svg, "height:20px;border:5px solid", "50x30", "30x20")]
    [InlineData(Frame, "height:20px;border:2px solid", "304x24", "304x20")]
    [InlineData(Video, "height:30px;padding:10px", "110x50", "50x30")]
    public void The_Edges_Go_On_Top(string element, string style, string contentBox, string borderBox)
    {
        Assert.Equal(contentBox, SizeOf(Lay("500px", "", element, $"display:inline-block;width:fit-content;{style}")));
        Assert.Equal(borderBox, SizeOf(Lay("500px", "", element, $"display:inline-block;width:fit-content;box-sizing:border-box;{style}")));
    }

    /// <summary>
    /// An <c>&lt;svg&gt;</c> with nothing but the ratio of its <c>viewBox</c> tells no width. It fills its containing block, with
    /// its margins and its padding, as far as its <c>max-height</c> lets it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("300px", "", "300x150")]
    [InlineData("100px", "", "100x50")]
    [InlineData("100px", "margin:0 10px", "80x40")]
    [InlineData("100px", "padding:10px", "100x60")]
    [InlineData("100px", "max-height:20px", "40x20")]
    [InlineData("100px", "max-height:200px", "100x50")]
    [InlineData("100px", "max-height:20px;padding:0 5px", "50x20")]
    [InlineData("100px", "max-width:60px", "60x30")]
    public void A_Ratio_Alone_Fills_The_Room(string room, string style, string size)
    {
        foreach (string width in (string[])["max-content", "min-content", "fit-content"])
        {
            foreach (string display in (string[])["inline-block", "block"])
            {
                var box = Lay(room, "", "svg viewBox='0 0 40 20'", $"display:{display};aspect-ratio:2;width:{width};{style}");
                Assert.Equal((width, display, size), (width, display, SizeOf(box)));
            }
        }
    }

    /// <summary>
    /// A limit that goes by the content is the same width, and one of a box with nothing but a ratio holds nothing.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "height:20px;width:400px;max-width:max-content", 40)]
    [InlineData(Svg, "height:20px;width:400px;max-width:min-content", 40)]
    [InlineData(Svg, "height:20px;width:100%;max-width:fit-content", 40)]
    [InlineData(Svg, "height:20px;width:10px;min-width:max-content", 40)]
    [InlineData(Svg, "height:20px;width:400px;max-width:max-content;padding:0 10px;box-sizing:border-box", 60)]
    [InlineData(Frame, "height:20px;width:400px;max-width:max-content", 300)]
    [InlineData(Frame, "height:20px;width:200px;max-width:max-content", 200)]
    [InlineData(Frame, "height:20px;width:10px;min-width:fit-content", 300)]
    [InlineData(Video, "height:30px;width:400px;max-width:max-content", 90)]
    [InlineData(Video, "height:30px;width:10px;min-width:min-content", 90)]
    [InlineData("svg viewBox='0 0 40 20'", "aspect-ratio:2;width:200px;max-width:max-content", 200)]
    [InlineData("svg viewBox='0 0 40 20'", "aspect-ratio:2;width:10px;min-width:max-content", 10)]
    public void So_Are_The_Limits(string element, string style, double width)
    {
        foreach (string place in (string[])["display:inline-block", "display:block", "display:block;float:left"])
            Assert.Equal((place, width), (place, Width(Lay("500px", "", element, $"{place};{style}"))));
    }

    /// <summary>Other limits hold it, and a <c>min-width</c> wins over a <c>max-width</c>.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "height:20px;max-width:30px", 30)]
    [InlineData(Svg, "height:20px;min-width:70px", 70)]
    [InlineData(Svg, "height:20px;min-width:70px;max-width:30px", 70)]
    [InlineData(Frame, "height:20px;max-width:100%", 200)]
    public void Other_Limits_Hold_It(string element, string style, double width) =>
        Assert.Equal(width, Width(Lay("200px", "", element, $"display:inline-block;width:fit-content;{style}")));

    /// <summary>It has that width as an item of a flex container or a grid, which does not stretch it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "height:20px", "40x20")]
    [InlineData(Frame, "height:20px", "300x20")]
    [InlineData(Video, "height:30px", "90x30")]
    public void It_Has_That_Width_As_An_Item(string element, string style, string size)
    {
        string[] containers =
        [
            "display:flex",
            "display:flex;flex-direction:column",
            "display:flex;flex-direction:column;align-items:flex-start",
            "display:grid",
            "display:grid;justify-items:start",
        ];

        foreach (string container in containers)
            Assert.Equal((container, size), (container, SizeOf(Lay("500px", container, element, $"display:inline-block;width:fit-content;{style}"))));
    }

    /// <summary>A box as wide as its content is as wide as the element in it, also where there is less room.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "height:20px", 40)]
    [InlineData(Frame, "height:20px", 300)]
    [InlineData(Video, "height:30px", 90)]
    public void A_Box_Around_It_Goes_By_That_Width(string element, string style, double width)
    {
        string[] boxes = ["float:left", "display:inline-block", "width:fit-content", "width:min-content", "display:inline-flex", "display:inline-flex;flex-direction:column"];

        foreach (string outer in boxes)
        {
            foreach (string inner in (string[])["max-content", "min-content", "fit-content"])
            {
                foreach (string room in (string[])["500px", "30px"])
                {
                    var box = Lay(room, outer, element, $"display:inline-block;flex-shrink:0;width:{inner};{style}");
                    Assert.Equal((outer, inner, room, width, width), (outer, inner, room, Width(box.ParentBox!), Width(box)));
                }
            }
        }
    }

    /// <summary>What comes after it on its line starts where it ends.</summary>
    [Fact(Timeout = 600000)]
    public void The_Next_Box_Starts_Where_It_Ends()
    {
        var svg = Lay("300px", "", Svg, "display:inline-block;height:20px;width:fit-content", after: "<span style='display:inline-block'>aa</span>");
        Assert.Equal((40, 16), Place(svg.ParentBox!, svg.ParentBox!.Boxes[1]));
    }

    /// <summary>With <c>zoom: 2</c>, it is twice as large, as is its padding.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "height:20px;padding:0 10px", "120x40")]
    [InlineData(Svg, "height:50px", "200x100")]
    [InlineData("svg height='20' viewBox='0 0 80 20'", "height:20px", "160x40")]
    [InlineData("svg viewBox='0 0 40 20'", "aspect-ratio:2;max-height:20px;padding:0 5px", "100x40")]
    [InlineData(Frame, "height:20px", "600x40")]
    [InlineData(Video, "height:30px;padding:10px;box-sizing:border-box", "100x60")]
    public void It_Is_Zoomed_Once(string element, string style, string size)
    {
        bool previous = NativeZoom.Enabled;
        NativeZoom.Enabled = true;

        try { Assert.Equal(size, SizeOf(Lay("700px", "", element, $"display:inline-block;width:fit-content;zoom:2;{style}"))); }
        finally { NativeZoom.Enabled = previous; }
    }

    /// <summary>
    /// Control, which passes before and after: with its size contained, an element is as wide as an empty box (CSS Containment 2
    /// §3.2).
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("contain:size", 0)]
    [InlineData("contain:inline-size", 0)]
    [InlineData("contain:size;contain-intrinsic-width:70px", 70)]
    public void Control_A_Contained_One_Counts_As_Empty(string style, double width) =>
        Assert.Equal(width, Width(Lay("300px", "", Svg, $"display:inline-block;height:20px;width:max-content;{style}")));

    /// <summary>Control, which passes before and after: a length, and the one that the host gives for <c>auto</c>.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "height:20px;width:40px", 40)]
    [InlineData(Svg, "height:20px;width:70px", 70)]
    [InlineData(Frame, "height:20px;width:300px", 300)]
    [InlineData(Video, "height:30px;width:50%", 250)]
    public void Control_Any_Other_Width_Is_As_It_Was(string element, string style, double width) =>
        Assert.Equal(width, Width(Lay("500px", "", element, "display:inline-block;" + style)));

    /// <summary>
    /// The first box of <paramref name="element"/>, a tag with its attributes, in a container in a block <paramref name="room"/>
    /// wide. A second layout has to leave it as it is.
    /// </summary>
    private static CssBox Lay(string room, string container, string element, string style, string after = "")
    {
        var page = new LayoutTestPage(room);
        var box = MarkupBoxes.Add(page.Block,
            $"<div style='{container}'><{element} style='border:0;{style}'></{element.Split(' ')[0]}>{after}</div>").Boxes[0];
        FlexGridItemBlockification.Generate(page.Root);
        page.Layout();
        string size = Boxes(box);

        page.Layout();
        Assert.Equal(size, Boxes(box));
        return box;
    }

    private static double Width(CssBox box) => Math.Round(box.Size.Width, 1);

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";
}
