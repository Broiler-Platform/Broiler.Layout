using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A <c>min-width</c> or <c>max-width</c> of <c>max-content</c>, <c>min-content</c> or <c>fit-content</c> holds a box to a
/// width of its content (CSS Sizing 3 §5.1).
/// </summary>
/// <remarks>
/// <para>
/// Layout read such a limit as a length, and that came to 0. With <c>max-width: max-content</c>, a box was as wide as its
/// padding, and its text ran out of it, with a word on each line. As a <c>min-width</c>, it held nothing.
/// </para>
/// <para>
/// The boxes here hold a text that is 144px wide on one line, and 40px where it is broken wherever it can be, between 10px
/// of padding. They are in a block 500px wide, unless a test says otherwise. Each page is laid out twice, to the same sizes.
/// All sizes and places are Chromium 159's, but for the width of a text field.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(KeywordWidthLimitTests))]
[CollectionDefinition(nameof(KeywordWidthLimitTests), DisableParallelization = true)]
public sealed class KeywordWidthLimitTests
{
    private const string Text = "some words of text";
    private const string Padding = "padding:0 10px;";

    /// <summary>The style of what a box is in, and one of its own, by which it is laid out one way or another.</summary>
    public static TheoryData<string, string> Places => new()
    {
        { "", "" },
        { "", "display:flex" },
        { "", "display:grid" },
        { "", "float:left" },
        { "position:relative", "position:absolute" },
        { "position:relative", "position:absolute;left:0;right:0" },
        { "", "display:inline-block" },
        { "", "display:inline-flex" },
        { "", "display:inline-grid" },
        { "display:flex", "" },
        { "display:flex;align-items:flex-start", "" },
        { "display:flex;flex-direction:column", "" },
        { "display:flex;flex-direction:column;align-items:flex-start", "" },
        { "display:grid", "" },
        { "display:grid;justify-items:start", "" },
    };

    /// <summary>
    /// The box is as wide as its content with its padding, whichever box its <c>box-sizing</c> names. With a
    /// <c>max-width</c>, it was 20px wide, but for an item of a flex row, which was 60px wide, and of a grid, which took no
    /// notice of it.
    /// </summary>
    [Theory]
    [MemberData(nameof(Places))]
    public void A_Limit_Is_As_Wide_As_The_Content(string container, string box)
    {
        AssertSize("164x16", container, $"{box};max-width:max-content");
        AssertSize("164x16", container, $"{box};max-width:fit-content");
        AssertSize("60x64", container, $"{box};max-width:min-content");
        AssertSize("164x16", container, $"{box};width:300px;max-width:max-content");
        AssertSize("164x16", container, $"{box};width:100%;max-width:fit-content");
        AssertSize("164x16", container, $"{box};width:50px;min-width:max-content");
        AssertSize("164x16", container, $"{box};width:50px;min-width:fit-content");
        AssertSize("60x64", container, $"{box};width:5px;min-width:min-content");
        AssertSize("164x16", container, $"{box};white-space:nowrap;width:50px;min-width:min-content");
    }

    /// <summary>
    /// <c>fit-content</c> takes no more than the room there is between the margins, and no less than the longest word.
    /// </summary>
    [Theory]
    [MemberData(nameof(Places))]
    public void Fit_Content_Is_As_Wide_As_The_Room(string container, string box)
    {
        foreach (string limit in new[] { "width:300px;max-width:fit-content", "width:30px;min-width:fit-content" })
        {
            AssertSize("100x32", container, $"{box};{limit}", "100px");
            AssertSize("90x48", container, $"{box};{limit};margin:0 5px", "100px");
            AssertSize("60x64", container, $"{box};{limit}", "40px");
        }
    }

    /// <summary>
    /// A <c>width</c> by the content was 0px for a box on a line and for an item of a column, too, so they had the width
    /// of their padding. <c>max-content</c> and the others have older names, which came to 0 for every box.
    /// </summary>
    [Theory]
    [MemberData(nameof(Places))]
    public void So_Is_A_Width_And_One_By_Its_Older_Name(string container, string box)
    {
        AssertSize("164x16", container, $"{box};width:max-content");
        AssertSize("60x64", container, $"{box};width:min-content");
        AssertSize("164x16", container, $"{box};width:-webkit-max-content");
        AssertSize("164x16", container, $"{box};width:-webkit-fit-content");
        AssertSize("164x16", container, $"{box};max-width:-webkit-max-content");
        AssertSize("60x64", container, $"{box};max-width:-webkit-min-content");
        AssertSize("164x16", container, $"{box};width:50px;min-width:-webkit-fit-content");
    }

    /// <summary><c>min-width</c> wins over <c>max-width</c>, whichever of them is one by the content.</summary>
    [Theory]
    [MemberData(nameof(Places))]
    public void A_Minimum_Wins_Over_A_Maximum(string container, string box)
    {
        AssertSize("164x16", container, $"{box};width:300px;min-width:min-content;max-width:max-content");
        AssertSize("164x16", container, $"{box};min-width:max-content;max-width:100px");
        AssertSize("164x16", container, $"{box};min-width:max-content;max-width:min-content");
        AssertSize("164x16", container, $"{box};min-width:max-content;max-width:10%");
        AssertSize("164x16", container, $"{box};min-width:50px;max-width:max-content");
    }

    /// <summary>The width decides where a box in the middle or at the right starts.</summary>
    [Theory]
    [InlineData("", "margin:0 auto", 168)]
    [InlineData("", "margin-left:auto", 336)]
    [InlineData("direction:rtl", "", 336)]
    [InlineData("position:relative", "position:absolute;left:0;right:0;margin:0 auto", 168)]
    [InlineData("position:relative", "position:absolute;right:10px", 326)]
    [InlineData("display:flex;flex-direction:column;align-items:center", "", 168)]
    [InlineData("display:grid;justify-items:end", "", 336)]
    public void A_Box_Is_Placed_By_The_Width_It_Is_Held_To(string container, string box, double left)
    {
        var laidOut = Lay(container, $"{Padding}width:100%;max-width:max-content;{box}");

        Assert.Equal((left, 164), Place(laidOut.ParentBox!, laidOut));
    }

    /// <summary>A box as wide as its content is as wide as the limits of a box in it let that be.</summary>
    [Theory]
    [InlineData("width:300px;max-width:max-content", 164)]
    [InlineData("width:30px;min-width:max-content", 164)]
    [InlineData("width:30px;min-width:min-content", 60)]
    [InlineData("max-width:min-content", 60)]
    public void The_Box_Around_One_Goes_By_Its_Limits(string limit, double width)
    {
        foreach (string outer in new[] { "float:left", "position:absolute", "display:inline-block", "width:fit-content", "display:inline-flex", "display:inline-grid" })
        {
            foreach (string inner in new[] { "display:block", "display:inline-block" })
            {
                var box = Lay("position:relative", outer, $"<section style='{Padding}{inner};{limit}'>{Text}</section>");

                Assert.Equal($"{outer}, {inner}: {width} around {width}",
                    $"{outer}, {inner}: {Rounded(box.Size.Width)} around {Rounded(MarkupBoxes.Find(box, "section").Size.Width)}");
            }
        }
    }

    /// <summary>
    /// An item with a length for its width adds the least that fits to a flex row that is as wide as its content, but the
    /// most where it can grow, or has no such width.
    /// </summary>
    [Theory]
    [InlineData("width:30px;min-width:fit-content", 60)]
    [InlineData("width:30px;flex-grow:1;min-width:fit-content", 164)]
    [InlineData("max-width:50px;min-width:fit-content", 164)]
    public void A_Flex_Row_Goes_By_The_Least_That_Fits_An_Item(string item, double width) =>
        Assert.Equal(width, Lay("", "float:left;display:flex", $"<div style='{Padding}{item}'>{Text}</div>").Size.Width, 1);

    /// <summary>The columns of a grid 200px wide are as wide as the limits of their items ask: the second starts there.</summary>
    [Theory]
    [InlineData("auto auto", "max-width:min-content", 60)]
    [InlineData("auto auto", "width:300px;max-width:max-content", 164)]
    [InlineData("min-content auto", "min-width:max-content", 164)]
    [InlineData("max-content auto", "width:max-content;max-width:min-content", 60)]
    [InlineData("1fr 1fr", "min-width:max-content", 164)]
    [InlineData("1fr 1fr", "max-width:max-content", 100)]
    public void The_Columns_Of_A_Grid_Go_By_The_Limits_Of_Its_Items(string columns, string item, double second)
    {
        var grid = Lay("", $"display:grid;width:200px;justify-content:start;grid-template-columns:{columns}",
            $"<div style='{Padding}{item}'>{Text}</div><div>x</div>");

        Assert.Equal(second, Place(grid, grid.Boxes[1]).Left);
    }

    /// <summary>The other items of a flex row have the room that one with such a limit leaves.</summary>
    [Theory]
    [InlineData("flex:1;max-width:max-content", 164)]
    [InlineData("flex:1;max-width:min-content", 60)]
    [InlineData("flex:0 1 30px;min-width:max-content", 164)]
    [InlineData("width:100%;max-width:fit-content", 164)]
    public void Other_Items_Have_The_Room_One_Leaves(string item, double width)
    {
        var row = Lay("", "display:flex", $"<div style='{Padding}{item}'>{Text}</div><div style='flex:1'>x</div>");

        Assert.Equal((0, width), Place(row, row.Boxes[0]));
        Assert.Equal((width, 500 - width), Place(row, row.Boxes[1]));
    }

    /// <summary>
    /// The lines of vertical text stand side by side, so such a limit of its width holds nothing: the box is as wide as they
    /// need without it. With a <c>max-width</c>, it was gone, 0px tall. The limits of its height hold the length of its lines.
    /// </summary>
    [Theory]
    [InlineData("height:100px;max-width:max-content", "32x100")]
    [InlineData("height:100px;max-width:min-content", "32x100")]
    [InlineData("height:100px;min-width:max-content", "32x100")]
    [InlineData("max-height:min-content", "64x40")]
    public void In_Vertical_Text_The_Limits_Of_Its_Height_Do_That(string box, string size)
    {
        foreach (string place in new[] { "", "float:left", "position:absolute" })
            Assert.Equal($"{place}: {size}", $"{place}: {SizeOf(Lay("position:relative;height:300px", $"writing-mode:vertical-rl;{place};{box}"))}");
    }

    /// <summary>
    /// An image has the width it would have without a <c>width</c>, here 60px by nature, or that its height gives it. The
    /// limit held nothing, and as a block between <c>auto</c> margins, the image was gone.
    /// </summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("", "display:block")]
    [InlineData("", "display:block;margin:0 auto")]
    [InlineData("", "float:left")]
    [InlineData("position:relative", "position:absolute")]
    [InlineData("float:left", "")]
    [InlineData("display:flex;align-items:flex-start", "")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "")]
    [InlineData("display:grid;justify-items:start;align-items:start", "")]
    public void An_Image_Is_As_Wide_As_It_Is_By_Itself(string container, string image)
    {
        AssertImageSize("60x30", container, $"{image};width:300px;max-width:max-content");
        AssertImageSize("60x30", container, $"{image};width:300px;max-width:fit-content");
        AssertImageSize("60x30", container, $"{image};width:20px;min-width:min-content");
        AssertImageSize("120x60", container, $"{image};width:300px;height:60px;max-width:max-content");
        AssertImageSize("30x15", container, $"{image};width:300px;max-height:15px;max-width:max-content");
        AssertImageSize("80x30", container, $"{image};box-sizing:border-box;{Padding}width:300px;max-width:max-content");
    }

    /// <summary>
    /// A text field is as wide as the minimum that its default style has for it, which is about as wide as it is by itself
    /// in browsers. It was as wide as its padding, or as what is typed in it.
    /// </summary>
    [Theory]
    [InlineData("display:inline-block")]
    [InlineData("display:block")]
    [InlineData("float:left")]
    public void A_Text_Field_Is_As_Wide_As_Its_Default_Style_Has_It(string field)
    {
        foreach (string style in new[] { "max-width:max-content", "width:300px;max-width:fit-content", "width:30px;max-width:max-content" })
        {
            var page = new LayoutTestPage("500px");
            var box = Tagged(Box(page.Block), "input", $"padding:2px;min-width:173px;{field};{style}");
            page.Layout();

            Assert.Equal($"{style}: 177", $"{style}: {Rounded(box.Size.Width)}");
        }
    }

    /// <summary>
    /// So is a canvas. A frame and a video have no size by nature here, and keep the one they are given, which is the one
    /// they have by nature in browsers. They were gone.
    /// </summary>
    [Theory]
    [InlineData("canvas", "width:300px;max-width:max-content", "60x30")]
    [InlineData("canvas", "width:20px;min-width:fit-content", "60x30")]
    [InlineData("iframe", "width:300px;height:150px;max-width:max-content", "300x150")]
    [InlineData("video", "width:300px;height:150px;max-width:fit-content", "300x150")]
    public void So_Is_A_Canvas_And_A_Frame_Keeps_Its_Width(string tag, string style, string size)
    {
        foreach (string place in new[] { "display:inline-block", "display:block", "float:left" })
        {
            var page = new LayoutTestPage("500px");
            var box = Tagged(Box(page.Block), tag, $"{place};{style}");
            box.IntrinsicReplacedSize = tag == "canvas" ? new SizeF(60, 30) : null;
            page.Layout();

            Assert.Equal($"{place}: {size}", $"{place}: {SizeOf(box)}");
        }
    }

    /// <summary>
    /// The content of a box is measured for its <c>width</c> and for its limits, with the boxes in it. Twice as many boxes in
    /// each other take about four times the work, and not three times as much for each one more.
    /// </summary>
    [Theory]
    [InlineData("width:min-content;max-width:max-content")]
    [InlineData("width:300px;min-width:max-content")]
    [InlineData("display:inline-block;width:min-content;min-width:fit-content")]
    [InlineData("display:flex;width:min-content;max-width:fit-content")]
    [InlineData("display:grid;width:min-content;max-width:fit-content")]
    public void Boxes_Deep_In_Each_Other_Are_Not_Measured_Over_And_Over(string style)
    {
        long less = VisitsToMeasure(6), more = VisitsToMeasure(12);
        Assert.True(more <= 6 * less, $"{less} visits for 6 boxes, {more} for 12");

        long VisitsToMeasure(int depth)
        {
            var page = new LayoutTestPage("500px");
            MarkupBoxes.Add(page.Block, string.Concat(Enumerable.Repeat($"<div style='{style}'>", depth)) + Text
                + string.Concat(Enumerable.Repeat("</div>", depth)));
            FlexGridItemBlockification.Generate(page.Root);
            LayoutWorkTrace.Reset();
            LayoutWorkTrace.Enabled = true;

            try
            {
                page.Layout();
                return LayoutWorkTrace.Counts().GetValueOrDefault(LayoutWorkTrace.Counters.IntrinsicVisits);
            }
            finally
            {
                LayoutWorkTrace.Enabled = false;
                LayoutWorkTrace.Reset();
            }
        }
    }

    /// <summary>Asserts the size of a box with the text and the padding, by either <c>box-sizing</c>.</summary>
    private static void AssertSize(string size, string container, string box, string width = "500px")
    {
        foreach (string sizing in new[] { "content-box", "border-box" })
            Assert.Equal($"{sizing};{box}: {size}", $"{sizing};{box}: {SizeOf(Lay(container, $"box-sizing:{sizing};{Padding}{box}", Text, width))}");
    }

    /// <summary>
    /// Lays out a block with a box in it, both with these declarations, twice to the same size, and returns the box. The
    /// page is prepared as the renderer does.
    /// </summary>
    private static CssBox Lay(string container, string style, string content = Text, string width = "500px")
    {
        var page = new LayoutTestPage(width);
        var box = MarkupBoxes.Add(page.Block, $"<div style='{container}'><div style='{style}'>{content}</div></div>").Boxes[0];
        FlexGridItemBlockification.Generate(page.Root);
        page.Layout();
        string size = SizeOf(box);
        page.Layout();
        Assert.Equal($"{style}: {size}", $"{style}: {SizeOf(box)}");

        return box;
    }

    /// <summary>Asserts the size of an image that is 60px by 30px by nature, on a page prepared likewise.</summary>
    private static void AssertImageSize(string size, string container, string style)
    {
        var page = new LayoutTestPage("500px");
        var tag = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "60x30" });
        var image = new CssBoxImage(Styled(page.Block, container), tag, new Uri("file:///keyword-width-limit.html")) { Display = CssConstants.Inline };
        Style(image, style);
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();

            // The box a script reads: where it is inline, its rectangle on the line.
            var box = image.Bounds is { Width: 0, Height: 0 } && image.Rectangles.Count > 0 ? image.Rectangles.Values.Single() : image.Bounds;
            Assert.Equal($"{style}: {size}", $"{style}: {Rounded(box.Width)}x{Rounded(box.Height)}");
        }
    }

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";
}
