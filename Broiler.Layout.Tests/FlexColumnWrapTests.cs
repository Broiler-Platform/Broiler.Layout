using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §9.3: a column that wraps and has a <c>max-height</c> but no <c>height</c> breaks its items into
/// lines at that. It is as tall as the longest of them, within its limits, and the items of each line flex and
/// align in that height.
/// </summary>
/// <remarks>
/// <para>
/// They all stayed on one line, which ran out of the column: the links of a menu with
/// <c>flex-flow: column wrap</c> went on below it, where browsers put them side by side.
/// </para>
/// <para>
/// Each column is 200px wide, in a block 200px tall, and laid out four times: by <c>flex</c> and by
/// <c>inline-flex</c>, as a <c>column</c> and as a <c>column-reverse</c>. Its items are 20px wide unless they say
/// otherwise. The tests give the size of its content box and, after a colon, where each item is in it and how
/// wide and tall it is (<see cref="LayoutTestPage.Places"/>). All numbers are measured in Chromium 159.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(FlexColumnWrapTests))]
[CollectionDefinition(nameof(FlexColumnWrapTests), DisableParallelization = true)]
public sealed class FlexColumnWrapTests
{
    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>
    /// Two 40px items do not fit in 50px, and of three 20px ones only two do. The lines share the width, and go
    /// from the right in right-to-left text and with <c>wrap-reverse</c>. A percentage of a height the column's
    /// container has is a maximum, too, and where the minimum is larger, it is the one that counts.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("max-height:50px", "height:40px | height:40px",
        "200x40: 0,0 20x40 100,0 20x40", "200x40: 0,0 20x40 100,0 20x40")]
    [InlineData("max-height:50px", "height:20px | height:20px | height:20px",
        "200x40: 0,0 20x20 0,20 20x20 100,0 20x20", "200x40: 0,20 20x20 0,0 20x20 100,20 20x20")]
    [InlineData("max-height:50px", "height:20px | height:20px",
        "200x40: 0,0 20x20 0,20 20x20", "200x40: 0,20 20x20 0,0 20x20")]
    [InlineData("max-height:50px;flex-wrap:wrap-reverse", "height:40px | height:40px",
        "200x40: 180,0 20x40 80,0 20x40", "200x40: 180,0 20x40 80,0 20x40")]
    [InlineData("max-height:50px;direction:rtl", "height:40px | height:40px",
        "200x40: 180,0 20x40 80,0 20x40", "200x40: 180,0 20x40 80,0 20x40")]
    [InlineData("max-height:50px;flex-wrap:nowrap", "height:40px | height:40px",
        "200x50: 0,0 20x25 0,25 20x25", "200x50: 0,25 20x25 0,0 20x25")]
    [InlineData("max-height:25%", "height:40px | height:40px",
        "200x40: 0,0 20x40 100,0 20x40", "200x40: 0,0 20x40 100,0 20x40")]
    [InlineData("max-height:68px;box-sizing:border-box;padding-top:11px;padding-bottom:7px", "height:40px | height:40px",
        "200x40: 0,0 20x40 100,0 20x40", "200x40: 0,0 20x40 100,0 20x40")]
    [InlineData("min-height:100px;max-height:50px", "height:40px | height:40px | height:40px",
        "200x100: 0,0 20x40 0,40 20x40 100,0 20x40", "200x100: 0,60 20x40 0,20 20x40 100,60 20x40")]
    public void Items_Are_Broken_Into_Lines_At_The_Maximum(string style, string items, string column, string reversed) =>
        AssertItems(column, reversed, style, items);

    /// <summary>
    /// Items grow to the end of the longest line, or of a <c>min-height</c> that is longer, and no further. In
    /// what they leave of that, they are aligned by <c>justify-content</c> and by their <c>auto</c> margins.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("max-height:50px", "height:40px;flex-grow:1 | height:40px;flex-grow:1",
        "200x40: 0,0 20x40 100,0 20x40", "200x40: 0,0 20x40 100,0 20x40")]
    [InlineData("max-height:50px;min-height:45px", "height:40px;flex-grow:1 | height:40px;flex-grow:1",
        "200x45: 0,0 20x45 100,0 20x45", "200x45: 0,0 20x45 100,0 20x45")]
    [InlineData("max-height:50px", "height:40px | height:10px;flex-grow:1 | height:15px;flex-grow:1",
        "200x50: 0,0 20x40 0,40 20x10 100,0 20x50", "200x50: 0,10 20x40 0,0 20x10 100,0 20x50")]
    [InlineData("max-height:50px;justify-content:center", "height:40px | height:30px",
        "200x40: 0,0 20x40 100,5 20x30", "200x40: 0,0 20x40 100,5 20x30")]
    [InlineData("max-height:50px;justify-content:flex-end", "height:40px | height:30px",
        "200x40: 0,0 20x40 100,10 20x30", "200x40: 0,0 20x40 100,0 20x30")]
    [InlineData("max-height:50px;justify-content:space-between", "height:45px | height:10px | height:10px",
        "200x45: 0,0 20x45 100,0 20x10 100,35 20x10", "200x45: 0,0 20x45 100,35 20x10 100,0 20x10")]
    [InlineData("max-height:50px;min-height:48px;justify-content:flex-end", "height:40px | height:30px",
        "200x48: 0,8 20x40 100,18 20x30", "200x48: 0,0 20x40 100,0 20x30")]
    [InlineData("max-height:50px", "height:40px | height:30px;margin-top:auto",
        "200x40: 0,0 20x40 100,10 20x30", "200x40: 0,0 20x40 100,10 20x30")]
    public void Each_Line_Is_As_Long_As_The_Longest(string style, string items, string column, string reversed) =>
        AssertItems(column, reversed, style, items);

    /// <summary>
    /// The gaps between the items of a line and their margins take room on it. With 10px between them, two 20px
    /// items fill 50px, and with 11px each is on a line of its own. A <c>row-gap</c> in percent is nothing.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("max-height:50px;row-gap:10px", "height:20px | height:20px | height:20px",
        "200x50: 0,0 20x20 0,30 20x20 100,0 20x20", "200x50: 0,30 20x20 0,0 20x20 100,30 20x20")]
    [InlineData("max-height:50px;row-gap:11px", "height:20px | height:20px | height:20px",
        "200x20: 0,0 20x20 66.7,0 20x20 133.3,0 20x20", "200x20: 0,0 20x20 66.7,0 20x20 133.3,0 20x20")]
    [InlineData("max-height:50px;row-gap:10%", "height:20px | height:20px | height:20px",
        "200x40: 0,0 20x20 0,20 20x20 100,0 20x20", "200x40: 0,20 20x20 0,0 20x20 100,20 20x20")]
    [InlineData("max-height:50px",
        "height:20px;margin-top:3px;margin-bottom:3px | height:20px;margin-top:3px;margin-bottom:3px",
        "200x26: 0,3 20x20 100,3 20x20", "200x26: 0,3 20x20 100,3 20x20")]
    [InlineData("max-height:50px", "height:40px | height:20px;margin-top:-10px",
        "200x50: 0,0 20x40 0,30 20x20", "200x50: 0,10 20x40 0,-10 20x20")]
    public void Gaps_And_Margins_Take_Room_On_A_Line(string style, string items, string column, string reversed) =>
        AssertItems(column, reversed, style, items);

    /// <summary>
    /// What counts of an item is what it flexes from, within its own limits: a <c>flex-basis</c> of 40px, or of
    /// 0 whatever its <c>height</c>, and not the 80px of an item with <c>max-height: 20px</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex-basis:40px | flex-basis:40px",
        "200x40: 0,0 20x40 100,0 20x40", "200x40: 0,0 20x40 100,0 20x40")]
    [InlineData("height:40px;flex-basis:0px | height:40px;flex-basis:0px | height:40px",
        "200x40: 0,0 20x0 0,0 20x0 0,0 20x40", "200x40: 0,40 20x0 0,40 20x0 0,0 20x40")]
    [InlineData("height:10px;min-height:40px | height:10px",
        "200x50: 0,0 20x40 0,40 20x10", "200x50: 0,10 20x40 0,0 20x10")]
    [InlineData("height:80px;max-height:20px | height:20px",
        "200x40: 0,0 20x20 0,20 20x20", "200x40: 0,20 20x20 0,0 20x20")]
    public void Items_Count_By_What_They_Flex_From(string items, string column, string reversed) =>
        AssertItems(column, reversed, "max-height:50px", items);

    /// <summary>
    /// An item taller than the column can be is on a line of its own. It shrinks to fit there, or overflows the
    /// column where it must not. The column is as tall as its maximum allows either way.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:80px | height:30px", "200x50: 0,0 20x50 100,0 20x30", "200x50: 0,0 20x50 100,20 20x30")]
    [InlineData("height:80px;flex-shrink:0 | height:30px", "200x50: 0,0 20x80 100,0 20x30", "200x50: 0,-30 20x80 100,20 20x30")]
    public void An_Item_Too_Tall_For_A_Line_Has_One_To_Itself(string items, string column, string reversed) =>
        AssertItems(column, reversed, "max-height:50px", items);

    /// <summary>
    /// The lines go across the column by <c>align-content</c> and <c>column-gap</c>, and the items across their
    /// lines by <c>align-items</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("align-content:flex-start", "200x40: 0,0 20x40 20,0 20x40")]
    [InlineData("align-content:center", "200x40: 80,0 20x40 100,0 20x40")]
    [InlineData("align-content:space-between", "200x40: 0,0 20x40 180,0 20x40")]
    [InlineData("align-items:center", "200x40: 40,0 20x40 140,0 20x40")]
    [InlineData("column-gap:10px", "200x40: 0,0 20x40 105,0 20x40")]
    public void Lines_Are_Aligned_Across_The_Column(string style, string column) =>
        AssertItems(column, column, "max-height:50px;" + style, "height:40px | height:40px");

    /// <summary>
    /// An item without a width is as wide as its line: one around 20px takes half of the width that two lines of
    /// 20 and 30px leave besides those.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Items_Are_Stretched_Across_Their_Lines() =>
        AssertItems("200x45: 0,0 95x40(0,0 20x40) 95,0 105x40(0,0 30x40) 95,40 20x5", "200x45: 0,5 95x40(0,0 20x40) 95,5 105x40(0,0 30x40) 95,0 20x5",
            "max-height:50px", Item("", Item("width:20px;height:40px")), Item("", Item("width:30px;height:40px")), Item("width:20px;height:5px"));

    /// <summary>
    /// The height that the column gets from its lines is not definite (§9.8), nor is its <c>max-height</c>. Half
    /// of it is <c>auto</c>, as the <c>height</c> and the <c>flex-basis</c> of an item. What is in an item that
    /// grows by it has half of the item's height only where that flexes from a length.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Percentage_Of_It_Is_Auto()
    {
        const string both = "200x40: 0,0 20x40(0,0 20x40) 100,0 20x40(0,0 20x40)";
        AssertItems(both, both, "max-height:50px",
            Item("width:20px;height:50%", Item("height:40px")), Item("width:20px;flex-basis:50%", Item("height:40px")));

        AssertItems("200x50: 0,0 20x40 0,40 20x10(0,0 20x10)", "200x50: 0,10 20x40 0,0 20x10(0,0 20x10)", "max-height:50px",
            Item("width:20px;height:40px"), Item("width:20px;flex-basis:50%", Item("height:10px")));

        const string grown = "200x40: 0,0 20x40 100,0 20x40(0,0 20x20)";
        AssertItems(grown, grown, "max-height:50px",
            Item("width:20px;height:40px"), Item("width:20px;height:30px;flex-grow:1", Item("height:50%")));
    }

    /// <summary>
    /// A height that the column gets from a container around it comes before its <c>max-height</c>: 30px, which it
    /// shrinks to in a column if it may, and a row stretches it to, leave room for one 20px item on a line. One
    /// that grows, or is stretched, to more than its maximum has that. It grows from the 40px of its longest line,
    /// and not from a <c>min-height</c> of 45px: with <c>flex-grow: 1</c> beside one of 10, by an eleventh of the
    /// 60px that are left.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Column + "height:100px", "flex-grow:1", "", "200x50: 0,0 20x20 0,20 20x20 100,0 20x20")]
    [InlineData(Column + "height:100px", "flex-grow:1;min-height:45px", "flex-grow:10", "200x45.5: 0,0 20x20 0,20 20x20 100,0 20x20")]
    [InlineData(Column + "height:30px", "", "", "200x40: 0,0 20x20 0,20 20x20 100,0 20x20")]
    [InlineData(Column + "height:30px", "min-height:0", "", "200x30: 0,0 20x20 66.7,0 20x20 133.3,0 20x20")]
    [InlineData(Column + "max-height:30px", "min-height:0", "", "200x30: 0,0 20x20 66.7,0 20x20 133.3,0 20x20")]
    [InlineData("display:flex", "", "height:30px", "200x40: 0,0 20x20 0,20 20x20 100,0 20x20")]
    [InlineData("display:flex", "justify-content:center", "height:45px", "200x45: 0,2.5 20x20 0,22.5 20x20 100,12.5 20x20")]
    [InlineData("display:flex", "", "height:100px", "200x50: 0,0 20x20 0,20 20x20 100,0 20x20")]
    [InlineData("display:flex;height:30px", "", "height:10px", "200x30: 0,0 20x20 66.7,0 20x20 133.3,0 20x20")]
    [InlineData("display:flex;max-height:30px", "", "height:10px", "200x30: 0,0 20x20 66.7,0 20x20 133.3,0 20x20")]
    public void Its_Container_Can_Give_It_Another_Height(string container, string style, string beside, string expected)
    {
        var page = new LayoutTestPage("300px");
        var outer = Styled(page.Block, container);
        var column = Styled(outer, $"{Column}flex-wrap:wrap;width:200px;max-height:50px;{style}");
        foreach (var _ in (int[])[1, 2, 3])
            Styled(column, "width:20px;padding-top:20px");
        if (beside.Length > 0)
            Styled(outer, "width:20px;" + beside);

        page.Layout();

        Assert.Equal(expected, $"{Rounded(column.Size.Width)}x{Rounded(column.Size.Height)}: {Places(column)}");
    }

    /// <summary>
    /// In a row of 300px, a column that grows or shrinks to all of it has its two lines 150px apart, and one of
    /// 100px by its <c>flex-basis</c> 50px, whatever its <c>width</c>. They were apart by half of that.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:200px;flex-grow:1", "300x40: 0,0 20x20 0,20 20x20 150,0 20x20")]
    [InlineData("width:400px", "300x40: 0,0 20x20 0,20 20x20 150,0 20x20")]
    [InlineData("width:200px;flex-basis:100px", "100x40: 0,0 20x20 0,20 20x20 50,0 20x20")]
    public void Its_Row_Can_Give_It_Another_Width(string style, string expected)
    {
        var page = new LayoutTestPage("300px");
        var column = Styled(Styled(page.Block, "display:flex"), $"{Column}flex-wrap:wrap;max-height:50px;{style}");
        foreach (var _ in (int[])[1, 2, 3])
            Styled(column, "width:20px;height:20px");

        page.Layout();

        Assert.Equal(expected, $"{Rounded(column.Size.Width)}x{Rounded(column.Size.Height)}: {Places(column)}");
    }

    /// <summary>A box with <c>bottom: 0</c>, placed against the column, is at the bottom of the longest line.</summary>
    [Fact(Timeout = 600000)]
    public void A_Positioned_Child_Is_At_Its_Bottom()
    {
        var items = Enumerable.Repeat(Item("width:20px;height:20px"), 3)
            .Append(Item("position:absolute;left:0;bottom:0;width:5px;height:5px")).ToArray();

        AssertItems("200x40: 0,0 20x20 0,20 20x20 100,0 20x20 0,35 5x5", "200x40: 0,20 20x20 0,0 20x20 100,20 20x20 0,35 5x5",
            "position:relative;max-height:50px", items);
    }

    /// <summary>A second layout of the same boxes puts them where the first did.</summary>
    [Fact(Timeout = 600000)]
    public void Laying_A_Column_Out_Again_Changes_Nothing()
    {
        var page = new LayoutTestPage("200px");
        var column = Styled(page.Block, Column + "flex-wrap:wrap;max-height:50px");
        foreach (var add in (Action<CssBox>[])
            [Item("height:40px"), Item(Column + "flex-grow:1", Item("height:10px"), Item("height:5px;margin-top:auto")), Item("width:50px;height:10px")])
        {
            add(column);
        }

        foreach (var _ in (int[])[1, 2])
        {
            page.Layout();
            Assert.Equal("0,0 75x40 75,0 125x30(0,0 125x10 0,25 125x5) 75,30 50x10", Places(column));
        }
    }

    /// <summary>
    /// Columns in the lines of each other lay their items out a few times more at each level, and not twice as
    /// often. Twelve lay out 166 boxes, and 82 where each grows to the line beside it, which it waits for. With
    /// a block that grows between them it is 568. Where each is as wide as its own lines, it is 81: to tell how
    /// wide that is, it lays out what is in it, but only once for all the columns around it. With a grid between
    /// them it is 51, as that leaves what is in it to the layout after.
    /// </summary>
    [Theory]
    [InlineData("", "", 200)]
    [InlineData("flex-grow:1;", "", 100)]
    [InlineData("", "flex-grow:1", 650)]
    [InlineData("align-items:flex-start;", "display:grid", 70)]
    [InlineData("align-items:flex-start;", "", 100)]
    public void Nested_Columns_Do_Not_Double_The_Work_Per_Level(string style, string between, int most)
    {
        const int depth = 12;
        var page = new LayoutTestPage("800px");
        var columns = new List<CssBox>();
        var parent = page.Block;

        for (int level = 0; level < depth; level++)
        {
            int height = 200 - 10 * level;
            var column = Styled(parent, $"{Column}{style}flex-wrap:wrap;max-height:{height}px");
            parent = between.Length == 0 ? column : Styled(column, between);
            columns.Add(column);
        }

        Styled(parent, "width:10px;height:10px");
        for (int level = 0; level < depth; level++)
            Styled(columns[level], $"width:10px;height:{200 - 10 * level}px");

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= most, $"{laidOut} boxes laid out for {depth} nested columns");
        Assert.Equal(200, columns[0].Size.Height, 1);
        Assert.Equal(0, columns[1].Boxes[1].Location.Y - columns[1].ClientTop, 1);
    }

    /// <summary>
    /// One item is on one line, however tall it is, so a column with only one is not laid out to tell how wide it
    /// is. Twelve in each other lay out 4 boxes in all.
    /// </summary>
    [Theory]
    [InlineData("max-height:200px")]
    [InlineData("height:200px")]
    public void A_Column_With_One_Item_Is_Measured_Without_A_Layout(string limit)
    {
        var page = new LayoutTestPage("800px");
        var parent = page.Block;

        for (int level = 0; level < 12; level++)
            parent = Styled(parent, $"{Column}flex-wrap:wrap;align-items:flex-start;{limit}");

        Styled(parent, "width:10px;height:10px");

        Assert.Equal(4, BoxesLaidOut(page));
    }

    /// <summary>
    /// Lays out a column that wraps, with the declarations of <paramref name="style"/> and items 20px wide with
    /// those of <paramref name="items"/>, separated by <c>|</c>.
    /// </summary>
    private static void AssertItems(string column, string reversed, string style, string items) =>
        AssertItems(column, reversed, style, [.. items.Split(" | ").Select(item => Item("width:20px;" + item))]);

    /// <summary>
    /// Lays out a column that wraps, with the declarations of <paramref name="style"/> and the given items, by
    /// <c>flex</c> and by <c>inline-flex</c>, and compares what comes of it with <paramref name="column"/> or, for
    /// a <c>column-reverse</c>, with <paramref name="reversed"/>.
    /// </summary>
    private static void AssertItems(string column, string reversed, string style, params Action<CssBox>[] items)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            foreach (var (flexDirection, expected) in new[] { ("column", column), ("column-reverse", reversed) })
            {
                var page = new LayoutTestPage("300px");
                var box = Styled(Styled(page.Block, "height:200px"),
                    $"display:{display};flex-direction:{flexDirection};flex-wrap:wrap;width:200px;{style}");
                foreach (var add in items)
                    add(box);

                page.Layout();

                double height = box.Size.Height - box.ActualPaddingTop - box.ActualPaddingBottom;
                Assert.Equal($"{display} {flexDirection}, {expected}",
                    $"{display} {flexDirection}, {Rounded(box.Size.Width)}x{Rounded(height)}: {Places(box)}");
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
