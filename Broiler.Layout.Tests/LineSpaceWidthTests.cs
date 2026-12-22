namespace Broiler.Layout.Tests;

/// <summary>
/// A box as wide as its content counts the white space on each of its lines as the line has it: one space
/// where there are several, and none at either end (CSS Text 3 §4.1.1, §4.1.3).
/// </summary>
/// <remarks>
/// The measured width took off the space after the last word of the box, on whichever line that was and
/// whatever came after it: a table cell holding "www " and a canvas was a space too narrow for them, and
/// one holding "www www", a line break and "w " a space too narrow for its first line. Every width here is
/// Chromium's.
/// </remarks>
public sealed class LineSpaceWidthTests
{
    private static LayoutTestPage Page(string markup)
    {
        var page = new LayoutTestPage("400px");
        page.Add(markup);
        page.Layout();
        return page;
    }

    /// <summary>A line is measured without the space at its end, whether it is the last or not.</summary>
    [Theory]
    [InlineData("www www ", 56)]
    [InlineData("www www<br/>w ", 56)]
    [InlineData("wwww <br/>w", 32)]
    [InlineData("<b>www</b> <i/>", 24)]
    [InlineData("<b>www </b> ", 24)]
    [InlineData("www <canvas width='20' height='5'/>", 52)]
    [InlineData("<canvas width='20' height='5'/> <canvas width='20' height='5'/> ", 48)]
    [InlineData("<div style='display:inline-block'>www </div><div style='display:inline-block'>www </div>", 48)]
    [InlineData("<b>www </b> <canvas width='20' height='5'/>", 52)]
    [InlineData("<b>www </b> <i> </i><i> www</i>", 56)]
    [InlineData("www <i style='white-space:break-spaces'> </i> www", 72)]
    public void A_Line_Is_As_Wide_As_What_Is_On_It(string content, float width)
    {
        Assert.Equal(width, Page($"<div id='x' style='display:inline-block'>{content}</div>")["x"].Size.Width, 1);
        Assert.Equal(width, Page($"<table><tr><td id='x'>{content}</td></tr></table>")["x"].Size.Width, 1);
    }

    /// <summary>
    /// A float, a positioned box and a <c>max-content</c> one measure the boxes on a line together. Each was
    /// measured for a line of its own, and "www", a box holding "www" and "www" in a float wrapped onto three
    /// lines 24px wide.
    /// </summary>
    [Theory]
    [InlineData("www <b>www</b> www", 88)]
    [InlineData("www<b style='margin:0 5px'>www</b>", 58)]
    [InlineData("<b>www</b> <canvas width='20' height='5'/>", 52)]
    [InlineData("<canvas width='20' height='5'/> <canvas width='20' height='5'/>", 48)]
    [InlineData("www <b>www</b><br/>w", 56)]
    public void A_Box_As_Wide_As_Its_Content_Holds_Its_Line(string content, float width)
    {
        foreach (string style in new[] { "float:left", "position:absolute", "width:max-content", "width:fit-content" })
            Assert.Equal(width, Page($"<div id='x' style='{style}'>{content}</div>")["x"].Size.Width, 1);
    }
}
