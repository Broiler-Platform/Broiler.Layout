using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The bottom margin of the last child of a box collapses with the box's own only where the box is as high as its content (CSS2.1
/// §8.3.1). Where <c>min-height</c> or <c>max-height</c> makes it higher or lower, or it has an aspect ratio, browsers drop that margin.
/// </summary>
/// <remarks>
/// It was added below the box in any case. A page with <c>body { min-height: 100vh; margin: 0 }</c> that ends with a paragraph was
/// longer than the viewport. The places here are Chromium's.
/// </remarks>
public sealed class LastMarginAtHeightLimitTests
{
    /// <summary>A box around one of 20px with 30px below it, and a 5px box after it.</summary>
    [Theory]
    [InlineData("", "0+20(0+20) 50+5")]
    [InlineData("min-height:100px", "0+100(0+20) 100+5")]
    [InlineData("min-height:35px", "0+35(0+20) 35+5")]
    [InlineData("min-height:20px", "0+20(0+20) 50+5")]
    [InlineData("min-height:10px", "0+20(0+20) 50+5")]
    [InlineData("min-height:100px;margin-bottom:15px", "0+100(0+20) 115+5")]
    [InlineData("max-height:10px", "0+10(0+20) 10+5")]
    [InlineData("max-height:100px", "0+20(0+20) 50+5")]
    [InlineData("width:200px;aspect-ratio:2/1", "0+100(0+20) 100+5")]
    [InlineData("width:20px;aspect-ratio:2/1", "0+20(0+20) 20+5")]
    [InlineData("width:200px;aspect-ratio:2/1;max-height:60px", "0+60(0+20) 60+5")]
    public void It_Collapses_Only_Where_The_Box_Is_As_High_As_Its_Content(string style, string places) =>
        Assert.Equal(places, PlacesWith("margin-bottom:30px", style));

    /// <summary>The same through a block around the box, and with a block around the last child.</summary>
    [Theory]
    [InlineData("", "min-height:100px", "0+100(0+100(0+20)) 100+5")]
    [InlineData("min-height:100px", "", "0+100(0+20(0+20)) 100+5")]
    [InlineData("min-height:150px", "min-height:100px", "0+150(0+100(0+20)) 150+5")]
    [InlineData("", "min-height:100px;margin-bottom:12px", "0+100(0+100(0+20)) 112+5")]
    [InlineData("overflow:hidden", "min-height:100px", "0+100(0+100(0+20)) 100+5")]
    public void It_Does_Not_Go_Through_Such_A_Box(string outer, string inner, string places) =>
        Assert.Equal(places, PlacesWith("margin-bottom:30px", outer, inner));

    /// <summary>A negative margin, which pulled up what comes after the box, is dropped as well.</summary>
    [Theory]
    [InlineData("min-height:100px", "0+100(0+20) 100+5")]
    [InlineData("min-height:5px", "0+20(0+20) 10+5")]
    public void Nor_Does_A_Negative_One(string style, string places) => Assert.Equal(places, PlacesWith("margin-bottom:-10px", style));

    /// <summary>The margins of a box without a height collapse through it. They are above its parent, and not below it, too.</summary>
    [Fact]
    public void The_Margins_Of_An_Empty_Box_Count_Once()
    {
        var page = new LayoutTestPage("800px");
        Styled(page.Block, "height:10px");
        Styled(Styled(page.Block, "min-height:100px"), "margin:30px 0");
        Styled(page.Block, "height:5px");
        page.Layout();

        Assert.Equal("0+10 40+100(0+0) 140+5", Heights(page.Block));
    }

    [Fact]
    public void A_Body_As_High_As_The_Viewport_Ends_The_Page()
    {
        var page = new LayoutTestPage("800px");
        page.Root.Boxes.Clear();
        var html = Tagged(page.Root, "html", "");
        Styled(Tagged(html, "body", "min-height:768px"), "height:20px;margin-bottom:30px");
        page.Layout();

        Assert.Equal((768, 768), (html.Size.Height, page.Root.LayoutEnvironment.ActualSize.Height));
    }

    /// <summary>Where the boxes are: each of the boxes with <paramref name="styles"/> in the one before, a 20px box in the last, and a 5px box after them.</summary>
    private static string PlacesWith(string lastChild, params string[] styles)
    {
        var page = new LayoutTestPage("800px");
        CssBox box = page.Block;
        foreach (string style in styles)
            box = Styled(box, style);

        Styled(box, "height:20px;" + lastChild);
        Styled(page.Block, "height:5px");
        page.Layout();
        string places = Heights(page.Block);
        page.Layout();
        Assert.Equal(places, Heights(page.Block));
        return places;
    }
}
