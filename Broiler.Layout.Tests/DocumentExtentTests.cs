using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// How far the document reaches, as the host reads it (<see cref="ILayoutEnvironment.ActualSize"/>): not to the end of a box that is
/// not generated, nor of one that is fixed in the window.
/// </summary>
public sealed class DocumentExtentTests
{
    /// <summary>
    /// A box with <c>display: none</c> after one of 30px has no size, and the document ends with the 30px. It ended with the hidden
    /// box: that had its <c>height</c>, and out of the flow it was laid out with all that is in it.
    /// </summary>
    [Theory]
    [InlineData("height:2000px")]
    [InlineData("float:left;width:50px;height:2000px")]
    [InlineData("position:absolute;top:900px;width:50px;height:2000px")]
    [InlineData("position:absolute;left:1500px;width:50px;height:20px")]
    [InlineData("position:absolute")]
    public void A_Box_That_Is_Not_Generated_Is_Not_In_It(string style)
    {
        var page = new LayoutTestPage("800px");
        Styled(page.Block, "height:30px");
        var hidden = Styled(page.Block, "display:none;" + style);
        Styled(hidden, "height:3000px");
        page.Layout();

        Assert.Equal(new SizeF(1024, 30), page.Root.LayoutEnvironment.ActualSize);
        Assert.Equal("0,30,0,0", Boxes(hidden));
    }

    /// <summary>It has its size again when it is shown, and none after it is hidden once more.</summary>
    [Fact]
    public void A_Box_Can_Be_Shown_And_Hidden()
    {
        var page = new LayoutTestPage("800px");
        Styled(page.Block, "height:30px");
        var box = Styled(page.Block, "width:50px;height:40px");

        foreach (string display in new[] { CssConstants.Block, CssConstants.None, CssConstants.Block, CssConstants.None })
        {
            box.Display = display;
            page.Root.LayoutEnvironment.ActualSize = SizeF.Empty;
            page.Layout();

            int height = display == CssConstants.Block ? 40 : 0;
            Assert.Equal((height, 30 + height), ((int)box.Size.Height, (int)page.Root.LayoutEnvironment.ActualSize.Height));
        }
    }

    /// <summary>
    /// The items of a grid are noted once they are in their areas. Those of one in a fixed box were, too, whether that is the grid
    /// itself or a box around it.
    /// </summary>
    [Theory]
    [InlineData("position:fixed;top:0;left:1000px;display:grid", "")]
    [InlineData("position:fixed;top:0;left:1000px", "display:grid")]
    public void A_Grid_In_The_Window_Is_Not_In_It(string outer, string inner)
    {
        var page = new LayoutTestPage("800px");
        Styled(page.Block, "height:30px");
        Styled(Styled(Styled(page.Block, outer), inner), "width:500px;height:2000px");
        page.Layout();

        Assert.Equal(new SizeF(1024, 30), page.Root.LayoutEnvironment.ActualSize);
    }
}
