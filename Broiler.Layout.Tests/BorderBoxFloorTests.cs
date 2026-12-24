using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Sizing 3 §3.3: under <c>box-sizing: border-box</c> the content box has what the border and padding
/// leave of a size, but never less than nothing. So a box is as large as its border and padding at the least,
/// whatever size it is given.
/// </summary>
/// <remarks>
/// <para>
/// It was as small as it was told to be. The usual arrow, 10px borders around <c>width: 0; height: 0</c>, was
/// 0px by 0px on a page with <c>* { box-sizing: border-box }</c>, or 20px by 0px where it was laid out as an
/// inline-block is, and not drawn.
/// </para>
/// <para>
/// All sizes and places are measured in Chromium 159.
/// </para>
/// </remarks>
public sealed class BorderBoxFloorTests
{
    private const string BorderBox = "box-sizing:border-box;";

    private static readonly string Border = OnEachSide("border-{0}-width:10px;border-{0}-style:solid;");
    private static readonly string Padding = OnEachSide("padding-{0}:10px;");

    /// <summary>The style of a container, and what makes the box in it be laid out one way or another.</summary>
    public static TheoryData<string, string> Places => new()
    {
        { "", "" },
        { "", "float:left" },
        { "", "position:absolute" },
        { "", "position:fixed" },
        { "", "display:inline-block" },
        { "", "display:flex" },
        { "", "display:grid" },
        { "float:left", "" },
        { "display:flex", "" },
        { "display:inline-flex", "" },
        { "display:flex;flex-direction:column", "" },
        { "display:flex;flex-direction:column;align-items:flex-start", "" },
        { "display:grid", "" },
        { "display:grid;grid-template-columns:100px 100px", "" },
    };

    /// <summary>With 10px of border or padding on each side, a box that is given less is 20px by 20px.</summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void A_Box_Is_As_Large_As_Its_Borders_At_The_Least(string container, string box)
    {
        foreach (string edges in (string[])[Border, Padding])
        {
            AssertSize("20x20", container, box, edges, "width:0;height:0");
            AssertSize("20x20", container, box, edges, "width:5px;height:5px");
            AssertSize("20x20", container, box, edges, "width:calc(5px - 10px);height:calc(5px - 10px)");
            AssertSize("20x20", container, box, edges, "width:100px;height:100px;max-width:5px;max-height:5px");
            AssertSize("20x20", container, box, edges, "width:0;height:0;min-width:5px;min-height:5px");
        }
    }

    /// <summary>
    /// Each axis has its own border and padding, here 66px across and 44px down, and a size that holds them is
    /// used as it is.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void Each_Axis_Has_Its_Own_Borders(string container, string box)
    {
        const string edges = "border-top-width:1px;border-top-style:solid;border-right-width:2px;border-right-style:solid;"
            + "border-bottom-width:3px;border-bottom-style:solid;border-left-width:4px;border-left-style:solid;"
            + "padding-top:10px;padding-right:20px;padding-bottom:30px;padding-left:40px;";

        AssertSize("66x44", container, box, edges, "width:0;height:0");
        AssertSize("70x44", container, box, edges, "width:70px;height:5px");
        AssertSize("66x50", container, box, edges, "width:5px;height:50px");
        AssertSize("70x50", container, box, edges, "width:70px;height:50px");
    }

    /// <summary>A percentage is floored once it has come to a length, here to 8px by 2px.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "")]
    [InlineData("", "float:left")]
    [InlineData("", "position:absolute")]
    [InlineData("", "display:inline-block")]
    [InlineData("display:flex", "")]
    [InlineData("display:flex;flex-direction:column", "")]
    public void A_Percentage_Is_Floored_Too(string container, string box) =>
        AssertSize("20x20", "position:relative;height:200px;" + container, box, Border, "width:1%;height:1%");

    /// <summary>
    /// The next box starts where the borders of this one end. It was on top of them, or beside them at no
    /// height.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "", "0,20")]
    [InlineData("", "float:left", "20,0")]
    [InlineData("", "display:inline-block", "20,0")]
    [InlineData("display:flex", "", "20,0")]
    [InlineData("display:flex;flex-direction:column", "", "0,20")]
    [InlineData("display:grid", "", "0,20")]
    public void The_Next_Box_Starts_Where_The_Borders_End(string container, string box, string next)
    {
        string arrow = BorderBox + Border + "width:0;height:0;" + box;
        var page = new LayoutTestPage("800px");
        var parent = Styled(page.Block, container);
        Styled(parent, arrow);
        var second = Styled(parent, arrow);
        page.Layout();

        Assert.Equal(next + " 20x20", PlaceOf(second));
    }

    /// <summary>What is in such a box starts inside its borders and runs out of it, and does not widen it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "")]
    [InlineData("", "float:left")]
    [InlineData("", "position:absolute")]
    [InlineData("", "display:inline-block")]
    [InlineData("display:flex", "")]
    [InlineData("display:flex;flex-direction:column", "")]
    [InlineData("display:grid", "")]
    public void Content_Runs_Out_Of_A_Box_With_No_Room_For_It(string container, string box)
    {
        var page = new LayoutTestPage("800px");
        var small = Styled(Styled(page.Block, container), BorderBox + Border + "width:5px;height:5px;" + box);
        var content = Styled(small, "width:30px;height:30px");
        page.Layout();

        Assert.Equal("0,0 20x20", PlaceOf(small));
        Assert.Equal("10,10 30x30", PlaceOf(content));
    }

    /// <summary>
    /// A positioned box is placed by the size it has with its borders, from the right and from the bottom, and
    /// between <c>auto</c> margins. 0px by 0px, it was 20px too far right and down, and 10px off the centre.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position:absolute;right:0;bottom:0", "80,80")]
    [InlineData("position:fixed;right:0;bottom:0", "1004,748")]
    [InlineData("position:absolute;top:0;right:0;bottom:0;left:0;"
        + "margin-top:auto;margin-right:auto;margin-bottom:auto;margin-left:auto", "40,40")]
    public void A_Positioned_Box_Is_Placed_With_Its_Borders(string box, string place)
    {
        var page = new LayoutTestPage("800px");
        var arrow = Styled(
            Styled(page.Block, "position:relative;width:100px;height:100px"), BorderBox + Border + "width:0;height:0;" + box);
        page.Layout();

        Assert.Equal(place + " 20x20", PlaceOf(arrow));
    }

    /// <summary>And its padding box, 20px by 20px, is what the boxes positioned in it are placed and sized by.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("right:0;bottom:0;width:4px;height:4px", "16,16 4x4")]
    [InlineData("top:0;left:0;width:50%;height:50%", "0,0 10x10")]
    [InlineData("top:2px;right:2px;bottom:2px;left:2px", "2,2 16x16")]
    public void A_Box_Contains_Positioned_Ones_In_Its_Padding(string positioned, string place)
    {
        foreach (string position in (string[])["relative", "absolute"])
        {
            var page = new LayoutTestPage("800px");
            var small = Styled(page.Block, $"{BorderBox}{Padding}width:5px;height:5px;position:{position}");
            var box = Styled(small, "position:absolute;" + positioned);
            page.Layout();

            Assert.Equal(place, PlaceOf(box));
        }
    }

    /// <summary>
    /// A size that an aspect ratio gives from the other is floored like one that is declared: 40px across give
    /// 10px down with a ratio of 4, and 40px down 10px across with one of 1/4.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:40px;aspect-ratio:4", "", "40x20")]
    [InlineData("width:40px;aspect-ratio:4", "float:left", "40x20")]
    [InlineData("width:40px;aspect-ratio:4", "display:inline-block", "40x20")]
    [InlineData("height:40px;aspect-ratio:1/4", "", "20x40")]
    [InlineData("height:40px;aspect-ratio:1/4", "float:left", "20x40")]
    [InlineData("height:40px;aspect-ratio:1/4", "position:absolute", "20x40")]
    public void A_Size_From_A_Ratio_Is_Floored_Too(string size, string box, string expected) =>
        AssertSize(expected, "", box, Padding, size);

    /// <summary>
    /// A box as wide as its content has room for the borders of a box in it. It was as wide as that one was told to be.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("float:left", "width:0", 20)]
    [InlineData("float:left", "width:100px;max-width:5px", 20)]
    [InlineData("display:inline-block", "width:5px", 20)]
    [InlineData("position:absolute", "width:5px", 20)]
    [InlineData("display:inline-flex", "width:5px", 40)]
    public void A_Box_As_Wide_As_Its_Content_Has_Room_For_The_Borders(string container, string size, double width)
    {
        var page = new LayoutTestPage("800px");
        var outer = Styled(page.Block, container);
        Styled(outer, BorderBox + Border + size);
        Styled(outer, BorderBox + Border + size);
        page.Layout();

        Assert.Equal(width, outer.Size.Width, 1);
    }

    /// <summary>
    /// The flex base size of an item is that of its border and padding at the least, so it grows from there: of
    /// two <c>flex: 1</c> items in 300px, one with 50px of padding on each side is 200px long, and the other
    /// 100px. A row grew both from nothing, to 150px each.
    /// </summary>
    /// <remarks>
    /// A row and a column alike, and not as CSS Flexbox §9.2 step 3 has it, which floors only the hypothetical
    /// size. Firefox 162 and WebKitGTK 2.52 have the same sizes as Chromium.
    /// </remarks>
    [Theory(Timeout = 600000)]
    [InlineData("flex-grow:1;flex-basis:0px", 50, "flex-grow:1;flex-basis:0px", 0, "200 100")]
    [InlineData("flex-grow:1;width:0;height:0", 50, "flex-grow:1;width:0;height:0", 0, "200 100")]
    [InlineData("flex-grow:1;flex-basis:20px", 50, "flex-grow:1;flex-basis:20px", 0, "190 110")]
    [InlineData("flex-grow:1;flex-basis:20px;max-width:20px;max-height:20px", 50, "flex-grow:1;flex-basis:20px", 0, "100 200")]
    [InlineData("flex-grow:1;flex-basis:0px;overflow:hidden", 50, "flex-grow:1;flex-basis:0px", 0, "200 100")]
    [InlineData("flex-grow:1;flex-basis:0px", 30, "flex-grow:2;flex-basis:0px", 30, "120 180")]
    [InlineData("flex-basis:10px", 50, "flex-basis:400px;min-width:0;min-height:0", 0, "100 200")]
    public void A_Flex_Item_Grows_From_Its_Borders(
        string first, int firstEdges, string second, int secondEdges, string expected)
    {
        foreach (bool isRow in (bool[])[true, false])
        {
            string Sides(int width) => isRow
                ? $"padding-left:{width}px;padding-right:{width}px;"
                : $"padding-top:{width}px;padding-bottom:{width}px;";

            var page = new LayoutTestPage("800px");
            var container = Styled(page.Block, isRow
                ? "display:flex;width:300px"
                : "display:flex;flex-direction:column;height:300px");
            Styled(container, BorderBox + Sides(firstEdges) + first);
            Styled(container, BorderBox + Sides(secondEdges) + second);
            page.Layout();

            Assert.Equal(expected, string.Join(" ", container.Boxes.Select(item =>
                Rounded(isRow ? item.Size.Width : item.ActualBottom - item.Location.Y))));
        }
    }

    /// <summary>
    /// So does one that an aspect ratio gives its base size: 50px down come to 12.5px across, and 20px of
    /// padding on each side are more.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Flex_Item_With_A_Ratio_Grows_From_Its_Borders()
    {
        var page = new LayoutTestPage("800px");
        var row = Styled(page.Block, "display:flex;width:300px");
        var ratio = Styled(row, BorderBox + "height:50px;aspect-ratio:1/4;flex-grow:1;padding-left:20px;padding-right:20px");
        Styled(row, "flex-grow:1;flex-basis:0px");
        page.Layout();

        Assert.Equal(170, ratio.Size.Width, 1);
    }

    /// <summary>
    /// An image in a grid takes its height from its declaration, and that is floored as well.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void An_Image_In_A_Grid_Is_As_Tall_As_Its_Padding()
    {
        var page = new LayoutTestPage("800px");
        var image = MarkupBoxes.Add(Styled(page.Block, "display:grid"),
            $"<img src='40x20' style='display:block;{BorderBox}{Padding}width:5px;height:5px'></img>");
        page.Layout();

        Assert.Equal("20x20", SizeOf(image));
    }

    /// <summary>
    /// In a table 200px wide with <c>table-layout: fixed</c>, the column of a cell with <c>width: 5px</c> and
    /// 10px of padding is 20px wide, and the other has the rest. They were 5px and 195px wide.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Column_Of_A_Fixed_Table_Is_As_Wide_As_The_Padding_Of_Its_Cell()
    {
        var page = new LayoutTestPage("800px");
        var row = Styled(Styled(page.Block, "display:table;table-layout:fixed;width:200px"), "display:table-row");
        var cell = Styled(row, $"display:table-cell;{BorderBox}{Padding}width:5px;height:5px");
        var other = Styled(row, "display:table-cell");
        page.Layout();

        Assert.Equal("0,0 20x20", PlaceOf(cell));
        Assert.Equal("20,0 180x20", PlaceOf(other));
    }

    /// <summary>A table with nothing in it is an arrow like any other box. It was 20px by 0px.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("")]
    [InlineData("display:flex")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start")]
    public void A_Table_Without_Cells_Is_As_Large_As_Its_Borders(string container) =>
        AssertSize("20x20", container, "display:table", Border, "width:0;height:0");

    /// <summary>
    /// Control, which passes before and after: a table that is given less width than its cells need is as wide
    /// as they need, not as its borders. Where they collapse, it has half of them, and the cells the other
    /// half. The second layout finds them halved, and the first does not.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "width:0")]
    [InlineData("", "width:5px")]
    [InlineData("display:flex", "width:0")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "width:0")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "width:5px")]
    [InlineData("display:grid;justify-items:start;align-items:start", "width:0")]
    [InlineData("display:grid;justify-items:start;align-items:start", "width:5px")]
    public void Control_A_Table_Is_As_Wide_As_Its_Cells_Need(string container, string width)
    {
        foreach (string borders in (string[])["border-collapse:separate", "border-collapse:collapse"])
        {
            var page = new LayoutTestPage("800px");
            var table = Styled(Styled(page.Block, container), $"display:table;{BorderBox}{Border}{borders};{width}");
            var cell = Styled(Styled(table, "display:table-row"), "display:table-cell");
            Styled(cell, "width:48px;height:20px");

            for (int pass = 0; pass < 2; pass++)
            {
                page.Layout();
                Assert.Equal($"{borders}: 68x40", $"{borders}: {SizeOf(table)}");
            }
        }
    }

    /// <summary>
    /// A box with vertical text is laid out on its side, and each of its sizes has the padding of its own axis
    /// for a floor all the same: 7px across, and 40px down.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("")]
    [InlineData("float:left")]
    [InlineData("position:absolute")]
    public void A_Vertical_Box_Has_The_Floors_Of_Its_Axes(string box) =>
        AssertSize("7x40", "", "writing-mode:vertical-rl;" + box,
            "padding-top:20px;padding-right:4px;padding-bottom:20px;padding-left:3px;", "width:5px;height:5px");

    /// <summary>
    /// Control, which passes before and after: laid out on a line, as an inline-block and the item of a grid
    /// are, it has the floors of its axes, too. What is above and below it is no floor for its width.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "display:inline-block")]
    [InlineData("display:grid;justify-items:start;align-items:start", "")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "")]
    public void Control_A_Vertical_Box_On_A_Line_Is_As_Wide_As_It_Is_Told_To_Be(string container, string box) =>
        AssertSize("30x100", container, "writing-mode:vertical-rl;" + box,
            "padding-top:20px;padding-bottom:20px;", "width:30px;height:100px");

    /// <summary>
    /// A box positioned at the right of one with vertical text is there by the width of that, 30px, whatever
    /// padding it has above and below. With <c>content-box</c> that counted as its width, and the box was 40px too
    /// far right.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("box-sizing:border-box;width:30px;height:100px")]
    [InlineData("box-sizing:content-box;width:30px;height:60px")]
    public void A_Box_Is_Positioned_In_The_Width_Of_A_Vertical_One(string size)
    {
        var page = new LayoutTestPage("800px");
        var vertical = Styled(page.Block,
            "writing-mode:vertical-rl;position:relative;padding-top:20px;padding-bottom:20px;" + size);
        var box = Styled(vertical, "position:absolute;right:0;bottom:0;width:4px;height:4px");
        page.Layout();

        Assert.Equal("26,96 4x4", PlaceOf(box));
    }

    /// <summary>
    /// Control but for the last line: a <c>content-box</c> size does not have the borders in it. It is floored at
    /// zero, too, where a function comes to less, and that was taken off the borders.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Places))]
    public void A_Content_Box_Has_Its_Borders_Around_It(string container, string box)
    {
        const string contentBox = "box-sizing:content-box;";

        AssertSize("20x20", container, box, contentBox + Border, "width:0;height:0");
        AssertSize("25x25", container, box, contentBox + Border, "width:5px;height:5px");
        AssertSize("20x20", container, box, contentBox + Border, "width:calc(5px - 10px);height:calc(5px - 10px)");
    }

    /// <summary>
    /// Lays out a box with these declarations, <c>border-box</c> unless they say otherwise, in a container, and
    /// asserts its size.
    /// </summary>
    private static void AssertSize(string expected, string container, string box, string edges, string size)
    {
        var page = new LayoutTestPage("800px");
        var laidOut = Styled(Styled(page.Block, container), $"{BorderBox}{edges}{size};{box}");
        page.Layout();

        Assert.Equal($"{size}: {expected}", $"{size}: {SizeOf(laidOut)}");
    }

    private static string SizeOf(CssBox box) =>
        $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";

    private static string PlaceOf(CssBox box) =>
        $"{Rounded(box.Location.X)},{Rounded(box.Location.Y)} {SizeOf(box)}";

    private static string OnEachSide(string declarations) =>
        string.Concat(((string[])["top", "right", "bottom", "left"]).Select(side => string.Format(declarations, side)));
}
