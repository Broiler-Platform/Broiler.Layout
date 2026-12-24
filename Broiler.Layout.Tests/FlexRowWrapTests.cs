using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §9.3 and §5.2: a wrapping row breaks its items into lines, each laid out from the start
/// of the row's text, and stacks the lines from the top, or from the bottom under
/// <c>wrap-reverse</c>.
/// </summary>
/// <remarks>
/// All numbers are measured in Chromium 159, in a container 200px wide between 11px and 7px of padding:
/// how far an item is from the left and the top of its content box.
/// </remarks>
public sealed class FlexRowWrapTests
{
    /// <summary>
    /// Three 60px items 10px apart fill a line, and a 40px one goes on a second, at the start of the
    /// text as the first is.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "row", "0 70 140 0")]
    [InlineData("ltr", "row-reverse", "140 70 0 160")]
    [InlineData("rtl", "row", "140 70 0 160")]
    [InlineData("rtl", "row-reverse", "0 70 140 0")]
    public void Every_Line_Starts_At_The_Start_Of_The_Text(string direction, string flexDirection, string lefts)
    {
        foreach (string wrap in (string[])["wrap", "wrap-reverse"])
        {
            var (page, row) = Row(direction, flexDirection, wrap);

            page.Layout();

            Assert.Equal(lefts, Lefts(row));
        }
    }

    /// <summary>
    /// A line holds as many items as fit with the gaps between all of them: of ten 30px items 20px
    /// apart, six in 300px. It held nine, as only one gap was counted, and they ran out of the row.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "0 50 100 150 200 250 0 50 100 150")]
    [InlineData("rtl", "270 220 170 120 70 20 270 220 170 120")]
    public void Every_Gap_Counts_When_A_Line_Is_Broken(string direction, string lefts)
    {
        var page = new LayoutTestPage("800px");
        var row = LayoutTestPage.Box(page.Block, box =>
        {
            (box.Display, box.Direction, box.FlexWrap) = ("flex", direction, "wrap");
            (box.Width, box.ColumnGap) = ("300px", "20px");
        });
        for (int i = 0; i < 10; i++)
            Item(row, 30, 10);

        page.Layout();

        Assert.Equal(lefts, Lefts(row));
        Assert.Equal(20, row.Size.Height, 1);
    }

    /// <summary>
    /// <c>wrap-reverse</c> stacks the lines from the bottom up, and turns <c>flex-start</c> and
    /// <c>flex-end</c> round with them, but not <c>start</c> and <c>end</c>. The first line is 20px
    /// tall, for the second of its items, the others being 10px, and the second line 10px. The lines
    /// were stacked from the top.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("wrap", "flex-start", "0 0 0 24")]
    [InlineData("wrap", "flex-end", "10 0 10 24")]
    [InlineData("wrap", "center", "5 0 5 24")]
    [InlineData("wrap", "last baseline", "10 0 10 24")]
    [InlineData("wrap-reverse", "normal", "24 14 24 0")]
    [InlineData("wrap-reverse", "flex-start", "24 14 24 0")]
    [InlineData("wrap-reverse", "flex-end", "14 14 14 0")]
    [InlineData("wrap-reverse", "start", "14 14 14 0")]
    [InlineData("wrap-reverse", "end", "24 14 24 0")]
    [InlineData("wrap-reverse", "center", "19 14 19 0")]
    [InlineData("wrap-reverse", "baseline", "24 14 24 0")]
    public void Wrap_Reverse_Stacks_The_Lines_From_The_Bottom(string wrap, string alignItems, string tops)
    {
        foreach (string direction in (string[])["ltr", "rtl"])
        {
            var (page, row) = Row(direction, "row", wrap);
            row.AlignItems = alignItems;

            page.Layout();

            Assert.Equal(tops, Tops(row));
            Assert.Equal(34, row.Size.Height, 1);
        }
    }

    /// <summary>
    /// <c>align-content</c> places the lines in a row 94px tall, 60px taller than they are, and lets
    /// them overflow one 20px tall as <c>justify-content</c> lets items overflow a line.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("wrap", "flex-end", "60 60 60 84", "-14 -14 -14 10")]
    [InlineData("wrap", "center", "30 30 30 54", "-7 -7 -7 17")]
    [InlineData("wrap", "space-between", "0 0 0 84", "0 0 0 24")]
    [InlineData("wrap", "space-around", "15 15 15 69", "0 0 0 24")]
    [InlineData("wrap-reverse", "flex-start", "84 74 84 60", "10 0 10 -14")]
    [InlineData("wrap-reverse", "flex-end", "24 14 24 0", "24 14 24 0")]
    [InlineData("wrap-reverse", "start", "24 14 24 0", "24 14 24 0")]
    [InlineData("wrap-reverse", "center", "54 44 54 30", "17 7 17 -7")]
    [InlineData("wrap-reverse", "space-between", "84 74 84 0", "10 0 10 -14")]
    [InlineData("wrap-reverse", "space-evenly", "64 54 64 20", "24 14 24 0")]
    [InlineData("wrap-reverse", "stretch", "84 74 84 30", "10 0 10 -14")]
    [InlineData("wrap-reverse", "baseline", "84 74 84 60", "10 0 10 -14")]
    public void Align_Content_Places_The_Lines(string wrap, string alignContent, string tall, string low)
    {
        foreach (var (height, tops) in ((string, string)[])[("94px", tall), ("20px", low)])
        {
            var (page, row) = Row("rtl", "row", wrap);
            (row.AlignContent, row.AlignItems, row.Height) = (alignContent, "flex-start", height);

            page.Layout();

            Assert.Equal(tops, Tops(row));
        }
    }

    /// <summary>
    /// The height of a row that wraps is not that of its lines, and gives the items none before those are known: a 16px
    /// image is stretched to 40px, but is no wider for it, and there is room for it beside one of 30px in 50px. It was
    /// taken to be 40px wide, and went on a second line. On a row that does not wrap, it is.
    /// </summary>
    [Theory]
    [InlineData("wrap", "0,0,30,40 30,0,16,40")]
    [InlineData("wrap-reverse", "0,0,30,40 30,0,16,40")]
    [InlineData("nowrap", "0,0,30,40 30,0,40,40")]
    public void An_Image_Is_Not_Widened_By_The_Height_Of_A_Row_That_Wraps(string wrap, string expected)
    {
        var page = new LayoutTestPage("200px");
        var row = MarkupBoxes.Add(page.Block, $"<div style='display:flex;flex-wrap:{wrap};width:{(wrap == "nowrap" ? 80 : 50)}px;height:40px'>"
            + "<img src='30x40' style='display:block'></img><img src='16x16' style='display:block'></img></div>");

        page.Layout();

        Assert.Equal(expected, LayoutTestPage.Boxes([.. row.Boxes]));
    }

    /// <summary>
    /// A <c>row-gap</c> in percent is one of the row's height, where that is definite: 10px of 100px. A length for the
    /// height gave it none.
    /// </summary>
    [Theory]
    [InlineData("", "height:100px", "0 30")]
    [InlineData("", "height:100px;padding-top:20px;box-sizing:border-box", "0 28")]
    [InlineData("", "min-height:100px", "0 20")]
    [InlineData("", "", "0 20")]
    [InlineData("display:flex;flex-direction:column;height:100px", "flex-grow:1", "0 30")]
    [InlineData("display:flex;flex-direction:column;min-height:100px", "flex-grow:1", "0 20")]
    public void A_Gap_In_Percent_Is_One_Of_The_Height(string container, string height, string tops)
    {
        var page = new LayoutTestPage("200px");
        var row = LayoutTestPage.Styled(LayoutTestPage.Styled(page.Block, container),
            "display:flex;flex-wrap:wrap;width:20px;row-gap:10%;align-content:flex-start;" + height);
        Item(row, 20, 20);
        Item(row, 20, 20);

        page.Layout();

        Assert.Equal(tops, Tops(row));
    }

    /// <summary>
    /// An item with an <c>aspect-ratio</c> that is stretched across a line gets its width from the height of that where it
    /// is known, as that of a row that does not wrap is: 60px. In one that wraps, a line is as tall as its items make it,
    /// and the item as wide as what is in it. It was 60px by 60px there, too, and the next line 60px down.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("nowrap", "0,0,60,60", null)]
    [InlineData("wrap", "0,0,30,60", null)]
    [InlineData("wrap", "0,0,30,40", "0,40,190,10")]
    public void An_Item_With_A_Ratio_Goes_By_The_Height_Of_Its_Line(string wrap, string item, string? next)
    {
        var page = new LayoutTestPage("800px");
        var row = LayoutTestPage.Styled(page.Block, $"display:flex;flex-wrap:{wrap};width:200px;height:60px");
        LayoutTestPage.Styled(LayoutTestPage.Styled(row, "aspect-ratio:1"), "width:30px;height:20px");
        if (next is not null)
            Item(row, 190, 10);

        page.Layout();

        Assert.Equal(next is null ? item : $"{item} {next}", LayoutTestPage.Boxes([.. row.Boxes]));
    }

    /// <summary>Items 60, 60, 60 and 40px wide and 10, 20, 10 and 10px tall, 10px apart and the lines 4px.</summary>
    private static (LayoutTestPage Page, CssBox Row) Row(string direction, string flexDirection, string wrap)
    {
        var page = new LayoutTestPage("800px");
        var row = LayoutTestPage.Box(page.Block, box =>
        {
            (box.Display, box.Direction, box.FlexDirection, box.FlexWrap) = ("flex", direction, flexDirection, wrap);
            (box.Width, box.PaddingLeft, box.PaddingRight) = ("200px", "11px", "7px");
            (box.ColumnGap, box.RowGap) = ("10px", "4px");
        });
        foreach (var (width, height) in ((int, int)[])[(60, 10), (60, 20), (60, 10), (40, 10)])
            Item(row, width, height);

        return (page, row);
    }

    private static void Item(CssBox row, int width, int height) =>
        LayoutTestPage.Box(row, box =>
            (box.Width, box.Height, box.FlexShrink) = (width + "px", height + "px", "0"));

    private static string Lefts(CssBox row) => Offsets(row, item => item.Location.X - row.ClientLeft);

    private static string Tops(CssBox row) => Offsets(row, item => item.Location.Y - row.ClientTop);

    private static string Offsets(CssBox row, Func<CssBox, double> offset) =>
        string.Join(" ", row.Boxes.Select(item => (int)Math.Round(offset(item), MidpointRounding.AwayFromZero)));
}
