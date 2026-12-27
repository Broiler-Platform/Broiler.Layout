using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.InlineTestBlock;

namespace Broiler.Layout.Tests;

/// <summary>
/// A line that runs from right to left starts at its right edge, with its indent, its words and the boxes
/// placed on it whole, and what it has no room for sticks out at its left (CSS 2.1 §16.1, CSS Text 3 §7.1).
/// </summary>
/// <remarks>
/// <para>
/// The words of such a line were mirrored between the left of the first and the right of the last of them.
/// Inline-blocks stayed where the flow had put them, from left to right: on a word, or at the wrong end of the
/// line. An indent stayed at the left of the line, and a word too long for it stuck out at the right.
/// </para>
/// <para>
/// Each number is how far a word or a box starts from the left of its block, measured in Chromium 159 on the
/// same content in a font like the one here, with 8px characters. Lines are apart by a bar. In the contents,
/// <c>*</c> is an inline-block and <c>@</c> an absolutely positioned box, both 20px wide. The blocks are 151px
/// wide where a test gives no other width.
/// </para>
/// </remarks>
public sealed class RightToLeftLineTests
{
    private const string RightToLeft = "direction:rtl;";

    /// <summary>
    /// In the first, the inline-block was 83px along, on "בב". In the second it is what the line starts with,
    /// and was at its left.
    /// </summary>
    [Theory]
    [InlineData("אא * בב גג", "135 83 59", "107")]
    [InlineData("* אא בב", "107 83", "131")]
    [InlineData("אא בב *", "135 111", "83")]
    [InlineData("אא*בב", "135 99", "115")]
    [InlineData("אא <b>* בב</b> גג", "135 83 59", "107")]
    [InlineData("* אא * בב *", "107 55", "131 79 27")]
    public void Inline_Blocks_Are_Mirrored_With_The_Words(string content, string words, string boxes) =>
        AssertLine(words, boxes, content);

    [Theory]
    [InlineData("left", "אא * בב גג", "76 24 0", "48")]
    [InlineData("left", "* אא בב", "24 0", "48")]
    [InlineData("left", "אא בב *", "52 28", "0")]
    [InlineData("end", "* אא בב", "24 0", "48")]
    [InlineData("right", "* אא בב", "107 83", "131")]
    [InlineData("center", "אא * בב גג", "105.5 53.5 29.5", "77.5")]
    [InlineData("center", "* אא בב", "65.5 41.5", "89.5")]
    [InlineData("center", "אא בב *", "93.5 69.5", "41.5")]
    [InlineData("justify;text-align-last:justify", "אא * בב גג", "135 43.7 0", "87.3")]
    [InlineData("justify;text-align-last:justify", "* אא בב", "65.5 0", "131")]
    [InlineData("justify;text-align-last:justify", "אא בב *", "135 69.5", "0")]
    [InlineData("justify", "אא * בב גג ההההה וו", "135 77.5 50.8 0 | 135", "104.3")]
    [InlineData("justify", "* אא בב גג ההההה וו", "104.3 77.5 50.8 0 | 135", "131")]
    [InlineData("justify", "אא בב גג דד * ההההה", "135 102.3 69.5 36.8 | 111", "0")]
    [InlineData("justify", "אא*בב גג דד הההה וו", "135 99 71.3 43.7 0 | 135", "115")]
    [InlineData("justify", "** אא בב גגג ההההה", "76.7 42.3 0 | 111", "131 111")]
    public void They_Are_On_An_Aligned_Line_Too(string textAlign, string content, string words, string boxes) =>
        AssertLine(words, boxes, content, "text-align:" + textAlign);

    /// <summary>A line of nothing but boxes, 30, 20 and 10px wide, was not mirrored at all.</summary>
    [Theory]
    [InlineData("right", 121, 93, 75)]
    [InlineData("left", 46, 18, 0)]
    [InlineData("center", 83.5, 55.5, 37.5)]
    [InlineData("justify;text-align-last:justify", 121, 55.5, 0)]
    public void Inline_Blocks_With_No_Words_Are_Mirrored(string textAlign, double first, double second, double third)
    {
        const string Box = "display:inline-block;height:10px;width:";
        var block = new InlineTestBlock(
            $"<a style='{Box}30px'/> <b style='{Box}20px'/> <i style='{Box}10px'/>", RightToLeft + "text-align:" + textAlign);

        block.AssertLeftsOf("a", Number(first));
        block.AssertLeftsOf("b", Number(second));
        block.AssertLeftsOf("i", Number(third));
    }

    [Theory]
    [InlineData("inline-flex")]
    [InlineData("inline-grid")]
    [InlineData("inline-table")]
    public void So_Is_Every_Box_Placed_On_The_Line_Whole(string display) =>
        AssertLine("135 83 59", "107", $"אא <u style='display:{display};width:20px;height:10px'/> בב גג");

    /// <summary>An image is, with 5px of margin on its left, or 3px of padding on its right as well.</summary>
    [Theory]
    [InlineData("<img style='width:20px;height:10px;margin-left:5px'/>אא בב", "131 110 86")]
    [InlineData("אא <img style='width:20px;height:10px;margin-left:5px;padding-right:3px'/> בב", "135 104 75")]
    public void So_Is_An_Image_With_Its_Margins(string content, string lefts) =>
        AssertLefts(lefts, content, RightToLeft);

    /// <summary>
    /// The indent was left of the line's end, or out of the line there where it is negative. Only the first
    /// line has it.
    /// </summary>
    [Theory]
    [InlineData("right", "20px", "אא בב", "115 91")]
    [InlineData("left", "20px", "אא בב", "24 0")]
    [InlineData("center", "20px", "אא בב", "69.5 45.5")]
    [InlineData("justify;text-align-last:justify", "20px", "אא בב", "115 0")]
    [InlineData("right", "-20px", "אא בב", "155 131")]
    [InlineData("left", "-20px", "אא בב", "24 0")]
    [InlineData("center", "-20px", "אא בב", "89.5 65.5")]
    [InlineData("right", "20px", "אאאא בבבב גגגג דדדד הההה", "99 59 19 | 119 79")]
    [InlineData("center", "20px", "אאאא בבבב גגגג דדדד הההה", "89.5 49.5 9.5 | 79.5 39.5")]
    [InlineData("justify", "20px", "אאאא בבבב גגגג דדדד הההה", "99 49.5 0 | 119 79")]
    public void The_Indent_Is_At_The_Right(string textAlign, string indent, string content, string words) =>
        AssertLefts(words, content, $"{RightToLeft}text-align:{textAlign};text-indent:{indent}");

    [Fact]
    public void An_Inline_Block_Comes_After_The_Indent() => AssertLine("87 63", "111", "* אא בב", "text-indent:20px");

    /// <summary>
    /// A word of 96px starts at the right edge of a line of 80px, or at the indent, however the line is aligned.
    /// </summary>
    [Theory]
    [InlineData("text-align:right", "אאאאאאאאאאאא", "-16")]
    [InlineData("text-align:left", "אאאאאאאאאאאא", "-16")]
    [InlineData("text-align:center", "אאאאאאאאאאאא", "-16")]
    [InlineData("text-align:justify;text-align-last:justify", "אאאאאאאאאאאא", "-16")]
    [InlineData("text-indent:20px", "אאאאאאאאאאאא", "-36")]
    [InlineData("", "אא אאאאאאאאאאאא בב", "64 | -16 | 64")]
    [InlineData("white-space:nowrap", "אאאא בבבב גגגג", "48 8 -32")]
    public void What_Overflows_The_Line_Does_So_At_The_Left(string style, string content, string words) =>
        AssertLefts(words, content, RightToLeft + style, 80);

    [Fact]
    public void So_Do_Inline_Blocks()
    {
        AssertLine("", "-20", "<u style='display:inline-block;width:100px;height:10px'/>", width: 80);
        AssertLine("48 -20", "20", "אאאא * בבבב", "text-align:center;white-space:nowrap", 80);
    }

    /// <summary>
    /// Spaces that <c>pre-wrap</c> keeps where a line of 60px wraps hang past its left: those after "בב" are at
    /// 12, 4, -4 and -12px, and those after the inline-block at 8, 0 and -8px.
    /// </summary>
    [Theory]
    [InlineData("אא בב    גגגגג", "44 20 | 20", "", "36 12 4 -4 -12")]
    [InlineData("אא *   גגגגג", "44 | 20", "16", "36 8 0 -8")]
    public void Kept_Spaces_Hang_Past_The_Left(string content, string words, string boxes, string spaces)
    {
        var block = AssertLine(words, boxes, content, "white-space:pre-wrap", 60);

        Assert.Equal(spaces, string.Join(' ', block.Block.LineBoxes[0].Words
            .Where(word => word.IsSpaces).Select(word => Number(word.Left - block.Block.ClientLeft))));
    }

    /// <summary>
    /// What is in an inline-block moves with it, down to an inline-block in the inline-block, and runs the way it
    /// does there: "bb cc" from left to right.
    /// </summary>
    [Theory]
    [InlineData("אא <u>בב גג</u> דד", "", "135 63", "87", "111 87")]
    [InlineData("אא <u>בב גג</u> דד", "text-align:center", "103.5 31.5", "55.5", "79.5 55.5")]
    [InlineData("<u>בב גג</u> אא", "", "87", "111", "135 111")]
    [InlineData("אא <u style='direction:ltr'>bb cc</u> דד", "", "135 63", "87", "87 111")]
    [InlineData("אא <u style='padding:0 3px 0 7px'>ב <i style='display:inline-block;padding:0 2px'>גג</i> ד</u> ה", "", "135 49", "65", "116 90 72")]
    public void What_Is_In_An_Inline_Block_Moves_With_It(string content, string style, string words, string box, string inside)
    {
        var block = new InlineTestBlock(content, RightToLeft + style, prepare: block => block.Element("u").Display = "inline-block");

        block.AssertLefts(words);
        block.AssertLeftsOf("u", box);
        Assert.Equal(inside, string.Join(' ', WordsIn(block.Element("u")).Select(word => Number(word.Left - block.Block.ClientLeft))));
    }

    /// <summary>
    /// 5px of margin are left and 11px right of the box, which is 26px wide with 2px of padding on its left and 4px on
    /// its right.
    /// </summary>
    [Theory]
    [InlineData("right", "אא * בב", "135 61", "90")]
    [InlineData("right", "* אא בב", "85 61", "114")]
    [InlineData("right", "אא בב *", "135 111", "66")]
    [InlineData("left", "* אא בב", "24 0", "53")]
    [InlineData("left", "אא בב *", "74 50", "5")]
    [InlineData("center", "* אא בב", "54.5 30.5", "83.5")]
    [InlineData("center", "אא בב *", "104.5 80.5", "35.5")]
    public void Margins_Stay_On_Their_Sides(string textAlign, string content, string words, string boxes) =>
        AssertLine(words, boxes, content.Replace("*",
            "<u style='display:inline-block;width:20px;height:10px;margin:0 11px 0 5px;padding:0 4px 0 2px'/>"), "text-align:" + textAlign);

    /// <summary>
    /// The right side of an element comes first on the line, here with 9px of padding or margin, and its left side
    /// last, with 4px. They were counted the other way round, and at the ends of the line not at all: in the first,
    /// the words were at 135, 102 and 78px. The last one was right.
    /// </summary>
    [Theory]
    [InlineData("right", "padding", "<b>אא</b> בב גג", "126 98 74", 122, 29)]
    [InlineData("right", "padding", "אא <b>בב</b> גג", "135 102 74", 98, 29)]
    [InlineData("right", "padding", "אא בב <b>גג</b>", "135 111 78", 74, 29)]
    [InlineData("left", "padding", "<b>אא</b> בב גג", "52 24 0", 48, 29)]
    [InlineData("left", "padding", "אא בב <b>גג</b>", "61 37 4", 0, 29)]
    [InlineData("center", "padding", "<b>אא</b> בב גג", "89 61 37", 85, 29)]
    [InlineData("center", "padding", "אא בב <b>גג</b>", "98 74 41", 37, 29)]
    [InlineData("right", "margin", "<b>אא</b> בב גג", "126 98 74", 126, 16)]
    [InlineData("right", "padding", "<b>אא בב גג</b>", "126 102 78", 74, 77)]
    public void The_Right_Side_Of_An_Element_Comes_First(
        string textAlign, string edge, string content, string words, double left, double width)
    {
        var block = new InlineTestBlock(content.Replace("<b>", $"<b style='{edge}:0 9px 0 4px'>"), $"{RightToLeft}text-align:{textAlign}");

        block.AssertLefts(words);
        Assert.Equal((left, width), block.RectangleOf("b"));
    }

    /// <summary>
    /// An element on three lines of 100px has its right side on the first and its left side on the last. It was
    /// painted with the left one on the first line, over "אאא", and the right one on the last.
    /// </summary>
    [Fact]
    public void An_Element_On_Several_Lines_Starts_With_Its_Right_Side()
    {
        var block = new InlineTestBlock("אאא <b style='padding:0 9px 0 4px'>בבבב גגגג דדדד הההה וווו</b> זז", RightToLeft, 100);

        block.AssertLefts("76 27 | 68 28 | 68 28 0");
        Assert.Equal([(27, 41), (28, 72), (24, 76)],
            block.Element("b").Rectangles.Values.Select(rectangle => (rectangle.X - block.Block.ClientLeft, (double)rectangle.Width)));
    }

    /// <summary>
    /// An element that begins with an empty one goes to the next line of 60px with it, and starts there with its
    /// right side.
    /// </summary>
    [Fact]
    public void An_Element_That_Wraps_Starts_With_Its_Right_Side()
    {
        var block = new InlineTestBlock("אאאא <b style='padding:0 9px 0 4px'><s style='padding:0 2px'/>בבבב</b> גג", RightToLeft, 60);

        block.AssertLefts("28 | 15 | 44");
        Assert.Equal((11, 49), block.RectangleOf("b"));
        Assert.Equal((47, 4), block.RectangleOf("s"));
    }

    /// <summary>So does one that begins a line after a &lt;br&gt;, in an inline-block 45px wide.</summary>
    [Fact]
    public void So_Does_One_After_A_Line_Break()
    {
        var block = new InlineTestBlock(
            "<u>אאאא<br style='display:block'/><b style='padding:0 9px 0 4px'>בב</b> ג</u>", RightToLeft,
            prepare: block => block.Element("u").Display = "inline-block");

        Assert.Equal([119, 126, 106], WordsIn(block.Element("u")).Where(word => !word.IsLineBreak).Select(word => word.Left - block.Block.ClientLeft));
    }

    /// <summary>
    /// So what has to fit on a line with the first word of an element is the padding on its right, and with the
    /// last word that on its left, 20px here. In the third, "בב" is part of the word that "אאא" starts, and both go to
    /// the next line, as does the word in the fourth, with the element in its middle. The two after that do not wrap in
    /// the element, and the last two are an inline-block with a margin.
    /// </summary>
    [Theory]
    [InlineData("<b style='padding:0 0 0 20px'>אא בבב</b>", 50, "34 | 26")]
    [InlineData("ד אאא<b style='padding:0 0 0 20px'>בב גג</b>", 70, "62 30 14 | 54")]
    [InlineData("ד אאא<b style='padding:0 20px 0 0'>בב</b>", 70, "62 | 46 10")]
    [InlineData("ד אאא<b style='padding:0 0 0 20px'>ב</b>גג", 70, "62 | 46 38 2")]
    [InlineData("אא <b style='white-space:nowrap;padding:0 0 0 20px'>בב גג </b>", 70, "54 | 54 30")]
    [InlineData("אא <b style='white-space:nowrap;padding:0 0 0 20px'>בב</b><i>גג</i> דד", 70, "54 | 54 18 | 54")]
    [InlineData("אאא <u style='display:inline-block;width:20px;height:10px;margin:0 20px 0 0'/> ב", 70, "46 | 14")]
    [InlineData("אאא <u style='display:inline-block;width:20px;height:10px;margin:0 0 0 20px'/> ב", 70, "46 | 14")]
    public void The_Sides_Have_To_Fit_Where_They_Are(string content, int width, string words) =>
        AssertLefts(words, content, RightToLeft, width);

    /// <summary>
    /// A float with <c>width: min-content</c> is as wide as "בבבג" with the padding that is between the two, and no
    /// wider: its element has 20px on its left or on its right. It was measured as from left to right, 44 and 52px.
    /// </summary>
    [Theory]
    [InlineData("0 0 0 20px", 52)]
    [InlineData("0 20px 0 0", 44)]
    public void They_Count_In_Min_Content_Where_They_Are(string padding, double width) =>
        Assert.Equal(width, new InlineTestBlock(
            $"<u style='display:block;float:left;width:min-content'><b style='padding:{padding}'>אאא בבב</b>ג</u>", RightToLeft)
            .Element("u").Size.Width, 0.01);

    /// <summary>
    /// Control, which passes before and after: a 115px float after a 20px inline-block is beside it on the line where
    /// both fit with its margins, and below the line where they do not.
    /// </summary>
    [Theory]
    [InlineData("0 10px 0 5px", 0)]
    [InlineData("0 20px 0 0", 20)]
    [InlineData("0 0 0 20px", 20)]
    public void Control_A_Float_After_An_Inline_Block_Leaves_Room_For_Its_Margins(string margin, double top)
    {
        var block = new InlineTestBlock(
            $"<u style='display:inline-block;width:20px;height:10px;margin:{margin}'/><i style='display:block;float:left;width:115px;height:10px'/>",
            RightToLeft);

        Assert.Equal(top, block.Element("i").Location.Y - block.Block.ClientTop, 0.01);
    }

    /// <summary>
    /// A positioned box with neither <c>left</c> nor <c>right</c> is where it would be in the flow (CSS 2.1
    /// §10.3.7): left of what comes before it, inline-blocks as well as words.
    /// </summary>
    [Theory]
    [InlineData("אא @* בב", "", "107")]
    [InlineData("אא *@ בב", "", "87")]
    [InlineData("אא * @בב", "", "79")]
    [InlineData("אא * @", "", "87")]
    [InlineData("@* אא", "", "131")]
    [InlineData("*@ אא", "", "111")]
    [InlineData("* אא @", "", "87")]
    [InlineData("אא * @בב", "text-align:left", "-4")]
    [InlineData("@* אא בב", "text-align:left", "48")]
    [InlineData("אא * @בב", "text-align:center", "37.5")]
    [InlineData("אא בב *@", "text-align:center", "21.5")]
    [InlineData("@* אא בב", "text-align:justify;text-align-last:justify", "131")]
    [InlineData("אא * @בב", "text-align:justify;text-align-last:justify", "-4")]
    [InlineData("@אא בב", "text-indent:20px", "111")]
    [InlineData("אא @בב", "text-indent:20px", "87")]
    [InlineData("אא* @", "text-indent:-20px", "115")]
    public void A_Positioned_Box_Is_At_Its_Place_Among_Them(string content, string style, string left) =>
        new InlineTestBlock(content.Replace("*", InlineBlock).Replace("@", "<s style='position:absolute;width:20px;height:10px'/>"),
            RightToLeft + style).AssertLeftsOf("s", left);

    /// <summary>
    /// An element that holds only a &lt;br&gt; is where it opens on its line, 16px in from the right, and with it what is
    /// positioned in it: a 10px box at its left, or at its right.
    /// </summary>
    [Theory]
    [InlineData("left:0", 84)]
    [InlineData("right:0", 74)]
    public void So_Is_One_In_An_Element_With_Nothing_But_A_Line_Break(string side, double left)
    {
        var block = new InlineTestBlock(
            $"<u>אא<b style='position:relative'><br style='display:block'/><s style='position:absolute;{side};top:0;width:10px;height:10px'/></b>בב</u>",
            RightToLeft, 100, block => block.Element("u").Display = "inline-block");

        Assert.Equal(left, block.Element("s").Location.X - block.Block.ClientLeft, 0.01);
    }

    /// <summary>An empty element with 2px of padding on its left and 6px on its right keeps to what it is next to.</summary>
    [Theory]
    [InlineData("אא ~* בב", "135 75", "99", 119)]
    [InlineData("אא * ~", "135", "107", 99)]
    public void An_Empty_Element_Is_Beside_The_Inline_Block(string content, string words, string boxes, double left)
    {
        var block = AssertLine(words, boxes, content.Replace("~", "<s style='padding:0 6px 0 2px'/>"));

        Assert.Equal((left, 8.0), block.RectangleOf("s"));
    }

    /// <summary>Beside a 30px float at the right the line starts at the float, and its second line at the edge of the block.</summary>
    [Theory]
    [InlineData("right", "right", "105 53 5 | 111 79", "77")]
    [InlineData("left", "right", "135 83 35 | 111 79", "107")]
    [InlineData("right", "left", "100 48 0 | 32 0", "72")]
    [InlineData("left", "left", "130 78 30 | 32 0", "102")]
    [InlineData("right", "center", "102.5 50.5 2.5 | 71.5 39.5", "74.5")]
    [InlineData("left", "center", "132.5 80.5 32.5 | 71.5 39.5", "104.5")]
    [InlineData("right", "justify", "105 49.7 0 | 111 79", "75.3")]
    [InlineData("left", "justify", "135 79.7 30 | 111 79", "105.3")]
    public void The_Line_Is_Mirrored_Between_The_Floats_Beside_It(string side, string textAlign, string words, string boxes) =>
        AssertLine(words, boxes,
            $"<i style='display:block;float:{side};width:30px;height:20px'/>אא * בב גגגגג ההההה ווו", "text-align:" + textAlign);

    /// <summary>A float that comes after "בב" takes its 30px from the line as well.</summary>
    [Theory]
    [InlineData("left", "", "135 83 59", "107")]
    [InlineData("right", "", "105 53 29", "77")]
    [InlineData("left", "text-align:center", "120.5 68.5 44.5", "92.5")]
    [InlineData("right", "text-align:center", "90.5 38.5 14.5", "62.5")]
    [InlineData("left", "text-align:left", "106 54 30", "78")]
    [InlineData("right", "text-align:left", "76 24 0", "48")]
    [InlineData("left", "text-indent:12px", "123 71 47", "95")]
    [InlineData("right", "text-indent:12px", "93 41 17", "65")]
    public void So_Is_One_That_A_Float_Comes_On(string side, string style, string words, string boxes) =>
        AssertLine(words, boxes, $"אא * בב<i style='display:block;float:{side};width:30px;height:20px'/> גג", style);

    /// <summary>
    /// A 40px line is beside a 40px wide float at the left and the 60px one below it, and ends at the wider one.
    /// </summary>
    [Theory]
    [InlineData("left", "84 60")]
    [InlineData("center", "109.5 85.5")]
    [InlineData("justify;text-align-last:justify", "135 60")]
    public void It_Ends_At_The_Widest_Float_Beside_Its_Height(string textAlign, string words) =>
        AssertLefts(words, "<i style='display:block;float:left;width:40px;height:20px'/><s style='display:block;float:left;clear:left;width:60px;height:20px'/>"
            + "<b style='line-height:40px'>אא בב</b>", RightToLeft + "text-align:" + textAlign);

    /// <summary>
    /// A float in an element fits beside what comes before it with the element's right padding, and with the left one
    /// only where the element ends with it, on a line of 120px. It went by the other one each: the float was below its
    /// line where it is beside it here, and beside it where it is below.
    /// </summary>
    [Theory]
    [InlineData("0 0 0 20px", "אאאאא<i style='width:65px'/> גג", 0)]
    [InlineData("0 20px 0 0", "אאאאא<i style='width:65px'/> גג", 20)]
    [InlineData("0 0 0 20px", "אאאאאאאאאא בבבבב<i style='width:75px'/>", 40)]
    [InlineData("0 20px 0 0", "אאאאאאאאאא בבבבב<i style='width:75px'/>", 20)]
    public void A_Float_In_An_Element_Has_To_Fit_With_The_Sides_Beside_It(string padding, string content, double top)
    {
        var block = new InlineTestBlock(
            $"<b style='padding:{padding}'>{content.Replace("<i style='", "<i style='display:block;float:left;height:10px;")}</b>", RightToLeft, 120);

        Assert.Equal(top, block.Element("i").Location.Y - block.Block.ClientTop, 0.01);
    }

    /// <summary>
    /// "אאא", which does not wrap, has to fit beside a 55px float together with "בב", which it runs into, and with the
    /// right side of the element around that. With 20px of padding there, a line of 100px goes below the float.
    /// </summary>
    [Theory]
    [InlineData("0 0 0 20px", "21 5 | 84")]
    [InlineData("0 20px 0 0", "76 40 16")]
    public void Text_That_Does_Not_Wrap_Has_To_Fit_Beside_A_Float_With_What_It_Runs_Into(string padding, string words) =>
        AssertLefts(words, "<i style='display:block;float:right;width:55px;height:20px'/><b style='white-space:nowrap'>אאא</b>"
            + $"<s style='padding:{padding}'>בב גג</s>", RightToLeft, 100);

    /// <summary>
    /// A line that does not wrap stays beside a float at its end, and sticks out over it and at the left of the block.
    /// </summary>
    [Fact]
    public void A_Line_That_Does_Not_Wrap_Starts_At_The_Right_Beside_A_Float_At_The_Left() =>
        AssertLefts("84 60 36 12 -12", "<i style='display:block;float:left;width:30px;height:20px'/>אא בב גג דד הה",
            RightToLeft + "white-space:nowrap", 100);

    /// <summary>
    /// Control, which passes before and after: the 40px line of the first word is beside a second, wider float further
    /// down, which the flow does not go by when it puts the other word on it. Chromium has that on the next line. The
    /// line stays in its block for that, however it is aligned, and is over the second float.
    /// </summary>
    [Theory]
    [InlineData("right")]
    [InlineData("left")]
    [InlineData("center")]
    [InlineData("justify;text-align-last:justify")]
    public void Control_A_Line_That_Should_Have_Wrapped_Stays_In_Its_Block(string textAlign) =>
        AssertLefts("88 0", "<i style='display:block;float:right;width:40px;height:20px'/><s style='display:block;float:right;clear:right;width:60px;height:20px'/>"
            + "<b style='line-height:40px'>א</b> בבבבבבבבבב", RightToLeft + "text-align:" + textAlign);

    /// <summary>
    /// Control, which passes before and after: an empty element that has no room beside a float at the right sticks out
    /// at the left of the block, and moves no word onto the float.
    /// </summary>
    [Fact]
    public void Control_An_Empty_Element_Without_Room_Beside_A_Float_Sticks_Out()
    {
        var block = new InlineTestBlock(
            "<i style='display:block;float:right;width:30px;height:20px'/>אאאאא בבבבבבב <s style='padding:0 5px'/>", RightToLeft, 135);

        block.AssertLefts("65 1");
        Assert.Equal((-9, 10), block.RectangleOf("s"));
    }

    /// <summary>
    /// A line that goes below a 100px float, as what it starts with does not fit beside it, starts at the right edge
    /// like any other: a word of 80px, or an inline-block as wide.
    /// </summary>
    [Theory]
    [InlineData("left", "אאאאאאאאאא", "71", "")]
    [InlineData("left", "<u style='display:inline-block;width:80px;height:10px'/> אא", "47", "71")]
    [InlineData("right", "<u style='display:inline-block;width:80px;height:10px'/> אא", "47", "71")]
    public void A_Line_That_Goes_Below_A_Float_Starts_At_The_Right(string side, string content, string words, string boxes) =>
        AssertLine(words, boxes, $"<i style='display:block;float:{side};width:100px;height:20px'/>{content}");

    /// <summary>With <c>unicode-bidi: plaintext</c> the text on the line says which way it runs.</summary>
    [Theory]
    [InlineData("ltr", "אא * בב", "135 83", "107")]
    [InlineData("rtl", "aa * bb", "0 52", "24")]
    [InlineData("ltr", "<b style='padding:0 9px 0 4px'>אא</b> בב", "126 98", "")]
    public void A_Plaintext_Line_Runs_The_Way_Of_Its_Text(string direction, string content, string words, string boxes)
    {
        var block = new InlineTestBlock(content.Replace("*", InlineBlock), $"direction:{direction};unicode-bidi:plaintext");

        block.AssertLefts(words);
        block.AssertLeftsOf("u", boxes);
    }

    /// <summary>
    /// Vertical text is laid out on its side and then turned: from right to left it runs from the bottom of its 100px
    /// up. The numbers are how far the words and the inline-block are from the top.
    /// </summary>
    [Fact]
    public void Vertical_Text_Is_Mirrored_Too()
    {
        var block = new InlineTestBlock("אא <u style='display:inline-block;width:20px;height:20px'/> בב גג",
            RightToLeft + "writing-mode:vertical-rl;height:100px");

        Assert.Equal([84, 32, 8], WordsIn(block.Block).Select(word => word.Top - block.Block.ClientTop));
        Assert.Equal(56, block.Element("u").Location.Y - block.Block.ClientTop);
    }

    /// <summary>
    /// Control, which passes before and after: the items of a flex column are on lines that are not mirrored.
    /// <c>align-items</c> has this one at the right, with 4px of padding on its left and 9px on its right.
    /// </summary>
    [Fact]
    public void Control_The_Lines_Of_A_Flex_Column_Are_Not_Mirrored()
    {
        var block = new InlineTestBlock("<b style='display:block;padding:0 9px 0 4px'>אא</b>",
            RightToLeft + "display:flex;flex-direction:column;align-items:flex-start");

        block.AssertLeftsOf("b", "122");
        Assert.Equal(126, WordsIn(block.Block).Single().Left - block.Block.ClientLeft);
    }

    /// <summary>Laid out again, as when a window is resized, everything is where it was.</summary>
    [Fact]
    public void Lines_Laid_Out_Again_Are_The_Same()
    {
        var block = AssertLine("99 39 | 95 71 39", "71", "אאא * בבב גגגגגגג דד ההה", "text-indent:28px");
        block.Layout();

        block.AssertLefts("99 39 | 95 71 39");
        block.AssertLeftsOf("u", "71");
    }

    /// <summary>
    /// Whatever is on it, a right-to-left line is the mirror image of the same line from left to right with the sides
    /// changed over. The letters of that one are Latin, as Hebrew ones run from right to left on it as well.
    /// </summary>
    [Theory]
    [InlineData("אאא <b style='padding:0 7px 0 2px'>* בב <i>גגג דד</i></b> <s style='padding-left:5px'/>ההה * ווווו זז", "text-indent:12px")]
    [InlineData("* אא <b style='margin:0 6px 0 1px'>בבבב*<i style='padding-right:3px'>ג</i></b> דדדד הה * ווו", "text-align:center")]
    [InlineData("אא <b style='padding-left:9px'><s style='padding:0 1px 0 4px'/>* ב</b>גגג <i style='margin-right:8px'>דד</i> הההה *", "text-align:left;text-indent:-9px")]
    [InlineData("<b style='padding:0 2px 0 8px'>אא * בבב</b> גג דדדדד <i style='padding:0 5px'>* ה</i> וווו ז חחח", "text-align:justify;text-indent:5px")]
    [InlineData("אא  * <b style='padding-right:6px'>בב   גגג</b> *  דדדד  הה", "white-space:pre-wrap;padding:0 3px 0 11px")]
    [InlineData("אאאא * בב<b style='margin:0 4px 0 1px'> גגגג <s style='padding:0 1px 0 4px'/> דדד</b> * ה<i style='padding-left:6px'> וווו</i>", "")]
    [InlineData("אאאא <b style='position:relative;border-left-width:3px;border-left-style:solid;border-right-width:7px;border-right-style:solid'>בבבב * גגגג<a style='position:absolute;left:0;top:0;width:10px;height:10px'/></b>", "")]
    [InlineData("אאאא <b style='position:relative;border-left-width:3px;border-left-style:solid;border-right-width:7px;border-right-style:solid'>בבבב * גגגג<a style='position:absolute;right:0;top:0;width:10px;height:10px'/></b>", "")]
    public void It_Is_The_Mirror_Image_Of_A_Left_To_Right_Line(string content, string style)
    {
        var line = new InlineTestBlock(content.Replace("*", InlineBlock), RightToLeft + style, 100);
        var image = new InlineTestBlock(InLatinLetters(ChangeSides(content)).Replace("*", InlineBlock), ChangeSides(style), 100);

        double Mirrored(double left, double width) => 100 - left - width;

        Assert.True(image.Block.LineBoxes.Count > 1);
        Assert.Equal(
            WordsIn(image.Block).Select(word => Number(Mirrored(word.Left - image.Block.ClientLeft, word.Width))),
            WordsIn(line.Block).Select(word => Number(word.Left - line.Block.ClientLeft)));
        Assert.Equal(
            RectanglesIn(image.Block).Select(rectangle => (Number(Mirrored(rectangle.X - image.Block.ClientLeft, rectangle.Width)), Number(rectangle.Width))),
            RectanglesIn(line.Block).Select(rectangle => (Number(rectangle.X - line.Block.ClientLeft), Number(rectangle.Width))));
        Assert.Equal(
            image.LeftsOf("u").Split(' ').Select(left => Number(Mirrored(double.Parse(left, Invariant), 20))),
            line.LeftsOf("u").Split(' '));
        Assert.Equal(
            PositionedIn(image.Block).Select(box => Number(Mirrored(box.Location.X - image.Block.ClientLeft, box.Size.Width))),
            PositionedIn(line.Block).Select(box => Number(box.Location.X - line.Block.ClientLeft)));
    }

    private static readonly IFormatProvider Invariant = CultureInfo.InvariantCulture;

    private const string InlineBlock = "<u style='display:inline-block;width:20px;height:10px'/>";

    private static InlineTestBlock AssertLine(string words, string boxes, string content, string style = "", int width = 151)
    {
        var block = new InlineTestBlock(content.Replace("*", InlineBlock), RightToLeft + style, width);

        block.AssertLefts(words);
        block.AssertLeftsOf("u", boxes);
        return block;
    }

    private static IEnumerable<CssRect> WordsIn(CssBox box) =>
        box.Words.Concat(box.Boxes.SelectMany(WordsIn));

    private static IEnumerable<RectangleF> RectanglesIn(CssBox box) =>
        box.Boxes.SelectMany(child => RectanglesIn(child).Concat(child.Rectangles.Values));

    private static IEnumerable<CssBox> PositionedIn(CssBox box) =>
        box.Boxes.SelectMany(child => PositionedIn(child).Concat(child.Position == "absolute" ? [child] : []));

    private static string Number(double value) => value.ToString("0.##", Invariant);

    private static string InLatinLetters(string markup) => Regex.Replace(markup, "[א-ת]", "x");

    /// <summary>Takes the left for the right and the right for the left in the declarations of <paramref name="markup"/>.</summary>
    private static string ChangeSides(string markup)
    {
        markup = Regex.Replace(markup, "left|right", side => side.Value == "left" ? "right" : "left");
        return Regex.Replace(markup, @":0 (\d+px) 0 (\d+px)", ":0 $2 0 $1");
    }
}
