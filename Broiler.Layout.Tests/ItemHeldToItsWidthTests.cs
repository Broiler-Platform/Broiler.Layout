namespace Broiler.Layout.Tests;

/// <summary>
/// A flex or grid item that its container gives a width keeps to it, however wide its content is with its
/// margins, and lets that run out of it.
/// </summary>
/// <remarks>
/// Each item was as wide as its widest word, and with the margins in it counted would be wider still: one
/// with <c>overflow: hidden</c> and a word of 80px in a 20px row was 80px wide, where browsers make it 20px
/// wide. Every width here is Chromium's.
/// </remarks>
public sealed class ItemHeldToItsWidthTests
{
    private static float Width(string container, string item, string content)
    {
        var page = new LayoutTestPage("20px");
        page.Add($"<div style='{container}'><div id='x' style='{item}'>{content}</div></div>");
        page.Layout();
        return page["x"].Size.Width;
    }

    /// <summary>
    /// A scroll container has no automatic minimum (CSS Flexbox §4.5), so it shrinks to the row, but not
    /// below its own borders and padding. <c>clip</c> makes none.
    /// </summary>
    [Theory]
    [InlineData("overflow:hidden", "wwwwwwwwww", 20)]
    [InlineData("overflow:auto", "wwwwwwwwww", 20)]
    [InlineData("overflow:hidden", "<div style='width:130px;margin:0 20px'/>", 20)]
    [InlineData("overflow:hidden", "<div style='margin:0 20px'/>", 20)]
    [InlineData("overflow:hidden;padding:0 15px", "wwwwwwwwww", 30)]
    [InlineData("overflow:hidden;min-width:50px", "wwwwwwwwww", 50)]
    [InlineData("overflow:clip", "wwwwwwwwww", 80)]
    [InlineData("overflow:visible", "<div style='width:130px;margin:0 20px'/>", 170)]
    public void A_Row_Item_That_Scrolls_Shrinks_To_Its_Row(string style, string content, float width) =>
        Assert.Equal(width, Width("display:flex", style, content), 1);

    /// <summary>
    /// An item stretched across a column is as wide as that (§9.4 step 11), less its margins. One that is not
    /// stretched, or in a column that wraps, is as wide as its content needs.
    /// </summary>
    [Theory]
    [InlineData("", "", "wwwwwwwwww", 20)]
    [InlineData("", "", "<div style='width:130px;margin:0 20px'/>", 20)]
    [InlineData("", "margin:0 5px", "wwwwwwwwww", 10)]
    [InlineData("", "padding:0 5px", "wwwwwwwwww", 20)]
    [InlineData("align-items:flex-start", "", "wwwwwwwwww", 80)]
    [InlineData("align-items:flex-start", "", "<div style='width:130px;margin:0 20px'/>", 170)]
    [InlineData("flex-wrap:wrap", "", "wwwwwwwwww", 80)]
    public void A_Stretched_Column_Item_Is_As_Wide_As_Its_Column(string container, string style, string content, float width) =>
        Assert.Equal(width, Width("display:flex;flex-direction:column;" + container, style, content), 1);

    /// <summary>
    /// What is in a grid item that scrolls is laid out in the width of its column (CSS Grid §6.6): a block
    /// 53px in is 47px wide in a 100px column, though its word needs 48px, unless the column is as wide as
    /// its content.
    /// </summary>
    [Theory]
    [InlineData("display:grid", 47)]
    [InlineData("display:grid;grid-template-columns:1fr", 47)]
    [InlineData("display:grid;grid-template-columns:min-content", 48)]
    public void A_Grid_Item_That_Scrolls_Lays_Its_Content_Out_In_Its_Column(string container, float width)
    {
        var page = new LayoutTestPage("100px");
        page.Add($"<div style='{container}'><div style='overflow:hidden'><div id='x' style='margin-left:53px'>wwwwww</div></div></div>");
        page.Layout();

        Assert.Equal(width, page["x"].Size.Width, 1);
    }
}
