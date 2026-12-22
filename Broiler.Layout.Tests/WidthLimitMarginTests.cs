using System.Drawing;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A block with an auto width fills its containing block with its margins, and <c>max-width</c> and
/// <c>min-width</c> hold it to theirs after that (CSS2.1 §10.3.3, §10.4).
/// </summary>
/// <remarks>
/// The limits held the containing block's width, and the margins came off what that left: with
/// <c>max-width: 300px</c> and <c>margin: 0 20px</c>, the usual shape of a column of text, a block in
/// 400px was 260px wide. Each block here has those margins in a block 400px wide, and every width is
/// Chromium's.
/// </remarks>
public sealed class WidthLimitMarginTests
{
    /// <summary>
    /// A limit between the width without the margins and the one with them, 360px and 400px, matters too:
    /// a minimum of 380px widens the block, and a maximum does nothing. The block was 360px wide with that
    /// minimum, and 340px with that maximum.
    /// </summary>
    [Theory]
    [InlineData("max-width:300px", 300)]
    [InlineData("max-width:380px", 360)]
    [InlineData("max-width:50%", 200)]
    [InlineData("max-width:calc(100% - 100px)", 300)]
    [InlineData("max-width:300px;padding-left:10px", 310)]
    [InlineData("max-width:300px;padding-left:10px;box-sizing:border-box", 300)]
    [InlineData("min-width:300px", 360)]
    [InlineData("min-width:380px", 380)]
    [InlineData("min-width:500px", 500)]
    [InlineData("min-width:380px;max-width:100px", 380)]
    [InlineData("max-width:none", 360)]
    [InlineData("max-width:300px;overflow:hidden", 300)]
    public void The_Limits_Hold_A_Block_Without_Its_Margins(string style, float width)
    {
        var page = new LayoutTestPage("400px");
        var block = Styled(page.Block, "margin-left:20px;margin-right:20px;" + style);
        page.Layout();

        Assert.Equal(20, block.Location.X, 1);
        Assert.Equal(width, block.Size.Width, 1);
    }

    /// <summary>
    /// Margins that leave the block no room still leave it its border and padding, as the width of its
    /// content is not negative (CSS2.1 §10.2). With 250px on either side it was -100px wide.
    /// </summary>
    [Theory]
    [InlineData("", 0)]
    [InlineData("padding:0 5px", 10)]
    [InlineData("padding:0 5px;border-left-width:3px;border-left-style:solid", 13)]
    [InlineData("padding:0 5px;overflow:hidden", 10)]
    [InlineData("padding:0 5px;min-width:20px", 30)]
    [InlineData("padding:0 5px;max-width:2px;box-sizing:border-box", 10)]
    public void Margins_Leave_A_Block_Its_Border_And_Padding(string style, float width)
    {
        var page = new LayoutTestPage("400px");
        page.Add($"<div id='x' style='margin:0 250px;{style}'>w</div>");
        page.Layout();

        Assert.Equal(width, page["x"].Size.Width, 1);
    }

    /// <summary>
    /// A replaced block doesn't fill its containing block, so its margins take nothing off it: a 40px wide
    /// canvas stays that wide. It was 0px wide.
    /// </summary>
    [Theory]
    [InlineData("", 40)]
    [InlineData("min-width:100px", 100)]
    [InlineData("max-width:30px", 30)]
    public void A_Replaced_Block_Keeps_Its_Width_Beside_Its_Margins(string style, float width)
    {
        var page = new LayoutTestPage("400px");
        var canvas = Styled(page.Block, "margin-left:20px;margin-right:20px;" + style);
        canvas.IntrinsicReplacedSize = new SizeF(40, 20);
        page.Layout();

        Assert.Equal(width, canvas.Size.Width, 1);
        Assert.Equal(width / 2, canvas.ActualBottom - canvas.Location.Y, 1);
    }
}
