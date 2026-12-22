using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A flex item that is as wide as its content is so with its borders, once (CSS Flexbox §9.2, §4.5).
/// </summary>
/// <remarks>
/// The width an item measures has its borders and padding in it, and the row added the borders again: an item
/// with a 1px border around 48px of content was 52px wide, and the next one 2px too far to the right. The items
/// of a flex container in a grid were spared that, as long as the grid laid them out on its lines. Each item
/// here has a border of 3px on its left and right, and every number is Chromium 159's.
/// </remarks>
public sealed class FlexItemBorderTests
{
    private const string Bordered =
        "border-left-width:3px;border-left-style:solid;border-right-width:3px;border-right-style:solid;";

    /// <summary>
    /// An item with a 48px box in it is 54px wide, and 64px with 5px of padding on each side, and the next one
    /// is beside it. It was 60px wide, and 70px.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "", 54)]
    [InlineData("display:flex", "padding-left:5px;padding-right:5px", 64)]
    [InlineData("display:flex", "box-sizing:border-box", 54)]
    [InlineData("display:flex;flex-wrap:wrap", "", 54)]
    [InlineData("display:flex", "display:flex", 54)]
    [InlineData("display:flex", "display:grid", 54)]
    public void An_Items_Width_Has_Its_Borders_Once(string container, string style, int width)
    {
        var page = new LayoutTestPage("800px");
        var row = Styled(page.Block, "width:300px;" + container);
        var item = Styled(row, Bordered + style);
        Styled(item, "width:48px;height:10px");
        var next = Styled(row, "width:20px;height:10px");
        page.Layout();

        Assert.Equal((width, width), (item.Size.Width, next.Location.X));
    }

    /// <summary>
    /// In a row that is too narrow for it, an item shrinks to its longest word, 48px, and its borders: to 54px
    /// by its automatic minimum, and by <c>min-width: min-content</c>. It was 60px wide.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("min-width:min-content")]
    [InlineData("flex:1 1 0")]
    public void An_Items_Least_Width_Has_Its_Borders_Once(string style)
    {
        var page = new LayoutTestPage("800px");
        var item = Styled(Styled(page.Block, "display:flex;width:40px"), Bordered + style);
        Words(item, "aa bbbbbb cc");
        page.Layout();

        Assert.Equal(54, item.Size.Width, 1);
    }

    /// <summary>
    /// An item with a width of its own shrinks no further than its content, 48px, and its borders. It stayed
    /// 60px wide.
    /// </summary>
    [Fact]
    public void An_Item_With_A_Width_Shrinks_To_Its_Content_And_Borders()
    {
        var page = new LayoutTestPage("800px");
        var item = Styled(Styled(page.Block, "display:flex;width:40px"), Bordered + "width:200px");
        Styled(item, "width:48px;height:10px");
        page.Layout();

        Assert.Equal(54, item.Size.Width, 1);
    }
}
