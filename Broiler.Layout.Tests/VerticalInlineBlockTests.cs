using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box with vertical text that is laid out on a line, as an inline-block and the item of a grid are, has its padding and
/// borders where they are on the page, its own lines have the room that there is down the page, and it takes as much of
/// the line it stands on as it is wide there.
/// </summary>
/// <remarks>
/// <para>
/// It is laid out on its side and turned afterwards, and its sizes were turned for that, but not its padding and borders:
/// what is above and below the text was at its sides, and the other way round. And its lines had no more room than the line
/// that it stands on had left. With padding of 1px at the top, 2px at the
/// right, 4px at the bottom and 8px at the left, and a line of 144px by 16px, an inline-block was 21px by 154px, where
/// browsers make it 26px by 149px.
/// </para>
/// <para>
/// The boxes here have that padding and borders of 3px, so 16px across and 11px down. All sizes and places are Chromium
/// 159's.
/// </para>
/// </remarks>
public sealed class VerticalInlineBlockTests
{
    private const string Text = "some words of text";
    private const string Edges = "padding:1px 2px 4px 8px;border:3px solid;";
    private const string InlineBlock = "display:inline-block;";

    /// <summary>
    /// The box, and a block that holds its text, whose place is given from the top left of the box: 11px in and 4px down,
    /// where nothing makes it wider or higher than the box.
    /// </summary>
    [Theory]
    [InlineData(InlineBlock, "32x155", "11,4 16x144")]
    [InlineData(InlineBlock + "height:100px", "48x111", "11,4 32x100")]
    [InlineData(InlineBlock + "width:64px;height:50px", "80x61", "11,4 64x50")]
    [InlineData(InlineBlock + "min-height:200px", "32x211", "11,4 16x200")]
    [InlineData(InlineBlock + "min-height:200px;box-sizing:border-box", "32x200", "11,4 16x189")]
    [InlineData(InlineBlock + "min-width:200px;max-height:60px;box-sizing:border-box", "200x60", null)]
    [InlineData("display:inline-flex", "32x155", "11,4 16x144")]
    [InlineData("display:inline-grid;width:60px", "76x155", "11,4 60x144")]
    public void A_Vertical_Box_On_A_Line_Has_Its_Padding_Where_It_Is_On_The_Page(string style, string size, string? content) =>
        AssertBox(size, content, "height:400px", style);

    /// <summary>
    /// So has the item of a grid, which is measured on a line. Under <c>border-box</c>, neither is less wide than its
    /// padding and borders across, or less high than those down.
    /// </summary>
    [Theory]
    [InlineData("", "32x155", "11,4 16x144")]
    [InlineData("min-height:200px;max-width:20px", "32x211", "11,4 16x200")]
    [InlineData("width:5px;height:5px;box-sizing:border-box", "16x11", null)]
    public void So_Has_The_Item_Of_A_Grid(string style, string size, string? content) =>
        AssertBox(size, content, "height:400px;display:grid;align-items:start;justify-items:start", style);

    /// <summary>
    /// Its lines, here 144px long, or 904px with six times the text, have as much room as the block it is in is high, or the
    /// view, 768px, where that has no height. They had 40px beside a box 460px wide, and 500px otherwise. A line that does not
    /// wrap takes what it needs, up to the box's own limits. The box ended with the room, and the line ran out of it.
    /// </summary>
    [Theory]
    [InlineData("height:400px", "width:460px", "", 1, "16x144")]
    [InlineData("height:400px", "width:460px", "max-height:100px", 1, "32x100")]
    [InlineData("height:400px", "width:460px", "padding:10px 0;margin:5px 0", 1, "16x164")]
    [InlineData("height:400px", "width:20px", "", 6, "48x400")]
    [InlineData("height:400px", "width:20px", "padding:10px 0;margin:5px 0", 6, "48x390")]
    [InlineData("height:400px", "width:20px", "max-height:350px", 6, "48x350")]
    [InlineData("height:auto", "width:20px", "", 6, "32x768")]
    [InlineData("max-height:250px", "width:20px", "", 6, "64x250")]
    [InlineData("height:400px;display:grid;grid-template-columns:460px 40px;align-items:start", "width:460px", "", 1, "40x144")]
    [InlineData("height:100px", "width:20px", "white-space:nowrap", 1, "16x144")]
    [InlineData("height:100px", "width:20px", "white-space:pre;max-height:60px", 1, "16x60")]
    [InlineData("height:auto", "width:20px", "white-space:nowrap", 6, "16x904")]
    public void Its_Lines_Have_The_Room_Down_The_Page(string around, string before, string style, int times, string size)
    {
        var page = new LayoutTestPage("500px");
        string text = string.Join(" ", Enumerable.Repeat(Text, times));
        var box = MarkupBoxes.Add(page.Block, $"<div style='{around}'><div style='{InlineBlock}height:10px;{before}'></div>"
            + $"<div style='writing-mode:vertical-rl;{InlineBlock}{style}'>{text}</div></div>").Boxes[1];
        page.Layout();

        Assert.Equal(size, SizeOf(box));
    }

    /// <summary>
    /// It goes on to the next line where that it stands on has no room for its width, here 16px beside what is before it in
    /// a block of 500px. It did where there was none for its height, which is its width until it is turned.
    /// </summary>
    [Theory]
    [InlineData("width:460px", "", 460)]
    [InlineData("width:460px", "height:300px", 460)]
    [InlineData("width:460px", "margin:0 12px", 472)]
    [InlineData("width:490px", "", 0)]
    [InlineData("width:460px", "min-width:50px", 0)]
    [InlineData("width:460px", "margin:0 12px 0 13px", 13)]
    [InlineData("writing-mode:vertical-rl;height:400px;width:484px", "height:400px", 484)]
    public void It_Is_On_The_Line_That_Has_Room_For_Its_Width(string before, string style, double left)
    {
        var page = new LayoutTestPage("500px");
        var line = MarkupBoxes.Add(page.Block, $"<div><div style='{InlineBlock}height:10px;{before}'></div>"
            + $"<div style='writing-mode:vertical-rl;{InlineBlock}{style}'>{Text}</div></div>");
        page.Layout();

        Assert.Equal(Rounded(left), Rounded(line.Boxes[1].Location.X - line.Location.X));
    }

    /// <summary>What comes after it on the line starts where it ends, and boxes in it have their own padding.</summary>
    [Fact]
    public void What_Is_Beside_It_And_In_It_Starts_Where_The_Padding_Ends()
    {
        var page = new LayoutTestPage("500px");
        const string vertical = "writing-mode:vertical-rl;";
        var line = Styled(page.Block, "");
        Styled(line, vertical + InlineBlock + Edges + "width:30px;height:40px");
        var beside = Styled(line, InlineBlock + "width:10px;height:10px");
        var outer = MarkupBoxes.Add(page.Block, $"<div style='height:300px'><div style='{vertical}{InlineBlock}{Edges}'>"
            + $"<div style='{vertical}{Edges}'>{Text}</div><div style='{vertical}{InlineBlock}{Edges}'>ab</div></div></div>").Boxes[0];
        page.Layout();

        Assert.Equal("46,41 10x10", PlaceIn(line, beside));
        Assert.Equal("80x166", SizeOf(outer));
        Assert.Equal("43,4 32x155", PlaceIn(outer, outer.Boxes[0]));
        Assert.Equal("11,4 32x27", PlaceIn(outer, MarkupBoxes.WordsIn(outer).Last().OwnerBox.ParentBox!));
    }

    /// <summary>
    /// A positioned box in it goes by its padding box as that is on the page, 70px by 125px, inside its borders. That was
    /// 65px by 130px.
    /// </summary>
    [Theory]
    [InlineData("right:0;bottom:0;width:10px;height:5px", "63,123 10x5")]
    [InlineData("left:5px;top:7px;width:50%;height:50%", "8,10 35x62.5")]
    [InlineData("left:0;right:0;top:3px;height:4px", "3,6 70x4")]
    public void A_Positioned_Box_Goes_By_Its_Padding_Box(string style, string expected)
    {
        var page = new LayoutTestPage("500px");
        var box = Styled(Styled(page.Block, "height:400px"),
            $"writing-mode:vertical-rl;{InlineBlock}{Edges}position:relative;width:60px;height:120px");
        Words(box, "ab");
        var positioned = Styled(box, "position:absolute;" + style);
        page.Layout();

        Assert.Equal(expected, PlaceIn(box, positioned));
    }

    private static void AssertBox(string size, string? content, string container, string style)
    {
        foreach (string mode in (string[])["vertical-rl", "vertical-lr"])
        {
            string vertical = $"writing-mode:{mode};";
            var page = new LayoutTestPage("500px");
            var box = MarkupBoxes.Add(page.Block, $"<div style='{container}'><div style='{vertical}{Edges}{style}'>"
                + $"<div style='{vertical}'>{Text}</div></div></div>").Boxes[0];
            page.Layout();

            Assert.Equal($"{mode}: {size}", $"{mode}: {SizeOf(box)}");

            if (content is not null)
                Assert.Equal($"{mode}: {content}", $"{mode}: {PlaceIn(box, box.Boxes[0])}");
        }
    }

    private static string PlaceIn(CssBox around, CssBox box) =>
        $"{Rounded(box.Location.X - around.Location.X)},{Rounded(box.Location.Y - around.Location.Y)} {SizeOf(box)}";

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";
}
