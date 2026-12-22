using Broiler.Layout.Engine;
using Broiler.Layout.IR;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A corner radius can be a calculation, by itself and beside others: the spaces in
/// <c>calc(1rem + 4px)</c> do not end it, and the slash in <c>calc(3rem / 2)</c> does not begin the
/// vertical radii.
/// </summary>
/// <remarks>
/// <para>
/// <c>border-radius</c> was split at every space and cut at the first slash, inside parentheses too,
/// and the radius of a corner at its first space. What was left was no length, so the corners were
/// square. In Bootstrap those inside a card are <c>calc(0.375rem - 1px)</c>.
/// </para>
/// <para>
/// Each box is 200px wide and 100px tall, and its font 16px. The radii are Chromium's.
/// </para>
/// </remarks>
public sealed class CornerRadiusCalculationTests
{
    /// <summary>
    /// One to four values go clockwise from the top left, with calculations as with plain lengths.
    /// These are the horizontal radii; the vertical ones behind a slash do not change them.
    /// </summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", 20, 20, 20, 20)]
    [InlineData("max(10px, 1.5em)", 24, 24, 24, 24)]
    [InlineData("calc(1rem + 4px) max(10px, 1.5em)", 20, 24, 20, 24)]
    [InlineData("5px calc(1rem + 4px) max(10px, 1.5em)", 5, 20, 24, 20)]
    [InlineData("1px calc(1rem + 4px) 3px max(10px, 1.5em)", 1, 20, 3, 24)]
    [InlineData("calc(0.375rem - 1px) calc(0.375rem - 1px) 0 0", 5, 5, 0, 0)]
    [InlineData("\n  5px\n\tcalc(1rem\n + 4px)\n", 5, 20, 5, 20)]
    [InlineData("calc(0.375rem - 1px) calc(0.375rem - 1px)0 0", 5, 5, 0, 0)]
    [InlineData("calc(1rem + 4px)max(10px, 1.5em)", 20, 24, 20, 24)]
    [InlineData("calc(1rem + 4px) / 10px", 20, 20, 20, 20)]
    [InlineData("10px / calc(1rem + 4px)", 10, 10, 10, 10)]
    [InlineData("calc(3rem / 2) 6px/calc(1rem / 2) 3px", 24, 6, 24, 6)]
    // Without a calculation, as before.
    [InlineData("5px 60px 10px", 5, 60, 10, 60)]
    [InlineData("75px 1em / 50px", 75, 16, 75, 16)]
    public void The_Shorthand_Gives_Each_Corner_Its_Radius(string value, double topLeft, double topRight,
        double bottomRight, double bottomLeft)
    {
        var box = LaidOutBox("border-radius", value);

        AssertRadii([topLeft, topRight, bottomRight, bottomLeft], box);
    }

    /// <summary>
    /// The paint walker takes the vertical radius from the text of a corner, so that has to hold both
    /// values in one piece each.
    /// </summary>
    [Fact]
    public void Each_Corner_Keeps_The_Pair_A_Slash_Gives_It()
    {
        var box = LaidOutBox("border-radius", "calc(1rem + 4px) 6px / max(10px, 1.5em) calc(1rem / 2) 3px");

        var style = ComputedStyleBuilder.FromBox(box);
        Assert.Equal("calc(1rem + 4px) max(10px, 1.5em)", style.CornerNwRadiusRaw);
        Assert.Equal("6px calc(1rem / 2)", style.CornerNeRadiusRaw);
        Assert.Equal("calc(1rem + 4px) 3px", style.CornerSeRadiusRaw);
        Assert.Equal("6px calc(1rem / 2)", style.CornerSwRadiusRaw);
        AssertRadii([20, 6, 20, 6], box);
    }

    /// <summary>A single corner takes one value, or a horizontal and a vertical one.</summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", 20)]
    [InlineData("max(10px, 1.5em)", 24)]
    [InlineData("calc(1rem + 4px) max(10px, 1.5em)", 20)]
    [InlineData("calc(1rem + 4px) 10px", 20)]
    [InlineData("10px calc(1rem + 4px)", 10)]
    [InlineData("75px\n50px", 75)]
    public void A_Corner_Takes_One_Value_Or_Two(string value, double expected)
    {
        AssertRadii([expected, 0, 0, 0], LaidOutBox("border-top-left-radius", value));
        AssertRadii([0, expected, 0, 0], LaidOutBox("border-top-right-radius", value));
        AssertRadii([0, 0, expected, 0], LaidOutBox("border-bottom-right-radius", value));
        AssertRadii([0, 0, 0, expected], LaidOutBox("border-bottom-left-radius", value));
    }

    /// <summary>A percentage of a horizontal radius is one of the box's width, inside a calculation too.</summary>
    [Theory]
    [InlineData("calc(10% + 4px)", 24)]
    [InlineData("calc(1rem + 4px + 10%) 50%", 40)]
    [InlineData("max(10%, 16px)", 20)]
    [InlineData("min(10%, 16px)", 16)]
    public void A_Percentage_Counts_Against_The_Width(string value, double expected)
    {
        AssertRadii([expected, 0, 0, 0], LaidOutBox("border-top-left-radius", value));
    }

    /// <summary>A calculation that comes out below 0 counts as 0 (CSS Values 4 §10.12), and leaves the corner square.</summary>
    [Theory]
    [InlineData("calc(4px - 1rem)")]
    [InlineData("calc(10% - 2rem)")]
    public void A_Negative_Radius_Is_None(string value)
    {
        var box = LaidOutBox("border-radius", value);

        AssertRadii([0, 0, 0, 0], box);
        Assert.False(box.IsRounded);
    }

    private static CssBox LaidOutBox(string property, string value)
    {
        var page = new LayoutTestPage("1000px");
        var box = Box(page.Block, box =>
        {
            box.Width = "200px";
            box.Height = "100px";
            CssUtils.SetPropertyValue(box, property, value);
        });
        page.Layout();
        return box;
    }

    /// <summary>The horizontal radii, clockwise from the top left.</summary>
    private static void AssertRadii(double[] expected, CssBox box)
    {
        double[] actual = [box.ActualCornerNw, box.ActualCornerNe, box.ActualCornerSe, box.ActualCornerSw];
        Assert.Equal(expected, actual.Select(static radius => Math.Round(radius, 3)));
    }
}
