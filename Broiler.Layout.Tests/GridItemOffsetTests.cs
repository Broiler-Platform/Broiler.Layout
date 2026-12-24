using static Broiler.Layout.Tests.LayoutTestPage;
using static Broiler.Layout.Tests.MarkupBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// A percentage in the <c>top</c> or <c>bottom</c> of a relatively positioned box refers to the height of its containing block
/// (CSS 2.1 §9.3.2). That of a grid item is its grid area (CSS Grid §6.2), and that of a box in one is the item.
/// </summary>
/// <remarks>
/// All numbers are Chromium 159's. Serialized, because the cost test takes <c>LayoutWorkTrace</c>'s process-wide latch.
/// </remarks>
[Collection(nameof(FlexItemPercentageTests))]
public sealed class GridItemOffsetTests
{
    /// <summary>
    /// <c>top: 50%</c> moves an item by half of its row. It moved it by half of the grid, and not at all where the grid has no
    /// height of its own.
    /// </summary>
    [Theory]
    [InlineData("height:100px", "top:50%", "bottom:50%", "0,10,100,20 0,0,100,10")]
    [InlineData("height:100px", "bottom:10%", "top:10%", "0,-2,100,20 0,24,100,10")]
    [InlineData("", "top:50%", "top:-50%", "0,10,100,20 0,0,100,10")]
    [InlineData("", "top:5px;bottom:50%", "bottom:calc(50% + 2px)", "0,5,100,20 0,-2,100,10")]
    public void That_Of_An_Item_Refers_To_Its_Row(string grid, string first, string second, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:grid;width:100px;grid-template-rows:20px 40px;{grid}'><div id='a' style='position:relative;{first}'></div>"
            + $"<div id='b' style='position:relative;height:10px;{second}'></div></div>");

    /// <summary>
    /// The same goes for one that holds something, is aligned in its row, or is an image: it is moved from where that has it.
    /// </summary>
    [Theory]
    [InlineData("<div id='a' style='position:relative;top:50%'><div id='b' style='height:10px'></div></div>", "0,20,100,40 0,20,100,10")]
    [InlineData("<div id='a' style='position:relative;top:50%;align-self:end'><div id='b' style='height:10px'></div></div>", "0,50,100,10 0,50,100,10")]
    [InlineData("<div id='a' style='position:relative;bottom:50%;display:flex'><div id='b' style='width:10px;height:10px'></div></div>", "0,-20,100,40 0,-20,10,10")]
    [InlineData("<img id='a' src='40x20' style='display:block;position:relative;top:50%'></img>", "0,20,40,20")]
    public void So_Does_That_Of_Any_Other(string item, string expected) =>
        AssertBoxes(expected, $"<div style='display:grid;width:100px;grid-template-rows:40px'>{item}</div>");

    /// <summary>A row that is as tall as its item has its height only once that has been laid out for it.</summary>
    [Fact]
    public void So_Does_That_Of_One_That_Makes_Its_Row() =>
        AssertBoxes("0,20,100,40 0,20,100,40 0,35,100,10",
            "<div style='display:grid;width:100px'><div id='a' style='position:relative;top:50%'><div id='b' style='height:40px'></div></div>"
            + "<div id='c' style='position:relative;top:-50%'><div style='height:10px'></div></div></div>");

    /// <summary>
    /// One in an item refers to the height that the item gets from its row, here beside a box 120px tall. It did not move the
    /// box, unless something else in the item had a percentage. And it does not where the item is as tall as its content, also
    /// if a <c>min-height</c> makes it taller.
    /// </summary>
    [Theory]
    [InlineData("", "0,0,100,120 0,60,100,10")]
    [InlineData("display:flex", "0,0,100,120 0,60,100,10")]
    [InlineData("display:flex;flex-direction:column", "0,0,100,120 0,60,100,10")]
    [InlineData("display:grid;grid-template-rows:40px", "0,0,100,120 0,20,100,10")]
    [InlineData("align-self:start", "0,0,100,10 0,0,100,10")]
    [InlineData("align-self:start;min-height:100%", "0,0,100,120 0,0,100,10")]
    public void That_Of_A_Box_In_An_Item_Refers_To_The_Item(string item, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:grid;grid-template-columns:1fr 1fr'><div id='item' style='{item}'>"
            + "<div id='a' style='position:relative;top:50%;width:100px;height:10px'></div></div><div style='height:120px'></div></div>");

    /// <summary>An item that is as tall as its content has nothing for it to refer to, and is laid out no more often for it.</summary>
    [Fact]
    public void An_Item_That_Is_As_Tall_As_Its_Content_Is_Laid_Out_As_Often()
    {
        static long Cost(string offset)
        {
            var page = new LayoutTestPage("200px");
            var item = Styled(Styled(page.Block, "display:grid;align-items:start"), "");
            Styled(item, "position:relative;height:10px;" + offset);
            return FlexItemPercentageTests.BoxesLaidOut(page);
        }

        Assert.Equal(Cost("top:5px"), Cost("top:50%"));
    }
}
