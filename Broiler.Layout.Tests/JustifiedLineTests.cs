using static Broiler.Layout.Tests.InlineTestBlock;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Text 3 §7.3: a justified line takes in the room it has left at the spaces on it, the same amount at
/// each, on top of the width the space has.
/// </summary>
/// <remarks>
/// <para>
/// The room was divided by the number of words, one more than there are gaps between them, and the last gap
/// took what the others left. The words were set out anew for it, so that whatever else is on a line was
/// lost: that two words have no space between them, how wide their spaces are, the padding of the elements
/// around them, and the inline-blocks and floats beside them.
/// </para>
/// <para>
/// Each number is how far a word starts from the left of its block, measured in Chromium 159 on the same
/// content in a font like the one here, with 8px characters. Lines are apart by a bar. The blocks are
/// 151px wide where a test gives no other width.
/// </para>
/// </remarks>
public sealed class JustifiedLineTests
{
    private const string Justify = "text-align:justify;";

    /// <summary>
    /// On the first line, "bb", "cc" and "dd" were 23.8, 47.6 and 71.4px along, a gap of 7.8px after each
    /// word but the last, which had one of 15.6px before it.
    /// </summary>
    [Theory]
    [InlineData("aa bb cc dd eeeeee ff", "0 25.7 51.5 77.2 103 | 0")]
    [InlineData("aa bb cc dd eeeeee ff ggg hh iii jjjj kk l mm", "0 25.7 51.5 77.2 103 | 0 25.7 59.5 85.2 119 | 0 24 40")]
    [InlineData("aa <b>bb</b> cc <i>dd</i> eeeeee ff", "0 25.7 51.5 77.2 103 | 0")]
    [InlineData("aa <b>bb <i>cc</i> <u>dd</u></b> eeeeee ff", "0 25.7 51.5 77.2 103 | 0")]
    [InlineData("aa<b> bb </b>cc dd eeeeee ff", "0 25.8 51.5 77.2 103 | 0")]
    public void Each_Space_Takes_The_Same_Share(string content, string lefts) => AssertLefts(lefts, content, Justify);

    /// <summary>
    /// White space on both sides of the edge of an element is one space (§4.1.1), and takes one share.
    /// </summary>
    [Fact]
    public void Spaces_That_Collapse_Take_One_Share() =>
        AssertLefts("0 29.8 59.5 89.2 119 | 0", "aa <b> bb </b> cc dd eeee ff", Justify);

    /// <summary>
    /// The edge of an element inside a word and a hyphen are no place to widen a line at, though the engine
    /// splits the text there. "bbb" in the first was 6.2px after "aaa".
    /// </summary>
    [Theory]
    [InlineData("aaa<b>bbb</b> cc dd eeeee ff", "0 24 58.3 84.7 111 | 0")]
    [InlineData("aa<b>bb</b><i>cc</i> dd eeeeeee ff", "0 16 32 63.5 95 | 0")]
    [InlineData("aa-bb cc dd eeeeee ff", "0 24 50.3 76.7 103 | 0")]
    [InlineData("aa bb cc-dddddddd-ee fff ggg", "0 27.5 55 79 | 0 24 56")]
    public void Words_With_No_Space_Between_Them_Stay_Together(string content, string lefts) =>
        AssertLefts(lefts, content, Justify);

    /// <summary>
    /// <c>word-break: break-all</c> makes a word of every character, and 100px lines of them: only the
    /// space on the first is widened, and the second, which has none, is not.
    /// </summary>
    [Fact]
    public void Characters_A_Line_May_Break_Between_Stay_Together() =>
        AssertLefts("0 8 28 36 44 52 60 68 76 84 92 | 0 8 16 24 32 40 48 56 64 80 88",
            "aa bbbbbbbbbbbbbbbbbb cc", Justify + "word-break:break-all", 100);

    /// <summary>
    /// Browsers widen a line between ideographs too, and on either side of one: "東京 aa" takes three
    /// shares, after "東", after "京" and at the space. A line of nothing else, 100px wide here, is stretched
    /// as well. Korean is widened at its spaces alone, though the engine splits the text after each syllable.
    /// </summary>
    [Theory]
    [InlineData("東京 aa bb cccccccc ff", "0 11 33 60 87 | 0", 151)]
    [InlineData("aa<b>字</b>bb cc dd eeeee ff", "0 19 30 57 84 111 | 0", 151)]
    [InlineData("漢<b>字</b>東 aa bb ccccccc ff", "0 10.5 21 42 68.5 95 | 0", 151)]
    [InlineData("東京東京東京東京東京東京東京", "0 8.4 16.7 25.1 33.4 41.8 50.2 58.5 66.9 75.3 83.6 92 | 0 8", 100)]
    [InlineData("가각 간 aa bb cccccc ff", "0 8 27.7 47.5 75.2 103 | 0", 151)]
    public void Ideographs_Take_A_Share_On_Each_Side(string content, string lefts, int width) =>
        AssertLefts(lefts, content, Justify, width);

    /// <summary>
    /// A no-break space takes its share where it is a word, or a word starts or ends with it: in the third,
    /// the word starts at the space, and "bb" 8px after it, at 34.8px.
    /// </summary>
    [Theory]
    [InlineData("aa <b>&#160;</b> cc dd eeeeee ff", "0 49 76 103 | 0")]
    [InlineData("aa <b>bb&#160;</b> cc dd eeeee ff", "0 25.4 60.2 85.6 111 | 0")]
    [InlineData("aa <b>&#160;bb</b> cc dd eeeee ff", "0 26.8 60.2 85.6 111 | 0")]
    public void A_No_Break_Space_Beside_A_Word_Takes_Its_Share(string content, string lefts) =>
        AssertLefts(lefts, content, Justify);

    /// <summary>
    /// Inside a word it takes none, as the word is drawn as it is. Chromium widens it, and has "cc" and
    /// "dd" at 51.5 and 77.2px. The other gaps are as wide as each other.
    /// </summary>
    [Fact]
    public void A_No_Break_Space_Inside_A_Word_Stays_As_Wide_As_It_Is() =>
        AssertLefts("0 50.3 76.7 103 | 0", "aa&#160;bb cc dd eeeeee ff", Justify);

    /// <summary>
    /// Each space is as wide as its font makes it, and the same share wider. In the first, the space
    /// between "cc" and "dd" is 10px wide and the others 8px, where the gaps were all alike.
    /// </summary>
    [Theory]
    [InlineData("aa bb <b style='font-size:20px'>cc dd</b> eeeeee ff", "0 41.7 83.3 131 | 0 56")]
    [InlineData("aa bb <b style='font-size:10px'>cc dd</b> eeeeee ff", "0 29.5 59 79.5 103 | 0")]
    [InlineData("<b style='font-size:20px'>aa </b><b style='font-size:10px'>bb cc</b> dd eeeeee ff", "0 34 53 75 103 | 0")]
    [InlineData("aa<b style='font-size:24px'> b </b>cc dd eeee ff", "0 32.8 61.5 90.2 119 | 0")]
    public void The_Share_Is_On_Top_Of_The_Width_The_Font_Gives_A_Space(string content, string lefts) =>
        AssertLefts(lefts, content, Justify);

    /// <summary>
    /// So it is with <c>word-spacing</c>, for the spaces of the element that has it and of those in it. In
    /// the first, "eeeeee" does not fit on the line, where it did as the spacing came to nothing.
    /// </summary>
    [Theory]
    [InlineData("aa bb <b style='word-spacing:10px'>cc dd</b> eeeeee ff", "0 41.7 83.3 135 | 0 56")]
    [InlineData("aa bb <b style='word-spacing:-4px'>cc dd</b> eeeeee ff", "0 26.7 53.5 76.2 103 | 0")]
    [InlineData("aa <b style='word-spacing:3px'>bb cc <i style='word-spacing:0'>dd ee</i></b> eee ff", "0 24.2 51.4 78.6 102.8 127 | 0")]
    [InlineData("aa <b style='word-spacing:3px'>bb</b> cc dd eeeeee ff", "0 25.8 51.5 77.2 103 | 0")]
    [InlineData("aa bb <b style='font-size:20px;word-spacing:3px'>cc d</b> eeee ff", "0 29 58 96 119 | 0")]
    public void The_Share_Is_On_Top_Of_The_Word_Spacing(string content, string lefts) =>
        AssertLefts(lefts, content, Justify);

    /// <summary>
    /// The line is filled as well where <c>word-spacing</c> makes the spaces narrower than nothing and each is
    /// alone between two elements. Chromium takes such a space for 0px when it measures the line and for -4px
    /// here when it stretches it, and has "bb", "cc" and "dd" at 41, 82 and 123px, 12px short of the end.
    /// </summary>
    [Fact]
    public void A_Line_Is_Filled_Where_Spaces_Are_Narrower_Than_Nothing() =>
        AssertLefts("0 45 90 135 | 0", "<b>aa</b> <b>bb</b> <b>cc</b> <b>dd</b> <b>hhhhhhhhhhhhhhhhhh</b>", Justify + "word-spacing:-12px");

    /// <summary>
    /// The padding and margins of the elements on a line keep their room. The words were drawn over them:
    /// in the first, "bb" was 27px along and its element's padding began at 22px.
    /// </summary>
    [Theory]
    [InlineData("aa <b style='padding-left:5px;padding-right:5px'>bb cc</b> dd eeee ff", "0 32.3 59.5 91.7 119 | 0")]
    [InlineData("aa <b style='margin-left:5px;margin-right:5px'>bb cc</b> dd eeee ff", "0 32.3 59.5 91.7 119 | 0")]
    [InlineData("aa <b style='margin-left:-6px'>bb</b> cc dd eeeeee ff", "0 21.3 48.5 75.7 103 | 0")]
    [InlineData("<b style='padding-left:6px'>aa</b> bb cc dd <i style='padding-right:7px'>eee</i> ffff", "6 34.5 63 91.5 120 | 0")]
    [InlineData("aaa<b style='padding-left:5px;padding-right:5px'>bbb</b> cc dd eee ff", "0 29 70.3 98.7 127 | 0")]
    public void The_Edges_Of_Elements_Keep_Their_Room(string content, string lefts) =>
        AssertLefts(lefts, content, Justify);

    /// <summary>
    /// A 20px inline-block moves along with the words, and takes no share itself. It stayed where the flow
    /// had put it, 24px along in the first, and "bb" was drawn over it, from 31.8px.
    /// </summary>
    [Theory]
    [InlineData("aa * bb cc eeeee ff", "0 57.5 84.2 111 | 0", 26.8)]
    [InlineData("aa*bb cc dd eeee ff", "0 36 63.7 91.3 119 | 0", 16)]
    [InlineData("* aa bb cc eeeee ff", "30.7 57.5 84.2 111 | 0", 0)]
    [InlineData("aa bb cc dd * fffff", "0 32.7 65.5 98.2 | 0", 131)]
    [InlineData("aa <b>* bb</b> cc eeeee ff", "0 57.5 84.2 111 | 0", 26.8)]
    public void An_Inline_Block_Moves_With_The_Words(string content, string lefts, double left)
    {
        var block = new InlineTestBlock(
            content.Replace("*", "<u style='display:inline-block;width:20px;height:10px'/>"), Justify);

        block.AssertLefts(lefts);
        Assert.Equal((left, 20.0), block.RectangleOf("u"), Close);
        Assert.Equal(left, block.Element("u").Location.X - block.Block.ClientLeft, 0.1);
    }

    /// <summary>What is in an inline-block moves with it: "xx" and "yy" stand 25.8 and 49.8px along.</summary>
    [Fact]
    public void The_Words_In_An_Inline_Block_Move_With_It()
    {
        var block = new InlineTestBlock("aa <u style='display:inline-block'>xx yy</u> bb cc eee ff", Justify);

        block.AssertLefts("0 75.5 101.2 127 | 0");

        var words = block.Element("u").Boxes[0].Words;
        Assert.Equal(25.8, words[0].Left - block.Block.ClientLeft, 0.1);
        Assert.Equal(49.8, words[1].Left - block.Block.ClientLeft, 0.1);
    }

    /// <summary>
    /// Inline-blocks and the spaces between them make up a line too, where the spaces are 0px wide as
    /// well. They stayed next to each other, 48 or 40px apart.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("font-size:0")]
    public void Inline_Blocks_Are_Spread_Over_The_Line(string style)
    {
        const string Box = "display:inline-block;width:40px;height:10px";
        var block = new InlineTestBlock(
            $"<a style='{Box}'/> <b style='{Box}'/> <i style='{Box}'/> <u style='display:inline-block;width:151px'/>", Justify + style);

        Assert.Equal((0.0, 40.0), block.RectangleOf("a"), Close);
        Assert.Equal((55.5, 40.0), block.RectangleOf("b"), Close);
        Assert.Equal((111.0, 40.0), block.RectangleOf("i"), Close);
    }

    /// <summary>
    /// An empty box with 2px of padding on each side keeps to the word it is next to, and its 4px are not
    /// for the spaces to share. Between two spaces, which collapse, it is on the side of the word after it. In the
    /// last, it goes to the next line with the element it starts.
    /// </summary>
    [Theory]
    [InlineData("aa * bb cc dd eeee ff", "0 32.8 61.5 90.2 119 | 0", 28.8)]
    [InlineData("aa *bb cc dd eeee ff", "0 32.8 61.5 90.2 119 | 0", 28.8)]
    [InlineData("aa* bb cc dd eeee ff", "0 32.8 61.5 90.2 119 | 0", 16)]
    [InlineData("aaa*bb cc dd eeee ff", "0 28 58.3 88.7 119 | 0", 24)]
    [InlineData("aa bb cc dd eeeee * fff", "0 26.7 53.5 80.2 107 | 0", 147)]
    [InlineData("* aa bb cc dd eeeee ff", "4 30.7 57.5 84.2 111 | 0", 0)]
    [InlineData("aa bb cc dd eeee <b style='padding-left:5px'>*ffffffff</b> gg hh iii", "0 29.7 59.5 89.2 119 | 9 96 135 | 0", 5)]
    public void An_Empty_Box_Keeps_To_Its_Word(string content, string lefts, double left)
    {
        var block = new InlineTestBlock(content.Replace("*", "<u style='padding-left:2px;padding-right:2px'/>"), Justify);

        block.AssertLefts(lefts);
        Assert.Equal((left, 4.0), block.RectangleOf("u"), Close);
    }

    /// <summary>
    /// With <c>word-spacing: -12px</c> the space after "aa" is -4px wide. The one after the empty box collapses
    /// into it all the same: it takes neither room nor a share.
    /// </summary>
    [Fact]
    public void An_Empty_Box_Keeps_To_Its_Word_Where_Spaces_Are_Narrower_Than_Nothing()
    {
        var block = new InlineTestBlock(
            "aa <u style='padding-left:2px;padding-right:2px'/> <b>bb</b> cc dd eeee fffffffff", Justify + "word-spacing:-12px");

        block.AssertLefts("0 32.8 61.5 90.2 119 | 0");
        Assert.Equal((28.8, 4.0), block.RectangleOf("u"), Close);
    }

    /// <summary>
    /// A box out of the flow can have words of its own on the line, as an absolutely positioned image has:
    /// "x" and "y" here. They took shares, and one after the last word took its place at the end of the line.
    /// </summary>
    [Theory]
    [InlineData("aa <u/>bb cc dd eeeeee ff", "x y", new[] { 0, 25.75, 51.5, 77.25, 103 })]
    [InlineData("aa bb cc dd eeee<u/> ffff", "x", new[] { 0, 29.75, 59.5, 89.25, 119 })]
    public void A_Box_Out_Of_The_Flow_Takes_No_Share(string content, string text, double[] lefts)
    {
        var block = new InlineTestBlock(content, Justify, prepare: block =>
        {
            var box = block.Element("u");
            (box.Position, box.Text) = ("absolute", text.AsMemory());
            box.ParseToWords();
        });

        var words = block.Block.LineBoxes[0].Words.ToLookup(word => word.OwnerBox == block.Element("u"));
        Assert.Equal(8 * text.Count(char.IsLetter), words[true].Sum(word => word.Width));
        Assert.Equal(lefts, words[false].Select(word => word.Left - block.Block.ClientLeft));
    }

    /// <summary>
    /// A positioned box with neither <c>left</c> nor <c>right</c> is where it would be in the flow (CSS 2.1
    /// §10.3.7), and there it keeps to the word it is next to, as an empty box does. The numbers are how far its
    /// left is from that of the block; it is 20px wide, and at the left of its place in right-to-left text.
    /// </summary>
    [Theory]
    [InlineData("aa bb *cc dd eeeeee ff", "", 51.5)]
    [InlineData("aa bb* cc dd eeeeee ff", "", 41.7)]
    [InlineData("aa bb cc dd eeeeee* ff", "", 151)]
    [InlineData("aa bb cc dd eeeee *ffffffffff", "", 151)]
    [InlineData("aa bb cc dd eeee <b> *</b>ffffffffff", "", 151)]
    [InlineData("aa <b style='word-spacing:6px'>bb *cc dd</b> eeee ff", "", 59.5)]
    [InlineData("aa <b style='padding-left:5px;padding-right:5px'>bb*</b> cc dd eeee ffff", "", 48.3)]
    [InlineData("aa <i style='display:inline-block;width:20px;height:10px'/> *bb cc eeeee ff", "", 57.5)]
    [InlineData("東*京 aa bb cccccccc ff", "", 11)]
    [InlineData("aa  *bb cc dd eeeee ff", "white-space:pre-wrap", 34.8)]
    [InlineData("aa bb cc dd eeee*    ff", "white-space:pre-wrap", 151)]
    [InlineData("אא בב *גג דד הההההה וו", "direction:rtl", 79.5)]
    [InlineData("אא בב גג דד ההההה *וווווווווו", "direction:rtl", -20)]
    [InlineData("אאאאאאאאאאאא* בבבבבבבבבבבב", "direction:rtl", 35)]
    public void A_Positioned_Box_Keeps_To_Its_Word(string content, string style, double left) =>
        AssertPositionedBox(left, content, style);

    /// <summary>
    /// A box left alone on its line, as the text does not fit beside a float there, stays where that starts,
    /// though the line with the text is stretched.
    /// </summary>
    [Fact]
    public void A_Positioned_Box_Alone_On_Its_Line_Is_At_The_Start() =>
        AssertPositionedBox(11, "<s style='display:block;float:right;width:120px;height:20px'/>*אאאא בבבבב גגגג דדדד הההה", "direction:rtl");

    private static void AssertPositionedBox(double left, string content, string style)
    {
        var block = new InlineTestBlock(
            content.Replace("*", "<u style='position:absolute;width:20px;height:10px'/>"), Justify + style);

        Assert.Equal(left, block.Element("u").Location.X - block.Block.ClientLeft, 0.1);
    }

    /// <summary>
    /// A line with no space on it, as one with a single word, is not stretched. "bbb" went to the end of
    /// the line, 127px along.
    /// </summary>
    [Theory]
    [InlineData("aaaaaaaaaaaa bbbbbbbbbbbb", "0 | 0")]
    [InlineData("aaa<b>bbb</b> ccccccccccccc", "0 24 | 0")]
    [InlineData("aaa-bbb ccccccccccccccc", "0 32 | 0")]
    public void A_Line_With_No_Space_Stays_As_It_Is(string content, string lefts) =>
        AssertLefts(lefts, content, Justify);

    /// <summary>Control, which passes before and after: a line too long for its block is not squeezed.</summary>
    [Theory]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaa bb cc", "", "0 | 0 24")]
    [InlineData("aa bb cc dd eeeeee ffffff", "white-space:nowrap;text-align-last:justify", "0 24 48 72 96 152")]
    public void Control_A_Line_That_Overflows_Stays_As_It_Is(string content, string style, string lefts) =>
        AssertLefts(lefts, content, Justify + style);

    /// <summary>
    /// In a right-to-left block such a line is at the right, where it starts, as the last line is. It was at
    /// the left of the block.
    /// </summary>
    [Theory]
    [InlineData("אאאאאאאאאאאא בבבבבבבבבבבב", "55 | 55")]
    [InlineData("אאא<b>בבב</b> גגגגגגגגגגגגג", "127 103 | 47")]
    [InlineData("אאא-בבב גגגגגגגגגגגגגגג", "119 95 | 31")]
    public void A_Right_To_Left_Line_With_No_Space_Is_At_The_Right(string content, string lefts) =>
        AssertLefts(lefts, content, Justify + "direction:rtl");

    [Theory]
    [InlineData("אא בב גג דד הההההה וו", "135 109.2 83.5 57.7 0 | 135")]
    [InlineData("אא <b>בב גג</b> דד הההההה וו", "135 109.2 83.5 57.7 0 | 135")]
    [InlineData("אא בב <b style='font-size:20px'>גג ד</b> הההה וו", "135 105.2 71.5 45.8 0 | 135")]
    public void Each_Space_Of_A_Right_To_Left_Line_Takes_The_Same_Share(string content, string lefts) =>
        AssertLefts(lefts, content, Justify + "direction:rtl");

    /// <summary>With <c>text-align-last: justify</c> the last line is stretched as the others are.</summary>
    [Theory]
    [InlineData("aaaa", "", "0")]
    [InlineData("aaaa bb", "", "0 135")]
    [InlineData("aaa<b>bbb</b>", "", "0 24")]
    [InlineData("aa <b>bb</b> c", "", "0 71.5 143")]
    [InlineData("aa bb cc dd eeeeee ff gg h", "", "0 25.7 51.5 77.2 103 | 0 71.5 143")]
    [InlineData("aa bb cc dd eeeeee ff gg h", "text-align:left;", "0 24 48 72 96 | 0 71.5 143")]
    public void The_Last_Line_Is_Stretched_Where_It_Is_To_Be(string content, string style, string lefts) =>
        AssertLefts(lefts, content, Justify + style + "text-align-last:justify");

    /// <summary>
    /// Each space that <c>pre-wrap</c>, <c>pre</c> or <c>break-spaces</c> keeps takes a share. With the first two
    /// so does one at the start of a line, and those at its end hang past it and take none. They took the room at
    /// the end of the line, and the words of the first were 24, 48, 72 and 96px along, as if they were not
    /// justified.
    /// </summary>
    [Theory]
    [InlineData("aa bb cc dd eeeeee ff", "white-space:pre-wrap", "0 25.7 51.5 77.2 103 | 0")]
    [InlineData("aa  bb cc dd eeeee ff", "white-space:pre-wrap", "0 34.8 60.2 85.6 111 | 0")]
    [InlineData("  aa bb cc dd eeee ff", "white-space:pre-wrap", "18.3 43.5 68.6 93.8 119 | 0")]
    [InlineData("aa bb cc dd eeee    ff", "white-space:pre-wrap", "0 29.7 59.5 89.2 119 | 0")]
    [InlineData("aa <b style='white-space:pre'>bb  cc</b> dd eeee ff", "", "0 27 65 92 119 | 0")]
    [InlineData("aa<b style='white-space:break-spaces'> bb cc</b> dd eeeeee ff", "", "0 25.7 51.5 77.2 103 | 0")]
    [InlineData("aa <b style='white-space:break-spaces'>bb<i/> <i>cc</i></b> dd eeeeee ff", "", "0 25.7 51.5 77.2 103 | 0")]
    [InlineData("aa bb <b style='word-spacing:5px'>cc dd</b> eee fffffff", "white-space:pre-wrap", "0 30.5 61 96.5 127 | 0")]
    [InlineData("aa bb <b style='word-spacing:-4px'>cc dd</b> eee fffffff", "white-space:pre-wrap", "0 32.7 65.5 94.2 127 | 0")]
    [InlineData("אא בב גג דד ההה   וווו", "white-space:pre-wrap;direction:rtl", "135 103.2 71.5 39.7 0 | 119")]
    public void Preserved_Spaces_Take_A_Share_Each_But_At_The_End(string content, string style, string lefts) =>
        AssertLefts(lefts, content, Justify + style);

    /// <summary>
    /// A line beside a 30px float is stretched over the room beside it. It was stretched over the block's
    /// width, with its words on the float.
    /// </summary>
    [Theory]
    [InlineData("left", "aa bb cc dddd ee fff ggg hhh iii jj", "", "30 59.7 89.3 119 | 0 25.7 59.5 93.2 127 | 0")]
    [InlineData("right", "aa bb cc dddd ee fff ggg hhh iii jj", "", "0 29.7 59.3 89 | 0 25.7 59.5 93.2 127 | 0")]
    [InlineData("right", "אאאאאא בבבבבבבבבבב", "direction:rtl", "73 | 63")]
    public void A_Line_Beside_A_Float_Is_Stretched_Beside_It(string side, string content, string style, string lefts) =>
        AssertLefts(lefts, $"<u style='display:block;float:{side};width:30px;height:20px'/>{content}", Justify + style);

    [Fact]
    public void An_Indented_Line_Starts_At_Its_Indent() =>
        AssertLefts("20 44.7 69.5 94.2 135 | 0 32 64", "aa bb cc dddd ee fff ggg hhh", Justify + "text-indent:20px");

    /// <summary>Laid out again, as when a window is resized, the words are set out from where the text has them.</summary>
    [Fact]
    public void Lines_Laid_Out_Again_Are_The_Same()
    {
        var block = new InlineTestBlock("aa <b style='padding-left:4px'>bb</b> cc dd eeeee ff", Justify);
        string lefts = block.Lefts;
        block.Layout();

        Assert.Equal("0 30.75 57.5 84.25 111 | 0", lefts);
        Assert.Equal(lefts, block.Lefts);
    }

    private static bool Close((double Left, double Width) expected, (double Left, double Width) actual) =>
        Math.Abs(expected.Left - actual.Left) < 0.1 && Math.Abs(expected.Width - actual.Width) < 0.1;
}
