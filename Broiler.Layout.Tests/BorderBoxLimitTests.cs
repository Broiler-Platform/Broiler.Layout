using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Under <c>box-sizing: border-box</c>, <c>min-width</c> and <c>max-width</c> hold the border box (CSS Sizing 3
/// §3.3), and so they do where a box is as wide as its content.
/// </summary>
/// <remarks>
/// <para>
/// They held the content of such a box, and its padding and borders came on top of that. A menu that floats or is
/// positioned, with <c>min-width: 200px</c> and 10px of padding at each side, was 220px wide on a page with
/// <c>* { box-sizing: border-box }</c>, where browsers make it 200px wide, and so was a dialog, with its
/// <c>width: fit-content</c>.
/// </para>
/// <para>
/// The containing block here is 400px wide, and each box has 10px of padding and a border of 2px at each side, 24px
/// in all. A character is 8px wide, and a line 16px tall. All sizes and places are Chromium 159's.
/// </para>
/// </remarks>
public sealed class BorderBoxLimitTests
{
    private const string Edges = "padding-left:10px;padding-right:10px;"
        + "border-left-width:2px;border-left-style:solid;border-right-width:2px;border-right-style:solid;";

    private const string BorderBox = "box-sizing:border-box;" + Edges;

    /// <summary>The style of a container, and what makes a box in it as wide as its content.</summary>
    public static TheoryData<string, string> Places => new()
    {
        { "", "float:left" },
        { "", "float:right" },
        { "", "float:left;width:fit-content" },
        { "", "float:left;display:flex" },
        { "", "float:left;display:grid" },
        { "", "width:fit-content" },
        { "", "width:min-content" },
        { "", "width:max-content" },
        { "position:relative", "position:absolute" },
        { "position:relative", "position:absolute;left:0" },
        { "position:relative", "position:absolute;right:0" },
        { "position:relative", "position:absolute;left:0;right:0;justify-self:center" },
        { "position:relative", "position:absolute;left:0;right:0;margin-left:auto;margin-right:auto;width:fit-content" },
        { "", "position:fixed;left:0" },
        { "", "position:fixed;left:0;right:0;width:fit-content" },
    };

    /// <summary>
    /// The box is as wide as its limit, be that a length, a percentage or a function. The minimum wins over the maximum, and
    /// neither makes the box narrower than its padding and borders.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void A_Limit_Holds_The_Border_Box(string container, string box)
    {
        AssertWidth(200, container, box, "min-width:200px", content: 16);
        AssertWidth(200, container, box, "min-inline-size:200px", content: 16);
        AssertWidth(100, container, box, "max-width:100px", content: 300);
        AssertWidth(120, container, box, "min-width:120px;max-width:60px", content: 16);
        AssertWidth(24, container, box, "max-width:5px", content: 300);
        AssertWidth(40, container, box, "min-width:30px", content: 16);

        // The view is 1024px wide.
        double whole = box.Contains("fixed") ? 1024 : 400;
        AssertWidth(whole / 2, container, box, "min-width:50%", content: 16);
        AssertWidth(whole / 4, container, box, "max-width:25%", content: 300);
        AssertWidth(whole - 200, container, box, "max-width:calc(100% - 200px)", content: 1000);
    }

    /// <summary>
    /// The box is placed by that width, from the right and between two margins. It was 24px too far left, and 12px off the
    /// centre.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "float:right", 200)]
    [InlineData("position:relative", "position:absolute;right:0", 200)]
    [InlineData("position:relative", "position:absolute;left:0;right:0;justify-self:center", 100)]
    [InlineData("position:relative", "position:absolute;left:0;right:0;margin-left:auto;margin-right:auto;width:fit-content", 100)]
    [InlineData("", "position:fixed;left:0;right:0;margin-left:auto;margin-right:auto;width:fit-content", 412)]
    public void The_Box_Is_Placed_By_That_Width(string container, string box, double left)
    {
        var laidOut = Lay(container, BorderBox + "min-width:200px;" + box, "width:16px;height:10px");

        Assert.Equal((left, 200), (Math.Round(laidOut.Location.X, 1), Math.Round(laidOut.Size.Width, 1)));
    }

    /// <summary>
    /// Two floats that are to be half as wide as their block at the least are side by side in it. They were 224px wide each,
    /// and the second went below the first.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Two_Halves_Are_Side_By_Side()
    {
        var page = new LayoutTestPage("400px");
        Styled(page.Block, BorderBox + "float:left;min-width:50%;height:10px");
        var second = Styled(page.Block, BorderBox + "float:left;min-width:50%;height:10px");
        page.Layout();

        Assert.Equal((200, 0, 200), (second.Location.X, second.Location.Y, second.Size.Width));
    }

    /// <summary>
    /// The text wraps in what the padding and the borders leave of a maximum, 76px of 100px: 80px of text take two lines. They
    /// were on one, as the content had all of the 100px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "float:left")]
    [InlineData("", "width:fit-content")]
    [InlineData("position:relative", "position:absolute")]
    [InlineData("position:relative", "position:absolute;left:0;right:0;justify-self:center")]
    [InlineData("", "position:fixed")]
    public void Text_Wraps_In_What_The_Padding_Leaves(string container, string box)
    {
        var page = new LayoutTestPage("400px");
        var laidOut = MarkupBoxes.Add(Styled(page.Block, container), $"<div style='{BorderBox}max-width:100px;{box}'>xxxx xxxxx</div>");
        page.Layout();

        Assert.Equal("100x32", SizeOf(laidOut));
    }

    /// <summary>
    /// A modal dialog, as the default style has it, stays 19px from each side of the view with more content than fits. On a
    /// page with <c>* { box-sizing: border-box }</c>, it was as wide as the view.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Modal_Dialog_Stays_Off_The_Sides_Of_The_View()
    {
        var page = new LayoutTestPage("400px");
        var dialog = Styled(page.Block, "box-sizing:border-box;position:fixed;top:0;right:0;bottom:0;left:0;margin:auto;"
            + "width:fit-content;height:fit-content;padding:16px;border:3px solid;overflow:auto;"
            + "max-width:calc(100% - 6px - 2em);max-height:calc(100% - 6px - 2em)");
        Styled(dialog, "width:2000px;height:100px");
        page.Layout();

        Assert.Equal((19, 986), (dialog.Location.X, dialog.Size.Width));
    }

    /// <summary>
    /// A grid as wide as its content repeats an auto-fill track as often as it takes to fill its minimum (CSS Grid
    /// §7.2.3.2), and is as wide as those tracks: 276px inside the padding and the borders take three columns of 100px. It
    /// had the width of the minimum, and the columns that fit in there.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(BorderBox + "min-width:300px", 324)]
    [InlineData(BorderBox + "min-width:320px", 324)]
    [InlineData(BorderBox + "min-width:200px", 224)]
    [InlineData(BorderBox + "min-width:320px;column-gap:10px", 344)]
    [InlineData("min-width:300px", 300)]
    [InlineData("min-width:250px", 300)]
    [InlineData("min-width:250px;column-gap:10px", 320)]
    public void A_Grid_Has_The_Columns_That_Fill_Its_Minimum(string limit, double width)
    {
        foreach (string box in (string[])["display:grid;float:left", "display:grid;position:absolute", "display:grid;width:fit-content",
            "display:grid;width:min-content", "display:grid;width:max-content", "display:inline-grid"])
        {
            var grid = Lay("position:relative", $"{limit};{box};grid-template-columns:repeat(auto-fill,100px)", "height:10px");

            Assert.Equal($"{box}: {Rounded(width)}", $"{box}: {Rounded(grid.Size.Width)}");
            Assert.Equal($"{box}: 100", $"{box}: {Rounded(grid.Boxes[0].Size.Width)}");
        }
    }

    /// <summary>
    /// Vertical text is as long as its box is high, and the limits of the height hold it, a percentage being one of the
    /// height around it. Those of the width held it, and these boxes were 400px and 26px high.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("float:left")]
    [InlineData("position:absolute")]
    public void Vertical_Text_Is_Held_To_The_Limits_Of_The_Height(string box)
    {
        const string text = "xxxx xxxxxx xx xxxxx xxx xxxxxxx xxxx xx xxxxx xxxxxx xxxx";
        const string container = "position:relative;height:200px";
        box += ";box-sizing:border-box;writing-mode:vertical-rl;";

        Assert.Equal("80x100", SizeOf(LayText(container, box + "max-height:100px", text)));
        Assert.Equal("80x100", SizeOf(LayText(container, box + "max-height:50%", text)));
        Assert.Equal(100, HeightOf(LayText(container, box + "min-height:100px;padding-top:10px", "xx")), 1);
        Assert.Equal(100, HeightOf(LayText(container, box + "min-height:50%;padding-top:10px", "xx")), 1);
    }

    /// <summary>
    /// Control, which passes before and after: a positioned box in a block with nothing else in it has no height around it to
    /// take a percentage of, and the width there does not stand in for it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Percentage_Of_No_Height_Does_Not_Hold_Vertical_Text() =>
        Assert.Equal("16x16", SizeOf(LayText(
            "position:relative", "box-sizing:border-box;writing-mode:vertical-rl;position:absolute;min-height:50%", "xx")));

    /// <summary>
    /// Controls, which pass before and after: the limits of a <c>content-box</c> have the padding and the borders around them,
    /// and nothing holds a box without limits.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void Control_A_Limit_Of_The_Content_Box_Has_The_Padding_Around_It(string container, string box)
    {
        foreach (string sizing in (string[])["", "box-sizing:content-box;"])
        {
            AssertWidth(224, container, box, sizing + Edges + "min-width:200px", content: 16, boxSizing: "");
            AssertWidth(124, container, box, sizing + Edges + "max-width:100px", content: 300, boxSizing: "");
            AssertWidth(144, container, box, sizing + Edges + "min-width:120px;max-width:60px", content: 16, boxSizing: "");
        }

        AssertWidth(324, container, box, "", content: 300);
    }

    private static void AssertWidth(
        double expected, string container, string box, string limits, int content, string boxSizing = BorderBox)
    {
        var laidOut = Lay(container, $"{boxSizing}{limits};{box}", $"width:{content}px;height:10px");

        Assert.Equal($"{limits}: {Rounded(expected)}", $"{limits}: {Rounded(laidOut.Size.Width)}");
    }

    /// <summary>A box in a container in a block 400px wide, around a box of a size of its own.</summary>
    private static CssBox Lay(string container, string style, string content)
    {
        var page = new LayoutTestPage("400px");
        var box = Styled(Styled(page.Block, container), style);
        Styled(box, content);
        page.Layout();
        return box;
    }

    private static CssBox LayText(string container, string style, string text)
    {
        var page = new LayoutTestPage("400px");
        var box = MarkupBoxes.Add(Styled(page.Block, container), $"<div style='{style}'>{text}</div>");
        page.Layout();
        return box;
    }

    private static double HeightOf(CssBox box) => box.ActualBottom - box.Location.Y;

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(HeightOf(box))}";
}
