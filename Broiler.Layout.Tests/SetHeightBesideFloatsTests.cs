using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box that establishes a formatting context is fitted beside floats by the height it is given.
/// </summary>
/// <remarks>
/// <para>
/// CSS2.1 §9.5: its border box must not overlap the margin box of a float. It was fitted as if it
/// were one line tall, whatever its <c>height</c>: a taller one could lie over a float that starts
/// further down, and a lower one passed over a gap it fits.
/// </para>
/// <para>
/// The boxes here have <c>overflow: hidden</c> and are in a block 200px wide at the page's top left,
/// after floats. Each place is where Chromium puts the box.
/// </para>
/// </remarks>
public sealed class SetHeightBesideFloatsTests
{
    private readonly LayoutTestPage _page = new("200px");

    /// <summary>
    /// Beside a 20px tall float there are 90px of room, but 20px down an 80px float starts there. A
    /// box 30px wide and 60px tall goes below that one, 50px down. It went to the top, over it.
    /// </summary>
    [Theory]
    [InlineData("60px", "0px", "content-box")]
    [InlineData("40px", "10px", "content-box")]
    [InlineData("60px", "10px", "border-box")]
    public void A_Tall_Box_Goes_Below_A_Float_It_Would_Reach(string height, string padding, string sizing)
    {
        FloatsWithRoomForOneLine();

        AssertAt(110, 50, 60, 30, box =>
        {
            box.Height = height;
            box.PaddingTop = box.PaddingBottom = padding;
            box.BoxSizing = sizing;
        });
    }

    /// <summary>
    /// A 10px tall box fits in the 10px beside the first float, above the others. It went below all
    /// of them, 80px down, for want of the 16px of a line.
    /// </summary>
    [Fact]
    public void A_Low_Box_Takes_A_Gap_It_Fits()
    {
        Float(_page.Block, CssConstants.Left, 100, 10);
        Float(_page.Block, CssConstants.Left, 120, 70);
        Float(_page.Block, CssConstants.Right, 40, 70);
        Float(_page.Block, CssConstants.Left, 30, 20);

        AssertAt(100, 0, 10, 60, box => box.Height = "10px");
    }

    /// <summary>
    /// Control, which passes before and after: a box as tall as its one line goes beside the 20px
    /// tall float, above the other.
    /// </summary>
    [Fact]
    public void Control_A_Box_One_Line_Tall_Goes_Beside_The_First_Float()
    {
        FloatsWithRoomForOneLine();

        AssertAt(110, 0, 16, 30, box => Words(box, "a"));
    }

    /// <summary>Floats that leave 90px beside them for the first 20px, and 10px for the next 30.</summary>
    private void FloatsWithRoomForOneLine()
    {
        Float(_page.Block, CssConstants.Left, 110, 20);
        Float(_page.Block, CssConstants.Left, 110, 50);
        Float(_page.Block, CssConstants.Left, 80, 30);
    }

    private void AssertAt(float x, float y, float height, int width, Action<CssBox> style)
    {
        var box = Box(_page.Block, b =>
        {
            b.Overflow = CssConstants.Hidden;
            b.Width = width + "px";
            style(b);
        });
        _page.Layout();

        Assert.Equal((x, y), (box.Location.X, box.Location.Y));
        Assert.Equal(height, box.ActualBottom - box.Location.Y, 1);
    }
}
