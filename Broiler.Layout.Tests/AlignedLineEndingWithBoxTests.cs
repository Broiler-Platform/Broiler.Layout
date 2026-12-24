using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A line that ends with a box placed on it whole, an inline-block or another box of that kind, ends after that box and the
/// inline elements that end with it, and <c>text-align</c> aligns it by that alone (CSS 2.1 §16.2).
/// </summary>
/// <remarks>
/// <para>
/// It was aligned by what goes furthest on it. That is the same, unless a negative margin takes the end of the line back, or a
/// positioned box is on the line, too. What goes further than the line sticks out in browsers.
/// </para>
/// <para>
/// The numbers are how far the words and the boxes on a line are from the left of the block, from left to right, measured in
/// Chromium 159 on the same content in a font like the one here, with 8px characters. Lines are apart by a bar, and the blocks
/// 201px wide where a test gives no other width. In the contents <c>*</c> is an inline-block of 32×10px.
/// </para>
/// </remarks>
public sealed class AlignedLineEndingWithBoxTests
{
    private const string Right = "text-align:right", Center = "text-align:center", RightToLeft = "direction:rtl;";

    /// <summary>
    /// What goes past the end of the line was put at the side of the block, or in the middle with the rest: these were 4 to 20px
    /// off.
    /// </summary>
    [Theory]
    [InlineData("aaaaaaaa<u style='margin-right:-40px'>*</u>", Right, "145 209")]
    [InlineData("aaaaaaaa<u style='margin-right:-40px'>*</u>", Center, "72.5 136.5")]
    [InlineData("אאאאאאאא<u style='margin-left:-40px'>*</u>", RightToLeft + "text-align:left", "-40 -8")]
    [InlineData("אאאאאאאא<u style='margin-left:-40px'>*</u>", RightToLeft + Center, "32.5 64.5")]
    [InlineData("aaaaaaaa<b style='display:inline-block;width:20px;height:10px;margin-left:-40px'/>", Right, "157 181")]
    [InlineData("aaaaaaaa<b style='display:inline-block;width:32px;height:10px;margin-right:-40px'/>", Right, "145 209")]
    [InlineData("אאאאאאאא<b style='display:inline-block;width:32px;height:10px;margin-left:-40px'/>", RightToLeft + "text-align:left", "-40 -8")]
    [InlineData("<u style='padding-right:4px;margin-right:-12px'>*<s style='padding-right:4px'/></u>", Right, "173")]
    public void A_Negative_Margin_Takes_The_End_Of_The_Line_Back(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>
    /// The space of a justified line takes in the room up to that end. What comes after it was 8px off.
    /// </summary>
    [Theory]
    [InlineData("aaaa bbbb<u style='margin-right:-40px'>*</u> cccccccccccc", "text-align:justify", "0 127 159 | 0")]
    [InlineData("אאאא בבבב<u style='margin-left:-40px'>*</u> גגגגגגגגגגגג", RightToLeft + "text-align:justify", "-40 -8 119 | 55")]
    public void So_It_Does_On_A_Justified_Line(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style, 151);

    /// <summary>All of them are placed as an inline-block is. The lines were 8px off.</summary>
    [Theory]
    [InlineData("<b style='display:inline-block'>aaaa</b>")]
    [InlineData("<b style='display:inline-flex;width:32px;height:10px'/>")]
    [InlineData("<b style='display:inline-grid;width:32px;height:10px'/>")]
    [InlineData("<b style='display:inline-table;width:32px;height:10px'/>")]
    [InlineData("<canvas width='32' height='10'/>")]
    [InlineData("<svg style='width:32px;height:10px'/>")]
    public void Every_Kind_Of_Box_Placed_Whole_Ends_The_Line(string box) =>
        AssertLefts("145 209", $"aaaaaaaa<u style='margin-right:-40px'>{box}</u>", Right);

    /// <summary>
    /// The line ends after all the elements that end with the box, and after an empty one that comes after it. White space at the
    /// end of the line is gone (CSS Text 3 §4.1.3), and what is hidden or positioned is not on it. The lines were 4 to 40px off.
    /// </summary>
    [Theory]
    [InlineData("aaaaaaaa<i style='margin-right:-50px'><u style='padding-right:10px'>*</u></i>", "145 209")]
    [InlineData("aaaaaaaa<u style='margin-right:-40px'>* </u> ", "145 209")]
    [InlineData("aaaaaaaa<u style='margin-right:-44px'>* <s style='padding:0 2px'/> </u>", "145 209")]
    [InlineData("aaaaaaaa<u style='margin-right:-40px'>*</u><s style='padding:0 2px'/>", "141 205")]
    [InlineData("aaaaaaaa<u style='margin-right:-40px'><s style='padding:0 2px'/>*</u>", "141 209")]
    [InlineData("aaaaaaaa<u style='margin-right:-40px'>*<s style='display:none'>aa</s></u>", "145 209")]
    [InlineData("aaaaaaaa<u style='margin-right:-40px'>*<s style='position:absolute;width:20px;height:10px'/></u>", "145 209")]
    public void What_Ends_With_The_Box_Ends_The_Line(string content, string lefts) => AssertLefts(lefts, content, Right);

    /// <summary>
    /// A block in an inline element has its content on the lines of the block around it here, and a positioned box in it is put
    /// on them, too, but is not what ends them. The boxes were at 141 and at 181px, as if the positioned one did.
    /// </summary>
    [Fact]
    public void A_Positioned_Box_On_The_Line_Does_Not_End_It() => AssertLefts("161 201",
        "<i><div><u style='padding:0 8px'>*</u><s style='position:absolute;display:inline-block;width:20px;height:10px'/></div></i>", Right);

    /// <summary>
    /// Controls, which pass before and after: lines on which nothing goes past the end, or that end with a word or an image.
    /// </summary>
    [Theory]
    [InlineData("<u style='padding:0 8px;margin:0 14px'>*</u>", Right, 201, "147")]
    [InlineData("<u style='padding:0 8px;margin:0 14px'>*</u>", Center, 201, "84.5")]
    [InlineData("*<s style='padding-right:1px;margin-right:-18px'/>", RightToLeft, 201, "169")]
    [InlineData("aaaa<u style='margin-right:-20px'>* *</u>", Right, 75, "11 43 | 63")]
    [InlineData("<u style='padding:0 8px'>*</u>aa", Right, 201, "145 185")]
    [InlineData("<u style='padding:0 8px'>*<img src='20x10'/></u>", Right, 201, "141 173")]
    public void Control_Other_Lines_Are_Where_They_Were(string content, string style, int width, string lefts) =>
        AssertLefts(lefts, content, style, width);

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
