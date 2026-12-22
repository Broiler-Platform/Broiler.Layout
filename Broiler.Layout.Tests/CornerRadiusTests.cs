using System.Drawing;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A corner radius may be a math function, with spaces and a slash in it.
/// </summary>
/// <remarks>
/// <c>border-radius</c> was taken apart at every space and at the first slash, and a radius of one corner at its
/// first space. So <c>calc(1rem + 4px)</c> was three radii, none of them a length, and rounded nothing. The font size
/// is 16px here, and the box 100px wide. Chromium has these radii.
/// </remarks>
public sealed class CornerRadiusTests
{
    /// <summary>The radii are from the top left corner clockwise.</summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", 20, 20, 20, 20)]
    [InlineData("calc((1rem + 4px) / 2)", 10, 10, 10, 10)]
    [InlineData("calc(50% - 1rem)", 34, 34, 34, 34)]
    [InlineData("1rem calc(2rem + 4px)", 16, 36, 16, 36)]
    [InlineData("calc(1rem + 4px) 2rem max(3rem, 4px)", 20, 32, 48, 32)]
    [InlineData("min(1rem, 50%) max(2rem, 5%)", 16, 32, 16, 32)]
    [InlineData("calc(1rem + 4px) 2rem / calc(3rem + 4px)", 20, 32, 20, 32)]
    [InlineData("calc((1rem + 4px) / 2) / 3rem", 10, 10, 10, 10)]
    // Controls, which pass before and after.
    [InlineData("1rem", 16, 16, 16, 16)]
    [InlineData("1rem  2rem\t3rem\n4rem", 16, 32, 48, 64)]
    [InlineData("1rem / 2rem", 16, 16, 16, 16)]
    public void Each_Corner_Has_Its_Radius(string radius, double nw, double ne, double se, double sw)
    {
        var box = Lay(radius);

        Assert.Equal([nw, ne, se, sw], [box.ActualCornerNw, box.ActualCornerNe, box.ActualCornerSe, box.ActualCornerSw]);
    }

    /// <summary>The radius of one corner may have a second value, for its height, and either may be a function.</summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", 20)]
    [InlineData("calc(1rem + 4px) 2rem", 20)]
    [InlineData("1rem calc(1rem + 4px)", 16)]
    public void A_Corner_By_Itself(string radius, double expected)
    {
        var page = new LayoutTestPage("600px");

        Assert.Equal(expected, Box(page.Block, box => box.CornerNwRadius = radius).ActualCornerNw, 3);
    }

    /// <summary>Paint reads the height of a corner from behind the width.</summary>
    [Fact]
    public void A_Corner_Has_Its_Height_From_Behind_The_Slash()
    {
        var box = Lay("calc(1rem + 4px) 2rem / calc((3rem + 4px) / 2)");

        Assert.Equal("calc(1rem + 4px) calc((3rem + 4px) / 2)", box.CornerNwRadius);
        Assert.Equal("2rem calc((3rem + 4px) / 2)", box.CornerNeRadius);
    }

    /// <summary>Of a function, each length gets the <c>zoom</c> of the box, and a percentage has it already.</summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", 40)]
    [InlineData("calc(50% - 1rem)", 18)]
    public void A_Function_Is_Zoomed(string radius, double expected)
    {
        NativeZoom.Enabled = true;
        try
        {
            var page = new LayoutTestPage("600px");
            var box = Box(page.Block, box => { box.Size = new SizeF(100, 100); box.Zoom = "2"; box.CornerNwRadius = radius; });

            Assert.Equal(expected, box.ActualCornerNw, 3);
        }
        finally
        {
            NativeZoom.Enabled = false;
        }
    }

    private static CssBox Lay(string radius)
    {
        var page = new LayoutTestPage("600px");
        var box = Box(page.Block, box => { box.Width = box.Height = "100px"; box.CornerRadius = radius; });
        page.Layout();
        return box;
    }
}
