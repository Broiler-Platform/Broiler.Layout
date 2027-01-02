using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A marker outside of its item is beside it, where its lines begin (CSS Lists 3 §3.5): at the right of an item that runs from right to
/// left, with its characters in that order as well, and beside a float that the text is beside.
/// </summary>
/// <remarks>
/// It was at the left of each item, across the whole list from a right-to-left text, and its number was written from left to right.
/// Beside a float, it was on that and not beside the text. The places are as in Chromium, but for the 5px between a bullet and its
/// item. Each item is 200px wide, and each character 8px.
/// </remarks>
public sealed class ListMarkerPlaceTests
{
    /// <summary>Each of the pieces that a marker is drawn in, from left to right: how far it is from the left of its item, and its text.</summary>
    [Theory]
    [InlineData("disc", "ltr", "-13 •")]
    [InlineData("disc", "rtl", "205 •")]
    [InlineData("decimal", "ltr", "-24 1._")]
    [InlineData("decimal", "rtl", "200 _. | 216 1")]
    [InlineData("'- '", "rtl", "200 _-")]
    [InlineData("'ab) '", "ltr", "-32 ab)_")]
    [InlineData("'ab) '", "rtl", "200 _( | 216 ab")]
    [InlineData("'(12) '", "rtl", "200 _( | 216 12 | 232 )")]
    [InlineData("'\u05D0\u05D1. '", "rtl", "200 \u05D0\u05D1._")]
    [InlineData("'\u05D0\u05D1. '", "ltr", "-32 \u05D0\u05D1 | -16 ._")]
    public void It_Is_Where_The_Text_Begins_And_In_Its_Order(string style, string direction, string marker)
    {
        var page = new LayoutTestPage("200px");
        var item = Item(page.Block, $"list-style-type:{style};direction:{direction}");

        for (int i = 0; i < 2; i++)
        {
            page.Layout();
            Assert.Equal(marker, MarkerOf(item));
        }
    }

    /// <summary>The direction of the item counts, and not that of its list, nor of a block in it.</summary>
    [Theory]
    [InlineData("rtl", "ltr", "rtl", "-13 •")]
    [InlineData("ltr", "rtl", "ltr", "205 •")]
    public void It_Goes_By_The_Direction_Of_Its_Item(string list, string item, string block, string marker)
    {
        var page = new LayoutTestPage("200px");
        Style(page.Block, $"direction:{list}");
        var box = Styled(page.Block, $"display:list-item;list-style-type:disc;direction:{item}");
        Words(Styled(box, $"direction:{block}"), "aa");
        page.Layout();

        Assert.Equal(marker, MarkerOf(box));
    }

    /// <summary>It goes with its item, whose width is only known once the text in it is laid out.</summary>
    [Theory]
    [InlineData("display:flex;justify-content:flex-start", "21 •")]
    [InlineData("position:relative;left:50px", "205 •")]
    [InlineData("width:max-content", "21 •")]
    public void It_Stays_Beside_An_Item_That_Is_Moved_Or_As_Wide_As_Its_Text(string list, string marker)
    {
        var page = new LayoutTestPage("200px");
        var item = Item(Styled(page.Block, "direction:rtl;" + list), "list-style-type:disc;direction:rtl");
        page.Layout();

        Assert.Equal(marker, MarkerOf(item));
    }

    /// <summary>Lines that run down begin at the top of their item, or at its bottom from right to left.</summary>
    [Theory]
    [InlineData("vertical-rl", "ltr", -13)]
    [InlineData("vertical-rl", "rtl", 205)]
    [InlineData("vertical-lr", "rtl", 205)]
    public void With_Vertical_Text_It_Is_Above_Or_Below(string writingMode, string direction, int top)
    {
        var page = new LayoutTestPage("200px");
        Style(page.Block, $"writing-mode:{writingMode};height:200px");
        var item = Item(page.Block, $"list-style-type:disc;writing-mode:{writingMode};direction:{direction}");

        for (int i = 0; i < 2; i++)
        {
            page.Layout();
            Assert.Equal(top, item.ListItemMarkerBox!.Words[0].Top - item.Location.Y, 1);
        }
    }

    /// <summary>A float of 60px before the item, one in it, one above its first line, and one at its other side.</summary>
    [Theory]
    [InlineData("left", "ltr", "height:60px", "", "47 •")]
    [InlineData("right", "rtl", "height:60px", "", "145 •")]
    [InlineData("right", "ltr", "height:60px", "", "-13 •")]
    [InlineData("left", "rtl", "height:60px", "", "205 •")]
    [InlineData("left", "ltr", "height:60px", "padding-left:20px", "27 •")]
    [InlineData("left", "ltr", "height:60px", "padding-left:80px", "-13 •")]
    [InlineData("left", "ltr", "height:10px", "padding-top:10px", "-13 •")]
    [InlineData("left", "ltr", "height:20px", "padding-top:10px", "47 •")]
    public void Beside_A_Float_It_Is_Beside_The_Text(string side, string direction, string size, string item, string marker)
    {
        var page = new LayoutTestPage("200px");
        Styled(page.Block, $"float:{side};width:60px;{size}");
        var box = Item(page.Block, $"list-style-type:disc;direction:{direction};{item}");
        page.Layout();

        Assert.Equal(marker, MarkerOf(box));
    }

    [Theory]
    [InlineData("left", "ltr", "-13 •")]
    [InlineData("right", "rtl", "205 •")]
    public void A_Float_In_The_Item_Does_Not_Move_It(string side, string direction, string marker)
    {
        var page = new LayoutTestPage("200px");
        var item = Styled(page.Block, $"display:list-item;list-style-type:disc;direction:{direction}");
        Styled(item, $"float:{side};width:60px;height:10px");
        Words(item, "aa");
        page.Layout();

        Assert.Equal(marker, MarkerOf(item));
    }

    private static CssBox Item(CssBox list, string style)
    {
        var item = Styled(list, "display:list-item;" + style);
        Words(item, "aa");
        return item;
    }

    private static string MarkerOf(CssBox item) => string.Join(" | ", item.ListItemMarkerBox!.Words.OrderBy(static word => word.Left)
        .Select(word => $"{Rounded(word.Left - item.Location.X)} {word.DrawnText!.Replace(' ', '_')}"));
}
