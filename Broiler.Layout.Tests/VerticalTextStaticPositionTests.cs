using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An absolutely or fixed positioned box in vertical text is where it would be in the flow, along an axis on which both its insets
/// are <c>auto</c>, and where its insets have it in an inline box that is its containing block.
/// </summary>
/// <remarks>
/// <para>
/// Vertical text is laid out on its side and turned afterwards, and a positioned box is not turned with it. It stayed where the flow had
/// come to on its side: after 70px of other content in a vertical-rl block it was 70px down, and not 70px from the right.
/// </para>
/// <para>
/// All places are Chromium 159's, from the top left of a box of 300px by 200px, with characters 8px wide and 16px high, and lines as high.
/// </para>
/// </remarks>
public sealed class VerticalTextStaticPositionTests
{
    private const string Before = "<div style='width:70px;height:30px'></div>";
    private const string Block = "position:relative;width:100px;height:80px;";
    private const string Placed = "position:absolute;width:40px;height:20px;";

    [Theory]
    [InlineData("vertical-rl", "ltr", "120,0", "140,0", "120,10", "114,5", "120,0")]
    [InlineData("vertical-rl", "rtl", "120,180", "140,180", "120,130", "114,173", "120,180")]
    [InlineData("vertical-lr", "ltr", "140,0", "80,0", "140,10", "148,5", "140,0")]
    [InlineData("vertical-lr", "rtl", "140,180", "80,180", "140,130", "148,173", "140,180")]
    [InlineData("sideways-lr", "ltr", "140,180", "80,180", "140,130", "148,173", "140,180")]
    [InlineData("sideways-lr", "rtl", "140,0", "80,0", "140,10", "148,5", "140,0")]
    [InlineData("sideways-rl", "ltr", "120,0", "140,0", "120,10", "114,5", "120,0")]
    [InlineData("sideways-rl", "rtl", "120,180", "140,180", "120,130", "114,173", "120,180")]
    public void After_A_Block(string writingMode, string direction, string place, string withLeft, string withTop, string withMargins, string isFixed)
    {
        AssertPlace("", place);
        AssertPlace("left:10px", withLeft);
        AssertPlace("top:10px", withTop);
        AssertPlace("margin:5px 6px 7px 8px", withMargins);
        AssertPlace("position:fixed", isFixed);

        void AssertPlace(string style, string expected) => AssertPlaceIn(writingMode, direction,
            $"{Before}<div style='{Block}'>{Before}<div id='t' style='{Placed}{style}'></div></div>", expected);
    }

    [Theory]
    [InlineData("vertical-rl", "ltr", "190,24", "174,0", "214,24")]
    [InlineData("vertical-rl", "rtl", "190,156", "174,180", "214,156")]
    [InlineData("vertical-lr", "ltr", "70,24", "86,0", "46,24")]
    [InlineData("vertical-lr", "rtl", "70,156", "86,180", "46,156")]
    [InlineData("sideways-lr", "ltr", "70,156", "86,180", "46,156")]
    [InlineData("sideways-lr", "rtl", "70,24", "86,0", "46,24")]
    [InlineData("sideways-rl", "ltr", "190,24", "174,0", "214,24")]
    [InlineData("sideways-rl", "rtl", "190,156", "174,180", "214,156")]
    public void In_Text(string writingMode, string direction, string inline, string block, string atTheEndOfTheLine)
    {
        AssertPlace("span", "", inline);
        AssertPlace("div", "", block);
        AssertPlace("span", "align-self:end", atTheEndOfTheLine);

        void AssertPlace(string tag, string style, string expected) => AssertPlaceIn(writingMode, direction,
            $"{Before}<div style='{Block}'>abc<{tag} id='t' style='{Placed}{style}'></{tag}></div>", expected);
    }

    /// <summary><c>align-self</c> has it across the page, and <c>justify-self</c> down it.</summary>
    [Theory]
    [InlineData("vertical-rl", "ltr", "160,0", "120,60")]
    [InlineData("vertical-rl", "rtl", "160,180", "120,120")]
    [InlineData("vertical-lr", "ltr", "100,0", "140,60")]
    [InlineData("vertical-lr", "rtl", "100,180", "140,120")]
    [InlineData("sideways-lr", "ltr", "100,180", "140,120")]
    [InlineData("sideways-lr", "rtl", "100,0", "140,60")]
    [InlineData("sideways-rl", "ltr", "160,0", "120,60")]
    [InlineData("sideways-rl", "rtl", "160,180", "120,120")]
    public void Aligned(string writingMode, string direction, string alignSelfEnd, string justifySelfEnd)
    {
        AssertPlace("align-self:end", alignSelfEnd);
        AssertPlace("justify-self:end", justifySelfEnd);

        void AssertPlace(string style, string expected) => AssertPlaceIn(writingMode, direction,
            $"{Before}<div style='{Block}'>{Before}<div id='t' style='{Placed}{style}'></div></div>", expected);
    }

    [Theory]
    [InlineData("vertical-rl", "ltr", "216,35", "188,49", "190,72")]
    [InlineData("vertical-rl", "rtl", "216,163", "188,177", "190,108")]
    [InlineData("vertical-lr", "ltr", "72,35", "44,49", "70,72")]
    [InlineData("vertical-lr", "rtl", "72,163", "44,177", "70,108")]
    [InlineData("sideways-lr", "ltr", "72,131", "44,145", "70,108")]
    [InlineData("sideways-lr", "rtl", "72,3", "44,17", "70,72")]
    [InlineData("sideways-rl", "ltr", "216,35", "188,49", "190,72")]
    [InlineData("sideways-rl", "rtl", "216,163", "188,177", "190,108")]
    public void In_An_Inline_Box(string writingMode, string direction, string leftTop, string rightBottom, string isStatic)
    {
        AssertPlace("div", "left:2px;top:3px", leftTop);
        AssertPlace("div", "right:2px;bottom:3px", rightBottom);
        AssertPlace("span", "", isStatic);

        void AssertPlace(string tag, string style, string expected) => AssertPlaceIn(writingMode, direction,
            $"{Before}<div>abc <span style='position:relative'>defgh<{tag} id='t' style='{Placed}{style}'></{tag}></span></div>", expected);
    }

    /// <summary>A flex or grid container has it where its only item would be, whatever else is in there.</summary>
    [Theory]
    [InlineData("vertical-rl", "ltr", "190,0", "190,60", "190,0", "130,60")]
    [InlineData("vertical-rl", "rtl", "190,180", "190,120", "190,180", "130,120")]
    [InlineData("vertical-lr", "ltr", "70,0", "70,60", "70,0", "130,60")]
    [InlineData("vertical-lr", "rtl", "70,180", "70,120", "70,180", "130,120")]
    [InlineData("sideways-lr", "ltr", "70,180", "70,120", "70,180", "130,120")]
    [InlineData("sideways-lr", "rtl", "70,0", "70,60", "70,0", "130,60")]
    [InlineData("sideways-rl", "ltr", "190,0", "190,60", "190,0", "130,60")]
    [InlineData("sideways-rl", "rtl", "190,180", "190,120", "190,180", "130,120")]
    public void In_A_Flex_Or_Grid_Container(
        string writingMode, string direction, string flex, string flexEnd, string grid, string gridEnd)
    {
        AssertPlace("display:flex", flex);
        AssertPlace("display:flex;justify-content:flex-end", flexEnd);
        AssertPlace("display:grid", grid);
        AssertPlace("display:grid;align-items:end;justify-items:end", gridEnd);

        void AssertPlace(string style, string expected) => AssertPlaceIn(writingMode, direction,
            $"{Before}<div style='{Block}{style}'>{Before}<div id='t' style='{Placed}'></div></div>", expected);
    }

    /// <summary>
    /// Its containing block is around the vertical text. With an inset from the bottom, it is laid out again once that has its height, and
    /// the text is turned by then.
    /// </summary>
    [Theory]
    [InlineData("vertical-rl", "ltr", "190,0", "190,147")]
    [InlineData("vertical-rl", "rtl", "190,180", "190,147")]
    [InlineData("vertical-lr", "ltr", "70,0", "70,147")]
    [InlineData("vertical-lr", "rtl", "70,180", "70,147")]
    [InlineData("sideways-lr", "ltr", "70,180", "70,147")]
    [InlineData("sideways-lr", "rtl", "70,0", "70,147")]
    [InlineData("sideways-rl", "ltr", "190,0", "190,147")]
    [InlineData("sideways-rl", "rtl", "190,180", "190,147")]
    public void Placed_By_A_Box_Around_The_Text(string writingMode, string direction, string place, string withBottom)
    {
        string text = $"width:300px;writing-mode:{writingMode};direction:{direction}";

        Assert.Equal(place + " 40x20", PlaceOf("position:relative;height:200px",
            $"<div style='height:200px;{text}'>{Before}<div id='t' style='{Placed}'></div></div>"));
        Assert.Equal(withBottom + " 40x20", PlaceOf("position:relative",
            $"<div style='height:150px;{text}'>{Before}<div id='t' style='{Placed}bottom:3px'></div></div><div style='height:20px'></div>"));
    }

    /// <summary>It does not move where the page is laid out again.</summary>
    [Fact]
    public void Another_Layout_Has_It_In_The_Same_Place()
    {
        var page = new LayoutTestPage("500px");
        var outer = MarkupBoxes.Add(page.Block, "<div style='width:300px;height:200px;writing-mode:vertical-rl'>"
            + $"{Before}<div style='{Block}'>abc<span id='t' style='{Placed}'></span></div></div>");

        page.Layout();
        string first = PlaceIn(outer);
        page.Layout();

        Assert.Equal("190,24 40x20", first);
        Assert.Equal(first, PlaceIn(outer));
    }

    private static void AssertPlaceIn(string writingMode, string direction, string content, string expected) =>
        Assert.Equal(expected + " 40x20", PlaceOf($"height:200px;writing-mode:{writingMode};direction:{direction}", content));

    private static string PlaceOf(string style, string content)
    {
        var page = new LayoutTestPage("500px");
        var outer = MarkupBoxes.Add(page.Block, $"<div style='width:300px;{style}'>{content}</div>");
        page.Layout();

        return PlaceIn(outer);
    }

    private static string PlaceIn(CssBox outer)
    {
        var box = Find(outer)!;
        return FormattableString.Invariant($"{Rounded(box.Location.X - outer.Location.X)},{Rounded(box.Location.Y - outer.Location.Y)} {Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}");

        static CssBox? Find(CssBox around) => around.GetAttribute("id") == "t" ? around : around.Boxes.Select(Find).FirstOrDefault(static found => found != null);
    }
}
