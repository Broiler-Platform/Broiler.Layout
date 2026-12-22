namespace Broiler.Layout.Tests;

/// <summary>
/// Text that does not wrap is as wide in the min-content width as it is, with what is joined to it (CSS
/// Text 3 §5.1): a space is a break where the box it is in wraps, and the edge of a box or an inline-block
/// where the innermost box around both sides does.
/// </summary>
/// <remarks>
/// Such text was measured by its widest word: a table cell with <c>white-space: nowrap</c> holding "www www"
/// was 24px wide in a table with no room, and the text ran out of it. Every width here is Chromium's.
/// </remarks>
public sealed class NoWrapMinContentTests
{
    private static float MinContent(string markup)
    {
        var page = new LayoutTestPage("400px");
        page.Add($"<div id='x' style='width:min-content'>{markup}</div>");
        page.Layout();
        return page["x"].Size.Width;
    }

    [Theory]
    [InlineData("float:left;white-space:nowrap", "www www")]
    [InlineData("display:inline-block;white-space:nowrap", "www www")]
    [InlineData("float:left;white-space:nowrap", "<div>www www</div><div>wwww</div>")]
    [InlineData("float:left;white-space:pre", "www www")]
    [InlineData("float:left;white-space:pre", "www www\nwww")]
    public void A_Box_Has_Room_For_Text_That_Does_Not_Wrap(string style, string content)
    {
        var page = new LayoutTestPage("20px");
        page.Add($"<div id='x' style='{style}'>{content}</div>");
        page.Add($"<table><tr><td id='y' style='{style.Split(';')[1]}'>{content}</td></tr></table>");
        page.Layout();

        Assert.Equal(56, page["x"].Size.Width, 1);
        Assert.Equal(56, page["y"].Size.Width, 1);
    }

    /// <summary>Lines break around a box that does not wrap at the spaces outside it, and not at those in it.</summary>
    [Theory]
    [InlineData("<b style='white-space:nowrap'>www www</b>", 56)]
    [InlineData("w <b style='white-space:nowrap'>www www</b> w", 56)]
    [InlineData("w<b style='white-space:nowrap'>www www</b>w", 72)]
    [InlineData("w<b style='white-space:nowrap'> www</b>", 40)]
    [InlineData("<b style='white-space:nowrap'>www </b>w", 40)]
    [InlineData("<b style='white-space:nowrap'>www </b> w", 24)]
    [InlineData("<b style='white-space:nowrap'>www www</b> <b style='white-space:nowrap'>www</b>", 56)]
    [InlineData("<b style='white-space:nowrap'>www </b><b style='white-space:nowrap'>www</b>", 56)]
    [InlineData("<b style='white-space:nowrap;margin:0 5px'>www www</b>", 66)]
    [InlineData("<b style='white-space:nowrap'>www <i style='margin:0 5px'>www</i> www</b>", 98)]
    [InlineData("<b style='white-space:nowrap'>www <i style='white-space:normal'>w w</i></b> w", 40)]
    public void A_Line_Breaks_At_The_Spaces_Around_It(string markup, float width) =>
        Assert.Equal(width, MinContent(markup), 1);

    /// <summary>An inline-block is a break to the box around it, and none in one that does not wrap.</summary>
    [Theory]
    [InlineData("<b style='white-space:nowrap'>www <canvas width='20' height='5'/> w</b>", 68)]
    [InlineData("<b style='white-space:nowrap'><canvas width='20' height='5'/><canvas width='20' height='5'/></b>", 40)]
    [InlineData("<b style='white-space:nowrap'>www<canvas width='20' height='5'/></b>w", 44)]
    [InlineData("<b style='white-space:nowrap'>www </b><canvas width='20' height='5'/>", 52)]
    [InlineData("<canvas width='20' height='5'/><b style='white-space:nowrap'> www</b>", 24)]
    public void An_Atomic_Inline_In_It_Is_No_Break(string markup, float width) =>
        Assert.Equal(width, MinContent(markup), 1);
}
