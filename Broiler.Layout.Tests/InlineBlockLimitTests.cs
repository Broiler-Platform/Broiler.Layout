using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Where the <c>min-width</c> of an inline-block is larger than its <c>max-width</c>, the minimum wins (CSS 2.1 §10.4),
/// and so it does for an item of a flex column that does not stretch, which is laid out as an inline-block is.
/// </summary>
/// <remarks>
/// <para>
/// They were held to the minimum first and to the maximum after that, so the maximum won: with
/// <c>min-width: 120px; max-width: 60px</c> they were 60px wide, where browsers make them 120px wide.
/// </para>
/// <para>
/// The containing block here is 400px wide. A character is 8px wide, and a line 16px tall. All sizes and places are
/// Chromium 159's.
/// </para>
/// </remarks>
public sealed class InlineBlockLimitTests
{
    private const string Limits = "min-width:120px;max-width:60px;";

    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>The style of a container, and what makes the box in it be laid out as an inline-block is.</summary>
    public static TheoryData<string, string> Places => new()
    {
        { "", "display:inline-block" },
        { "", "display:inline-flex" },
        { "", "display:inline-flex;flex-direction:column" },
        { "", "display:inline-grid" },
        { Column + "align-items:flex-start", "" },
        { Column + "align-items:flex-start", "display:flex" },
        { Column + "align-items:flex-start", "display:grid" },
        { Column + "align-items:center", "" },
        { Column + "align-items:flex-end", "" },
        { Column, "align-self:flex-start" },
        { Column, "margin-left:auto" },
        { "display:inline-flex;flex-direction:column;align-items:flex-start;width:400px", "" },
    };

    /// <summary>The minimum has the padding around it, or in it under <c>box-sizing: border-box</c>.</summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void The_Minimum_Width_Wins_Over_The_Maximum(string container, string box)
    {
        AssertSize("120x10", container, box, Limits);
        AssertSize("140x10", container, box, Limits + "padding:0 10px");
        AssertSize("120x10", container, box, Limits + "padding:0 10px;box-sizing:border-box");
    }

    /// <summary>
    /// It wins however wide the box is without the two, by its content or by its <c>width</c>, and in any unit.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void It_Wins_Whatever_The_Width_And_The_Units(string container, string box)
    {
        AssertSize("120x10", container, box, Limits, content: 90);
        AssertSize("120x10", container, box, Limits, content: 300);
        AssertSize("120x10", container, box, Limits + "width:90px");
        AssertSize("120x10", container, box, Limits + "width:300px");

        AssertSize("200x10", container, box, "min-width:50%;max-width:60px");
        AssertSize("120x10", container, box, "min-width:120px;max-width:10%");
        AssertSize("120x10", container, box, "min-width:calc(10em - 40px);max-width:60px");
        AssertSize("120x10", container, box, "min-inline-size:120px;max-inline-size:60px");
    }

    /// <summary>
    /// Text wraps in the minimum: 80px of it are on one line, and 152px on two. In the maximum, they took two and four.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "display:inline-block")]
    [InlineData(Column + "align-items:flex-start", "")]
    public void Text_Wraps_In_The_Minimum(string container, string box)
    {
        Assert.Equal("120x16", SizeOf(LayText(container, Limits + box, "xxxx xxxxx")));
        Assert.Equal("120x32", SizeOf(LayText(container, Limits + box, "xxxx xxxxx xxxxx xx")));
    }

    /// <summary>
    /// What comes after the box on its line starts where the minimum ends, and a column aligns the box by it. The next box
    /// was 60px too far left, and the item 30px and 60px too far right.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void The_Boxes_Are_Placed_By_The_Minimum()
    {
        var page = new LayoutTestPage("400px");
        Styled(page.Block, "display:inline-block;height:10px;" + Limits);
        var next = Styled(page.Block, "display:inline-block;height:10px;" + Limits);
        page.Layout();

        Assert.Equal((120, 120), Place(page.Block, next));
        Assert.Equal(140, Lay(Column + "align-items:center", Limits, 16).Location.X, 1);
        Assert.Equal(280, Lay(Column + "align-items:flex-end", Limits, 16).Location.X, 1);
    }

    /// <summary>
    /// Control, which passes before and after: the default style of Broiler.HTML gives these form controls a minimum that
    /// stands in for the size browsers give them (<see cref="CssBoxHelper.IsFormControlWithDefaultMinWidth"/>), and a
    /// smaller maximum still holds them. If the minimum won, a text field with <c>max-width: 100px</c> would be 173px wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("input", "min-width:173px")]
    [InlineData("select", "min-width:60px")]
    [InlineData("textarea", "min-width:170px")]
    public void Control_A_Maximum_Holds_A_Form_Control_Below_Its_Default_Minimum(string tag, string minimum)
    {
        foreach (string container in (string[])["", Column + "align-items:flex-start"])
        {
            var page = new LayoutTestPage("400px");
            var control = Tagged(Styled(page.Block, container), tag, $"display:inline-block;width:100%;max-width:40px;{minimum}");
            page.Layout();

            Assert.Equal(40, control.Size.Width, 1);
        }
    }

    /// <summary>A <c>button</c> has no such minimum, so its own wins, as for any other box.</summary>
    [Fact(Timeout = 600000)]
    public void The_Minimum_Width_Of_A_Button_Wins_Over_The_Maximum()
    {
        var page = new LayoutTestPage("400px");
        var button = Tagged(page.Block, "button", "display:inline-block;" + Limits);
        page.Layout();

        Assert.Equal(120, button.Size.Width, 1);
    }

    /// <summary>Control, which passes before and after: the minimum height won over the maximum already.</summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void Control_The_Minimum_Height_Wins_Over_The_Maximum(string container, string box)
    {
        const string limits = "min-height:120px;max-height:60px;";

        AssertSize("16x120", container, box, limits);
        AssertSize("16x120", container, box, limits + "height:90px");
        AssertSize("16x140", container, box, limits + "padding:10px 0");
        AssertSize("16x120", container, box, limits + "padding:10px 0;box-sizing:border-box");
    }

    /// <summary>Control, which passes before and after: a maximum above the minimum holds the box between the two.</summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void Control_Other_Limits_Hold_The_Box_Between_Them(string container, string box)
    {
        const string limits = "min-width:60px;max-width:120px;";

        AssertSize("60x10", container, box, limits, content: 16);
        AssertSize("90x10", container, box, limits, content: 90);
        AssertSize("120x10", container, box, limits, content: 300);
    }

    private static void AssertSize(string expected, string container, string box, string style, int content = 16) =>
        Assert.Equal($"{style}: {expected}", $"{style}: {SizeOf(Lay(container, $"{style};{box}", content))}");

    /// <summary>A box in a container in a block 400px wide, around a box 10px tall and as wide as <paramref name="content"/>.</summary>
    private static CssBox Lay(string container, string style, int content)
    {
        var page = new LayoutTestPage("400px");
        var box = Styled(Styled(page.Block, container), style);
        Styled(box, $"width:{content}px;height:10px");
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

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";
}
