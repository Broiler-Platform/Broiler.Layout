using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A grid holds its items to a <c>min-height</c> or a <c>max-height</c> of <c>max-content</c>, <c>min-content</c> or
/// <c>fit-content</c>, the height that their content gives them (CSS Sizing 3 §5.1), also where it stretches them to their area.
/// </summary>
/// <remarks>
/// <para>
/// Before these tests, it held them to lengths alone. <c>max-height: max-content</c> is how a card in a row of cards says that it is
/// not to be stretched, and it was as tall as the row.
/// </para>
/// <para>
/// All heights are those of Chromium 159, but for one of a field (<see cref="A_Button_And_A_Field"/>). Unless a test says
/// otherwise, the grid has a column of 200px and a row of 120px, and the item holds a box of 60px by 10px. The heights are those
/// of <see cref="Heights"/>. Each test writes <c>max-content</c>, and is run with the other two in its place as well.
/// </para>
/// </remarks>
public sealed class GridItemHeightLimitsByContentTests
{
    private const string Area = "display:grid;grid-template-columns:200px;grid-template-rows:120px";
    private const string OneColumn = "display:grid;grid-template-columns:200px";
    private const string Column = "display:flex;flex-direction:column;";
    private const string Most = "max-height:max-content", LeastAndLess = "min-height:max-content;max-height:8px";
    private const string Box = "width:60px;height:10px";

    /// <summary>
    /// Whatever kind of box the item is. The padding and the borders go on top of the content, whichever box <c>box-sizing</c>
    /// names, the minimum wins over the maximum, and the item is aligned as tall as it comes out.
    /// </summary>
    [Theory]
    [InlineData("", "0+10(0+10)")]
    [InlineData("display:flex;", "0+10(0+10)")]
    [InlineData("display:flex;align-items:center;", "0+10(0+10)")]
    [InlineData(Column, "0+10(0+10)")]
    [InlineData("display:flow-root;", "0+10(0+10)")]
    [InlineData("overflow:hidden;", "0+10(0+10)")]
    [InlineData("padding:5px;border:1px solid;", "0+22(0+10)")]
    [InlineData("padding:5px;border:1px solid;box-sizing:border-box;", "0+22(0+10)")]
    [InlineData("align-self:center;", "55+10(0+10)")]
    [InlineData("align-self:end;", "110+10(0+10)")]
    [InlineData("margin:auto 0;", "55+10(0+10)")]
    [InlineData("margin:10px 0;", "10+10(0+10)")]
    public void An_Item_Is_As_Tall_As_Its_Content(string item, string heights)
    {
        foreach (string limit in (string[])[Most, LeastAndLess, "height:50%;" + Most, "height:5%;min-height:max-content"])
            AssertHeights(heights, Area, item + limit, [Box]);
    }

    /// <summary>What another item makes a row tall enough for, or a length holds the item to.</summary>
    [Theory]
    [InlineData("display:grid;grid-template-columns:200px 50px", Most, "0+10(0+10) 0+20")]
    [InlineData("display:grid;grid-template-columns:200px 50px", LeastAndLess, "0+10(0+10) 0+20")]
    [InlineData("display:grid;grid-template-columns:200px 50px", Column + Most, "0+10(0+10) 0+20")]
    [InlineData("display:grid;grid-template-columns:200px 50px", "margin:auto 0;" + LeastAndLess, "5+10(0+10) 0+20")]
    [InlineData(Area + ";grid-template-columns:200px 50px", Most + ";min-height:60px", "0+60(0+10) 0+20")]
    public void Beside_Another_Item(string grid, string item, string heights) => AssertHeights(heights, grid, item, [Box], next: "height:20px");

    /// <summary>
    /// A column does not flex the boxes in it into the length that the minimum wins over: they were 2.7px and 4px tall there.
    /// </summary>
    [Theory]
    [InlineData(Column + LeastAndLess)]
    [InlineData(Column + Most)]
    [InlineData(Column + "height:50%;" + Most)]
    public void A_Column_Has_Room_For_What_Is_In_It(string item) =>
        AssertHeights("0+25(0+10 10+15)", Area, item, [Box, "width:60px;height:15px"]);

    /// <summary>
    /// A button, too. The last two are controls, of a field, whose limits hold it as they did. By its content, a field is as tall
    /// as its lines, and layout does not know those: browsers make the last one 32px tall, for two of them.
    /// </summary>
    [Theory]
    [InlineData("button", Most, "0+10(0+10)")]
    [InlineData("button", LeastAndLess, "0+10(0+10)")]
    [InlineData("button", "height:5%;min-height:max-content", "0+10(0+10)")]
    [InlineData("button", "align-self:center;height:50%;" + Most, "55+10(0+10)")]
    [InlineData("button", "padding:5px;border:1px solid;" + Most, "0+22(0+10)")]
    [InlineData("textarea", "height:20px;min-height:stretch", "0+120(0+10)")]
    [InlineData("textarea", "height:20px;min-height:max-content", "0+20(0+10)")]
    public void A_Button_And_A_Field(string tag, string item, string heights) => AssertHeights(heights, Area, item, [Box], tag: tag);

    /// <summary>An item with nothing in it is as tall as its padding, or as its <c>contain-intrinsic-size</c>.</summary>
    [Theory]
    [InlineData(Most, "0+0")]
    [InlineData("height:50%;" + Most, "0+0")]
    [InlineData("padding:5px;" + Most, "0+10")]
    [InlineData("contain:size;contain-intrinsic-height:30px;" + Most, "0+30")]
    [InlineData("display:flex;" + Most, "0+0")]
    [InlineData("align-self:center;height:50%;" + Most, "60+0")]
    [InlineData("display:grid;grid-template-rows:40px auto;" + Most, "0+120")]
    public void An_Empty_Item(string item, string heights) => AssertHeights(heights, Area, item, []);

    /// <summary>
    /// A percentage in an item with a height, or that its area stretches, refers to the height that the item has but for these
    /// limits, and what it comes to is the content they go by. In any other item it is <c>auto</c>. The box in the item is around
    /// one 15px tall.
    /// </summary>
    [Theory]
    [InlineData(Most, "0+120(0+120(0+15))")]
    [InlineData(LeastAndLess, "0+8(0+8(0+15))")]
    [InlineData("height:50%;" + Most, "0+60(0+60(0+15))")]
    [InlineData("height:5%;min-height:max-content", "0+6(0+6(0+15))")]
    [InlineData(Most + ";min-height:60px", "0+120(0+120(0+15))")]
    [InlineData("display:flex;" + Most, "0+120(0+120(0+15))")]
    [InlineData("display:flex;" + LeastAndLess, "0+8(0+8(0+15))")]
    [InlineData(Column + Most, "0+120(0+120(0+15))")]
    [InlineData("padding:5px;" + Most, "0+120(0+110(0+15))")]
    [InlineData("align-self:center;height:50%;" + Most, "30+60(0+60(0+15))")]
    [InlineData("align-self:center;" + LeastAndLess, "52.5+15(0+15(0+15))")]
    [InlineData("margin:auto 0;" + LeastAndLess, "52.5+15(0+15(0+15))")]
    public void A_Percentage_In_An_Item(string item, string heights) => AssertHeights(heights, Area, item, ["height:100%"], inner: "height:15px");

    /// <summary>
    /// So the boxes in an item keep the height that a percentage gives them there, also where the item comes out less tall. A flex
    /// container aligns them in the height that it comes out with. Each item holds a box a quarter as tall, and another.
    /// </summary>
    [Theory]
    [InlineData(Most, "height:40px", "0+70(0+30 30+40)")]
    [InlineData("height:50%;" + Most, "height:40px", "0+55(0+15 15+40)")]
    [InlineData("min-height:max-content;max-height:40px", "height:40px", "0+50(0+10 10+40)")]
    [InlineData("padding:5px;" + Most, "height:40px", "0+77.5(0+27.5 27.5+40)")]
    [InlineData("align-self:center;height:50%;" + Most, "height:40px", "32.5+55(0+15 15+40)")]
    [InlineData("display:flex;align-items:center;" + Most, Box, "0+30(0+30 10+10)")]
    [InlineData("display:flex;align-items:center;height:50%;" + Most, Box, "0+15(0+15 2.5+10)")]
    [InlineData(Column + Most, "height:20px", "0+50(0+30 30+20)")]
    [InlineData(Column + "justify-content:center;" + Most, "height:20px", "0+50(0+30 30+20)")]
    public void A_Percentage_Refers_To_The_Height_Without_The_Limit(string item, string next, string heights) =>
        AssertHeights(heights, Area, item, ["height:25%", next]);

    /// <summary>
    /// The other limit can be a percentage, which is one of the area, and holds the item before what is in it is laid out: a box
    /// centred in 150px was 70px down in an item 90px tall.
    /// </summary>
    [Theory]
    [InlineData(Area, "display:flex;align-items:center;height:150px;max-height:60%;min-height:max-content", "0+72(31+10)")]
    [InlineData(OneColumn, "display:flex;align-items:center;height:150px;max-height:60%;min-height:max-content", "0+90(40+10)")]
    [InlineData(Area, "height:20px;min-height:60%;" + Most, "0+72(0+10)")]
    [InlineData(Area, "align-self:start;min-height:50%;" + Most, "0+60(0+10)")]
    [InlineData(Area, "align-self:center;max-height:5%;min-height:max-content", "55+10(0+10)")]
    public void The_Other_Limit_Can_Be_A_Percentage(string grid, string item, string heights) => AssertHeights(heights, grid, item, [Box]);

    /// <summary>
    /// It holds the item before what is in it is laid out, also where that fills the item: the content is no taller than what the
    /// percentage leaves.
    /// </summary>
    [Theory]
    [InlineData(Area, "height:150px;max-height:60%;min-height:max-content", "height:100%", "0+72(0+72)")]
    [InlineData(Area, "display:flex;height:150px;max-height:60%;min-height:max-content", "width:60px", "0+72(0+72)")]
    [InlineData(Area, Column + "height:150px;max-height:60%;min-height:max-content", "height:100%", "0+72(0+72)")]
    [InlineData(Area, "display:grid;height:150px;max-height:60%;min-height:max-content", "width:60px", "0+72(0+72)")]
    [InlineData(OneColumn, "height:150px;max-height:60%;min-height:max-content", "height:100%", "0+90(0+90)")]
    public void What_Fills_An_Item_Goes_By_The_Percentage(string grid, string item, string content, string heights) =>
        AssertHeights(heights, grid, item, [content]);

    /// <summary>
    /// And a container that comes out as tall as the area has it aligns what is in it in that, and not in the height of its content,
    /// which the maximum is.
    /// </summary>
    [Theory]
    [InlineData("display:flex;align-items:center;height:150px;min-height:40%;" + Most, "0+48(19+10)")]
    [InlineData("display:flex;align-items:center;height:50%;min-height:40%;" + Most, "0+48(19+10)")]
    [InlineData("display:flex;align-items:flex-end;align-self:start;min-height:40%;" + Most, "0+48(38+10)")]
    [InlineData("display:flex;align-items:center;padding:5px;height:20px;min-height:40%;" + Most, "0+58(19+10)")]
    [InlineData("display:flex;align-items:center;min-height:stretch;" + Most, "0+120(55+10)")]
    [InlineData(Column + "justify-content:center;height:20px;min-height:40%;" + Most, "0+48(19+10)")]
    [InlineData(Column + "justify-content:center;min-height:stretch;" + Most, "0+120(55+10)")]
    public void A_Container_Aligns_In_The_Height_That_The_Area_Leaves_It(string item, string heights) =>
        AssertHeights(heights, Area, item, [Box]);

    /// <summary>
    /// So can it be <c>stretch</c>, the height of the area. The minimum wins there, too: beside <c>max-height: stretch</c>, one by
    /// the content was held to the area.
    /// </summary>
    [Theory]
    [InlineData("min-height:stretch;" + Most, Box, "0+120(0+10)")]
    [InlineData("align-self:start;min-height:stretch;" + Most, Box, "0+120(0+10)")]
    [InlineData("margin:5px;min-height:stretch;" + Most, Box, "5+110(0+10)")]
    [InlineData("max-height:stretch;min-height:max-content", "height:150px", "0+150(0+150)")]
    [InlineData("align-self:start;max-height:stretch;min-height:max-content", "height:150px", "0+150(0+150)")]
    [InlineData("height:300px;max-height:stretch;min-height:max-content", "height:150px", "0+150(0+150)")]
    [InlineData("max-height:stretch;min-height:max-content", Box, "0+120(0+10)")]
    public void The_Other_Limit_Can_Be_Stretch(string item, string content, string heights) => AssertHeights(heights, Area, item, [content]);

    /// <summary>
    /// What is positioned in the item by its bottom edge goes by the height that the item comes out with, also where a percentage
    /// of the area has the last word on that.
    /// </summary>
    [Theory]
    [InlineData(Area, Most, "top:0;bottom:0", "0+10(0+10 0+10)")]
    [InlineData(Area, Most, "bottom:0;height:5px", "0+10(0+10 5+5)")]
    [InlineData(Area, "min-height:40%;" + Most, "top:0;bottom:0", "0+48(0+10 0+48)")]
    [InlineData(Area, "height:50%;min-height:30%;" + Most, "top:0;bottom:0", "0+36(0+10 0+36)")]
    [InlineData(Area, "align-self:center;min-height:50%;" + Most, "top:0;bottom:0", "30+60(0+10 0+60)")]
    [InlineData(Area, "max-height:5%;min-height:max-content", "top:0;bottom:0", "0+10(0+10 0+10)")]
    [InlineData(Area, "min-height:120%;" + Most, "bottom:0;height:5px", "0+144(0+10 139+5)")]
    [InlineData(OneColumn, "min-height:200%;" + Most, "top:0;bottom:0", "0+20(0+10 0+20)")]
    [InlineData(OneColumn, "min-height:200%;" + Most, "bottom:0;height:5px", "0+20(0+10 15+5)")]
    public void A_Box_Positioned_In_An_Item(string grid, string item, string positioned, string heights) =>
        AssertHeights(heights, grid, "position:relative;" + item, [Box, "position:absolute;" + positioned]);

    /// <summary>So does it in an item with nothing else in it, which has no height then but for its limits.</summary>
    [Theory]
    [InlineData(Most, "top:0;bottom:0", "0+0(0+0)")]
    [InlineData(Most, "bottom:0;height:5px", "0+0(-5+5)")]
    [InlineData("min-height:20px;" + Most, "top:0;bottom:0", "0+20(0+20)")]
    [InlineData("height:50%;min-height:40%;" + Most, "top:50%;height:50%", "0+48(24+24)")]
    public void A_Box_Positioned_In_An_Empty_Item(string item, string positioned, string heights) =>
        AssertHeights(heights, Area, "position:relative;" + item, ["position:absolute;" + positioned]);

    /// <summary>The rows of a grid in the item stretch with it, those that go by their content, and are its content then.</summary>
    [Theory]
    [InlineData("", "0+120(0+10)", "0+10(0+10)")]
    [InlineData("align-content:start;", "0+10(0+10)", "0+10(0+10)")]
    [InlineData("grid-template-rows:20px;", "0+20(0+10)", "0+20(0+10)")]
    [InlineData("grid-template-rows:auto 20px;", "0+120(0+10)", "0+30(0+10)")]
    public void A_Grid_In_An_Item(string item, string atMost, string atLeast)
    {
        AssertHeights(atMost, Area, $"display:grid;{item}{Most}", [Box]);
        AssertHeights(atLeast, Area, $"display:grid;{item}{LeastAndLess}", [Box]);
    }

    /// <summary>
    /// The room that <c>align-content</c> leaves above the rows is not content. A grid in any container counted it: with rows at its
    /// end, it was as tall as without the limit.
    /// </summary>
    [Theory]
    [InlineData(Area, "align-content:end;" + Most, "0+10(110+10)")]
    [InlineData(Area, "align-content:center;" + Most, "0+10(55+10)")]
    [InlineData(Area, "align-content:end;" + LeastAndLess, "0+10(-2+10)")]
    [InlineData(Area, "align-content:end;grid-template-rows:auto 20px;height:100px;" + Most, "0+30(70+10)")]
    [InlineData("height:120px", "align-content:end;height:100px;" + Most, "0+10(90+10)")]
    [InlineData("height:120px", "align-content:center;height:100px;min-height:40px;" + Most, "0+40(45+10)")]
    [InlineData("display:flex;height:120px", "align-content:end;height:100px;" + Most, "0+10(90+10)")]
    public void A_Grid_That_Aligns_Its_Rows(string container, string item, string heights) =>
        AssertHeights(heights, container, "display:grid;" + item, [Box]);

    /// <summary>
    /// Controls, which pass before and after: an item that a ratio gives its width from its height is as tall by that width as it
    /// is, and one that gets its height from its width has it already.
    /// </summary>
    [Theory]
    [InlineData("aspect-ratio:2;align-self:stretch;" + Most, "0+120(0+10)")]
    [InlineData("aspect-ratio:2;justify-self:start;" + Most, "0+120(0+10)")]
    [InlineData("aspect-ratio:2;" + Most, "0+100(0+10)")]
    [InlineData("aspect-ratio:2;width:80px;height:100px;" + Most, "0+40(0+10)")]
    [InlineData("min-height:max-content", "0+120(0+10)")]
    [InlineData("align-self:start;" + Most, "0+10(0+10)")]
    public void Control_Items_Of_Another_Height(string item, string heights) => AssertHeights(heights, Area, item, [Box]);

    /// <summary>
    /// Nor does a length hold an item of a flex column once more, which has been flexed within both limits: a percentage in it
    /// referred to 8px.
    /// </summary>
    [Theory]
    [InlineData(Column, "display:flex;" + LeastAndLess)]
    [InlineData(Column + "height:120px", "display:flex;" + LeastAndLess)]
    [InlineData(Column + "height:120px", LeastAndLess)]
    [InlineData(Column + "height:120px", Column + LeastAndLess)]
    public void An_Item_Of_A_Column_Has_The_Height_It_Was_Flexed_To(string column, string item) =>
        AssertHeights("0+15(0+15(0+15))", column, item, ["height:100%"], inner: "height:15px");

    /// <summary>
    /// A grid that is laid out at two widths by turns remembers how tall its items are at each, and how tall their content is. The
    /// outer column gives this one 150px at first, two columns of 75px, where the boxes in the item take three lines, and in the end
    /// 80px, one column, where they take two.
    /// </summary>
    [Theory]
    [InlineData("height:5px;min-height:max-content")]
    [InlineData("align-self:start;height:5px;min-height:max-content")]
    public void In_A_Grid_Laid_Out_At_Two_Widths_By_Turns(string item)
    {
        foreach (string keyword in Keywords)
        {
            var page = new LayoutTestPage("400px");
            var column = Styled(page.Block, Column + "flex-wrap:wrap;max-width:80px");
            Item("min-width:150px")(column);
            Item(Column + "align-items:flex-start",
                Item("aspect-ratio:2;height:40px",
                    Item("display:grid;grid-template-columns:repeat(auto-fit,minmax(50px,1fr))",
                        Item(""),
                        Item("display:flex;flex-wrap:wrap;" + item.Replace("max-content", keyword),
                            Item("width:30px;height:10px"), Item("width:50px;height:10px"), Item("width:30px;height:10px")))))(column);
            page.Layout();

            Assert.Equal($"[{keyword}] 0+0 0+40(0+40(0+20(0+0 0+20(0+10 0+10 10+10))))", $"[{keyword}] {Heights(column)}");
        }
    }

    /// <summary>In a grid with vertical text, the width goes by the content across the lines.</summary>
    [Theory]
    [InlineData("max-width:max-content", 60)]
    [InlineData("min-width:max-content;max-width:8px", 60)]
    [InlineData("width:5%;min-width:max-content", 60)]
    [InlineData("max-width:max-content;min-width:80px", 80)]
    [InlineData("display:flex;max-width:max-content", 60)]
    [InlineData("max-width:max-content;min-width:stretch", 120)]
    [InlineData("max-width:max-content;min-height:stretch", 60)]
    public void With_Vertical_Text_It_Is_The_Width(string item, double width)
    {
        foreach (string keyword in Keywords)
        {
            var page = new LayoutTestPage("400px");
            var grid = Styled(page.Block,
                "writing-mode:vertical-rl;display:grid;grid-template-rows:120px;grid-template-columns:100px;align-content:start;height:200px");
            var box = Styled(grid, "writing-mode:vertical-rl;" + item.Replace("max-content", keyword));
            Styled(box, "writing-mode:vertical-rl;" + Box);
            page.Layout();

            Assert.Equal((keyword, width), (keyword, Math.Round(box.Size.Width, 1)));
        }
    }

    private static readonly string[] Keywords = ["max-content", "min-content", "fit-content"];

    /// <summary>
    /// Lays out <paramref name="item"/> around <paramref name="content"/>, the first of which holds <paramref name="inner"/>, and
    /// before <paramref name="next"/>, after one layout of the page and after two.
    /// </summary>
    private static void AssertHeights(
        string expected, string container, string item, string[] content, string? next = null, string? inner = null,
        string tag = "div")
    {
        foreach (string keyword in Keywords)
        {
            var page = new LayoutTestPage("400px");
            var parent = Styled(page.Block, container);
            string style = item.Replace("max-content", keyword);
            var box = Tagged(parent, tag, style);

            foreach (string child in content)
                Styled(box, child);

            if (inner is not null)
                Styled(box.Boxes[0], inner);

            if (next is not null)
                Styled(parent, next);

            for (int layout = 0; layout < 2; layout++)
            {
                page.Layout();
                Assert.Equal($"[{style}] {expected}", $"[{style}] {Heights(parent)}");
                page.AssertNothingWaits();
            }
        }
    }
}
