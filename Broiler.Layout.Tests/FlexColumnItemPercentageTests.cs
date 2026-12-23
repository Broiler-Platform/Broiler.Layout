using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §9.8: the height that an item has in a column with a definite one is definite, and a percentage in
/// the item refers to it, also where the item ends just as tall as its content.
/// </summary>
/// <remarks>
/// <para>
/// That height is known only once the content has been laid out, with the percentage as <c>auto</c>. The item was
/// laid out again at its height where flexing had made it taller or shorter, and only there. In one as tall as a
/// 60px box in it, <c>height: 50%</c> came to nothing and the 60px box was at the top, where browsers have 30px, and
/// the 60px box below that.
/// </para>
/// <para>
/// Each column is 200px wide, in a block 200px tall, and laid out four times: by <c>flex</c> and by
/// <c>inline-flex</c>, as a <c>column</c> and as a <c>column-reverse</c>. The tests give the height of its content
/// box and, after a colon, how far each item is from its top and how tall it is, with what is in the item in
/// brackets (<see cref="LayoutTestPage.Heights"/>). All numbers are measured in Chromium 159.
/// </para>
/// <para>
/// Serialized, because the cost tests take <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(FlexColumnItemPercentageTests))]
[CollectionDefinition(nameof(FlexColumnItemPercentageTests), DisableParallelization = true)]
public sealed class FlexColumnItemPercentageTests
{
    private const string Column = "display:flex;flex-direction:column;";

    private static readonly Action<CssBox> Half = Item("height:50%"), Sixty = Item("height:60px");

    /// <summary>
    /// Half of an item that a 60px box makes 60px tall is 30px, however the column comes to its height of 100px. In
    /// an item that grows it always was half of what that is, but not in one that fills the column already.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:100px")]
    [InlineData("height:50%")]
    [InlineData("height:0;min-height:100px")]
    [InlineData("height:300px;max-height:100px")]
    [InlineData("height:100px;flex-wrap:wrap")]
    [InlineData("height:100px;align-items:flex-start")]
    public void A_Percentage_Refers_To_The_Height_Of_The_Content(string style)
    {
        AssertItems("100: 0+60(0+30 30+60)", "100: 40+60(0+30 30+60)", style, Item("", Half, Sixty));
        AssertItems("100: 0+60(0+30 30+60)", "100: 40+60(0+30 30+60)", style, Item("", Item("min-height:50%"), Sixty));
        AssertItems("100: 0+200(0+100 100+200)", "100: -100+200(0+100 100+200)", style,
            Item("flex-grow:1", Half, Item("height:200px")));
    }

    /// <summary>
    /// So it is in a column without a height, where the item flexes from a length, or has an <c>aspect-ratio</c>.
    /// Browsers count the height of such an item as definite.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex-basis:0px", "60: 0+60(0+30 30+60)")]
    [InlineData("flex-basis:20px", "60: 0+60(0+30 30+60)")]
    [InlineData("flex-basis:60px", "60: 0+60(0+30 30+60)")]
    [InlineData("aspect-ratio:10 / 1", "60: 0+60(0+30 30+60)")]
    [InlineData("aspect-ratio:2 / 1", "100: 0+100(0+50 50+60)")]
    public void An_Item_That_Flexes_From_A_Length_Needs_No_Height_Of_The_Column(string item, string expected) =>
        AssertItems(expected, expected, "", Item(item, Half, Sixty));

    /// <summary>
    /// Control, which passes before and after: a column whose own height comes from its items, or from its limits, has
    /// none that is definite, and the percentage stays <c>auto</c>.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Height_That_Is_Not_Definite_Has_No_Percentages()
    {
        foreach (string style in (string[])["", "max-height:100px"])
            AssertItems("60: 0+60(0+0 0+60)", "60: 0+60(0+0 0+60)", style, Item("", Half, Sixty));

        foreach (string item in (string[])["flex-basis:content", "flex-basis:0%", "height:50%"])
            AssertItems("60: 0+60(0+0 0+60)", "60: 0+60(0+0 0+60)", "", Item(item, Half, Sixty));

        AssertItems("100: 0+60(0+0 0+60)", "100: 40+60(0+0 0+60)", "min-height:100px", Item("", Half, Sixty));

        // Nor in the layout at the height such a column flexes the item to, which is as final for what is in it: a 10px
        // box is at the bottom of an item that grows to 100px in a column there.
        foreach (string height in (string[])["height:100px", "min-height:100px"])
        {
            var column = Item(Column + height, Item("flex-grow:1;display:flex;align-items:flex-end", Item("width:10px;height:10px")));
            AssertItems("200: 0+200(0+0 0+100(0+100(90+10)))", "200: 0+200(0+0 0+100(0+100(90+10)))", "min-height:200px",
                Item("flex-grow:1", Half, column));
            AssertItems("90: 0+90(0+0 0+100(0+100(90+10)))", "90: 0+90(0+0 0+100(0+100(90+10)))", "max-height:90px",
                Item("min-height:0", Half, column));
        }

        // An item of a container in an inline box is laid out on a line here, once, and in the height by its ratio.
        var page = new LayoutTestPage("200px");
        var inline = Styled(page.Block, "display:inline");
        var half = Styled(Styled(Styled(inline, Column + "height:100px"), "width:100px;aspect-ratio:2 / 1"), "height:50%");
        page.Layout();
        Assert.Equal(25, half.Size.Height);

        // An item with a percentage for its own height, of none, and an aspect-ratio is no taller than that makes it.
        AssertItems("40: 0+40(0+20(0+60))", "40: 0+40(0+20(0+60))", "",
            Item("height:calc(100% - 10px);aspect-ratio:5 / 1", Item("height:50%", Sixty)));
    }

    /// <summary>
    /// What the item declares makes no difference: it has the height of its content, or the limit that holds it to
    /// another, 80px or 50px here. One with an <c>aspect-ratio</c> has the height that gives it, or that of its
    /// content where it is taller. The percentage referred to the ratio's then: with 10 / 1 it was 10px, half of 20,
    /// and with the 60px box below that the item 70px tall.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:fit-content", "100: 0+60(0+30 30+60)", "100: 40+60(0+30 30+60)")]
    [InlineData("flex-basis:content", "100: 0+60(0+30 30+60)", "100: 40+60(0+30 30+60)")]
    [InlineData("flex-shrink:0;overflow:auto", "100: 0+60(0+30 30+60)", "100: 40+60(0+30 30+60)")]
    [InlineData("align-self:flex-start", "100: 0+60(0+30 30+60)", "100: 40+60(0+30 30+60)")]
    [InlineData("margin-top:auto", "100: 40+60(0+30 30+60)", "100: 40+60(0+30 30+60)")]
    [InlineData("min-height:80px", "100: 0+80(0+40 40+60)", "100: 20+80(0+40 40+60)")]
    [InlineData("max-height:50px", "100: 0+50(0+25 25+60)", "100: 50+50(0+25 25+60)")]
    [InlineData("aspect-ratio:10 / 1", "100: 0+60(0+30 30+60)", "100: 40+60(0+30 30+60)")]
    [InlineData("aspect-ratio:2 / 1", "100: 0+100(0+50 50+60)", "100: 0+100(0+50 50+60)")]
    public void Whatever_The_Item_Declares(string item, string column, string reversed) =>
        AssertItems(column, reversed, "height:100px", Item(item, Half, Sixty));

    /// <summary>
    /// So does the content of an item with an <c>aspect-ratio</c>, as tall as it is without the percentage: a 120px box
    /// with <c>max-height: 100%</c> makes one of 200px by 2 / 1 taller than 100px. With <c>min-height: 0</c>, or if it
    /// scrolls, the item is as tall as its ratio makes it, and holds the box to that.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-height:auto", 120)]
    [InlineData("overflow:clip", 120)]
    [InlineData("min-height:0", 100)]
    [InlineData("min-block-size:0", 100)]
    [InlineData("overflow:hidden", 100)]
    public void A_Ratio_Holds_The_Content_Only_Without_A_Minimum(string minimum, int height)
    {
        var item = Item("aspect-ratio:2 / 1;" + minimum, Item("height:120px;max-height:100%"));
        string content = $"{height}(0+{height})";

        AssertItems($"{height}: 0+{content}", $"{height}: 0+{content}", "", item);
        AssertItems($"300: 0+{content}", $"300: {300 - height}+{content}", "height:300px", item);
    }

    /// <summary>
    /// The percentage can be a limit, part of a sum, or how far a box is shifted, and it can be on a float, or on a
    /// box in one that has a percentage itself. One in a box without a height is <c>auto</c>, as anywhere.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Every_Percentage_Of_The_Height_Resolves()
    {
        void AssertContent(string content, int height, Action<CssBox> box) =>
            AssertItems($"100: 0+{height}({content}+60)", $"100: {100 - height}+{height}({content}+60)", "height:100px",
                Item("", box, Sixty));

        AssertContent("0+25(0+40) 25", 100, Item("max-height:25%", Item("height:40px")));
        AssertContent("0+35 35", 60, Item("height:calc(50% + 5px)"));
        AssertContent("35+10 10", 70, Item("height:10px;position:relative;top:50%"));
        AssertContent("-17.5+10 10", 70, Item("height:10px;position:relative;bottom:25%"));
        AssertContent("0+30 0", 60, Item("float:left;width:10px;height:50%"));
        AssertContent("0+30(0+15) 30", 60, Item("height:50%", Half));
        AssertContent("0+0(0+0) 0", 60, Item("", Half));
    }

    /// <summary>
    /// So does one on a line, in the anonymous block that is around it beside a block, and in an inline box, none of
    /// which has a height for it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Percentage_On_A_Line_Refers_To_The_Item()
    {
        const string onALine = "display:inline-block;vertical-align:top;width:10px;";

        foreach (string size in (string[])["height:50%", "min-height:50%"])
        {
            AssertItems("100: 0+60(0+30 30+44)", "100: 40+60(0+30 30+44)", "height:100px",
                Item("", Item(onALine + size), Item("height:44px")));
        }

        AssertItems("100: 0+60(0+30 0+60)", "100: 40+60(0+30 0+60)", "height:100px",
            Item("", Item(onALine + "height:50%"), Item(onALine + "height:60px")));

        var page = new LayoutTestPage("200px");
        var item = Styled(Styled(page.Block, Column + "height:100px"), "");
        var inline = Styled(item, "display:inline");
        var half = Styled(inline, onALine + "height:50%");
        Styled(item, onALine + "height:60px");

        // An inline box with a block in it is a block here.
        var other = Styled(Styled(page.Block, Column + "height:100px"), "");
        var split = Tagged(other, "span", "");
        split.IsBlockifiedInlineSplit = true;
        var halfInIt = Styled(split, "min-height:50%");
        Styled(other, "height:60px");
        page.Layout();

        Assert.Equal((60, 30, 30), (item.Size.Height, half.Size.Height, halfInIt.Size.Height));
    }

    /// <summary>
    /// As in browsers, what is in a multi-column container stays at <c>auto</c>, and so does <c>height: stretch</c>
    /// in a block, though not on an item of a flex container.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void What_Browsers_Leave_At_Auto()
    {
        AssertItems("100: 0+60(0+0 0+60)", "100: 40+60(0+0 0+60)", "height:100px", Item("column-count:1", Half, Sixty));
        AssertItems("100: 0+60(0+0 0+60)", "100: 40+60(0+0 0+60)", "height:100px", Item("", Item("height:stretch"), Sixty));
        AssertItems("100: 0+60(0+30 30+30)", "100: 40+60(0+30 30+30)", "height:100px",
            Item(Column, Item("height:stretch"), Sixty));
    }

    /// <summary>
    /// The item can be a flex container, whose own items have the percentages, or a grid: in 60px, the items of a
    /// column shrink with a third at 50%, and 10% between them are 6px.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Flex_Container_In_The_Column_Has_The_Height_For_Its_Items()
    {
        void AssertContent(string content, string item, params Action<CssBox>[] boxes) =>
            AssertItems($"100: 0+60({content})", $"100: 40+60({content})", "height:100px", Item(item, boxes));

        const string row = "display:flex;";
        Action<CssBox> ten = Item("height:10px"), fifty = Item("height:50px");

        AssertContent("0+20 20+40", Column, Half, Sixty);
        AssertContent("0+20 20+40", Column, Item("flex-basis:50%"), Sixty);
        AssertContent("0+30 30+30", Column, Item("min-height:50%"), Sixty);
        AssertContent("0+15(0+40) 15+20", Column, Item("max-height:25%", Item("height:40px")), Item("height:20px"));
        AssertContent("0+9 15+45", Column + "row-gap:10%", ten, fifty);
        AssertContent("0+10 16+50", "display:grid;row-gap:10%", ten, fifty);
        AssertContent("0+30 0+60", row, Item("width:10px;height:50%"), Item("width:10px;height:60px"));
        AssertContent("30+30 0+60", row + "align-items:flex-end", Item("width:10px;min-height:50%"), Item("width:10px;height:60px"));
    }

    /// <summary>
    /// The items of a column that is an item itself have definite heights by that of the column around it, or by the
    /// length their own flexes from. Those of one in a block in the item have not.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void The_Items_Of_A_Column_In_The_Column_Have_Definite_Heights()
    {
        void AssertContent(string content, int height, params Action<CssBox>[] items) =>
            AssertItems($"100: 0+{height}({content})", $"100: {100 - height}+{height}({content})", "height:100px", items);

        var item = Item("", Half, Sixty);

        AssertContent("0+60(0+30 30+60)", 60, Item(Column, item));
        AssertContent("0+60(0+30 30+60)", 60, Item("display:flex;flex-direction:column-reverse", item));
        AssertContent("0+60(0+30 30+60) 60+20", 80, Item(Column, item, Item("height:20px")));
        AssertContent("0+60(0+30 30+60)", 100, Item(Column + "flex-grow:1", item));
        AssertContent("0+60(0+60(0+30 30+60))", 60, Item(Column, Item(Column, item)));
        AssertContent("0+60(0+60(0+30 30+60))", 60, Item("", Item(Column + "height:100%", item)));
        AssertContent("0+60(0+60(0+0 0+60))", 60, Item("", Item(Column, item)));

        foreach (string column in (string[])["flex-basis:0px", "aspect-ratio:10 / 1"])
            AssertItems("60: 0+60(0+60(0+30 30+60))", "60: 0+60(0+60(0+30 30+60))", "", Item(Column + column, item));

        AssertItems("60: 0+60(0+60(0+0 0+60))", "60: 0+60(0+60(0+0 0+60))", "", Item(Column, item));
    }

    /// <summary>
    /// An item that is laid out again stays where it was, below its margin and the one of the item before: neither is
    /// in the other in a column, as they would be in a block, 28px down here. That goes for one that is laid out again
    /// for the grid in it alone, too.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void An_Item_Keeps_Its_Margins_When_It_Is_Laid_Out_Again()
    {
        var before = Item("height:20px;margin-bottom:8px");
        var grid = Item("display:grid;grid-template-columns:1fr;grid-template-rows:30px",
            Item("display:flex;align-items:flex-end", Item("width:10px;height:10px")));

        AssertItems("200: 0+91(0+20 31+60(0+30 30+60))", "200: 109+91(0+20 31+60(0+30 30+60))", "height:200px",
            Item(Column, before, Item("margin-top:3px", Half, Sixty)));
        AssertItems("61: 0+20 31+30(0+30(0+30(20+10)))", "61: 33+20 3+30(0+30(0+30(20+10)))", "", "",
            before, Item("flex-grow:1;margin-top:3px", grid));
        AssertItems("61: 0+20 31+30(0+30(0+30(20+10)))", "61: 33+20 3+30(0+30(0+30(20+10)))", "align-items:flex-start",
            before, Item("width:60px;aspect-ratio:2 / 1;margin-top:3px", grid));
    }

    /// <summary>
    /// A row stretches a column, and the height it has by that is definite, also where it is the one the column had
    /// from its items: both a percentage in an item and one of an item's own refer to it. With
    /// <c>align-items: flex-start</c> it is not stretched, and they stay <c>auto</c>.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Column_Stretched_By_Its_Row_Has_A_Definite_Height()
    {
        foreach (string row in (string[])["height:100px", "min-height:100px"])
        {
            AssertItems("100: 0+60(0+30 30+60)", "100: 40+60(0+30 30+60)", "", row, Item("", Half, Sixty));
            AssertItems("100: 0+45.5 45.5+54.5", "100: 54.5+45.5 0+54.5", "", row, Half, Sixty);
        }

        foreach (string row in (string[])["height:60px", "align-items:stretch", "flex-wrap:wrap"])
        {
            AssertItems("60: 0+60(0+30 30+60)", "60: 0+60(0+30 30+60)", "", row, Item("", Half, Sixty));
            AssertItems("60: 0+20 20+40", "60: 40+20 0+40", "", row, Half, Sixty);
        }

        AssertItems("60: 0+60(0+0 0+60)", "60: 0+60(0+0 0+60)", "", "height:100px;align-items:flex-start",
            Item("", Half, Sixty));
    }

    /// <summary>
    /// A row 20px tall leaves a column or a row in it with a margin of 30px no height, and half of that is nothing. An
    /// item that is no shorter than its content has its own height all the same, and half of that.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Container_That_Its_Row_Leaves_No_Height_Has_None_To_Share()
    {
        AssertItems("0: 0+0 0+0", "0: 0+0 0+0", "margin-top:30px", "height:20px", Half, Sixty);
        AssertItems("0: 0+60(0+30 30+60)", "0: -60+60(0+30 30+60)", "margin-top:30px", "height:20px", Item("", Half, Sixty));
        AssertItems("20: 0+20(30+0(0+0 0+60))", "20: 0+20(30+0(0+0 0+60))", "",
            Item("display:flex;height:20px",
                Item("display:flex;margin-top:30px", Item("width:10px;height:50%"), Item("width:10px;height:60px"))));
    }

    /// <summary>
    /// So have the columns, and the rows, that a row in the column stretches.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Row_In_The_Column_Gives_Its_Items_Its_Height()
    {
        const string row = "display:flex;", column = Column + "width:50px";
        var item = Item("", Half, Sixty);
        Action<CssBox> half = Item("width:10px;height:50%"), sixty = Item("width:10px;height:60px");

        AssertItems("100: 0+60(0+60(0+60(0+30 30+60)))", "100: 40+60(0+60(0+60(0+30 30+60)))", "height:100px",
            Item(row, Item(column, item)));
        AssertItems("60: 0+60(0+60(0+60(0+30 30+60)))", "60: 0+60(0+60(0+60(0+30 30+60)))", "", Item(row, Item(column, item)));
        AssertItems("60: 0+60(0+60(0+20 20+40))", "60: 0+60(0+60(0+20 20+40))", "", Item(row, Item(column, Half, Sixty)));
        AssertItems("60: 0+60(0+60(0+30 0+60))", "60: 0+60(0+60(0+30 0+60))", "", Item(row, Item(row + "width:50px", half, sixty)));

        // One with an aspect-ratio has the height by that from the start.
        AssertItems("100: 0+50(0+50(0+25))", "100: 50+50(0+50(0+25))", "height:100px",
            Item(row, Item("width:100px;aspect-ratio:2 / 1", Half)));
    }

    /// <summary>
    /// A column that wraps in a row breaks its lines by the heights its items have in that of the row: one of 100%
    /// is alone on a line beside another. It is as wide as it is flexed to be, too, with a <c>width</c> of its own,
    /// and its two lines are 100px each here.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Wrapping_Column_Breaks_Its_Lines_By_The_Percentages()
    {
        AssertItems("50: 0+50 0+50", "50: 0+50 0+50", "flex-wrap:wrap", "", Item("height:50px"), Item("height:100%"));
        AssertItems("120: 0+120 0+65", "120: 0+120 55+65", "flex-wrap:wrap", "",
            Item("height:120px"), Item("height:calc(50% + 5px)"));

        foreach (string height in (string[])["height:100%", "height:40px"])
        {
            var page = new LayoutTestPage("200px");
            var row = Styled(page.Block, "display:flex;max-height:40px");
            var column = Styled(row, Column + "flex-wrap:wrap;flex-grow:1;width:60px");
            foreach (string item in (string[])["height:40px", height])
                Styled(column, item);
            page.Layout();

            Assert.Equal([0f, 100f], column.Boxes.Select(item => item.Location.X));
            Assert.All(column.Boxes, item => Assert.Equal(100, item.Size.Width, 1));
        }
    }

    /// <summary>
    /// The basis of an item with <c>flex: 1</c> is 0%. In a column that is as tall as its items come to, two that can
    /// be shorter than their 10px and 50px of content are 30px each by it, and in a <c>min-height</c> all are. They
    /// had the heights of their content, and a share of what that left.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Items_With_Flex_1_Are_As_Tall_As_Each_Other()
    {
        const string one = "flex-grow:1;flex-basis:0%;";
        Action<CssBox> ten = Item("height:10px"), fifty = Item("height:50px");

        foreach (string item in (string[])["min-height:0", "overflow:auto"])
        {
            AssertItems("100: 0+60(0+30(0+10) 30+30(0+50))", "100: 40+60(0+30(0+10) 30+30(0+50))", "height:100px",
                Item(Column, Item(one + item, ten), Item(one + item, fifty)));
        }

        AssertItems("100: 0+80(0+40(0+10) 40+40(0+30))", "100: 20+80(0+40(0+10) 40+40(0+30))", "height:100px",
            Item(Column + "min-height:80px", Item(one, ten), Item(one, Item("height:30px"))));
        AssertItems("100: 0+60(0+10(0+10) 10+50(0+50))", "100: 40+60(0+10(0+10) 10+50(0+50))", "height:100px",
            Item(Column, Item(one, ten), Item(one, fifty)));
        AssertItems("100: 0+50(0+30(0+50))", "100: 50+50(0+30(0+50))", "height:100px",
            Item(Column, Item("flex-basis:0%;height:30px", fifty)));
        AssertItems("200: 0+100(0+50(0+10) 50+50(0+30))", "200: 100+100(0+50(0+10) 50+50(0+30))", "height:200px",
            Item(Column + "aspect-ratio:2 / 1", Item(one, ten), Item(one, Item("height:30px"))));
    }

    /// <summary>
    /// A grid in the item, or around the column, has its own items in place after that layout, as after any: a 10px
    /// box is at the bottom of its 30px row, also where a column in the item holds the grid. An item of a grid refers
    /// to its row, and not to the item of the column that the grid is.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Grid_In_The_Item_Is_Laid_Out_With_It()
    {
        const string rows = "display:grid;grid-template-columns:1fr;grid-template-rows:";
        var atTheBottom = Item("display:flex;align-items:flex-end", Item("width:10px;height:10px"));
        var grid = Item(rows + "30px", atTheBottom);

        foreach (string style in (string[])["height:100px", "height:100px;align-items:flex-start"])
        {
            AssertItems("100: 0+30(0+15 15+30(0+30(20+10)))", "100: 70+30(0+15 15+30(0+30(20+10)))", style,
                Item("", Half, grid));
        }

        AssertItems("100: 0+30(0+15 15+30(0+30(0+30(0+30(20+10)))))", "100: 70+30(0+15 15+30(0+30(0+30(0+30(20+10)))))",
            "height:100px", Item("", Half, Item(Column, Item("", grid))));
        AssertItems("100: 0+40(0+20 20+40(0+40(0+30(0+30(20+10)))))", "100: 60+40(0+20 20+40(0+40(0+30(0+30(20+10)))))",
            "height:100px", Item("", Half, Item(Column + "height:40px", Item("flex-grow:1", grid))));
        AssertItems("60: 0+60(0+60(0+40(0+20 20+40)))", "60: 0+60(0+60(0+40(0+20 20+40)))", "",
            Item(rows + "60px", Item(Column, Item("", Half, Item("height:40px")))));
        AssertItems("100: 0+60(0+0 0+60)", "100: 40+60(0+0 0+60)", "height:100px", Item("display:grid", Half, Sixty));

        // The grid's item grows to 90px on a line before that, and has the 10px box above it, which the line stands on.
        foreach (string height in (string[])["height:100px", "min-height:100px"])
        {
            const string content = "0+85 85+80 155+100(10+90(0+30(0+30(20+10))) 0+10)";
            AssertItems($"300: 0+170({content})", $"300: 130+170({content})", "height:300px",
                Item("", Half, Item("display:inline-block;width:10px;height:80px"),
                    Item("display:inline-flex;flex-direction:column-reverse;" + height,
                        Item("flex-grow:1", grid), Item("width:10px;height:10px"))));
        }
    }

    /// <summary>
    /// The item is as tall as its content is without the percentage, also where that has another column in it, on a line
    /// with an 80px box. The line is as tall as the baseline of that column's first item makes it, 130px and 120px here,
    /// and taller where the item is still at the column's top, and not yet centred.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Line_In_The_Item_Is_As_Tall_As_Without_The_Percentage()
    {
        const string inline = "display:inline-flex;flex-direction:column;justify-content:center;";
        Action<CssBox> tall = Item("display:inline-block;width:10px;height:80px"), ten = Item("width:10px;height:10px");

        foreach (string height in (string[])["height:100px", "min-height:100px"])
        {
            AssertItems("300: 0+130(0+65 65+80 95+100(40+10 50+10))", "300: 170+130(0+65 65+80 95+100(40+10 50+10))",
                "height:300px", Item("", Half, tall, Item(inline + height, ten, ten)));
            AssertItems("300: 0+120(0+60 60+80 80+100(40+20))", "300: 180+120(0+60 60+80 80+100(40+20))", "height:300px",
                Item("", Half, tall, Item(inline + height, Item("width:10px;flex-grow:1;max-height:20px"))));
        }

        // The line stands on the text in the first item, and is as tall as the column. On the bottom of an item whose
        // text has no place yet, it would be taller.
        foreach (string height in (string[])["height:60px", "min-height:60px"])
        {
            AssertItems("100: 0+60(0+60(40+20) 60+50)", "100: 40+60(0+60(40+20) 60+50)", "height:100px",
                Item("", Item("display:inline-flex;flex-direction:column;justify-content:flex-end;" + height,
                    first => Words(Styled(first, "height:20px"), "a")), Item("height:calc(100% - 10px)")));
        }
    }

    /// <summary>A second layout of the same boxes makes them as tall as the first did.</summary>
    [Fact(Timeout = 600000)]
    public void Laying_A_Column_Out_Again_Changes_Nothing()
    {
        var page = new LayoutTestPage("200px");
        var column = Styled(page.Block, Column + "height:200px");
        foreach (var add in (Action<CssBox>[])
            [Item("", Half, Sixty), Item(Column, Item("", Half, Item("height:40px"))), Item("aspect-ratio:10 / 1", Half, Item("height:30px"))])
        {
            add(column);
        }

        foreach (var _ in (int[])[1, 2])
        {
            page.Layout();
            Assert.Equal("0+60(0+30 30+60) 60+40(0+40(0+20 20+40)) 100+30(0+15 15+30)", Heights(column));
        }
    }

    /// <summary>
    /// The columns in such an item leave their own items to the layout that resolves the percentages in it, and do
    /// not lay them out in each, which doubles the work at every level of a nest. Twelve <c>flex</c> columns with a
    /// <c>height</c> lay out 67 boxes, and twelve <c>inline-flex</c> ones, which stand on a line by what is in them,
    /// 232. Without the waiting it is 26,623. So do the grids in the item, which are finished with it: with one around each
    /// column, and a block in that, it is 91 boxes, and 412 without.
    /// </summary>
    [Theory]
    [InlineData("flex", "height", "", 70)]
    [InlineData("flex", "height", "flex-grow:1", 70)]
    [InlineData("flex", "height", "height:fit-content", 110)]
    [InlineData("inline-flex", "height", "", 250)]
    [InlineData("flex inline-flex", "height", "flex-basis:0px", 80)]
    [InlineData("flex inline-flex", "max-height", "flex-basis:0px", 80)]
    [InlineData("flex inline-flex", "", "flex-basis:0px", 80)]
    [InlineData("flex inline-flex", "", Column, 140)]
    [InlineData("flex inline-flex", "", "", 100, Column + "height:500px")]
    [InlineData("flex inline-flex", "height", "", 320, "display:grid")]
    [InlineData("flex inline-flex", "height", "", 100, "display:grid;grid-template-columns:1fr;grid-template-rows:90px", "")]
    public void Nested_Items_Do_Not_Double_The_Work_Per_Level(
        string displays, string size, string item, int most, params string[] around)
    {
        const int depth = 12;

        foreach (string display in displays.Split(' '))
        {
            foreach (string direction in (string[])["column", "column-reverse"])
            {
                var page = new LayoutTestPage("800px");
                var items = new List<CssBox>();
                var parent = Styled(page.Block, Column + "height:1000px");

                for (int level = 0; level < depth; level++)
                {
                    // An item is a block-level box, whatever it declares.
                    string own = parent.Display == CssConstants.Block ? display : "flex";
                    parent = Styled(parent, $"display:{own};vertical-align:top;flex-direction:{direction};width:300px"
                        + (size.Length > 0 ? $";{size}:{900 - 10 * level}px" : ""));
                    items.Add(parent = Styled(parent, item));
                    Styled(parent, "height:10%;flex-shrink:0");

                    foreach (string style in around)
                        parent = Styled(parent, style);
                }

                Styled(parent, "height:200px;flex-shrink:0");

                long laidOut = BoxesLaidOut(page);

                Assert.True(laidOut <= most, $"{laidOut} boxes laid out for {depth} nested items, {display} {direction}");
                Assert.All(items, box => Assert.InRange(box.Size.Height, 90, 1000));
                Assert.All(items, box => Assert.Equal(box.Size.Height / 10, box.Boxes[0].Size.Height, 1));
                page.AssertNothingWaits();
            }
        }
    }

    /// <summary>
    /// Only the item that holds the percentage is laid out once more. The others in its column are not, nor is a
    /// column whose items have a basis of 0% by <c>flex: 1</c> and are no shorter than their content.
    /// </summary>
    [Fact]
    public void An_Item_Without_A_Percentage_Is_Not_Laid_Out_More_Often()
    {
        static long LaidOut(string height, string basis)
        {
            var page = new LayoutTestPage("800px");
            var column = Styled(page.Block, Column + "height:900px;align-items:flex-start");
            foreach (string size in (string[])["height:10px", height, "height:20px"])
                Item("", Item(size), Sixty)(column);
            Item("width:50px;height:30px", Item("height:10px"))(column);
            Item(Column, Item("flex-grow:1;flex-basis:" + basis, Sixty), Item("height:20px"))(column);

            return BoxesLaidOut(page);
        }

        Assert.Equal(LaidOut("height:30px", CssConstants.Auto) + 3, LaidOut("height:50%", "0%"));
    }

    /// <summary>
    /// Control, which passes before and after: a column without a height or limits has nothing to flex its items for.
    /// It lays one with an aspect-ratio out again for a percentage in it, or for a grid, and those beside it only where
    /// it did before, by which one with a height is aligned in that.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_The_Items_Beside_It_Are_Not_Laid_Out_More_Often()
    {
        static long LaidOut(int others, Action<CssBox> item)
        {
            var page = new LayoutTestPage("200px");
            var column = Styled(page.Block, Column);
            item(column);

            for (int i = 0; i < others; i++)
                Styled(column, "width:50%;height:20px");

            return BoxesLaidOut(page);
        }

        var grid = Item("display:grid;grid-template-columns:1fr;grid-template-rows:60px",
            Item("display:flex;align-items:flex-end", Item("width:10px;height:10px")));

        foreach (var item in (Action<CssBox>[])[Item("aspect-ratio:2 / 1", Half), Item("width:120px;aspect-ratio:2 / 1", grid)])
            Assert.Equal(LaidOut(0, item), LaidOut(3, item));

        AssertItems("110: 0+50(20+10) 50+60(0+30)", "110: 60+50(20+10) 0+60(0+30)", "align-items:flex-start",
            Item("height:50px;align-content:center", Item("height:10px")), Item("width:120px;aspect-ratio:2 / 1", Half));
    }

    /// <summary>
    /// Nor is an item where the percentage refers to something else: to the row of a grid or of a table, or to a
    /// width, as those of vertical text do. It takes as many layouts as in a column without a height, where none is
    /// definite.
    /// </summary>
    [Theory]
    [InlineData("display:grid", "height:50%")]
    [InlineData("display:table", "display:table-row;height:50%")]
    [InlineData("writing-mode:vertical-lr", "width:50%")]
    [InlineData("", "writing-mode:vertical-lr;width:50%")]
    [InlineData("column-count:1", "height:50%")]
    public void An_Item_With_Another_Percentage_Is_Not_Laid_Out_More_Often(string item, string box)
    {
        long LaidOut(string height)
        {
            var page = new LayoutTestPage("800px");
            Item(Column + "align-items:flex-start;" + height, Item(item, Item(box, Item("height:10px")), Sixty))(page.Block);
            return BoxesLaidOut(page);
        }

        Assert.Equal(LaidOut(""), LaidOut("height:900px"));
    }

    /// <summary>
    /// Lays out a column with the declarations of <paramref name="style"/> and the given items, by <c>flex</c>
    /// and by <c>inline-flex</c>, and compares what comes of it with <paramref name="column"/> or, for a
    /// <c>column-reverse</c>, with <paramref name="reversed"/>.
    /// </summary>
    private static void AssertItems(string column, string reversed, string style, params Action<CssBox>[] items) =>
        AssertItems(column, reversed, style, row: null, items);

    /// <inheritdoc cref="AssertItems(string, string, string, Action{CssBox}[])"/>
    /// <param name="row">The declarations of a 300px wide row that the column is in, or null for none.</param>
    private static void AssertItems(string column, string reversed, string style, string? row, params Action<CssBox>[] items)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            foreach (var (flexDirection, expected) in new[] { ("column", column), ("column-reverse", reversed) })
            {
                var page = new LayoutTestPage("200px");
                var parent = Styled(page.Block, "height:200px");
                if (row is not null)
                    parent = Styled(parent, "display:flex;width:300px;" + row);

                // An item is a block-level box, whatever it declares.
                string own = row is null ? display : "flex";
                var box = Styled(parent, $"display:{own};flex-direction:{flexDirection};width:200px;{style}");
                foreach (var add in items)
                    add(box);

                page.Layout();

                Assert.Equal($"{display} {flexDirection}, {expected}",
                    $"{display} {flexDirection}, {Rounded(box.Size.Height)}: {Heights(box)}");
                page.AssertNothingWaits();
            }
        }
    }

    private static long BoxesLaidOut(LayoutTestPage page)
    {
        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;
        try
        {
            page.Layout();
            return LayoutWorkTrace.Counts().GetValueOrDefault(LayoutWorkTrace.Counters.BoxesLaidOut);
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }
}
