using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box with <c>clear</c> goes below the floats before it above the top of the page as well.
/// </summary>
/// <remarks>
/// Clearance took 0 for there being no float to clear, and that is the top of the page. Above it,
/// where pages keep what they hide, as with <c>top: -9999px</c>, <c>clear</c> did nothing. The block
/// here is 200px wide and absolutely positioned at a given height, and holds a 50×100px left float,
/// if any, and then a 5px tall box with <c>clear: both</c>.
/// </remarks>
public sealed class ClearanceAboveThePageTests
{
    private readonly LayoutTestPage _page = new("200px");

    /// <summary>
    /// The box starts at the bottom of the float, 100px down, wherever the block is. It started at
    /// the block's top where the float ends above the page.
    /// </summary>
    [Theory]
    [InlineData(-500)]
    [InlineData(-100)]
    [InlineData(-60)] // a control: the float ends 40px below the page's top
    [InlineData(300)] // a control
    public void Clear_Goes_Below_A_Float_Wherever_It_Is(int blockTop)
    {
        Assert.Equal(blockTop + 100, TopOfClearedBox(blockTop, block => Float(block, CssConstants.Left, 50, 100)));
    }

    /// <summary>
    /// With no float to clear, the box stays at the block's top. Nor does it clear one that layout
    /// gave no place, which stands at the page's origin: here one left inline-level, where CSS2.1
    /// §9.7 makes a float a block.
    /// </summary>
    [Theory]
    [InlineData(-500, false)]
    [InlineData(-500, true)]
    [InlineData(300, false)]
    [InlineData(300, true)]
    public void Control_Clear_Stays_With_No_Float_To_Clear(int blockTop, bool withoutPlace)
    {
        Assert.Equal(blockTop, TopOfClearedBox(blockTop, block =>
        {
            if (withoutPlace)
                Box(block, box => { box.Display = CssConstants.Inline; box.Float = CssConstants.Left; });
        }));
    }

    /// <summary>
    /// Control: an empty float placed at the page's very origin is cleared, with its 20px bottom
    /// margin.
    /// </summary>
    [Fact]
    public void Control_Clear_Goes_Below_The_Margin_Of_An_Empty_Float_At_The_Origin()
    {
        Assert.Equal(20, TopOfClearedBox(0, block => Float(block, CssConstants.Left, 0, 0, box => box.MarginBottom = "20px")));
    }

    private float TopOfClearedBox(int blockTop, Action<CssBox> before)
    {
        _page.Block.Position = CssConstants.Absolute;
        _page.Block.Left = "0px";
        _page.Block.Top = blockTop + "px";
        before(_page.Block);
        var cleared = Box(_page.Block, box => { box.Clear = "both"; box.Height = "5px"; });

        _page.Layout();
        return cleared.Location.Y;
    }
}
