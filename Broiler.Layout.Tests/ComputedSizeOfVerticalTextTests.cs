using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;
using Xunit;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The computed style of a box has its width and its height as they are on the page. Vertical text is laid out on its side, and
/// its style had the sizes of that layout, the width as the height.
/// </summary>
public sealed class ComputedSizeOfVerticalTextTests
{
    [Theory]
    [InlineData("horizontal-tb", "width:130px;height:28px")]
    [InlineData("vertical-rl", "width:130px;height:28px")]
    [InlineData("vertical-lr", "width:130px;height:28px")]
    [InlineData("sideways-lr", "width:130px;height:28px")]
    [InlineData("horizontal-tb", "inline-size:130px;block-size:28px")]
    [InlineData("vertical-rl", "inline-size:28px;block-size:130px")]
    public void It_Is_The_One_On_The_Page(string writingMode, string size)
    {
        var page = new LayoutTestPage("320px");
        var box = Styled(page.Block, $"writing-mode:{writingMode};{size}");
        var inner = Styled(box, $"writing-mode:{writingMode};{size}");
        page.Layout();

        foreach (var each in new CssBox[] { box, inner })
        {
            var style = ComputedStyleBuilder.FromBox(each);
            Assert.Equal(("130px", "28px"), (style.Width, style.Height));
            Assert.Equal((130, 28), (style.ActualWidth, style.ActualHeight));
            Assert.Equal((130, 28), (each.Size.Width, each.Size.Height));
        }
    }
}
