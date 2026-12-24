using static Broiler.Layout.Tests.MarkupBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// A percentage of a grid item's height or of its <c>top</c> refers to the height of its grid area (CSS Grid §6.2), which it
/// has once the rows are sized, and one in the item to the height that the item gets there.
/// </summary>
/// <remarks>All numbers are Chromium 159's.</remarks>
public sealed class GridAreaPercentageTests
{
    /// <summary>
    /// A row is as tall as an image in it is without its percentage. In a grid 60px tall, a logo 100px tall with
    /// <c>max-height: 100%</c> keeps its size, as its row is 100px tall, unless the row can be shorter than the logo. It was
    /// 60px tall, and half as tall as the grid with <c>max-height: 50%</c>, in any row. One with a <c>height</c> had that
    /// only if it was stretched.
    /// </summary>
    [Theory]
    [InlineData("height:60px", "max-height:100%", "0,0,200,100")]
    [InlineData("height:60px;grid-template-rows:100%", "max-height:100%", "0,0,120,60")]
    [InlineData("height:60px;grid-template-rows:minmax(0,1fr)", "max-height:100%", "0,0,120,60")]
    [InlineData("height:60px;align-items:center", "max-height:50%", "0,25,100,50")]
    [InlineData("height:60px;align-items:center", "height:50%", "0,25,100,50")]
    [InlineData("height:160px;align-items:center", "max-height:50%", "0,40,160,80")]
    [InlineData("height:160px;align-items:center", "height:50%", "0,40,160,80")]
    [InlineData("height:160px;grid-template-rows:80px;align-items:start", "height:50%", "0,0,80,40")]
    [InlineData("grid-template-rows:80px;align-items:start", "max-height:50%", "0,0,80,40")]
    public void That_Of_An_Image_Refers_To_Its_Row(string grid, string image, string expected) =>
        AssertBoxes(expected, $"<div style='display:grid;{grid}'><img id='a' src='200x100' style='display:block;{image}'></img></div>");

    [Theory]
    [InlineData("height:60px", "max-height:100%", "0,20,200,100")]
    [InlineData("height:160px", "height:50%", "0,20,140,70")]
    [InlineData("", "height:50%", "0,20,100,50")]
    public void So_Does_That_Of_One_In_The_Second_Row(string grid, string image, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:grid;grid-template-rows:20px 1fr;{grid}'><div></div><img id='a' src='200x100' style='display:block;{image}'></img></div>");

    /// <summary>
    /// The <c>min-height</c> of an empty item makes its row no taller, and refers to the height that the row gets. It was half
    /// as tall as the grid, and so was its row.
    /// </summary>
    [Theory]
    [InlineData("", "0,0,100,40 0,40,100,20")]
    [InlineData("align-content:start", "0,0,100,0 0,0,100,20")]
    [InlineData("grid-template-rows:40px 60px;align-items:start", "0,0,100,20 0,40,100,20")]
    public void A_Minimum_Makes_No_Room_For_Itself(string grid, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:grid;width:100px;height:100px;{grid}'><div id='a' style='min-height:50%'></div><div id='b' style='height:20px'></div></div>");

    /// <summary>
    /// <c>top: 50%</c> moves an item by half of its row, and not of the grid. In a grid with an <c>auto</c> height, it did not
    /// move the item.
    /// </summary>
    [Theory]
    [InlineData("height:100px", "top:50%", "bottom:50%", "0,10,100,20 0,0,100,10")]
    [InlineData("", "top:50%", "top:-50%", "0,10,100,20 0,0,100,10")]
    [InlineData("height:100px", "bottom:10%", "top:10%", "0,-2,100,20 0,24,100,10")]
    public void An_Offset_Refers_To_The_Row(string grid, string first, string second, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:grid;width:100px;grid-template-rows:20px 40px;{grid}'><div id='a' style='position:relative;{first}'></div>"
            + $"<div id='b' style='position:relative;height:10px;{second}'></div></div>");

    /// <summary>
    /// An image fills the card that it is in, a grid item that is stretched beside a taller one, or by the height of the grid.
    /// It was as tall as its width makes it, 50px, but where a <c>grid-auto-rows</c> says how tall the rows are. And it is
    /// that where the card has no height for a percentage to refer to, as with a <c>min-height</c>.
    /// </summary>
    [Theory]
    [InlineData("", "", "0,0,100,120 0,0,100,120")]
    [InlineData("height:150px", "", "0,0,100,150 0,0,100,150")]
    [InlineData("grid-auto-rows:80px", "", "0,0,100,80 0,0,100,80")]
    [InlineData("grid-auto-rows:80px", "height:100%", "0,0,100,80 0,0,100,80")]
    [InlineData("grid-auto-rows:80px", "padding-top:10px;padding-bottom:10px", "0,0,100,80 0,10,100,60")]
    [InlineData("", "align-self:start", "0,0,100,50 0,0,100,50")]
    [InlineData("", "align-self:start;min-height:100%", "0,0,100,120 0,0,100,50")]
    public void An_Image_Fills_Its_Card(string grid, string card, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:grid;grid-template-columns:1fr 1fr;{grid}'><div id='card' style='{card}'>"
            + "<img id='a' src='200x100' style='display:block;width:100%;height:100%'></img></div><div style='height:120px'></div></div>");

    /// <summary>
    /// The columns of a grid are as wide as an image in a card is before the rows have their heights, also where the card has
    /// a percentage of those: the image is 200px wide, and not twice as tall as the grid.
    /// </summary>
    [Fact]
    public void A_Column_Is_As_Wide_As_The_Image_In_A_Card() =>
        AssertBoxes("0,0,200,100 0,0,200,100 0,120,200,20",
            "<div style='display:grid;height:160px;row-gap:20px;grid-template-rows:1fr 1fr'><div id='card' style='height:100%'>"
            + "<img id='a' src='200x100' style='display:block;height:100%'></img></div><div id='b' style='height:20px'></div></div>");

    /// <summary>
    /// An image in a card that is a column leaves the room there is to what is beside it. In browsers, it would shrink from the
    /// height of the card.
    /// </summary>
    [Fact]
    public void An_Image_In_A_Column_Leaves_Room_For_The_Text() =>
        AssertBoxes("0,0,100,26 0,16,20,10",
            "<div style='display:grid;width:100px'><div id='card' style='display:flex;flex-direction:column'>"
            + "<div style='height:16px;flex-shrink:0'></div>"
            + "<img id='a' src='100x50' style='display:block;width:20px;height:100%'></img></div></div>");

    /// <summary>So does an offset of what is in the card, and an image on a line in it.</summary>
    [Theory]
    [InlineData("<div id='a' style='position:relative;top:50%;height:10px'></div>", "0,60,100,10")]
    [InlineData("<div><div id='a' style='position:relative;top:50%;height:10px'></div></div>", "0,0,100,10")]
    [InlineData("<span><img id='a' src='20x40' style='height:50%;vertical-align:top'></img></span>", "0,0,30,60")]
    public void What_Is_In_A_Card_Goes_By_Its_Height(string content, string expected) =>
        AssertBoxes("0,0,100,120 " + expected,
            $"<div style='display:grid;grid-template-columns:1fr 1fr'><div id='card'>{content}</div><div style='height:120px'></div></div>");
}
