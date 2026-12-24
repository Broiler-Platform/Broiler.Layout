using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// The size of an absolutely or fixed positioned image with a percentage in its <c>width</c>, <c>min-width</c> or
/// <c>max-width</c>. That is a percentage of the padding box of what the image is positioned against, or of the view
/// (CSS2.1 §10.1), and the height goes with the width by the ratio of the image (§10.6.5).
/// </summary>
/// <remarks>
/// <para>
/// The width was right, and the height was the one that the ratio gives for a percentage of the content box of the block that
/// the image is in: with <c>width: 100%</c> in a block of 100px, positioned against one of 300px, it was 300px by 60px.
/// </para>
/// <para>
/// The image is 20px by 12px by nature, and the view is 1024px by 768px. The numbers are Chromium 159's: how far the border box
/// is from the left and the top of the page, how wide it is and how tall.
/// </para>
/// </remarks>
public sealed class PositionedImageSizeTests
{
    /// <summary>
    /// The image is in a block that is narrower than what it is positioned against, 100px in 300px, in one with padding that
    /// it is positioned against itself, 200px and 10px on each side, and in the first of these again, fixed in the view.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:100%", "0,0,300,180", "10,10,220,132", "0,0,1024,614.4")]
    [InlineData("width:50%", "0,0,150,90", "10,10,110,66", "0,0,512,307.2")]
    [InlineData("width:calc(100% - 60px)", "0,0,240,144", "10,10,160,96", "0,0,964,578.4")]
    [InlineData("width:100%;max-width:50%", "0,0,150,90", "10,10,110,66", "0,0,512,307.2")]
    [InlineData("width:100%;max-width:120px", "0,0,120,72", "10,10,120,72", "0,0,120,72")]
    [InlineData("width:200px;max-width:25%", "0,0,75,45", "10,10,55,33", "0,0,200,120")]
    [InlineData("max-width:5%", "0,0,15,9", "10,10,11,6.6", "0,0,20,12")]
    [InlineData("min-width:50%", "0,0,150,90", "10,10,110,66", "0,0,512,307.2")]
    [InlineData("width:100%;margin:5px 7px", "7,5,300,180", "17,15,220,132", "7,5,1024,614.4")]
    [InlineData("width:50%;margin:10%", "30,30,150,90", "32,32,110,66", "102.4,102.4,512,307.2")]
    [InlineData("width:100%;max-width:50%;margin:5px 7px", "7,5,150,90", "17,15,110,66", "7,5,512,307.2")]
    [InlineData("width:100%;padding:10px", "0,0,320,200", "10,10,240,152", "0,0,1044,634.4")]
    [InlineData("width:100%;padding:10px;box-sizing:border-box", "0,0,300,188", "10,10,220,140", "0,0,1024,622.4")]
    [InlineData("width:50%;border:5px solid", "0,0,160,100", "10,10,120,76", "0,0,522,317.2")]
    public void The_Height_Goes_With_The_Width(string style, string inNarrowerBlock, string inPaddedBlock, string inView)
    {
        // An image that is a block is put in an anonymous one by the host.
        foreach (string display in new[] { "inline", "block" })
        {
            string absolute = $"position:absolute;display:{display};{style}", @fixed = $"position:fixed;display:{display};{style}";

            Assert.Equal((display, inNarrowerBlock), (display, PlaceOf("position:relative;width:300px", "width:100px", absolute)));
            Assert.Equal((display, inPaddedBlock), (display, PlaceOf("position:relative;width:200px;padding:10px", null, absolute)));
            Assert.Equal((display, inView), (display, PlaceOf("position:relative;width:300px", "width:100px", @fixed)));
        }
    }

    /// <summary>
    /// The block that the image is in says nothing, be it wider than what the image is positioned against, or as wide as its
    /// content, which is nothing here.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:500px")]
    [InlineData("width:10px;padding:0 20px")]
    [InlineData("float:left")]
    [InlineData("display:inline-block")]
    [InlineData("display:flex")]
    [InlineData("height:5px;overflow:hidden")]
    public void The_Block_It_Is_In_Has_No_Say(string block)
    {
        foreach (string style in new[] { "width:100%", "max-width:100%;width:400px", "min-width:100%" })
        {
            string place = PlaceOf("position:relative;width:300px", block, "position:absolute;left:0;top:0;" + style);
            Assert.Equal((style, "0,0,300,180"), (style, place));
        }
    }

    /// <summary>
    /// The place and the size of the image with the declarations of <paramref name="image"/>, in a block with those of
    /// <paramref name="block"/>, if any, in one with those of <paramref name="outer"/>. A second layout gives it the same.
    /// </summary>
    private static string PlaceOf(string outer, string? block, string image)
    {
        var page = new LayoutTestPage("auto");
        string markup = $"<img src='20x12' style='{image}'/>";
        MarkupBoxes.Add(page.Block, $"<div style='{outer}'>{(block is null ? markup : $"<div style='{block}'>{markup}</div>")}</div>");
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        page.Layout();

        var box = Assert.IsType<CssBoxImage>(MarkupBoxes.Find(page.Block, "img"));
        string place = LayoutTestPage.Boxes(box);

        page.Layout();
        Assert.Equal(place, LayoutTestPage.Boxes(box));
        return place;
    }
}
