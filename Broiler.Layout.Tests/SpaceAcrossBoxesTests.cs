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

    /// <summary>
    /// A positioned box is on the line it follows, after either space, unless an inline box that begins there goes
    /// to the next line with it. White space in that box keeps both on the line, though it takes no room.
    /// </summary>
    [Theory]
    [InlineData("<b> *</b>wwwwwwwwww", 128, 0)]
    [InlineData("<b><i> *</i></b>wwwwwwwwww", 128, 0)]
    [InlineData("<b style='padding-left:5px'> *</b>wwwwwwwwww", 133, 0)]
    [InlineData("<b> *</b><canvas width='80' height='5'/>", 128, 0)]
    [InlineData("<b> <i>*</i></b>wwwwwwwwww", 0, 16)]
    [InlineData("<b>* </b>wwwwwwwwww", 0, 16)]
    [InlineData("<b> </b>* wwwwwwwwww", 0, 16)]
    [InlineData("<b style='padding-left:5px'> <i>*wwwwwwwwww</i></b>", 5, 16)]
    [InlineData("<b style='padding-left:30px'> <i>*wwwwwwwwww</i></b>", 30, 16)]
    [InlineData("www <b style='padding-left:30px'> <i>*wwwwwwwwww</i></b>", 0, 16)]
    [InlineData("<b> *</b>w", 136, 0)]
    public void A_Positioned_Box_After_Two_Spaces_Is_On_Its_Line(string markup, float left, float top)
    {
        var page = new LayoutTestPage("160px");
        page.Add("ww ww ww ww wwww " + markup.Replace("*", "<i id='x' style='position:absolute;width:20px;height:10px'/>"));
        page.Layout();

        Assert.Equal(left, page["x"].Location.X, 1);
        Assert.Equal(top, page["x"].Location.Y, 1);
    }
}
