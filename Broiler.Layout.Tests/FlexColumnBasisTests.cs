using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An item of a column flex container is as tall as its <c>flex-basis</c>, where that is a length and its content
/// is not taller, also in a container without a height of its own, which is as tall as its items come to (CSS
/// Flexbox §9.2, §9.4).
/// </summary>
/// <remarks>
/// In such a container the <c>flex-basis</c> did nothing, and in a <c>column-reverse</c> the item was shrunk again.
/// A grid lays a container out as tall as its row, though, and with that height the item has its <c>flex-basis</c>:
/// a card's picture ran out of the card. Every number is Chromium 159's.
/// </remarks>
public sealed class FlexColumnBasisTests
{
    /// <summary>
    /// A container 200px wide with an item that holds nothing, or a box 16px tall, and then one that holds a box
    /// of 30 by 20px.
    /// </summary>
    [Theory]
    [InlineData("", "flex:0 0 40px", 0, "0,0,200,60 0,0,200,40 0,40,200,20")]
    [InlineData("", "flex-basis:40px", 0, "0,0,200,60 0,0,200,40 0,40,200,20")]
    [InlineData("", "flex:1 1 40px", 16, "0,0,200,60 0,0,200,40 0,40,200,20")]
    [InlineData("", "flex:0 0 40px;height:10px", 0, "0,0,200,60 0,0,200,40 0,40,200,20")]
    [InlineData("", "flex:0 0 40px;max-height:30px", 0, "0,0,200,50 0,0,200,30 0,30,200,20")]
    [InlineData("", "flex:0 0 40px;padding-top:3px;margin-bottom:6px", 0, "0,0,200,69 0,0,200,43 0,49,200,20")]
    [InlineData("", "flex:0 0 40px;padding-top:3px;box-sizing:border-box", 0, "0,0,200,60 0,0,200,40 0,40,200,20")]
    [InlineData("row-gap:5px", "flex:0 0 40px", 0, "0,0,200,65 0,0,200,40 0,45,200,20")]
    [InlineData("min-height:90px", "flex:0 0 40px", 0, "0,0,200,90 0,0,200,40 0,40,200,20")]
    [InlineData("max-height:55px", "flex:0 0 40px;max-height:30px", 0, "0,0,200,50 0,0,200,30 0,30,200,20")]
    [InlineData("flex-wrap:wrap", "flex:0 0 40px", 0, "0,0,200,60 0,0,200,40 0,40,200,20")]
    [InlineData("align-items:flex-start", "flex:0 0 40px;width:50px", 0, "0,0,200,60 0,0,50,40 0,40,30,20")]
    [InlineData("flex-direction:column-reverse", "flex:0 0 40px", 0, "0,0,200,60 0,20,200,40 0,0,200,20")]
    [InlineData("flex-direction:column-reverse", "flex-basis:40px", 0, "0,0,200,60 0,20,200,40 0,0,200,20")]
    public void A_Column_Is_As_Tall_As_The_Bases_Of_Its_Items(string container, string item, int box, string expected) =>
        AssertColumn(container, item, box, expected);

    /// <summary>
    /// Nor does one count that is shorter than the content, a percentage, which is one of nothing, or one that
    /// does not fit into the container's <c>max-height</c>.
    /// </summary>
    [Theory]
    [InlineData("", "flex:0 0 5px", 16, "0,0,200,36 0,0,200,16 0,16,200,20")]
    [InlineData("", "flex:0 0 50%", 16, "0,0,200,36 0,0,200,16 0,16,200,20")]
    [InlineData("max-height:15px", "flex:1 1 54px", 0, "0,0,200,15 0,0,200,0 0,0,200,20")]
    public void Any_Other_Basis_Leaves_An_Item_As_Tall_As_Its_Content(
        string container, string item, int box, string expected) => AssertColumn(container, item, box, expected);

    private static void AssertColumn(string container, string item, int box, string expected)
    {
        var page = new LayoutTestPage("200px");
        var column = Styled(page.Block, "display:flex;flex-direction:column;" + container);
        CssBox first = Styled(column, item), second = Styled(column, "");
        if (box > 0)
            Styled(first, $"width:30px;height:{box}px");
        Styled(second, "width:30px;height:20px");
        page.Layout();

        Assert.Equal(expected, Boxes(column, first, second));
    }

    /// <summary>
    /// Three cards in two columns, each a picture of 40px above, or in a <c>column-reverse</c> below, a text of 20,
    /// 44 or 12px that takes what the card has left: the first row is 84px tall, the second 52px. The rows were as
    /// tall as the texts, and with that height the pictures lay over the next one.
    /// </summary>
    [Theory]
    [InlineData("column", "0,0,100,84 0,0,100,40 0,40,100,44 100,0,100,84 100,0,100,40 100,40,100,44"
        + " 0,84,100,52 0,84,100,40 0,124,100,12")]
    [InlineData("column-reverse", "0,0,100,84 0,44,100,40 0,0,100,44 100,0,100,84 100,44,100,40 100,0,100,44"
        + " 0,84,100,52 0,96,100,40 0,84,100,12")]
    public void A_Row_Of_Cards_Is_As_Tall_As_Their_Pictures_And_Texts(string direction, string expected)
    {
        var page = new LayoutTestPage("200px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:1fr 1fr");
        var boxes = new List<CssBox>();

        foreach (int height in (int[])[20, 44, 12])
        {
            var card = Styled(grid, "display:flex;flex-direction:" + direction);
            CssBox picture = Styled(card, "flex:0 0 40px"), text = Styled(card, "flex:1");
            Styled(text, $"width:30px;height:{height}px");
            boxes.AddRange([card, picture, text]);
        }

        page.Layout();

        Assert.Equal(expected, Boxes([.. boxes]));
    }

    /// <summary>
    /// A percentage is one of the height the grid gives a container, though that comes from its items: half of
    /// 38px, and a quarter of 40px for an item that may be less tall than its content. Two such items with
    /// <c>flex: 1</c>, a basis of 0%, share the 38px alike.
    /// </summary>
    [Theory]
    [InlineData("flex:0 0 50%", "", 22, "0,0,200,38 0,0,200,19 0,19,200,22")]
    [InlineData("flex:0 0 25%;min-height:0", "", 24, "0,0,200,40 0,0,200,10 0,10,200,24")]
    [InlineData("flex:1;min-height:0", "flex:1;min-height:0", 22, "0,0,200,38 0,0,200,19 0,19,200,19")]
    [InlineData("flex:1;overflow:hidden", "flex:1;overflow:hidden", 22, "0,0,200,38 0,0,200,19 0,19,200,19")]
    public void A_Percentage_Is_One_Of_The_Height_A_Grid_Gives_The_Column(
        string item, string other, int box, string expected)
    {
        var page = new LayoutTestPage("200px");
        var column = Styled(Styled(page.Block, "display:grid"), "display:flex;flex-direction:column");
        CssBox first = Styled(column, item), second = Styled(column, other);
        Styled(first, "width:30px;height:16px");
        Styled(second, $"width:30px;height:{box}px");
        page.Layout();

        Assert.Equal(expected, Boxes(column, first, second));
    }

    /// <summary>
    /// An item is never less tall than its padding, 18px here: with a <c>flex-basis</c> of 20% of 41px it was 8px
    /// tall.
    /// </summary>
    [Fact]
    public void An_Item_Is_As_Tall_As_Its_Padding_At_Least()
    {
        var page = new LayoutTestPage("200px");
        var column = Styled(page.Block, "display:flex;flex-direction:column;height:41px");
        var item = Styled(column, "flex:0 0 20%;padding-top:9px;padding-bottom:9px;box-sizing:border-box;overflow:hidden");
        page.Layout();

        Assert.Equal("0,0,200,18", Boxes(item));
    }
}
