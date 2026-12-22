using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.MeasuredBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// Where a box has both <c>left</c> and <c>right</c> and cannot keep to both, it is <c>right</c> it keeps
/// to in a right-to-left containing block (CSS 2.1 §10.3.7 and §9.4.3).
/// </summary>
/// <remarks>
/// <para>
/// It kept to <c>left</c> whatever the direction.
/// </para>
/// <para>
/// The numbers are <c>left..right</c> on the page, measured in Chromium 159, in a positioned block 300px
/// wide at the left of the page.
/// </para>
/// </remarks>
public sealed class InsetTextDirectionTests
{
    /// <summary>
    /// A 100px box with <c>left: 5px; right: 15px</c> is 15px from the right of a right-to-left block and
    /// 5px from the left of the other. One <c>auto</c> margin takes what is left on its side in either,
    /// and two share it, unless the box is too wide and there is nothing.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:100px", "5..105", "185..285")]
    [InlineData("width:400px", "5..405", "-115..285")]
    [InlineData("width:100px;margin-left:3px;margin-right:4px", "8..108", "181..281")]
    [InlineData("width:100px;margin-left:auto;margin-right:auto", "95..195", "95..195")]
    [InlineData("width:400px;margin-left:auto;margin-right:auto", "5..405", "-115..285")]
    [InlineData("width:100px;margin-left:auto", "185..285", "185..285")]
    [InlineData("width:100px;margin-right:auto", "5..105", "5..105")]
    [InlineData("width:50%", "5..155", "135..285")]
    [InlineData("width:100px;padding-left:7px;border-right-width:3px;border-right-style:solid", "5..115", "175..285")]
    [InlineData("max-width:100px", "5..105", "185..285")]
    [InlineData("min-width:400px", "5..405", "-115..285")]
    [InlineData("", "5..285", "5..285")]
    public void A_Box_Keeps_To_The_Side_The_Text_Starts_At(string style, string ltr, string rtl)
    {
        Assert.Equal(ltr, Place("ltr"));
        Assert.Equal(rtl, Place("rtl"));

        string Place(string direction)
        {
            var (page, block) = Block(direction);
            var box = Add(block, "position:absolute;left:5px;right:15px;height:10px;" + style);

            page.Layout();

            return Across(box);
        }
    }

    /// <summary>Control, which passes before and after: with one of the two there is nothing to choose.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("left:5px", "5..105")]
    [InlineData("right:15px", "185..285")]
    [InlineData("left:-10%", "-30..70")]
    [InlineData("right:-10%", "230..330")]
    public void Control_One_Inset_Is_Kept_To_In_Either_Direction(string style, string places)
    {
        foreach (string direction in (string[])["ltr", "rtl"])
        {
            var (page, block) = Block(direction);
            var box = Add(block, "position:absolute;width:100px;height:10px;" + style);

            page.Layout();

            Assert.Equal(places, Across(box));
        }
    }

    /// <summary>
    /// It is the direction of the containing block that counts, not that of the box or of what is
    /// between them; and for a fixed box that of the page, which is its body's.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void It_Goes_By_The_Containing_Block()
    {
        var (page, block) = Block("rtl");
        var box = Add(Add(block, "direction:ltr"), "position:absolute;left:5px;right:15px;width:100px;height:10px;direction:ltr");

        page.Layout();

        Assert.Equal("185..285", Across(box));

        var fixedPage = new LayoutTestPage("1024px");
        fixedPage.Root.Boxes.Clear();
        var body = Add(Add(fixedPage.Root, "", "html"), "direction:rtl", "body");
        var fixedBox = Add(Add(body, "direction:ltr"), "position:fixed;left:5px;right:15px;width:100px;height:10px");

        fixedPage.Layout();

        Assert.Equal("909..1009", Across(fixedBox));
    }

    /// <summary>
    /// A relatively positioned box is shifted by <c>right</c> alone in a right-to-left block, and by
    /// <c>left</c> alone in the other. The boxes are 100px wide, and at the block's start, or its left
    /// for the float.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "left:5px;right:20px", "5..105", "180..280")]
    [InlineData("", "left:5px", "5..105", "205..305")]
    [InlineData("", "right:20px", "-20..80", "180..280")]
    [InlineData("", "left:10%;right:20%", "30..130", "140..240")]
    [InlineData("display:inline-block;vertical-align:top", "left:5px;right:20px", "5..105", "180..280")]
    [InlineData("float:left", "left:5px;right:20px", "5..105", "-20..80")]
    public void A_Relative_Box_Is_Shifted_By_One_Of_Them(string kind, string insets, string ltr, string rtl)
    {
        foreach (var (direction, places) in ((string, string)[])[("ltr", ltr), ("rtl", rtl)])
        {
            var (page, block) = Block(direction);
            var box = Add(block, $"position:relative;width:100px;height:10px;{kind};{insets}");

            page.Layout();

            Assert.Equal(places, Across(box));
        }
    }

    private static (LayoutTestPage Page, CssBox Block) Block(string direction)
    {
        var page = new LayoutTestPage("1024px");
        return (page, Add(page.Block, $"position:relative;width:300px;height:50px;direction:{direction}"));
    }
}
