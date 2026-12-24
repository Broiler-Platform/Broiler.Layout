using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A line that ends with a box placed on it whole, an inline-block or another box of that kind, is aligned with the right
/// padding, border and margin of the inline elements that end with the box (CSS 2.1 §16.2), as one that ends with a word or
/// an image is.
/// </summary>
/// <remarks>
/// <para>
/// Of what is around the box, only its own margin counted. The line stood too far to the right, by all of the rest where it
/// is right-aligned and by half of it where it is centred, and a right-aligned element was drawn over the side of its block.
/// </para>
/// <para>
/// The numbers are how far the words and the boxes on a line are from the left of the block, from left to right, measured in
/// Chromium 159 on the same content in a font like the one here, with 8px characters. Lines are apart by a bar, and the blocks
/// 201px wide where a test gives no other width. In the contents <c>*</c> is an inline-block of 32×10px.
/// </para>
/// </remarks>
public sealed class AlignedLineEndingWithBoxTests
{
    private const string Right = "text-align:right", Center = "text-align:center", RightToLeft = "direction:rtl";

    /// <summary>The box was at 95.5 and at 169px. A word in its place was at 147px already.</summary>
    [Theory]
    [InlineData("<u style='padding:0 8px;margin:0 14px'>*</u>", Center, "84.5")]
    [InlineData("<u style='padding:0 8px;margin:0 14px'>*</u>", Right, "147")]
    [InlineData("<u style='padding:0 8px;margin:0 14px'>aaaa</u>", Right, "147")]
    public void An_Element_Around_The_Box_Counts_To_Its_Right_Margin(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>The element is drawn from 139 to 187px, and its margin goes to the side of the block. It was drawn to 209px.</summary>
    [Fact]
    public void A_Right_Aligned_Element_Around_The_Box_Stays_In_The_Block()
    {
        var block = LayOut("<u style='padding:0 8px;margin:0 14px'>*</u>", Right);
        var rectangle = Assert.Single(MarkupBoxes.Find(block, "u").Rectangles.Values);

        Assert.Equal((139f, 187f), (rectangle.Left, rectangle.Right));
    }

    /// <summary>All of them are placed as an inline-block is. They were at 169px.</summary>
    [Theory]
    [InlineData("<b style='display:inline-block'>aaaa</b>")]
    [InlineData("<b style='display:inline-flex;width:32px;height:10px'/>")]
    [InlineData("<b style='display:inline-grid;width:32px;height:10px'/>")]
    [InlineData("<b style='display:inline-table;width:32px;height:10px'/>")]
    [InlineData("<canvas width='32' height='10'/>")]
    [InlineData("<svg style='width:32px;height:10px'/>")]
    public void Every_Kind_Of_Box_Placed_Whole_Is_Aligned_So(string box) =>
        AssertLefts("147", $"<u style='padding:0 8px;margin:0 14px'>{box}</u>", Right);

    /// <summary>
    /// The boxes were 28px further right on the first two lines, 14px on the third, and 8px on the last, where an empty element
    /// comes before the box.
    /// </summary>
    [Theory]
    [InlineData("<s style='margin:0 20px'><i style='padding:0 5px'><u style='border:3px solid'>*</u></i></s>", Right, "141")]
    [InlineData("aa <s style='margin:0 20px'><i style='padding:0 5px'>bb <u style='border:3px solid'>*</u></i></s>", Right, "65 114 141")]
    [InlineData("<s style='margin:0 20px'><i style='padding:0 5px'>bb<u style='border:3px solid'>*</u></i></s>", Center, "73.5 92.5")]
    [InlineData("<u style='padding:0 8px'><s style='padding:0 3px'/>*</u>", Right, "161")]
    public void All_The_Elements_That_End_With_The_Box_Count(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>
    /// White space at the end of the line is gone (CSS Text 3 §4.1.3), and what is hidden or positioned is not on it. The box
    /// was at 169px, except where an empty element comes after it, which ended the line with the elements around it already.
    /// </summary>
    [Theory]
    [InlineData("<u style='padding:0 8px'>* </u>", "161")]
    [InlineData("<i style='margin:0 14px'><u style='padding:0 8px'>* </u> </i> ", "147")]
    [InlineData("<u style='padding:0 8px'>*<s/></u>", "161")]
    [InlineData("<u style='padding:0 8px'>* <s style='padding:0 3px'/> </u>", "155")]
    [InlineData("<i style='margin:0 14px'><u style='padding:0 8px'>*</u> <s/></i>", "147")]
    [InlineData("<u style='padding:0 8px'>*<s style='display:none'>aa</s></u>", "161")]
    [InlineData("<u style='padding:0 8px'>*<s style='position:absolute;width:20px;height:10px'/></u>", "161")]
    public void What_Takes_No_Room_After_The_Box_Changes_Nothing(string content, string lefts) =>
        AssertLefts(lefts, content, Right);

    /// <summary>
    /// An element that goes on has its right edges on the line it ends on (CSS Fragmentation 3 §5.4). The second box in the first
    /// was at 43px, and so were both in the last.
    /// </summary>
    [Theory]
    [InlineData("<u style='padding:0 8px'>* *</u>", "43 | 35")]
    [InlineData("<u style='padding:0 8px'>* bbbbbb</u>", "43 | 19")]
    [InlineData("<i style='padding:0 5px'><u style='padding:0 8px'>*</u> *</i>", "35 | 38")]
    public void An_Element_That_Goes_On_Counts_Where_It_Ends(string content, string lefts) =>
        AssertLefts(lefts, content, Right, 75);

    /// <summary>
    /// A negative margin takes the end of the line back, and what goes further right sticks out. That was put at the side of the
    /// block: the box was at 169px in the first three, and at 161px in the last.
    /// </summary>
    [Theory]
    [InlineData("<u style='margin-right:-12px'>*</u>", "181")]
    [InlineData("<u style='padding-right:4px;margin-right:-12px'>*<s style='padding-right:4px'/></u>", "173")]
    [InlineData("aaaaaaaa<u style='margin-right:-40px'>*</u>", "145 209")]
    [InlineData("aaaaaaaa<b style='display:inline-block;width:20px;height:10px;margin-left:-40px'/>", "157 181")]
    public void A_Negative_Margin_Takes_The_End_Of_The_Line_Back(string content, string lefts) =>
        AssertLefts(lefts, content, Right);

    /// <summary>
    /// The first two were at 169px, and the others were in place. An empty element after the box belongs at the left of it, and
    /// its negative margin takes nothing away at the right. The last box is on the second line of an element that runs from right
    /// to left, which has its right edges where it starts. On the first line the box is 8px off, as a word is.
    /// </summary>
    [Theory]
    [InlineData("<u style='padding:0 20px 0 8px'>*</u>", 201, "149")]
    [InlineData("<i style='margin:0 14px'><u style='padding:0 8px'>* </u></i>", 201, "147")]
    [InlineData("*<s style='padding-right:1px;margin-right:-18px'/>", 201, "169")]
    [InlineData("<u style='padding:0 8px'>* *</u>", 75, "43")]
    public void A_Right_To_Left_Line_Is_Aligned_So(string content, int width, string lefts) =>
        Assert.Equal(lefts, Lefts(LayOut(content, RightToLeft, width)).Split(" | ")[^1]);

    /// <summary>
    /// What the elements take is not for the spaces of a justified line to share. In the first, "bb" was at 55.5 and the box
    /// at 119px.
    /// </summary>
    [Theory]
    [InlineData("aa bb <u style='padding:0 8px'>*</u> cccccccccccc", "text-align:justify", "0 51.5 111 | 0")]
    [InlineData("aa bb <u style='padding:0 8px'>* </u> cccccccccccc", "text-align:justify", "0 51.5 111 | 0")]
    [InlineData("aa bb <u style='padding:0 8px'>*</u>", "text-align-last:justify", "0 51.5 111")]
    public void A_Justified_Line_Ends_With_Them(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style, 151);

    /// <summary>The box was at 109px, in an element that went 8px over the float.</summary>
    [Fact]
    public void A_Line_Beside_A_Float_Ends_With_Them_At_The_Float() =>
        AssertLefts("87", "<s style='float:right;width:60px;height:20px'/><u style='padding:0 8px;margin:0 14px'>*</u>", Right);

    /// <summary>
    /// A block that is as wide as its content has just the room for them. The box was at 16 and at 12px, and the element around
    /// it stuck out.
    /// </summary>
    [Theory]
    [InlineData(Right)]
    [InlineData(Center)]
    public void The_Line_Fills_A_Box_As_Wide_As_Its_Content(string style)
    {
        var block = LayOut($"<i style='display:inline-block;{style}'><u style='padding:0 8px'>*</u></i>", "");

        Assert.Equal((0, 48), Place(block, MarkupBoxes.Find(block, "i")));
        Assert.Equal((8, 32), Place(block, MarkupBoxes.Find(block, "b")));
    }

    /// <summary>
    /// A positioned box with neither <c>left</c> nor <c>right</c> goes along, to where it would be in the flow. It was at 201 and
    /// at 169px.
    /// </summary>
    [Theory]
    [InlineData("<u style='padding:0 8px'>*<s style='position:absolute;width:20px;height:10px'/></u>", 193)]
    [InlineData("<u style='padding:0 8px'><s style='position:absolute;width:20px;height:10px'/>*</u>", 161)]
    public void A_Positioned_Box_Goes_Along(string content, double left)
    {
        var block = LayOut(content, Right);

        Assert.Equal((left, 20), Place(block, MarkupBoxes.Find(block, "s")));
    }

    /// <summary>
    /// A block in an inline element has its content on the lines of the block around it here, and a positioned box in it is put
    /// on them, too, but is not what ends them. The boxes were at 141 and at 181px, as if the positioned one did.
    /// </summary>
    [Fact]
    public void A_Positioned_Box_On_The_Line_Does_Not_End_It() => AssertLefts("161 201",
        "<i><div><u style='padding:0 8px'>*</u><s style='position:absolute;display:inline-block;width:20px;height:10px'/></div></i>", Right);

    /// <summary>
    /// A positioned element has lines of its own, and its padding is not on them. The box was at 76px in the second, too.
    /// </summary>
    [Theory]
    [InlineData("*", 76)]
    [InlineData("<i style='padding:0 5px'>*</i>", 71)]
    public void The_Lines_Of_An_Element_End_Before_Its_Own_Edges(string content, double left)
    {
        var block = LayOut($"<u style='position:absolute;left:0;width:100px;padding:0 8px'>{content}</u>", Right);

        Assert.Equal((left, 32), Place(block, MarkupBoxes.Find(block, "b")));
    }

    /// <summary>Controls, which pass before and after: these lines end with a word or an image, or with a box in no element.</summary>
    [Theory]
    [InlineData("<u style='padding:0 8px'>*</u>aa", "145 185")]
    [InlineData("<u style='padding:0 8px'>*aa</u>", "145 177")]
    [InlineData("<u style='padding:0 8px'>* aa </u> ", "137 177")]
    [InlineData("<u style='padding:0 8px'>*<img src='20x10'/></u>", "141 173")]
    [InlineData("<u style='padding:0 8px'>*</u> <img src='20x10' style='margin-right:3px'/>", "130 178")]
    [InlineData("<u style='padding:0 8px'>aa</u> *", "137 169")]
    public void Control_Other_Lines_Are_Where_They_Were(string content, string lefts) => AssertLefts(lefts, content, Right);

    /// <summary>
    /// Control, which passes before and after: the lines of a grid are no lines of text, and the text in one is not aligned with
    /// the box after it, which is an item of its own. That ends 12px in, where the text goes 32px in.
    /// </summary>
    [Fact]
    public void Control_Text_In_A_Grid_Is_Aligned_By_Itself()
    {
        var block = LayOut("<div style='display:grid;width:80px'>aaaa<b style='display:inline-block;width:10px;height:10px;margin-left:-30px'/></div>", Right);

        Assert.Equal(48, MarkupBoxes.WordsIn(block).Single().Left);
    }

    /// <summary>Lays <paramref name="content"/> out in a block, once more after the first time.</summary>
    private static CssBox LayOut(string content, string style, int width = 201)
    {
        var page = new LayoutTestPage(width + "px");
        Style(page.Block, "line-height:20px;" + style);
        MarkupBoxes.Add(page.Block, content.Replace("*", "<b style='display:inline-block;width:32px;height:10px'/>"));
        page.Layout();
        string lefts = Lefts(page.Block);
        page.Layout();
        Assert.Equal(lefts, Lefts(page.Block));
        return page.Block;
    }

    private static void AssertLefts(string expected, string content, string style, int width = 201) =>
        Assert.Equal(expected, Lefts(LayOut(content, style, width)));

    /// <summary>How far each word and each box placed whole on the lines of <paramref name="block"/> is from its left.</summary>
    private static string Lefts(CssBox block) => string.Join(" | ", block.LineBoxes.Select(line => string.Join(' ',
        line.Words.Select(word => word.Left)
            .Concat(line.Rectangles.Where(placed => IsPlacedWhole(placed.Key)).Select(placed => (double)placed.Value.X))
            .Order().Select(left => Rounded(left - block.ClientLeft)))).Where(lefts => lefts.Length > 0));

    private static bool IsPlacedWhole(CssBox box) => !box.IsImage && (box.IsReplaced || !box.IsInlineNonReplaced);
}
