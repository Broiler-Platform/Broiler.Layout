using System.Globalization;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// The words of a line are seen in the order of the Unicode Bidirectional Algorithm (UAX #9, CSS Writing Modes 4 §2.4).
/// </summary>
/// <remarks>
/// <para>
/// The words of a right-to-left line were mirrored whatever they said, and those of a left-to-right one were in the order
/// of the text.
/// </para>
/// <para>
/// In what the tests give, the capitals A to M are Arabic letters and N to Z Hebrew ones. What is expected is what is seen
/// from left to right, each word after how far it starts from the left of the block, and lines apart by a bar. All of it is
/// measured in Chrome on the same content in a font like the one here, with 8px characters. <c>*</c> is a 20px wide
/// inline-block.
/// </para>
/// </remarks>
public sealed class BidiLineTests
{
    /// <summary>
    /// English words keep their order from right to left, and start at the right edge: this was "line english". A full
    /// stop at the end is at the left of them.
    /// </summary>
    [Theory]
    [InlineData("direction:rtl", "english line", "55:english 119:line")]
    [InlineData("direction:rtl", "english line.", "47:.english 119:line")]
    [InlineData("direction:rtl", "ab (cd) ef", "71:ab 95:(cd) 135:ef")]
    [InlineData("direction:rtl;text-align:left", "english line", "0:english 64:line")]
    [InlineData("direction:rtl;text-align:center", "english line", "27.5:english 91.5:line")]
    public void English_From_Right_To_Left_Keeps_Its_Order(string style, string content, string expected, int width = 151) =>
        AssertSeen(style, content, expected, width);

    /// <summary>
    /// With <c>unicode-bidi: plaintext</c> the text says which way a paragraph runs, whatever <c>direction</c> does.
    /// </summary>
    [Theory]
    [InlineData("direction:rtl;unicode-bidi:plaintext", "english line", "0:english 64:line")]
    [InlineData("unicode-bidi:plaintext", "NO PQ", "111:QP 135:ON")]
    [InlineData("unicode-bidi:plaintext", "12 NO", "111:ON 135:12")]
    [InlineData("unicode-bidi:plaintext;white-space:pre-line", "NO\nab\nPQ", "135:ON | 0:ab | 135:QP")]
    public void A_Plaintext_Paragraph_Runs_The_Way_Of_Its_Text(string style, string content, string expected, int width = 151) =>
        AssertSeen(style, content, expected, width);

    /// <summary>
    /// An override has every character run its way, digits too: this was "def 123 abc".
    /// </summary>
    [Theory]
    [InlineData("", "<b style='direction:rtl;unicode-bidi:bidi-override'>abc 123 def</b>", "0:fed 32:321 64:cba")]
    [InlineData("", "x <b style='direction:rtl;unicode-bidi:bidi-override'>abc</b> <b style='direction:rtl;unicode-bidi:bidi-override'>def g</b> y", "0:x 16:g 32:fed 64:cba 96:y")]
    [InlineData("direction:rtl;unicode-bidi:bidi-override", "abc 123", "95:321 127:cba")]
    [InlineData("", "x <b style='direction:rtl;unicode-bidi:isolate-override'>abc d</b> 12", "0:x 16:d 32:cba 64:12")]
    [InlineData("", "<b style='unicode-bidi:bidi-override'>NO PQ</b>", "0:NO 24:PQ")]
    public void An_Override_Turns_Every_Character(string style, string content, string expected, int width = 151) =>
        AssertSeen(style, content, expected, width);

    /// <summary>
    /// A number after an Arabic or Hebrew word is part of what runs from right to left, and is left of the word (UAX #9,
    /// W2 and I1). Its digits stay in their order. A hyphen has one number on both its sides after a Hebrew word and two
    /// after an Arabic one.
    /// </summary>
    [Theory]
    [InlineData("", "abc 123 AB 456 end", "0:abc 32:123 64:456 96:BA 120:end")]
    [InlineData("", "abc 123 NO 456 end", "0:abc 32:123 64:456 96:ON 120:end")]
    [InlineData("direction:rtl", "AB 123 test 456", "31:test 71:456 103:123 135:BA")]
    [InlineData("direction:rtl", "NO 123 test 456", "31:test 71:456 103:123 135:ON")]
    [InlineData("", "tel NO 12-34 cd", "0:tel 32:12-34 80:ON 104:cd")]
    [InlineData("", "tel AB 12-34 cd", "0:tel 32:34-12 80:BA 104:cd")]
    [InlineData("", "ab NO PQ 12.5 % RS", "0:ab 24:SR 48:% 64:12.5 104:QP 128:ON")]
    public void A_Number_After_A_Right_To_Left_Word_Is_Left_Of_It(string style, string content, string expected, int width = 151) =>
        AssertSeen(style, content, expected, width);

    /// <summary>
    /// Right-to-left words in a left-to-right line are in their own order, and the other way round.
    /// </summary>
    [Theory]
    [InlineData("", "ab NO PQ RS cd", "0:ab 24:SR 48:QP 72:ON 96:cd")]
    [InlineData("direction:rtl", "NO ab cd PQ", "63:QP 87:ab 111:cd 135:ON")]
    public void Words_That_Run_The_Other_Way_Are_In_Their_Own_Order(string style, string content, string expected, int width = 151) =>
        AssertSeen(style, content, expected, width);

    /// <summary>
    /// A word can hold characters that run either way.
    /// </summary>
    [Theory]
    [InlineData("", "ab NOP! cd", "0:ab 24:PON! 64:cd")]
    [InlineData("direction:rtl", "NOP! ab", "95:ab 119:!PON")]
    [InlineData("", "abNO PQcd", "0:abQP 40:ONcd")]
    [InlineData("direction:rtl", "NO-PQ ab", "87:ab 111:QP-ON")]
    public void A_Word_Is_Cut_Where_Its_Direction_Changes(string style, string content, string expected, int width = 151) =>
        AssertSeen(style, content, expected, width);

    /// <summary>
    /// <c>direction</c> on an inline element does nothing by itself.
    /// </summary>
    [Theory]
    [InlineData("", "ab <b style='direction:rtl'>cd ef</b>", "0:ab 24:cd 48:ef")]
    [InlineData("", "ab <b style='direction:rtl;unicode-bidi:embed'>cd NO</b> ef", "0:ab 24:ON 48:cd 72:ef")]
    [InlineData("", "ab NO <b style='unicode-bidi:isolate'>cd</b> PQ", "0:ab 24:QP 48:cd 72:ON")]
    [InlineData("", "NO <b>12</b> cd", "0:12 24:ON 48:cd")]
    [InlineData("", "NO <b style='unicode-bidi:isolate'>12</b> cd", "0:ON 24:12 48:cd")]
    [InlineData("", "ab <b style='unicode-bidi:plaintext'>NO cd</b> ef", "0:ab 24:cd 48:ON 72:ef")]
    public void An_Inline_Element_Embeds_Or_Isolates_What_Is_In_It(string style, string content, string expected, int width = 151) =>
        AssertSeen(style, content, expected, width);

    /// <summary>
    /// Each line is put in order for itself, in the direction of the paragraph.
    /// </summary>
    [Theory]
    [InlineData("", "ab NO PQ RS TU cd ef", "0:ab 24:SR 48:QP 72:ON | 0:UT 24:cd 48:ef", 100)]
    [InlineData("direction:rtl", "NO ab cd ef gh ij PQ", "12:ab 36:cd 60:ef 84:ON | 36:QP 60:gh 84:ij", 100)]
    [InlineData("unicode-bidi:plaintext", "NO PQ RS ab cd ef gh", "12:ab 36:SR 60:QP 84:ON | 36:cd 60:ef 84:gh", 100)]
    public void Each_Line_Is_Put_In_Order(string style, string content, string expected, int width = 151) =>
        AssertSeen(style, content, expected, width);

    /// <summary>
    /// Alignment, an indent and spaces that are kept.
    /// </summary>
    [Theory]
    [InlineData("text-align:center", "ab NO PQ", "43.5:ab 67.5:QP 91.5:ON")]
    [InlineData("text-align:right", "ab NO PQ cd", "63:ab 87:QP 111:ON 135:cd")]
    [InlineData("text-align:justify;text-align-last:justify", "ab NO PQ cd", "0:ab 45:QP 90:ON 135:cd")]
    [InlineData("direction:rtl;text-align:justify;text-align-last:justify", "NO ab cd PQ", "0:QP 45:ab 90:cd 135:ON")]
    [InlineData("text-indent:20px", "NO PQ ab", "20:QP 44:ON 68:ab")]
    [InlineData("direction:rtl;text-indent:20px", "ab cd NO", "67:ON 91:ab 115:cd")]
    [InlineData("white-space:pre-wrap", "ab NO  PQ cd", "0:ab 24:QP 56:ON 80:cd")]
    public void An_Aligned_Line_Is_Put_In_Order_Too(string style, string content, string expected, int width = 151) =>
        AssertSeen(style, content, expected, width);

    /// <summary>
    /// The left padding, border and margin of an element stay left of all that is in it.
    /// </summary>
    [Theory]
    [InlineData("", "ab NO <b style='padding:0 9px 0 4px'>PQ</b> RS cd", "0:ab 24:SR 52:QP 85:ON 109:cd", "48 29")]
    [InlineData("direction:rtl", "NO <b style='padding:0 9px 0 4px'>ab cd</b> PQ", "50:QP 78:ab 102:cd 135:ON", "74 53")]
    [InlineData("", "ab NO <b style='margin:0 9px 0 4px'>PQ</b> RS cd", "0:ab 24:SR 52:QP 85:ON 109:cd", "52 16")]
    public void The_Sides_Of_An_Element_Stay_Around_It(string style, string content, string expected, string boxes)
    {
        var block = AssertSeen(style, content, expected);

        Assert.Equal(boxes, RectanglesOf(block, "b"));
    }

    /// <summary>
    /// An inline-block is in the order as one character that has no direction, with its margins on their sides.
    /// </summary>
    [Theory]
    [InlineData("", "ab NO * PQ cd", "0:ab 24:QP 76:ON 100:cd", "48 20")]
    [InlineData("direction:rtl", "NO ab * cd PQ", "35:QP 59:ab 111:cd 135:ON", "83 20")]
    [InlineData("direction:rtl", "ab * cd", "83:ab 135:cd", "107 20")]
    [InlineData("", "NO <u style='display:inline-block;width:20px;height:10px;margin:0 11px 0 5px'></u> PQ", "0:QP 68:ON", "29 20")]
    [InlineData("direction:rtl", "ab <u style='display:inline-block;width:20px;height:10px;margin:0 11px 0 5px'></u> cd", "67:ab 135:cd", "96 20")]
    public void An_Inline_Block_Is_One_Character_Among_The_Others(string style, string content, string expected, string boxes)
    {
        var block = AssertSeen(style, content, expected);

        Assert.Equal(boxes, RectanglesOf(block, "u"));
    }

    /// <summary>
    /// An empty element is where the text that comes after it starts.
    /// </summary>
    [Theory]
    [InlineData("direction:rtl", "<s style='padding:0 2px'></s>abcd xyz", "87:abcd 127:xyz", "83 4")]
    [InlineData("direction:rtl", "abc xyz <s style='padding:0 2px'></s>", "95:abc 127:xyz", "91 4")]
    [InlineData("direction:rtl", "abc <s style='padding:0 2px'></s>def", "91:abc 127:def", "123 4")]
    [InlineData("", "ab NO <s style='padding:0 2px'></s>PQ cd", "0:ab 24:QP 52:ON 76:cd", "40 4")]
    [InlineData("", "NO <s style='padding:0 2px'></s>cd", "0:ON 28:cd", "24 4")]
    [InlineData("", "ab <s style='padding:0 2px'></s>NO", "0:ab 24:ON", "40 4")]
    public void An_Empty_Element_Is_Beside_The_Text_After_It(string style, string content, string expected, string boxes)
    {
        var block = AssertSeen(style, content, expected);

        Assert.Equal(boxes, RectanglesOf(block, "s"));
    }

    /// <summary>Laid out again, and again in another width, lines are cut and put in order as at first.</summary>
    [Fact]
    public void Lines_Laid_Out_Again_Are_Put_In_Order_Again()
    {
        const string Content = "ab NOP! 12.5 QR <b style='direction:rtl;unicode-bidi:bidi-override'>cd 34</b>";
        var block = AssertSeen("", Content, Seen(new InlineTestBlock(Encode(Content))));
        string narrow = Seen(new InlineTestBlock(Encode(Content), width: 90)), wide = Seen(block);
        block.Layout();
        Assert.Equal(wide, Seen(block));

        block.Block.Width = "90px";
        block.Layout();
        Assert.Equal(narrow, Seen(block));

        block.Block.Width = "151px";
        block.Layout();
        Assert.Equal(wide, Seen(block));
    }

    /// <summary>In vertical text the order goes from the top down.</summary>
    [Fact]
    public void Vertical_Text_Is_Put_In_Order_Too()
    {
        var block = new InlineTestBlock(Encode("ab NO PQ cd"), "writing-mode:vertical-rl;height:151px");

        Assert.Equal("0:ab 24:QP 48:ON 72:cd", string.Join(' ', WordsIn(block.Block).Where(word => !word.IsSpaces)
            .OrderBy(word => word.Top).Select(word => $"{Number(word.Top - block.Block.ClientTop)}:{SeenOf(word)}")));
    }

    /// <summary>
    /// What is drawn of a word that is cut: right-to-left letters in the order of the text, which what draws them turns
    /// round, and anything else in the order that it is seen in, brackets as their mirror images.
    /// </summary>
    [Theory]
    [InlineData("abc", "222", "abc")]
    [InlineData("abc", "111", "cba")]
    [InlineData("a(b", "111", "b)a")]
    [InlineData("e\u0301f", "111", "fe\u0301")]
    [InlineData("שלום!", "11110", "שלום !")]
    [InlineData("שלום!", "11111", "שלום!")]
    [InlineData("(שלום)", "111111", ") שלום (")]
    [InlineData("שב", "22", "ש ב")]
    [InlineData("بيت12", "11122", "بيت 12")]
    [InlineData("\u0663\u0664", "22", "\u0663 \u0664")]
    public void What_Is_Drawn_Of_A_Word(string text, string levels, string pieces) =>
        Assert.Equal(pieces, string.Join(' ', BidiParagraphs.PiecesOf(text, levels.Select(level => (byte)(level - '0')).ToArray())
            .Select(piece => piece.DrawnText ?? text[piece.Start..piece.End])));

    private static readonly string InlineBlock = "<u style='display:inline-block;width:20px;height:10px'/>";

    private const string Arabic = "ابتثجحخدذرزسش", Hebrew = "אבגדהוזחטילמנ";

    private static InlineTestBlock AssertSeen(string style, string content, string expected, int width = 151)
    {
        var block = new InlineTestBlock(Encode(content), style, width);

        Assert.Equal(expected, Seen(block));
        return block;
    }

    private static string Encode(string content) =>
        string.Concat(content.Select(c => c is >= 'A' and <= 'Z' ? (Arabic + Hebrew)[c - 'A'] : c)).Replace("*", InlineBlock);

    private static string Seen(InlineTestBlock block) => string.Join(" | ", block.Block.LineBoxes.Select(line =>
    {
        string seen = "";
        double end = double.NaN;
        foreach (var word in line.Words.Where(word => !word.IsSpaces && !word.IsImage && word.Width > 0).OrderBy(word => word.Left))
        {
            double left = word.Left - block.Block.ClientLeft;
            if (!(Math.Abs(left - end) < 0.1))
                seen += $"{(seen.Length > 0 ? " " : "")}{Number(left)}:";

            seen += SeenOf(word);
            end = left + word.Width;
        }

        return seen;
    }));

    /// <summary>What a font shows of the word: right-to-left letters, and what is with them, the other way round.</summary>
    private static string SeenOf(CssRect word)
    {
        string text = word.DrawnText!;
        var letters = text.Select(c => (Arabic + Hebrew).IndexOf(c) is >= 0 and int at ? (char)('A' + at) : c);
        return string.Concat(letters.Any(char.IsAsciiLetterUpper) ? letters.Reverse() : letters);
    }

    private static string RectanglesOf(InlineTestBlock block, string name) => string.Join(" | ", BoxesIn(block.Block)
        .Where(box => box.HtmlTag?.Name == name).SelectMany(box => box.Rectangles.Values)
        .Select(rectangle => $"{Number(rectangle.X - block.Block.ClientLeft)} {Number(rectangle.Width)}"));

    private static IEnumerable<CssBox> BoxesIn(CssBox box) => box.Boxes.SelectMany(child => BoxesIn(child).Prepend(child));

    private static IEnumerable<CssRect> WordsIn(CssBox box) => box.Words.Concat(box.Boxes.SelectMany(WordsIn));

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
