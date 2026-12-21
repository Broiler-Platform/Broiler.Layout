using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box with <c>clear</c> goes below the floats of its own block formatting context, and no others.
/// </summary>
/// <remarks>
/// <para>
/// CSS2.1 §9.5.2: <c>clear</c> does not consider floats in other block formatting contexts, and a
/// box with <c>display: none</c> generates none. Clearance counted both, so a box that clears went
/// below a float that sticks out of an <c>overflow: hidden</c> box, which hides it, and below one
/// that is not displayed.
/// </para>
/// <para>
/// Each page here holds a 50×100px left float, in a box 10px tall or by itself, and then a box with
/// <c>clear: both</c>, in a block 200px wide at the page's top left. Each place is where Chromium
/// puts it.
/// </para>
/// </remarks>
public sealed class ClearanceFormattingContextTests
{
    private readonly LayoutTestPage _page = new("200px");

    /// <summary>
    /// After a 10px tall box that establishes a formatting context and holds the float, the box
    /// starts right below it, 10px down. It started below the float, 100px down.
    /// </summary>
    [Theory]
    [InlineData(CssConstants.Block, CssConstants.Hidden)]
    [InlineData("flow-root", CssConstants.Visible)]
    public void Clear_Passes_Over_Floats_In_Another_Formatting_Context(string display, string overflow)
    {
        FloatIn(box => { box.Display = display; box.Overflow = overflow; });

        Assert.Equal(10, TopOfClearedBox());
    }

    /// <summary>
    /// A float that is not displayed, itself or with the box it is in, is not cleared: the box
    /// starts at the top. It started 100px down, as if the float were there.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Clear_Passes_Over_Floats_That_Are_Not_Displayed(bool inHiddenBox)
    {
        if (inHiddenBox)
            FloatIn(box => box.Display = CssConstants.None);
        else
            Float(_page.Block, CssConstants.Left, 50, 100, box => box.Display = CssConstants.None);

        Assert.Equal(0, TopOfClearedBox());
    }

    /// <summary>
    /// Control, which passes before and after: a plain box does not contain its float, and a box
    /// that clears starts below it, 100px down.
    /// </summary>
    [Fact]
    public void Control_Clear_Goes_Below_A_Float_Sticking_Out_Of_A_Plain_Box()
    {
        FloatIn(_ => { });

        Assert.Equal(100, TopOfClearedBox());
    }

    /// <summary>A 10px tall box holding a 50×100px left float.</summary>
    private void FloatIn(Action<CssBox> style)
    {
        var box = Box(_page.Block, b => { b.Height = "10px"; style(b); });
        Float(box, CssConstants.Left, 50, 100);
    }

    private float TopOfClearedBox()
    {
        var cleared = Box(_page.Block, box => { box.Clear = "both"; box.Height = "5px"; });
        _page.Layout();
        return cleared.Location.Y;
    }
}
