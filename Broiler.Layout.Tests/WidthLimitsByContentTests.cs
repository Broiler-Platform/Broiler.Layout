using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A <c>max-width</c> or <c>min-width</c> of <c>max-content</c>, <c>min-content</c> or <c>fit-content</c> holds a box to
/// a width that its content gives it (CSS Sizing 3 §5.1).
/// </summary>
/// <remarks>
/// <para>
/// It was read as a length, and came to 0: as a maximum it left a box as wide as its padding, 20px by 64px here, and as a
/// minimum it held nothing. The measurements of a box as wide as its content, images and tables passed over it.
/// </para>
/// <para>
/// All sizes and places are Chromium 159's. Unless a test says otherwise, the boxes are in a block 500px wide, have 10px
/// of padding at their sides, and hold a text that is 144px wide on one line and 40px wide by its longest word. A few
/// rows are controls, which pass before and after.
/// </para>
/// </remarks>
public sealed class WidthLimitsByContentTests
{
    private const string Text = "some words of text";

    /// <summary>It is 664px wide on one line, and 64px by its longest word.</summary>
    private const string LongText =
        "aa bbb cccc ddddd eeeeee fffffff gggggggg hh iii jjjj kkkkk llllll mmmmmmm nnnnnnnn";

    private const string Padding = "padding:0 10px;";

    /// <summary>
    /// The limit is the content's width with the padding around it, whichever box <c>box-sizing</c> names. Where the two
    /// conflict, the minimum wins.
    /// </summary>
    [Theory]
    [InlineData("max-width:max-content", "164x16")]
    [InlineData("max-width:fit-content", "164x16")]
    [InlineData("max-width:min-content", "60x64")]
    [InlineData("width:300px;max-width:max-content", "164x16")]
    [InlineData("width:300px;max-width:fit-content", "164x16")]
    [InlineData("width:300px;max-width:min-content", "60x64")]
    [InlineData("width:100%;max-width:max-content", "164x16")]
    [InlineData("width:50px;min-width:max-content", "164x16")]
    [InlineData("width:50px;min-width:fit-content", "164x16")]
    [InlineData("width:30px;min-width:min-content", "60x64")]
    [InlineData("width:300px;min-width:max-content;max-width:min-content", "164x16")]
    public void A_Box_Is_Held_To_The_Width_Of_Its_Content(string style, string size)
    {
        foreach (string box in (string[])["", "float:left", "float:right", "display:inline-block", "position:absolute"])
        {
            foreach (string sizing in (string[])["content-box", "border-box"])
            {
                var laidOut = Lay("position:relative;height:100px", $"{box};box-sizing:{sizing};{style}");
                Assert.Equal($"{box}, {sizing}: {size}", $"{box}, {sizing}: {SizeOf(laidOut)}");
            }
        }
    }

    /// <summary>So is one whose width comes from elsewhere, and one that lays out what is in it in another way.</summary>
    [Theory]
    [InlineData("width:fit-content")]
    [InlineData("width:max-content")]
    [InlineData("position:absolute;left:0;right:0")]
    [InlineData("position:absolute;left:0;right:0;justify-self:start")]
    [InlineData("position:fixed")]
    [InlineData("display:list-item")]
    [InlineData("display:flex")]
    [InlineData("display:grid")]
    [InlineData("display:inline-flex")]
    [InlineData("display:inline-grid")]
    public void So_Is_Any_Other_Box(string box)
    {
        Assert.Equal("164x16", SizeOf(Lay("position:relative;height:100px", box + ";max-width:max-content")));
        Assert.Equal("164x16", SizeOf(Lay("position:relative;height:100px", box + ";max-width:fit-content")));
        Assert.Equal("60x64", SizeOf(Lay("position:relative;height:100px", box + ";max-width:min-content")));
    }

    /// <summary>The sizes can have their flow-relative names, and the keywords a prefix, or capitals.</summary>
    [Theory]
    [InlineData("max-inline-size:max-content")]
    [InlineData("width:50px;min-inline-size:max-content")]
    [InlineData("max-width:-webkit-max-content")]
    [InlineData("width:50px;min-width:-webkit-fit-content")]
    [InlineData("width:-webkit-max-content")]
    [InlineData("float:left;width:-webkit-fit-content")]
    [InlineData("display:inline-block;width:-webkit-max-content")]
    [InlineData("inline-size:-webkit-max-content")]
    [InlineData("max-width:MAX-CONTENT")]
    public void The_Names_Can_Be_Others(string style) => Assert.Equal("164x16", SizeOf(Lay("", style)));

    /// <summary>
    /// <c>fit-content</c> is as wide as there is room for in the containing block, with the margins and the insets of the
    /// box, but no less than the longest word. That is 160px wide in the last two.
    /// </summary>
    [Theory]
    [InlineData("", "width:700px;max-width:fit-content", LongText, "500x32")]
    [InlineData("", "width:50px;min-width:fit-content", LongText, "500x32")]
    [InlineData("", "width:700px;max-width:fit-content;margin:0 20px 0 30px", LongText, "450x32")]
    [InlineData("", "width:700px;max-width:fit-content;float:left", LongText, "500x32")]
    [InlineData("", "width:700px;max-width:fit-content;display:inline-block;margin:0 20px", LongText, "460x32")]
    [InlineData("position:relative;height:100px", "width:700px;max-width:fit-content;position:absolute;left:50px;right:20px", LongText, "430x32")]
    [InlineData("position:relative;height:100px", "width:50px;min-width:fit-content;position:absolute;left:50px", LongText, "450x32")]
    [InlineData("width:100px", "width:300px;max-width:fit-content", "abcdefghijklmnopqrst uv", "180x32")]
    [InlineData("width:100px", "width:10px;min-width:fit-content", "abcdefghijklmnopqrst uv", "180x32")]
    public void Fit_Content_Goes_By_The_Room_There_Is(string block, string box, string text, string size) =>
        Assert.Equal(size, SizeOf(Lay(block, box, text)));

    /// <summary>
    /// The width decides where a box in the middle or at the right starts. The first was 20px wide, 240px in.
    /// </summary>
    [Theory]
    [InlineData("", "margin:0 auto;max-width:max-content", 168)]
    [InlineData("", "margin:0 0 0 auto;width:300px;max-width:max-content", 336)]
    [InlineData("", "float:right;width:300px;max-width:max-content", 336)]
    [InlineData("direction:rtl", "max-width:max-content", 336)]
    [InlineData("position:relative;height:50px", "position:absolute;left:0;right:0;margin:0 auto;max-width:max-content", 168)]
    [InlineData("position:relative;height:50px", "position:absolute;left:0;right:0;justify-self:end;max-width:max-content", 336)]
    [InlineData("position:relative;height:50px", "position:absolute;right:10px;width:50px;min-width:max-content", 326)]
    public void A_Box_Is_Placed_By_The_Width_It_Is_Held_To(string block, string box, double left)
    {
        var laidOut = Lay(block, box);
        Assert.Equal((left, 164), Place(laidOut.ParentBox!, laidOut));
    }

    /// <summary>
    /// The items of a flex container are held to theirs, whether they grow, shrink, or are stretched across a column. One
    /// with <c>max-width: max-content</c> was as narrow as its longest word in a row, and as its padding in a column.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "max-width:max-content", "164x16")]
    [InlineData("display:flex", "max-width:fit-content", "164x16")]
    [InlineData("display:flex", "max-width:min-content", "60x64")]
    [InlineData("display:flex", "width:300px;max-width:max-content", "164x16")]
    [InlineData("display:flex", "flex:1;max-width:max-content", "164x16")]
    [InlineData("display:flex", "flex:1;max-width:min-content", "60x64")]
    [InlineData("display:flex", "width:50px;min-width:max-content", "164x16")]
    [InlineData("display:flex", "width:50px;min-width:fit-content", "164x16")]
    [InlineData("display:flex", "width:30px;min-width:min-content", "60x64")]
    [InlineData("display:flex;width:100px", "min-width:max-content", "164x16")]
    [InlineData("display:flex;width:100px", "margin:0 5px;width:50px;min-width:fit-content", "90x48")]
    [InlineData("display:flex;width:100px", "flex:none;width:300px;max-width:fit-content", "100x32")]
    [InlineData("display:flex;flex-direction:column", "max-width:max-content", "164x16")]
    [InlineData("display:flex;flex-direction:column", "max-width:min-content", "60x64")]
    [InlineData("display:flex;flex-direction:column", "width:300px;max-width:fit-content", "164x16")]
    [InlineData("display:flex;flex-direction:column", "width:50px;min-width:max-content", "164x16")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "max-width:max-content", "164x16")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "max-width:min-content", "60x64")]
    [InlineData("display:flex;flex-flow:column wrap;height:100px", "max-width:max-content", "164x16")]
    public void Flex_Items_Are_Held_To_Theirs(string container, string item, string size) =>
        Assert.Equal(size, SizeOf(Lay(container, item)));

    /// <summary>
    /// So are those of a grid, in whose area <c>fit-content</c> has its room, and which their padding, here 10% of that in
    /// the last one, goes on top of.
    /// </summary>
    [Theory]
    [InlineData("display:grid", "max-width:max-content", "164x16")]
    [InlineData("display:grid", "max-width:min-content", "60x64")]
    [InlineData("display:grid;justify-items:start", "width:50px;min-width:max-content", "164x16")]
    [InlineData("display:grid;grid-template-columns:200px 1fr", "width:300px;max-width:max-content", "164x16")]
    [InlineData("display:grid;grid-template-columns:100px 1fr", "min-width:max-content", "164x16")]
    [InlineData("display:grid;grid-template-columns:100px 1fr", "width:300px;max-width:fit-content", "100x32")]
    [InlineData("display:grid;grid-template-columns:100px 1fr", "width:50px;min-width:fit-content", "100x32")]
    [InlineData("display:grid", "padding:0 10%;max-width:max-content", "244x16")]
    public void So_Are_Grid_Items(string grid, string item, string size) =>
        Assert.Equal(size, SizeOf(Lay(grid, item)));

    /// <summary>A column of a grid is as wide as its item is held to, and the next has what that leaves of 500px.</summary>
    [Theory]
    [InlineData("max-content 1fr", "width:300px;max-width:max-content", 164)]
    [InlineData("max-content 1fr", "width:50px;min-width:max-content", 164)]
    [InlineData("max-content 1fr", "max-width:min-content", 60)]
    [InlineData("min-content 1fr", "min-width:max-content", 164)]
    [InlineData("min-content 1fr", "width:300px;max-width:min-content", 60)]
    [InlineData("min-content 1fr", "min-width:calc(50% + 100px)", 120)]
    public void A_Column_Is_As_Wide_As_Its_Item_Is_Held_To(string columns, string item, double width)
    {
        var page = new LayoutTestPage("500px");
        var grid = MarkupBoxes.Add(page.Block,
            $"<div style='display:grid;grid-template-columns:{columns}'><div style='{Padding}{item}'>{Text}</div><div>y</div></div>");
        page.Layout();

        Assert.Equal((width, 500 - width), Place(grid, grid.Boxes[1]));
    }

    /// <summary>
    /// A box as wide as its content is as wide as the box in it is held to, where there is room for that and in 100px.
    /// Before it has a width, <c>fit-content</c> is <c>min-content</c> in the least it can have and <c>max-content</c> in
    /// the greatest, so it takes the room there is. With <c>width: 300px</c>, all of them were 320px wide.
    /// </summary>
    [Theory]
    [InlineData("max-width:min-content", 60, 60)]
    [InlineData("min-width:max-content", 164, 164)]
    [InlineData("width:300px;max-width:max-content", 164, 164)]
    [InlineData("width:300px;max-width:min-content", 60, 60)]
    [InlineData("width:300px;max-width:fit-content", 164, 100)]
    [InlineData("width:50px;min-width:max-content", 164, 164)]
    [InlineData("width:50px;min-width:fit-content", 164, 100)]
    [InlineData("width:30px;min-width:min-content", 60, 60)]
    [InlineData("width:min-content;min-width:max-content", 164, 164)]
    [InlineData("float:left;width:300px;max-width:max-content", 164, 164)]
    [InlineData("display:inline-block;width:50px;min-width:max-content", 164, 164)]
    public void A_Box_As_Wide_As_Its_Content_Goes_By_The_Limits_In_It(string style, double width, double inNarrow)
    {
        string held = $"<div style='{Padding}{style}'>{Text}</div>";
        string[] boxes =
        [
            $"<div style='float:left'>{held}</div>",
            $"<div style='display:inline-block'>{held}</div>",
            $"<div style='width:fit-content'>{held}</div>",
            $"<div style='display:flex'><div>{held}</div></div>",
            $"<div style='display:table'><div style='display:table-row'><div style='display:table-cell'>{held}</div></div></div>",
        ];

        foreach (string box in boxes)
        {
            foreach (var (room, expected) in new[] { ("500px", width), ("100px", inNarrow) })
            {
                var page = new LayoutTestPage(room);
                MarkupBoxes.Add(page.Block, box);
                page.Layout();

                var laidOut = InnermostElement(page.Block);
                Assert.Equal((box, room, expected, expected), (box, room, Width(laidOut.ParentBox!), Width(laidOut)));
            }
        }
    }

    /// <summary>
    /// A flex row that is measured counts <c>min-width: fit-content</c> as <c>min-content</c>, 60px, where the item has a
    /// length for its width and can't grow, as Chromium does. That leaves this one the 70px it is given. One with another
    /// <c>flex-basis</c> does not flex from its width.
    /// </summary>
    [Theory]
    [InlineData("width:50px;min-width:fit-content", 70)]
    [InlineData("width:10px;min-width:fit-content", 60)]
    [InlineData("width:30px;flex-grow:1;min-width:fit-content", 164)]
    [InlineData("width:30px;flex-basis:content;min-width:fit-content", 164)]
    [InlineData("width:50px;min-width:max-content", 164)]
    [InlineData("width:300px;max-width:fit-content", 164)]
    public void So_Does_A_Flex_Row(string item, double width)
    {
        var page = new LayoutTestPage("500px");
        var row = MarkupBoxes.Add(page.Block, $"<div style='float:left;display:flex'><div style='{Padding}{item}'>{Text}</div></div>");
        page.Layout();

        Assert.Equal((width, width), (Width(row), Width(row.Boxes[0])));
    }

    /// <summary>
    /// In the least width of a row, <c>max-width: fit-content</c> is <c>min-content</c>, 60px, beside a length for the width,
    /// and <c>max-content</c> where the item can't shrink from that, as Chromium has it, unless the row wraps.
    /// </summary>
    [Theory]
    [InlineData("", "width:300px;max-width:fit-content", 60)]
    [InlineData("", "width:300px;flex-shrink:0;max-width:fit-content", 164)]
    [InlineData("", "width:50px;flex-shrink:0;max-width:fit-content", 70)]
    [InlineData("", "width:300px;flex:none;flex-basis:content;max-width:fit-content", 60)]
    [InlineData("flex-wrap:wrap", "width:300px;flex-shrink:0;max-width:fit-content", 60)]
    public void The_Least_Width_Of_A_Flex_Row_Goes_By_What_Can_Shrink(string wrap, string item, double width)
    {
        var page = new LayoutTestPage("500px");
        var row = MarkupBoxes.Add(page.Block,
            $"<div style='width:min-content;display:flex;{wrap}'><div style='{Padding}{item}'>{Text}</div></div>");
        page.Layout();

        Assert.Equal((width, width), (Width(row), Width(row.Boxes[0])));
    }

    /// <summary>
    /// A box with a formatting context of its own is beside a float, here 80px wide, where the width it is held to leaves
    /// it there, and goes below it otherwise. <c>fit-content</c> takes the room beside it.
    /// </summary>
    [Theory]
    [InlineData("max-width:max-content", "300px", "80,0,164,16")]
    [InlineData("max-width:max-content", "200px", "80,0,120,32")]
    [InlineData("max-width:min-content", "200px", "80,0,60,64")]
    [InlineData("min-width:max-content", "200px", "0,20,200,16")]
    [InlineData("min-width:fit-content", "200px", "80,0,120,32")]
    [InlineData("max-width:50px;min-width:fit-content", "300px", "80,0,164,16")]
    [InlineData("max-width:50px;min-width:fit-content", "200px", "80,0,120,32")]
    public void It_Has_Its_Room_Beside_A_Float(string style, string room, string place)
    {
        var page = new LayoutTestPage(room);
        LayoutTestPage.Float(page.Block, "left", 80, 20);
        var box = MarkupBoxes.Add(page.Block, $"<div style='overflow:hidden;{Padding}{style}'>{Text}</div>");
        page.Layout();

        Assert.Equal(place, Boxes(box));
    }

    /// <summary>
    /// The lines of vertical text go down the page, so it is the limits of its height that go by their length, 144px and
    /// 40px, here with 10px of padding above and below. Those of its width go by how many there are, which holds nothing:
    /// <c>height: 300px; max-width: max-content</c> made a box 20px tall.
    /// </summary>
    [Theory]
    [InlineData("max-height:max-content", "16x164")]
    [InlineData("max-height:fit-content", "16x164")]
    [InlineData("max-height:min-content", "64x60")]
    [InlineData("height:50px;min-height:max-content", "16x164")]
    [InlineData("height:50px;min-height:fit-content", "16x164")]
    [InlineData("height:300px;max-height:max-content", "16x164")]
    [InlineData("height:300px;max-height:min-content", "64x60")]
    [InlineData("height:300px;max-width:max-content", "16x320")]
    [InlineData("height:300px;max-width:min-content", "16x320")]
    [InlineData("height:50px;min-width:max-content", "64x70")]
    [InlineData("height:300px;max-height:100px", "32x120")]
    public void In_Vertical_Text_They_Are_Limits_Of_The_Height(string style, string size)
    {
        const string Vertical = "writing-mode:vertical-rl;";
        (string Block, string Box)[] places =
        [
            ("height:400px", ""),
            ("height:400px", "float:left"),
            ("height:400px;position:relative", "position:absolute"),
            ("height:400px", "display:inline-block"),
            ("height:400px;" + Vertical, ""),
            ("", ""),
        ];

        foreach (var (block, box) in places)
        {
            var laidOut = Lay(block, $"{Vertical}padding:10px 0;{box};{style}");
            Assert.Equal($"{block}, {box}: {size}", $"{block}, {box}: {SizeOf(laidOut)}");
        }
    }

    /// <summary>
    /// The width of an item with vertical text in a flex row without is not held to the length of its lines, 144px here, as in
    /// browsers. They stand side by side in it.
    /// </summary>
    [Theory]
    [InlineData("width:50px;min-width:max-content")]
    [InlineData("width:50px;min-width:fit-content")]
    public void They_Do_Not_Hold_Its_Width_In_A_Flex_Row(string style)
    {
        foreach (string row in (string[])["display:flex", "display:inline-flex", "display:flex;float:left"])
            Assert.Equal((row, "50x400"), (row, SizeOf(Lay($"height:400px;{row}", $"padding:0;writing-mode:vertical-rl;{style}"))));
    }

    /// <summary>
    /// On a line, too, <c>fit-content</c> has the height of the block for its room then, and not its width of 500px.
    /// </summary>
    [Theory]
    [InlineData("100px", "height:fit-content", "32x100")]
    [InlineData("400px", "height:fit-content", "16x164")]
    [InlineData("100px", "height:min-content", "64x60")]
    [InlineData("100px", "height:max-content", "16x164")]
    [InlineData("100px", "height:50px;min-height:fit-content", "32x100")]
    [InlineData("100px", "height:300px;max-height:fit-content", "32x100")]
    public void The_Room_For_Vertical_Text_Is_The_Height_Of_The_Block(string height, string style, string size) =>
        Assert.Equal(size, SizeOf(Lay($"height:{height}", $"padding:10px 0;writing-mode:vertical-rl;display:inline-block;{style}")));

    /// <summary>
    /// The minimum of an inline-block wins over its maximum, as that of any other box does. It did not, and the first was
    /// 120px wide.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px;max-width:100px", "220x16")]
    [InlineData("min-width:50%;max-width:20%", "270x16")]
    [InlineData("min-width:max-content;max-width:100px", "164x16")]
    public void The_Minimum_Of_An_Inline_Block_Wins(string style, string size) =>
        Assert.Equal(size, SizeOf(Lay("", "display:inline-block;" + style)));

    /// <summary>
    /// The <c>width</c> of an inline-block, and that of the item of a column, which is laid out as one first, was read as
    /// a length, too.
    /// </summary>
    [Theory]
    [InlineData("", "display:inline-block;width:max-content", "164x16")]
    [InlineData("", "display:inline-block;width:min-content", "60x64")]
    [InlineData("width:100px", "display:inline-block;width:fit-content", "100x32")]
    [InlineData("display:flex;flex-direction:column", "width:max-content", "164x16")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "width:min-content", "60x64")]
    public void The_Width_Of_An_Inline_Block_Goes_By_Its_Content(string block, string box, string size) =>
        Assert.Equal(size, SizeOf(Lay(block, box)));

    /// <summary>
    /// The content of a box has another width than what is in it where the box is measured as if it were empty, where its
    /// height gives it one by its ratio, and where it is a grid with columns of a set width, whether it holds anything or
    /// not.
    /// </summary>
    [Theory]
    [InlineData("contain:size;height:10px;width:300px;max-width:max-content", Text, 20)]
    [InlineData("contain:size;contain-intrinsic-width:80px;height:10px;width:300px;max-width:max-content", Text, 100)]
    [InlineData("height:50px;aspect-ratio:2/1;width:300px;max-width:max-content", Text, 120)]
    [InlineData("height:50px;aspect-ratio:2/1;width:30px;min-width:max-content", Text, 120)]
    [InlineData("display:grid;grid-template-columns:60px 70px;width:300px;max-width:max-content", Text, 150)]
    [InlineData("display:grid;grid-template-columns:60px 70px;height:5px;width:300px;max-width:max-content", "", 150)]
    public void The_Width_Of_The_Content_Need_Not_Be_That_Of_What_Is_In_It(string style, string text, double width) =>
        Assert.Equal(width, Width(Lay("", style, text)));

    /// <summary>
    /// An image is as wide by its content as it is without a <c>width</c>: 40px, its natural width, or as wide as its
    /// ratio makes it by its height or the limits of that. Its box had the width it was given, or, centred, none at all.
    /// The same goes for a canvas. The minimum wins here, too, which it did not. A ratio that is declared is one of the
    /// border box under <c>border-box</c>, with the padding in it.
    /// </summary>
    [Theory]
    [InlineData("width:300px;max-width:max-content", "40x20")]
    [InlineData("width:300px;max-width:min-content", "40x20")]
    [InlineData("width:100%;max-width:fit-content", "40x20")]
    [InlineData("width:10px;min-width:max-content", "40x20")]
    [InlineData("height:50px;width:300px;max-width:max-content", "100x50")]
    [InlineData("width:300px;max-height:10px;max-width:max-content", "20x10")]
    [InlineData("width:300px;max-width:max-content;padding:0 10px", "60x20")]
    [InlineData("width:300px;max-width:max-content;padding:0 10px;box-sizing:border-box", "60x20")]
    [InlineData("width:300px;max-width:max-content;padding:10px;box-sizing:border-box;aspect-ratio:1", "60x60")]
    [InlineData("height:50px;width:300px;max-width:max-content;padding:10px;box-sizing:border-box;aspect-ratio:2", "100x50")]
    [InlineData("width:300px;max-height:24px;max-width:max-content;padding:10px;box-sizing:border-box;aspect-ratio:2", "48x24")]
    [InlineData("max-width:10px;min-width:min-content", "40x20")]
    [InlineData("width:300px;min-width:90px;max-width:max-content", "90x45")]
    [InlineData("width:100%;min-width:50%;max-width:max-content", "250x125")]
    [InlineData("max-width:10px;min-width:90px", "90x45")]
    [InlineData("max-height:5px;min-height:40px", "80x40")]
    public void An_Image_Is_Held_To_The_Width_It_Has_By_Itself(string style, string size)
    {
        string[] places = ["", "display:block", "display:block;margin:0 auto", "float:left"];

        foreach (string place in places)
        {
            var page = new LayoutTestPage("500px");
            var image = new CssBoxImage(Box(page.Block), new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "40x20" }),
                new Uri("file:///width-limits.html")) { Display = CssConstants.Inline };
            Style(image, $"{place};{style}");
            FlexGridItemBlockification.Generate(page.Root);
            BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
            page.Layout();

            // An image on a line has its size there.
            var rectangle = image.Rectangles.Count > 0 && image.Bounds is { Width: 0, Height: 0 } ? image.Rectangles.Values.Single() : image.Bounds;
            Assert.Equal($"{place}: {size}", $"{place}: {Rounded(rectangle.Width)}x{Rounded(rectangle.Height)}");
        }

        foreach (string place in (string[])["display:inline-block", "display:block", "float:left"])
        {
            var page = new LayoutTestPage("500px");
            var canvas = Styled(Box(page.Block), $"{place};{style}");
            canvas.IntrinsicReplacedSize = new SizeF(40, 20);
            page.Layout();

            Assert.Equal($"canvas, {place}: {size}", $"canvas, {place}: {SizeOf(canvas)}");
        }
    }

    /// <summary>
    /// A frame, a video or an object has no natural size here. Its host gives it the 300px by 150px that browsers do, as its
    /// <c>width</c> and <c>height</c>, and it keeps them, as in browsers. It was 0px wide, and so was a float around it.
    /// </summary>
    [Theory]
    [InlineData("max-width:max-content")]
    [InlineData("max-width:min-content")]
    [InlineData("max-width:fit-content")]
    [InlineData("min-width:max-content")]
    public void A_Frame_Keeps_Its_Width(string limit)
    {
        foreach (string name in (string[])["iframe", "video", "object"])
        {
            foreach (string place in (string[])["display:block", "display:inline-block", "display:block;float:left"])
            {
                var page = new LayoutTestPage("500px");
                var around = MarkupBoxes.Add(page.Block,
                    $"<div style='float:left'><{name} style='{place};width:300px;height:150px;{limit}'></{name}></div>");
                page.Layout();

                Assert.Equal((name, place, 300, 300), (name, place, Width(around), Width(InnermostElement(around))));
            }
        }
    }

    /// <summary>
    /// Nor does what is in a text field say how wide that is. The default style has a minimum for it, 177px here with the
    /// padding, and such a maximum makes it no narrower, as in browsers. On a line, it was 4px wide, as its padding.
    /// </summary>
    [Theory]
    [InlineData("max-width:max-content")]
    [InlineData("max-width:min-content")]
    [InlineData("max-width:fit-content")]
    public void A_Text_Field_Keeps_Its_Width(string limit)
    {
        foreach (string place in (string[])["display:inline-block", "display:block", "display:block;float:left"])
        {
            var page = new LayoutTestPage("500px");
            var around = MarkupBoxes.Add(page.Block, $"<div><input style='{place};padding:2px;min-width:173px;{limit}'></input></div>");
            page.Layout();

            Assert.Equal((place, 177), (place, Width(InnermostElement(around))));
        }
    }

    /// <summary>An item of a flex row that is an image shrinks to it as well, and not only to the width it is given.</summary>
    [Theory]
    [InlineData("", "width:300px;max-width:max-content", 40)]
    [InlineData("width:100px", "width:300px;min-width:max-content", 100)]
    [InlineData("width:30px", "width:300px;min-width:max-content", 40)]
    public void An_Image_In_A_Flex_Row_Is_Held_To_It(string row, string style, double width)
    {
        var page = new LayoutTestPage("500px");
        var canvas = Styled(Styled(page.Block, "display:flex;align-items:flex-start;" + row), style);
        canvas.IntrinsicReplacedSize = new SizeF(40, 20);
        page.Layout();

        Assert.Equal(width, Width(canvas));
    }

    /// <summary>
    /// The maximum of a table goes by its columns, here 80px and 56px wide on one line, each by a cell in another row, and
    /// 40px and 32px by their longest words. The table had the width it is given.
    /// </summary>
    [Theory]
    [InlineData("500px", "width:100%;max-width:max-content", 136)]
    [InlineData("500px", "width:100%;max-width:fit-content", 136)]
    [InlineData("500px", "width:100%;max-width:min-content", 72)]
    [InlineData("500px", "max-width:min-content", 72)]
    [InlineData("500px", "width:100%;max-width:max-content;padding:5px;border:3px solid", 152)]
    [InlineData("500px", "float:left;width:300px;max-width:max-content", 136)]
    [InlineData("100px", "width:300px;max-width:fit-content", 100)]
    public void A_Table_Is_Held_To_The_Width_Of_Its_Columns(string room, string style, double width)
    {
        var page = new LayoutTestPage(room);
        const string Cell = "<div style='display:table-cell'>";
        var table = MarkupBoxes.Add(page.Block, $"<div style='display:table;box-sizing:border-box;{style}'>"
            + $"<div style='display:table-row'>{Cell}some words</div>{Cell}x</div></div>"
            + $"<div style='display:table-row'>{Cell}y</div>{Cell}of text</div></div></div>");
        page.Layout();

        Assert.Equal(width, Width(table));
    }

    /// <summary>
    /// The width of the content has the zoom of the box in it already, and its padding, too. With <c>zoom: 2</c>, this one
    /// is twice as large.
    /// </summary>
    [Theory]
    [InlineData("max-width:min-content", "120x128")]
    [InlineData("width:300px;max-width:max-content", "328x32")]
    [InlineData("width:50px;min-width:max-content", "328x32")]
    public void It_Is_Zoomed_Once(string style, string size)
    {
        bool previous = NativeZoom.Enabled;
        NativeZoom.Enabled = true;

        try
        {
            var page = new LayoutTestPage("500px", scalesFont: true);
            var box = MarkupBoxes.Add(page.Block, $"<div style='zoom:2;{Padding}{style}'>{Text}</div>");
            page.Layout();
            Assert.Equal(size, SizeOf(box));
        }
        finally { NativeZoom.Enabled = previous; }
    }

    /// <summary>A box has another width in the next layout if its content has, though its limits are the same.</summary>
    [Fact]
    public void A_Box_Grows_With_Its_Content()
    {
        var page = new LayoutTestPage("500px");
        var widest = Styled(page.Block, "max-width:max-content");
        var least = Styled(page.Block, "width:0;min-width:max-content");

        foreach (var (words, width) in new[] { ("some words", 80), (" of text", 144) })
        {
            Words(widest, words);
            Words(least, words);
            page.Layout();
            Assert.Equal((width, width), (Width(widest), Width(least)));
        }
    }

    /// <summary>Lays out a block with a box in it, twice, to the same size, and returns the box.</summary>
    private static CssBox Lay(string block, string box, string content = Text)
    {
        var page = new LayoutTestPage("500px");
        var laidOut = MarkupBoxes.Add(page.Block, $"<div style='{block}'><div style='{Padding}{box}'>{content}</div></div>").Boxes[0];
        FlexGridItemBlockification.Generate(page.Root);
        page.Layout();
        string size = SizeOf(laidOut);

        page.Layout();
        Assert.Equal(size, SizeOf(laidOut));
        return laidOut;
    }

    private static CssBox InnermostElement(CssBox box) =>
        box.Boxes.Find(child => child.HtmlTag is not null) is { } child ? InnermostElement(child) : box;

    private static double Width(CssBox box) => Math.Round(box.Size.Width, 1);

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";
}
