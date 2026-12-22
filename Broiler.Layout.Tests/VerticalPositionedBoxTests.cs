using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.MeasuredBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// Positioned boxes in vertical text are where the text has their containing block. In
/// <c>vertical-rl</c>, whose lines and blocks go from right to left, a block too wide for its container
/// reaches out at the left (CSS Writing Modes 4 §3.1), and what is positioned in it is there, too.
/// </summary>
/// <remarks>
/// <para>
/// Vertical text is laid out as horizontal text and turned after that. The blocks and lines in it are
/// turned, but the positioned boxes stayed where they had been put before: a box in a block that reached
/// out at the left was as far in as if the block reached out at the right, and one without insets was at
/// the left of its container, where such text ends.
/// </para>
/// <para>
/// The numbers are <c>left..right</c> and <c>top..bottom</c> on the page, measured in Chromium 159. The
/// container is 300px wide and 200px high, at the top left of the page, and the boxes are 100px wide and
/// 10px high.
/// </para>
/// </remarks>
public sealed class VerticalPositionedBoxTests
{
    /// <summary>
    /// In a positioned block 2,000px wide and 100px high. The one this was found with has
    /// <c>left: 900px</c>, and was at 900..1000.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("left:900px;top:0", "-800..-700", "0..10")]
    [InlineData("left:0;top:0", "-1700..-1600", "0..10")]
    [InlineData("right:0;top:0", "200..300", "0..10")]
    [InlineData("right:0;bottom:0", "200..300", "90..100")]
    [InlineData("left:10%;top:10%", "-1500..-1400", "10..20")]
    [InlineData("left:5px;top:7px;margin-left:4px;margin-top:3px", "-1691..-1591", "10..20")]
    [InlineData("right:5px;top:7px;margin-right:4px;padding-left:6px;border-top-width:2px;border-top-style:solid", "185..291", "7..19")]
    [InlineData("left:5px;right:15px;top:7px", "185..285", "7..17")]
    [InlineData("top:5px", "200..300", "5..15")]
    [InlineData("left:5px", "-1695..-1595", "0..10")]
    [InlineData("", "200..300", "0..10")]
    [InlineData("margin-right:4px;margin-top:3px", "196..296", "3..13")]
    public void In_A_Block_Too_Wide_For_It(string style, string across, string down)
    {
        var (page, container) = Container("vertical-rl", "ltr");
        var block = Add(container, "position:relative;width:2000px;height:100px");
        var box = Add(block, "position:absolute;width:100px;height:10px;" + style);

        page.Layout();

        Assert.Equal("-1700..300", Across(block));
        Assert.Equal(across, Across(box));
        Assert.Equal(down, Down(box));
    }

    /// <summary>
    /// The start of a line is its top, and in right-to-left text its bottom. The first line, and with it
    /// a box without insets, is at the right in <c>vertical-rl</c> and at the left in the other two.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical-rl", "ltr", "", "200..300", "0..10")]
    [InlineData("vertical-rl", "rtl", "", "200..300", "190..200")]
    [InlineData("vertical-lr", "ltr", "", "0..100", "0..10")]
    [InlineData("vertical-lr", "rtl", "", "0..100", "190..200")]
    [InlineData("sideways-lr", "ltr", "", "0..100", "190..200")]
    [InlineData("sideways-lr", "rtl", "", "0..100", "0..10")]
    [InlineData("vertical-rl", "ltr", "margin-top:1px;margin-right:2px;margin-bottom:3px;margin-left:4px", "198..298", "1..11")]
    [InlineData("vertical-rl", "rtl", "margin-top:1px;margin-right:2px;margin-bottom:3px;margin-left:4px", "198..298", "187..197")]
    [InlineData("vertical-lr", "rtl", "margin-top:1px;margin-right:2px;margin-bottom:3px;margin-left:4px", "4..104", "187..197")]
    [InlineData("vertical-rl", "ltr", "width:1000px", "-700..300", "0..10")]
    [InlineData("vertical-rl", "ltr", "width:20px;height:500px", "280..300", "0..500")]
    [InlineData("vertical-rl", "rtl", "width:20px;height:500px", "280..300", "-300..200")]
    public void Without_Insets_It_Is_At_The_Start_Of_The_First_Line(
        string writingMode, string direction, string style, string across, string down)
    {
        foreach (string position in (string[])["absolute", "fixed"])
        {
            var (page, container) = Container(writingMode, direction);
            var box = Add(container, $"position:{position};width:100px;height:10px;{style}");

            page.Layout();

            Assert.Equal(across, Across(box));
            Assert.Equal(down, Down(box));
        }
    }

    /// <summary>After a block 30px wide it is beside it, on the side the blocks go on to.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical-rl", "270..300", "170..270")]
    [InlineData("vertical-lr", "0..30", "30..130")]
    public void Without_Insets_It_Is_Beside_The_Block_Before_It(string writingMode, string before, string places)
    {
        var (page, container) = Container(writingMode, "ltr");
        var block = Add(container, "width:30px;height:50px");
        var box = Add(container, "position:absolute;width:100px;height:10px");

        page.Layout();

        Assert.Equal(before, Across(block));
        Assert.Equal(places, Across(box));
        Assert.Equal("0..10", Down(box));
    }

    /// <summary>The container's padding and border are around the text it starts in.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical-rl", "ltr", "218..318", "6..16")]
    [InlineData("vertical-rl", "rtl", "218..318", "196..206")]
    [InlineData("vertical-lr", "ltr", "18..118", "6..16")]
    public void Without_Insets_It_Is_Inside_The_Padding(string writingMode, string direction, string across, string down)
    {
        var (page, container) = Container(writingMode, direction,
            "padding-top:1px;padding-right:20px;padding-bottom:3px;padding-left:10px;"
            + "border-top-width:5px;border-right-width:6px;border-bottom-width:7px;border-left-width:8px;"
            + "border-top-style:solid;border-right-style:solid;border-bottom-style:solid;border-left-style:solid");
        var box = Add(container, "position:absolute;width:100px;height:10px");

        page.Layout();

        Assert.Equal(across, Across(box));
        Assert.Equal(down, Down(box));
    }

    /// <summary>
    /// Of two insets and a size, the one at the side the text starts at is kept to: <c>right</c> in
    /// <c>vertical-rl</c>, and <c>bottom</c> where the lines start at the bottom.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical-rl", "ltr", "185..285", "5..15")]
    [InlineData("vertical-rl", "rtl", "185..285", "175..185")]
    [InlineData("vertical-lr", "ltr", "5..105", "5..15")]
    [InlineData("vertical-lr", "rtl", "5..105", "175..185")]
    [InlineData("sideways-lr", "ltr", "5..105", "175..185")]
    public void Of_Two_Insets_It_Keeps_To_The_One_At_The_Start(string writingMode, string direction, string across, string down)
    {
        var (page, container) = Container(writingMode, direction, "position:relative");
        var box = Add(container, "position:absolute;left:5px;right:15px;top:5px;bottom:15px;width:100px;height:10px");

        page.Layout();

        Assert.Equal(across, Across(box));
        Assert.Equal(down, Down(box));
    }

    /// <summary>
    /// What is in the box is where the box is, and a positioned box in it, too; and one positioned in a
    /// box around the vertical text is where that has it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void What_It_Holds_And_What_Is_Held_Outside()
    {
        var page = new LayoutTestPage("1024px");
        var outer = Add(page.Block, "position:relative;width:500px;height:400px");
        var container = Add(outer, "width:300px;height:200px;writing-mode:vertical-rl");
        var outside = Add(container, "position:absolute;left:7px;top:9px;width:100px;height:10px");
        var block = Add(container, "position:relative;width:1000px;height:100px");
        var box = Add(block, "position:absolute;left:50px;top:10px;width:200px;height:50px;writing-mode:horizontal-tb");
        var inner = Add(box, "width:20px;height:5px");
        var corner = Add(box, "position:absolute;right:0;bottom:0;width:20px;height:10px");

        page.Layout();

        Assert.Equal("7..107 -700..300 -650..-450 -650..-630 -470..-450", Across(outside, block, box, inner, corner));
        Assert.Equal("9..19 0..100 10..60 10..15 50..60", Down(outside, block, box, inner, corner));
    }

    /// <summary>
    /// A box in a vertical inline-block, float or positioned box, which are moved once they are laid out,
    /// goes with it; laid out a second time, it is in the same place.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:inline-block;vertical-align:top", "ltr", "130..210", "140..160 199..210")]
    [InlineData("display:inline-block;vertical-align:top", "rtl", "90..170", "100..120 159..170")]
    [InlineData("float:right", "ltr", "220..300", "230..250 289..300")]
    [InlineData("float:left", "rtl", "0..80", "10..30 69..80")]
    [InlineData("position:absolute;right:9px", "ltr", "211..291", "221..241 280..291")]
    [InlineData("position:absolute", "rtl", "90..170", "100..120 159..170")]
    public void It_Goes_With_The_Vertical_Box_It_Is_In(string style, string direction, string container, string places)
    {
        var page = new LayoutTestPage("1024px");
        var block = Add(page.Block, $"position:relative;width:300px;height:300px;direction:{direction}");
        Add(block, "display:inline-block;vertical-align:top;width:130px;height:10px");
        var vertical = Add(block, $"{style};width:80px;height:60px;writing-mode:vertical-rl", style.Contains("position") ? "span" : "div");
        if (style.Contains("position"))
            LayoutTestPage.Style(vertical, "display:inline");
        LayoutTestPage.Style(vertical, "position:" + (style.Contains("position") ? "absolute" : "relative"));
        var held = Add(vertical, "position:absolute;left:10px;top:5px;width:20px;height:10px");
        var atRest = Add(vertical, "position:absolute;width:11px;height:10px");

        for (int i = 0; i < 2; i++)
        {
            page.Layout();

            Assert.Equal(container, Across(vertical));
            Assert.Equal(places, Across(held, atRest));
        }
    }

    /// <summary>
    /// A vertical box in right-to-left horizontal text is at its right, whether it fits or not, and is
    /// placed by its width: 60px wide and 80px high, it was at 220px, as a box 80px wide is.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:60px", "240..300", "280..300")]
    [InlineData("width:500px", "-200..300", "280..300")]
    [InlineData("width:60px;margin-left:7px;margin-right:5px", "235..295", "275..295")]
    [InlineData("width:60px;margin-left:auto;margin-right:auto", "120..180", "160..180")]
    [InlineData("width:60px;position:absolute", "240..300", "280..300")]
    [InlineData("width:60px;position:absolute;right:10px", "230..290", "270..290")]
    [InlineData("width:60px;position:absolute;left:10px;right:20px", "220..280", "260..280")]
    [InlineData("width:60px;position:absolute;left:10px;right:20px;margin-left:auto;margin-right:auto", "115..175", "155..175")]
    [InlineData("width:60px;float:right", "240..300", "280..300")]
    [InlineData("width:60px;overflow:hidden", "240..300", "280..300")]
    public void A_Vertical_Box_In_Right_To_Left_Text_Is_At_Its_Right(string style, string places, string inner)
    {
        var page = new LayoutTestPage("1024px");
        var block = Add(page.Block, "position:relative;width:300px;height:200px;direction:rtl");
        var vertical = Add(block, $"height:80px;writing-mode:vertical-rl;{style}");
        var box = Add(vertical, "width:20px;height:30px");

        page.Layout();

        Assert.Equal(places, Across(vertical));
        Assert.Equal(inner, Across(box));
    }

    /// <summary>
    /// A vertical box beside a float is as far from it as its width leaves it, where a right-to-left
    /// block has it at the right.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Vertical_Box_Beside_A_Float_Is_Placed_By_Its_Width()
    {
        var page = new LayoutTestPage("1024px");
        var block = Add(page.Block, "width:300px;direction:rtl");
        Add(block, "float:right;width:40px;height:100px");
        var vertical = Add(block, "overflow:hidden;width:60px;height:80px;writing-mode:vertical-rl");
        var other = Add(block, "float:right;width:30px;height:20px;writing-mode:vertical-lr");

        page.Layout();

        Assert.Equal("200..260 230..260", Across(vertical, other));
    }

    private static (LayoutTestPage Page, CssBox Container) Container(string writingMode, string direction, string style = "")
    {
        var page = new LayoutTestPage("1024px");
        return (page, Add(page.Block, $"width:300px;height:200px;writing-mode:{writingMode};direction:{direction};{style}"));
    }
}
