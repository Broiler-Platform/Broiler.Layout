namespace Broiler.Layout.Tests;

/// <summary>
/// A box as wide as its content has room for the floats beside the lines they come to: those among text for
/// the text before and after them, and those among blocks for a block that keeps clear of them.
/// </summary>
/// <remarks>
/// In the box tree, the text beside a block is in anonymous blocks, and a float among it between two of them.
/// The line ended there in a float or a table cell: around three 8px characters that float, "ww ww", a line
/// break and "ww ww w", these were 56px wide, where browsers make them 64px wide. Every width here is
/// Chromium's.
/// </remarks>
public sealed class FloatsBesideLinesTests
{
    private const string Two = "<div style='float:left'>ww</div>", Three = "<div style='float:left'>www</div>";

    /// <summary>The width of each kind of box around <paramref name="content"/>.</summary>
    private static void AssertWidth(float width, string content)
    {
        foreach (string style in new[] { "float:left", "display:inline-block", "position:absolute", "width:max-content" })
            Assert.Equal(width, Width($"<div id='x' style='{style}'>{content}</div>"), 1);

        Assert.Equal(width, Width($"<table><tr><td id='x'>{content}</td></tr></table>"), 1);
        Assert.Equal(width, Width($"<div style='display:flex'><div id='x'>{content}</div></div>"), 1);

        float Width(string markup)
        {
            var page = new LayoutTestPage("400px");
            page.Add(markup);
            page.Layout();
            return page["x"].Size.Width;
        }
    }

    /// <summary>A float is beside the line it is on, and beside no other.</summary>
    [Theory]
    [InlineData(Three + "<_>ww <b>ww</b></_><br/><_>ww ww w</_>", 64)]
    [InlineData("<_>www</_><br/>" + Three + "<_>ww <b>ww</b></_>", 64)]
    [InlineData("<div>wwwwww</div>" + Two + "<_>ww <b>ww</b></_>", 56)]
    [InlineData("<_>ww <b>ww</b></_>" + Two + "<div>w</div>", 56)]
    [InlineData("<_>ww </_>" + Two + "<_>ww</_><div>w</div>", 56)]
    [InlineData("<_>ww</_><br/>" + Two + "<br/><_>www</_>", 24)]
    [InlineData("<_>ww</_><div>www</div>" + Two, 24)]
    [InlineData("<_><b>ww " + Two + "ww</b></_><div>w</div>", 56)]
    public void A_Float_Among_Text_Is_Beside_Its_Line(string content, float width) =>
        AssertWidth(width, content);

    /// <summary>
    /// A block that lays its content out by itself, as one with <c>overflow: hidden</c> and a table do, is
    /// beside the floats right before it, and its margins overlap them. Any other block starts below them.
    /// </summary>
    [Theory]
    [InlineData(Two + "<div style='overflow:hidden'>www</div>", 40)]
    [InlineData(Two + "<div style='overflow:hidden;margin-left:10px'>www</div>", 40)]
    [InlineData(Two + "<div style='overflow:hidden;margin-left:20px'>www</div>", 44)]
    [InlineData(Two + "<div style='float:right'>w</div><div style='overflow:hidden;margin:0 -5px 0 -3px'>www</div>", 40)]
    [InlineData(Two + "<div style='float:right'>w</div><div style='overflow:hidden;clear:left'>www</div>", 32)]
    [InlineData(Two + "<div style='overflow:hidden;clear:both'>w</div>", 16)]
    [InlineData(Two + "<table><tr><td>www</td></tr></table>", 40)]
    [InlineData(Two + "<canvas style='display:block' width='30' height='5'/>", 46)]
    [InlineData(Two + "<div>www</div>", 24)]
    [InlineData("<_>w w</_>" + Two + "<div style='overflow:hidden'>www</div>", 40)]
    [InlineData("<br/>" + Two + "<div style='overflow:hidden'>www</div>", 24)]
    public void A_Block_With_A_Formatting_Context_Is_Beside_The_Floats_Before_It(string content, float width) =>
        AssertWidth(width, content);

    /// <summary>
    /// A float that clears those before it starts another row. Among text Chromium looks only at the side of the
    /// last of them.
    /// </summary>
    [Theory]
    [InlineData(Two + "<div style='float:left;clear:left'>www</div>ww <b>ww</b>", 64)]
    [InlineData(Two + "<div style='float:left;clear:left'>w</div>ww <b>ww</b>", 56)]
    [InlineData(Two + "<div style='float:right'>www</div><div style='float:left;clear:left'>wwww</div>", 56)]
    [InlineData(Two + "<div style='float:right'>www</div><div style='float:left;clear:both'>wwww</div>", 40)]
    [InlineData("w" + Two + "<div style='float:right'>www</div><div style='float:left;clear:left'>wwww</div>", 80)]
    [InlineData("w" + Two + "<div style='float:left;clear:left'>wwww</div>", 40)]
    public void A_Float_That_Clears_Others_Is_Not_Beside_Them(string content, float width) =>
        AssertWidth(width, content);

    /// <summary>Margins that take a line or a float out of the box make no room for the rest.</summary>
    [Theory]
    [InlineData(Two + "<b style='margin-left:-30px'>w</b>", 16)]
    [InlineData(Two + "<div style='float:left;margin-left:-30px'>w</div>www", 40)]
    public void What_Is_Out_Of_The_Box_Takes_Nothing_Off_Its_Width(string content, float width) =>
        AssertWidth(width, content);

    /// <summary>
    /// The tree has an anonymous block around an image that floats or is a block. The one is a float among the
    /// text beside it, and the other a block that keeps clear of floats.
    /// </summary>
    [Theory]
    [InlineData("<_><img src='a' style='float:left;width:30px;height:5px'/></_><_>ww</_>", 46)]
    [InlineData("<_>ww</_><_><img src='a' style='float:left;width:30px;height:5px'/></_><_>ww</_>", 62)]
    [InlineData("<_>ww</_><_><img src='a' style='display:block;width:30px;height:5px'/></_><_>ww</_>", 30)]
    [InlineData(Two + "<_><img src='a' style='display:block;width:30px;height:5px;margin:0 0 0 11px'/></_>", 46)]
    [InlineData(Two + "<_><img src='a' style='display:block;width:30px;height:5px;margin:0 0 0 20px'/></_>", 50)]
    public void An_Image_Is_On_A_Line_Or_Beside_Floats_As_It_Would_Be_By_Itself(string content, float width) =>
        AssertWidth(width, content);
}
