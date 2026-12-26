using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An <c>&lt;svg&gt;</c>, an <c>&lt;iframe&gt;</c> or a <c>&lt;video&gt;</c> has the size that a replaced element has by itself
/// (CSS 2.1 §10.3.2, §10.6.2) where that goes by its content: with <c>max-content</c>, <c>min-content</c> or
/// <c>fit-content</c> for its <c>width</c> or its <c>height</c>, or for a limit of either, and with a <c>height</c> in percent of
/// nothing.
/// </summary>
/// <remarks>
/// <para>
/// There is nothing in such a box here that could be measured, so it was 0px wide or 0px high: an icon with
/// <c>width: fit-content</c> was gone, and so was a frame with <c>height: 100%</c> in a box that is as high as its content. And
/// <c>max-width: max-content</c> held nothing. With <c>auto</c>, the host gives the box a length, and it was right.
/// </para>
/// <para>
/// The markup is what Broiler.HTML makes of the element, which has the size that its attributes say, or the ratio of its
/// <c>viewBox</c>, in its style by then. It also hides what does not fit in an <c>&lt;svg&gt;</c>, and makes an inline-block of
/// every <c>&lt;video&gt;</c>, wherever it is (<see cref="Lay"/>). All sizes are Chromium 159's.
/// </para>
/// </remarks>
public sealed class ReplacedContentSizeTests
{
    /// <summary>What comes to 40px by 20px, to 300px by 150px, or to 90px by 30px by the content.</summary>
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

    /// <summary>
    /// The height is what the ratio of the element makes of its width, and without a ratio the <c>height</c> attribute of an
    /// <c>&lt;svg&gt;</c> in any unit but a percentage, or 150px. That is so by any of the keywords, and by a percentage where the
    /// box around it is as high as its content.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "width:40px", "40x20")]
    [InlineData(Svg, "width:80px", "80x40")]
    [InlineData(Svg, "width:50%", "100x50")]
    [InlineData("svg width='40' height='50%' viewBox='0 0 80 20'", "width:40px", "40x10")]
    [InlineData("svg viewBox='0 0 80 20'", "width:100%", "200x50")]
    [InlineData("svg height='20'", "width:60px", "60x20")]
    [InlineData("svg height='2em'", "width:60px", "60x32")]
    [InlineData("svg height='50%'", "width:60px", "60x150")]
    [InlineData("svg width='40'", "width:40px", "40x150")]
    [InlineData("svg", "width:300px", "300x150")]
    [InlineData(Svg, "width:max-content", "40x20")]
    [InlineData(Svg, "width:80px;max-width:30px", "30x15")]
    [InlineData(Svg, "width:40px;min-width:60px", "60x30")]
    [InlineData(Svg, "width:40px;max-height:10px", "40x10")]
    [InlineData(Svg, "width:40px;min-height:60px", "40x60")]
    [InlineData(Svg, "width:80px;aspect-ratio:4", "80x20")]
    [InlineData(Frame, "width:60px", "60x150")]
    [InlineData("iframe width='90' height='40'", "width:90px", "90x150")]
    [InlineData(Frame, "width:60px;aspect-ratio:2", "60x30")]
    [InlineData("video", "width:60px", "60x150")]
    [InlineData("video height='30'", "width:60px", "60x150")]
    [InlineData(Video, "width:90px", "90x30")]
    [InlineData(Video, "width:60px", "60x20")]
    public void The_Box_Is_As_High_As_The_Element_By_Itself(string element, string style, string size)
    {
        string[] places = ["display:inline-block", "display:block", "display:block;float:left", "display:block;position:absolute"];

        foreach (string height in (string[])["max-content", "min-content", "fit-content", "100%", "50%"])
        {
            foreach (string place in places)
            {
                // A percentage is one of the box that a positioned one is placed in, however that comes to its height.
                if (place.EndsWith("absolute", StringComparison.Ordinal) && height.EndsWith('%'))
                    continue;

                var box = Lay("200px", "position:relative", element, $"{place};height:{height};{style}");
                Assert.Equal((height, place, size), (height, place, SizeOf(box)));
            }
        }
    }

    /// <summary>
    /// Its padding and borders go on top of that. The ratio of an element is one of its content, and one that is declared is that
    /// of the box <c>box-sizing</c> names.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "width:80px;padding:5px 10px", "100x50", "80x40")]
    [InlineData("svg width='40' height='20' viewBox='0 0 80 20'", "width:80px;padding:5px 10px", "100x50", "80x40")]
    [InlineData("svg viewBox='0 0 80 40'", "width:80px;padding:5px 10px", "100x50", "80x40")]
    [InlineData(Video, "width:80px;padding:5px 10px", "100x36.7", "80x30")]
    [InlineData(Video, "width:80px;padding:5px 10px;aspect-ratio:2", "100x50", "80x40")]
    [InlineData(Frame, "width:80px;border:2px solid", "84x154", "80x154")]
    [InlineData("svg height='20'", "width:80px;padding:10%", "120x60", "80x60")]
    public void Its_Edges_Go_On_Top_Of_The_Height(string element, string style, string contentBox, string borderBox)
    {
        Assert.Equal(contentBox, SizeOf(Lay("200px", "", element, $"display:inline-block;height:max-content;{style}")));
        Assert.Equal(borderBox, SizeOf(Lay("200px", "", element, $"display:inline-block;height:max-content;box-sizing:border-box;{style}")));
    }

    /// <summary>
    /// The host has the ratio of a <c>viewBox</c> in the style of an <c>&lt;svg&gt;</c> with a height of <c>auto</c>. It is still
    /// one of the content then, whatever <c>box-sizing</c> says, unlike one that the author declares.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("2", "80x40")]
    [InlineData("4", "80x20")]
    public void The_Ratio_Of_A_ViewBox_Is_One_Of_The_Content(string ratio, string size)
    {
        foreach (string display in (string[])["inline-block", "block"])
        {
            var box = Lay("200px", "", "svg viewBox='0 0 80 40'",
                $"display:{display};aspect-ratio:{ratio};width:80px;height:auto;padding:5px 10px;box-sizing:border-box");
            Assert.Equal((display, size), (display, SizeOf(box)));
        }
    }

    /// <summary>A limit of the height that goes by the content is the same height, in every kind of container.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "width:60px;height:80px;max-height:max-content", "60x30")]
    [InlineData(Svg, "width:60px;height:80px;max-height:fit-content", "60x30")]
    [InlineData(Svg, "width:60px;height:10px;min-height:min-content", "60x30")]
    [InlineData(Svg, "width:60px;height:80px;min-height:min-content", "60x80")]
    [InlineData(Svg, "width:60px;height:80px;max-height:max-content;padding:5px;box-sizing:border-box", "60x35")]
    [InlineData("svg height='20'", "width:60px;height:80px;max-height:max-content", "60x20")]
    [InlineData("svg viewBox='0 0 40 20'", "width:60px;height:80px;max-height:max-content", "60x30")]
    [InlineData(Frame, "width:60px;height:190px;max-height:max-content", "60x150")]
    [InlineData(Frame, "width:60px;height:30px;min-height:fit-content", "60x150")]
    [InlineData(Frame, "width:60px;height:30px;max-height:fit-content", "60x30")]
    [InlineData(Video, "width:60px;height:80px;max-height:max-content", "60x20")]
    [InlineData(Video, "width:60px;height:10px;min-height:max-content", "60x20")]
    [InlineData(Video, "width:60px;height:80px;max-height:max-content;padding:5px", "70x30")]
    public void So_Are_The_Limits_Of_The_Height(string element, string style, string size)
    {
        string[] places =
        [
            "", "float:left", "display:flex", "display:flex;align-items:flex-start", "display:flex;flex-direction:column",
            "display:flex;flex-direction:column;align-items:flex-start", "display:grid", "display:inline-grid",
        ];

        foreach (string place in places)
        {
            foreach (string display in (string[])["inline-block", "block"])
                Assert.Equal((place, display, size), (place, display, SizeOf(Lay("200px", place, element, $"display:{display};{style}"))));
        }
    }

    /// <summary>
    /// And the width by the content goes by the height that such a limit leaves, which is what the ratio makes of the width that
    /// the element has by itself. It went by the <c>height</c> alone, and an <c>&lt;svg&gt;</c> of 40px by 20px was 400px wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "height:200px;max-height:max-content", "40x20")]
    [InlineData(Svg, "height:10px;min-height:fit-content", "40x20")]
    [InlineData(Svg, "height:10px;min-height:min-content;max-height:8px", "40x20")]
    [InlineData(Svg, "height:10px;max-height:max-content", "20x10")]
    [InlineData("svg height='20' viewBox='0 0 40 20'", "height:200px;max-height:max-content", "40x20")]
    [InlineData(Frame, "height:200px;max-height:max-content", "300x150")]
    public void The_Width_Goes_By_The_Height_That_Such_A_Limit_Leaves(string element, string style, string size)
    {
        foreach (string width in (string[])["max-content", "min-content", "600px;max-width:fit-content", "5px;min-width:max-content"])
        {
            foreach (string place in (string[])["", "float:left", "display:flex"])
                Assert.Equal((width, place, size), (width, place, SizeOf(Lay("400px", place, element, $"display:block;width:{width};{style}"))));
        }
    }

    /// <summary>
    /// The width that an element with nothing but a ratio has by itself is what room there is, here 400px, but nothing to a
    /// <c>min-width</c> that goes by it, and any to a <c>max-width</c>. Both were passed over, and so was its <c>min-height</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "400x200", "600x300", "10x5")]
    [InlineData("height:200px;max-height:max-content", "400x200", "400x200", "10x5")]
    [InlineData("height:300px;max-height:max-content", "400x200", "600x300", "10x5")]
    [InlineData("height:20px;min-height:max-content", "400x200", "600x300", "40x20")]
    [InlineData("height:300px;min-height:max-content", "600x300", "600x300", "600x300")]
    [InlineData("height:20px;min-height:max-content;max-height:8px", "400x200", "600x300", "16x8")]
    [InlineData("height:300px;max-height:max-content;min-height:250px", "500x250", "600x300", "500x250")]
    [InlineData("min-height:250px", "500x250", "600x300", "500x250")]
    [InlineData("max-height:50px", "100x50", "100x50", "10x5")]
    [InlineData("min-height:30px;max-height:50px", "100x50", "100x50", "60x30")]
    [InlineData("height:300px;max-height:100px", "200x100", "200x100", "200x100")]
    [InlineData("padding:10px;height:200px;max-height:max-content", "400x210", "420x220", "30x25")]
    [InlineData("padding:10px;height:20px;min-height:max-content", "400x210", "620x320", "60x40")]
    [InlineData("margin:0 20px;height:300px;max-height:max-content", "360x180", "600x300", "10x5")]
    public void With_A_Ratio_Alone_It_Goes_By_The_Room(string style, string width, string atMost, string atLeast)
    {
        foreach (string place in (string[])["", "display:flex;flex-direction:column;align-items:flex-start;"])
            AssertSizesOfARatioAlone(place, style, width, atMost, atLeast);
    }

    /// <summary>
    /// A row sizes its items before there is a width that such a limit of the height could go by, and only the lengths hold the
    /// height then.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:200px;max-height:max-content", "400x200", "400x200", "400x200")]
    [InlineData("height:20px;min-height:max-content", "40x20", "40x20", "40x20")]
    [InlineData("height:20px;min-height:max-content;max-height:8px", "16x8", "16x8", "16x8")]
    public void With_A_Ratio_Alone_In_A_Row(string style, string width, string atMost, string atLeast)
    {
        foreach (string place in (string[])["display:flex", "display:flex;height:120px", "display:flex;align-items:center"])
            AssertSizesOfARatioAlone(place, style, width, atMost, atLeast);
    }

    private static void AssertSizesOfARatioAlone(string place, string style, string width, string atMost, string atLeast)
    {
        foreach (string keyword in (string[])["max-content", "min-content", "fit-content"])
        {
            foreach (var (size, declaration) in new[]
                { (width, $"width:{keyword}"), (atMost, $"width:600px;max-width:{keyword}"), (atLeast, $"width:10px;min-width:{keyword}") })
            {
                var box = Lay("400px", place, "svg viewBox='0 0 40 20'", $"display:block;{declaration};{style.Replace("max-content", keyword)}");
                Assert.Equal((place, declaration, size), (place, declaration, SizeOf(box)));
            }
        }
    }

    /// <summary>
    /// A video that floats or is an item is a block, whatever the host makes of it. As a float and in an inline grid it was 0px
    /// wide, with any <c>width</c>. A column left the room for text below its baseline under it, as a line does.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "float:left", 16, 0)]
    [InlineData("display:inline-grid", "", 40, 30)]
    [InlineData("display:grid", "", 40, 30)]
    [InlineData("display:flex;flex-direction:column", "", 40, 30)]
    [InlineData("display:flex;flex-direction:column;align-items:center", "", 40, 30)]
    [InlineData("display:inline-flex;flex-direction:column", "", 40, 30)]
    public void A_Video_Is_A_Block_Where_It_Floats_Or_Is_An_Item(string container, string style, double height, double next)
    {
        string after = next > 0 ? "<div style='height:10px'></div>" : "<div>aa</div>";
        var video = Lay("200px", container, "video", $"display:block;width:60px;height:30px;{style}", after);

        Assert.Equal("60x30", SizeOf(video));
        Assert.Equal(height, Math.Round(video.ParentBox!.Size.Height, 1));
        Assert.Equal(next, Math.Round(video.ParentBox!.Boxes[1].Location.Y - video.Location.Y, 1));
    }

    /// <summary>So a column with nothing but a video in it is as high as that.</summary>
    [Fact(Timeout = 600000)]
    public void A_Column_Is_As_High_As_The_Video_In_It()
    {
        var video = Lay("200px", "display:flex;flex-direction:column", "video", "display:block;width:60px;height:30px");
        Assert.Equal("200x30", SizeOf(video.ParentBox!));
    }

    /// <summary>
    /// With the <c>display</c> of a table or a part of one, it is a block, and with <c>inline-table</c> it is on a line. It was laid
    /// out as a table, and as high as its content, whatever its height said.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("table", 0, 50)]
    [InlineData("table-cell", 0, 50)]
    [InlineData("table-row", 0, 50)]
    [InlineData("table-caption", 0, 50)]
    [InlineData("inline-table", 60, 0)]
    public void It_Is_No_Table(string display, double nextLeft, double nextTop)
    {
        foreach (string element in (string[])[Svg, Frame])
        {
            var box = Lay("200px", "line-height:0", element, $"display:{display};width:60px;height:50px;vertical-align:top",
                after: "<i style='display:inline-block;width:10px;height:10px;vertical-align:top'></i>");
            var next = MarkupBoxes.Find(box.ParentBox!, "i");

            Assert.Equal((element, "60x50"), (element, SizeOf(box)));
            Assert.Equal((nextLeft, nextTop), (Math.Round(next.Location.X - box.Location.X, 1), Math.Round(next.Location.Y - box.Location.Y, 1)));
        }

        Assert.Equal("60x30", SizeOf(Lay("200px", "", Svg, $"display:{display};width:60px;height:max-content")));
        Assert.Equal("60x150", SizeOf(Lay("200px", "", Frame, $"display:{display};width:60px;height:190px;max-height:max-content")));
    }

    /// <summary>
    /// It has that height in every kind of container, which does not stretch it, and what is next in a column starts below it. A
    /// column with a height finds the height of an item in another way.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "width:40px", "40x20", 20)]
    [InlineData(Frame, "width:60px", "60x150", 150)]
    [InlineData(Video, "width:60px", "60x20", 20)]
    public void It_Has_That_Height_As_An_Item(string element, string style, string size, double next)
    {
        string[] containers =
        [
            "display:flex",
            "display:flex;height:170px",
            "display:flex;align-items:center",
            "display:flex;flex-direction:column",
            "display:flex;flex-direction:column;height:200px",
            "display:inline-flex;flex-direction:column;height:200px",
            "display:grid",
            "display:grid;grid-template-rows:auto auto",
        ];

        foreach (string container in containers)
        {
            foreach (string height in (string[])["max-content", "min-content", "fit-content"])
            {
                var box = Lay("200px", container, element, $"display:block;height:{height};{style}", after: "<div style='height:10px'></div>");
                Assert.Equal((container, height, size), (container, height, SizeOf(box)));

                if (container.Contains("column", StringComparison.Ordinal) || container.Contains("grid", StringComparison.Ordinal))
                    Assert.Equal((container, next), (container, Math.Round(box.ParentBox!.Boxes[1].Location.Y - box.Location.Y, 1)));
            }
        }
    }

    /// <summary>
    /// In a grid, a percentage is one of its area, and one that has nothing but a ratio is as wide as that. The row is as high as
    /// the element by itself, as far as it goes by that: an <c>&lt;svg&gt;</c>, which hides what does not fit in it, asks for no
    /// more than there is, and a frame for all of it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:100px", Svg, "width:60px;height:100%", "60x100")]
    [InlineData("height:100px", Svg, "width:100%;height:50%", "200x50")]
    [InlineData("height:100px", Svg, "width:50%;height:100%", "100x100")]
    [InlineData("height:75px", "svg", "width:195px;height:100%;min-height:88px", "195x88")]
    [InlineData("height:75px", "svg", "width:195px;height:100%;max-height:40px", "195x40")]
    [InlineData("height:154px;grid-template-rows:60px", "svg", "width:182px;height:50%", "182x30")]
    [InlineData("", Svg, "width:60px;height:50%", "60x15")]
    [InlineData("height:100px", Frame, "width:60px;height:100%", "60x150")]
    [InlineData("height:100px", Frame, "width:60px;height:50%", "60x75")]
    [InlineData("height:200px", Frame, "width:60px;height:50%", "60x100")]
    [InlineData("height:200px;align-items:center", Frame, "width:60px;height:50%", "60x100")]
    [InlineData("height:163px", Frame, "width:100%;height:100%;border:2px solid", "204x167")]
    [InlineData("height:100px", Frame, "width:60px;height:100%;min-height:0", "60x100")]
    [InlineData("height:100px", Frame, "width:60px;height:50%;min-height:max-content", "60x150")]
    [InlineData("height:200px", Svg, "width:60px;height:100%;max-height:max-content", "60x30")]
    [InlineData("grid-template-rows:90px", Frame, "width:80px;height:50%", "80x45")]
    [InlineData("grid-template-rows:90px;grid-template-columns:100px 1fr", Frame, "width:50%;height:50%", "50x45")]
    [InlineData("grid-template-rows:90px;grid-template-columns:100px 1fr", Video, "width:max-content;height:max-content", "100x33.3")]
    [InlineData("grid-template-rows:90px;grid-template-columns:100px 1fr", "svg viewBox='0 0 80 20'", "width:fit-content;height:max-content", "100x25")]
    [InlineData("grid-template-columns:100px 1fr", Video, "width:60%;height:100%", "60x20")]
    [InlineData("grid-template-columns:100px 1fr", Video, "width:60%;height:max-content", "60x20")]
    [InlineData("grid-template-columns:100px 1fr", Video, "width:100%;height:max-content;padding:0 5px", "110x33.3")]
    public void A_Percentage_In_A_Grid_Is_One_Of_Its_Area(string grid, string element, string style, string size)
    {
        foreach (string display in (string[])["display:grid", "display:inline-grid;width:200px"])
        {
            var box = Lay("200px", $"{display};{grid}", element, $"display:block;{style}");
            Assert.Equal((display, size), (display, SizeOf(box)));
        }
    }

    /// <summary>So it is of a row that another item makes higher, and the item after it starts below that.</summary>
    [Fact(Timeout = 600000)]
    public void So_It_Is_Of_A_Row_That_Is_As_High_As_The_Item_Beside_It()
    {
        foreach (var (element, size) in new[] { (Svg, "80x95"), (Frame, "80x95") })
        {
            var box = Lay("200px", "display:grid;grid-template-columns:100px 100px", element, "display:block;width:80px;height:50%",
                after: "<div style='height:190px'></div><div style='height:10px'></div>");
            Assert.Equal((element, size), (element, SizeOf(box)));
            Assert.Equal(190, Math.Round(box.ParentBox!.Boxes[2].Location.Y - box.Location.Y, 1));
        }
    }

    /// <summary>
    /// And with an <c>&lt;svg&gt;</c> beside it that has a height of its own. What that needs is not there for one with a
    /// percentage, and nothing is left for it here.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:125px", Frame, "width:22px;height:100%;min-height:63px", "22x63", 63)]
    [InlineData("height:125px", Svg, "width:60px;height:100%", "60x0", 0)]
    [InlineData("height:200px", Svg, "width:160px;height:50%", "160x24", 48)]
    public void So_It_Is_Beside_One_Without_A_Percentage(string grid, string element, string style, string size, double next)
    {
        const string other = "<svg width='52' height='152' style='display:block;width:52px;height:152px;overflow:hidden'></svg>";
        var box = Lay("200px", $"display:grid;{grid}", element, $"display:block;{style}", after: other);

        Assert.Equal(size, SizeOf(box));
        Assert.Equal(next, Math.Round(box.ParentBox!.Boxes[1].Location.Y - box.Location.Y, 1));
    }

    /// <summary>It makes its column no wider than its limits let it be.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:125px;height:100%;max-width:32px", 32)]
    [InlineData("width:12px;height:100%;min-width:32px", 32)]
    public void A_Column_Of_A_Grid_Is_As_Wide_As_Its_Limits_Say(string style, double width)
    {
        foreach (string element in (string[])[Svg, Frame, Video])
            Assert.Equal((element, width), (element, Width(Lay("200px", "display:inline-grid", element, $"display:block;{style}").ParentBox!)));
    }

    /// <summary>
    /// It is what a column goes by for a <c>flex-basis</c> that is the content's, and what keeps an item from shrinking further,
    /// where that has a length for its height, too.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("200px", Svg, "width:40px;height:50px;flex-basis:content", 20)]
    [InlineData("200px", Svg, "width:40px;height:50px;flex-basis:max-content", 20)]
    [InlineData("200px", Frame, "width:60px;height:50px;flex-basis:content", 150)]
    [InlineData("60px", Frame, "width:60px;height:150px", 150)]
    [InlineData("60px", Frame, "width:60px;height:150px;flex:1 1 0", 150)]
    [InlineData("60px", Frame, "width:60px;height:max-content", 150)]
    [InlineData("60px", Frame, "width:60px;height:100px", 100)]
    [InlineData("60px", Frame, "width:60px;height:150px;min-height:0", 60)]
    [InlineData("200px", Frame, "width:60px;height:150px;flex:1", 200)]
    public void A_Column_Flexes_It_From_That_Height(string column, string element, string style, double height)
    {
        var box = Lay("200px", $"display:flex;flex-direction:column;height:{column}", element, $"display:block;{style}");
        Assert.Equal(height, Math.Round(box.Size.Height, 1));
    }

    /// <summary>
    /// A frame or a video that is to fill its box is as high as it is by itself in one without a height, and not gone, and as high
    /// as the box in one with a height.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "200x150")]
    [InlineData("height:70px", "200x70")]
    [InlineData("float:left;width:200px", "200x150")]
    [InlineData("display:grid", "200x150")]
    [InlineData("display:flex", "200x150")]
    [InlineData("display:flex;height:70px", "200x70")]
    [InlineData("display:flex;flex-direction:column;height:190px", "200x190")]
    public void One_That_Is_To_Fill_Its_Box_Is_There(string container, string size)
    {
        foreach (string element in (string[])[Frame, "video"])
        {
            foreach (string display in (string[])["inline-block", "block"])
                Assert.Equal((element, display, size), (element, display, SizeOf(Lay("200px", container, element, $"display:{display};width:100%;height:100%"))));
        }
    }

    /// <summary>The document in such a frame is laid out for that size. It was not laid out at all.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:100%")]
    [InlineData("height:fit-content")]
    public void The_Document_In_A_Frame_Is_Laid_Out(string style)
    {
        var page = new LayoutTestPage("300px");
        var frame = MarkupBoxes.Add(page.Block, $"<iframe style='display:inline-block;width:200px;{style}'></iframe>");
        var document = Styled(frame, "");
        document.IsNestedBrowsingContextRoot = true;
        var box = Styled(document, "width:50%;height:50%");
        page.Layout();

        Assert.Equal("100x75", SizeOf(box));
    }

    /// <summary>Laid out again at another width, it has the height that belongs to that.</summary>
    [Fact(Timeout = 600000)]
    public void The_Next_Layout_Goes_By_The_Width_There_Is_Then()
    {
        var page = new LayoutTestPage("200px");
        var svg = MarkupBoxes.Add(page.Block, $"<{Svg} style='display:block;width:50%;height:max-content'></svg>");

        foreach (var (room, size) in new[] { ("200px", "100x50"), ("80px", "40x20"), ("300px", "150x75"), ("200px", "100x50") })
        {
            page.Block.Width = room;
            page.Layout();
            Assert.Equal((room, size), (room, SizeOf(svg)));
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
    [InlineData(Svg, "width:60px;height:max-content;padding:5px", "140x80")]
    [InlineData("svg height='20'", "width:60px;height:max-content", "120x40")]
    [InlineData(Frame, "width:60px;height:max-content", "120x300")]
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

    /// <summary>Control, which passes before and after: so is it as high as an empty box, or as it says instead.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("contain:size", "60x0")]
    [InlineData("contain:size;contain-intrinsic-height:70px", "60x70")]
    public void Control_So_Is_Its_Height(string style, string size) =>
        Assert.Equal(size, SizeOf(Lay("300px", "", Frame, $"display:inline-block;width:60px;height:max-content;{style}")));

    /// <summary>Control, which passes before and after: a length, and the one that the host gives for <c>auto</c>.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "height:20px;width:40px", 40)]
    [InlineData(Svg, "height:20px;width:70px", 70)]
    [InlineData(Frame, "height:20px;width:300px", 300)]
    [InlineData(Video, "height:30px;width:50%", 250)]
    public void Control_Any_Other_Width_Is_As_It_Was(string element, string style, double width) =>
        Assert.Equal(width, Width(Lay("500px", "", element, "display:inline-block;" + style)));

    /// <summary>Control, which passes before and after: a height that is given, and one of a box with a height.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(Svg, "width:40px;height:50px", "40x50")]
    [InlineData(Frame, "width:60px;height:150px", "60x150")]
    [InlineData(Frame, "width:60px;height:0", "60x0")]
    [InlineData(Frame, "width:90px;height:50%", "90x40")]
    [InlineData(Svg, "width:40px;height:100%", "40x80")]
    public void Control_Any_Other_Height_Is_As_It_Was(string element, string style, string size)
    {
        foreach (string place in (string[])["display:inline-block", "display:block", "display:block;float:left"])
            Assert.Equal((place, size), (place, SizeOf(Lay("200px", "height:80px", element, $"{place};{style}"))));
    }

    /// <summary>
    /// The first box of <paramref name="element"/>, a tag with its attributes, in a container in a block <paramref name="room"/>
    /// wide. A second layout has to leave it as it is.
    /// </summary>
    private static CssBox Lay(string room, string container, string element, string style, string after = "")
    {
        var page = new LayoutTestPage(room);
        var box = MarkupBoxes.Add(page.Block,
            $"<div style='{container}'><{element} style='border:0;{style}'></{element.Split(' ')[0]}>{after}</div>").Boxes[0];

        if (element.StartsWith("svg", StringComparison.Ordinal))
            box.Overflow = CssConstants.Hidden;

        FlexGridItemBlockification.Generate(page.Root);

        if (element.StartsWith("video", StringComparison.Ordinal))
            box.Display = CssConstants.InlineBlock;

        page.Layout();
        string size = Boxes(box);

        page.Layout();
        Assert.Equal(size, Boxes(box));
        return box;
    }

    private static double Width(CssBox box) => Math.Round(box.Size.Width, 1);

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";
}
