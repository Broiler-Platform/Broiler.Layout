using Broiler.CSS;
using static Broiler.Layout.Tests.InlineTestBlock;

namespace Broiler.Layout.Tests;

/// <summary>
/// What a line begins and ends with, for wrapping and for aligning it: the margin, border and padding of every
/// element that opens before the first thing on it or closes after the last (CSS 2.1 §9.4.2), and not the spaces that
/// hang past its end (CSS Text 3 §4.1.3).
/// </summary>
/// <remarks>
/// <para>
/// A line that wraps before an element in an element began with the padding of the inner one alone, and before an
/// inline-block with that of none. What closes after an inline-block did not count when the line was aligned, and
/// spaces that hang did. All of it was so in both directions, but went by unnoticed on some right-to-left lines,
/// whose words were moved back to the edge of the line.
/// </para>
/// <para>
/// Each number is how far something starts from the left of its block, measured in Chromium 159 on the same content
/// in a font like the one here, with 8px characters. Lines are apart by a bar. In the contents, <c>*</c> is an
/// inline-block, 20px wide where a test does not say otherwise, and an <c>a</c> has 4px of padding on its left and 9px
/// on its right.
/// </para>
/// </remarks>
public sealed class LineStartAndEndTests
{
    /// <summary>
    /// The line begins with the 4px of the link around the bold text, or with its 9px from right to left. The bold
    /// text was at the edge of the line, and the padding was not painted. The spaces in the next two are around the
    /// edge of the link, and take no room. On a line of 36px, the space after "aaaa" does not fit either.
    /// </summary>
    [Theory]
    [InlineData("", "aaaa <a><b>bbbb</b></a> cc", 80, "0 | 4 53", 0, 4)]
    [InlineData("direction:rtl", "אאאא <a><b>בבבב</b></a> גג", 80, "48 | 39 11", 35, 39)]
    [InlineData("", "aaaa <a> <b>bbbb</b></a> cc", 80, "0 | 4 53", 0, 4)]
    [InlineData("direction:rtl", "אאאא <a> <b>בבבב</b></a> גג", 80, "48 | 39 11", 35, 39)]
    [InlineData("text-align:center", "aaaa <a><b>bbbb</b></a> cc", 80, "24 | 9.5 58.5", 5.5, 9.5)]
    [InlineData("direction:rtl;text-align:center", "אאאא <a><b>בבבב</b></a> גג", 80, "24 | 33.5 5.5", 29.5, 33.5)]
    [InlineData("direction:rtl;text-align:left", "אאאא <a><b>בבבב</b></a>", 80, "0 | 4", 0, 4)]
    [InlineData("", "aaaa <a><b>bbbb</b></a> cc", 36, "0 | 4 | 0", 0, 4)]
    [InlineData("direction:rtl", "אאאא <a><b>בבבב</b></a> גג", 36, "4 | -5 | 20", -9, -5)]
    public void A_Wrapped_Element_Begins_Its_Line_With_All_Its_Padding(
        string style, string content, int width, string words, double link, double bold)
    {
        var block = Block(content, style, width);

        block.AssertLefts(words);
        Assert.Equal((link, 45), block.RectangleOf("a"));
        Assert.Equal((bold, 32), block.RectangleOf("b"));
    }

    /// <summary>So does an inline-block, 30px wide, that is in one element or in two.</summary>
    [Theory]
    [InlineData("", "aaaa <a>*</a> cc", "0 | 51", "4", 0, 43)]
    [InlineData("direction:rtl", "אאאא <a>*</a> גג", "38 | 3", "31", 27, 43)]
    [InlineData("", "aaaa <a><b style='padding:0 2px 0 5px'>*</b></a>", "0", "9", 0, 50)]
    [InlineData("direction:rtl", "אאאא <a><b style='padding:0 2px 0 5px'>*</b></a>", "38", "29", 20, 50)]
    public void So_Does_An_Inline_Block(string style, string content, string words, string box, double left, double width)
    {
        var block = Block(content, style, 70, boxWidth: 30);

        Assert.Equal(words, block.Lefts.TrimEnd(' ', '|'));
        block.AssertLeftsOf("u", box);
        Assert.Equal((left, width), block.RectangleOf("a"));
    }

    /// <summary>
    /// A list of tags, each a link with 8px of padding on both sides around a span. The second and the third line were
    /// 8px off from left to right.
    /// </summary>
    [Theory]
    [InlineData("", "aaaa bbb ccccc ddd eeeee ff", "8 64 | 8 72 | 8 72")]
    [InlineData("direction:rtl", "אאאא בבב גגגגג דדד הההההה וו", "111 63 | 103 55 | 95 55")]
    public void Every_Line_Of_A_List_Of_Tags_Begins_Alike(string style, string tags, string words) =>
        AssertLefts(words, string.Join(' ', tags.Split(' ').Select(tag => $"<a style='padding:0 8px'><b>{tag}</b></a>")), style);

    /// <summary>
    /// Control, which passes before and after from left to right: where the space after "aaaa" does not fit, and white
    /// space follows in the link, the link stays on the first line, and only the bold text begins the second.
    /// </summary>
    [Theory]
    [InlineData("", "aaaa <a> <b style='padding:0 2px 0 5px'>bbbb</b></a> cc", "0 | 5 | 0")]
    [InlineData("direction:rtl", "אאאא <a> <b style='padding:0 2px 0 5px'>בבבב</b></a> גג", "4 | 2 | 20")]
    public void Control_A_Link_Stays_On_A_Line_That_Is_Full(string style, string content, string words) =>
        Block(content, style, 36).AssertLefts(words);

    /// <summary>
    /// The padding of the link after the inline-block, or of that and the margin of the span in it, ends the line. The
    /// inline-block ended it, and the link was painted past it.
    /// </summary>
    [Theory]
    [InlineData("text-align:right", "aa <a>*</a>", "94", "122")]
    [InlineData("direction:rtl;text-align:left", "אא <a>*</a>", "41", "4")]
    [InlineData("text-align:center", "aa <a>*</a>", "47", "75")]
    [InlineData("direction:rtl;text-align:center", "אא <a>*</a>", "88", "51")]
    [InlineData("text-align:justify;text-align-last:justify", "aa <a>*</a>", "0", "122")]
    [InlineData("direction:rtl;text-align:justify;text-align-last:justify", "אא <a>*</a>", "135", "4")]
    [InlineData("text-align:right", "aa bb <a><b style='margin:0 5px 0 3px'>*</b></a>", "62 86", "117")]
    [InlineData("direction:rtl;text-align:left", "אא בב <a><b style='margin:0 5px 0 3px'>*</b></a>", "73 49", "7")]
    [InlineData("text-align:center", "aa bb <a><b style='margin:0 5px 0 3px'>*</b></a>", "31 55", "86")]
    [InlineData("direction:rtl;text-align:center", "אא בב <a><b style='margin:0 5px 0 3px'>*</b></a>", "104 80", "38")]
    public void What_Closes_After_An_Inline_Block_Ends_The_Line(string style, string content, string words, string box)
    {
        var block = Block(content, style);

        block.AssertLefts(words);
        block.AssertLeftsOf("u", box);
    }

    /// <summary>
    /// The spaces that <c>pre-wrap</c> keeps where a line of 60px wraps hang past its end, and what is before them is
    /// aligned: "aa bb" was 2px along when centred. A line that wraps is stretched up to them as well.
    /// </summary>
    [Theory]
    [InlineData("text-align:right", "aa bb  ccccc", "20 44 | 20", "")]
    [InlineData("direction:rtl;text-align:left", "אא בב  גגגגג", "24 0 | 0", "")]
    [InlineData("text-align:center", "aa bb  ccccc", "10 34 | 10", "")]
    [InlineData("direction:rtl;text-align:center", "אא בב  גגגגג", "34 10 | 10", "")]
    [InlineData("text-align:right", "aa *  ccccc", "16 | 20", "40")]
    [InlineData("direction:rtl;text-align:left", "אא *  גגגגג", "28 | 0", "0")]
    [InlineData("text-align:center", "aa *  ccccc", "8 | 10", "32")]
    [InlineData("direction:rtl;text-align:center", "אא *  גגגגג", "36 | 10", "8")]
    [InlineData("text-align:center", "*  ccccccc", " | 2", "20")]
    [InlineData("direction:rtl;text-align:left", "*  גגגגגגג", " | 0", "0")]
    [InlineData("text-align:center", "aa bb  *", "10 34 | ", "20")]
    [InlineData("direction:rtl;text-align:left", "אא בב  *", "24 0 | ", "0")]
    [InlineData("text-align:justify", "aa *  ccccc", "0 | 0", "40")]
    [InlineData("direction:rtl;text-align:justify", "אא *  גגגגג", "44 | 20", "0")]
    public void Spaces_Hang_Where_The_Line_Wraps(string style, string content, string words, string box) =>
        AssertKeptSpaces(style, content, words, box);

    /// <summary>
    /// On the last line and before a line break they do not: they take room, as far as there is any. A last line that
    /// is to be stretched was stretched over them.
    /// </summary>
    [Theory]
    [InlineData("text-align:right", "aa bb  ", "4 28", "")]
    [InlineData("direction:rtl;text-align:left", "אא בב  ", "40 16", "")]
    [InlineData("text-align:center", "aa bb  \nccccc", "2 26 | 10", "")]
    [InlineData("direction:rtl;text-align:center", "אא בב  \nגגגגג", "42 18 | 10", "")]
    [InlineData("text-align:right", "aa bb     ", "0 24", "")]
    [InlineData("direction:rtl;text-align:left", "אא בב     ", "44 20", "")]
    [InlineData("direction:rtl;text-align:left", "אא *  ", "44", "16")]
    [InlineData("text-align:justify;text-align-last:justify", "aa bb  ", "0 28", "")]
    [InlineData("direction:rtl;text-align:justify;text-align-last:justify", "אא בב  ", "44 16", "")]
    [InlineData("text-align:justify;text-align-last:justify", "aa *     ", "0", "24")]
    public void They_Take_Room_Where_It_Does_Not(string style, string content, string words, string box) =>
        AssertKeptSpaces(style, content, words, box);

    /// <summary>
    /// A positioned image after the last word has a word of its own on the line, "x" here, which does not end it.
    /// "aa" was 8px further left at the right of a line, and 4px in the middle.
    /// </summary>
    [Theory]
    [InlineData("text-align:right", "aa bb<u/>", new double[] { 60, 84 })]
    [InlineData("direction:rtl;text-align:left", "אא בב<u/>", new double[] { 24, 0 })]
    [InlineData("text-align:center", "aa bb<u/>", new double[] { 30, 54 })]
    [InlineData("direction:rtl;text-align:center", "אא בב<u/>", new double[] { 54, 30 })]
    public void A_Word_Out_Of_The_Flow_Does_Not_End_The_Line(string style, string content, double[] words)
    {
        var block = new InlineTestBlock(content, style, 100, block =>
        {
            var box = block.Element("u");
            (box.Position, box.Text) = ("absolute", "x".AsMemory());
            box.ParseToWords();
        });

        Assert.Equal(words, block.Block.LineBoxes[0].Words.Where(word => word.OwnerBox != block.Element("u"))
            .Select(word => word.Left - block.Block.ClientLeft));
    }

    /// <summary>
    /// The rectangle of an element holds the margins of the elements in it, 5px left and 3px right of "bb", which it
    /// left out.
    /// </summary>
    [Theory]
    [InlineData("", "aa <i><b style='margin:0 3px 0 5px'>bb</b></i> cc", "0 29 56", 24, 29)]
    [InlineData("direction:rtl", "אא <i><b style='margin:0 3px 0 5px'>בב</b></i> גג", "135 108 79", 103, 108)]
    public void An_Element_Is_As_Wide_As_What_Is_In_It_With_Its_Margins(
        string style, string content, string words, double outer, double inner)
    {
        var block = Block(content, style);

        block.AssertLefts(words);
        Assert.Equal((outer, 24), block.RectangleOf("i"));
        Assert.Equal((inner, 16), block.RectangleOf("b"));
    }

    private static void AssertKeptSpaces(string style, string content, string words, string box)
    {
        var block = Block(content, style + ";white-space:pre-wrap", 60);

        block.AssertLefts(words);
        block.AssertLeftsOf("u", box);
    }

    private static InlineTestBlock Block(string content, string style, int width = 151, int boxWidth = 20) => new(
        content.Replace("<a>", "<a style='padding:0 9px 0 4px'>")
            .Replace("*", $"<u style='display:{CssConstants.InlineBlock};width:{boxWidth}px;height:10px'/>"), style, width);
}
