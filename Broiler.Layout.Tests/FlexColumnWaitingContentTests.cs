using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// What is in a column with a <c>height</c> is left out of a layout of an item around the column that the item's
/// container does again, and is laid out in its place where the container turns out not to.
/// </summary>
/// <remarks>
/// <para>
/// A column lays an item out on a line, at the width it stretches it to, and at the height it flexes it to. One without
/// a height left its own items to the last of these, but one with a height flexed them each time, and in a nest of
/// those each level doubled the work.
/// </para>
/// <para>
/// The boxes are in a block 200px wide. The tests give how far each is from the top of the one it is in and how tall
/// it is, with what is in it in brackets (<see cref="LayoutTestPage.Heights"/>), after one layout of the page and
/// after two. All numbers are measured in Chromium 159.
/// </para>
/// <para>
/// Serialized, because the cost tests take <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(FlexColumnWaitingContentTests))]
[CollectionDefinition(nameof(FlexColumnWaitingContentTests), DisableParallelization = true)]
public sealed class FlexColumnWaitingContentTests
{
    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>
    /// Columns with a height, each in the growing item of the one around it, which is 30px taller, lay out five boxes
    /// more for every level, and four where that item is a column, too. It was twice as many boxes with every level,
    /// 17,409 for ten, where it is 53.
    /// </summary>
    [Theory]
    [InlineData("", "flex-grow:1", 5)]
    [InlineData("", Column + "flex-grow:1", 4)]
    [InlineData("", "flex-grow:1;align-self:flex-start", 3)]
    [InlineData("", Column + "flex-grow:1;align-self:flex-start", 2)]
    [InlineData("", "display:flex;flex-grow:1", 3)]
    [InlineData("flex-direction:column-reverse;", "flex-grow:1", 5)]
    [InlineData("flex-wrap:wrap;", "flex-grow:1", 5)]
    [InlineData("min-height:50px;", "flex-grow:1", 5)]
    [InlineData("max-height:100%;", "flex-grow:1", 5)]
    public void Nested_Columns_With_A_Height_Do_Not_Double_The_Work_Per_Level(string column, string item, int boxesPerLevel)
    {
        const int depth = 12;
        var page = new LayoutTestPage("800px");
        var columns = new List<CssBox>();
        var parent = page.Block;

        for (int level = depth - 1; level >= 0; level--)
        {
            columns.Add(Styled(parent, $"{Column}{column}height:{100 + 30 * level}px"));
            parent = Styled(columns[^1], item);
        }

        Styled(parent, "width:10px;height:10px");

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= boxesPerLevel * depth + 5, $"{laidOut} boxes laid out for {depth} nested columns");
        for (int level = 0; level < depth; level++)
        {
            Assert.Equal(100 + 30 * level, columns[^(level + 1)].Size.Height, 1);
            Assert.Equal(100 + 30 * level, columns[^(level + 1)].Boxes[0].Size.Height, 1);
        }

        page.AssertNothingWaits();
    }

    /// <summary>
    /// Nor do those that shrink their item, which laid out 11,777 boxes for ten levels, and 51 now, and those whose
    /// item has no room to grow and keeps the layout it had: 98, and 35 now.
    /// </summary>
    [Theory]
    [InlineData("overflow:hidden", "width:10px;height:500px", -10, 5)]
    [InlineData("flex-grow:1", "width:10px;height:10px", 0, 3)]
    public void Nor_Do_Those_That_Do_Not_Grow_Their_Item(string item, string content, int step, int boxesPerLevel)
    {
        const int depth = 12;
        var page = new LayoutTestPage("800px");
        var columns = new List<CssBox>();
        var parent = page.Block;

        for (int level = depth - 1; level >= 0; level--)
        {
            columns.Add(Styled(parent, $"{Column}height:{400 + step * level}px"));
            parent = Styled(columns[^1], item);
        }

        Styled(parent, content);

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= boxesPerLevel * depth + 5, $"{laidOut} boxes laid out for {depth} nested columns");
        for (int level = 0; level < depth; level++)
        {
            Assert.Equal(400 + step * level, columns[^(level + 1)].Size.Height, 1);
            Assert.Equal(400 + step * level, columns[^(level + 1)].Boxes[0].Size.Height, 1);
        }

        page.AssertNothingWaits();
    }

    /// <summary>
    /// A growing item that is as tall as its 100px container already is not laid out again. What is in the 100px column
    /// in it, which waited for that, is laid out all the same: its item grows to 90px, of which half is 45px.
    /// </summary>
    [Theory]
    [InlineData(Column + "height:100px")]
    [InlineData("display:flex;height:100px")]
    [InlineData("display:flex;min-height:100px")]
    public void What_Waits_Is_Laid_Out_Where_Its_Item_Has_Its_Height_Already(string container) =>
        AssertHeights("0+100(0+100(0+100(0+90(0+45) 90+10)))",
            Item(container,
                Item(Column + "flex-grow:1",
                    Item(Column + "height:100px;flex-shrink:0",
                        Item("flex-grow:1", Item("height:50%")),
                        Item("height:10px")))));

    /// <summary>So are the items of a column that reverses them, and of one that spreads them.</summary>
    [Fact]
    public void It_Is_Aligned_In_Its_Column()
    {
        AssertHeights("0+100(0+100(0+100(90+10 0+90)))", Kept(
            Item(Column + "flex-direction:column-reverse;height:100px", Item("height:10px"), Item("flex-grow:1"))));

        AssertHeights("0+100(0+100(0+100(0+10 90+10)))", Kept(
            Item(Column + "height:100px;justify-content:space-between", Item("height:10px"), Item("height:10px"))));
    }

    /// <summary>
    /// It is laid out in the height that the column has, within its limits: 50px. So it is where the column is in a
    /// 120px item of another that is only 100px tall, and that item shrinks to 100px: half of that is 50px, and all of
    /// it 100px, and not 60 and 120.
    /// </summary>
    [Fact]
    public void It_Is_Laid_Out_In_The_Height_Of_Its_Column()
    {
        foreach (string height in (string[])["height:100px;max-height:50px", "height:10px;min-height:50px"])
        {
            AssertHeights("0+100(0+100(0+50(0+40 40+10)))",
                Item(Column + "height:100px",
                    Item("flex-grow:1;min-height:100px",
                        Item(Column + height, Item("flex-grow:1"), Item("height:10px")))));
        }

        AssertHeights("0+100(0+100(0+100(0+100(0+50(0+40 40+10)))))", Kept(
            Item(Column + "height:100px",
                Item("height:120px;min-height:0",
                    Item(Column + "height:50%", Item("flex-grow:1"), Item("height:10px"))))));

        AssertHeights("0+100(0+100(0+100(0+100(0+100(0+90 90+10)))))", Kept(
            Item(Column + "height:100px",
                Item("height:120px;min-height:0",
                    Item(Column + "height:10px;min-height:100%", Item("flex-grow:1"), Item("height:10px"))))));
    }

    /// <summary>
    /// A row in it stretches a column, which flexes its items in that height. It leaves them to the next layout of the
    /// item around it all, and that comes for this, if for nothing else.
    /// </summary>
    [Fact]
    public void A_Row_In_It_Stretches_Its_Columns() =>
        AssertHeights("0+100(0+100(0+100(0+100(0+100(0+90 90+10) 0+100))))", Kept(
            Item(Column + "height:100px",
                Item("display:flex;flex-grow:1",
                    Item(Column + "width:50px", Item("flex-grow:1"), Item("height:10px")),
                    Item("width:50px")))));

    /// <summary>
    /// A grid in it leaves its items to the next layout of the item around it all, as in any layout that can be done
    /// again, if they are not finished: a row in the first is stretched to 60px by it, and a column in that again. In the
    /// other there is no more to do to them, and none comes.
    /// </summary>
    [Fact]
    public void A_Grid_In_It_Finishes_Its_Items()
    {
        AssertHeights("0+60(0+60(0+60(0+60(0+60(0+60(0+60(0+55 55+5)))))))",
            Item("display:flex",
                Item(Column + "flex-grow:1",
                    Item("flex-grow:1",
                        Item(Column + "height:60px",
                            Item("display:grid;flex-grow:1",
                                Item("display:flex",
                                    Item(Column + "width:20px", Item("flex-grow:1"), Item("height:5px")))))))));

        AssertHeights("0+100(0+100(0+100(0+30(0+10(0+10) 10+20(0+20)))))",
            Item(Column + "height:100px",
                Item("max-width:100px;flex-grow:1",
                    Item(Column + "height:100px",
                        Item("display:grid", Item("", Item("height:10px")), Item("", Item("height:20px")))))));
    }

    /// <summary>What is in a column in it has waited in turn, and is laid out as well.</summary>
    [Fact]
    public void Columns_In_It_Are_Laid_Out_In_Turn() =>
        AssertHeights("0+100(0+100(0+100(0+90(0+90(0+80 80+10)) 90+10)))", Kept(
            Item(Column + "height:100px",
                Item("flex-grow:1", Item(Column + "height:90px", Item("flex-grow:1"), Item("height:10px"))),
                Item("height:10px"))));

    /// <summary>
    /// A positioned box in it is placed against the height of its containing block, which can be the column, or the
    /// item that this has waited for: at the bottom of the 100px, and halfway down.
    /// </summary>
    [Theory]
    [InlineData("position:relative", "")]
    [InlineData("", "position:relative")]
    public void Positioned_Boxes_In_It_Are_Placed_In_Their_Containing_Block(string item, string column) =>
        AssertHeights("0+100(0+100(0+100(0+10 80+20 50+20)))",
            Item(Column + "height:100px",
                Item("flex-grow:1;" + item,
                    Item(Column + "height:100px;" + column,
                        Item("height:10px"),
                        Item("position:absolute;bottom:0;width:20px;height:20px"),
                        Item("position:absolute;top:50%;width:20px;height:20px")))));

    /// <summary>
    /// An item that is held at the height of its content, 60px, has that for a height, and half of it is 30px. It is
    /// laid out without one to be measured, and at it after that, also where it was left out of the layout before.
    /// </summary>
    [Fact]
    public void An_Item_In_It_Is_Laid_Out_At_Its_Height_Once_It_Is_Measured() =>
        AssertHeights("0+120(0+120(0+100(0+60(0+60 60+30) 60+10)))",
            Item(Column + "height:120px",
                Item(Column + "flex-grow:1",
                    Item(Column + "height:100px",
                        Item("flex-basis:50px", Item("height:60px"), Item("height:50%")),
                        Item("height:10px")))));

    /// <summary>
    /// What is in a column does not wait for an item around a box that goes by more than the size of the column: a list
    /// item and a grid, by what is in it; <c>line-clamp</c>, by its lines; and a positioned box can be laid out again
    /// after the item. A 20px item grows between one of 20px and one of 10px.
    /// </summary>
    [Theory]
    [InlineData("display:list-item")]
    [InlineData("display:grid")]
    [InlineData("line-clamp:2")]
    [InlineData("position:absolute")]
    public void Nothing_Waits_In_A_Box_That_Goes_By_More_Than_The_Size_Of_A_Column(string between)
    {
        CssBox? column = null;
        var page = Page(
            Item("display:flex",
                Item("display:flex;width:100px",
                    Item("width:100px;" + between, box =>
                    {
                        column = Styled(box, Column + "height:50px");
                        foreach (string style in (string[])["height:20px", "flex-grow:1", "height:10px"])
                            Styled(column, style);
                    }))));

        page.Layout();

        Assert.Equal("0+20 20+20 40+10", Heights(column!));
        page.AssertNothingWaits();
    }

    /// <summary>
    /// Nor does it wait beyond an <c>inline-flex</c> box, which stands on its line by the first line in it. That is
    /// 20px down the 60px box, and the line around the box ends with it. Without a line in it, the box stood on the
    /// line by its bottom, and the line reached below that.
    /// </summary>
    [Fact]
    public void Nothing_Waits_Beyond_A_Box_That_Stands_On_A_Line_By_The_Lines_In_It()
    {
        var page = Page(
            Item(Column,
                Item("flex-basis:0px",
                    Item("display:inline-flex",
                        Item("display:flex",
                            Item(Column + "width:30px;height:60px",
                                Item("height:20px"),
                                Item("", box => Words(box, "ab"))))))));

        page.Layout();

        Assert.Equal(60, page.Block.Boxes[0].Boxes[0].Size.Height, 1);
        page.AssertNothingWaits();
    }

    /// <summary>
    /// A <c>column-count</c> does nothing to a flex container in browsers, and cuts what is in it into columns here,
    /// which goes by all of that. A column in its item waited for it, and was not found again.
    /// </summary>
    [Fact]
    public void Nothing_Waits_For_A_Container_With_A_Column_Count()
    {
        CssBox? column = null;
        var page = Page(
            Item("display:flex",
                Item(Column + "column-count:2;width:100px",
                    Item("flex-grow:1", box =>
                    {
                        column = Styled(box, Column + "height:50px");
                        foreach (string style in (string[])["height:20px", "flex-grow:1", "height:10px"])
                            Styled(column, style);
                    }))));

        page.Layout();

        Assert.Equal([20, 20, 10], column!.Boxes.Select(item => item.Size.Height));
        page.AssertNothingWaits();
    }

    /// <summary>
    /// Any box can be laid out by itself once the page is. Nothing around it is then, and nothing in it waits for that.
    /// </summary>
    [Fact]
    public void Nothing_Waits_For_What_Is_Around_A_Box_Laid_Out_By_Itself()
    {
        var page = Page(Kept(
            Item(Column + "height:100px", Item("flex-grow:1", Item("height:50%")), Item("height:10px"))));
        page.Layout();

        var column = page.Block.Boxes[0].Boxes[0].Boxes[0];
        column.PerformLayout(column.LayoutEnvironment);

        Assert.Equal("0+90(0+45) 90+10", Heights(column));
        page.AssertNothingWaits();
    }

    /// <summary>
    /// A 100px column with an item that grows, but has no room to, around <paramref name="content"/>, 100px tall.
    /// </summary>
    private static Action<CssBox> Kept(Action<CssBox> content) =>
        Item(Column + "height:100px", Item("flex-grow:1", content));

    private static LayoutTestPage Page(Action<CssBox> content)
    {
        var page = new LayoutTestPage("200px");
        content(page.Block);
        return page;
    }

    private static void AssertHeights(string expected, Action<CssBox> content)
    {
        var page = Page(content);

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal(expected, Heights(page.Block));
            page.AssertNothingWaits();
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
