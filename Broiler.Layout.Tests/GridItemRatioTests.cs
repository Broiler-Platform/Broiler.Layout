using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A grid item with an <c>aspect-ratio</c> takes one of its sizes from the other, unless it is stretched in both
/// (CSS Grid §6.2): <c>normal</c> alignment, which it has without a <c>justify-self</c> or <c>align-self</c>,
/// stretches it only in a direction whose size does not follow from the other.
/// </summary>
/// <remarks>
/// The item was stretched in both directions by default, and one with nothing in it had no height by its ratio.
/// Every number is Chromium 159's.
/// </remarks>
public sealed class GridItemRatioTests
{
    /// <summary>
    /// An item twice as wide as tall in an area of 100 by 40px, without anything in it, and with a box of 12 by
    /// 8px.
    /// </summary>
    [Theory]
    [InlineData("", "100,50", "100,50")]
    [InlineData("width:60px", "60,30", "60,30")]
    [InlineData("height:30px", "60,30", "60,30")]
    [InlineData("align-self:start", "100,50", "100,50")]
    [InlineData("justify-self:start", "80,40", "80,40")]
    [InlineData("align-self:stretch", "80,40", "80,40")]
    [InlineData("width:60px;align-self:stretch", "60,40", "60,40")]
    [InlineData("justify-self:stretch;align-self:stretch", "100,40", "100,40")]
    [InlineData("justify-self:start;align-self:start", "0,0", "12,8")]
    [InlineData("max-height:20px", "40,20", "40,20")]
    public void An_Item_Takes_One_Size_From_The_Other(string style, string empty, string withBox)
    {
        foreach (var (holdsBox, expected) in new[] { (false, empty), (true, withBox) })
        {
            var page = new LayoutTestPage("800px");
            var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:100px 100px;grid-template-rows:40px");
            var item = Styled(grid, "aspect-ratio:2 / 1;" + style);
            if (holdsBox)
                Styled(item, "width:12px;height:8px");
            page.Layout();

            Assert.Equal((holdsBox, "0,0," + expected), (holdsBox, Boxes(item)));
        }
    }

    /// <summary>
    /// A percentage limit that the width follows from is one of the row, 40px tall, and not of the grid, which is
    /// 100px tall: the item is 20px tall, and 40px wide by its ratio.
    /// </summary>
    [Theory]
    [InlineData("max-height:50%;align-self:end", "0,20,40,20")]
    [InlineData("min-height:50%;align-self:start;justify-self:start", "0,0,40,20")]
    public void The_Width_Follows_From_A_Percentage_Of_The_Row(string style, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-rows:40px 60px");
        var item = Styled(grid, "aspect-ratio:2 / 1;" + style);
        page.Layout();

        Assert.Equal(expected, Boxes(item));
    }

    /// <summary>An empty item makes its row as tall as its ratio makes it, 25px for a column of 100px.</summary>
    [Fact]
    public void A_Row_Is_As_Tall_As_The_Ratio_Makes_Its_Item()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:1fr 1fr");
        var item = Styled(grid, "aspect-ratio:4 / 1");
        var other = Styled(grid, "");
        Words(other, "aa");
        page.Layout();

        Assert.Equal("0,0,100,25 100,0,100,25", Boxes(item, other));
    }

    /// <summary>What a flex container holds is aligned in the height its ratio gives it, 50px here.</summary>
    [Fact]
    public void A_Flex_Container_Has_The_Height_Of_Its_Ratio()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px");
        var item = Styled(grid, "aspect-ratio:4 / 1;display:flex;justify-content:center;align-items:center");
        var box = Styled(item, "width:30px;height:10px");
        page.Layout();

        Assert.Equal("0,0,200,50 85,20,30,10", Boxes(item, box));
    }
}
