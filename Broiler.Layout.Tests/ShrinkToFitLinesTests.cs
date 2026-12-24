using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box that shrinks to fit is as wide as the widest line of its content where nothing wraps (CSS 2.1 §10.3.5, §10.3.7, CSS
/// Sizing 3 §5.1), and its content does not wrap in it. A line is made of all the text, inline boxes, inline-blocks and
/// floats up to the next <c>&lt;br&gt;</c> or block, with the white space between them and none at its ends.
/// </summary>
/// <remarks>
/// <para>
/// A float and an absolutely positioned box took each child for a line of its own, and added up only floats and inline-blocks
/// next to each other: "aa bb " and "cc" in a <c>&lt;b&gt;</c> made a box as wide as "aa bb", with "cc" on a second line. An
/// inline-block did add them up, but to a sum that knew no line's end, and a space on either side of an element's edge counted
/// twice, there and in the flow.
/// </para>
/// <para>
/// Every size here is the one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px wide and a
/// line 16px tall.
/// </para>
/// </remarks>
public sealed class ShrinkToFitLinesTests
{
    /// <summary>
    /// What shrinks to fit: the markup around the content, whose first <c>div</c> is measured. Each is as tall as the floats in
    /// it reach.
    /// </summary>
    private static readonly Dictionary<string, string> Boxes = new()
    {
        ["float"] = "<div style='float:left'>{0}</div>",
        ["absolute"] = "<div style='position:absolute'>{0}</div>",
        ["max-content"] = "<div style='display:flow-root;width:max-content'>{0}</div>",
        ["fit-content"] = "<div style='display:flow-root;width:fit-content'>{0}</div>",
        ["inline-block"] = "<div style='display:inline-block'>{0}</div>",
        ["flex item"] = "<section style='display:flex'><div>{0}</div></section>",
        ["block in a float"] = "<section style='float:left'><div style='display:flow-root'>{0}</div></section>",
    };

    private static readonly (string Content, int Width, int Height)[] Contents =
    [
        // Text beside an inline box, and text alone.
        ("aa bb <b>cc</b>", 64, 16),
        ("<b>aa</b> bb", 40, 16),
        ("aa bb cc", 64, 16),

        // Several inline boxes, with and without a space between them, and one in another.
        ("aa <b>bb</b> cc <i>dd</i> ee", 112, 16),
        ("<b>aa</b> <i>bb</i>", 40, 16),
        ("<b>aa</b><i>bb</i>", 32, 16),
        ("aaa<b>bbb</b>ccc dd", 96, 16),
        ("aa <b>bb <i>cc <u>dd</u></i></b> ee", 112, 16),

        // White space: one space where there are two, and none at the ends.
        (" aa <b>bb</b> ", 40, 16),
        ("aa <b>bb </b>", 40, 16),
        ("aa <b> bb </b> cc", 64, 16),
        ("aa <b></b> bb", 40, 16),
        ("aa <b> </b> <i> bb</i>", 40, 16),
        ("aa <b style='white-space:break-spaces'> </b> bb", 56, 16),
        ("<b style='white-space:break-spaces'> </b> aa", 32, 16),

        // A line break ends the line, and the space before it is gone.
        ("aa bb<br/>cc", 40, 32),
        ("aaaa <br/> bb", 32, 32),
        ("aa <b>bb</b><br/><i>cc</i> dd ee", 64, 32),
        ("aa <b>bbbb </b><br/> <i>cc</i> ", 56, 32),

        // A float is on the line it comes to, wherever it is on it, and so is one in an inline box.
        ("aa <i style='float:left'>x</i> bb", 48, 16),
        ("<i style='float:left'>xxx</i>aa <b>bb</b>", 64, 16),
        ("aa bb <i style='float:right'>xx</i>", 56, 16),
        ("aa <b>bb <i style='float:left'>xx</i></b> cc", 80, 16),
        ("<i style='float:left'>x</i>aa <b>bb</b><i style='float:right'>xx</i>", 64, 16),
        ("<i style='float:left'>xx</i><i style='float:left'>yyy</i>", 40, 16),
        ("<i style='float:left'>xx</i><i style='float:left;clear:left'>yyy</i>aa <b>bb</b>", 64, 32),
        ("<i style='float:left;margin-left:-50px'>xxxx</i><i style='float:left'>yy</i>aa <b>bb</b>", 56, 16),
        ("<i style='float:left'>xxx</i>aa <b>bb</b><br/>cc dd e", 64, 32),
        ("aaa<br/><i style='float:left'>xxx</i>cc <b>dd</b>", 64, 32),

        // A block ends the line and starts another, and so do blocks with lines of their own.
        ("aa <b>bb</b><div>cccc</div>dd <b>ee</b>", 40, 48),
        ("aa <b>bb</b><div>cccccccc</div>dd", 64, 48),
        ("<div>aa <b>bb</b></div><div>c</div>", 40, 32),
        ("<div>aaaaaa </div><div>b</div>", 48, 32),
        ("aa <b>bb</b><div style='margin-left:10px;padding-right:20px'>cc <i>d</i></div>", 62, 32),
        ("<div style='white-space:nowrap'><div>aaaa</div><div>bb</div></div>", 32, 32),

        // Floats and blocks: a block's text goes below a float before it, but the text after a float and a block that
        // establishes a formatting context go beside it.
        ("<i style='float:left'>xx</i><div>aaaa</div>", 32, 32),
        ("<div>aaaa</div><i style='float:left'>xx</i>", 32, 32),
        ("<div>aaaaaa</div><i style='float:left'>xx</i>bb <b>cc</b>", 56, 32),
        ("aa <b>bb</b><i style='float:left'>xx</i><div>c</div>", 56, 32),
        ("<i style='float:left'>xxxx</i><div style='overflow:hidden;margin-left:10px'>aa <b>bb</b></div>", 72, 16),
        ("<i style='float:left'>xx</i><div style='overflow:hidden;margin-left:30px'>aa <b>bb</b></div>", 70, 16),

        // An inline-block is on the line whole, however many lines are in it.
        ("aa <i style='display:inline-block'>bb</i> cc", 64, 16),
        ("<i style='display:inline-block'>aa</i> <i style='display:inline-block'>bb</i>", 40, 16),
        ("aa <i style='display:inline-block'>bbb<br/>b</i> cc", 72, 32),
        ("aa <i style='display:inline-block'><div>bbb </div><div>b</div></i> cc", 72, 32),
        ("aaaa <i style='display:inline-block'><b style='margin-left:-4px'>bb</b></i> cc", 76, 16),

        // A min-width and a max-width hold the box that has them, a float or an inline-block on the line as well as a block.
        ("aa <b>bb</b><div style='min-width:50px;margin-left:10px'>c</div>", 60, 32),
        ("aa <b>bb</b><div style='max-width:20px;padding-left:4px'>cccc dd</div>", 40, 48),
        ("aa <i style='float:left;min-width:30px'>x</i> bb", 70, 16),
        ("aa <i style='display:inline-block;max-width:16px'>bb cc</i> dd", 64, 32),
        ("<i style='float:left'>xx</i><div style='overflow:hidden;min-width:60px'>aa</div>", 76, 16),

        // The margins, border and padding of an inline box, on its first and its last line.
        ("aa <b style='padding-left:5px;padding-right:5px'>bb</b> cc", 74, 16),
        ("aa <b style='margin-left:5px;border-right-style:solid;border-right-width:2px'>bb </b>", 47, 16),
        ("aa <b style='margin-left:-5px'>bb</b> cc", 59, 16),
        ("aa <b style='padding-left:5px;padding-right:5px'></b> cc", 50, 16),

        // Text that does not wrap, and text that keeps its line breaks.
        ("<b style='white-space:nowrap'>aa bb</b> cc", 64, 16),
        ("cc <b style='white-space:nowrap'>aa bb </b>", 64, 16),
        ("cc <b style='white-space:nowrap'>aa bb </b><br/>dd", 64, 32),
        ("<b style='white-space:pre'>aa&#10;bbb</b> cc", 48, 32),
        ("<b style='white-space:pre-line'>aa </b><b style='white-space:pre-line'>bb&#10;cc</b>", 40, 32),

        // What is not on the line.
        ("aa <i style='position:absolute'>xxxx</i> <b>bb</b>", 40, 16),
        ("aa <i style='display:none'>xxxx</i><b>bb</b>", 40, 16),
        ("aa <i style='position:relative;left:9px'>bb</i> <b>cc</b>", 64, 16),
    ];

    public static TheoryData<string, string, int, int> Pages()
    {
        var pages = new TheoryData<string, string, int, int>();

        foreach (string box in Boxes.Keys)
        {
            foreach (var (content, width, height) in Contents)
                pages.Add(box, content, width, height);
        }

        return pages;
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void A_Box_Is_As_Wide_As_The_Widest_Line_Of_Its_Content_And_No_Taller_Than_Its_Lines(string box, string content, int width, int height)
    {
        var laidOut = Lay(string.Format(Boxes[box], content));

        Assert.Equal(width, laidOut.Size.Width, 1);
        Assert.Equal(height, laidOut.ActualBottom - laidOut.Location.Y, 1);
    }

    /// <summary>The words of the first content above are side by side at the top of the box, a space apart.</summary>
    [Theory]
    [InlineData("float")]
    [InlineData("absolute")]
    [InlineData("max-content")]
    [InlineData("inline-block")]
    public void The_Text_And_The_Inline_Box_Are_On_One_Line(string box)
    {
        var words = MarkupBoxes.WordsIn(Lay(string.Format(Boxes[box], "aa bb <b>cc</b>"))).ToArray();

        Assert.Equal([0, 24, 48], words.Select(word => word.Left));
        Assert.All(words, word => Assert.Equal(words[0].Top, word.Top, 1));
    }

    /// <summary>
    /// With less room than that, the box takes the room there is, and its content wraps in it: "cc" is on the second line of a
    /// box 50px wide.
    /// </summary>
    [Theory]
    [InlineData("float:left")]
    [InlineData("position:absolute;left:0px")]
    [InlineData("width:fit-content")]
    [InlineData("display:inline-block")]
    public void The_Content_Wraps_Where_There_Is_Less_Room(string style)
    {
        var box = Lay($"<section style='display:block;position:relative;width:50px'><div style='{style}'>aa bb <b>cc</b></div></section>");

        Assert.Equal(50, box.Size.Width, 1);
        Assert.Equal(32, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// A box in the one that shrinks to fit is as wide as its own width makes it, whether it is a child of it or further in: a
    /// length in any unit, none at all, with its padding in it under <c>border-box</c>, or the content's under a keyword. The
    /// tracks of a grid are as wide as they are given, and a box with contained size is as if it were empty.
    /// </summary>
    [Theory]
    [InlineData("<p style='display:block;line-height:20px;width:2lh'>a</p>", 40)]
    [InlineData("<p style='display:block;width:0'>aaaa</p>b", 8)]
    [InlineData("<p style='display:block;width:60px;padding-left:5px'>a</p>", 65)]
    [InlineData("<p style='display:block;width:60px;padding-left:5px;box-sizing:border-box'>a</p>", 60)]
    [InlineData("<p style='display:block;width:50%'>aaaa</p>", 32)]
    [InlineData("<p style='display:block;width:max-content'>aa bb</p>", 40)]
    [InlineData("<p style='display:block;width:min-content'>aa bbb</p>", 24)]
    [InlineData("<p style='float:left;width:max-content'>aa bb</p>", 40)]
    [InlineData("<p style='float:left;width:min-content'>aa bbb</p>", 24)]
    [InlineData("aa <b style='width:100px'>bb</b>", 40)]
    [InlineData("<p style='display:grid;grid-template-columns:30px 40px'><b style='display:block'>a</b><b style='display:block'>b</b></p>", 70)]
    [InlineData("<p style='display:block;contain:size'>aaaa</p>b", 8)]
    public void A_Box_In_It_Is_As_Wide_As_Its_Own_Width_Makes_It(string content, int width)
    {
        Assert.Equal(width, Lay($"<div style='float:left'>{content}</div>").Size.Width, 1);
        Assert.Equal(width, Lay($"<section style='float:left'><div>{content}</div></section>").Size.Width, 1);
        Assert.Equal(width, Lay($"<div style='display:inline-block'>{content}</div>").Size.Width, 1);
    }

    /// <summary>White space between two elements is a space on the line under every <c>white-space</c> that keeps the line.</summary>
    [Theory]
    [InlineData("normal")]
    [InlineData("nowrap")]
    [InlineData("pre-line")]
    [InlineData("pre")]
    [InlineData("pre-wrap")]
    public void The_White_Space_Between_Two_Elements_Is_On_The_Line(string whiteSpace)
    {
        var box = Lay($"<div style='float:left;white-space:{whiteSpace}'><b>aa</b> <b>bb</b></div>");

        Assert.Equal(40, box.Size.Width, 1);
        Assert.Equal(16, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// An inline box that a <c>&lt;br&gt;</c> breaks has its left padding on the first line and its right padding on the last (CSS
    /// 2.1 §8.6): "xxaa" and "ccyy" each have 10px, not 20px. Broiler.HTML makes two boxes of it, each with all of the padding,
    /// but not in an inline-block.
    /// </summary>
    [Fact]
    public void An_Inline_Box_On_Two_Lines_Has_One_Side_Of_Its_Padding_On_Each()
    {
        var box = Lay("<div style='display:inline-block'>xx<b style='padding-left:10px;padding-right:10px'>aa<br/>cc</b>yy</div>");

        Assert.Equal(42, box.Size.Width, 1);
        Assert.Equal(32, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// Text goes on beside a float only in the anonymous blocks that a float splits a run of text into. With no float between
    /// them, two of them are two lines.
    /// </summary>
    [Fact]
    public void Two_Anonymous_Blocks_With_No_Float_Between_Them_Are_Two_Lines()
    {
        var page = new LayoutTestPage("1024px");
        var box = MarkupBoxes.Add(page.Block, "<div style='float:left'></div>");
        LayoutTestPage.Words(CssBoxHelper.CreateBlock(box, box.BaseUrl), "aaa");
        LayoutTestPage.Words(CssBoxHelper.CreateBlock(box, box.BaseUrl), "bb");
        page.Layout();

        Assert.Equal(24, box.Size.Width, 1);
        Assert.Equal(32, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// A block-level <c>::after</c> has no tag, as an anonymous block has none, but it is a block of its own: its text goes below
    /// the floats before it, two of 16px here, and the box is as wide as those.
    /// </summary>
    [Fact]
    public void A_Block_Level_Pseudo_Element_Is_Not_Beside_The_Floats_Before_It()
    {
        var page = new LayoutTestPage("1024px");
        var box = MarkupBoxes.Add(page.Block, "<div style='float:left'><i style='float:left'>xx</i><i style='float:left'>yy</i></div>");
        var after = CssBoxHelper.CreateBlock(box, box.BaseUrl);
        after.Content = "\"cccc\"";
        LayoutTestPage.Words(after, "cccc");
        page.Layout();

        Assert.Equal(32, box.Size.Width, 1);
        Assert.Equal(32, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// Broiler.HTML puts an anonymous block around an image that is block-level, 20px wide here before "aa", and up to
    /// 0.1.0-preview.36 also around one that floats. If the image floats, it is a float on the line of the text on both sides of
    /// it. If not, it is on a line of its own, below that of the text before it and the float on it, but beside a float with no
    /// text.
    /// </summary>
    [Theory]
    [InlineData("bbb", "left", 60)]
    [InlineData("bbb", "none", 24)]
    [InlineData("bbb<i style='float:left'>xx</i>", "none", 40)]
    [InlineData("<i style='float:left'>xx</i>", "none", 36)]
    public void The_Block_Around_An_Image_Is_A_Line_Unless_The_Image_Floats(string before, string imageFloat, int width)
    {
        var box = MarkupBoxes.Add(new LayoutTestPage("1024px").Block, $"<div>{before}</div>");

        var image = new CssBox(CssBoxHelper.CreateBlock(box, box.BaseUrl), new HtmlTag("img", true, null), box.BaseUrl) { Display = CssConstants.Inline, Float = imageFloat };
        image.Words.Add(new CssRectImage(image));
        LayoutTestPage.Words(CssBoxHelper.CreateBlock(box, box.BaseUrl), "aa");
        AnonymousBlockBoxes.Generate(box);

        // The page has no images to load, so the box is measured without laying it out.
        foreach (var word in MarkupBoxes.WordsIn(box))
            word.Width = word.IsImage ? 20 : 8 * word.Text!.Length;

        CssBoxHelper.GetMinMaxSumWords(box, out _, out double max);

        Assert.Equal(width, max, 1);
    }

    /// <summary>
    /// The cells of a table's row are side by side, each as wide as the widest line in it: 32px and 24px. A block in the second
    /// was measured from the start of the row, and the float was 32px wide.
    /// </summary>
    [Fact]
    public void A_Block_In_A_Table_Cell_Is_Beside_The_Cells_Before_It()
    {
        var box = Lay("<div style='float:left'><table style='display:table'><tr style='display:table-row'>"
            + "<td style='display:table-cell'>aaaa</td><td style='display:table-cell'><div>bbb</div><div>c</div></td></tr></table></div>");

        Assert.Equal(56, box.Size.Width, 1);
    }

    private static CssBox Lay(string markup)
    {
        var page = new LayoutTestPage("1024px");
        MarkupBoxes.Add(page.Block, markup);
        page.Layout();
        return MarkupBoxes.Find(page.Block.Boxes[0], "div");
    }
}
