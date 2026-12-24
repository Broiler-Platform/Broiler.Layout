using System.Drawing;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §9.9.1: a column that breaks its items into lines, at its <c>height</c> or its
/// <c>max-height</c>, is as wide as the lines are side by side, where its width comes from what is in it.
/// </summary>
/// <remarks>
/// <para>
/// It was as wide as its widest item, and the boxes around it that shrink to fit were no wider. The lines after
/// the first ran out of them all: of a menu that shows its links in two columns, the second was beside the menu.
/// </para>
/// <para>
/// Each page is a block 300px wide. The tests give how far each box in it is from the left and the top of the
/// one it is in and how wide and tall it is, with the same of what is in it in brackets
/// (<see cref="LayoutTestPage.Places"/>). All numbers are measured in Chromium 159.
/// </para>
/// </remarks>
public sealed class FlexColumnIntrinsicWidthTests
{
    /// <summary>Two items, which are on a line each in a column of 50px.</summary>
    private static readonly Action<CssBox>[] TwoLines = [Box(20, 40), Box(20, 40)];

    /// <summary>
    /// Two items of 20px by 40px are on a line each in 50px, and the column is 40px wide: in a line of text, as
    /// a float, positioned, and as wide as it says its content is. The narrowest it can be is one of them.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Column_Is_As_Wide_As_Its_Lines()
    {
        AssertPlaces("0,0 40x40(0,0 20x40 20,0 20x40)", Column("display:inline-flex;max-height:50px", TwoLines));
        AssertPlaces("0,0 40x50(0,0 20x40 20,0 20x40)", Column("display:inline-flex;height:50px", TwoLines));
        AssertPlaces("0,0 40x50(20,10 20x40 0,10 20x40)", Column("display:inline-flex;height:50px;flex-direction:column-reverse;flex-wrap:wrap-reverse", TwoLines));
        AssertPlaces("0,0 40x40(0,0 20x40 20,0 20x40)", Column("display:flex;float:left;max-height:50px", TwoLines));
        AssertPlaces("0,0 40x50(0,0 20x40 20,0 20x40)", Column("display:flex;float:left;height:50px", TwoLines));
        AssertPlaces("0,0 40x40(0,0 20x40 20,0 20x40)", Column("display:flex;position:absolute;max-height:50px", TwoLines));
        AssertPlaces("0,0 40x40(0,0 20x40 20,0 20x40)", Column("display:flex;width:fit-content;max-height:50px", TwoLines));
        AssertPlaces("0,0 40x40(0,0 20x40 20,0 20x40)", Column("display:flex;width:max-content;max-height:50px", TwoLines));
        AssertPlaces("0,0 20x40(0,0 20x40 20,0 20x40)", Column("display:flex;width:min-content;max-height:50px", TwoLines));
    }

    /// <summary>
    /// Each line counts with its widest item and that one's margins, and the gaps between the lines, the
    /// column's padding and its borders come on top.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Lines_Gaps_And_Edges_Add_Up()
    {
        AssertPlaces("0,0 50x40(0,0 20x40 20,0 30x20 20,20 10x20)", Column("display:inline-flex;max-height:50px", Box(20, 40), Box(30, 20), Box(10, 20)));
        AssertPlaces("0,0 47x40(3,0 20x40 27,0 20x40)", Column("display:inline-flex;max-height:50px", Item("width:20px;height:40px;margin-left:3px;margin-right:4px"), Box(20, 40)));
        AssertPlaces("0,0 74x40(0,0 20x40 27,0 20x40 54,0 20x40)", Column("display:inline-flex;max-height:50px;column-gap:7px", Box(20, 40), Box(20, 40), Box(20, 40)));
        AssertPlaces("0,0 50x40(0,0 20x40 20,0 20x40)", Column("display:inline-flex;max-height:50px;padding-left:5px;padding-right:3px;border-left-width:2px;border-left-style:solid",
                TwoLines));
        AssertPlaces("0,0 80x32(0,0 32x16 0,16 32x16 32,0 48x16 32,16 48x16)", Column("display:inline-flex;max-height:40px", Text("ab"), Text("abcd"), Text("abcdef"), Text("a")));
    }

    /// <summary>
    /// The items are on their lines by <c>order</c>: the last, 20px wide, comes first here and shares its line
    /// with the 40px wide one. With the 10px wide one on the next, that is 50px. By their order in the document,
    /// each would be on a line of its own, 70px in all.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Items_Share_A_Line_By_Their_Order()
    {
        var page = new LayoutTestPage("300px");
        Column("display:inline-flex;max-height:50px", Box(40, 20), Box(10, 40), Item("width:20px;height:30px;order:-1"))(page.Block);

        page.Layout();

        Assert.Equal(new SizeF(50, 50), page.Block.Boxes[0].Size);
    }

    /// <summary>
    /// The limits of the column hold, and so does the room there is: in 50px, three lines of 20px are in a
    /// column of 50px, and text wraps in it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void It_Is_No_Wider_Than_There_Is_Room()
    {
        AssertPlaces("0,0 100x40(0,0 20x40 50,0 20x40)", Column("display:inline-flex;max-height:50px;min-width:100px", TwoLines));
        AssertPlaces("0,0 30x40(0,0 20x40 20,0 20x40)", Column("display:inline-flex;max-height:50px;max-width:30px", TwoLines));
        AssertPlaces("0,0 50x0(0,0 50x40(0,0 20x40 20,0 20x40 40,0 20x40))", Item("width:50px", Column("display:flex;float:left;max-height:50px", Box(20, 40), Box(20, 40), Box(20, 40))));
        AssertPlaces("0,0 50x0(0,0 50x32(0,0 50x32 50,0 50x32))", Item("width:50px", Column("display:flex;float:left;max-height:40px", Text("abc abc"), Text("abc abc"))));
    }

    /// <summary>
    /// With all of its items on one line, a column is as wide as the widest, as one without a limit is. The space
    /// at the end of a text does not count.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void With_One_Line_It_Is_As_Wide_As_Its_Widest_Item()
    {
        AssertPlaces("0,0 30x40(0,0 20x20 0,20 30x20)", Column("display:inline-flex;max-height:50px", Box(20, 20), Box(30, 20)));
        AssertPlaces("0,0 20x50(0,0 20x50)", Column("display:inline-flex;max-height:50px", Box(20, 80)));
        AssertPlaces("0,0 56x16(0,0 56x16)", Column("display:inline-flex;max-height:50px", Text("a abcde ")));
        AssertPlaces("0,0 56x36(0,0 56x16 0,16 20x20)", Column("display:inline-flex;max-height:50px", Text("a abcde "), Box(20, 20)));
        AssertPlaces("0,0 30x80(0,0 20x40 0,40 30x40)", Column("display:inline-flex", Box(20, 40), Box(30, 40)));
    }

    /// <summary>
    /// CSS Sizing 3 §5.2.1: a percentage of the width that is being measured counts as <c>auto</c>, as no limit
    /// or as nothing. The item with it takes that much of the column all the same, once that has its width.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Percentages_Of_It_Do_Not_Count()
    {
        AssertPlaces("0,0 140x40(0,0 70x40(0,0 40x5) 70,0 100x40)", Column("display:inline-flex;max-height:50px", Item("width:50%;height:40px", Box(40, 5)), Box(100, 40)));
        AssertPlaces("0,0 100x40(0,0 20x40 20,0 100x40)", Column("display:inline-flex;max-height:50px", Item("min-width:20%;height:40px"), Box(100, 40)));
        AssertPlaces("0,0 180x40(0,0 80x40(0,0 80x5) 80,0 100x40)", Column("display:inline-flex;max-height:50px", Item("max-width:50%;height:40px", Box(80, 5)), Box(100, 40)));
        AssertPlaces("0,0 120x40(12,0 20x40 32,0 100x40)", Column("display:inline-flex;max-height:50px", Item("margin-left:10%;width:20px;height:40px"), Box(100, 40)));
        AssertPlaces("0,0 120x40(0,0 32x40 32,0 100x40)", Column("display:inline-flex;max-height:50px", Item("padding-left:10%;width:20px;height:40px"), Box(100, 40)));
        AssertPlaces("0,0 100x40(0,0 20x40 20,0 100x20)", Column("display:inline-flex;max-height:50px", Item("padding-top:20%;width:20px;height:20px"), Box(100, 20)));
    }

    /// <summary>
    /// Nor do they for how the text in an item wraps, which decides on the lines. In 30% of 100px it takes two
    /// lines of text, and the other item is beside it, but the column is as wide as with both on one line. With
    /// a width of 30px it is the other way around: the minimum makes room for the text again.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Nor_Do_They_For_How_Tall_The_Items_Are()
    {
        AssertPlaces("0,0 100x32(0,0 30x32 30,0 100x20)", Column("display:inline-flex;max-height:50px", Text("abc abc", "width:30%"), Box(100, 20)));
        AssertPlaces("0,0 100x32(0,0 30x32 30,0 100x20)", Column("display:inline-flex;max-height:50px", Text("abc abc", "max-width:30%"), Box(100, 20)));
        AssertPlaces("0,0 130x36(0,0 78x16 0,16 100x20)", Column("display:inline-flex;max-height:50px", Text("abc abc", "width:30px;min-width:60%"), Box(100, 20)));
    }

    /// <summary>
    /// A percentage of an item is another matter: that has its width when the lines are found. Of tiles that are
    /// as tall as a part of their width, as the ones that keep the room for a picture are, those share a line that
    /// fit on it. For how wide an item is they are nothing, though: a table asks for that again when it knows the
    /// lines, and "abc" is 24px wide.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Percentages_Of_An_Item_Count()
    {
        AssertPlaces("0,0 80x100(0,0 40x30(0,0 40x30) 0,30 40x40(0,0 40x40) 40,0 40x60(0,0 40x60) 40,60 40x20(0,0 40x20))",
            Column("display:inline-flex;height:100px", Tile(75), Tile(100), Tile(150), Tile(50)));
        AssertPlaces("0,0 300x80(0,0 80x80(0,0 40x30(0,0 40x30) 0,30 40x40(0,0 40x40) 40,0 40x60(0,0 40x60) 40,60 40x20(0,0 40x20)) 80,0 20x10)",
            Item("display:flex", Column("display:flex;max-height:100px", Tile(75), Tile(100), Tile(150), Tile(50)), Box(20, 10)));
        AssertPlaces("0,0 140x32(0,0 40x32(0,0 20x32) 40,0 100x20)", Column("display:inline-flex;max-height:50px", Item("", Text("abc a", "width:50%")), Box(100, 20)));

        var page = new LayoutTestPage("300px");
        var table = Styled(page.Block, "display:table");
        Column("display:flex;height:50px", Item("", Text("abc", "padding-left:50%")), Item(""))(table);

        page.Layout();

        Assert.Equal(new SizeF(24, 50), table.Size);
    }

    /// <summary>An item that is as wide as its content counts with that width: 56px, or 32px for its longest word.</summary>
    [Fact(Timeout = 600000)]
    public void An_Item_As_Wide_As_Its_Content_Counts_With_That()
    {
        AssertPlaces("0,0 76x40(0,0 56x40 56,0 20x40)", Column("display:inline-flex;max-height:50px", Text("ab abcd", "width:max-content;height:40px"), Box(20, 40)));
        AssertPlaces("0,0 76x40(0,0 56x16 56,0 20x40)", Column("display:inline-flex;max-height:50px", Text("ab abcd", "width:fit-content"), Box(20, 40)));
        AssertPlaces("0,0 52x40(0,0 32x32 32,0 20x40)", Column("display:inline-flex;max-height:50px", Text("ab abcd", "width:min-content"), Box(20, 40)));
        AssertPlaces("0,0 52x50(0,0 52x50(0,0 32x32 32,0 20x40))", Item("float:left", Column("display:flex;height:50px", Text("ab abcd", "width:min-content"), Box(20, 40))));
    }

    /// <summary>
    /// So are the boxes around the column as wide as its lines: a float, a positioned box, a row it is in, the
    /// cell of a table, the column of a grid, and another column with it on one of its lines.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void So_Are_The_Boxes_Around_It()
    {
        AssertPlaces("0,0 40x40(0,0 40x40(0,0 20x40 20,0 20x40))", Item("float:left", Column("display:flex;max-height:50px", TwoLines)));
        AssertPlaces("0,0 60x56(0,0 60x16 0,16 60x40(0,0 20x40 20,0 20x40 40,0 20x40))", Item("position:absolute", Text("ab"), Column("display:flex;max-height:50px", Box(20, 40), Box(20, 40), Box(20, 40))));
        AssertPlaces("0,0 300x40(0,0 40x40(0,0 20x40 20,0 20x40) 40,0 20x10)", Item("display:flex", Column("display:flex;max-height:50px", TwoLines), Box(20, 10)));
        AssertPlaces("0,0 70x40(0,0 50x40(0,0 20x40 20,0 20x40 40,0 20x40) 50,0 20x10)", Item("display:flex;width:70px",
                Column("display:flex;max-height:50px", Box(20, 40), Box(20, 40), Box(20, 40)), Item("width:20px;height:10px;flex-shrink:0")));
        AssertPlaces("0,0 300x40(0,0 40x40(0,0 20x40 20,0 20x40))", Item("display:flex;flex-direction:column;align-items:flex-start", Column("display:flex;max-height:50px", TwoLines)));
        AssertPlaces("0,0 40x40(0,0 40x40(0,0 20x40 20,0 20x40))", Item("display:inline-grid", Column("display:flex;max-height:50px", TwoLines)));
        AssertPlaces("0,0 60x40(0,0 40x40(0,0 20x40 20,0 20x40) 40,0 20x40)", Column("display:inline-flex;max-height:60px", Column("display:flex;max-height:50px", TwoLines), Box(20, 40)));

        // Its column is in an anonymous cell of the table.
        var page = new LayoutTestPage("300px");
        var table = Styled(page.Block, "display:table");
        Column("display:flex;max-height:50px", TwoLines)(table);

        page.Layout();

        Assert.Equal(new SizeF(40, 40), table.Size);
    }

    /// <summary>
    /// An item counts with its whole height for the lines, whatever the column is in. A column around it lays out
    /// what is in it twice, once it is stretched, and a nested column and a grid leave their gaps and their rows
    /// to that second layout. They are 40px tall here, and the box after them is on another line.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Its_Items_Are_As_Tall_As_They_Get()
    {
        AssertPlaces("0,0 300x40(0,0 300x40(0,0 40x40(0,0 20x40(0,0 20x10 0,30 20x10) 20,0 20x20) 40,0 20x10))", Page(Row(Item("display:flex;flex-direction:column;row-gap:20px", Box(20, 10), Box(20, 10)))));
        AssertPlaces("0,0 300x40(0,0 300x40(0,0 40x40(0,0 20x40(0,0 20x40) 20,0 20x20) 40,0 20x10))", Page(Row(Item("display:flex;flex-direction:column", Item("width:20px;flex:0 0 40px")))));
        AssertPlaces("0,0 300x40(0,0 300x40(0,0 40x40(0,0 20x40(0,0 20x40(0,0 20x40)) 20,0 20x20) 40,0 20x10))", Page(Row(Item("display:grid", Item("", Box(20, 40))))));
        AssertPlaces("0,0 300x40(0,0 300x40(0,0 40x40(0,0 20x40(0,0 20x40(0,0 20x10(0,0 20x10) 0,30 20x10(0,0 20x10))) 20,0 20x20) 40,0 20x10))",
            Page(Row(Item("", Item("display:grid;row-gap:20px", Item("", Box(20, 10)), Item("", Box(20, 10)))))));
    }

    /// <summary>
    /// So does one with a column on a line of text: that line is as tall as the baseline of the column makes it, which
    /// is at the bottom of its first item. Shrunk to 30px, that leaves room for the box after it below, and all are on
    /// one line, 40px wide. By the 60px that the item declares, there would be two.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Column_On_A_Line_In_An_Item_Is_As_Tall_As_It_Gets()
    {
        var page = new LayoutTestPage("300px");
        Column("display:inline-flex;max-height:60px",
            Item("", Item("display:inline-flex;flex-direction:column;max-height:30px", Box(20, 60))), Box(40, 20))(page.Block);

        page.Layout();

        Assert.Equal(40, page.Block.Boxes[0].Size.Width);
    }

    /// <summary>
    /// Measuring a column does not decide where its lines are. In a grid, which asks how wide its items are, they
    /// are across the item, and they stay there when the column is measured once more after the layout.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Measuring_It_Leaves_Its_Lines_Where_They_Are()
    {
        AssertPlaces("0,0 300x40(0,0 300x40(0,0 300x40(0,0 20x40 160,0 140x40)))", Item("display:grid", Item("width:100%", Column("display:flex;max-height:50px", Box(20, 40), Item("height:40px")))));
        AssertPlaces("0,0 300x50(0,0 300x50(0,0 300x50(0,0 20x40 160,0 140x40)))", Item("display:grid;grid-template-columns:1fr",
                Item("width:100%", Column("display:flex;height:50px", Box(20, 40), Item("height:40px")))));

        var page = new LayoutTestPage("300px");
        Column("display:flex;max-height:50px", Box(20, 40), Item("height:40px"))(page.Block);

        page.Layout();
        page.Block.Boxes[0].GetMinMaxWidth(out _, out _);

        Assert.Equal("0,0 300x40(0,0 20x40 160,0 140x40)", Places(page.Block));
    }

    /// <summary>
    /// Where the height to break the lines at is known only once the box around the column has its own, the
    /// column is laid out again, and as wide as its lines are then: in the 100px of a pane that is flexed to
    /// them, where a <c>max-height</c> of 200px was the limit before, and in the 50px that are half of the box a
    /// positioned one is placed against, which is as tall as its content.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void It_Is_Measured_Again_For_Another_Height()
    {
        static Action<CssBox> Pane(string style) =>
            Item("display:flex;flex-direction:column;height:100px", Item("flex-grow:1;min-height:0",
                Column(style, Box(20, 40), Box(20, 40), Box(20, 40))));

        AssertPlaces("0,0 300x100(0,0 300x100(0,0 40x100(0,0 20x40 0,40 20x40 20,0 20x40)))", Pane("display:inline-flex;height:100%"));
        AssertPlaces("0,0 300x100(0,0 300x100(0,0 40x100(0,0 20x40 0,40 20x40 20,0 20x40)))", Pane("display:inline-flex;height:100%;max-height:200px"));
        AssertPlaces("0,0 300x100(0,0 300x100(0,0 40x80(0,0 20x40 0,40 20x40 20,0 20x40)))", Pane("display:flex;float:left;max-height:100%"));
        AssertPlaces("0,0 300x100(0,0 20x100 0,0 40x40(0,0 20x40 20,0 20x40))",
            Item("position:relative", Box(20, 100), Column("position:absolute;left:0;top:0;display:flex;max-height:50%", TwoLines)));
    }

    /// <summary>
    /// The items are laid out one below the other to measure them, and what the document comes to does not count
    /// that: neither where the column is, nor where it was in the layout before, further down.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Measuring_It_Does_Not_Make_The_Document_Longer()
    {
        var page = new LayoutTestPage("300px");
        var above = Styled(page.Block, "height:700px");
        Column("float:left;display:flex;max-height:50px", Item("", Box(20, 40)), Item("", Box(20, 40)))(page.Block);

        page.Layout();
        Assert.Equal("0,0 300x700 0,700 40x40(0,0 20x40(0,0 20x40) 20,0 20x40(0,0 20x40))", Places(page.Block));

        above.Height = "10px";
        page.Root.LayoutEnvironment.ActualSize = SizeF.Empty;
        page.Layout();

        Assert.Equal("0,0 300x10 0,10 40x40(0,0 20x40(0,0 20x40) 20,0 20x40(0,0 20x40))", Places(page.Block));
        Assert.True(page.Root.LayoutEnvironment.ActualSize.Height < 700, $"{page.Root.LayoutEnvironment.ActualSize}");
    }

    /// <summary>
    /// Measuring the column has put its items on lines already, at rectangles that they would be painted at. Only
    /// the one that its layout puts each at is left.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Its_Items_Are_Painted_Once_Where_They_Are()
    {
        foreach (string display in (string[])["display:inline-flex", "display:flex;float:left"])
        {
            var page = new LayoutTestPage("300px");
            var column = Styled(page.Block, $"{display};flex-direction:column;flex-wrap:wrap;max-height:50px;margin-left:7px");
            foreach (var _ in (int[])[1, 2])
                Styled(column, "width:20px;padding-top:40px");

            page.Layout();

            Assert.Equal(["0,0", "20,0"], column.Boxes.Select(item =>
            {
                var painted = Assert.Single(item.Rectangles).Value;
                return $"{Rounded(painted.X - column.ClientLeft)},{Rounded(painted.Y - column.ClientTop)}";
            }));
        }
    }

    /// <summary>
    /// A second layout of the same boxes makes them as wide as the first did, and puts them there, also where it
    /// knows how wide the boxes around the column were. One of an item that is wider by then does not.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Laying_It_Out_Again_Changes_Nothing()
    {
        foreach (var box in (Action<CssBox>[])
            [
                Item("float:left", Column("display:flex;max-height:50px", Item("width:50%;height:40px", Box(40, 5)), Box(20, 40), Text("ab"))),
                Item("display:inline-grid", Page(Column("display:flex;max-height:50px", Item("display:grid", Item("", Box(20, 40))), Box(20, 20)))),
            ])
        {
            var page = new LayoutTestPage("300px");
            box(page.Block);

            page.Layout();
            string first = Places(page.Block);
            page.Layout();

            Assert.Equal(first, Places(page.Block));
        }

        var changing = new LayoutTestPage("300px");
        Column("display:inline-flex;max-height:50px", TwoLines)(changing.Block);
        changing.Layout();
        changing.Block.Boxes[0].Boxes[1].Width = "30px";
        changing.Layout();

        Assert.Equal("0,0 50x40(0,0 20x40 20,0 30x40)", Places(changing.Block));
    }

    /// <summary>A flex container that is a column and wraps, unless <paramref name="style"/> says otherwise.</summary>
    private static Action<CssBox> Column(string style, params Action<CssBox>[] items) =>
        Item("flex-direction:column;flex-wrap:wrap;" + style, items);

    /// <summary>A flex container that is a column, as pages with a header and a footer are.</summary>
    private static Action<CssBox> Page(Action<CssBox> item) => Item("display:flex;flex-direction:column", item);

    /// <summary>
    /// A row with a column that breaks its lines at 50px, of <paramref name="item"/> and a box 20px tall, and with a
    /// box after it.
    /// </summary>
    private static Action<CssBox> Row(Action<CssBox> item) =>
        Item("display:flex", Column("display:flex;max-height:50px", item, Box(20, 20)), Box(20, 10));

    private static Action<CssBox> Box(int width, int height) => Item($"width:{width}px;height:{height}px");

    private static Action<CssBox> Text(string words, string style = "") => Item(style, parent => Words(parent, words));

    /// <summary>A box 40px wide with one in it that is as tall as the given percentage of that.</summary>
    private static Action<CssBox> Tile(int percentage) => Item("width:40px", Item($"padding-top:{percentage}%"));

    private static void AssertPlaces(string places, Action<CssBox> box)
    {
        var page = new LayoutTestPage("300px");
        box(page.Block);

        page.Layout();

        Assert.Equal(places, Places(page.Block));
    }
}
