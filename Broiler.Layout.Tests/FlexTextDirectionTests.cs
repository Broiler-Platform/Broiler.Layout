using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §5.1: a row flex container lays its items out the way its text runs, from the right in
/// right-to-left text, and <c>row-reverse</c> lays them out from the other end.
/// </summary>
/// <remarks>
/// <para>
/// The layout never read <c>direction</c>: the items of a right-to-left row stood at its left end, the
/// first leftmost. And <c>row-reverse</c> moved the items to the other end in the order they had, so
/// that the last, and not the first, stood at that end.
/// </para>
/// <para>
/// Each container is 200px wide between 11px and 7px of padding, on a page of its own, and each number
/// is how far an item is from the left of the container's content box. All of them are measured in
/// Chromium 159. Where four are given, they are for <c>row</c> and <c>row-reverse</c> in left-to-right
/// text and then for both in right-to-left text.
/// </para>
/// </remarks>
public sealed class FlexTextDirectionTests
{
    private static readonly (string Direction, string FlexDirection)[] Rows =
        [("ltr", "row"), ("ltr", "row-reverse"), ("rtl", "row"), ("rtl", "row-reverse")];

    /// <summary>
    /// The rows this was found with: two 40px boxes, by <c>display: flex</c> and by
    /// <c>inline-flex</c>. The first is at the end the row starts from, the second beside it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex", "ltr", "row", "0 40")]
    [InlineData("flex", "ltr", "row-reverse", "160 120")]
    [InlineData("flex", "rtl", "row", "160 120")]
    [InlineData("flex", "rtl", "row-reverse", "0 40")]
    [InlineData("inline-flex", "ltr", "row", "0 40")]
    [InlineData("inline-flex", "ltr", "row-reverse", "160 120")]
    [InlineData("inline-flex", "rtl", "row", "160 120")]
    [InlineData("inline-flex", "rtl", "row-reverse", "0 40")]
    public void Items_Go_From_The_Start_Of_The_Text(string display, string direction, string flexDirection, string lefts)
    {
        var page = new LayoutTestPage("800px");
        var row = Row(page, direction, flexDirection, [40, 40], box => box.Display = display);

        page.Layout();

        Assert.Equal(lefts, Lefts(row));
    }

    /// <summary>
    /// Three items of 50px, and three of 200px that do not shrink, in a right-to-left container of
    /// 300px at the left of the page: <c>left..right</c>. Those too wide reach out at the left.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "250..300 200..250 150..200", "100..300 -100..100 -300..-100")]
    [InlineData("justify-content:center", "175..225 125..175 75..125", "250..450 50..250 -150..50")]
    [InlineData("flex-direction:row-reverse", "0..50 50..100 100..150", "0..200 200..400 400..600")]
    [InlineData("flex-wrap:wrap", "250..300 200..250 150..200", "100..300 100..300 100..300")]
    [InlineData("flex-direction:column;align-items:flex-start", "250..300 250..300 250..300", "100..300 100..300 100..300")]
    [InlineData("flex-direction:column;align-items:center", "125..175 125..175 125..175", "50..250 50..250 50..250")]
    public void A_Right_To_Left_Container_Starts_At_Its_Right(string style, params string[] places)
    {
        foreach (var (width, expected) in ((string, string)[])[("50px", places[0]), ("200px", places[1])])
        {
            var page = new LayoutTestPage("1024px");
            var container = MeasuredBoxes.Add(page.Block, "width:300px;direction:rtl;display:flex;" + style);
            var items = Enumerable.Range(0, 3)
                .Select(_ => MeasuredBoxes.Add(container, $"width:{width};height:10px;flex-shrink:0")).ToArray();

            page.Layout();

            Assert.Equal(expected, MeasuredBoxes.Across(items));
        }
    }

    /// <summary>
    /// <c>flex-start</c> and <c>flex-end</c>, and in a flex container <c>flow-start</c> and
    /// <c>flow-end</c>, are the ends the items are laid out from and towards, <c>start</c> and
    /// <c>end</c> those of the text, whatever <c>row-reverse</c> does, and <c>left</c> and
    /// <c>right</c> those of the page. Items 40, 30 and 20px wide leave 110px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("normal", "0 40 70", "160 130 110", "160 130 110", "0 40 70")]
    [InlineData("stretch", "0 40 70", "160 130 110", "160 130 110", "0 40 70")]
    [InlineData("flex-start", "0 40 70", "160 130 110", "160 130 110", "0 40 70")]
    [InlineData("flex-end", "110 150 180", "50 20 0", "50 20 0", "110 150 180")]
    [InlineData("flow-start", "0 40 70", "160 130 110", "160 130 110", "0 40 70")]
    [InlineData("flow-end", "110 150 180", "50 20 0", "50 20 0", "110 150 180")]
    [InlineData("start", "0 40 70", "50 20 0", "160 130 110", "110 150 180")]
    [InlineData("end", "110 150 180", "160 130 110", "50 20 0", "0 40 70")]
    [InlineData("left", "0 40 70", "50 20 0", "50 20 0", "0 40 70")]
    [InlineData("right", "110 150 180", "160 130 110", "160 130 110", "110 150 180")]
    [InlineData("center", "55 95 125", "105 75 55", "105 75 55", "55 95 125")]
    [InlineData("space-between", "0 95 180", "160 75 0", "160 75 0", "0 95 180")]
    [InlineData("space-around", "18 95 162", "142 75 18", "142 75 18", "18 95 162")]
    [InlineData("space-evenly", "28 95 153", "133 75 28", "133 75 28", "28 95 153")]
    public void Justify_Content_Aligns_The_Items(string justifyContent, params string[] lefts) =>
        AssertRows(lefts, [40, 30, 20], row => row.JustifyContent = justifyContent);

    /// <summary>
    /// CSS Box Alignment 3 §4.4 and §5.3: items wider than their row, 280px in 200px here, overflow it
    /// on the side their alignment leaves open, and on both when centred. <c>space-between</c> falls
    /// back to <c>flex-start</c>, and what is <c>safe</c>, as the other two distributed values are
    /// then, to <c>start</c>. They overflowed the end of the row alone, however they were aligned.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("normal", "0 120 210", "80 -10 -80", "80 -10 -80", "0 120 210")]
    [InlineData("flex-end", "-80 40 130", "160 70 0", "160 70 0", "-80 40 130")]
    [InlineData("start", "0 120 210", "160 70 0", "80 -10 -80", "-80 40 130")]
    [InlineData("end", "-80 40 130", "80 -10 -80", "160 70 0", "0 120 210")]
    [InlineData("left", "0 120 210", "160 70 0", "160 70 0", "0 120 210")]
    [InlineData("right", "-80 40 130", "80 -10 -80", "80 -10 -80", "-80 40 130")]
    [InlineData("center", "-40 80 170", "120 30 -40", "120 30 -40", "-40 80 170")]
    [InlineData("space-between", "0 120 210", "80 -10 -80", "80 -10 -80", "0 120 210")]
    [InlineData("space-around", "0 120 210", "160 70 0", "80 -10 -80", "-80 40 130")]
    [InlineData("space-evenly", "0 120 210", "160 70 0", "80 -10 -80", "-80 40 130")]
    [InlineData("safe center", "0 120 210", "160 70 0", "80 -10 -80", "-80 40 130")]
    [InlineData("safe flex-end", "0 120 210", "160 70 0", "80 -10 -80", "-80 40 130")]
    [InlineData("unsafe center", "-40 80 170", "120 30 -40", "120 30 -40", "-40 80 170")]
    public void Items_Wider_Than_Their_Row_Overflow_It(string justifyContent, params string[] lefts) =>
        AssertRows(lefts, [120, 90, 70], row => row.JustifyContent = justifyContent);

    /// <summary>A lone item has nothing to be spaced from: it is at flex-start or in the middle.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("space-between", "0", "160", "160", "0")]
    [InlineData("space-around", "80", "80", "80", "80")]
    [InlineData("space-evenly", "80", "80", "80", "80")]
    public void A_Lone_Item_Is_Not_Spaced(string justifyContent, params string[] lefts) =>
        AssertRows(lefts, [40], row => row.JustifyContent = justifyContent);

    /// <summary><c>order: -1</c> puts the 30px second item first, at the end the row starts from.</summary>
    [Fact(Timeout = 600000)]
    public void Order_Counts_From_The_Start_Of_The_Text() =>
        AssertRows(["0 30 70", "170 130 110", "170 130 110", "0 30 70"], [40, 30, 20],
            row => row.Boxes[1].Order = "-1");

    /// <summary>A 6px gap is between each two items, and not before the first, now at the far end.</summary>
    [Fact(Timeout = 600000)]
    public void Gaps_Are_Between_The_Items() =>
        AssertRows(["98 144 180", "62 26 0", "62 26 0", "98 144 180"], [40, 30, 20], row =>
        {
            row.ColumnGap = "6px";
            row.JustifyContent = "flex-end";
        });

    /// <summary>
    /// Margins keep their sides: 9px left and 3px right of the first item, and 5px left and -4px
    /// right of the second.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Margins_Keep_Their_Sides() =>
        AssertRows(["9 57 83", "157 122 97", "157 122 97", "9 57 83"], [40, 30, 20], row =>
        {
            (row.Boxes[0].MarginLeft, row.Boxes[0].MarginRight) = ("9px", "3px");
            (row.Boxes[1].MarginLeft, row.Boxes[1].MarginRight) = ("5px", "-4px");
        });

    /// <summary>
    /// A percentage margin, 10% left and 5% right of the first item, is that of the row's width. Block
    /// layout makes a block's left margin in right-to-left text what is left of its container, and did
    /// so to an item's percentage one.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Percentage_Margin_Stays_What_It_Is() =>
        AssertRows(["20 70 100", "150 100 80", "150 100 80", "20 70 100"], [40, 30, 20],
            row => (row.Boxes[0].MarginLeft, row.Boxes[0].MarginRight) = ("10%", "5%"));

    /// <summary>The second item grows to 140px, and the ones beside it keep to their ends.</summary>
    [Fact(Timeout = 600000)]
    public void An_Item_Grows_Between_The_Others() =>
        AssertRows(["0 40 180", "160 20 0", "160 20 0", "0 40 180"], [40, 30, 20],
            row => (row.Boxes[1].FlexGrow, row.Boxes[1].FlexShrink, row.Boxes[1].FlexBasis) = ("1", "1", "0px"));

    /// <summary><c>left: 5px</c> shifts the second item 5px to the right of its place, whichever that is.</summary>
    [Fact(Timeout = 600000)]
    public void A_Relative_Offset_Is_From_The_Items_Place() =>
        AssertRows(["0 45 70", "160 135 110", "160 135 110", "0 45 70"], [40, 30, 20],
            row => (row.Boxes[1].Position, row.Boxes[1].Left) = (CssConstants.Relative, "5px"));

    /// <summary>
    /// What is in an item moves with it, and a row in it runs by its own direction: the 30px and 20px
    /// items of a 90px one start at its right in right-to-left text.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "row", "0 90", "0 30")]
    [InlineData("ltr", "row-reverse", "110 70", "110 140")]
    [InlineData("rtl", "row", "110 70", "170 150")]
    [InlineData("rtl", "row-reverse", "0 90", "60 40")]
    public void A_Row_In_An_Item_Moves_With_It(string direction, string flexDirection, string outer, string inner)
    {
        var page = new LayoutTestPage("800px");
        var row = Row(page, direction, flexDirection, [90, 40]);
        var nested = row.Boxes[0];
        nested.Display = "flex";
        foreach (int width in (int[])[30, 20])
            Item(nested, width, direction);

        page.Layout();

        Assert.Equal(outer, Lefts(row));
        Assert.Equal(inner, Lefts(nested, row));
    }

    /// <summary>
    /// §4.1: an absolutely positioned child with no insets, 24px wide with margins of 6px and 2px, is
    /// where it would be as the only item. It was at the left of the row.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("normal", "6", "174", "174", "6")]
    [InlineData("center", "90", "90", "90", "90")]
    [InlineData("flex-end", "174", "6", "6", "174")]
    [InlineData("end", "174", "174", "6", "6")]
    public void A_Positioned_Child_Is_Where_A_Lone_Item_Would_Be(string justifyContent, params string[] lefts)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            for (int i = 0; i < Rows.Length; i++)
            {
                var page = new LayoutTestPage("800px");
                var row = Row(page, Rows[i].Direction, Rows[i].FlexDirection, [40, 30], box =>
                {
                    box.Display = display;
                    box.Position = CssConstants.Relative;
                    box.JustifyContent = justifyContent;
                });
                var child = LayoutTestPage.Box(row, box =>
                {
                    (box.Position, box.Width, box.Height) = (CssConstants.Absolute, "24px", "12px");
                    (box.MarginLeft, box.MarginRight) = ("6px", "2px");
                });

                page.Layout();

                Assert.Equal(lefts[i], Left(child, row));
                Assert.Equal(row.ClientTop, child.Location.Y, 1);
            }
        }
    }

    /// <summary>
    /// One that is larger than the row, 240px in 200px, is centred by <c>space-around</c> and
    /// <c>space-evenly</c>, which keep an item in the flow at the start.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("space-between", "0", "-40", "-40", "0")]
    [InlineData("space-around", "-20", "-20", "-20", "-20")]
    [InlineData("space-evenly", "-20", "-20", "-20", "-20")]
    public void A_Positioned_Child_Larger_Than_The_Row_Overflows_It(string justifyContent, params string[] lefts)
    {
        for (int i = 0; i < Rows.Length; i++)
        {
            var page = new LayoutTestPage("800px");
            var row = Row(page, Rows[i].Direction, Rows[i].FlexDirection, [], box =>
            {
                box.Position = CssConstants.Relative;
                box.JustifyContent = justifyContent;
            });
            var child = LayoutTestPage.Box(row, box =>
                (box.Position, box.Width, box.Height) = (CssConstants.Absolute, "240px", "12px"));

            page.Layout();

            Assert.Equal(lefts[i], Left(child, row));
        }
    }

    /// <summary>A second layout of the same boxes puts them where the first did.</summary>
    [Fact(Timeout = 600000)]
    public void Laying_A_Row_Out_Again_Changes_Nothing()
    {
        var page = new LayoutTestPage("800px");
        var row = Row(page, "rtl", "row", [40, 30, 20]);
        (row.Boxes[0].MarginLeft, row.Boxes[1].MarginLeft) = ("10%", CssConstants.Auto);

        page.Layout();
        string first = Lefts(row);
        page.Layout();

        Assert.Equal("160 110 0", first);
        Assert.Equal(first, Lefts(row));
    }

    /// <summary>
    /// §8.5: an <c>inline-flex</c> container stands on its line by the item at the start of its text,
    /// which is its last under <c>row-reverse</c>. Beside a 12px box on the baseline, a container whose
    /// first item is 2px tall and last 12px tall has that last item's bottom on the baseline, too. It
    /// stood on the first one's.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "row", 0)]
    [InlineData("ltr", "row-reverse", 1)]
    [InlineData("rtl", "row", 0)]
    [InlineData("rtl", "row-reverse", 1)]
    public void An_Inline_Container_Stands_On_The_Item_At_The_Start_Of_Its_Text(
        string direction, string flexDirection, int baselineItem)
    {
        var page = new LayoutTestPage("800px");
        var beside = LayoutTestPage.Box(page.Block, box =>
            (box.Display, box.Width, box.Height) = (CssConstants.InlineBlock, "10px", "12px"));
        var row = Row(page, direction, flexDirection, [20, 20], box =>
            (box.Display, box.AlignItems) = ("inline-flex", "flex-start"));
        (row.Boxes[0].Height, row.Boxes[1].Height) = ("2px", "12px");

        page.Layout();

        Assert.Equal(beside.ActualBottom, row.Boxes[baselineItem].ActualBottom, 1);
    }

    /// <summary>
    /// Lays out a row of items of the given widths in each of <see cref="Rows"/>, by <c>flex</c> and by
    /// <c>inline-flex</c>, and compares where the items are with <paramref name="lefts"/>.
    /// </summary>
    private static void AssertRows(string[] lefts, int[] widths, Action<CssBox> style)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            var found = new List<string>();

            foreach (var (direction, flexDirection) in Rows)
            {
                var page = new LayoutTestPage("800px");
                var row = Row(page, direction, flexDirection, widths);
                row.Display = display;
                style(row);

                page.Layout();
                found.Add(Lefts(row));
            }

            Assert.Equal(lefts, found);
        }
    }

    /// <summary>A row holding items of the given widths, 10px tall, that neither grow nor shrink.</summary>
    private static CssBox Row(
        LayoutTestPage page, string direction, string flexDirection, int[] widths, Action<CssBox>? style = null)
    {
        var row = LayoutTestPage.Box(page.Block, box =>
        {
            (box.Display, box.Direction, box.FlexDirection) = ("flex", direction, flexDirection);
            (box.Width, box.PaddingLeft, box.PaddingRight) = ("200px", "11px", "7px");
            style?.Invoke(box);
        });

        foreach (int width in widths)
            Item(row, width, direction);

        return row;
    }

    private static void Item(CssBox parent, int width, string direction) =>
        LayoutTestPage.Box(parent, box =>
            (box.Width, box.Height, box.FlexShrink, box.Direction) = (width + "px", "10px", "0", direction));

    /// <summary>How far each child of <paramref name="parent"/> is from the left of the row's content box.</summary>
    private static string Lefts(CssBox parent, CssBox? row = null) =>
        string.Join(" ", parent.Boxes.Select(item => Left(item, row ?? parent)));

    private static string Left(CssBox item, CssBox row) =>
        ((int)Math.Round(item.Location.X - row.ClientLeft, MidpointRounding.AwayFromZero)).ToString();
}
