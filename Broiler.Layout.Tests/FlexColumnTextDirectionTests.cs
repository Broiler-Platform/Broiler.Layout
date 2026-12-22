using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §5.2 and §8.3: the cross axis of a column flex container runs as its text does, so in
/// right-to-left text its items start at the right, and its lines are stacked from there.
/// </summary>
/// <remarks>
/// <para>
/// The column's items stood at its left, or, when they were aligned, at the edge of left-to-right text.
/// Worse, an item was painted away from there: line layout, which stacks a column's items, aligns its
/// lines by the direction of the text and by <c>text-align</c>, and that moved the rectangle an item is
/// painted at without moving the item.
/// </para>
/// <para>
/// Each container is 200px wide between 11px and 7px of padding, on a page of its own, and each number
/// is how far an item is from the left of the container's content box. All of them are measured in
/// Chromium 159.
/// </para>
/// </remarks>
public sealed class FlexColumnTextDirectionTests
{
    /// <summary>
    /// A 40px item with margins of 9px and 3px and a 250px one, wider than the column, which overflows
    /// it on the side its alignment leaves open (CSS Box Alignment 3 §4.4), and on both when centred.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("normal", "9 0", "157 -50")]
    [InlineData("stretch", "9 0", "157 -50")]
    [InlineData("flex-start", "9 0", "157 -50")]
    [InlineData("flex-end", "157 -50", "9 0")]
    [InlineData("start", "9 0", "157 -50")]
    [InlineData("end", "157 -50", "9 0")]
    [InlineData("self-start", "9 0", "157 -50")]
    [InlineData("self-end", "157 -50", "9 0")]
    [InlineData("center", "83 -25", "83 -25")]
    public void Align_Items_Goes_By_The_Text(string alignItems, string ltr, string rtl) =>
        AssertColumns(ltr, rtl, column =>
        {
            column.AlignItems = alignItems;
            (Item(column, "40px").MarginLeft, column.Boxes[0].MarginRight) = ("9px", "3px");
            Item(column, "250px");
        });

    /// <summary>
    /// <c>self-start</c> and <c>self-end</c> go by the text of the item: of two 40px ones, the first
    /// holds left-to-right text and the second right-to-left text.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("self-start", "0 160")]
    [InlineData("self-end", "160 0")]
    public void Self_Start_Goes_By_The_Text_Of_The_Item(string alignItems, string lefts) =>
        AssertColumns(lefts, lefts, column =>
        {
            column.AlignItems = alignItems;
            Item(column, "40px").Direction = "ltr";
            Item(column, "40px").Direction = "rtl";
        });

    /// <summary>
    /// A stretched item fills the column in either direction. One its <c>max-width</c> holds at 60px
    /// is at the start of the text.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Stretched_Item_Is_At_The_Start() =>
        AssertColumns("0 0", "0 140", column =>
        {
            Item(column, "auto");
            Item(column, "auto").MaxWidth = "60px";
        }, column => Assert.Equal([200f, 60f], column.Boxes.Select(item => item.Size.Width)));

    /// <summary>
    /// In a column with a height, whose items are laid out again for it, they stay aligned, and one
    /// with an <c>auto</c> width that grows keeps it: 33px, from what it holds. A centred item stood at
    /// the left there, and a growing one took the column's width.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("center", "80 84", "80 84")]
    [InlineData("flex-start", "0 0", "160 167")]
    [InlineData("flex-end", "160 167", "0 0")]
    public void Items_Stay_Aligned_In_A_Column_With_A_Height(string alignItems, string ltr, string rtl) =>
        AssertColumns(ltr, rtl, column =>
        {
            (column.AlignItems, column.Height) = (alignItems, "100px");
            Item(column, "40px");
            var growing = Item(column, "auto");
            (growing.Height, growing.FlexGrow, growing.FlexBasis) = (CssConstants.Auto, "1", "0px");
            Item(growing, "33px");
        }, column => Assert.Equal([40f, 33f], column.Boxes.Select(item => item.Size.Width)));

    /// <summary>
    /// A stretched item is as wide as its column whatever it holds: laid out again for its height, one
    /// with margins of 9px and 5px that holds a 300px box is 186px wide, and the box overflows it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Stretched_Item_Is_Not_As_Wide_As_What_It_Holds() =>
        AssertColumns("9", "9", column =>
        {
            column.Height = "100px";
            var item = Item(column, "auto");
            (item.MarginLeft, item.MarginRight, item.Height) = ("9px", "5px", CssConstants.Auto);
            (item.FlexGrow, item.FlexBasis) = ("1", "0px");
            Item(item, "300px");
        }, column => Assert.Equal(186, column.Boxes[0].Size.Width, 1));

    /// <summary>
    /// In a wrapping column it is as wide as its line. The second item grows by the 10px the first line
    /// has left, is laid out again for that, and stays as wide as the first, 40px.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Stretched_Item_Is_As_Wide_As_Its_Line() =>
        AssertColumns("0 0 40", "160 160 110", column =>
        {
            (column.FlexWrap, column.AlignContent, column.Height) = ("wrap", "flex-start", "100px");
            foreach (var (width, height, grow) in ((string, string, string)[])
                [("40px", "60px", "0"), ("30px", "30px", "1"), ("50px", "60px", "0")])
            {
                var item = Item(column, "auto");
                (item.Height, item.FlexGrow) = (CssConstants.Auto, grow);
                Item(item, width).Height = height;
            }
        }, column => Assert.Equal([40f, 40f, 50f], column.Boxes.Select(item => item.Size.Width)));

    /// <summary>
    /// A relative offset is from the item's place, in <c>column-reverse</c>, too, which dropped it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Relative_Offset_Is_From_The_Items_Place() =>
        AssertColumns("5", "165", column =>
        {
            var item = Item(column, "40px");
            (item.Position, item.Left) = (CssConstants.Relative, "5px");
        });

    /// <summary>
    /// CSS Flexbox §4.1: an absolutely positioned child with no insets, 20px wide here, is across the
    /// column where it would be as the only item, by its own <c>align-self</c>. <c>justify-self</c>
    /// says nothing in a flex container.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("auto", "0", "180")]
    [InlineData("flex-start", "0", "180")]
    [InlineData("flex-end", "180", "0")]
    [InlineData("start", "0", "180")]
    [InlineData("end", "180", "0")]
    [InlineData("self-end", "180", "0")]
    [InlineData("last baseline", "180", "0")]
    [InlineData("center", "90", "90")]
    public void A_Positioned_Child_Is_Where_A_Lone_Item_Would_Be(string alignSelf, string ltr, string rtl) =>
        AssertColumns(ltr, rtl, column =>
        {
            (column.Position, column.Height) = (CssConstants.Relative, "60px");
            var child = Item(column, "20px");
            (child.Position, child.AlignSelf, child.JustifySelf) = (CssConstants.Absolute, alignSelf, "center");
        });

    /// <summary>
    /// <c>text-align</c> and <c>text-indent</c> are for the text of a block, and move no item of a
    /// column. <c>text-align: center</c> painted a 40px item in the middle of its column.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("left")]
    [InlineData("right")]
    [InlineData("center")]
    [InlineData("end")]
    public void Text_Align_Moves_No_Item(string textAlign) =>
        AssertColumns("0", "160", column =>
        {
            (column.TextAlign, column.TextIndent) = (textAlign, "9px");
            Item(column, "40px");
        });

    /// <summary>
    /// The lines of a wrapping column are stacked from the start of the text, and those of
    /// <c>wrap-reverse</c> from its end; <c>align-content</c> places them by the same rules as
    /// <c>justify-content</c> does items. In a column 40px tall with a 6px gap, two items 40 and 30px
    /// wide are on the first line and two 20 and 50px wide on the second.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("wrap", "normal", "0 0 98 98", "160 170 82 52")]
    [InlineData("wrap", "flex-start", "0 0 46 46", "160 170 134 104")]
    [InlineData("wrap", "flex-end", "104 104 150 150", "56 66 30 0")]
    [InlineData("wrap", "start", "0 0 46 46", "160 170 134 104")]
    [InlineData("wrap", "end", "104 104 150 150", "56 66 30 0")]
    [InlineData("wrap", "center", "52 52 98 98", "108 118 82 52")]
    [InlineData("wrap", "space-between", "0 0 150 150", "160 170 30 0")]
    [InlineData("wrap-reverse", "normal", "160 170 82 52", "0 0 98 98")]
    [InlineData("wrap-reverse", "flex-start", "160 170 134 104", "0 0 46 46")]
    [InlineData("wrap-reverse", "flex-end", "56 66 30 0", "104 104 150 150")]
    [InlineData("wrap-reverse", "start", "56 66 30 0", "104 104 150 150")]
    [InlineData("wrap-reverse", "end", "160 170 134 104", "0 0 46 46")]
    [InlineData("wrap-reverse", "center", "108 118 82 52", "52 52 98 98")]
    [InlineData("wrap-reverse", "space-between", "160 170 30 0", "0 0 150 150")]
    public void Lines_Are_Stacked_From_The_Start_Of_The_Text(string wrap, string alignContent, string ltr, string rtl) =>
        AssertColumns(ltr, rtl, column =>
        {
            (column.FlexWrap, column.AlignContent, column.AlignItems) = (wrap, alignContent, "flex-start");
            (column.Height, column.ColumnGap) = ("40px", "6px");
            foreach (string width in (string[])["40px", "30px", "20px", "50px"])
                Item(column, width).Height = "20px";
        });

    /// <summary>
    /// A wrapping column whose items are all on one line places that by <c>align-content</c> as well.
    /// It was as wide as the column whatever that said.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex-start", "0 0", "160 170")]
    [InlineData("flex-end", "160 160", "0 10")]
    [InlineData("center", "80 80", "80 90")]
    public void A_Lone_Line_Is_Placed(string alignContent, string ltr, string rtl) =>
        AssertColumns(ltr, rtl, column =>
        {
            (column.FlexWrap, column.AlignContent, column.AlignItems, column.Height) =
                ("wrap", alignContent, "flex-start", "100px");
            Item(column, "40px");
            Item(column, "30px");
        });

    /// <summary>
    /// Lays out a column in left-to-right and in right-to-left text, by <c>flex</c> and by
    /// <c>inline-flex</c> and by <c>column</c> and by <c>column-reverse</c>, none of which changes where
    /// its items are across it, and compares that with <paramref name="ltr"/> and
    /// <paramref name="rtl"/>. Each item is painted where it is.
    /// </summary>
    private static void AssertColumns(string ltr, string rtl, Action<CssBox> fill, Action<CssBox>? check = null)
    {
        foreach (string direction in (string[])["ltr", "rtl"])
        {
            foreach (string display in (string[])["flex", "inline-flex"])
            {
                foreach (string flexDirection in (string[])["column", "column-reverse"])
                {
                    var page = new LayoutTestPage("800px");
                    var column = LayoutTestPage.Box(page.Block, box =>
                    {
                        (box.Display, box.Direction, box.FlexDirection) = (display, direction, flexDirection);
                        (box.Width, box.PaddingLeft, box.PaddingRight) = ("200px", "11px", "7px");
                    });
                    fill(column);

                    page.Layout();

                    Assert.Equal(direction == "ltr" ? ltr : rtl, string.Join(" ", column.Boxes.Select(item =>
                        (int)Math.Round(item.Location.X - column.ClientLeft, MidpointRounding.AwayFromZero))));
                    check?.Invoke(column);

                    // FragmentTreeBuilder: a box with line rectangles is painted at them.
                    foreach (var item in column.Boxes)
                        Assert.All(item.Rectangles.Values, painted => Assert.Equal(item.Location.X, painted.X, 1));
                }
            }
        }
    }

    /// <summary>A 10px tall item, in text that runs as its container's does.</summary>
    private static CssBox Item(CssBox parent, string width) =>
        LayoutTestPage.Box(parent, box =>
            (box.Width, box.Height, box.FlexShrink, box.Direction) = (width, "10px", "0", parent.Direction));
}
