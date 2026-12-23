namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Text 3 §text-align-last: a line that ends in a forced break is aligned as the last line of its block
/// is. In justified text both are at their start, and not stretched.
/// </summary>
/// <remarks>
/// <para>
/// Only the last line was. Before a break, the second word of "aa bb" stood at the end of its line, 135px
/// along. The text around a <c>&lt;br&gt;</c> in an ordinary block or a table cell was right, as Broiler.HTML
/// puts it in blocks of its own.
/// </para>
/// <para>
/// A break is a bar in the contents here, and each is laid out four times: with a <c>&lt;br&gt;</c> for it in
/// an inline-block and in a flex item, and with a newline that <c>pre-line</c> and <c>pre-wrap</c> keep.
/// </para>
/// <para>
/// Each number is how far a word starts from the left of its block, measured in Chromium 159 on the same
/// content in a font like the one here, with 8px characters. Lines are apart by a bar. The blocks are 151px
/// wide.
/// </para>
/// </remarks>
public sealed class ForcedBreakAlignmentTests
{
    private const string Justify = "text-align:justify;";
    private const string RightToLeft = "direction:rtl;";

    private const string InInlineBlock = "<br> in an inline-block", InFlexItem = "<br> in a flex item";
    private static readonly string[] Breaks = [InInlineBlock, InFlexItem, "pre-line", "pre-wrap"];

    /// <summary>
    /// The first row is what this was found with. A line that the text wraps from is stretched also where the
    /// one after it ends in a break, and an empty line or a break at the end changes nothing.
    /// </summary>
    [Theory]
    [InlineData("aa bb|cc dd eeeeee fff ggg", "", "0 24 | 0 31.7 63.3 127 | 0")]
    [InlineData("aa bb cc dd eeeeee ff gg|hh ii|jjj", "", "0 25.7 51.5 77.2 103 | 0 24 | 0 24 | 0")]
    [InlineData("|aa bb||cc dd|", "", "0 24 | 0 24")]
    [InlineData("אא בב|גג דד הההההה ווו זזז", RightToLeft, "135 111 | 135 103.3 39.7 0 | 127")]
    [InlineData("אא בב גג דד הההההה וו זז|חח טט|ייי", RightToLeft, "135 109.2 83.5 57.7 0 | 135 111 | 135 111 | 127")]
    public void A_Justified_Line_Before_A_Break_Is_At_Its_Start(string content, string style, string lefts) =>
        AssertLefts(lefts, content, Justify + style);

    /// <summary>
    /// <c>text-align-last</c> says where such a line is. The second line here, which the text wraps from, is
    /// stretched all the same.
    /// </summary>
    [Theory]
    [InlineData("start", "0 24 | 0 31.7 63.3 127 | 0", "135 111 | 135 103.3 39.7 0 | 127")]
    [InlineData("end", "111 135 | 0 31.7 63.3 127 | 127", "24 0 | 135 103.3 39.7 0 | 0")]
    [InlineData("left", "0 24 | 0 31.7 63.3 127 | 0", "24 0 | 135 103.3 39.7 0 | 0")]
    [InlineData("right", "111 135 | 0 31.7 63.3 127 | 127", "135 111 | 135 103.3 39.7 0 | 127")]
    [InlineData("center", "55.5 79.5 | 0 31.7 63.3 127 | 63.5", "79.5 55.5 | 135 103.3 39.7 0 | 63.5")]
    public void Text_Align_Last_Aligns_A_Line_Before_A_Break(string textAlignLast, string leftToRight, string rightToLeft)
    {
        AssertLefts(leftToRight, "aa bb|cc dd eeeeee fff ggg", $"{Justify}text-align-last:{textAlignLast}");
        AssertLefts(rightToLeft, "אא בב|גג דד הההההה ווו זזז", $"{Justify}{RightToLeft}text-align-last:{textAlignLast}");
    }

    /// <summary>So it does where the text is not justified. The first line went by <c>text-align</c>.</summary>
    [Theory]
    [InlineData("left", "right", "111 135 | 111 135", "135 111 | 135 111")]
    [InlineData("right", "left", "0 24 | 0 24", "24 0 | 24 0")]
    [InlineData("center", "right", "111 135 | 111 135", "135 111 | 135 111")]
    [InlineData("start", "end", "111 135 | 111 135", "24 0 | 24 0")]
    [InlineData("right", "start", "0 24 | 0 24", "135 111 | 135 111")]
    [InlineData("left", "justify", "0 135 | 0 135", "135 0 | 135 0")]
    public void Text_Align_Last_Aligns_It_Whatever_Text_Align_Is(
        string textAlign, string textAlignLast, string leftToRight, string rightToLeft)
    {
        string style = $"text-align:{textAlign};text-align-last:{textAlignLast};";

        AssertLefts(leftToRight, "aa bb|cc dd", style);
        AssertLefts(rightToLeft, "אא בב|גג דד", style + RightToLeft);
    }

    /// <summary>
    /// Controls, which pass before and after: these lines are to be stretched, or go by <c>text-align</c> as
    /// the others do. Chromium does not know <c>justify-all</c>, which is <c>justify</c> for all lines.
    /// </summary>
    [Theory]
    [InlineData("text-align:justify;text-align-last:justify", "0 135 | 0 71.5 143")]
    [InlineData("text-align:justify-all", "0 135 | 0 71.5 143")]
    [InlineData("text-align:center", "55.5 79.5 | 47.5 71.5 95.5")]
    [InlineData("text-align:right;text-align-last:auto", "111 135 | 95 119 143")]
    public void Control_Lines_That_Were_Right(string style, string lefts) => AssertLefts(lefts, "aa bb|cc dd e", style);

    /// <summary>The break can be in the elements on the line.</summary>
    [Theory]
    [InlineData("aa <b>bb|cc</b> dd", "0 24 | 0 24")]
    [InlineData("aa <b>bb <i>cc|dd</i> ee</b> ff", "0 24 48 | 0 24 48")]
    [InlineData("<b>aa bb|</b>cc dd", "0 24 | 0 24")]
    public void A_Break_In_An_Element_Ends_The_Line_Too(string content, string lefts) =>
        AssertLefts(lefts, content, Justify);

    /// <summary>
    /// So does a block among the text of an inline-block, before it and after what is in it. Neither of the
    /// first two lines was right.
    /// </summary>
    [Theory]
    [InlineData("", "0 24 | 0 24 | 0 24")]
    [InlineData("text-align-last:right", "111 135 | 111 135 | 111 135")]
    public void A_Block_Among_The_Text_Ends_The_Line_Too(string style, string lefts) =>
        new InlineTestBlock("<b>aa bb<s style='display:block'>cc dd</s>ee ff</b>", "display:inline-block;" + Justify + style)
            .AssertLefts(lefts);

    /// <summary>
    /// The spaces that <c>pre-wrap</c> keeps before a break, or at the end of the block, take their room on a
    /// line that is stretched, but no share. They hang past the end of one that the text wraps from, and did
    /// here: "bb" was 135px along. In the second row there is no room left with the space.
    /// </summary>
    [Theory]
    [InlineData("aa bb  |cc dd  ", "", "0 119 | 0 119")]
    [InlineData("aaaa bbbb cccc ddd |ee ff", "", "0 40 80 120 | 0 135")]
    [InlineData("אא בב  |גג דד  ", RightToLeft, "135 16 | 135 16")]
    public void Spaces_Kept_Before_A_Break_Take_Their_Room(string content, string style, string lefts) =>
        Lay("pre-wrap", content, Justify + "text-align-last:justify;" + style).AssertLefts(lefts);

    /// <summary>
    /// A line stays beside a float at its start, or at its end. A single word beside one at the right was in
    /// its place already.
    /// </summary>
    [Theory]
    [InlineData("left", "aa bb|cc dd", "", "30 54 | 0 24")]
    [InlineData("right", "aa bb|cc dd", "text-align-last:right", "81 105 | 111 135")]
    [InlineData("right", "aa bb|cc dd", "text-align-last:center", "40.5 64.5 | 55.5 79.5")]
    [InlineData("right", "אא בב|גג דד", RightToLeft, "105 81 | 135 111")]
    [InlineData("right", "אאא|בבב", RightToLeft, "97 | 127")]
    public void A_Line_Before_A_Break_Stays_Beside_A_Float(string side, string content, string style, string lefts) =>
        AssertLefts(lefts, $"<i style='display:block;float:{side};width:30px;height:20px'/>{content}", Justify + style);

    /// <summary>
    /// The last line of the text is not always the last its block has: an absolutely positioned box with
    /// words, as an image is one, begins a line after it where it has no room beside the text. The words were
    /// stretched, "bb" 67.5px and "cc" 135px along.
    /// </summary>
    [Fact]
    public void The_Last_Line_Of_The_Text_Is_Not_Stretched_Where_A_Positioned_Box_Begins_Another()
    {
        var block = new InlineTestBlock("aa bb cc<u/>", Justify, prepare: block =>
        {
            var box = block.Element("u");
            (box.Position, box.Text) = ("absolute", "xxxxxxxxxxxxxx".AsMemory());
            box.ParseToWords();
        });

        Assert.Equal(2, block.Block.LineBoxes.Count);
        Assert.Equal([0, 24, 48], block.Block.LineBoxes[0].Words.Select(word => word.Left - block.Block.ClientLeft));
    }

    /// <summary>
    /// A positioned box with neither <c>left</c> nor <c>right</c> is where it would be in the flow (CSS 2.1
    /// §10.3.7). Alone on a line before a break, or after one, it is where <c>text-align-last</c> has that
    /// line, and beside words it goes with them. The box is 20px wide, at the right of its place, and at the
    /// left of it in right-to-left text. It was right already on the last line.
    /// </summary>
    [Theory]
    [InlineData("*|xx yy", "", 0, 131)]
    [InlineData("*|xx yy", "text-align-last:left", 0, -20)]
    [InlineData("*|xx yy", "text-align-last:right", 151, 131)]
    [InlineData("*|xx yy", "text-align-last:center", 75.5, 55.5)]
    [InlineData("<b>*</b>|xx", "text-align-last:center", 75.5, 55.5)]
    [InlineData("xx yy|*|xx yy", "text-align-last:center", 75.5, 55.5)]
    [InlineData("xx yy|*", "text-align-last:center", 75.5, 55.5)]
    [InlineData("xx yy*|xx", "", 40, 91)]
    [InlineData("xx yy*|xx", "text-align-last:center", 95.5, 35.5)]
    public void A_Positioned_Box_Goes_With_Its_Line(string content, string style, double leftToRight, double rightToLeft)
    {
        AssertPositionedBox(leftToRight, content, Justify + style);
        AssertPositionedBox(rightToLeft, content, Justify + RightToLeft + style);
    }

    /// <summary>
    /// Text with no room beside a float goes below it, and leaves the box on a line above. That one goes by
    /// <c>text-align</c>, whether the text's own line ends in a break or is the last, where the box went by
    /// <c>text-align-last</c>. The float leaves 31px of the 151 at the right.
    /// </summary>
    [Theory]
    [InlineData("*xxxxxxxx|yy", "text-align:left;text-align-last:right", 120, 100)]
    [InlineData("*xxxxxxxx", "text-align:left;text-align-last:right", 120, 100)]
    [InlineData("*xxxxxxxx|yy", "text-align:justify;text-align-last:center", 120, 131)]
    [InlineData("*xxxxxxxx", "text-align:justify;text-align-last:center", 120, 131)]
    public void A_Positioned_Box_That_The_Text_Leaves_Goes_By_Text_Align(
        string content, string style, double leftToRight, double rightToLeft)
    {
        const string Float = "<i style='display:block;float:left;width:120px;height:20px'/>";

        AssertPositionedBox(leftToRight, Float + content, style);
        AssertPositionedBox(rightToLeft, Float + content, style + ";" + RightToLeft);
    }

    /// <summary>Laid out again, as when a window is resized, the lines are the same.</summary>
    [Fact]
    public void Lines_Laid_Out_Again_Are_The_Same() => Assert.All(Breaks, breaks =>
    {
        var block = Lay(breaks, "aa bb|cc dd eeeeee fff ggg", Justify);
        block.Layout();

        block.AssertLefts("0 24 | 0 31.7 63.3 127 | 0");
    });

    private static void AssertPositionedBox(double left, string content, string style) => Assert.All(Breaks, breaks =>
    {
        var block = Lay(breaks, content.Replace("*", "<u style='position:absolute;width:20px;height:10px'/>"), style);

        Assert.Equal(left, block.Element("u").Location.X - block.Block.ClientLeft, 0.1);
    });

    private static void AssertLefts(string lefts, string content, string style) =>
        Assert.All(Breaks, breaks => Lay(breaks, content, style).AssertLefts(lefts));

    private static InlineTestBlock Lay(string breaks, string content, string style) => breaks switch
    {
        InInlineBlock => new(content.Replace("|", "<br/>"), "display:inline-block;" + style),
        InFlexItem => new(content.Replace("|", "<br/>"), style, prepare: block => block.Block.ParentBox!.Display = "flex"),
        _ => new(content.Replace("|", "\n"), $"white-space:{breaks};{style}"),
    };
}
