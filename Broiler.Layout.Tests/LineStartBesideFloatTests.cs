using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// What comes first on a line stays on it (CSS Text 3 §5.1), and overflows it where it has no room. Beside floats, the line
/// moves down below them instead (CSS 2.1 §9.5), with what the flow has put on it: a float after the left edge of an inline box,
/// and a positioned box in one.
/// </summary>
/// <remarks>
/// <para>
/// Text that does not wrap went to the next line where a float, a <c>text-indent</c> or left padding had put it past the line's
/// start, and left an empty line. And a float after the edge of an inline box was placed where the line began, and not where it
/// went from there.
/// </para>
/// <para>
/// Every place here is the one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px wide, and a
/// line 16px tall. A float is written as <c>{left 20x20}</c>, a link that does not wrap as <c>&lt;nowrap&gt;</c>, a span with 5px
/// of left padding as <c>&lt;padded&gt;</c>, a positioned box that holds "x" as <c>{x}</c>, and an image, at the top of its line, as
/// <c>{img 80x16}</c>. Places are <c>left,top</c> from the block's content box. Each page is laid out twice, to the same places.
/// </para>
/// </remarks>
public sealed class LineStartBesideFloatTests
{
    /// <summary>
    /// A title too long for a 110px block, and links of its kind. With the icon in the link, the title was 36px down and the
    /// icon 16px, below an empty line; with a <c>text-indent</c> or padding, the title was 16px down, without any float.
    /// </summary>
    [Theory]
    [InlineData("", "<nowrap>{left 20x20}a long title here</nowrap>", 36, "0,0", "0,20 a long title here")]
    [InlineData("", "<nowrap>{right 20x20}a long title here</nowrap>", 36, "90,0", "0,20 a long title here")]
    [InlineData("", "<nowrap>{left 20x10}a long title here</nowrap>", 26, "0,0", "0,10 a long title here")]
    [InlineData("", "{left 20x10}<nowrap>a long title here</nowrap>", 26, "0,0", "0,10 a long title here")]
    [InlineData("", "<nowrap>{left 40x20}a long title</nowrap>", 36, "0,0", "0,20 a long title")] // Has room, but not beside the icon.
    [InlineData("", "<nowrap>{left 20x20}a long title here</nowrap> and more", 52, "0,0", "0,20 a long title here | 0,36 and more")]
    [InlineData("", "<nowrap><b>{left 20x20}a long title here</b></nowrap>", 36, "0,0", "0,20 a long title here")]
    [InlineData("", "<span style='white-space:pre'>{left 20x20}a long title here\nab cd</span>", 52, "0,0", "0,20 a long title here | 0,36 ab cd")]
    [InlineData("text-indent:10px", "{left 20x20}<nowrap>a long title here</nowrap>", 36, "0,0", "10,20 a long title here")]
    [InlineData("text-indent:10px", "<nowrap>a long title here</nowrap>", 16, "", "10,0 a long title here")]
    [InlineData("", "<span style='white-space:nowrap;padding-left:10px'>a long title here</span> and more", 32, "", "10,0 a long title here | 0,16 and more")]
    [InlineData("", "<nowrap>{left 20x20}a title</nowrap>", 16, "0,0", "20,0 a title")] // Fits beside the icon.
    [InlineData("", "ab <nowrap>{left 20x20}a long title here</nowrap>", 52, "0,16", "0,0 ab | 0,36 a long title here")] // Comes after text.
    public void Text_That_Does_Not_Wrap_Leaves_No_Empty_Line(string style, string content, int height, string floats, string lines) =>
        AssertPlaces(110, style, content, height, floats, lines);

    /// <summary>
    /// An inline-block that begins a line stays on it as well, after the <c>text-indent</c>. It lost the indent.
    /// </summary>
    [Fact]
    public void A_Box_That_Begins_A_Line_Keeps_The_Indent()
    {
        var block = AssertPlaces(110, "text-indent:10px", "<b style='display:inline-block;width:105px;height:10px'></b>", 16, "", "");

        Assert.Equal(10, MarkupBoxes.Find(block, "b").Location.X - block.ClientLeft, 1);
    }

    /// <summary>
    /// An image that begins a line goes below the float it has no room beside, as a word does, with the padding or the indent
    /// before it. It stayed beside the float, 40px in, and ran out of its block.
    /// </summary>
    [Theory]
    [InlineData("", "{left 40x20}{img 80x16}", 36, "0,0", "0,20 image")]
    [InlineData("", "{right 40x20}{img 80x16}", 36, "70,0", "0,20 image")]
    [InlineData("", "{left 40x20}{img 130x16}", 36, "0,0", "0,20 image")] // Wider than the block.
    [InlineData("", "{left 40x20}<a>{img 80x16}</a> ab", 36, "0,0", "0,20 image ab")]
    [InlineData("", "<nowrap>{left 40x20}{img 80x16}</nowrap>", 36, "0,0", "0,20 image")]
    [InlineData("", "{left 40x20}<padded>{img 66x16}</padded>", 36, "0,0", "5,20 image")] // Has room without the padding.
    [InlineData("text-indent:10px", "{left 40x20}{img 66x16}", 36, "0,0", "10,20 image")]
    [InlineData("", "{left 40x40}abcdefgh {img 80x16}", 56, "0,0", "40,0 abcdefgh | 0,40 image")] // Did after a word already.
    [InlineData("", "{left 40x20}{img 70x16}", 16, "0,0", "40,0 image")] // Fits beside the float.
    [InlineData("white-space:nowrap", "{left 40x20}{img 80x16}", 16, "0,0", "40,0 image")]
    [InlineData("direction:rtl", "{right 40x20}{img 80x16}", 36, "70,0", "30,20 image")]
    [InlineData("direction:rtl", "{left 40x20}{img 80x16}", 36, "0,0", "30,20 image")]
    [InlineData("direction:rtl", "{right 40x20}<a>{img 80x16}</a> אב", 36, "70,0", "30,20 image אב")]
    [InlineData("direction:rtl", "<nowrap>{right 40x20}{img 80x16}</nowrap>", 36, "70,0", "30,20 image")]
    [InlineData("direction:rtl", "{right 40x20}{img 130x16}", 36, "70,0", "-20,20 image")]
    [InlineData("direction:rtl", "{right 40x20}<span style='padding-right:5px'>{img 66x16}</span>", 36, "70,0", "39,20 image")]
    [InlineData("direction:rtl;text-indent:10px", "{right 40x20}{img 66x16}", 36, "70,0", "34,20 image")]
    public void An_Image_Goes_Below_The_Float_Too(string style, string content, int height, string floats, string lines) =>
        AssertPlaces(110, style, content, height, floats, lines);

    /// <summary>
    /// A block that does not wrap keeps its line beside the float, whatever room that leaves, as a one-line row with a floated
    /// icon needs. The text was a line lower, or below the float where its first word did not fit either. Only the last line
    /// moves, as its two floats overlap at the top.
    /// </summary>
    [Theory]
    [InlineData("white-space:nowrap", "{left 20x20}a long title here", 16, "0,0", "20,0 a long title here")]
    [InlineData("white-space:nowrap", "<a>{left 20x20}a long title here</a>", 16, "0,0", "20,0 a long title here")]
    [InlineData("white-space:nowrap", "{left 90x20}abcdefgh title", 16, "0,0", "90,0 abcdefgh title")]
    [InlineData("white-space:nowrap", "{right 90x20}abcdefgh title", 16, "20,0", "0,0 abcdefgh title")]
    [InlineData("white-space:nowrap", "{left 110x20}abcdefgh title", 16, "0,0", "110,0 abcdefgh title")]
    [InlineData("white-space:nowrap", "{left 130x20}abcdefgh title", 16, "0,0", "130,0 abcdefgh title")]
    [InlineData("white-space:nowrap", "<padded>{left 90x20}abcdefgh title</padded>", 16, "0,0", "95,0 abcdefgh title")]
    [InlineData("white-space:nowrap", "{left 90x20}<span style='white-space:normal'>abcdefgh title</span>", 32, "0,0", "90,0 abcdefgh | 90,16 title")]
    [InlineData("white-space:pre", "{left 90x20}abcdefgh title", 16, "0,0", "90,0 abcdefgh title")]
    [InlineData("white-space:nowrap", "{right 60x8}{left 70x20}abcdefgh", 24, "50,0 0,8", "70,8 abcdefgh")]
    public void A_Block_That_Does_Not_Wrap_Keeps_Its_Line_Beside_The_Float(string style, string content, int height, string floats, string lines) =>
        AssertPlaces(110, style, content, height, floats, lines);

    /// <summary>
    /// The first float leaves the text no room in a 200px block, and its line goes below that one. The float in the span goes
    /// along, and is beside the text. It was below the line of the text, 46px down after the first float of 30px, or stayed at
    /// the top, where it had fit.
    /// </summary>
    [Theory]
    [InlineData("{left 200x30}<padded>{right 60x20}abcd efg</padded>", 46, "0,0 140,30", "5,30 abcd efg")]
    [InlineData("{left 200x30}<padded>{left 60x20}abcd efg</padded>", 46, "0,0 0,30", "65,30 abcd efg")]
    [InlineData("{left 200x30}<padded>{right 60x20}{left 40x20}abcd efg</padded>", 46, "0,0 140,30 0,30", "45,30 abcd efg")]
    [InlineData("{left 200x30}<padded><b>{right 60x20}abcd efg</b></padded>", 46, "0,0 140,30", "5,30 abcd efg")]
    [InlineData("{left 200x30}<span style='margin-left:7px'>{right 60x20}abcd efg</span>", 46, "0,0 140,30", "7,30 abcd efg")]
    [InlineData("{left 200x30}<span style='border-left-width:3px;border-left-style:solid'>{right 60x20}abcd efg</span>", 46, "0,0 140,30", "3,30 abcd efg")]
    [InlineData("{left 150x30}<padded>{right 30x20}abcdefgh ab</padded>", 46, "0,0 170,30", "5,30 abcdefgh ab")]
    [InlineData("{left 170x20}{left 190x20}<padded>{right 60x20}abcdef efg</padded>", 56, "0,0 0,20 140,40", "5,40 abcdef efg")]
    [InlineData("{right 180x20}<padded>{right 80x5;clear:right}abcdef ab abcdef</padded>", 52, "20,0 120,20", "5,20 abcdef ab | 0,36 abcdef")]
    [InlineData("{left 200x30}<span>{right 60x20}abcd efg</span>", 46, "0,0 140,30", "0,30 abcd efg")] // Begins the line, and is there already.
    [InlineData("{left 150x30}<padded>{right 60x20}abcd efg</padded>", 46, "0,0 140,30", "155,0 abcd | 0,30 efg")] // The text has room at the top.
    public void A_Float_After_The_Edge_Of_A_Box_Goes_Along_With_The_Line(string content, int height, string floats, string lines) =>
        AssertPlaces(200, "", content, height, floats, lines);

    /// <summary>
    /// Text that has no room beside the float in its span either goes below that one, too (CSS 2.1 §9.5), with a positioned box
    /// in the link it is in. One before the span stays beside the float, which is where Chromium has it. But Chromium lets the
    /// text run out beside the float. An image does as text does, in both.
    /// </summary>
    [Theory]
    [InlineData("{left 200x30}<padded>{right 180x20}abcd efg</padded>", 66, "0,0 20,30", "5,50 abcd efg")]
    [InlineData("{x}<padded>{left 150x20}abcdefgh</padded>", 36, "0,0", "150,0 x | 5,20 abcdefgh")]
    [InlineData("<padded>{left 150x20}<a>{x}abcdefgh</a></padded>", 36, "0,0", "5,20 x abcdefgh")]
    [InlineData("<padded>{left 150x20}{img 64x16}</padded>", 36, "0,0", "5,20 image")]
    public void Text_Without_Room_Beside_Its_Own_Float_Goes_Below_It(string content, int height, string floats, string lines) =>
        AssertPlaces(200, "", content, height, floats, lines);

    /// <summary>
    /// The line goes below the float, and a positioned box in the link goes along with it. It stayed beside the float, 150px in.
    /// So it does before or after a float that goes along. One before the link, or right after the float in text that wraps, does
    /// stay there, as in the last two rows.
    /// </summary>
    [Theory]
    [InlineData("{left 150x20}<a>{x}abcdefgh</a>", "0,0", "0,20 x abcdefgh")]
    [InlineData("{left 150x20}<padded>{x}abcdefgh</padded>", "0,0", "5,20 x abcdefgh")]
    [InlineData("{left 150x20}<nowrap>{x}ab cdefg</nowrap>", "0,0", "0,20 x ab cdefg")]
    [InlineData("<nowrap>{left 150x20}{x}ab cdefg</nowrap>", "0,0", "0,20 x ab cdefg")]
    [InlineData("<nowrap>{x}{left 150x20}ab cdefg</nowrap>", "0,0", "0,20 x ab cdefg")]
    [InlineData("{left 150x20}<padded>{x}{right 30x10}abcdefgh</padded>", "0,0 170,20", "5,20 x abcdefgh")]
    [InlineData("{left 150x20}<padded>{right 30x10}{x}abcdefgh</padded>", "0,0 170,20", "5,20 x abcdefgh")]
    [InlineData("{left 150x20}{x}<a>abcdefgh</a>", "0,0", "150,0 x | 0,20 abcdefgh")]
    [InlineData("<a>{left 150x20}{x}abcdefgh</a>", "0,0", "150,0 x | 0,20 abcdefgh")]
    public void A_Positioned_Box_In_A_Link_Goes_Along_With_The_Line(string content, string floats, string lines) =>
        AssertPlaces(200, "", content, 36, floats, lines);

    /// <summary>
    /// Lays <paramref name="content"/> out twice in a block of <paramref name="width"/> pixels with the declarations of
    /// <paramref name="style"/>, and asserts how tall the block is, and where the floats and the lines in it are, each time.
    /// </summary>
    private static CssBox AssertPlaces(int width, string style, string content, int height, string floats, string lines)
    {
        var page = new LayoutTestPage($"{width}px");
        var block = MarkupBoxes.Add(page.Block, $"<div style='{style}'>{Markup(content)}</div>");

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal(lines, Lines(block));
            Assert.Equal(floats, string.Join(' ', InlineFloats.Of(block).Select(box => Place(block, box.Location.X, box.Location.Y))));
            Assert.Equal(height, block.Size.Height, 1);
        }

        return block;
    }

    private static string Markup(string content)
    {
        content = Regex.Replace(content, @"\{(left|right) (\d+)x(\d+)([^}]*)\}", "<div style='float:$1;width:$2px;height:$3px$4'></div>");
        content = Regex.Replace(content, @"\{img (\d+x\d+)\}", "<img src='$1' style='vertical-align:top'/>");

        return content.Replace("{x}", "<i style='position:absolute'>x</i>")
            .Replace("<nowrap>", "<span style='white-space:nowrap'>").Replace("</nowrap>", "</span>")
            .Replace("<padded>", "<span style='padding-left:5px'>").Replace("</padded>", "</span>");
    }

    /// <summary>The lines of <paramref name="block"/>, each as where its first word is and its words.</summary>
    private static string Lines(CssBox block)
    {
        var lines = new List<string>();
        double top = double.NaN;

        foreach (var word in MarkupBoxes.WordsIn(block).Where(word => !word.IsSpaces || word.IsImage))
        {
            string? text = word.IsImage ? "image" : word.Text;

            if (Math.Abs(word.Top - top) < 0.05)
                lines[^1] += " " + text;
            else
                lines.Add($"{Place(block, word.Left, word.Top)} {text}");

            top = word.Top;
        }

        return string.Join(" | ", lines);
    }

    private static string Place(CssBox block, double left, double top) =>
        $"{LayoutTestPage.Rounded(left - block.ClientLeft)},{LayoutTestPage.Rounded(top - block.ClientTop)}";
}
