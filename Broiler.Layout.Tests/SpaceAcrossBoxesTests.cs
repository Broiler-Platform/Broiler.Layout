namespace Broiler.Layout.Tests;

/// <summary>
/// White space collapses to one space, whatever boxes it is in: between a box that ends with a space and one
/// that begins with one there is one space (CSS Text 3 §4.1.1).
/// </summary>
/// <remarks>
/// The flow put both on the line, and what comes after them stood 8px too far right, in a font whose spaces
/// are 8px wide. Every place here is Chromium's.
/// </remarks>
public sealed class SpaceAcrossBoxesTests
{
    [Theory]
    [InlineData("<b>www </b><canvas id='x' width='20' height='5'/>", 32)]
    [InlineData("<b>www </b> <canvas id='x' width='20' height='5'/>", 32)]
    [InlineData("<b>www </b><i> <canvas id='x' width='20' height='5'/></i>", 32)]
    [InlineData("<b>www </b> <i> </i> <canvas id='x' width='20' height='5'/>", 32)]
    [InlineData("<b>www </b><i> www</i><canvas id='x' width='20' height='5'/>", 56)]
    [InlineData("<b> </b> <canvas id='x' width='20' height='5'/>", 0)]
    public void There_Is_One_Space_Between_Two_Boxes(string markup, float left)
    {
        var page = new LayoutTestPage("400px");
        page.Add(markup);
        page.Layout();

        Assert.Equal(left, page["x"].Location.X, 1);
    }
}
