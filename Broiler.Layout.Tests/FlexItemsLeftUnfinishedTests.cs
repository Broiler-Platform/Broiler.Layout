using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A flex container leaves its items to a later layout only where that comes.
/// </summary>
/// <remarks>
/// <para>
/// The items of a row that is laid out again are laid out at their heights then, and not before
/// (<c>CssBox.LeavesHeightsToALaterLayout</c>). In a few places that layout was taken to come and did not. The items
/// stayed as tall as their content, or 0px tall, and what was in them was not laid out at all.
/// </para>
/// <para>
/// The boxes are in a block 200px wide. The tests give how far each is from the top of the one it is in and how tall
/// it is, with what is in it in brackets (<see cref="LayoutTestPage.Heights"/>). Unless the test says otherwise, all
/// numbers are measured in Chromium 159.
/// </para>
/// </remarks>
public sealed class FlexItemsLeftUnfinishedTests
{
    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>
    /// The document in a frame is laid out by itself once the page is, and no layout of an item around the frame comes
    /// after that. In a frame that fills what is left of a page, a column with a <c>min-height</c> waited for one, and so
    /// did a column in a row, and in a grid: the 210px item between two of 20px was 10px tall, and the last at 30px.
    /// </summary>
    [Theory]
    [InlineData("none", Column + "height:250px")]
    [InlineData("none", Column + "min-height:250px")]
    [InlineData("none", "display:flex;height:250px")]
    [InlineData("none", "display:grid;height:250px")]
    [InlineData("block", Column + "height:250px")]
    [InlineData("block", Column + "min-height:250px")]
    [InlineData("block", "display:flex;height:250px")]
    [InlineData("block", "display:grid;height:250px")]
    public void Columns_In_A_Frame_Do_Not_Wait_For_An_Item_Around_It(string display, string container)
    {
        var page = new LayoutTestPage("200px");
        var parts = Styled(page.Block, Column + "height:300px");
        Styled(parts, "height:50px");

        // As Broiler.HTML puts the document there. Until the page is laid out an iframe's is not displayed, and an
        // object's is.
        var context = Styled(Styled(parts, "flex-grow:1"), $"display:{display}");
        context.IsNestedBrowsingContextRoot = true;
        var body = Styled(Styled(context, ""), "");

        Item(container,
            Item(Column + "flex-grow:1",
                Item("height:20px"), Item("flex-grow:1", Item("height:10px")), Item("height:20px")))(body);

        page.Layout();

        Assert.Equal("0+250(0+250(0+20 20+210(0+10) 230+20))", Heights(body));
        page.AssertNothingWaits();
    }

    /// <summary>
    /// A column lays an item with a grid in it out once more as it is, if the grid has left something for that. This is
    /// the last layout of the item, and a row in the grid waited for another: a column in the row, stretched to the 60px
    /// of its row and with an item that grows to 55px, was 5px tall.
    /// </summary>
    [Fact]
    public void Rows_In_A_Grid_Do_Not_Wait_For_A_Layout_After_The_Last() =>
        AssertHeights("0+100(0+60(0+60(0+60(0+60(0+55 55+5)))))",
            Item(Column + "height:100px",
                Item(Column + "min-height:60px",
                    Item("display:grid;flex-grow:1",
                        Item("display:flex",
                            Item(Column + "width:20px", Item("flex-grow:1"), Item("height:5px")))))));

    /// <summary>
    /// A positioned box is laid out again for the height of its containing block, after the item it is in. In an item
    /// that a <c>max-width</c> keeps from being as wide as its column, the columns in the box waited for the item to be
    /// stretched, though it had been: the box was 0px tall at 20px, where it is 50px tall and begins 30px above that.
    /// </summary>
    [Fact]
    public void Columns_In_A_Positioned_Box_Do_Not_Wait_For_An_Item_Laid_Out_Before_It() =>
        AssertHeights("0+20(0+20(0+20(0+20 -30+50(0+50(0+50(0+50(0+10)))))))",
            Item("position:relative",
                Item(Column,
                    Item("max-width:100px",
                        Item("height:20px"),
                        Item("position:absolute;bottom:0",
                            Item(Column, Item(Column, Item("flex-basis:50px", Item("width:20px;height:10px")))))))));

    /// <summary>
    /// A row with a height can stretch a column to nothing, by the column's <c>max-height</c>, or as its margin takes up
    /// the line. Its items shrink into that, one to the 10px box in it and one to nothing. They were left waiting for
    /// it, and the second was 10px tall.
    /// </summary>
    [Theory]
    [InlineData("height:100px", "max-height:0", "0+100(0+0(0+10(0+10) 10+0))")]
    [InlineData("height:20px", "margin-top:20px", "0+20(20+0(0+10(0+10) 10+0))")]
    public void A_Column_Stretched_To_Nothing_Lays_Its_Items_Out(string row, string column, string expected) =>
        AssertHeights(expected,
            Item("display:flex;" + row,
                Item(Column + "width:50px;" + column,
                    Item("flex-basis:30px", Item("height:10px")),
                    Item("height:10px"))));

    /// <summary>
    /// How wide a table with limits is shows in its own layout: around a 100px wide box, one with
    /// <c>max-width: 60px</c> is 100px wide, as is the column it is in. That was taken to stretch it from 60px after, or
    /// to narrow it from its <c>min-width</c>, and the columns in it waited for that, 0px tall.
    /// </summary>
    [Theory]
    [InlineData("max-width:60px")]
    [InlineData("min-width:120px")]
    public void Columns_In_A_Table_Do_Not_Wait_For_A_Width_It_Has_Already(string table)
    {
        var page = Page(
            Item(Column + "width:100px",
                Item("display:table;" + table,
                    Item("display:table-row",
                        Item("display:table-cell",
                            Item(Column,
                                Item(Column + "align-self:flex-start",
                                    Item("flex-basis:20px", Item("width:100px;height:30px")))))))));

        page.Layout();

        page.AssertNothingWaits();
        Assert.Equal(30, page.Block.Boxes[0].Size.Height, 1);
    }

    /// <summary>
    /// A flex container in an inline box is not laid out as one here: its items are, on the lines that the inline box
    /// is on, where browsers lay the container out as a block. They waited for the container, and what was in them
    /// stayed 0px tall.
    /// </summary>
    [Fact]
    public void Items_Do_Not_Wait_For_A_Container_In_An_Inline_Box()
    {
        var page = Page(
            Item("display:inline",
                Item(Column, Item("flex-basis:50px", Item("height:20px"))),
                Item(Column, Item("writing-mode:vertical-lr;flex-basis:50px", Item("display:flex", Item("display:flex")))),
                Item(Column,
                    Item("flex-basis:50px",
                        Item("display:grid;height:60px",
                            Item("display:flex",
                                Item(Column + "width:20px", Item("flex-grow:1"), Item("height:5px"))))))));

        page.Layout();

        var containers = page.Block.Boxes[0].Boxes;
        page.AssertNothingWaits();
        Assert.Equal(20, containers[0].Boxes[0].Boxes[0].Size.Height, 1);
        Assert.Equal("0+60(0+60(0+55 55+5))", Heights(containers[2].Boxes[0].Boxes[0]));
    }

    /// <summary>Nothing waits in random flex containers in each other when the page is laid out, once or twice.</summary>
    [Fact(Timeout = 600000)]
    public void Nothing_Waits_In_Random_Nests()
    {
        for (int seed = 0; seed < 500; seed++)
        {
            var random = new Random(seed);
            var page = new LayoutTestPage("200px");
            Fill(page.Block, random, depth: 0);

            for (int layout = 0; layout < 2; layout++)
            {
                page.Layout();
                page.AssertNothingWaits($" in the page of seed {seed}");
            }
        }
    }

    private static void Fill(CssBox parent, Random random, int depth)
    {
        string Any(params string[] values) => values[random.Next(values.Length)];

        for (int count = depth == 0 ? 1 : random.Next(1, 4); count > 0; count--)
        {
            string style = Any(Column, Column, Column, "display:flex;", Column + "flex-direction:column-reverse;", "", "")
                + Any("height:50px;", "height:100px;", "height:80px;", "height:50%;", "height:100%;", "", "", "")
                + Any("flex-grow:1;", "flex-grow:1;", "flex-basis:50px;", "flex-basis:0%;", "flex-shrink:0;", "", "", "")
                + Any("min-height:60px;", "max-height:40px;", "max-height:0;", "", "", "", "", "")
                + Any("align-self:flex-start;", "align-items:center;", "margin-top:20px;", "margin-top:-5px;", "", "", "", "")
                + Any("position:relative;", "flex-wrap:wrap;", "justify-content:center;", "width:50px;", "", "", "", "");

            var box = Styled(parent, style);
            if (depth < 5 && random.Next(4) > 0)
                Fill(box, random, depth + 1);
            else
                Styled(box, Any("width:10px;height:10px", "height:50%", "height:30px", "position:absolute;bottom:0;height:20px"));
        }
    }

    private static LayoutTestPage Page(Action<CssBox> content)
    {
        var page = new LayoutTestPage("200px");
        content(page.Block);
        return page;
    }

    private static void AssertHeights(string expected, Action<CssBox> content)
    {
        var page = Page(content);

        page.Layout();

        Assert.Equal(expected, Heights(page.Block));
        page.AssertNothingWaits();
    }
}
