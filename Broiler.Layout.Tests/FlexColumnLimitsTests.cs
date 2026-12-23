using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §9.7: a column that has a <c>min-height</c> or a <c>max-height</c> and no <c>height</c>
/// flexes its items into that. And §9.8: it is no definite height, and a percentage of it is <c>auto</c>.
/// </summary>
/// <remarks>
/// <para>
/// The items were left as tall as they are by themselves. On a page with <c>min-height: 100vh</c>, a header,
/// a main part with <c>flex: 1</c> and a footer, the footer was right below the main part, wherever that
/// ended, and the body of a dialog with a <c>max-height</c> ran out of it instead of scrolling.
/// </para>
/// <para>
/// Each column is 200px wide, in a block 200px tall, and laid out four times: by <c>flex</c> and by
/// <c>inline-flex</c>, as a <c>column</c> and as a <c>column-reverse</c>. The tests give the height of its
/// content box and, after a colon, how far each item is from its top and how tall it is, with what is in the
/// item in brackets (<see cref="LayoutTestPage.Heights"/>). All numbers are measured in Chromium 159.
/// </para>
/// <para>
/// Serialized, because the cost tests take <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(FlexColumnLimitsTests))]
[CollectionDefinition(nameof(FlexColumnLimitsTests), DisableParallelization = true)]
public sealed class FlexColumnLimitsTests
{
    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>
    /// Between two 10px items, one with <c>flex-grow: 1</c> takes the 80px left in 100. It had none, and the
    /// last item was at 10px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-height:100px")]
    [InlineData("min-height:50%")]
    [InlineData("min-height:118px;box-sizing:border-box;padding-top:11px;padding-bottom:7px")]
    [InlineData("min-height:100px;max-height:50px")]
    [InlineData("min-height:100px;height:fit-content")]
    [InlineData("min-height:100px;flex-wrap:wrap")]
    public void Items_Grow_Into_A_Minimum_Height(string style) =>
        AssertItems("100: 0+10 10+80 90+10", "100: 90+10 10+80 0+10", style,
            Item("height:10px"), Item("flex-grow:1"), Item("height:10px"));

    /// <summary>Two 40px items shrink to 25px in 50. The second was at 40px, and ended 30px below the column.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("max-height:50px")]
    [InlineData("max-height:25%")]
    [InlineData("max-height:68px;box-sizing:border-box;padding-top:11px;padding-bottom:7px")]
    public void Items_Shrink_Into_A_Maximum_Height(string style) =>
        AssertItems("50: 0+25 25+25", "50: 25+25 0+25", style, Item("height:40px"), Item("height:40px"));

    /// <summary>
    /// An item alone on its line shrinks in a column that wraps, too. Two are on lines of their own in browsers,
    /// and on one here (<c>FlexColumnAlignmentTests.Items_That_Would_Wrap_Are_Not_Aligned_By_How_They_Overflow</c>).
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Lone_Item_Shrinks_In_A_Column_That_Wraps() =>
        AssertItems("100: 0+100", "100: 0+100", "flex-wrap:wrap;max-height:100px", Item("height:150px"));

    /// <summary>
    /// The usual page: a header and a footer of one line, and between them a main part with <c>flex: 1</c>.
    /// Where the main part is short, it ends at the bottom of the page, and the footer is there. Where it is
    /// not, the page is as tall as the three are.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Footer_Is_At_The_Bottom_Of_The_Page()
    {
        const string main = "flex-grow:1;flex-basis:0%";

        AssertItems("100: 0+16 16+68(0+16 16+16) 84+16", "100: 84+16 16+68(0+16 16+16) 0+16", "min-height:100px",
            Line, Item(main, Line, Line), Line);
        AssertItems("152: 0+16 16+120(0+120) 136+16", "152: 136+16 16+120(0+120) 0+16", "min-height:100px",
            Line, Item(main, Item("height:120px")), Line);
    }

    /// <summary>
    /// And the usual dialog: a 20px title and a 20px row of buttons that do not shrink, and between them a body
    /// that scrolls, in no more than 60px. 200px of content leave the body 20px of that. With 5px of it, the
    /// dialog is 45px tall.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("overflow:auto")]
    [InlineData("overflow:auto;flex-grow:1;flex-basis:0%")]
    public void The_Body_Of_A_Dialog_Scrolls(string body)
    {
        var fixedItem = Item("height:20px;flex-shrink:0");

        AssertItems("60: 0+20 20+20(0+200) 40+20", "60: 40+20 20+20(0+200) 0+20", "max-height:60px",
            fixedItem, Item(body, Item("height:200px")), fixedItem);
        AssertItems("45: 0+20 20+5(0+5) 25+20", "45: 25+20 20+5(0+5) 0+20", "max-height:60px",
            fixedItem, Item(body, Item("height:5px")), fixedItem);
    }

    /// <summary>
    /// The items' own limits, margins, the gaps between them and factors that add up to less than 1 count as
    /// they do in a <c>height</c>, and so does content that does not shrink.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Items_Flex_As_They_Do_In_A_Height()
    {
        foreach (string style in (string[])["min-height:100px", "height:100px"])
        {
            AssertItems("100: 0+10 10+30 40+60", "100: 90+10 60+30 0+60", style,
                Item("height:10px"), Item("flex-grow:1;max-height:30px"), Item("flex-grow:1"));
            AssertItems("100: 3+10 17+60 90+10", "100: 92+10 16+60 0+10", style + ";row-gap:6px",
                Item("height:10px;margin-top:3px;margin-bottom:-2px"), Item("flex-grow:1;margin-bottom:7px"), Item("height:10px"));
            AssertItems("100: 0+10 10+40 50+10", "100: 90+10 50+40 40+10", style,
                Item("height:10px"), Item("flex-grow:0.5"), Item("height:10px"));
        }

        foreach (string style in (string[])["max-height:50px", "height:50px"])
        {
            AssertItems("50: 0+16 16+40", "50: 34+16 -6+40", style,
                Item("height:40px", Words), Item("height:40px;flex-shrink:0"));
        }
    }

    /// <summary>
    /// So does an item with vertical text, which is as tall as its lines are long. Beside one of 20px it grows to
    /// 180px in 200, shrinks to 40px in 60, and in 40px to its longest word, 32px. From a <c>flex-basis</c>, it
    /// is as tall as that in a column without limits, too.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-height:200px", "flex-grow:1", "200: 0+180 180+20", "200: 20+180 0+20")]
    [InlineData("max-height:60px", "", "60: 0+40 40+20", "60: 20+40 0+20")]
    [InlineData("max-height:40px", "", "40: 0+32 32+20", "40: 8+32 -12+20")]
    [InlineData("", "flex-basis:50px", "70: 0+50 50+20", "70: 20+50 0+20")]
    public void Vertical_Text_Flexes_Too(string style, string item, string column, string reversed)
    {
        foreach (string mode in (string[])["vertical-lr", "vertical-rl"])
        {
            AssertItems(column, reversed, style,
                Item($"writing-mode:{mode};{item}", text => LayoutTestPage.Words(text, "abc de fghi jk")),
                Item("height:20px;flex-shrink:0"));
        }
    }

    /// <summary>
    /// A column with more in it than its <c>min-height</c>, or less than its <c>max-height</c>, has nothing to
    /// flex into. One with less than nothing in it, by a negative margin, is still no less tall than that.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Without_Room_The_Items_Keep_Their_Heights()
    {
        foreach (string style in (string[])["min-height:20px", "min-height:0", "max-height:50px"])
        {
            AssertItems("40: 0+10 10+20(0+20) 30+10", "40: 30+10 10+20(0+20) 0+10", style,
                Item("height:10px"), Item("flex-grow:1", Item("height:20px")), Item("height:10px"));
        }

        AssertItems("0: -5+5", "0: -5+5", "max-height:100px", Item("flex-grow:1;margin-top:-5px"));
    }

    /// <summary>
    /// A percentage of the 100px is nothing: half of the item that grows to 80px, a <c>height</c>, a
    /// <c>min-height</c>, a <c>max-height</c> or a <c>flex-basis</c> of an item, a <c>row-gap</c>, and a
    /// <c>top</c> in an item.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Percentage_Of_It_Is_Auto()
    {
        const string style = "min-height:100px";

        AssertItems("100: 0+10 10+80(0+0) 90+10", "100: 90+10 10+80(0+0) 0+10", style,
            Item("height:10px"), Item("flex-grow:1", Item("height:50%")), Item("height:10px"));
        AssertItems("100: 0+0 0+100", "100: 100+0 0+100", style, Item("height:50%"), Item("flex-grow:1"));
        AssertItems("100: 0+0 0+100", "100: 100+0 0+100", style, Item("min-height:50%"), Item("flex-grow:1"));
        AssertItems("100: 0+30(0+30) 30+70", "100: 70+30(0+30) 0+70", style,
            Item("max-height:10%", Item("height:30px")), Item("flex-grow:1"));
        AssertItems("100: 0+10(0+10) 10+90", "100: 90+10(0+10) 0+90", style,
            Item("flex-basis:50%", Item("height:10px")), Item("flex-grow:1"));
        AssertItems("100: 0+10 10+80 90+10", "100: 90+10 10+80 0+10", style + ";row-gap:10%",
            Item("height:10px"), Item("flex-grow:1"), Item("height:10px"));
        AssertItems("100: 0+90(0+10) 90+10", "100: 10+90(0+10) 0+10", style,
            Item("flex-grow:1", Item("position:relative;top:50%;height:10px")), Item("height:10px"));
    }

    /// <summary>
    /// The containers of WPT css-flexbox/percentage-heights-003, in which a box has <c>height: 100%</c>. It is
    /// as tall as its item where the column has a <c>height</c>, if only 0, and 0px tall where it has a
    /// <c>min-height</c> alone. The item fills the column in both. It was 0px tall, too, in the second.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Percentage_Heights_Are_As_In_The_Web_Platform_Test()
    {
        var item = Item("flex-grow:1", Item("height:100%"));

        AssertItems("100: 0+100(0+100)", "100: 0+100(0+100)", "height:0;min-height:50%", item);
        AssertItems("100: 0+50(0+50) 50+50(0+50)", "100: 50+50(0+50) 0+50(0+50)", "height:0;min-height:50%;flex-wrap:wrap", item, item);
        AssertItems("100: 0+100(0+0)", "100: 0+100(0+0)", "min-height:50%", item);
        AssertItems("100: 0+100(0+0)", "100: 0+100(0+0)", "min-height:50%",
            Item("flex-grow:1;align-self:flex-start", Item("height:100%")));
        AssertItems("100: 0+50(0+0) 50+50(0+0)", "100: 50+50(0+0) 0+50(0+0)", "min-height:50%;flex-wrap:wrap", item, item);
    }

    /// <summary>
    /// Browsers do count the height of an item as definite that flexes from a length, its <c>height</c> or its
    /// <c>flex-basis</c>, or that has an <c>aspect-ratio</c>: half of the 90px it is flexed to are 45px. Not
    /// where it flexes from its content, whatever its <c>height</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:40px", 45)]
    [InlineData("flex-basis:40px", 45)]
    [InlineData("flex-basis:0px", 45)]
    [InlineData("aspect-ratio:10 / 1", 45)]
    [InlineData("flex-basis:0%", 0)]
    [InlineData("flex-basis:content;height:40px", 0)]
    [InlineData("height:50%", 0)]
    public void The_Height_Of_An_Item_That_Flexes_From_A_Length_Is_Definite(string item, int half) =>
        AssertItems($"100: 0+90(0+{half}) 90+10", $"100: 10+90(0+{half}) 0+10", "min-height:100px",
            Item(item + ";flex-grow:1", Item("height:50%")), Item("height:10px"));

    /// <summary>
    /// In a column that has a definite height by the one around it, 100px of its 150 or in a row of 100px, half
    /// of the 90px an item grows to are 45px. In one with a <c>min-height</c>, too, they are nothing.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Column_In_A_Column_With_A_Height_Has_A_Definite_One()
    {
        var column = Item(Column + "min-height:100px", Item("height:10px"), Item("flex-grow:1", Item("height:50%")));

        AssertItems("150: 0+100(0+10 10+90(0+45))", "150: 50+100(0+10 10+90(0+45))", "height:150px", column);
        AssertItems("150: 0+100(0+10 10+90(0+0))", "150: 50+100(0+10 10+90(0+0))", "min-height:150px", column);

        var page = new LayoutTestPage("200px");
        var row = Styled(page.Block, "display:flex");
        Item(Column + "width:50px", column)(row);
        page.Layout();

        Assert.Equal("0+100(0+100(0+10 10+90(0+45)))", Heights(row));
    }

    /// <summary>
    /// What is not a percentage goes by the 90px an item is flexed to, all the same: a positioned box in it,
    /// also with a percentage, the items of a column, a row or a grid that it is, and those of a column that
    /// such a row stretches, whose height is definite by that.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void What_Is_In_A_Flexed_Item_Goes_By_Its_Height()
    {
        void AssertContent(string content, string item, params Action<CssBox>[] boxes) =>
            AssertItems($"100: 0+10 10+90({content})", $"100: 90+10 0+90({content})", "min-height:100px",
                Item("height:10px"), Item("flex-grow:1;" + item, boxes));

        var growing = Item("flex-grow:1", Item("height:50%"));

        AssertContent("0+45 85+5", "position:relative",
            Item("position:absolute;top:0;height:50%"), Item("position:absolute;bottom:0;height:5px"));
        AssertContent("0+10 10+80(0+0)", Column, Item("height:10px"), growing);
        AssertContent("0+10 10+80(0+0)", Column + "flex-basis:0%", Item("height:10px"), growing);
        AssertContent("80+10", Column + "justify-content:flex-end", Item("height:10px"));
        AssertContent("35+20", "display:flex;align-items:center", Item("height:20px"));
        AssertContent("0+0", "display:flex", Item("height:50%"));
        AssertContent("0+90(0+10 10+80(0+40))", "display:flex", Item(Column + "width:50px", Item("height:10px"), growing));
        AssertContent("0+45 45+45", "display:grid", Item(""), Item(""));
    }

    /// <summary>
    /// A box placed against the column is laid out once the column has its height, and so after the items it is
    /// in. A flex container in it flexes and aligns its own items then: nothing comes back to them later. In
    /// the growing item of a column with a <c>height</c>, the last item here, which <c>margin-top: auto</c>
    /// pushes to 55px, stayed at 10.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Positioned_Box_Flexes_What_Is_In_It()
    {
        const string positioned = "position:absolute;left:0;top:0;bottom:0;width:100px";
        var column = Item(Column + "min-height:80px", Item("height:10px"), Item("flex-grow:1"), Item("height:10px"));
        var row = Item("display:flex",
            Item(Column + "width:20px", Item("height:10px"), Item("height:5px;margin-top:auto")),
            Item("width:5px;height:60px"));

        foreach (string height in (string[])["min-height:200px", "height:200px"])
        {
            foreach (var (content, heights) in new[] { (column, "0+80(0+10 10+60 70+10)"), (row, "0+60(0+60(0+10 55+5) 0+60)") })
            {
                AssertItems($"200: 0+20 20+180(-20+200({heights}))", $"200: 180+20 0+180(0+200({heights}))", "position:relative;" + height,
                    Item("height:20px"), Item("flex-grow:1", Item(positioned, content)));
            }
        }
    }

    /// <summary>A second layout of the same boxes makes them as tall as the first did.</summary>
    [Fact(Timeout = 600000)]
    public void Laying_A_Column_Out_Again_Changes_Nothing()
    {
        var page = new LayoutTestPage("200px");
        var column = Styled(page.Block, Column + "min-height:100px");
        foreach (var add in (Action<CssBox>[])
            [Item("height:10px"), Item(Column + "flex-grow:1", Item("height:10px"), Item("flex-grow:1", Item("height:50%"))), Item("max-height:5px", Words)])
        {
            add(column);
        }

        foreach (var _ in (int[])[1, 2])
        {
            page.Layout();
            Assert.Equal("0+10 10+85(0+10 10+75(0+0)) 95+5", Heights(column));
        }
    }

    /// <summary>
    /// A column in an item that is flexed leaves its own items to the layout that item gets for it, and does
    /// not lay them out in both, which doubles the work at every level of a nest. Twelve lay out 81 boxes where
    /// each is an item of the one around it, 196 with a row and a column between them and 547 with a block, and
    /// 6,145, 24,562 and 81,921 where they did not wait.
    /// </summary>
    /// <remarks>
    /// Each has a limit 10px below that of the one around it, and grows to it, or 10px above it, and shrinks from
    /// it. In a block it does neither.
    /// </remarks>
    [Theory]
    [InlineData(Column + "flex-grow:1;", "min-height", "", 100)]
    [InlineData(Column, "min-height", "display:flex;flex-grow:1|" + Column, 220)]
    [InlineData(Column, "min-height", "flex-grow:1", 600)]
    [InlineData(Column + "min-height:0;", "max-height", "", 100)]
    [InlineData(Column, "max-height", "overflow:auto", 600)]
    public void Nested_Columns_Do_Not_Double_The_Work_Per_Level(string column, string limit, string between, int most)
    {
        const int depth = 12;
        var page = new LayoutTestPage("800px");
        var columns = new List<CssBox>();
        var parent = page.Block;

        for (int level = 0; level < depth; level++)
        {
            int height = limit == "min-height" ? 200 - 10 * level : 200 + 10 * level;
            columns.Add(parent = Styled(parent, $"{column}{limit}:{height}px"));
            foreach (string box in between.Split('|', StringSplitOptions.RemoveEmptyEntries))
                parent = Styled(parent, box);
        }

        Styled(parent, limit == "min-height" ? "height:10px" : "height:400px;flex-shrink:0");

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= most, $"{laidOut} boxes laid out for {depth} nested columns");
        for (int level = 0; level < depth; level++)
        {
            int own = between.Length == 0 ? 0 : limit == "min-height" ? -10 * level : 10 * level;
            Assert.Equal(200 + own, columns[level].Size.Height, 1);
        }
    }

    /// <summary>
    /// Columns that fill each other with <c>flex: 1</c>, each below a 20px bar, as the parts of an application
    /// are, lay out 184 boxes for twelve on a page with a <c>min-height</c>, as on one with a <c>height</c>. With
    /// a <c>height</c> of their own they lay out 52: each is flexed from its <c>flex-basis</c> then, before it is
    /// laid out at all.
    /// </summary>
    [Theory]
    [InlineData("min-height:768px", "", 200)]
    [InlineData("min-height:768px", ";height:100%", 200)]
    [InlineData("min-height:768px", ";min-height:0;overflow:auto", 200)]
    [InlineData("height:768px", ";height:100%", 200)]
    [InlineData("min-height:768px", ";height:200px", 60)]
    public void Columns_That_Fill_Each_Other_Do_Not_Double_The_Work_Per_Level(string root, string style, int most)
    {
        const int depth = 12;
        var page = new LayoutTestPage("800px");
        var parent = Styled(page.Block, Column + root);
        var columns = new List<CssBox> { parent };

        for (int level = 0; level < depth; level++)
        {
            Styled(parent, "height:20px");
            columns.Add(parent = Styled(parent, $"{Column}flex-grow:1;flex-basis:0%{style}"));
        }

        Styled(parent, "height:30px");

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= most, $"{laidOut} boxes laid out for {depth} nested columns");
        Assert.Equal(Enumerable.Range(0, depth + 1).Select(level => 768f - 20 * level), columns.Select(box => box.Size.Height));
    }

    /// <summary>
    /// The main part of a page that is longer than its <c>min-height</c> is not laid out for the height it has
    /// already: a box is laid out on the line the column stacks it on and at the column's width, and no more.
    /// </summary>
    [Fact]
    public void A_Long_Page_Is_Not_Laid_Out_Again()
    {
        var page = new LayoutTestPage("800px");
        var column = Styled(page.Block, Column + "min-height:100px");
        var cards = Enumerable.Repeat(Item("", Item("height:10px"), Item("height:20px")), 20).ToArray();
        foreach (var add in (Action<CssBox>[])[Item("height:10px"), Item("flex-grow:1", cards), Item("height:10px")])
            add(column);

        long laidOut = BoxesLaidOut(page);

        Assert.Equal(620, column.Size.Height, 1);
        Assert.True(laidOut <= 2 * 64 + 2, $"{laidOut} layouts of 64 boxes");
    }

    /// <summary>A block with a line of text in it.</summary>
    private static Action<CssBox> Line => Item("", Words);

    private static Action<CssBox> Words => parent => LayoutTestPage.Words(parent, "ab");

    /// <summary>
    /// Lays out a column with the declarations of <paramref name="style"/> and the given items, by <c>flex</c>
    /// and by <c>inline-flex</c>, and compares what comes of it with <paramref name="column"/> or, for a
    /// <c>column-reverse</c>, with <paramref name="reversed"/>.
    /// </summary>
    private static void AssertItems(string column, string reversed, string style, params Action<CssBox>[] items)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            foreach (var (flexDirection, expected) in new[] { ("column", column), ("column-reverse", reversed) })
            {
                var page = new LayoutTestPage("200px");
                var box = Styled(Styled(page.Block, "height:200px"), $"display:{display};flex-direction:{flexDirection};width:200px;{style}");
                foreach (var add in items)
                    add(box);

                page.Layout();

                double height = box.Size.Height - box.ActualPaddingTop - box.ActualPaddingBottom;
                Assert.Equal($"{display} {flexDirection}, {expected}", $"{display} {flexDirection}, {Rounded(height)}: {Heights(box)}");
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
