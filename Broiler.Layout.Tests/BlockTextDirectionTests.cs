using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.MeasuredBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// A block in right-to-left text ends at the right of its container, and one too wide for it reaches out
/// at the left (CSS 2.1 §10.3.3: the left margin gives way), whatever makes it as wide as it is.
/// </summary>
/// <remarks>
/// The numbers are <c>left..right</c> on the page, measured in Chromium 159. The block they are in is
/// 300px wide with <c>direction: rtl</c>, at the left of the page.
/// </remarks>
public sealed class BlockTextDirectionTests
{
    /// <summary>
    /// Control, which passes before and after, as <see cref="BlockSideMarginTests"/> has it: blocks of
    /// 2,000px, of 100px and of other widths, each holding one of 100px. The first had been at 0..2000,
    /// with the one in it at 1900..2000.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "width:2000px", "-1700..300 200..300")]
    [InlineData("rtl", "width:100px", "200..300 200..300")]
    [InlineData("rtl", "width:150%", "-150..300 200..300")]
    [InlineData("rtl", "width:400px;margin-left:5px;margin-right:20px", "-120..280 180..280")]
    [InlineData("rtl", "width:400px;margin-left:auto;margin-right:auto", "-100..300 200..300")]
    [InlineData("rtl", "width:400px;padding-left:6px;padding-right:7px;border-left-width:3px;border-left-style:solid", "-116..300 193..293")]
    [InlineData("rtl", "width:400px;direction:ltr", "-100..300 -100..0")]
    [InlineData("ltr", "width:2000px", "0..2000 0..100")]
    [InlineData("ltr", "width:400px;direction:rtl", "0..400 300..400")]
    public void Control_A_Block_Too_Wide_Reaches_Out_Where_The_Text_Ends(string direction, string style, string places)
    {
        var (page, block) = Block($"direction:{direction}");
        var box = Add(block, "height:20px;" + style);
        var inner = Add(box, "width:100px;height:10px");

        page.Layout();

        Assert.Equal(places, Across(box, inner));
    }

    /// <summary>
    /// Control, which passes before and after: a page whose <c>html</c> or <c>body</c> element is
    /// right-to-left, with a block of 3,000px. The page goes by the <c>body</c> where they differ (CSS
    /// Writing Modes 4 §8).
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "rtl", "0..1024 -1976..1024")]
    [InlineData("ltr", "rtl", "0..1024 -1976..1024")]
    [InlineData("rtl", "ltr", "0..1024 0..3000")]
    [InlineData("ltr", "ltr", "0..1024 0..3000")]
    public void Control_A_Page_Goes_By_Its_Body(string html, string body, string places)
    {
        var page = new LayoutTestPage("1024px");
        page.Root.Boxes.Clear();
        var bodyBox = Add(Add(page.Root, $"direction:{html}", "html"), $"direction:{body}", "body");
        var block = Add(bodyBox, "width:3000px;height:10px");

        page.Layout();

        Assert.Equal(places, Across(bodyBox, block));
    }

    /// <summary>
    /// §10.4: a block that <c>min-width</c> or <c>max-width</c> holds back from filling its container has
    /// its margins solved as one with that width. It kept to its left margin, and <c>margin: 0 auto</c>
    /// did not centre it in either direction.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-width:500px", "0..500", "-200..300")]
    [InlineData("max-width:100px", "0..100", "200..300")]
    [InlineData("max-width:50%", "0..150", "150..300")]
    [InlineData("max-width:400px", "0..300", "0..300")]
    [InlineData("min-width:500px;margin-left:5px;margin-right:20px", "5..505", "-220..280")]
    [InlineData("max-width:100px;margin-left:5px;margin-right:20px", "5..105", "180..280")]
    [InlineData("max-width:100px;margin-left:auto;margin-right:auto", "100..200", "100..200")]
    [InlineData("max-width:100px;margin-left:auto;margin-right:20px", "180..280", "180..280")]
    [InlineData("max-width:100px;margin-left:5px;margin-right:auto", "5..105", "5..105")]
    [InlineData("min-width:500px;margin-left:auto;margin-right:auto", "0..500", "-200..300")]
    [InlineData("max-width:100px;padding-left:4px;border-right-width:6px;border-right-style:solid", "0..110", "190..300")]
    [InlineData("max-width:100px;display:flex", "0..100", "200..300")]
    [InlineData("max-width:100px;display:list-item;list-style-type:none", "0..100", "200..300")]
    public void One_Held_To_A_Width_Is_Placed_By_It(string style, string ltr, string rtl)
    {
        Assert.Equal(ltr, Place("ltr", "height:10px;" + style));
        Assert.Equal(rtl, Place("rtl", "height:10px;" + style));
    }

    /// <summary>
    /// Beside a float 40px wide, one that establishes a formatting context is at the end of the space
    /// the float leaves, or in its middle.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("right", "", "160..260")]
    [InlineData("left", "", "200..300")]
    [InlineData("right", "margin-left:auto;margin-right:auto", "80..180")]
    [InlineData("right", "margin-left:20px", "160..260")]
    public void One_Held_To_A_Width_Is_Beside_A_Float(string side, string margins, string places)
    {
        var (page, block) = Block();
        Add(block, $"float:{side};width:40px;height:30px");
        var box = Add(block, $"overflow:hidden;max-width:100px;height:10px;{margins}");

        page.Layout();

        Assert.Equal(places, Across(box));
    }

    /// <summary>
    /// The legend of a fieldset, which is as wide as its content, and a rule are blocks of their own
    /// width, too. They were at the left, whatever their margins.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "", "0..50")]
    [InlineData("rtl", "", "250..300")]
    [InlineData("rtl", "margin-right:20px", "230..280")]
    [InlineData("ltr", "margin-left:auto;margin-right:auto", "125..175")]
    [InlineData("rtl", "margin-left:auto;margin-right:auto", "125..175")]
    public void A_Legend_And_A_Rule_Are_Placed_By_Their_Width(string direction, string margins, string places)
    {
        var (page, block) = Block($"direction:{direction}");
        var legend = Add(Add(block, "", "fieldset"), margins, "legend");
        Add(legend, "width:50px;height:10px");
        var rule = new CssBoxHr(block, new HtmlTag("hr", false, null), new Uri("file:///rule.html"));
        rule.InheritStyle(block);
        LayoutTestPage.Style(rule, "width:50px;height:0;" + margins);

        page.Layout();

        Assert.Equal(places, Across(legend));
        Assert.Equal(places, Across(rule));
    }

    /// <summary>
    /// Columns follow one another from the right, and those that are too many go on at the left. In each,
    /// blocks are where the text starts.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "column-count:3;column-gap:6px", "", "204..300 102..198 0..96")]
    [InlineData("rtl", "column-count:3;column-gap:6px", "width:20px", "280..300 178..198 76..96")]
    [InlineData("rtl", "column-count:2;column-gap:10px;height:10px;column-fill:auto", "width:20px", "280..300 125..145 -30..-10")]
    [InlineData("rtl", "column-count:3;column-gap:6px;padding-left:5px;padding-right:7px", "", "209..305 107..203 5..101")]
    [InlineData("rtl", "column-count:3;column-gap:6px;direction:ltr", "width:20px", "0..20 102..122 204..224")]
    [InlineData("ltr", "column-count:3;column-gap:6px", "", "0..96 102..198 204..300")]
    [InlineData("ltr", "column-count:3;column-gap:6px;padding-left:5px;padding-right:7px", "", "5..101 107..203 209..305")]
    public void Columns_Follow_One_Another_From_The_Start_Of_The_Text(string direction, string columns, string style, string places)
    {
        var page = new LayoutTestPage("1024px");
        var block = Add(page.Block, $"width:300px;direction:{direction};{columns}");
        var boxes = Enumerable.Range(0, 3).Select(_ => Add(block, "height:10px;" + style)).ToArray();

        page.Layout();

        Assert.Equal(places, Across(boxes));
    }

    /// <summary>
    /// The marker of a list item is outside it on the side its text starts at, 5px from it: at the
    /// right of a right-to-left item, by the direction of the item and not that of the list. It was at
    /// the left, away from the text. The side is Chromium's, the 5px are this engine's own.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "ltr", "33..41")]
    [InlineData("rtl", "rtl", "259..267")]
    [InlineData("rtl", "ltr", "33..41")]
    public void A_Marker_Is_On_The_Side_The_Text_Starts_At(string list, string item, string places)
    {
        var (page, block) = Block($"direction:{list};padding-left:46px;padding-right:46px;width:208px");
        var box = Add(block, $"direction:{item};display:list-item;list-style-type:disc;height:16px");

        page.Layout();

        var marker = box.ListItemMarkerBox!;
        Assert.Equal(places, WordsAcross(marker));
    }

    /// <summary>
    /// CSS Overflow 4 §4: the ellipsis of a block clamped to its first line is at the end of the line,
    /// its left in right-to-left text, after the words that leave it room. It stood outside the block at
    /// the right, and took all the words but one. The end is Chromium's, the numbers those of the 8px
    /// characters here.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "0..24 32..56 56..64")]
    [InlineData("rtl", "56..80 24..48 16..24")]
    public void The_Ellipsis_Of_A_Clamped_Block_Is_At_The_End_Of_Its_Line(string direction, string places)
    {
        var page = new LayoutTestPage("1024px");
        var block = Add(page.Block, $"width:80px;direction:{direction};line-clamp:1");
        AddText(block, "אבג דהו זחט");

        page.Layout();

        Assert.Equal(places, string.Join(' ', block.LineBoxes[0].Words.Select(word => $"{word.Left}..{word.Right}")));
    }

    private static string Place(string direction, string style)
    {
        var (page, block) = Block($"direction:{direction}");
        var box = Add(block, style);

        page.Layout();

        return Across(box);
    }

    private static (LayoutTestPage Page, CssBox Block) Block(string style = "")
    {
        var page = new LayoutTestPage("1024px");
        return (page, Add(page.Block, "width:300px;direction:rtl;" + style));
    }
}
