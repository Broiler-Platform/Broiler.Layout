using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A rule, <c>&lt;hr&gt;</c>, is a block like the others: as wide as its container leaves it, or as its
/// <c>width</c> and its limits have it, with the side margins of CSS2.1 §10.3.3.
/// </summary>
/// <remarks>
/// <para>
/// It worked its width out by itself, without <c>max-width</c>, <c>min-width</c> and <c>box-sizing</c>, and
/// had no use for <c>auto</c> margins: <c>width: 100px; margin: 0 auto</c> stood at the left of its container.
/// Its border was taken off its width, so one without a <c>width</c> ended short of its container's right.
/// </para>
/// <para>
/// Every number is Chromium 159's: how far the rule, with 1px of border around it, is from the left of its
/// 400px wide container, and how wide it is.
/// </para>
/// </remarks>
public sealed class RuleSideMarginTests
{
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "margin:0", 0, 400)]
    [InlineData("ltr", "margin:0 20px 0 10px", 10, 370)]
    [InlineData("ltr", "width:100px;margin:0 auto", 149, 102)]
    [InlineData("ltr", "width:50%;margin:0 auto", 99, 202)]
    [InlineData("ltr", "max-width:100px;margin:0 auto", 149, 102)]
    [InlineData("ltr", "max-width:100px;margin:0 0 0 auto", 298, 102)]
    [InlineData("ltr", "max-width:100px;margin:0 20px 0 10px", 10, 102)]
    [InlineData("ltr", "width:10%;min-width:100px;margin:0 auto", 149, 102)]
    [InlineData("ltr", "width:100px;box-sizing:border-box;margin:0 auto", 150, 100)]
    [InlineData("rtl", "max-width:100px;margin:0", 298, 102)]
    [InlineData("rtl", "width:100px;margin:0 20px 0 10px", 278, 102)]
    [InlineData("rtl", "margin:0 20px 0 10px", 10, 370)]
    public void It_Has_The_Width_And_The_Margins_Of_A_Block(string direction, string style, double left, double width)
    {
        var page = new LayoutTestPage("400px");
        page.Block.Direction = direction;
        var rule = Rule(page.Block, $"direction:{direction};{style}");
        page.Layout();

        Assert.Equal((left, width), Place(page.Block, rule));
    }

    /// <summary>
    /// In a block 100px wide with <c>zoom: 2</c>, the rule is twice as wide, too, its border with it, and in the
    /// middle of the 200px. It was 100px wide, without its border, and at the left.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Its_Width_Is_Zoomed_As_A_Blocks_Is()
    {
        NativeZoom.Enabled = true;
        try
        {
            var page = new LayoutTestPage("1000px");
            var block = Styled(page.Block, "zoom:2;width:100px");
            var rule = Rule(block, "width:50px;margin:0 auto");
            page.Layout();

            Assert.Equal((48, 104), Place(block, rule));
        }
        finally
        {
            NativeZoom.Enabled = false;
        }
    }

    /// <summary>
    /// A page of no given width is laid out in unbounded space first, to find the width of its content, and a
    /// rule adds none to it. Passes before, too.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void It_Does_Not_Make_An_Unbounded_Page_Wide()
    {
        var page = new LayoutTestPage("99999px");
        var rule = Rule(page.Block, "margin:0 auto");
        page.Layout();

        Assert.InRange(rule.Size.Width, 0, 10);
        Assert.Equal(0, rule.Location.X);
    }

    private static CssBoxHr Rule(CssBox parent, string style)
    {
        var rule = new CssBoxHr(parent, new HtmlTag("hr", true, null), parent.BaseUrl);
        Style(rule, "border:1px solid;" + style);
        return rule;
    }
}
