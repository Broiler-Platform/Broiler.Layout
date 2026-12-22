using Broiler.CSS;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box is measured by itself, and adds its outer width to the line it is on, or to the widths of the box
/// around it where it takes lines of its own (CSS Sizing 3 §5.2).
/// </summary>
/// <remarks>
/// Its widths were counted as part of a line running through all the boxes around it, and a float and a
/// positioned box measured what is in them in another way than an inline-block or a table cell. Every width
/// here is Chromium's.
/// </remarks>
public sealed class OuterWidthContributionTests
{
    /// <summary>Each content in a float, an inline-block, a positioned box and a table cell.</summary>
    private static void AssertWidth(float width, string content)
    {
        foreach (string style in new[] { "float:left", "display:inline-block", "position:absolute" })
            Assert.Equal(width, Width($"<div id='x' style='{style}'>{content}</div>"), 1);

        Assert.Equal(width, Width($"<table><tr><td id='x'>{content}</td></tr></table>"), 1);

        float Width(string markup)
        {
            var page = new LayoutTestPage("400px");
            page.Add(markup);
            page.Layout();
            return page["x"].Size.Width;
        }
    }

    /// <summary>
    /// The width of a box is the one its <c>box-sizing</c> says it has. With <c>border-box</c> its padding
    /// was added to it.
    /// </summary>
    [Theory]
    [InlineData("width:130px;padding:0 10px", 150)]
    [InlineData("width:130px;padding:0 10px;box-sizing:border-box", 130)]
    [InlineData("width:130px;padding:0 10px;box-sizing:border-box;margin:0 5px", 140)]
    [InlineData("float:left;width:130px;padding:0 10px;box-sizing:border-box", 130)]
    [InlineData("width:0", 0)]
    [InlineData("line-height:20px;width:2lh", 40)]
    [InlineData("width:3ch", 24)]
    public void A_Width_Of_Its_Own_Counts_As_Far_As_It_Goes(string style, float width) =>
        AssertWidth(width, $"<div style='{style}'>wwww</div>");

    /// <summary>
    /// A keyword asks for a width of the content, whatever room there is. A float with one counted for
    /// nothing.
    /// </summary>
    [Theory]
    [InlineData("width:min-content", 24)]
    [InlineData("width:max-content", 40)]
    [InlineData("width:fit-content", 40)]
    [InlineData("float:left;width:min-content", 24)]
    [InlineData("float:left;width:max-content", 40)]
    [InlineData("float:left;width:fit-content", 40)]
    public void A_Keyword_Counts_As_The_Width_Of_The_Content(string style, float width) =>
        AssertWidth(width, $"<div style='{style}'>www w</div>");

    /// <summary>
    /// A cell with no room beyond its minimum is as wide as the keyword says at least.
    /// </summary>
    [Theory]
    [InlineData("float:left;width:min-content", 24)]
    [InlineData("float:left;width:fit-content", 24)]
    [InlineData("float:left;width:max-content", 40)]
    public void A_Keyword_Counts_In_The_Minimum(string style, float width)
    {
        var page = new LayoutTestPage("0px");
        page.Add($"<table><tr><td id='x'><div style='{style}'>www w</div></td></tr></table>");
        page.Layout();

        Assert.Equal(width, page["x"].Size.Width, 1);
    }

    /// <summary>An inline-block and a flex box on a line are as wide as a keyword says too. They were 0px wide.</summary>
    [Theory]
    [InlineData("width:min-content", "400px", 24)]
    [InlineData("width:max-content", "30px", 40)]
    [InlineData("width:fit-content", "30px", 30)]
    [InlineData("width:fit-content", "400px", 40)]
    public void A_Keyword_Is_The_Width_Of_A_Box_On_A_Line(string style, string room, float width)
    {
        foreach (string display in new[] { "inline-block", "inline-flex" })
        {
            var page = new LayoutTestPage(room);
            page.Add($"<div id='x' style='display:{display};{style}'><div>www w</div></div>");
            page.Layout();

            Assert.Equal(width, page["x"].Size.Width, 1);
        }
    }

    /// <summary>
    /// The <c>min-width</c> of a flex item that asks for the width of its content is that, however narrow its own
    /// <c>width</c> is.
    /// </summary>
    [Theory]
    [InlineData("width:0;min-width:min-content", 24)]
    [InlineData("width:0;min-width:max-content", 40)]
    [InlineData("width:10px;min-width:min-content", 24)]
    public void A_Minimum_Of_The_Content_Leaves_Out_The_Width_Of_The_Box(string style, float width)
    {
        var page = new LayoutTestPage("400px");
        page.Add($"<div style='display:flex'><div id='x' style='flex-shrink:0;{style}'>www w</div></div>");
        page.Layout();

        Assert.Equal(width, page["x"].Size.Width, 1);
    }

    /// <summary>
    /// Floats are side by side, whatever is in them, and below a block before them; and an inline-block is
    /// beside the text before it.
    /// </summary>
    [Theory]
    [InlineData("<div style='float:left'><div>www</div></div><div style='float:left'><div>ww</div></div>", 40)]
    [InlineData("<div>wwww</div><div style='float:left'>www</div>", 32)]
    [InlineData("<div style='float:left'>www</div><div>wwww</div>", 32)]
    [InlineData("www<div style='display:inline-block'><div>ww</div></div>", 40)]
    [InlineData("<div style='white-space:nowrap'><div>www</div><div>ww</div></div>", 24)]
    [InlineData("<div style='white-space:pre'>www w\nww</div>", 40)]
    [InlineData("<div style='display:grid;grid-template-columns:30px 40px'><div>w</div></div>", 70)]
    public void Only_What_Shares_A_Line_Adds_Up(string content, float width) =>
        AssertWidth(width, content);

    /// <summary>
    /// An inline box that ends right after a line break ends on the line that breaks: "www", a line break and
    /// the end of a box with a 20px margin make 44px, and "w" after that a line of its own.
    /// </summary>
    [Fact]
    public void An_Inline_Box_Ends_On_The_Line_Its_Last_Line_Break_Ends()
    {
        var page = new LayoutTestPage("400px");
        page.Add("<div id='x' style='display:inline-block'><b style='margin-right:20px'>www<br/></b>w</div>");
        page.Layout();

        Assert.Equal(44, page["x"].Size.Width, 1);
    }

    /// <summary>
    /// An image that floats and is not there is 0px wide, though one among text keeps some room for it.
    /// </summary>
    [Fact]
    public void A_Floating_Image_Without_A_Source_Has_No_Width()
    {
        var page = new LayoutTestPage("400px");
        page.Add("<img id='x' style='float:left'/>");
        page.Layout();

        Assert.Equal(0, page["x"].Size.Width, 1);
    }

    /// <summary>
    /// The options of a <c>&lt;select&gt;</c> are one below the other, and it is as wide as the widest. On a line it
    /// has them all on one of its own, as before.
    /// </summary>
    [Theory]
    [InlineData("float:left", 72)]
    [InlineData("position:absolute", 72)]
    [InlineData("width:max-content", 72)]
    [InlineData("display:inline-block", 112)]
    public void A_Select_Is_As_Wide_As_Its_Widest_Option(string style, float width)
    {
        var page = new LayoutTestPage("400px");
        page.Add($"<select id='x' style='{style}'><option>ww</option><option>wwww wwww</option><option>www</option></select>");
        page.Layout();

        Assert.Equal(width, page["x"].Size.Width, 1);
    }

    /// <summary>
    /// Text that was never measured, as that in an <c>&lt;object&gt;</c>, takes no room, and the rest of its line
    /// does.
    /// </summary>
    [Fact]
    public void Unmeasured_Text_Leaves_The_Rest_Of_Its_Line_Its_Width()
    {
        var page = new LayoutTestPage("400px");
        page.Add("<div id='x' style='display:inline-block'>www w</div>");
        page.Layout();

        var x = page["x"];
        LayoutTestPage.Words(LayoutTestPage.Box(x, box => box.Display = CssConstants.Inline), " ww ww ");
        x.GetMinMaxWidth(out double min, out double max);

        Assert.Equal(24, min, 1);
        Assert.Equal(40, max, 1);
    }
}
