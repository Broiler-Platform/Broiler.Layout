using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A line of text with a smaller line height or a smaller font than its block's is as tall as the block's line height
/// (CSS 2.1 §10.8.1), and beside the floats that reach any of that (§9.5). Below them it has the whole width.
/// </summary>
/// <remarks>
/// <para>
/// Such lines were broken as if they were only as tall as the text's own line height, and spread to the block's afterwards. So
/// text went on beside a float that its lines were below, or over one that only their lower part was beside.
/// </para>
/// <para>
/// Every place here is the one Chromium 159 gives the same markup in a font of the same metrics: a character is half as wide as
/// its font is tall, which is 16px where nothing else is given. The text is "abcd efg", over and over.
/// </para>
/// </remarks>
public sealed class SmallTextBesideFloatTests
{
    /// <summary>
    /// 28 words in a 300px block, beside a float 100px wide. In the first two rows, all six lines of the text were beside the
    /// float, and the block was 144px tall.
    /// </summary>
    [Theory]
    [InlineData("line-height:24px", "line-height:12px", "left", 72, 120, "100,4:5 100,28:5 100,52:5 0,76:8 0,100:5")]
    [InlineData("line-height:24px", "line-height:12px", "right", 72, 120, "0,4:5 0,28:5 0,52:5 0,76:8 0,100:5")]
    [InlineData("line-height:24px", "line-height:0", "left", 72, 120, "100,4:5 100,28:5 100,52:5 0,76:8 0,100:5")]
    [InlineData("line-height:24px", "line-height:0", "right", 72, 120, "0,4:5 0,28:5 0,52:5 0,76:8 0,100:5")]
    [InlineData("font-size:20px", "font-size:10px", "left", 40, 60, "100,8:9 100,28:9 0,48:10")]
    [InlineData("font-size:20px", "font-size:10px", "right", 40, 60, "0,8:9 0,28:9 0,48:10")]
    [InlineData("font-size:20px;line-height:1.5", "font-size:10px", "left", 60, 90, "100,13:9 100,43:9 0,73:10")]
    [InlineData("font-size:20px;line-height:1.5", "font-size:10px", "right", 60, 90, "0,13:9 0,43:9 0,73:10")]
    [InlineData("font-size:20px;line-height:30px", "font-size:10px;line-height:normal", "left", 31, 90, "100,13:9 100,43:9 0,73:10")]
    [InlineData("font-size:20px;line-height:30px", "font-size:10px;line-height:normal", "right", 31, 90, "0,13:9 0,43:9 0,73:10")]
    public void The_Text_Has_The_Whole_Width_Below_The_Float(
        string block, string text, string side, int floatHeight, int height, string lines)
    {
        var box = Lay(300, $"<div style='{block}'>{Float(side, 100, floatHeight)}<span style='{text}'>{Words(28)}</span></div>");

        Assert.Equal(lines, Lines(box));
        Assert.Equal(height, box.Size.Height, 1);
    }

    /// <summary>
    /// The float is among the text, and goes below the second line, which has no room for it. The two lines after that are beside
    /// it. All of the text had the whole width, and was drawn over the float.
    /// </summary>
    [Theory]
    [InlineData("left", "0,48", "0,4:8 0,28:8 100,52:5 100,76:5 0,100:4")]
    [InlineData("right", "200,48", "0,4:8 0,28:8 0,52:5 0,76:5 0,100:4")]
    public void The_Text_After_A_Float_Among_It_Is_Beside_It(string side, string place, string lines)
    {
        var box = Lay(300, $"<div style='line-height:24px'><span style='line-height:12px'>{Words(15)}{Float(side, 100, 40)} {Words(15)}</span></div>");

        Assert.Equal(lines, Lines(box));
        Assert.Equal(place, Place(box, Assert.Single(InlineFloats.Of(box))));
    }

    /// <summary>
    /// Two floats stand below each other, 50px and 150px wide, in a 200px block of 24px lines. A line that begins beside the
    /// first one, and reaches the second with its lower part, has 50px. Only what is beside its upper part counted, which left
    /// most of these 150px. A word too long for 50px goes below both, and one that does not wrap takes the text it is joined to
    /// along to the next line.
    /// </summary>
    [Theory]
    [InlineData("left", 18, "abcd efg abcd efg abcd efg abcd efg", "150,4:1 150,28:1 0,52:5 0,76:1")]
    [InlineData("right", 18, "abcd efg abcd efg abcd efg abcd efg", "0,4:1 0,28:1 0,52:5 0,76:1")]
    [InlineData("left", 18, "abcdefgh abcd efg abcd efg", "0,52:4 0,76:1")]
    [InlineData("right", 18, "abcdefgh abcd efg abcd efg", "0,52:4 0,76:1")]
    [InlineData("left", 42, "abcd efg abcd efg abcd efg abcd efg", "50,4:4 150,28:1 150,52:1 0,76:2")]
    [InlineData("right", 42, "abcd efg abcd efg abcd efg abcd efg", "0,4:4 0,28:1 0,52:1 0,76:2")]
    [InlineData("left", 42, "abcd efg abcd abcdefgh efg", "50,4:3 0,76:2")]
    [InlineData("right", 42, "abcd efg abcd abcdefgh efg", "0,4:3 0,76:2")]
    [InlineData("left", 18, "ab <span style='white-space:nowrap'>cd</span>ef ab cd", "150,4:1 150,28:2 0,52:2")]
    [InlineData("right", 18, "ab <span style='white-space:nowrap'>cd</span>ef ab cd", "0,4:1 0,28:2 0,52:2")]
    public void A_Line_Is_Beside_A_Float_That_Its_Lower_Part_Reaches(string side, int firstHeight, string text, string lines)
    {
        var box = Lay(200, $"<div style='line-height:24px'>{Float(side, 50, firstHeight)}{Float(side, 150, 30, $"clear:{side}")}"
            + $"<span style='line-height:12px'>{text}</span></div>");

        Assert.Equal(lines, Lines(box));
    }

    /// <summary>
    /// The first word goes below the right float, 30px down, to a line that reaches a left float 44px down: it begins beside
    /// that one, too. It began 10px in, beside the narrower left float above that, and ran over the lower one.
    /// </summary>
    [Fact]
    public void A_Word_Moved_Below_A_Float_Is_Beside_The_Next_One()
    {
        var box = Lay(200, $"<div style='line-height:24px'>{Float("right", 150, 30)}{Float("left", 10, 44)}{Float("left", 50, 30, "clear:left")}"
            + "<span style='line-height:12px'>abcdefgh abcd efg abcd efg</span></div>");

        Assert.Equal("50,34:3 50,58:2", Lines(box));
    }

    /// <summary>
    /// Preformatted text that begins with a line break has an empty line first, as tall as the others, and the next one is below
    /// the float. That was 12px down, beside the float, and the block 36px tall, as it was without a float.
    /// </summary>
    [Fact]
    public void An_Empty_Line_Is_As_Tall_As_The_Others()
    {
        var box = Lay(200, $"<div style='line-height:24px'>{Float("left", 100, 24)}<span style='line-height:12px;white-space:pre'>\nabcd efg</span></div>");

        Assert.Equal("0,28:2", Lines(box));
        Assert.Equal(48, box.Size.Height, 1);
    }

    /// <summary>
    /// The second line holds one word, which wrapped to it, and is as tall as the first: the inline-block after it, which has no
    /// room there, is on a line below the float. It was beside the float, 60px in.
    /// </summary>
    [Fact]
    public void The_Line_A_Word_Wraps_To_Is_As_Tall_As_The_Others()
    {
        var box = Lay(200, $"<div style='line-height:24px'>{Float("left", 60, 48)}<span style='line-height:12px'>abcd efg abcd abcd </span>"
            + "<b style='display:inline-block;width:120px;height:10px'></b></div>");

        Assert.Equal("60,4:3 60,28:1", Lines(box));
        Assert.Equal(0, MarkupBoxes.Find(box, "b").Location.X - box.ClientLeft, 1);
        Assert.Equal(72, box.Size.Height, 1);
    }

    /// <summary>
    /// Control: a block with no line height has a strut of no height, which makes no line taller, and three lines of 12px are
    /// beside a float of 30px. The lines hold the words they have in Chromium, but are further apart than there.
    /// </summary>
    [Theory]
    [InlineData("left", "100:2 100:2 100:2 0:5 0:1")]
    [InlineData("right", "0:2 0:2 0:2 0:5 0:1")]
    public void A_Block_With_No_Line_Height_Does_Not_Make_Its_Lines_Taller(string side, string lines)
    {
        var box = Lay(200, $"<div style='line-height:0'>{Float(side, 100, 30)}<span style='line-height:12px'>{Words(12)}</span></div>");

        Assert.Equal(lines, Lines(box, tops: false));
    }

    /// <summary>
    /// Where a page ends, 768px down, a line goes to the next one whole, as a line of the block's own text does. The flow had
    /// the lines further up than they came to be, and the 39th of these, from 766.8px to 776.8px, was cut in two.
    /// </summary>
    [Fact]
    public void A_Line_Is_Not_Cut_By_The_End_Of_A_Page()
    {
        const double pageHeight = 768;

        // A word to a line.
        string text = string.Join(' ', Enumerable.Repeat("abcdefghijklmnop", 42));
        var box = Lay(80, $"<div style='line-height:20px'><span style='font-size:10px;line-height:normal'>{text}</span></div>");
        var words = MarkupBoxes.WordsIn(box).ToList();

        Assert.True(words[^1].Top > pageHeight);
        Assert.DoesNotContain(words, word => word.Top < pageHeight && word.Bottom > pageHeight);
    }

    /// <summary>
    /// Lays <paramref name="markup"/> out in <paramref name="width"/> pixels, and returns the box of its first element.
    /// </summary>
    private static CssBox Lay(int width, string markup)
    {
        var page = new LayoutTestPage($"{width}px", scalesFont: true);
        var box = MarkupBoxes.Add(page.Block, markup);
        page.Layout();
        return box;
    }

    private static string Float(string side, int width, int height, string more = "") =>
        $"<div style='float:{side};width:{width}px;height:{height}px;{more}'></div>";

    private static string Words(int count) =>
        string.Join(' ', Enumerable.Range(0, count).Select(i => i % 2 == 0 ? "abcd" : "efg"));

    /// <summary>
    /// The lines of <paramref name="block"/>, each as where its first word is, <c>left,top</c> from the block's content box, and
    /// how many words are on it: <c>100,4:5 0,28:8</c>.
    /// </summary>
    private static string Lines(CssBox block, bool tops = true) =>
        string.Join(' ', MarkupBoxes.WordsIn(block).Where(word => !word.IsSpaces).GroupBy(word => word.Line).Select(line =>
        {
            string left = LayoutTestPage.Rounded(line.First().Left - block.ClientLeft);
            string top = LayoutTestPage.Rounded(line.First().Top - block.ClientTop);
            return $"{left}{(tops ? $",{top}" : "")}:{line.Count()}";
        }));

    private static string Place(CssBox block, CssBox box) =>
        $"{LayoutTestPage.Rounded(box.Location.X - block.ClientLeft)},{LayoutTestPage.Rounded(box.Location.Y - block.ClientTop)}";
}
