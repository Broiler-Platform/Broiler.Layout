using System.Drawing;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A float among a block's text takes room from its line and the ones below it, and never from the lines before (CSS 2.1
/// §9.5.1, rule 7): the text before it is where it would be without it.
/// </summary>
/// <remarks>
/// <para>
/// A block laid its lines out without the floats among them, placed each float from the line its text had reached there, and
/// laid the lines out again beside all the floats. A float that was placed too high the first time, where the text did not
/// know of an earlier float yet, took room from the text before it. That text then ended further down or beside the float,
/// the float was placed from there again, and nothing moved any more. The flow places each float when it comes to it now,
/// and the float takes room from there on.
/// </para>
/// <para>
/// Every place here is the one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px wide, and
/// a line 16px tall. The blocks are 500px wide. A float is written as <c>{left 80x40}</c>, and places are <c>left,top</c> from
/// the block's content box. Each page is laid out twice, to the same places.
/// </para>
/// </remarks>
public sealed class FloatAmongTextTests
{
    /// <summary>
    /// After a right float of 400px by 20px, "ccccccc" is alone on the second line, and "ddddddd" is on the third with the left
    /// float after it. "ccccccc" and "ddddddd" were both beside the left float, which was 20px down, and the block was 36px
    /// tall.
    /// </summary>
    [Fact]
    public void A_Float_Does_Not_Move_The_Text_Before_It()
    {
        var block = AssertPlaces("{right 400x20}aaaaa bbbbb ccccccc ddddddd{left 80x40} eee",
            "100,0 0,32", "0,0 aaaaa bbbbb | 0,16 ccccccc | 80,32 ddddddd eee");

        Assert.Equal(48, block.Size.Height, 1);
    }

    /// <summary>
    /// So it is on both sides, with margins, in an inline box, and after the last of the text. The second float was where the
    /// first one ends, with the text before it beside or below it.
    /// </summary>
    [Theory]
    [InlineData("{left 400x20}aaaaa bbbbb ccccccc ddddddd{right 80x40} eee",
        "0,0 420,32", "400,0 aaaaa bbbbb | 400,16 ccccccc | 0,32 ddddddd eee")]
    [InlineData("{right 400x20}aaaaa bbbbb ccccccc ddddddd eee{left 80x40}",
        "100,0 0,32", "0,0 aaaaa bbbbb | 0,16 ccccccc | 80,32 ddddddd eee")]
    [InlineData("{right 400x20}aaaaa bbbbb <b>ccccccc ddddddd{left 80x40}</b> eee",
        "100,0 0,32", "0,0 aaaaa bbbbb | 0,16 ccccccc | 80,32 ddddddd eee")]
    [InlineData("{right 448x30} the words come down beside it one by one {left 152x60} and go on beside the next one below it",
        "52,0 0,32", "0,0 the | 0,16 words | 152,32 come down beside it one by one and go on | 152,48 beside the next one below it")]
    [InlineData("{left 304x20;margin:5px 0} the text beside the first float goes on below it {right 152x40;margin:0 8px} and then beside the next one",
        "0,5 340,32", "304,0 the text beside the | 304,16 first float goes on | 0,32 below it and then beside the next one")]
    public void The_Text_Before_A_Float_Is_Where_It_Would_Be_Without_It(string content, string floats, string lines) =>
        AssertPlaces(content, floats, lines);

    /// <summary>
    /// Control, which passes before and after: a float before the block takes room from its lines from the first one on.
    /// </summary>
    [Fact]
    public void Control_A_Float_Before_The_Block_Is_Beside_Its_First_Line() =>
        AssertPlaces("<main style='display:block'>{right 352x20}<div>dddd eeeeeeee ffffffff gggg hhhh{left 200x30} iii</div></main>",
            "148,0 0,32", "0,0 dddd eeeeeeee | 0,16 ffffffff gggg hhhh | 200,32 iii");

    /// <summary>
    /// However many floats a paragraph has, each is on the line that its text reaches beside those before it, or below that.
    /// The fifth of these twelve took room from the line before it, and all after it were 6px or 8px too high.
    /// </summary>
    [Fact]
    public void Every_Float_Of_Many_Goes_By_The_Line_Of_Its_Text() =>
        AssertPlaces("some words that run on {right 352x20} beside the floats and below {left 304x30} them until the paragraph is "
            + "{right 248x18} at its end some words {left 200x40} that run on beside the {right 352x20} floats and below them until "
            + "{left 304x30} the paragraph is at its {right 248x18} end some words that run {left 200x40} on beside the floats and "
            + "{right 352x20} below them until the paragraph {left 304x30} is at its end some {right 248x18} words that run on beside "
            + "{left 200x40} the floats and below them until",
            "148,16 0,36 252,66 0,66 148,114 0,134 252,164 0,180 148,220 0,240 252,270 0,286",
            "0,0 some words that run on beside the floats and below them until | 0,16 the paragraph is | 304,36 at its end some words | "
            + "200,66 that | 200,82 run on | 200,98 beside the floats and below them | 0,114 until the | 304,134 paragraph is at its end | "
            + "0,164 some words that run on beside | 200,180 the | 200,196 floats and below them until the | 0,220 paragraph is at | "
            + "304,240 its end some words that | 0,270 run on beside the floats and | 200,286 below | 200,302 them until");

    /// <summary>
    /// A float with <c>clear</c> that ends up below the top of its line is no longer on the line, and goes below it. It was as
    /// high as the floats it clears let it, among the text of its line.
    /// </summary>
    [Theory]
    [InlineData("{right 104x30} the text before a float that clears the one beside it {left 80x20;clear:right} and after",
        "396,0 0,32", "0,0 the text before a float that clears the one | 0,16 beside it and after")]
    [InlineData("{left 40x10} one {right 80x20;clear:left} two {left 40x20;clear:both} three",
        "0,0 420,16 0,36", "40,0 one two three")]
    [InlineData("{left 40x10} {left 80x20;clear:left} one two three", // Nothing is on the line before it: right before, too.
        "0,0 0,10", "80,0 one two three")]
    [InlineData("{left 40x16} one two three four five six seven eight nine ten eleven twelve {right 80x20;clear:left} thirteen", // As this.
        "0,0 420,16", "40,0 one two three four five six seven eight nine ten eleven | 0,16 twelve thirteen")]
    public void A_Float_That_Clears_Another_On_Its_Line_Goes_Below_It(string content, string floats, string lines) =>
        AssertPlaces(content, floats, lines);

    /// <summary>
    /// Control, which passes before and after: after a float that goes below the line, one that would fit on the line goes
    /// below it, too, as it may not be higher than the float before it (rule 5).
    /// </summary>
    [Theory]
    [InlineData("aaaa {left 480x10} bbbb {left 16x10} cccc", "0,16 480,16", "0,0 aaaa bbbb cccc")]
    [InlineData("aaaa {left 480x10} bbbb {right 16x10} cccc", "0,16 484,16", "0,0 aaaa bbbb cccc")]
    public void Control_A_Float_After_One_Below_The_Line_Is_Below_It_Too(string content, string floats, string lines) =>
        AssertPlaces(content, floats, lines);

    /// <summary>
    /// A link that begins a new line takes the floats at its start along. A float that fitted on the line before was on that,
    /// which began or ended beside it, and the padding at the start of the link was left there. The last five are right before,
    /// too: floats that fit on no line but the new one, and two that stay, as the line breaks after them.
    /// </summary>
    [Theory]
    [InlineData("<a>{left 16x40} another line</a>", "0,16", "0,0", "16,16 another line")]
    [InlineData("<a>{right 16x40} another line</a>", "484,16", "0,0", "0,16 another line")]
    [InlineData("<a>{left 16x40} link</a> goes on", "0,16", "0,0", "16,16 link goes on")] // Without the float, "link" has room.
    [InlineData("<a><b>{left 16x40} another</b> line</a>", "0,16", "0,0", "16,16 another line")]
    [InlineData("<a style='padding-left:16px'>{left 40x40} another line</a>", "0,16", "0,0", "56,16 another line")]
    [InlineData("<a>{left 40x40} <b style='display:inline-block;width:80px;height:16px;vertical-align:top'></b> line</a>",
        "0,16", "0,0", "128,16 line")]
    [InlineData("<a>{left 400x8}{left 304x10} another line</a>", "0,16 0,24", "0,0", "400,16 another line")]
    [InlineData("<a>{left 80x40} another line</a>", "0,16", "0,0", "80,16 another line")]
    [InlineData("<a>{left 448x40} another line</a>", "0,16", "0,0", "0,56 another line")] // It does not fit beside the float.
    [InlineData("{left 16x40} another line", "0,0", "16,0", "16,16 another line")]
    [InlineData("<a>it {left 16x40} another line</a>", "0,0", "16,0", "16,16 another line")]
    public void A_Float_That_Begins_A_Link_Wraps_With_It(string link, string floats, string firstLine, string secondLine)
    {
        const string Text = "text that takes up most of the line before it, and after";
        string end = link.StartsWith("<a>it", StringComparison.Ordinal) ? " it" : "";

        AssertPlaces($"{Text} {link}", floats, $"{firstLine} {Text}{end} | {secondLine}");
    }

    /// <summary>
    /// It does so where the first thing after the space that the line breaks at is still on the line: the float at the end of
    /// the text before it in the second of these, and the link in the third. Where the padding at the end of that text has
    /// taken the link past the edge that the floats leave the line, its padding stays there, and the text goes on without it.
    /// </summary>
    [Theory]
    [InlineData("<b style='padding-right:48px'>text </b><a style='padding-left:8px'>{left 200x40}another line</a>", "0,16", "200,16")]
    [InlineData("<b style='padding-right:56px'>text {right 3x10}</b><a style='padding-left:8px'>{left 200x40}another line</a>", "497,16 0,16", "208,16")]
    [InlineData("<b style='padding-right:40px'>text </b><a style='padding-left:8px'>{right 2x10}another line</a>", "498,16", "8,16")]
    [InlineData("<b style='padding-right:48px'>text </b><a style='padding-left:1px'>{right 2x10}another line</a>", "498,0", "0,16")]
    public void A_Link_Past_The_Edge_Of_The_Line_Leaves_Its_Padding_There(string content, string floats, string secondLine)
    {
        const string Text = "text that takes up most of the line before it, and after";

        AssertPlaces(content.Replace(">text ", $">{Text} "), floats, $"0,0 {Text} | {secondLine} another line");
    }

    /// <summary>
    /// Where no space comes before a link that begins with a float, the line breaks at the one after the float, in the link, and
    /// the float stays on the line of the text before it. That space was lost, and the float went along to the second line.
    /// </summary>
    [Theory]
    [InlineData("<a>{left 16x40} another line</a>", "0,0", "16,0", "16,16 another line")]
    [InlineData("<a>{right 16x40} another line</a>", "484,0", "0,0", "0,16 another line")]
    [InlineData("<a><b>{left 16x40} another</b> line</a>", "0,0", "16,0", "16,16 another line")]
    [InlineData("<a>{left 16x40}{right 16x40} another line</a>", "0,0 484,0", "16,0", "16,16 another line")]
    [InlineData("<b></b><a>{left 16x40} another line</a>", "0,0", "16,0", "16,16 another line")]
    public void A_Float_Stays_Where_The_Line_Breaks_After_It_In_A_Link(string link, string floats, string firstLine, string secondLine)
    {
        const string Text = "text that takes up most of the line before it, and after";

        AssertPlaces($"{Text}{link}", floats, $"{firstLine} {Text} | {secondLine}");
    }

    /// <summary>
    /// A float with a relative offset has its room where it is without the offset (§9.4.3), and keeps the offset where the lines
    /// are laid out again, as after the taller first line of the last, and the float is moved with them.
    /// </summary>
    [Theory]
    [InlineData("{right 400x20;position:relative;top:5px}aaaaa bbbbb ccccccc ddddddd{left 80x40;position:relative;top:-6px} eee",
        "100,5 0,26", "0,0 aaaaa bbbbb | 0,16 ccccccc | 80,32 ddddddd eee")]
    [InlineData("text that takes up most of the line before it, and after <a>{left 16x40;position:relative;left:5px} another line</a>",
        "5,16", "0,0 text that takes up most of the line before it, and after | 16,16 another line")]
    [InlineData("one <a style='vertical-align:-10px'>low</a> word, and more text that goes on to the second line, where {left 80x30;position:relative;top:7px} "
        + "the float is, and on beside it, and at last below it, as far as this text goes, to its end, on the line right below the float",
        "0,33", "0,0 one | 32,10 low | 64,0 word, and more text that goes on to the second line, | 80,26 where the float is, and on beside it, and at last | "
        + "80,42 below it, as far as this text goes, to its end, on | 0,58 the line right below the float")]
    public void A_Float_With_An_Offset_Has_Its_Room_Where_It_Was_Placed(string content, string floats, string lines) =>
        AssertPlaces(content, floats, lines);

    /// <summary>
    /// The margins, borders and padding of the inline boxes that begin on the line, or end with the float, have to fit beside
    /// the float, and so does the <c>text-indent</c> of a first line with text before the float. The words alone counted, and
    /// the floats were beside them that are below them now.
    /// </summary>
    [Theory]
    [InlineData("<a style='padding-right:24px'>link {left 448x10}</a> text", "0,16", "0,0 link text")]
    [InlineData("<a style='padding-right:24px'><b style='margin-right:8px'>link {left 440x10}</b></a> text", "0,16", "0,0 link text")]
    [InlineData("<a style='padding-right:24px'>link {left 440x10}{left 16x10}</a> text", "0,0 0,16", "440,0 link | 16,16 text")]
    [InlineData("<a style='padding-left:24px'>link {left 448x10} it</a> text", "0,16", "24,0 link it text")]
    [InlineData("<div style='text-indent:40px'>text {left 448x10} on</div>", "0,16", "40,0 text on")]
    [InlineData("<a style='padding-right:24px'>link {left 448x10} it</a> text", "0,0", "448,0 link | 0,16 it text")] // The link goes on.
    [InlineData("<div style='text-indent:40px'>{left 448x10} text on</div>", "0,0", "40,10 text on")] // Nothing is before the float.
    public void The_Edges_Of_Inline_Boxes_Fit_Beside_The_Float(string content, string floats, string lines) =>
        AssertPlaces(content, floats, lines);

    /// <summary>
    /// Where vertical alignment makes a line taller, the lines after it, and the floats on them, are where it ends. The last
    /// line of the first text was still beside the float, and the second lines of the others were 24px and 8px too low.
    /// </summary>
    [Theory]
    [InlineData("one <a style='vertical-align:-10px'>low</a> word, and more text that goes on to the second line, where another "
        + "<a style='vertical-align:-10px'>low</a> word is, and then to the third, {left 80x30} where the float is, and on beside it, "
        + "and at last below it, as far as this text goes, to its end",
        "0,26", "0,0 one | 32,10 low | 64,0 word, and more text that goes on to the second line, | 80,26 where another | 192,36 low | "
        + "224,26 word is, and then to the third, | 80,52 where the float is, and on beside it, and at last | "
        + "0,68 below it, as far as this text goes, to its end")]
    [InlineData("one <b style='display:inline-block;width:80px;height:40px;vertical-align:bottom'></b> line and the text after it goes "
        + "on to the second, where it comes to {left 80x32} the float, and on",
        "0,40", "0,24 one line and the text after it goes on to the | 80,40 second, where it comes to the float, and on")]
    [InlineData("one <b style='display:inline-block;width:80px;height:24px;vertical-align:bottom'></b> {left 448x20} line and the text "
        + "after it goes on to the second, and then on beside the float below it",
        "0,24", "0,8 one line and the text after it goes on to the | 0,44 second, and then on beside the float below it")]
    public void The_Lines_Below_A_Taller_One_Are_Beside_The_Floats_There(string content, string floats, string lines) =>
        AssertPlaces(content, floats, lines);

    /// <summary>
    /// In an inline-block, the line after a <c>br</c> begins beside the float. It began at the left of the block, over the float.
    /// </summary>
    [Theory]
    [InlineData("{left 80x40}one<br>two<br>three<br>four", "0,0", "80,0 one | 80,16 two | 80,32 three | 0,48 four")]
    [InlineData("one<br>two {left 80x20}<br>three<br>four", "0,16", "0,0 one | 80,16 two | 80,32 three | 0,48 four")]
    public void The_Line_After_A_Br_Is_Beside_The_Float(string content, string floats, string lines) =>
        AssertPlaces($"<section style='display:block'><div style='display:inline-block;width:500px'>{content}</div></section>", floats, lines);

    /// <summary>
    /// A float after the line break that ends preserved text is below the text. It was at the top of the block, beside the text.
    /// </summary>
    [Fact]
    public void A_Float_After_A_Preserved_Line_Break_Is_Below_The_Text() =>
        AssertPlaces("<div style='white-space:pre'>aaaa\nbbbb\n{left 80x40}</div>", "0,32", "0,0 aaaa | 0,16 bbbb");

    /// <summary>
    /// A percentage height of a float and of an inline-block among text is one of the height the block has by a percentage of
    /// its own or by its <c>aspect-ratio</c>, 200px. The block has no height yet when its lines are laid out: the float was
    /// half as tall as the text, 8px, and the inline-block had no height.
    /// </summary>
    [Theory]
    [InlineData("height:50%")]
    [InlineData("height:200px")]
    [InlineData("width:400px;aspect-ratio:2 / 1")]
    public void A_Percentage_Height_Among_Text_Is_One_Of_The_Blocks(string height)
    {
        var page = new LayoutTestPage("500px");
        var section = MarkupBoxes.Add(page.Block, $"<section style='display:block;height:400px'><div style='{height}'>text "
            + "<b style='display:inline-block;width:80px;height:50%'></b> <div style='float:left;width:80px;height:50%'></div> goes on</div></section>");
        page.Layout();

        Assert.Equal(100, MarkupBoxes.Find(section, "b").Size.Height, 1);
        Assert.Equal(100, FloatsIn(section).Single().Size.Height, 1);
    }

    /// <summary>
    /// A page of no given width is laid out in unbounded space first, to be as wide as its text on one line, and the floats are
    /// placed in that width: 144px here.
    /// </summary>
    [Theory]
    [InlineData("aaaa bbbb {left 80x40} cccc dddd", "0,0", "80,0 aaaa bbbb | 80,16 cccc dddd")]
    [InlineData("aaaa <a>bbbb {right 80x40} cccc</a> dddd", "72,0", "0,0 aaaa bbbb | 0,16 cccc dddd")]
    public void Floats_Are_Placed_In_The_Width_Of_A_Page_That_Has_None(string content, string floats, string lines)
    {
        var page = new LayoutTestPage("auto");
        page.Root.Size = new SizeF(99999, 0);
        var block = MarkupBoxes.Add(page.Block, WithFloats($"<div>{content}</div>"));
        page.Layout();

        Assert.Equal(floats, Floats(block));
        Assert.Equal(lines, Lines(block));
    }

    /// <summary>
    /// Lays <paramref name="content"/> out in a block, or in the one it is, twice, and asserts where the floats and the lines in
    /// it are each time.
    /// </summary>
    private static CssBox AssertPlaces(string content, string floats, string lines)
    {
        bool isBlock = content.StartsWith("<div", StringComparison.Ordinal) || content.StartsWith("<main", StringComparison.Ordinal)
            || content.StartsWith("<section", StringComparison.Ordinal);
        var page = new LayoutTestPage("500px");
        var block = MarkupBoxes.Add(page.Block, WithFloats(isBlock ? content : $"<div>{content}</div>"));

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal(floats, Floats(block));
            Assert.Equal(lines, Lines(block));
        }

        return block;
    }

    /// <summary>The markup, with a <c>div</c> for each <c>{left 80x40}</c>, which may have more declarations after its size.</summary>
    private static string WithFloats(string markup) =>
        Regex.Replace(markup, @"\{(left|right) (\d+)x(\d+)([^}]*)\}", "<div style='float:$1;width:$2px;height:$3px$4'></div>");

    private static string Floats(CssBox block) =>
        string.Join(" ", FloatsIn(block).Select(box => Place(block, box.Location.X, box.Location.Y)));

    private static IEnumerable<CssBox> FloatsIn(CssBox box) =>
        box.Boxes.SelectMany(child => child.Float == CssConstants.None ? FloatsIn(child) : [child]);

    /// <summary>The lines of <paramref name="block"/>, each as where its first word is and its words.</summary>
    private static string Lines(CssBox block)
    {
        var lines = new List<string>();
        double top = double.NaN;

        foreach (var word in MarkupBoxes.WordsIn(block).Where(word => !word.IsLineBreak))
        {
            if (Math.Abs(word.Top - top) < 0.05)
                lines[^1] += " " + word.Text;
            else
                lines.Add($"{Place(block, word.Left, word.Top)} {word.Text}");

            top = word.Top;
        }

        return string.Join(" | ", lines);
    }

    private static string Place(CssBox block, double left, double top) =>
        $"{LayoutTestPage.Rounded(left - block.ClientLeft)},{LayoutTestPage.Rounded(top - block.ClientTop)}";
}
