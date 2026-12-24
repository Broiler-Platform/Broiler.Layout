using System.Text;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A line that <c>white-space</c> keeps from breaking counts whole in the least width of the box it is in, its min-content
/// width (CSS Sizing 3 §5.1), across the inline elements on it and as far as it may not break. So does a box that
/// <c>width: max-content</c> keeps as wide as its widest line.
/// </summary>
/// <remarks>
/// <para>
/// That width was the one of the longest word, whatever the <c>white-space</c>. What is sized by it was too narrow where there
/// was little room, and the text ran out of it: in 100px, a float around "some words of text" with <c>nowrap</c> was 100px
/// wide, and a <c>width: min-content</c> box around it 40px, where browsers make both 144px wide.
/// </para>
/// <para>
/// All sizes are Chromium 159's for the same markup, in a font of the same metrics: a character is 8px wide, and a line 16px
/// tall. A few rows are controls, which pass before and after.
/// </para>
/// </remarks>
public sealed class UnbrokenLineWidthTests
{
    /// <summary>It is 144px wide on one line, and 40px by its longest word.</summary>
    private const string Text = "some words of text";

    private const string NoWrap = "<b style='white-space:nowrap'>", Wraps = "<b style='white-space:normal'>", Pre = "<b style='white-space:pre'>";

    private const string InlineBlock = "<i style='display:inline-block'>";

    /// <summary>
    /// What shrinks to fit or goes by its content in another way is as wide as the line, or as the box with
    /// <c>width: max-content</c> in it, where there is less room, and one line tall.
    /// </summary>
    [Theory]
    [InlineData("100px", "<div style='float:left;white-space:nowrap'>{0}</div>")]
    [InlineData("100px", "<div style='display:inline-block;white-space:nowrap'>{0}</div>")]
    [InlineData("100px", "<div style='display:inline-table;white-space:nowrap'>{0}</div>")]
    [InlineData("100px", "<section style='display:block;position:relative'><div style='position:absolute;white-space:nowrap'>{0}</div></section>")]
    [InlineData("100px", "<section style='display:flex'><div style='white-space:nowrap'>{0}</div></section>")]
    [InlineData("100px", "<section style='display:flex;flex-direction:column;align-items:flex-start'><div style='white-space:nowrap'>{0}</div></section>")]
    [InlineData("100px", "<section style='display:table'><p style='display:table-row'><div style='display:table-cell;white-space:nowrap'>{0}</div></p></section>")]
    [InlineData("500px", "<div style='width:min-content;white-space:nowrap'>{0}</div>")]
    [InlineData("500px", "<div style='width:50px;min-width:min-content;white-space:nowrap'>{0}</div>")]
    [InlineData("100px", "<div style='float:left'><p style='display:block;width:max-content'>{0}</p></div>")]
    [InlineData("100px", "<section style='display:flex'><div><p style='display:block;width:max-content'>{0}</p></div></section>")]
    [InlineData("100px", "<div style='width:fit-content;white-space:nowrap'>{0}</div>")]
    [InlineData("100px", "<section style='display:grid'><div style='white-space:nowrap'>{0}</div></section>")]
    [InlineData("100px", "<div style='float:left;white-space:pre'>{0}</div>")]
    [InlineData("100px", "<div style='float:left'>" + NoWrap + "{0}</b></div>")]
    [InlineData("100px", "<div style='display:flex;float:left'><p style='display:block;white-space:nowrap'>{0}</p></div>")]
    public void A_Box_Is_As_Wide_As_The_Line_In_It(string room, string markup) =>
        Assert.Equal("144x16", Lay(room, string.Format(markup, Text))[0]);

    private const string Vertical = "writing-mode:vertical-rl;";

    private const string AsHighAsItsLine = $"<div style='{Vertical}height:max-content'>{Text}</div>";

    /// <summary>
    /// Vertical text is as high as its line then. The sizes are those of a box in a block that is 200px wide, and as high as it
    /// says, and of the box in it. A flex column stretches its items to its own length, whatever is in them, and the line runs
    /// out of them. What wraps in a box that does not goes by the height there is.
    /// </summary>
    [Theory]
    [InlineData("height:100px", "float:left;white-space:nowrap", Text, "16x144")]
    [InlineData("height:100px", "display:inline-block;white-space:nowrap", Text, "16x144")]
    [InlineData("height:100px;position:relative", "position:absolute;white-space:nowrap", Text, "16x144")]
    [InlineData("height:100px", "display:inline-block;white-space:nowrap", $"{Wraps}{Text}</b>", "32x100")]
    [InlineData(Vertical + "height:100px;display:flex", "white-space:nowrap", Text, "200x144")]
    [InlineData(Vertical + "height:100px;display:grid", "white-space:nowrap", Text, "200x144")]
    [InlineData(Vertical + "height:400px", "height:min-content;white-space:nowrap", Text, "16x144")]
    [InlineData(Vertical + "height:400px", "height:50px;min-height:min-content;white-space:nowrap", Text, "16x144")]
    [InlineData(Vertical + "height:100px", "float:left", AsHighAsItsLine, "16x144 16x144")]
    [InlineData(Vertical + "height:100px;display:flex", "", AsHighAsItsLine, "200x144 16x144")]
    [InlineData(Vertical + "height:100px;display:flex;flex-direction:column", "white-space:nowrap", Text, "16x100")]
    [InlineData(Vertical + "height:100px;display:flex;flex-direction:column", "", AsHighAsItsLine, "16x100 16x144")]
    public void Vertical_Text_Is_As_High_As_The_Line_In_It(string block, string box, string content, string sizes) => Assert.Equal(sizes,
        string.Join(" ", Lay("200px", $"<section style='display:block;width:200px;{block}'><div style='{Vertical}{box}'>{content}</div></section>")));

    /// <summary>
    /// In text that wraps, a part that does not goes on into what comes after it, as far as there is nothing to break at. A space
    /// in the part is no place to break, but one after it is, and so is a hyphen at its end.
    /// </summary>
    [Theory]
    [InlineData($"{NoWrap}aa bb</b> cc", 40)]
    [InlineData($"{NoWrap}aa bb</b>cc", 56)]
    [InlineData($"{NoWrap}aa bb </b>cc", 64)]
    [InlineData($"{NoWrap}aa bb </b> cc", 40)]
    [InlineData($"cc {NoWrap}aa bb</b>", 40)]
    [InlineData($"cc{NoWrap} aa bb</b>", 64)]
    [InlineData($"dd cc{NoWrap}aa bb</b>ee ff", 72)]
    [InlineData($"{NoWrap}aa bb</b>{NoWrap}cc dd</b>", 80)]
    [InlineData($"{NoWrap}aa bb</b> {NoWrap}cc dd</b>", 40)]
    [InlineData($"{NoWrap}aa bb-</b>cc", 48)]
    [InlineData($"{NoWrap}<u>aa bb</u> <u>cc</u></b>dd ee", 80)]
    [InlineData($"{NoWrap}aa bb<br>cc dd ee</b>ff", 80)]
    [InlineData($"{NoWrap}aa<wbr>bb cc</b> dd", 40)]
    [InlineData($"{NoWrap}aa {InlineBlock}bb</i></b>cc", 40)]
    [InlineData($"{NoWrap}aa {InlineBlock}bb</i> </b>cc", 64)]
    [InlineData($"{InlineBlock}bb</i>{NoWrap}aa cc</b>", 40)]
    [InlineData($"{Pre}aa bb&#10;cc dd ee</b>ff", 80)]
    [InlineData($"ff{Pre}aa bb&#10;cc dd ee</b>", 64)]
    [InlineData("aa <b>bbb</b> c", 24)]
    public void A_Part_That_Does_Not_Wrap_Goes_On_To_The_Next_Break(string content, int width) => AssertLeastWidth(width, "", content);

    /// <summary>
    /// In a box that does not wrap, the line breaks only in the parts that do, and at a <c>&lt;wbr&gt;</c>. An inline-block is
    /// on it with the least width of its own, and a float is beside it. Blocks have lines of their own.
    /// </summary>
    [Theory]
    [InlineData("aa <b>bb</b> <i>cc</i> dd", 88)]
    [InlineData(" aa bb ", 40)]
    [InlineData("aa-bb cc", 64)]
    [InlineData($"aa {Wraps}bbb cccc</b> d", 48)]
    [InlineData($"aa{Wraps}bb cc</b>dd", 32)]
    [InlineData($"aa {Wraps}bbb</b> cccc", 48)]
    [InlineData($"aa bb{Wraps} </b>cc dd e", 56)]
    [InlineData("aa bb<br>cc dd ee", 64)]
    [InlineData("aa<wbr>bb cc", 40)]
    [InlineData($"{InlineBlock}aa bb</i> {InlineBlock}cc</i>", 64)]
    [InlineData("aa <i style='display:inline-block;white-space:normal'>bb ccc</i> dd", 72)]
    [InlineData("aa <i style='display:inline-block;max-width:30px'>cc dd ee</i> bb", 78)]
    [InlineData("aaa <i style='position:absolute'>x</i> bbb", 56)]
    [InlineData("aaa bb<i style='float:left'>xx yyyyyyyyy</i> cc", 96)]
    [InlineData("<i style='float:left;white-space:normal'>xx yyyyyyyyyyyy</i>aaa bb", 96)]
    [InlineData("aa bb<div>cc dd ee</div>ff gg", 64)]
    [InlineData("<div style='padding-left:5px;margin-right:7px'>cc dd ee</div>", 76)]
    [InlineData("<div style='white-space:normal'>cc dd ee</div>ff gg", 40)]
    [InlineData("<div style='overflow:hidden'>cc dd ee</div>", 64)]
    [InlineData("<div style='width:30px'>cc dd ee</div>", 30)]
    [InlineData("<div style='max-width:30px'>cc dd ee</div>", 30)]
    [InlineData("<div style='min-width:80px'>cc dd ee</div>", 80)]
    public void A_Line_In_A_Box_That_Does_Not_Wrap_Breaks_Only_In_Parts_That_Do(string content, int width) =>
        AssertLeastWidth(width, "white-space:nowrap", content);

    /// <summary>
    /// <c>pre</c> breaks the line at line feeds alone, and keeps every space on it. <c>pre-wrap</c> and <c>pre-line</c> wrap, and
    /// under the first, spaces hang at the end of a line, but not under <c>break-spaces</c>.
    /// </summary>
    [Theory]
    [InlineData("pre", "some words&#10;of text", 80)]
    [InlineData("pre", "aaa  bbb &#10; cc", 72)]
    [InlineData("pre", $"{Wraps}aaa n</b> bbbb", 40)]
    [InlineData("pre", $"aaa {Wraps}bbb</b> ccc", 56)]
    [InlineData("pre-wrap", "some words&#10;of text", 40)]
    [InlineData("pre-line", "some words&#10;of text", 40)]
    [InlineData("break-spaces", "aaa bbb", 32)]
    [InlineData("normal", "aaaaa <b style='white-space:pre-wrap;padding-left:5px'> bbb</b>", 45)]
    [InlineData("normal", $"aaa{Pre} bbb</b>", 56)]
    [InlineData("nowrap", "<b style='white-space:pre-wrap'>aaa </b>bbb", 24)]
    public void Line_Feeds_And_Spaces_Count_As_They_Are_Kept(string whiteSpace, string content, int width) =>
        AssertLeastWidth(width, $"white-space:{whiteSpace}", content);

    /// <summary>
    /// Whether a line breaks between two pieces, by the <c>white-space</c> of the box around both, and of an element around each,
    /// or no element. For each pair of <see cref="Pieces"/>, a <c>J</c> for each of <see cref="Spaces"/> that joins them, and
    /// a <c>B</c> for one that they break at. A dot is for one that is the same as another, without an element in between.
    /// </summary>
    public static TheoryData<string, string, string, string> Pairs => new()
    {
        { "nowrap", "", "", "JJ...... JJ...... JJ...... JJ...... JJ......" },
        { "nowrap", "", "nowrap", "JJ.J..J. JJ.J..J. JJ.J..J. JJ.J..J. JJ.J..J." },
        { "nowrap", "", "normal", "JJ.B..B. JJ.B..B. JJ.B..B. JJ.B..B. JJ.B..B." },
        { "nowrap", "nowrap", "", "JJ.J..J. JJ.J..J. JJ.J..J. JJ.J..J. JJ.J..J." },
        { "nowrap", "nowrap", "nowrap", "JJJJJJJJ JJJJJJJJ JJJJJJJJ JJJJJJJJ JJJJJJJJ" },
        { "nowrap", "nowrap", "normal", "JJJBJBBB JJJBJBBB JJJBJBBB JJJBJBBB JJJBJBBB" },
        { "nowrap", "normal", "", "JB.B..B. BB.B..B. BB.B..B. BB.B..B. BB.B..B." },
        { "nowrap", "normal", "nowrap", "JBBJBBBB BBBJBBBB BBBBBBBB BBBJBBBB BBBBBBBB" },
        { "nowrap", "normal", "normal", "JBBBBBBB BBBBBBBB BBBBBBBB BBBBBBBB BBBBBBBB" },
        { "normal", "", "", "JB...... BB...... BB...... BB...... BB......" },
        { "normal", "", "nowrap", "JB.J..B. BB.J..B. BB.B..B. BB.J..B. BB.B..B." },
        { "normal", "", "normal", "JB.B..B. BB.B..B. BB.B..B. BB.B..B. BB.B..B." },
        { "normal", "nowrap", "", "JJ.B..B. BJ.B..B. BJ.B..B. BJ.B..B. BJ.B..B." },
        { "normal", "nowrap", "nowrap", "JJBJBBJB BJBJBBJB BJBJBBJB BJBJBBJB BJBJBBJB" },
        { "normal", "nowrap", "normal", "JJBBBBBB BJBBBBBB BJBBBBBB BJBBBBBB BJBBBBBB" },
        { "normal", "normal", "", "JB.B..B. BB.B..B. BB.B..B. BB.B..B. BB.B..B." },
        { "normal", "normal", "nowrap", "JBBJBBBB BBBJBBBB BBBBBBBB BBBJBBBB BBBBBBBB" },
        { "normal", "normal", "normal", "JBBBBBBB BBBBBBBB BBBBBBBB BBBBBBBB BBBBBBBB" },
    };

    /// <summary>The first is 24px wide, and the second 40px: words, one that a line may break after, and inline-blocks.</summary>
    private static readonly (string First, string Second)[] Pieces =
    [
        ("aaa", "bbbbb"),
        ("aa-", "bbbbb"),
        ("<u style='display:inline-block;width:24px;height:4px'></u>", "bbbbb"),
        ("aaa", "<u style='display:inline-block;width:40px;height:4px'></u>"),
        ("<u style='display:inline-block;width:24px;height:4px'></u>", "<u style='display:inline-block;width:40px;height:4px'></u>"),
    ];

    /// <summary>The white space at the end of the first element, between the two, and at the start of the second.</summary>
    private static readonly (string InFirst, string Between, string InSecond)[] Spaces =
        [("", "", ""), (" ", "", ""), ("", " ", ""), ("", "", " "), (" ", " ", ""), ("", " ", " "), (" ", "", " "), (" ", " ", " ")];

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Whether_A_Line_Breaks_Goes_By_The_Boxes_It_Comes_Out_Of_And_The_Spaces(string around, string first, string second, string expected)
    {
        var breaks = new StringBuilder();

        foreach (var pieces in Pieces)
        {
            foreach (var (inFirst, between, inSecond) in Spaces)
            {
                bool isTheSame = first.Length == 0 && between.Length > 0 || second.Length == 0 && between.Length > 0
                    || first.Length == 0 && second.Length == 0 && inSecond.Length > 0;

                if (isTheSame)
                {
                    breaks.Append('.');
                    continue;
                }

                string content = Element(first, pieces.First + inFirst) + between + Element(second, inSecond + pieces.Second);
                breaks.Append(LeastWidth($"white-space:{around}", content) > 48 ? 'J' : 'B');
            }

            breaks.Append(' ');
        }

        Assert.Equal(expected, breaks.ToString().TrimEnd());

        static string Element(string whiteSpace, string content) =>
            whiteSpace.Length == 0 ? content : $"<b style='white-space:{whiteSpace}'>{content}</b>";
    }

    /// <summary>
    /// So it does in elements in elements: a line breaks at a space right after the end of one that wraps, whatever is around it,
    /// but not where another has begun since. An empty one that wraps, with another in it, is no break without a space.
    /// </summary>
    [Theory]
    [InlineData($"{Wraps}{NoWrap}aaa</b></b> bbbbb", 40)]
    [InlineData($"{NoWrap}{Wraps}aaa</b></b> bbbbb", 40)]
    [InlineData($"{Wraps}aaa</b>{NoWrap}</b> bbbbb", 72)]
    [InlineData($"{NoWrap}aaa{Wraps}</b></b> bbbbb", 40)]
    [InlineData($"aaa {Wraps}</b> bbbbb", 72)]
    [InlineData($"aaa-{Wraps}</b>bbbbb", 72)]
    [InlineData($"{NoWrap}{NoWrap}aaa-</b></b>bbbbb", 72)]
    [InlineData("aaa<b><wbr></b>bbbbb", 40)]
    [InlineData($"aaa-{Wraps}<i></i></b>bbbbb", 72)]
    [InlineData($"{InlineBlock}aaa</i>{Wraps}<i></i></b>bbbbb", 64)]
    [InlineData($"aaa-{Wraps}<i></i></b> bbbbb", 40)]
    public void So_It_Does_In_Nested_Elements(string content, int width) => AssertLeastWidth(width, "white-space:nowrap", content);

    /// <summary>
    /// The margin, border and padding of an inline box are on the line that it begins on and on the one it ends on, not beside
    /// each of its words. A line that breaks before the first word in a box breaks before the box, unless the space is in the box,
    /// and one that breaks after the last word breaks after the box, and after an empty one.
    /// </summary>
    [Theory]
    [InlineData("aaa <b style='padding-left:5px'>bbbbb</b>", 45)]
    [InlineData("aaa<b style='padding-left:5px'> bbbbb</b>", 40)]
    [InlineData("aaaaaaa<b style='padding-left:5px'> bbbbb</b>", 61)]
    [InlineData("aaaaaaa <b style='padding-left:5px'> bbbbb</b>", 56)]
    [InlineData("aaaaaaa-<b style='padding-left:5px'>bb</b>", 64)]
    [InlineData("aaaaaaa<b style='padding-left:5px'><wbr>bb</b>", 61)]
    [InlineData("<u style='display:inline-block;width:16px'></u><b style='padding-left:5px'> bbbbb</b>", 45)]
    [InlineData("<b style='padding-right:5px'>aaaaaaa </b>bb", 61)]
    [InlineData("<b style='padding-right:5px'>aa </b>bbbbb", 40)]
    [InlineData("aaaaaaa <i style='padding-left:5px'></i>bb", 61)]
    [InlineData("aaaaaaa <b style='padding-left:5px'><i style='padding-left:3px'></i>bb</b>", 64)]
    [InlineData("aaaaaaa <i style='padding-left:3px'></i><b style='padding-left:5px'>bb</b>", 59)]
    [InlineData("aaaaaaa<b style='padding-left:5px'> <i style='padding-left:3px'>bb</i></b>", 61)]
    [InlineData($"{NoWrap}aaaaaaa </b><i style='padding-left:5px'> bb</i>", 61)]
    [InlineData("<b style='padding-left:5px;padding-right:7px'>aaaaa bb</b>", 45)]
    [InlineData("<b style='padding-left:5px;padding-right:7px'>aaaaaa bb cccccc</b>", 55)]
    [InlineData("<b style='margin-left:-5px;margin-right:-7px'>aaaaa bb</b>", 35)]
    [InlineData("<b style='padding-left:50px'></b> aaa", 74)]
    [InlineData("aaa <b style='padding-left:50px'></b> bb", 74)]
    [InlineData("<b style='white-space:nowrap;padding-left:5px;padding-right:7px'>aa bb</b>cc", 68)]
    public void The_Sides_Of_An_Inline_Box_Are_On_The_Lines_It_Begins_And_Ends_On(string content, int width) =>
        AssertLeastWidth(width, "", content);

    /// <summary>
    /// Where a line may break right after a text, or ends there, Chromium puts what ends with the text beside the widest of its words,
    /// not beside the last. The first word is not among them if something is on the line before it.
    /// </summary>
    [Theory]
    [InlineData("<b style='padding-right:7px'>aa bbbbb cc</b>", 47)]
    [InlineData("<b style='padding-right:7px'>bbbbb aa</b>", 47)]
    [InlineData("<b style='padding-left:1px;padding-right:7px'>bbbbb aa</b>", 41)]
    [InlineData("<i style='padding-right:3px'><b style='padding-right:7px'>aa bbbbb cc</b></i>", 50)]
    [InlineData("<b style='padding-right:7px'>aa bbbbb cc</b><br>x", 47)]
    [InlineData("<b style='padding-right:7px'>aa bbbbb cc </b>dd", 47)]
    [InlineData("<b style='white-space:pre-wrap;padding-right:7px'>aa bbbbb cc </b>dd", 47)]
    [InlineData("<b style='padding-right:7px'>aa bbbbb cc</b> dd", 40)]
    [InlineData("<b style='white-space:pre-wrap;padding-right:7px'>aa bbbbb cc </b> dd", 40)]
    [InlineData("aa bbbbb cc <b style='white-space:pre-wrap;padding-left:9px'> dd</b>", 40)]
    [InlineData("<b style='padding-right:7px'>aa bbbbb cc</b>dd", 40)]
    [InlineData("<b style='padding-right:7px'>aa <i>bbbbb</i> cc</b>", 40)]
    public void What_Ends_With_A_Text_Is_Beside_The_Widest_Of_Its_Words(string content, int width) => AssertLeastWidth(width, "", content);

    /// <summary>
    /// A box with <c>width: max-content</c> does not get narrower in one that goes by its content, and one with
    /// <c>min-content</c> no wider. Limits of its own hold it all the same, also those that go by the content.
    /// </summary>
    [Theory]
    [InlineData("width:max-content", "144x16")]
    [InlineData("width:min-content", "40x64")]
    [InlineData("width:fit-content", "100x32")]
    [InlineData("width:max-content;padding-left:5px;box-sizing:border-box", "149x16")]
    [InlineData("width:max-content;min-width:60px", "144x16")]
    [InlineData("width:max-content;max-width:60px", "60x48")]
    [InlineData("width:max-content;max-width:min-content", "40x64")]
    [InlineData("width:max-content;max-width:fit-content", "100x32")]
    [InlineData("width:max-content;min-width:fit-content", "144x16")]
    [InlineData("width:min-content;min-width:max-content", "144x16")]
    [InlineData("width:min-content;min-width:fit-content", "100x32")]
    public void A_Box_As_Wide_As_Its_Content_Makes_The_Box_Around_It_As_Wide(string style, string size)
    {
        foreach (string around in (string[])["float:left", "display:inline-block", "width:fit-content", "position:absolute"])
        {
            string markup = $"<section style='display:block;position:relative'><div style='{around}'><div style='{style}'>{Text}</div></div></section>";
            Assert.Equal($"{around}: {size} {size}", $"{around}: {string.Join(" ", Lay("100px", markup))}");
        }

        foreach (string box in (string[])["float:left", "display:inline-block"])
            Assert.Equal(size, Lay("100px", $"<div style='float:left'><div style='{box};{style}'>{Text}</div></div>")[0]);
    }

    /// <summary>So it does in a flex container, in a table and in a grid.</summary>
    [Theory]
    [InlineData("<div style='float:left'><div style='display:flex'><div style='width:max-content'>{0}</div></div></div>", "144x16 144x16 144x16")]
    [InlineData("<div style='float:left'><div style='display:flex;flex-direction:column'><div style='width:max-content'>{0}</div></div></div>", "144x16 144x16 144x16")]
    [InlineData("<div style='float:left'><div style='display:flex;width:max-content'><div>{0}</div><div>ab cd</div></div></div>", "184x16 184x16 144x16 40x16")]
    [InlineData("<div style='display:flex'><div><div style='width:max-content'>{0}</div></div></div>", "100x16 144x16 144x16")]
    [InlineData("<div style='display:flex'><div style='width:max-content'>{0}</div></div>", "100x32 100x32")]
    [InlineData("<div style='display:grid'><div><div style='width:max-content'>{0}</div></div></div>", "100x16 144x16 144x16")]
    [InlineData("<div style='display:table'><p style='display:table-row'><div style='display:table-cell'><div style='width:max-content'>{0}</div></div></p></div>", "144x16 144x16 144x16")]
    [InlineData("<div style='display:table'><p style='display:table-row'><div style='display:table-cell;width:max-content'>{0}</div></p></div>", "100x32 100x32")]
    public void So_It_Does_In_Containers_Of_Every_Kind(string markup, string sizes) =>
        Assert.Equal(sizes, string.Join(" ", Lay("100px", string.Format(markup, Text))));

    /// <summary>
    /// The columns of a grid go by the pieces that a line in it breaks into, where only a part of it wraps: "some words" is 80px
    /// wide. A grid took the whole line for one, 144px, in the items that it measured with a workaround.
    /// </summary>
    [Theory]
    [InlineData("50px", "min-content 1fr", "50x32 80x32 8x32")]
    [InlineData("50px", "auto auto", "50x32 80x32 8x32")]
    [InlineData("50px", "max-content 1fr", "50x16 144x16 8x16")]
    [InlineData("300px", "min-content 1fr", "300x32 80x32 220x32")]
    [InlineData("300px", "max-content 1fr", "300x16 144x16 156x16")]
    public void The_Columns_Of_A_Grid_Go_By_The_Pieces_Of_A_Line(string room, string columns, string sizes) => Assert.Equal(sizes,
        string.Join(" ", Lay(room, $"<div style='display:grid;grid-template-columns:{columns}'><div style='white-space:nowrap'>some words{Wraps} of text</b></div><div>c</div></div>")));

    /// <summary>
    /// A table cell is held to its <c>max-width</c> and <c>min-width</c>, and its own <c>width</c> to the first, where they are
    /// lengths. The sizes are those of the table, the cell, and one beside it that holds "xx".
    /// </summary>
    /// <remarks>
    /// It took no notice of them. With <c>max-width: 0</c>, <c>overflow: hidden</c> and an ellipsis, the usual way to cut a line off
    /// in a cell, that went well as long as only the longest word had to fit: the whole line would push the table wide open.
    /// </remarks>
    [Theory]
    [InlineData("", "max-width:0", "16x16 0x16 16x16")]
    [InlineData("", "max-width:60px", "76x16 60x16 16x16")]
    [InlineData("", "max-width:60px;padding-left:5px", "81x16 65x16 16x16")]
    [InlineData("", "max-width:60px;padding-left:5px;box-sizing:border-box", "76x16 60x16 16x16")]
    [InlineData("", "max-width:200px", "160x16 144x16 16x16")]
    [InlineData("", "max-width:50%", "160x16 144x16 16x16")]
    [InlineData("", "max-width:min-content", "160x16 144x16 16x16")]
    [InlineData("", "min-width:200px", "216x16 200x16 16x16")]
    [InlineData("", "min-width:90px;max-width:60px", "106x16 90x16 16x16")]
    [InlineData("", "width:120px;max-width:60px", "76x16 60x16 16x16")]
    [InlineData("", "width:30px", "160x16 144x16 16x16")]
    [InlineData("", "white-space:normal;max-width:60px", "76x48 60x48 16x48")]
    [InlineData("", "white-space:normal;width:30px;min-width:60px", "76x48 60x48 16x48")]
    [InlineData("width:100px;", "max-width:0", "100x16 0x16 100x16")]
    [InlineData("width:100px;", "max-width:60px", "100x16 78.9x16 21.1x16")]
    [InlineData("width:100px;", "max-width:0;width:100%", "100x16 84x16 16x16")]
    public void A_Table_Cell_Is_Held_To_Its_Limits(string table, string cell, string sizes)
    {
        string markup = $"<div style='display:table;{table}'><p style='display:table-row'>"
            + $"<div style='display:table-cell;white-space:nowrap;overflow:hidden;{cell}'>{Text}</div><div style='display:table-cell'>xx</div></p></div>";

        Assert.Equal(sizes, string.Join(" ", Lay("100px", markup)));
    }

    /// <summary>So it is where the table is measured for a float around it, which has no room.</summary>
    [Theory]
    [InlineData("max-width:0", "16x16 16x16 0x16 16x16")]
    [InlineData("max-width:60px", "76x16 76x16 60x16 16x16")]
    [InlineData("min-width:200px", "216x16 216x16 200x16 16x16")]
    [InlineData("width:120px;max-width:60px", "76x16 76x16 60x16 16x16")]
    [InlineData("white-space:normal;max-width:60px", "56x64 56x64 40x64 16x64")]
    [InlineData("white-space:normal;min-width:70px", "86x48 86x48 70x48 16x48")]
    [InlineData("white-space:normal;max-width:20px", "36x64 36x64 20x64 16x64")]
    public void A_Table_Is_Measured_With_The_Limits_Of_Its_Cells(string cell, string sizes) => Assert.Equal(sizes,
        string.Join(" ", Lay("0px", "<div style='float:left'><div style='display:table'><p style='display:table-row'>"
            + $"<div style='display:table-cell;white-space:nowrap;{cell}'>{Text}</div><div style='display:table-cell'>xx</div></p></div></div>")));

    /// <summary>
    /// A cell is as wide at least as the boxes in it, and not as a word that runs out of them. It was as wide as its longest
    /// word, 80px here, with the padding around that. The sizes are those of the table, its cells, and the box in the first.
    /// </summary>
    [Theory]
    [InlineData("20px", "<div style='width:30px'>aaaaaaaaaa bb</div>", "", "30x32 30x32 30x32")]
    [InlineData("20px", "<div style='max-width:30px'>aaaaaaaaaa bb</div>", "", "30x32 30x32 30x32")]
    [InlineData("20px", "<div style='padding-left:5px;margin-left:-9px'>aaaaaaaaaa bb</div>", "", "76x32 76x32 85x32")]
    [InlineData("20px", "<b style='padding-left:5px;padding-right:7px'>aaaaaaaaaa bb</b>", "", "85x32 85x32")]
    [InlineData("20px", "aaaaaaaaaa bb", "", "80x32 80x32")]
    [InlineData("100px", $"{NoWrap}aaaa bbbb</b>", "<div style='display:table-cell'>cccc dddd eeee</div>", "104x48 72x48 32x48")]
    [InlineData("200px", "<div style='width:30px'>aaaaaaaaaa bb</div>",
        "<div style='display:table-cell;white-space:nowrap'>some words of text here too</div>", "246x32 30x32 30x32 216x32")]
    public void A_Cell_Is_As_Wide_As_The_Boxes_In_It(string room, string content, string nextCell, string sizes) => Assert.Equal(sizes,
        string.Join(" ", Lay(room, $"<div style='display:table'><p style='display:table-row'><div style='display:table-cell'>{content}</div>{nextCell}</p></div>")));

    /// <summary>
    /// What keeps a long line from making a layout wider still does: <c>min-width: 0</c> or <c>overflow</c> on the item of a flex
    /// row, <c>minmax(0, 1fr)</c> and the same in a grid, and a <c>max-width</c>. Without any of them, the line does.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "flex:1;min-width:0", "300x16 220x16 220x16 80x16")]
    [InlineData("display:flex", "flex:1;overflow:hidden", "300x16 220x16 220x16 80x16")]
    [InlineData("display:flex", "width:0;flex-grow:1", "300x16 220x16 220x16 80x16")]
    [InlineData("display:flex", "flex:1", "300x16 424x16 424x16 32x16")]
    [InlineData("display:grid;grid-template-columns:minmax(0,1fr) 80px", "", "300x16 220x16 220x16 80x16")]
    [InlineData("display:grid;grid-template-columns:1fr 80px", "min-width:0", "300x16 220x16 220x16 80x16")]
    [InlineData("display:grid;grid-template-columns:1fr 80px", "overflow:hidden", "300x16 220x16 220x16 80x16")]
    [InlineData("display:grid;grid-template-columns:1fr 80px", "", "300x16 424x16 424x16 80x16")]
    public void What_Holds_A_Long_Line_In_A_Layout_Still_Does(string container, string item, string sizes) => Assert.Equal(sizes,
        string.Join(" ", Lay("300px", $"<div style='{container}'><div style='{item}'><div style='white-space:pre;overflow:auto'>"
            + "some words of a text that is rather long for this box</div></div><div style='width:80px'>side</div></div>")));

    /// <summary>
    /// A line of any length counts, 96,000px here. A width of over 90,999px was taken for one that came of a page without a width,
    /// which is laid out in 99,999px first, and for none.
    /// </summary>
    [Fact]
    public void A_Line_Of_Any_Length_Counts()
    {
        string line = new('a', 12_000);

        Assert.Equal("96000x16", Lay("100px", $"<div style='float:left;white-space:pre'>{line}</div>")[0]);
        Assert.Equal("96000x16", Lay("100px", $"<section style='display:flex'><div style='white-space:pre'>{line}</div></section>")[0]);
    }

    /// <summary>The least width of a box with the declarations of <paramref name="style"/> around <paramref name="content"/> is <paramref name="width"/>.</summary>
    private static void AssertLeastWidth(int width, string style, string content)
    {
        Assert.Equal(width, LeastWidth(style, content), 1);

        // What shrinks to fit is as wide where there is no room, and so is the item of a flex row.
        Assert.Equal(width, Width(Lay("0px", $"<div style='float:left;{style}'>{content}</div>")[0]), 1);
        Assert.Equal(width, Width(Lay("0px", $"<div style='display:inline-block;{style}'>{content}</div>")[0]), 1);
        Assert.Equal(width, Width(Lay("0px", $"<section style='display:flex'><div style='{style}'>{content}</div></section>")[0]), 1);
    }

    private static double LeastWidth(string style, string content) =>
        Width(Lay("1000px", $"<div style='width:min-content;{style}'>{content}</div>")[0]);

    private static double Width(string size) => double.Parse(size.Split('x')[0], System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// The sizes of the <c>div</c>s in <paramref name="markup"/>, in document order, as <c>144x16</c>, in a block that is
    /// <paramref name="room"/> wide.
    /// </summary>
    private static string[] Lay(string room, string markup)
    {
        var page = new LayoutTestPage(room);
        MarkupBoxes.Add(page.Block, markup);
        page.Layout();

        return [.. InDocumentOrder(page.Block).Skip(1).Where(box => box.HtmlTag?.Name == "div")
            .Select(box => $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}")];

        static IEnumerable<CssBox> InDocumentOrder(CssBox box) => box.Boxes.SelectMany(InDocumentOrder).Prepend(box);
    }
}
