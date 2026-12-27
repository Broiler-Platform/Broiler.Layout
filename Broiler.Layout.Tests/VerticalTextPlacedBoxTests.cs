using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An absolutely positioned box in vertical text is where its insets have it in its containing block, also where that is
/// not the box that the vertical text begins in.
/// </summary>
/// <remarks>
/// <para>
/// Vertical text is laid out on its side and turned afterwards. A positioned box is not turned with it: its insets are
/// resolved as they are on the page. But they were measured from where the containing block was on its side. In
/// a vertical-rl box of 300px, 70px of which come before the containing block, a box with <c>left: 10px; top: 5px</c> was
/// 10px in and 75px down, and not 140px in and 5px down. A script that scrolled to such a box scrolled the wrong way.
/// </para>
/// <para>All places are Chromium 159's, from the top left of a box of 300px by 200px.</para>
/// </remarks>
public sealed class VerticalTextPlacedBoxTests
{
    private const string Before = "<div style='width:70px;height:30px'></div>";
    private const string Block = "position:relative;width:100px;height:80px;";

    [Theory]
    [InlineData("vertical-rl", "ltr", "130,0", "140,5", "180,55", "140,20", "134,1 94x76")]
    [InlineData("vertical-rl", "rtl", "130,120", "140,125", "180,175", "140,140", "134,121 94x76")]
    [InlineData("vertical-lr", "ltr", "70,0", "80,5", "120,55", "80,20", "74,1 94x76")]
    [InlineData("vertical-lr", "rtl", "70,120", "80,125", "120,175", "80,140", "74,121 94x76")]
    [InlineData("sideways-lr", "ltr", "70,120", "80,125", "120,175", "80,140", "74,121 94x76")]
    [InlineData("sideways-rl", "ltr", "130,0", "140,5", "180,55", "140,20", "134,1 94x76")]
    public void Its_Insets_Are_From_Where_The_Block_Is_On_The_Page(
        string writingMode, string direction, string block, string leftTop, string rightBottom, string percentages, string all)
    {
        AssertPlaces("left:10px;top:5px;width:40px;height:20px", leftTop + " 40x20");
        AssertPlaces("right:10px;bottom:5px;width:40px;height:20px", rightBottom + " 40x20");
        AssertPlaces("left:10%;top:25%;width:40px;height:20px", percentages + " 40x20");
        AssertPlaces("top:1px;right:2px;bottom:3px;left:4px", all);

        void AssertPlaces(string style, string expected)
        {
            var (outer, box) = LayOut($"writing-mode:{writingMode};direction:{direction}",
                $"{Before}<div style='{Block}'><div style='position:absolute;{style}'></div></div>");

            Assert.Equal(block + " 100x80", PlaceIn(outer, box.ParentBox!));
            Assert.Equal(expected, PlaceIn(outer, box));
        }
    }

    /// <summary>Its borders are where they are on the page, too, and what is in it goes with it.</summary>
    [Theory]
    [InlineData("border-top-style:solid;border-top-width:1px;border-right-style:solid;border-right-width:2px;border-bottom-style:solid;border-bottom-width:4px;border-left-style:solid;border-left-width:8px;", "138,6")]
    [InlineData("", "140,5")]
    public void What_Is_In_It_Goes_With_It(string borders, string expected)
    {
        var (outer, box) = LayOut("writing-mode:vertical-rl",
            $"{Before}<div style='{Block}{borders}'><div style='position:absolute;left:10px;top:5px;width:40px;height:20px'>"
            + "<div style='position:absolute;left:3px;top:4px;width:5px;height:6px'></div></div></div>");

        Assert.Equal(expected + " 40x20", PlaceIn(outer, box));
        Assert.Equal("3,4 5x6", PlaceIn(box, box.Boxes[0]));
    }

    /// <summary>One that is placed by the box that the text begins in, or by one around that, is where it was.</summary>
    [Theory]
    [InlineData("position:relative;writing-mode:vertical-rl", "")]
    [InlineData("position:relative", "writing-mode:vertical-rl")]
    public void One_Placed_By_What_Is_Not_Turned_Stays(string outerStyle, string innerStyle)
    {
        var (outer, box) = LayOut(outerStyle,
            $"<div style='{innerStyle}'>{Before}<div><div style='position:absolute;left:10px;top:5px;width:40px;height:20px'></div></div></div>");

        Assert.Equal("10,5 40x20", PlaceIn(outer, box));
    }

    private static (CssBox Outer, CssBox Placed) LayOut(string style, string content)
    {
        var page = new LayoutTestPage("500px");
        var outer = MarkupBoxes.Add(page.Block, $"<div style='width:300px;height:200px;{style}'>{content}</div>");
        page.Layout();

        return (outer, MarkupBoxes.FindAll(outer, "div").First(box => box.Position == "absolute"));
    }

    private static string PlaceIn(CssBox outer, CssBox box) =>
        FormattableString.Invariant($"{Rounded(box.Location.X - outer.Location.X)},{Rounded(box.Location.Y - outer.Location.Y)} {Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}");
}
