using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// An inline-block goes to the next line with all that the line may not break off from it (CSS Text 3 §5.1), where that does not
/// fit: the text and boxes with it in an element that does not wrap, and the right padding, border and margin of the elements
/// that end after it.
/// </summary>
/// <remarks>
/// <para>
/// It stayed on the line if it had room there itself. In a 181px block, a link that does not wrap, with "word " and an
/// inline-block of 152px in it, was beside the "aa " before it, and ended 35px past the block's edge.
/// </para>
/// <para>
/// Every place here is the one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px wide, and a
/// line 16px tall. <c>[40]</c> is an inline-block 40px wide, the first of a block with an "x" in it, the next with "y" and "z";
/// <c>&lt;nowrap&gt;</c>, <c>&lt;wrap&gt;</c>, <c>&lt;pre&gt;</c> and <c>&lt;pre-wrap&gt;</c> are elements with that
/// <c>white-space</c>; <c>{left 50x30}</c> is a float, and <c>{absolute}</c> and <c>{hidden}</c> are what they say. Words are
/// written with how far they are from the left of their block, and with a "/" for each line down: "aaaa@0 / word@0 x@40". Each
/// page is laid out twice, to the same places.
/// </para>
/// </remarks>
public sealed class UnbrokenRunTests
{
    /// <summary>
    /// Two links that do not wrap, and one with padding, on lines 20px tall. Each began beside the text before it, and they ended
    /// 35, 11 and 10px past the edge of the block.
    /// </summary>
    [Theory]
    [InlineData("width:181px", "aa <nowrap>word [152]</nowrap>", "aa@0 / word@0 x@40", "40,20 152x20")]
    [InlineData("width:181px", "aa <nowrap>[80] [80]</nowrap>", "aa@0 / x@0 y@88", "0,20 80x20 | 88,20 80x20")]
    [InlineData("width:200px", "aaaa <u style='padding-right:20px'>[150]</u>", "aaaa@0 / x@0", "0,20 150x20")]
    public void A_Link_With_A_Box_Goes_To_The_Next_Line_Where_It_Does_Not_Fit(string style, string content, string words, string boxes)
    {
        AssertWords(words, style + ";line-height:20px", content);
        AssertBoxes(boxes, style + ";line-height:20px", content);
    }

    /// <summary>
    /// The line breaks nowhere in an element that does not wrap, beside a box or not, and whatever elements in it hold the two sides.
    /// </summary>
    [Theory]
    [InlineData("aaaa <nowrap>word[40]</nowrap>", "aaaa@0 / word@0 x@32")]
    [InlineData("aaaa <nowrap>word [40]</nowrap>", "aaaa@0 / word@0 x@40")]
    [InlineData("aaaa <nowrap>[40]word</nowrap>", "aaaa@0 / x@0 word@40")]
    [InlineData("aaaa <nowrap>[40] word</nowrap>", "aaaa@0 / x@0 word@48")]
    [InlineData("aaaa <nowrap>[40][40]</nowrap>", "aaaa@0 / x@0 y@40")]
    [InlineData("aaaa <nowrap>[20] [20] [20]</nowrap>", "aaaa@0 / x@0 y@28 z@56")]
    [InlineData("aaaa <nowrap><i>word</i> <s>[40]</s></nowrap>", "aaaa@0 / word@0 x@40")]
    [InlineData("aaaa <nowrap><i><s>[40]</s></i><i> word</i></nowrap>", "aaaa@0 / x@0 word@48")]
    [InlineData("aaaa <nowrap>word <i>more</i></nowrap>", "aaaa@0 / word@0 more@40")]
    [InlineData("aaaa <pre>word [40]</pre>", "aaaa@0 / word@0 x@40")]
    [InlineData("aaaa<wbr><nowrap>[40] [40]</nowrap>", "aaaa@0 / x@0 y@48")]
    [InlineData("[40]<nowrap>word [40]</nowrap>", "x@0 / word@0 y@40")]
    [InlineData("[40] <nowrap>[40] [40]</nowrap> [40]", "x@0 / y@0 z@48 / w@0")]
    public void What_Does_Not_Wrap_Goes_To_The_Next_Line_Whole(string content, string expected) => AssertWords(expected, "", content);

    /// <summary>
    /// Nor does it at white space that such an element begins or ends with, also after a hyphen or an ideograph. Beside the element it
    /// does, at white space, and next to a box also without any.
    /// </summary>
    [Theory]
    [InlineData("aaaa bbb<nowrap> [40]</nowrap>", "aaaa@0 / bbb@0 x@32")]
    [InlineData("aaaa bbb<nowrap>b [40]</nowrap>", "aaaa@0 / bbb@0 b@24 x@40")]
    [InlineData("aaaa bb-<nowrap> [40]</nowrap>", "aaaa@0 / bb-@0 x@32")]
    [InlineData("aaaa 一一<nowrap> </nowrap>[40]", "aaaa@0 一@40 / 一@0 x@16")]
    [InlineData("aaaa <nowrap>bbb </nowrap>[40]", "aaaa@0 / bbb@0 x@32")]
    [InlineData("aaaa <nowrap>[40] </nowrap>word", "aaaa@0 / x@0 word@48")]
    [InlineData("aaaa <nowrap>[40]</nowrap><nowrap> [40]</nowrap>", "aaaa@0 / x@0 y@48")]
    [InlineData("aaaa <nowrap>[40]</nowrap><nowrap>[40]</nowrap>", "aaaa@0 x@40 / y@0")]
    [InlineData("aaaa bbb<nowrap>[40]</nowrap>", "aaaa@0 bbb@40 / x@0")]
    [InlineData("aaaa bb-<nowrap>[40]</nowrap>", "aaaa@0 bb-@40 / x@0")]
    [InlineData("aaaa <nowrap>bbb </nowrap> [40]", "aaaa@0 bbb@40 / x@0")]
    [InlineData("aaaa <nowrap>[40]</nowrap>word", "aaaa@0 x@40 / word@0")]
    [InlineData("aaaa <nowrap>[40]</nowrap> word", "aaaa@0 x@40 / word@0")]
    public void Nor_Does_The_Line_Break_At_White_Space_That_Does_Not_Wrap(string content, string expected) => AssertWords(expected, "", content);

    /// <summary>
    /// An inline box ends on the line with the last thing in it, and its right side has to have room there, after a hyphen, too. It does
    /// not count where the line may break between the two: before more text or something empty, and at a <c>&lt;wbr&gt;</c>.
    /// </summary>
    [Theory]
    [InlineData("aaaa <u style='padding-right:20px'>[50]</u>", "aaaa@0 / x@0")]
    [InlineData("aaaa <u style='margin-right:20px'>[50]</u>", "aaaa@0 / x@0")]
    [InlineData("aaaa <u style='border-right-width:20px;border-right-style:solid'>[50]</u>", "aaaa@0 / x@0")]
    [InlineData("aaaa <u style='padding-right:6px'><u style='padding-right:6px'>[50]</u></u>", "aaaa@0 / x@0")]
    [InlineData("aaaa <u style='padding-right:20px'>[50] </u>", "aaaa@0 / x@0")]
    [InlineData("aaaa <u style='padding-right:20px'>[50]{hidden}</u>", "aaaa@0 / x@0")]
    [InlineData("aaaa <u style='padding-right:20px'>[50]</u>bb", "aaaa@0 / x@0 bb@70")]
    [InlineData("aa <u style='padding-right:20px'>bb [50]</u>", "aa@0 bb@24 / x@0")]
    [InlineData("aaaa <u style='padding-right:20px'>bbbbb-</u>cc", "aaaa@0 / bbbbb-@0 cc@68")]
    [InlineData("aaaa <u style='padding-right:6px'><u style='padding-right:6px'>[50]</u>b</u>", "aaaa@0 x@40 / b@0")]
    [InlineData("aaaa <u style='padding-right:20px'>[50]<i></i></u>", "aaaa@0 x@40")]
    [InlineData("aaaa <u style='padding-right:20px'>[50]<wbr></u>", "aaaa@0 x@40")]
    [InlineData("aaaa <u style='padding-right:20px'>[50]{absolute}</u>", "aaaa@0 x@40")]
    public void The_Right_Side_Of_An_Element_That_Ends_After_The_Box_Counts(string content, string expected) => AssertWords(expected, "", content);

    /// <summary>A line that runs from right to left is the mirror image of one: an inline box ends with its left side on it.</summary>
    [Theory]
    [InlineData("אבגד <u style='padding-left:20px'>[50]</u>", "אבגד@68 / x@92", "50,16 50x16")]
    [InlineData("אבגד <u style='padding-left:20px;padding-right:5px'>[50]</u>", "אבגד@68 / x@87", "45,16 50x16")]
    [InlineData("אבגד <nowrap>אבג [40]</nowrap>", "אבגד@68 / אבג@76 x@60", "28,16 40x16")]
    [InlineData("אבגד <nowrap>[40] [40]</nowrap>", "אבגד@68 / x@92 y@44", "60,16 40x16 | 12,16 40x16")]
    [InlineData("אבגד <u style='padding-left:8px'>[50]</u>", "אבגד@68 x@52", "10,0 50x16")] // Has room.
    public void So_It_Is_From_Right_To_Left(string content, string words, string boxes)
    {
        AssertWords(words, "direction:rtl", content);
        AssertBoxes(boxes, "width:100px;direction:rtl", content);
    }

    /// <summary>
    /// A negative margin there makes room: the first box ends 10px past the edge of the 80px block, and its link 10px before that. It
    /// went to the next line.
    /// </summary>
    [Theory]
    [InlineData("aaaa <u style='margin-right:-20px'>[50]</u>", "aaaa@0 x@40")]
    [InlineData("aaaa <nowrap>[50]<i style='margin-left:-20px'></i></nowrap>", "aaaa@0 x@40")]
    [InlineData("aaaa <u style='margin-right:-5px'>[50]</u>", "aaaa@0 / x@0")]
    public void A_Negative_Margin_After_The_Box_Makes_Room(string content, string expected) => AssertWords(expected, "width:80px", content);

    /// <summary>
    /// CSS Text 3 §4.1.3: white space at the end of a line is removed, and needs no room. Where more comes after it, and the line may
    /// not break there, it has to fit. So does a space that <c>pre</c> keeps, but one under <c>pre-wrap</c> hangs.
    /// </summary>
    [Theory]
    [InlineData("aaaa <nowrap>[56] </nowrap>", "aaaa@0 x@40")]
    [InlineData("aaaa <nowrap>[56] </nowrap><br>bb", "aaaa@0 x@40 / bb@0")]
    [InlineData("aaaa <nowrap>[56]</nowrap> bb", "aaaa@0 x@40 / bb@0")]
    [InlineData("aaaa <nowrap>[56] </nowrap> bb", "aaaa@0 / x@0 bb@64")]
    [InlineData("aaaa <u style='white-space:nowrap;padding-right:4px'>[56] </u>", "aaaa@0 x@40")]
    [InlineData("aaaa <u style='white-space:nowrap;padding-right:5px'>[56] </u>", "aaaa@0 / x@0")]
    [InlineData("aaaa <pre>[56] </pre>", "aaaa@0 / x@0")]
    [InlineData("aaaa <pre>[56] [40]</pre>", "aaaa@0 / x@0 y@64")]
    [InlineData("aaaa <pre-wrap>[56] </pre-wrap>", "aaaa@0 x@40")]
    [InlineData("aaaa <pre-wrap>[56] [40]</pre-wrap>", "aaaa@0 x@40 / y@0")]
    public void White_Space_After_The_Box_Counts_Where_The_Line_Goes_On(string content, string expected) => AssertWords(expected, "", content);

    /// <summary>
    /// What comes after a <c>&lt;wbr&gt;</c> or a <c>&lt;br&gt;</c> does not count, in an element that does not wrap, too. An empty
    /// element, a hidden box and one out of the flow are no places to break there, and the first has to have room for its padding.
    /// </summary>
    [Theory]
    [InlineData("aaaa <nowrap>[56]<wbr>bb</nowrap>", "aaaa@0 x@40 / bb@0")]
    [InlineData("aaaa <nowrap>[56]<wbr>[56]</nowrap>", "aaaa@0 x@40 / y@0")]
    [InlineData("aaaa <nowrap>[56]<br>[56]</nowrap>", "aaaa@0 x@40 / y@0")]
    [InlineData("aaaa <nowrap>[40] [20]<wbr>bb</nowrap>", "aaaa@0 / x@0 y@48 bb@68")]
    [InlineData("aaaa <nowrap>[50]<i style='padding-left:20px'><wbr>bb</i></nowrap>", "aaaa@0 / x@0 bb@70")]
    [InlineData("aaaa <nowrap>[50]<i style='padding-left:20px'></i></nowrap>", "aaaa@0 / x@0")]
    [InlineData("aaaa <nowrap>[50]</nowrap><i style='padding-left:20px'></i>", "aaaa@0 x@40")]
    [InlineData("aaaa <nowrap>[40]<i></i>[40]</nowrap>", "aaaa@0 / x@0 y@40")]
    [InlineData("aaaa <nowrap>[40]{absolute}[40]</nowrap>", "aaaa@0 / x@0 y@40")]
    [InlineData("aaaa <nowrap>[40]{hidden}[40]</nowrap>", "aaaa@0 / x@0 y@40")]
    public void What_Has_No_Content_Is_A_Break_Only_Where_It_Says_So(string content, string expected) => AssertWords(expected, "", content);

    /// <summary>
    /// The line may break after what is in an element that wraps, and at white space in one, whatever is around that. After what is in
    /// one that does not wrap, it may not until it comes out into one that does.
    /// </summary>
    [Theory]
    [InlineData("", "aaaa <nowrap>[40]<wrap>bb</wrap>[40]</nowrap>", "aaaa@0 x@40 bb@80 / y@0")]
    [InlineData("", "aaaa <nowrap>[40] <wrap>[20]</wrap> [40]</nowrap>", "aaaa@0 / x@0 y@48 / z@0")]
    [InlineData("", "aaaa <nowrap>[40]<wrap>bbb bb</wrap></nowrap>", "aaaa@0 / x@0 bbb@40 bb@72")]
    [InlineData("", "aaaa <nowrap>[40]<wrap></wrap>[40]</nowrap>", "aaaa@0 / x@0 y@40")]
    [InlineData("", "aaaa <nowrap>[40]<wrap>bb </wrap>cc</nowrap>", "aaaa@0 x@40 bb@80 / cc@0")]
    [InlineData("", "<nowrap>aaaa <wrap>[40] [40]</wrap></nowrap>", "aaaa@0 x@40 / y@0")]
    [InlineData("", "<nowrap>aaaa <wrap>bbbb </wrap>cccc</nowrap>", "aaaa@0 bbbb@40 / cccc@0")]
    [InlineData("", "<nowrap>aaaa <wrap>bb-</wrap>cccccc</nowrap>", "aaaa@0 bb-@40 / cccccc@0")]
    [InlineData("white-space:nowrap", "aaaa [80]", "aaaa@0 x@40")]
    [InlineData("white-space:nowrap", "aaaa <wrap>[80]</wrap>", "aaaa@0 x@40")]
    [InlineData("white-space:nowrap", "[40]<wrap>[80]</wrap>", "x@0 y@40")]
    [InlineData("white-space:nowrap", "aaaa<wrap> [80]</wrap>", "aaaa@0 / x@0")]
    [InlineData("white-space:nowrap", "<wrap>aaaa</wrap>[80]", "aaaa@0 / x@0")]
    [InlineData("white-space:nowrap", "<wrap>[40]</wrap>[80]", "x@0 / y@0")]
    [InlineData("white-space:nowrap", "<wrap>aaaa <nowrap>word [40]</nowrap></wrap>", "aaaa@0 / word@0 x@40")]
    [InlineData("white-space:nowrap", "<wrap>aaaa <u style='padding-right:20px'>[50]</u></wrap>", "aaaa@0 / x@0")]
    public void Whether_It_Breaks_Goes_By_What_Comes_Before(string style, string content, string expected) => AssertWords(expected, style, content);

    /// <summary>
    /// What is wider than the block overflows it, on a line of its own. What comes first on a line stays there, after an indent, padding
    /// or something empty as well, and leaves no empty line.
    /// </summary>
    [Theory]
    [InlineData("", "aaaa <nowrap>word [80]</nowrap>", "aaaa@0 / word@0 x@40")]
    [InlineData("", "aaaa <nowrap>[50] [80]</nowrap> bb", "aaaa@0 / x@0 y@58 / bb@0")]
    [InlineData("", "<nowrap>word [80]</nowrap>", "word@0 x@40")]
    [InlineData("", "<nowrap>[80] [80]</nowrap>", "x@0 y@88")]
    [InlineData("", "<u style='padding-right:20px'>[90]</u>", "x@0")]
    [InlineData("", "aaaa<br><nowrap>[80] [80]</nowrap>", "aaaa@0 / x@0 y@88")]
    [InlineData("", "<i></i><nowrap>[80] [80]</nowrap>", "x@0 y@88")]
    [InlineData("", "<u style='white-space:nowrap;padding-left:20px'>[80] [80]</u>", "x@20 y@108")]
    [InlineData("text-indent:20px", "<nowrap>[80] [80]</nowrap>", "x@20 y@108")]
    public void What_Is_Wider_Than_The_Block_Overflows_A_Line_Of_Its_Own(string style, string content, string expected) =>
        AssertWords(expected, style, content);

    /// <summary>
    /// CSS Text 3 §5.5: <c>overflow-wrap</c> lets a line break after any character of a text that wraps, where it has no room even on a
    /// line of its own with all that. So the line can break between the text and a box that a space which does not wrap ties to it. After
    /// a text that does not wrap itself, it can not. The block is 40px wide.
    /// </summary>
    [Theory]
    [InlineData("mn abcd<nowrap> </nowrap>[30] op", "mn@0 / abcd@0 / x@0 / op@0")]
    [InlineData("mn abcd<nowrap> [30]</nowrap> op", "mn@0 / abcd@0 / x@0 / op@0")]
    [InlineData("mn abcdefg<nowrap> [15]</nowrap> op", "mn@0 / abcde@0 / fg@0 x@24 / op@0")]
    [InlineData("mn abcd<nowrap> <img src='30x10'/></nowrap> op", "mn@0 / abcd@0 / / op@0")]
    [InlineData("{left 10x50}abc<nowrap> [30]</nowrap>", "abc@10 / x@10")]
    [InlineData("mn ab<nowrap> [15]</nowrap> op", "mn@0 / ab@0 x@24 / op@0")] // Has room on a line of its own.
    [InlineData("mn <nowrap>abcd </nowrap>[30] op", "mn@0 / abcd@0 x@40 / op@0")]
    [InlineData("mn <nowrap>abcd [30]</nowrap> op", "mn@0 / abcd@0 x@40 / op@0")]
    public void Overflow_Wrap_Breaks_It_After_A_Text_That_Wraps(string content, string expected) =>
        AssertWords(expected, "width:40px;overflow-wrap:break-word", content);

    /// <summary>
    /// CSS 2.1 §9.5: beside floats, all of it has to fit in the room that they leave. Where it does not, it goes to the next line, and a
    /// line that begins with it goes down below them. A float in it that goes beside the line leaves less, too. The block is 130px wide.
    /// </summary>
    [Theory]
    [InlineData("", "{left 50x30}<nowrap>[60] [60]</nowrap>", "0,30 60x16 | 68,30 60x16")]
    [InlineData("", "{right 50x30}<nowrap>[60] [60]</nowrap>", "0,30 60x16 | 68,30 60x16")]
    [InlineData("", "<nowrap>{left 50x30}[60] [60]</nowrap>", "0,30 60x16 | 68,30 60x16")]
    [InlineData("", "{left 50x30}<nowrap>word [60]</nowrap>", "40,30 60x16")]
    [InlineData("", "{left 50x30}<u style='padding-right:20px'>[70]</u>", "0,30 70x16")]
    [InlineData("", "{left 50x30}aa <nowrap>[30] [30]</nowrap>", "50,16 30x16 | 88,16 30x16")]
    [InlineData("", "{right 50x30}aa <nowrap>[30] [30]</nowrap>", "0,16 30x16 | 38,16 30x16")]
    [InlineData("", "{left 50x30}aa <nowrap>[40] [40]</nowrap>", "0,30 40x16 | 48,30 40x16")]
    [InlineData("", "{left 50x30}<nowrap><img src='60x10'/> [60]</nowrap>", "68,30 60x16")]
    [InlineData("", "{left 50x30}<img src='90x10'/>[30]", "90,30 30x16")]
    [InlineData("", "[110]<u>{left 50x30}<img src='90x10'/>[30]</u>", "0,0 110x16 | 90,46 30x16")]
    [InlineData("", "{left 50x30}<pre> word [60]</pre>", "48,30 60x16")]
    [InlineData("", "aaaa <nowrap>[30]{left 50x20} [30]</nowrap>", "50,16 30x16 | 88,16 30x16")]
    [InlineData("", "aaaa <nowrap>[30]{right 50x20} [30]</nowrap>", "0,16 30x16 | 38,16 30x16")]
    [InlineData("", "{left 20x30}<nowrap>[30]{left 50x20} [30]</nowrap>", "50,30 30x16 | 88,30 30x16")]
    [InlineData("", "aaaa <nowrap>[30]{left 70x20} [30]</nowrap>", "40,0 30x16 | 78,0 30x16")] // The float goes below the line.
    [InlineData("", "{left 50x30}<nowrap>[30] [30]</nowrap>", "50,0 30x16 | 88,0 30x16")] // Fits beside it.
    [InlineData("white-space:nowrap", "{left 50x30}[60] [60]", "50,0 60x16 | 118,0 60x16")] // Never leaves its line.
    public void Floats_Beside_The_Line_Leave_Less_Room(string style, string content, string expected) =>
        AssertBoxes(expected, "width:130px;" + style, content);

    /// <summary>
    /// Every box that is placed on a line whole goes along like that. These are 80px wide, and have room after "aaaa " in the 125px
    /// block, but not with the text or the padding beside them.
    /// </summary>
    [Theory]
    [InlineData("<b style='display:inline-block;width:80px'></b>")]
    [InlineData("<b style='display:inline-flex;width:80px'></b>")]
    [InlineData("<b style='display:inline-grid;width:80px'></b>")]
    [InlineData("<b style='display:inline-table;width:80px'></b>")]
    [InlineData("<b style='display:inline-block'><b style='display:inline-block;width:80px'></b></b>")]
    [InlineData("<b style='display:inline-flex'><b style='display:block;width:50px'></b><b style='display:block;width:30px'></b></b>")]
    [InlineData("<b style='display:inline-grid;grid-template-columns:50px 30px'></b>")]
    [InlineData("<b style='display:inline-table'><b style='display:block;width:80px'></b></b>")]
    [InlineData("<b style='display:inline-block;width:64%'></b>")]
    [InlineData("<b style='display:inline-block;width:200px;max-width:80px'></b>")]
    [InlineData("<b style='display:inline-block;min-width:80px'></b>")]
    [InlineData("<b style='display:inline-block;width:40px;margin:0 10px;border:3px solid;padding:0 7px'></b>")]
    [InlineData("<img src='80x10'/>")]
    [InlineData("<img src='20x10' style='width:60px;height:10px;margin:0 6px;padding:0 4px'/>")]
    [InlineData("<canvas width='80' height='10'></canvas>")]
    public void So_Does_Every_Box_That_Is_Placed_Whole(string box)
    {
        AssertWords("aaaa@0 / word@88", "width:125px", $"aaaa <nowrap>{box} word</nowrap>");
        AssertWords("aaaa@0 / word@0 end@128", "width:125px", $"aaaa <nowrap>word {box} end</nowrap>");
        AssertWords("aaaa@0 / end@90", "width:125px", $"aaaa <u style='padding-right:10px'>{box}</u>end");
    }

    /// <summary>
    /// CSS Writing Modes 4 §7.3: how wide a box of vertical text is goes by how many lines its text takes down the page, which only its
    /// layout tells. "cc dd" is on one line, 16px wide, and in a box 20px tall on two.
    /// </summary>
    [Theory]
    [InlineData("bbbb", "", "80,0 16x40")]
    [InlineData("bbbbb", "", "48,16 16x40")]
    [InlineData("bbb", "height:20px", "32,16 32x20")]
    [InlineData("bb", "height:20px", "64,0 32x20")]
    public void Vertical_Text_Is_As_Wide_As_Its_Lines(string word, string style, string expected)
    {
        style = $"display:inline-block;white-space:normal;writing-mode:vertical-rl;vertical-align:top;{style}";

        AssertBoxes(expected, "width:100px", $"aaaa <nowrap>{word} <b style='{style}'>cc dd</b></nowrap>");
    }

    /// <summary>
    /// The inline boxes that open before it begin the next line with it, with their left sides, and so does a positioned box in one.
    /// <paramref name="link"/> is where the first <c>u</c> is, on each line that it is on.
    /// </summary>
    [Theory]
    [InlineData("aaaa <u style='white-space:nowrap;padding-left:10px'>word [40]</u>", "aaaa@0 / word@10 x@50", "0,16 90x16")]
    [InlineData("aaaa <u style='padding-left:10px'><nowrap>[40] [40]</nowrap></u>", "aaaa@0 / x@10 y@58", "0,16 98x16")]
    [InlineData("aaaa <u style='padding-left:10px;padding-right:10px'>[50]</u>", "aaaa@0 / x@10", "0,16 70x16")]
    [InlineData("aaaa <u style='white-space:nowrap;padding-left:10px'><i style='position:absolute'>o</i>[40] [40]</u>", "aaaa@0 / o@10 x@10 y@58", "0,16 98x16")]
    public void The_Inline_Boxes_That_Open_Before_It_Go_Along(string content, string expected, string link)
    {
        AssertWords(expected, "", content);
        Assert.Equal(link, Places(MarkupBoxes.Find(Layout("width:100px", content), "u")));
    }

    /// <summary>
    /// After a box, the line breaks right there, before the space that a link begins with, and the link opens on the next line. It broke
    /// at the space, and the link's left padding was on neither line. The block is 60px wide.
    /// </summary>
    [Theory]
    [InlineData("[50]<u style='padding-left:20px'> [30]</u>", "x@0 / y@20", "0,16 50x16")]
    [InlineData("[50]<u style='white-space:nowrap;padding-left:20px'> [30]</u>", "x@0 / y@20", "0,16 50x16")]
    [InlineData("[50]<u style='padding-left:20px'> word</u>", "x@0 / word@20", "0,16 52x16")]
    [InlineData("[50]<u style='padding-left:10px'><u style='padding-left:10px'> [30]</u></u>", "x@0 / y@20", "0,16 50x16")]
    public void A_Link_After_A_Box_Goes_Along_With_The_Space_It_Begins_With(string content, string expected, string link)
    {
        AssertWords(expected, "width:60px", content);
        Assert.Equal(link, Places(MarkupBoxes.Find(Layout("width:60px", content), "u")));
    }

    /// <summary>Controls, which were right before: lines on which everything fits, and ones that break before a box or a text.</summary>
    [Theory]
    [InlineData("aaaa <nowrap>word [18]</nowrap>", "aaaa@0 word@40 x@80")]
    [InlineData("aaaa <nowrap>[18] word</nowrap>", "aaaa@0 x@40 word@66")]
    [InlineData("aaaa <nowrap>[25] [25]</nowrap>", "aaaa@0 x@40 y@73")]
    [InlineData("aaaa <u style='padding-right:10px'>[50]</u>", "aaaa@0 x@40")]
    [InlineData("aaaa <u style='padding-right:10px'>[50]</u> bb", "aaaa@0 x@40 / bb@0")]
    [InlineData("aaaa [40] [40] [40]", "aaaa@0 x@40 / y@0 z@48")]
    [InlineData("[40]<u style='padding-left:10px'> bb</u>", "x@0 bb@58")]
    [InlineData("aaaa [70] bb", "aaaa@0 / x@0 bb@78")]
    [InlineData("aaaa <nowrap>[70]</nowrap> bb", "aaaa@0 / x@0 bb@78")]
    [InlineData("aaaa <nowrap>word word</nowrap>", "aaaa@0 / word@0 word@40")]
    [InlineData("aaaa bbb<nowrap>bbbbb</nowrap>", "aaaa@0 / bbb@0 bbbbb@24")]
    public void Control_Other_Lines_Are_As_They_Were(string content, string expected) => AssertWords(expected, "", content);

    /// <summary>
    /// Asserts where the words are in a block that holds <paramref name="content"/>, 100px wide unless <paramref name="style"/> has
    /// another width.
    /// </summary>
    private static void AssertWords(string expected, string style, string content)
    {
        var block = Layout("width:100px;" + style, content);
        var words = new List<string>();
        double line = block.ClientTop;

        foreach (var word in MarkupBoxes.WordsIn(block).Where(word => !word.IsSpaces && !word.IsImage && !word.IsLineBreak))
        {
            for (; line + 8 < word.Top; line += 16)
                words.Add("/");

            words.Add($"{word.Text}@{LayoutTestPage.Rounded(word.Left - block.ClientLeft)}");
        }

        Assert.Equal(expected, string.Join(' ', words));
    }

    /// <summary>Asserts where the inline-blocks are and how large, from border edge to border edge.</summary>
    private static void AssertBoxes(string expected, string style, string content) =>
        Assert.Equal(expected, Places([.. MarkupBoxes.FindAll(Layout(style, content), "b")]));

    /// <summary>Lays a block out with the declarations of <paramref name="style"/> and the boxes of <paramref name="content"/>, twice.</summary>
    private static CssBox Layout(string style, string content)
    {
        var page = new LayoutTestPage("600px");
        var block = MarkupBoxes.Add(page.Block, $"<div style='{style}'>{Markup(content)}</div>");
        page.Layout();
        string first = AllPlaces(block);
        page.Layout();

        Assert.Equal(first, AllPlaces(block));
        return block;
    }

    private static string Markup(string content)
    {
        int boxes = 0;
        content = Regex.Replace(content, @"\[(\d+)\]", box => $"<b style='display:inline-block;text-indent:0;width:{box.Groups[1]}px'>{"xyzw"[boxes++]}</b>");
        content = Regex.Replace(content, @"\{(left|right) (\d+)x(\d+)\}", "<div style='float:$1;width:$2px;height:$3px'></div>");
        content = Regex.Replace(content, "<(nowrap|pre|pre-wrap)>", "<u style='white-space:$1'>");

        return Regex.Replace(content, "</(nowrap|pre|pre-wrap)>", "</u>")
            .Replace("<wrap>", "<s style='white-space:normal'>").Replace("</wrap>", "</s>")
            .Replace("{absolute}", "<i style='position:absolute'></i>")
            .Replace("{hidden}", "<i style='display:none'></i>");
    }

    /// <summary>Where <paramref name="boxes"/> are in their block and how large, an inline box on each of its lines.</summary>
    private static string Places(params CssBox[] boxes) => string.Join(" | ", boxes
        .SelectMany(box => (box.Display == CssConstants.Inline ? [.. box.Rectangles.Values] : new[] { box.Bounds })
            .Select(place => (Place: place, Block: box.ContainingBlock)))
        .Select(box => $"{LayoutTestPage.Rounded(box.Place.X - box.Block.ClientLeft)},{LayoutTestPage.Rounded(box.Place.Y - box.Block.ClientTop)} "
            + $"{LayoutTestPage.Rounded(box.Place.Width)}x{LayoutTestPage.Rounded(box.Place.Height)}"));

    private static string AllPlaces(CssBox block) => string.Join(" | ", MarkupBoxes.WordsIn(block)
        .Select(word => $"{word.Text}@{word.Left},{word.Top}")
        .Append(Places([.. MarkupBoxes.FindAll(block, "b"), .. MarkupBoxes.FindAll(block, "u")]))
        .Append($"{block.Size}"));
}
