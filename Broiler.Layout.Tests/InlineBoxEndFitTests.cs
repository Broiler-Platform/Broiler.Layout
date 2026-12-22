namespace Broiler.Layout.Tests;

/// <summary>
/// What an inline box ends with, its right padding, border and margin, has to fit on the line with the last
/// thing in it.
/// </summary>
/// <remarks>
/// It was left out where a line may break after that thing, an inline-block, a hyphen or a space that ends the
/// block, and ran out of the block. Every width here is where Chromium makes one line of two.
/// </remarks>
public sealed class InlineBoxEndFitTests
{
    private static float Height(int width, string content)
    {
        var page = new LayoutTestPage($"{width}px");
        page.Add($"<div id='x'>{content}</div>");
        page.Layout();
        return page["x"].Size.Height;
    }

    /// <summary>
    /// After "w ", a box with 5px of right padding around a 10px canvas takes 31px: in 30px the canvas goes to
    /// the next line. It stayed on the first from 26px on.
    /// </summary>
    [Theory]
    [InlineData("w <b style='padding-right:5px'><canvas width='10' height='5'/></b>", 31)]
    [InlineData("w <b style='padding-right:5px'><div style='display:inline-block;width:10px;height:5px'/></b>", 31)]
    [InlineData("w <b style='margin-right:3px'><i style='margin-right:2px'><canvas width='10' height='5'/></i></b>", 31)]
    [InlineData("w <b style='margin-right:-5px'><canvas width='10' height='5'/></b>", 21)]
    [InlineData("<b style='padding-right:5px'>w w </b>", 29)]
    [InlineData("<b style='padding-right:5px'>w w-</b>", 37)]
    [InlineData("<b style='padding-right:5px'>w w</b>", 29)]
    public void The_End_Of_A_Box_Fits_On_Its_Last_Line(string content, int width)
    {
        Assert.Equal(16, Height(width, content), 1);
        Assert.Equal(32, Height(width - 1, content), 1);
    }

    /// <summary>
    /// Control, which passes before and after: with more after the box, browsers break at the space in it,
    /// before its end.
    /// </summary>
    [Fact]
    public void Control_A_Line_Breaks_At_A_Space_Before_The_End_Of_A_Box()
    {
        Assert.Equal(32, Height(24, "<b style='padding-right:5px'>w w </b>w"), 1);
        Assert.Equal(48, Height(23, "<b style='padding-right:5px'>w w </b>w"), 1);
    }
}
