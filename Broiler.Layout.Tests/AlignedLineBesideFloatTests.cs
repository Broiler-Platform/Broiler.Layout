using System.Text.RegularExpressions;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Floats shorten the lines beside them (CSS 2.1 §9.5), and <c>text-align</c> aligns each line in the room
/// that leaves it (§16.2).
/// </summary>
/// <remarks>
/// <para>
/// Lines were aligned to the right edge of their block, so that right-aligned, centred and right-to-left text
/// ran over a float at the right. Beside one at the left it was in place, as the flow starts lines after it.
/// </para>
/// <para>
/// The numbers are how far each word starts from the left of its block, measured in Chromium 159 on the same
/// content in a font like the one here, with 8px characters. Lines are 20px tall and apart by a bar, and the
/// blocks 151px wide. In the contents <c>[R60x20]</c> is a float of 60×20px at the right,
/// <c>[L30x40]</c> one of 30×40px at the left, and <c>*</c> an absolutely positioned box, 20px wide.
/// </para>
/// </remarks>
public sealed class AlignedLineBesideFloatTests
{
    /// <summary>
    /// The first four were at 111 and 135px, at 55.5 and 79.5px, at 135 and 111px, and, on their first line, at
    /// 63, 87, 111 and 135px. The line below the float has the whole width.
    /// </summary>
    [Theory]
    [InlineData("[R60x20]aa bb", "text-align:right", "51 75")]
    [InlineData("[R60x20]aa bb", "text-align:center", "25.5 49.5")]
    [InlineData("[R60x20]אא בב", "direction:rtl", "75 51")]
    [InlineData("[R60x20]aa bb cc dd ee ff", "text-align:right", "3 27 51 75 | 111 135")]
    [InlineData("[R60x20]aa bb cc dd ee ff", "text-align:center", "1.5 25.5 49.5 73.5 | 55.5 79.5")]
    [InlineData("[R60x20]אא בב גג דד הה וו", "direction:rtl", "75 51 27 3 | 135 111")]
    [InlineData("[R60x20]אא בב גג דד הה וו", "direction:rtl;text-align:center", "73.5 49.5 25.5 1.5 | 79.5 55.5")]
    [InlineData("[R60x20]aa bb cc dd ee ff", "text-align:justify;text-align-last:right", "0 25 50 75 | 111 135")]
    [InlineData("[R60x20]aa bb", "text-align:end", "51 75")]
    [InlineData("[R60x20]אא בב", "direction:rtl;text-align:justify", "75 51")]
    [InlineData("[R60x20;margin-left:15px;margin-right:5px]aa bb", "text-align:right", "31 55")]
    [InlineData("[R60x20]aa bb", "text-align:right;padding-right:9px;border-right:2px solid", "51 75")]
    public void A_Line_Is_Aligned_Beside_A_Float_At_The_Right(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>
    /// "aa bb" was at 111 and 135px, centred at 70.5 and 94.5px, and from right to left at 135 and 111px, where
    /// the 61px between the floats end 91px in.
    /// </summary>
    [Theory]
    [InlineData("[L30x20][R60x20]aa bb cc dd ee ff", "text-align:right", "51 75 | 63 87 111 135")]
    [InlineData("[L30x20][R60x20]aa bb cc dd ee ff", "text-align:center", "40.5 64.5 | 31.5 55.5 79.5 103.5")]
    [InlineData("[L30x20][R60x20]אא בב גג דד הה וו", "direction:rtl", "75 51 | 135 111 87 63")]
    [InlineData("[L30x40][R60x20]aa bb cc dd ee ff gg hh", "text-align:center", "40.5 64.5 | 34.5 58.5 82.5 106.5 130.5 | 67.5")]
    [InlineData("[L30x20][R60x40]aa bb cc dd ee ff gg hh", "text-align:center", "40.5 64.5 | 1.5 25.5 49.5 73.5 | 55.5 79.5")]
    [InlineData("[L30x40][R60x20]אא בב גג דד הה וו זז חח", "direction:rtl", "75 51 | 135 111 87 63 39 | 135")]
    [InlineData("[L30x20][R60x40]אא בב גג דד הה וו זז חח", "direction:rtl", "75 51 | 75 51 27 3 | 135 111")]
    public void A_Line_Is_Aligned_Between_Floats_On_Both_Sides(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>
    /// A line goes by the floats beside it, not by the others of its block: one above a float, in a text the
    /// float comes in the middle of, and one below it go by the block. One that is beside the last 10px of a
    /// 30px float is beside it.
    /// </summary>
    [Theory]
    [InlineData("aa bb cc dd ee ff gg[R60x20] hh ii jj kk", "text-align:right", "15 39 63 87 111 135 | 3 27 51 75 | 135")]
    [InlineData("aa bb cc dd ee ff gg[R60x20] hh ii jj kk", "text-align:center", "7.5 31.5 55.5 79.5 103.5 127.5 | 1.5 25.5 49.5 73.5 | 67.5")]
    [InlineData("אא בב גג דד הה וו זז[R60x20] חח טט יי כך", "direction:rtl", "135 111 87 63 39 15 | 75 51 27 3 | 135")]
    [InlineData("[R60x30]aa bb cc dd ee ff gg hh ii jj", "text-align:right", "3 27 51 75 | 3 27 51 75 | 111 135")]
    [InlineData("[R60x20][R30x20;clear:right]aa bb cc dd ee ff gg hh ii jj", "text-align:right", "3 27 51 75 | 9 33 57 81 105 | 135")]
    [InlineData("[R60x20][R30x20;clear:right]aa bb cc dd ee ff gg hh ii jj", "text-align:center", "1.5 25.5 49.5 73.5 | 4.5 28.5 52.5 76.5 100.5 | 67.5")]
    [InlineData("[R60x20][R30x20;clear:right]אא בב גג דד הה וו זז חח טט יי", "direction:rtl", "75 51 27 3 | 105 81 57 33 9 | 135")]
    public void Each_Line_Goes_By_The_Floats_Beside_It(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>
    /// A 40px line is beside a 40px wide float and the 60px one below it. The words were at the right of the
    /// block; aligned beside the first float alone, they would still run over the second.
    /// </summary>
    [Theory]
    [InlineData("<b style='line-height:40px'>aa bb</b>", "text-align:right", "51 75")]
    [InlineData("<b style='line-height:40px'>aa bb</b>", "text-align:center", "25.5 49.5")]
    [InlineData("<b style='line-height:40px'>אא בב</b>", "direction:rtl", "75 51")]
    [InlineData("aa <i style='display:inline-block;width:20px;height:40px'/>", "text-align:right", "47")]
    [InlineData("aa <i style='display:inline-block;width:20px;height:40px'/>", "text-align:center", "23.5")]
    public void A_Line_Goes_By_All_The_Floats_Beside_Its_Height(string content, string style, string lefts) =>
        AssertLefts(lefts, StackedFloats + content, style);

    /// <summary>A line is no shorter than the line height of its block, 20px, whatever that of the text on it is.</summary>
    [Theory]
    [InlineData("[R40x12][R60x20;clear:right]<b style='line-height:10px'>aa bb</b>", "text-align:right", "51 75")]
    public void A_Line_Is_As_Tall_As_The_Line_Height_Of_Its_Block(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>
    /// The height of the block is not that of its last line, which is beside the first of these floats and not
    /// beside the wider one below it.
    /// </summary>
    [Theory]
    [InlineData("aa bb", "text-align:right;height:100px", "71 95")]
    [InlineData("aa bb", "text-align:center;height:100px", "35.5 59.5")]
    [InlineData("אא בב", "direction:rtl;height:100px", "95 71")]
    public void The_Last_Line_Is_No_Taller_In_A_Block_With_A_Height(string content, string style, string lefts) =>
        AssertLefts(lefts, StackedFloats + content, style);

    /// <summary>
    /// Boxes have their place in 32 bits, where 19.2 is a millionth more and 20.8 a millionth less: a float of the
    /// first height reaches that far into the line below it, and one that starts below a line of the second that
    /// far into the line. Half a pixel beside a float is beside it.
    /// </summary>
    [Theory]
    [InlineData("[R60x19.2]aa bb cc dd ee ff", "text-align:right;line-height:1.2", "3 27 51 75 | 111 135")]
    [InlineData("[R60x19.2]aa bb cc dd ee ff", "text-align:center;line-height:1.2", "1.5 25.5 49.5 73.5 | 55.5 79.5")]
    [InlineData("[R60x19.2]אא בב גג דד הה וו", "direction:rtl;line-height:1.2", "75 51 27 3 | 135 111")]
    [InlineData("[R40x20.8][R60x20.8;clear:right]aa bb", "text-align:right;line-height:1.3", "71 95")]
    [InlineData("[R40x20.8][R60x20.8;clear:right]אא בב", "direction:rtl;line-height:1.3", "95 71")]
    [InlineData("[R60x20.5]aa bb cc dd ee ff", "text-align:right", "3 27 51 75 | 51 75")]
    public void A_Line_Is_Not_Beside_A_Float_It_Only_Touches(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>
    /// Raised text makes the first line 25.3px tall, which moves the second one down from beside the last 5px of
    /// the 25px float to below it.
    /// </summary>
    [Theory]
    [InlineData("[R60x25]aa <b style='vertical-align:super'>bb</b> cc dd ee ff", "text-align:right", "3 27 51 75 | 111 135")]
    [InlineData("[R60x25]aa <b style='vertical-align:super'>bb</b> cc dd ee ff", "text-align:center", "1.5 25.5 49.5 73.5 | 55.5 79.5")]
    [InlineData("[R60x25]אא <b style='vertical-align:super'>בב</b> גג דד הה וו", "direction:rtl", "75 51 27 3 | 135 111")]
    public void A_Line_Goes_By_The_Floats_Where_The_Lines_Above_Leave_It(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>
    /// CSS Text 3 §7.1: a line too long for its room starts where any does, at the left, and at the right from
    /// right to left. The latter was at the right of the block, over the float, or at its left.
    /// </summary>
    [Theory]
    [InlineData("[R60x20]aa bb cc dd ee ff", "text-align:right;white-space:nowrap", "0 24 48 72 96 120")]
    [InlineData("[R60x20]aa bb cc dd ee ff", "text-align:center;white-space:nowrap", "0 24 48 72 96 120")]
    [InlineData("[R60x20]אא בב גג דד הה וו", "direction:rtl;white-space:nowrap", "75 51 27 3 -21 -45")]
    [InlineData("[R60x20]אא בב גג דד הה וו", "direction:rtl;text-align:center;white-space:nowrap", "75 51 27 3 -21 -45")]
    [InlineData("[R60x20]אא בב גג דד הה וו", "direction:rtl;text-align:left;white-space:nowrap", "75 51 27 3 -21 -45")]
    [InlineData("[R60x20]אא בב גג דד הה וו", "direction:rtl;text-align:justify;white-space:pre", "75 51 27 3 -21 -45")]
    [InlineData("[R60x20]aaaaaaaaaaaa bb", "text-align:right", "31 135")]
    [InlineData("[R60x20]אאאאאאאאאאאא בב", "direction:rtl", "55 31")]
    public void A_Line_Too_Long_For_Its_Room_Stays_Where_It_Starts(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>
    /// In a block whose lines wrap, only the flow makes one too long: it lets the second word fit beside the
    /// first float, where Chromium breaks the line before it, as it is beside the second one too. The line does
    /// not run out of the block for that.
    /// </summary>
    [Fact]
    public void A_Line_That_Wraps_Stays_In_Its_Block() =>
        AssertLefts("88 0", StackedFloats + "<b style='line-height:40px'>א</b> בבבבבבבבבב", "direction:rtl");

    /// <summary>
    /// The spaces that <c>pre-wrap</c> keeps hang past the end of the line (CSS Text 3 §4.1.3), beside a float
    /// too. The words were at 135 and 111px, and at 135 and 60px.
    /// </summary>
    [Theory]
    [InlineData("[R60x20]אא בב         אא בב", "direction:rtl;white-space:pre-wrap", "75 51 | 135 111")]
    [InlineData("[R60x20]אא בב         אא בב", "direction:rtl;text-align:justify;white-space:pre-wrap", "75 0 | 135 111")]
    public void Spaces_At_The_End_Of_A_Right_To_Left_Line_Hang(string content, string style, string lefts) =>
        AssertLefts(lefts, content, style);

    /// <summary>
    /// A positioned box with neither <c>left</c> nor <c>right</c> keeps to its place on the line (CSS 2.1
    /// §10.3.7). In right-to-left text it is at the left of that. In the eighth, it is first on a line whose words
    /// have 20px of padding after them; in the last two, it has the second line for itself, which the raised text
    /// moves from beside the last 5px of the 25px float to below it.
    /// </summary>
    [Theory]
    [InlineData("[R60x20]*aa bb", "text-align:right", "51 75", 51)]
    [InlineData("[R60x20]aa *bb", "text-align:right", "51 75", 75)]
    [InlineData("[R60x20]aa bb*", "text-align:right", "51 75", 91)]
    [InlineData("[R60x20]aa *bb", "text-align:center", "25.5 49.5", 49.5)]
    [InlineData("[R60x20]*אא בב", "direction:rtl", "75 51", 71)]
    [InlineData("[R60x20]אא *בב", "direction:rtl", "75 51", 47)]
    [InlineData("[R60x20]אא בב*", "direction:rtl", "75 51", 31)]
    [InlineData("[R60x20]*<b style='padding-left:20px'>אא בב</b>", "direction:rtl", "75 51", 71)]
    [InlineData("[R60x25]aa <b style='vertical-align:super'>bb</b>\n*\ncc", "text-align:right;white-space:pre-line", "51 75 |  | 135", 151)]
    [InlineData("[R60x25]אא <b style='vertical-align:super'>בב</b>\n*\nגג", "direction:rtl;white-space:pre-line", "75 51 |  | 135", 131)]
    public void A_Positioned_Box_Moves_With_The_Line(string content, string style, string lefts, double left)
    {
        var block = Block(content, style);

        block.AssertLefts(lefts);
        Assert.Equal(left, block.Element("u").Location.X - block.Block.ClientLeft, 0.1);
    }

    /// <summary>An empty box, 8px wide by its padding, does too.</summary>
    [Theory]
    [InlineData("[R60x20]<u style='padding-left:4px;padding-right:4px'/>aa bb", "text-align:right", "51 75", 43)]
    [InlineData("[R60x20]aa <u style='padding-left:4px;padding-right:4px'/>bb", "text-align:center", "21.5 53.5", 45.5)]
    [InlineData("[R60x20]aa bb<u style='padding-left:4px;padding-right:4px'/>", "text-align:right", "43 67", 83)]
    [InlineData("[R60x20]<u style='padding-left:4px;padding-right:4px'/>אא בב", "direction:rtl", "67 43", 83)]
    [InlineData("[R60x20]אא בב<u style='padding-left:4px;padding-right:4px'/>", "direction:rtl", "75 51", 43)]
    public void An_Empty_Box_Moves_With_The_Line(string content, string style, string lefts, double left)
    {
        var block = Block(content, style);

        block.AssertLefts(lefts);
        Assert.Equal(left, block.RectangleOf("u").Left, 0.1);
    }

    /// <summary>
    /// An inline-block is moved with its line, and what is in it with the box. Its own lines go by the floats in
    /// it: "aa" is against the 20px one there, not against the one outside, as is the "bb" after the box.
    /// </summary>
    [Theory]
    [InlineData("text-align:right", 37, 61, 105)]
    [InlineData("text-align:center", 18.5, 30.5, 86.5)]
    public void The_Lines_In_An_Inline_Block_Go_By_Its_Own_Floats(string style, double box, double aa, double bb)
    {
        var block = Block("[R30x20]<u style='display:inline-block;width:60px;height:40px'>[R20x20]aa</u> bb", style);
        var inside = block.Element("u").Boxes.Single(child => child.HtmlTag == null).Words[0];
        var after = block.Block.LineBoxes[0].Words.Single(word => !word.IsSpaces);

        Assert.Equal(box, block.Element("u").Location.X - block.Block.ClientLeft, 0.1);
        Assert.Equal(aa, inside.Left - block.Block.ClientLeft, 0.1);
        Assert.Equal(bb, after.Left - block.Block.ClientLeft, 0.1);
    }

    /// <summary>Nor do the lines in a flex or grid item go by the floats in another one.</summary>
    [Theory]
    [InlineData("display:flex")]
    [InlineData("display:grid;grid-template-columns:100px 100px;grid-template-rows:40px")]
    public void The_Lines_In_An_Item_Go_By_Its_Own_Floats(string container)
    {
        var page = new LayoutTestPage("200px");
        Style(page.Block, container);
        var first = Styled(page.Block, "width:100px;text-align:right");
        var second = Styled(page.Block, "width:100px;text-align:right");
        Float(first, "right", 20, 30);
        var aa = Words(first, "aa");
        var bb = Words(second, "bb");
        page.Layout();

        Assert.Equal(64, aa.Words[0].Left - page.Block.ClientLeft, 0.1);
        Assert.Equal(184, bb.Words[0].Left - page.Block.ClientLeft, 0.1);
    }

    /// <summary>
    /// Each block goes by a float before it where the float reaches it: the first two, with lines of 16px, are
    /// beside a 24px one, and the third is below it.
    /// </summary>
    [Theory]
    [InlineData("text-align:right", 75, 135)]
    [InlineData("text-align:center", 37.5, 67.5)]
    public void Lines_Go_By_A_Float_Outside_Their_Block(string style, double beside, double below)
    {
        var page = new LayoutTestPage("151px");
        Float(page.Block, "right", 60, 24);
        var words = Enumerable.Range(0, 3).Select(_ => Words(Styled(page.Block, style), "aa")).ToList();
        page.Layout();

        Assert.Equal([beside, beside, below], words.Select(text => text.Words[0].Left - page.Block.ClientLeft));
    }

    /// <summary>Laid out again, as when a window is resized, the lines are where they were.</summary>
    [Theory]
    [InlineData("[R60x25]aa <b style='vertical-align:super'>bb</b> cc dd ee ff", "text-align:center")]
    [InlineData("[R60x20]אא בב גג דד הה וו", "direction:rtl;white-space:nowrap")]
    public void Lines_Laid_Out_Again_Are_The_Same(string content, string style)
    {
        var block = Block(content, style);
        string lefts = block.Lefts;
        block.Layout();

        Assert.Equal(lefts, block.Lefts);
    }

    /// <summary>A 40px wide float at the right and a 60px wide one below it, each as tall as a line.</summary>
    private const string StackedFloats = "[R40x20][R60x20;clear:right]";

    private static void AssertLefts(string lefts, string content, string style) => Block(content, style).AssertLefts(lefts);

    private static InlineTestBlock Block(string content, string style) => new(
        Regex.Replace(content, @"\[([LR])(\d+)x([\d.]+)([^\]]*)\]", match =>
            $"<s style='display:block;float:{(match.Groups[1].Value == "L" ? "left" : "right")};"
            + $"width:{match.Groups[2]}px;height:{match.Groups[3]}px{match.Groups[4]}'/>")
        .Replace("*", "<u style='position:absolute;width:20px;height:10px'/>"), style);
}
