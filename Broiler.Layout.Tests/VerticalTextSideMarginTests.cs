using System.Drawing;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The side margins of a box of vertical text in horizontal text take what it leaves of its container's
/// width, by the width it has on the page (CSS2.1 §10.3.3, §10.3.7).
/// </summary>
/// <remarks>
/// <para>
/// Such a box is laid out on its side, as wide as its lines are long, and turned afterwards. Its margins were
/// solved for the length of its lines, or for none: with <c>width: 100px; margin: 0 auto</c>, and lines 10px
/// long, it stood 195px in, where browsers centre it, 150px in.
/// </para>
/// <para>
/// Every number is Chromium 159's: how far the box is from the left of its 400px wide container, and how wide
/// it is. It holds a block 60px wide and 10px tall.
/// </para>
/// </remarks>
public sealed class VerticalTextSideMarginTests
{
    [Theory(Timeout = 600000)]
    [InlineData("", "margin:0 auto", 170, 60)]
    [InlineData("", "margin-left:auto", 340, 60)]
    [InlineData("", "margin:0 20px 0 10px", 10, 60)]
    [InlineData("", "width:100px;margin:0 auto", 150, 100)]
    [InlineData("", "display:list-item;margin:0 auto", 170, 60)]
    [InlineData("", "position:relative;left:7px;margin:0 auto", 177, 60)]
    [InlineData("", "justify-self:center;margin:0 auto", 170, 60)]
    [InlineData("", "height:100px;margin:0 auto", 170, 60)]
    [InlineData("padding:0 30px 0 10px", "margin:0 auto", 170, 60)]
    [InlineData("direction:rtl", "", 340, 60)]
    [InlineData("direction:rtl", "margin:0 20px 0 10px", 320, 60)]
    [InlineData("direction:rtl", "width:500px", -100, 500)]
    [InlineData("direction:rtl", "width:500px;justify-self:safe end", -100, 500)]
    public void They_Are_Solved_For_The_Width_The_Box_Has_Once_Turned(string container, string style, double left, double width)
    {
        foreach (string writingMode in (string[])["vertical-rl", "vertical-lr"])
        {
            var page = new LayoutTestPage("400px");
            Style(page.Block, container);
            var (box, content) = VerticalBox(page.Block, style, writingMode);
            page.Layout();

            Assert.Equal((left, width), Place(page.Block, box));
            Assert.InRange(content.Location.X - box.Location.X, 0, width - 60 + 0.1);
        }
    }

    /// <summary>
    /// Between the insets of a positioned box, too, whose lines are up to 100px long here, also in the view, as
    /// wide as the container. One of <c>auto</c> width fills the space between them in browsers, which it does
    /// not here, but begins where they have it (WPT css-sizing/div-fit-content-orthogonal-auto-margin.tentative).
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:fit-content;margin:0 auto", 170)]
    [InlineData("width:fit-content;margin:0 20px 0 auto", 320)]
    [InlineData("width:fit-content;margin:0 auto 0 20px", 20)]
    [InlineData("width:60px;margin:0 auto", 170)]
    [InlineData("width:fit-content;left:10px;right:50px;margin:0 auto", 150)]
    [InlineData("display:inline-block;width:fit-content;margin:0 auto", 170)]
    [InlineData("margin:0 auto", 0)]
    public void Between_Insets_Too(string style, double left)
    {
        foreach (string position in (string[])["absolute", "fixed"])
        {
            var page = new LayoutTestPage("400px") { View = new SizeF(400, 768) };
            Style(page.Block, "position:relative;height:200px");
            var (box, _) = VerticalBox(Styled(page.Block, "width:100px"), $"position:{position};top:0;left:0;right:0;height:100px;{style}");
            page.Layout();

            Assert.Equal(left, Place(page.Block, box).Left);
        }
    }

    /// <summary>
    /// And in what a float 50px wide leaves, for a box that keeps clear of it, here by its <c>overflow</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("left", "ltr", "margin:0 auto", 195)]
    [InlineData("left", "ltr", "margin-left:auto", 340)]
    [InlineData("left", "ltr", "", 50)]
    [InlineData("left", "rtl", "", 340)]
    [InlineData("right", "rtl", "", 290)]
    [InlineData("right", "rtl", "margin:0 auto", 145)]
    [InlineData("right", "rtl", "position:relative;left:7px", 297)]
    public void Beside_A_Float_Too(string side, string direction, string style, double left)
    {
        var page = new LayoutTestPage("400px");
        page.Block.Direction = direction;
        Float(page.Block, side, 50, 300);
        var (box, _) = VerticalBox(page.Block, "overflow:hidden;" + style);
        page.Layout();

        Assert.Equal((left, 60), Place(page.Block, box));

        // Its used margins are what lies between it and its container then.
        if (style == "margin:0 auto")
            Assert.Equal((left, 340 - left), (box.ActualMarginLeft, box.ActualMarginRight));
    }

    /// <summary>
    /// Controls, which pass before and after: an inline-block and a float have no use for <c>auto</c> margins,
    /// a flex item has them from its container, here one as wide as it is tall, and a page that is vertical as a whole, by its body, begins at the left where its
    /// lines follow each other to the right, also if the <c>&lt;html&gt;</c> around it is right-to-left.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_Others_Stay_Where_They_Are()
    {
        var page = new LayoutTestPage("1024px");
        var (inlineBlock, _) = VerticalBox(Styled(page.Block, "width:400px"), "display:inline-block;margin:0 auto");
        var (item, _) = VerticalBox(Styled(page.Block, "display:flex;width:400px"), "width:60px;height:60px;margin-left:auto");
        var (floated, _) = VerticalBox(page.Block, "float:left;margin:0 auto");
        page.Layout();

        Assert.Equal((0, 60), Place(page.Block, inlineBlock));
        Assert.Equal((340, 60), Place(page.Block, item));
        Assert.Equal((0, 60), Place(page.Block, floated));

        page = new LayoutTestPage("1024px");
        var body = Tagged(Tagged(page.Block, "html", "direction:rtl"), "body", "writing-mode:vertical-lr");
        Styled(body, "writing-mode:vertical-lr;width:60px;height:10px");
        page.Layout();

        Assert.Equal(0, body.Location.X, 1);
    }

    private static (CssBox Box, CssBox Content) VerticalBox(CssBox parent, string style, string writingMode = "vertical-rl")
    {
        var box = Styled(parent, $"writing-mode:{writingMode};{style}");
        return (box, Styled(box, $"writing-mode:{writingMode};width:60px;height:10px"));
    }
}
