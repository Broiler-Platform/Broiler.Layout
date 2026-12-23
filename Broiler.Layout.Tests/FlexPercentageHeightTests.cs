using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A row flex container whose <c>height</c> is a percentage of a box with a height has a line as tall as that
/// makes it, in which its items are aligned and stretched (CSS Flexbox §9.4).
/// </summary>
/// <remarks>
/// The percentage was one of the height the parent had so far, which is none while its content is laid out: the
/// line was as tall as its items, and they stood at the top, whatever <c>align-items</c> said. A container that
/// is positioned in a grid was laid out twice, and right the second time, until the grid had no need of that.
/// Every number is Chromium 159's.
/// </remarks>
public sealed class FlexPercentageHeightTests
{
    /// <summary>An item 10px tall is in the middle of the container, and one without a height as tall as it.</summary>
    [Theory]
    [InlineData("height:80px", "height:100%", 0, 80)]
    [InlineData("height:80px", "height:50%", 0, 40)]
    [InlineData("height:80px", "height:calc(100% - 20px)", 0, 60)]
    [InlineData("height:80px;padding-top:6px", "height:100%", 6, 80)]
    [InlineData("position:relative;height:80px", "position:absolute;height:50%", 0, 40)]
    [InlineData("position:relative;height:80px", "position:absolute;top:0;left:0;height:100%", 0, 80)]
    [InlineData("position:relative;height:80px;padding-top:6px", "position:absolute;top:0;left:0;height:50%", 0, 43)]
    [InlineData("position:relative;display:grid;height:80px", "position:absolute;height:50%", 0, 40)]
    [InlineData("position:relative;display:grid;grid-template-columns:1fr 1fr;height:80px", "position:absolute;height:100%", 0, 80)]
    public void Its_Line_Is_As_Tall_As_The_Container(string outer, string style, int top, int height)
    {
        var page = new LayoutTestPage("800px");
        var container = Styled(page.Block, outer);
        var row = Styled(container, "display:flex;align-items:center;" + style);
        var item = Styled(row, "width:30px;height:10px");
        var stretched = Styled(row, "width:20px;align-self:stretch");
        Words(Styled(container, ""), "aa");
        page.Layout();

        Assert.Equal((height, top + (height - 10) / 2f, height),
            (row.Size.Height, item.Location.Y, stretched.Size.Height));
    }
}
