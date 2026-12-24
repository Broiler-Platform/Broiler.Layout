using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// An absolutely or fixed positioned box is out of the flow, whatever its <c>display</c> (CSS 2.1 §9.6.1). The text around it is
/// where it is without the box, and a block-level one is at the start of the line below the text before it (§10.6.4).
/// </summary>
/// <remarks>
/// <para>
/// It counted as a block, and the text on each side of it got an anonymous block of its own (§9.2.1.1): "bbbb" in <c>aaaa &lt;div
/// style="position: absolute"&gt;x&lt;/div&gt;bbbb</c> began a new line, and the box around it was a line too tall. Broiler.HTML
/// makes the anonymous blocks of most boxes, as <see cref="MarkupBoxes"/> does here, and <see cref="AnonymousBlockBoxes"/> those
/// in an inline-block. Both go by <see cref="LayoutBoxUtils.LaysOutOnLines"/>.
/// </para>
/// <para>
/// In the contents <c>*</c> is the positioned box, which is 8px wide. Every size and place here is the one Chromium 159 gives the
/// same markup in a font of the same metrics: a character is 8px wide and a line 16px tall. Every page is laid out twice, and
/// comes out the same.
/// </para>
/// </remarks>
public sealed class PositionedBlockInTextTests
{
    private const string Block = "<div style='position:absolute'>x</div>";

    /// <summary>What <c>*</c> stands for: a block of each kind, and one of any other element.</summary>
    private static readonly string[] PositionedBlocks =
    [
        Block,
        "<div style='position:fixed'>x</div>",
        "<b style='position:absolute;display:block'>x</b>",
        "<b style='position:absolute;display:flex'>x</b>",
        "<canvas width='8' height='5' style='position:absolute;display:block'/>",
        "<img src='8x5' style='position:absolute;display:block'/>",
        "<img src='8x5' style='position:fixed;display:block'/>",
    ];

    /// <summary>
    /// The content, how wide the lines in it are and how tall it is, and where its words and the positioned box are.
    /// </summary>
    private static readonly (string Content, int Width, int Height, string Words, string Place)[] Contents =
    [
        ("aaaa *bbbb", 72, 16, "aaaa@0,0 bbbb@40,0", "0,16"),
        ("aaaa <a>*bbbb</a>", 72, 16, "aaaa@0,0 bbbb@40,0", "0,16"),
        ("aaaa<a><i>*</i></a>bbbb", 64, 16, "aaaa@0,0 bbbb@32,0", "0,16"),
        ("*aaaa", 32, 16, "aaaa@0,0", "0,0"),
        ("aaaa*", 32, 16, "aaaa@0,0", "0,16"),

        // White space on one side of it or on both is one space.
        ("<b>aaaa</b> <a>bb</a>* <b>cc</b>", 80, 16, "aaaa@0,0 bb@40,0 cc@64,0", "0,16"),
        ("<b>aaaa</b> * <b>bbbb</b>", 72, 16, "aaaa@0,0 bbbb@40,0", "0,16"),
        ("<b>aaaa</b>*<b>bbbb</b>", 64, 16, "aaaa@0,0 bbbb@32,0", "0,16"),

        // There is a <br> or a block in the same box.
        ("aaaa *bbbb<br>cccc", 72, 32, "aaaa@0,0 bbbb@40,0 cccc@0,16", "0,16"),
        ("aaaa<br>bbbb *cccc", 72, 32, "aaaa@0,0 bbbb@0,16 cccc@40,16", "0,32"),
        ("aaaa<br>*bbbb", 32, 32, "aaaa@0,0 bbbb@0,16", "0,16"),
        ("aaaa *bbbb<div>cccc</div>", 72, 32, "aaaa@0,0 bbbb@40,0 cccc@0,16", "0,16"),
        ("aaaa *<div>cccc</div>", 32, 32, "aaaa@0,0 cccc@0,16", "0,16"),
        ("<div>aaaa</div>bbbb *cccc", 72, 32, "aaaa@0,0 bbbb@0,16 cccc@40,16", "0,32"),
        ("<div>aaaa</div>*bbbb", 32, 32, "aaaa@0,0 bbbb@0,16", "0,16"),
        ("<div>aaaa *bbbb</div>cccc", 72, 32, "aaaa@0,0 bbbb@40,0 cccc@0,16", "0,16"),

        // A float is beside the line, too, and a hidden box is no box at all.
        ("aaaa <i style='float:left'>f</i>*bbbb<div>cccc</div>", 80, 32, "aaaa@8,0 f@0,0 bbbb@48,0 cccc@0,16", "0,16"),
        ("aaaa <u style='display:none'>n</u>*bbbb<div>cccc</div>", 72, 32, "aaaa@0,0 bbbb@40,0 cccc@0,16", "0,16"),
    ];

    public static TheoryData<string, string, string, string, string> Pages()
    {
        var pages = new TheoryData<string, string, string, string, string>();

        foreach (string box in FloatInTextTests.Boxes.Keys)
        {
            foreach (var (content, lines, height, words, place) in Contents)
                pages.Add(box, content, $"{(box.StartsWith("200px") ? 200 : lines)}x{height}", words, place);
        }

        return pages;
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void The_Text_Goes_On_Past_A_Positioned_Block(string box, string content, string size, string words, string place)
    {
        string markup = string.Format(FloatInTextTests.Boxes[box], content);

        Assert.Equal((size, words, ""), Lay(markup.Replace("*", "")));

        foreach (string positioned in PositionedBlocks)
            Assert.Equal((positioned, (size, words, place)), (positioned, Lay(markup.Replace("*", positioned))));
    }

    /// <summary>
    /// Where nothing in the flow is on a line, there is none that the box could break. It is laid out as the blocks beside it are,
    /// as it was. <see cref="AnonymousBlockBoxes"/> makes an anonymous block for an inline-level box beside it, though not for the
    /// two of them, which would need another one.
    /// </summary>
    [Theory]
    [InlineData("*", 0, 0, "", "0,0")]
    [InlineData("**", 0, 0, "", "0,0 0,0")]
    [InlineData("*<div>aaaa</div>", 32, 16, "aaaa@0,0", "0,0")]
    [InlineData("<div>aaaa</div>*", 32, 16, "aaaa@0,0", "0,16")]
    [InlineData("<div>aaaa</div>*<div>bbbb</div>", 32, 32, "aaaa@0,0 bbbb@0,16", "0,16")]
    [InlineData("<u style='position:absolute'>y</u>*", 0, 0, "", "0,0 0,0")]
    [InlineData("<div>aaaa</div><u style='position:absolute'>y</u>*<div>bbbb</div>", 32, 32, "aaaa@0,0 bbbb@0,16", "0,16 0,16")]
    public void Among_Blocks_It_Is_Laid_Out_As_One(string content, int blocks, int height, string words, string places)
    {
        foreach (var (box, markup) in FloatInTextTests.Boxes)
        {
            string size = $"{(box.StartsWith("200px") ? 200 : blocks)}x{height}";
            Assert.Equal((box, (size, words, places)), (box, Lay(string.Format(markup, content.Replace("*", Block)))));
        }
    }

    /// <summary>Its insets have it elsewhere, and the text goes on all the same.</summary>
    [Theory]
    [InlineData("top:3px;left:50px", "50,3")]
    [InlineData("right:0;bottom:0", "192,16")]
    [InlineData("left:50px", "50,16")]
    [InlineData("top:3px", "0,3")]
    public void Insets_Have_It_Elsewhere(string insets, string place)
    {
        foreach (string content in new[] { "aaaa *bbbb<div>cccc</div>", "aaaa <a>*bbbb</a><br>cccc" })
        {
            var laidOut = Lay($"<div style='position:relative;width:200px'>{content.Replace("*", $"<div style='position:absolute;{insets}'>x</div>")}</div>");

            Assert.Equal(("200x32", "aaaa@0,0 bbbb@40,0 cccc@0,16", place), laidOut);
        }
    }

    /// <summary>
    /// A line does not break at the box (CSS Text 3 §5.1): "mmm" and "eeeee" are one word with it between them, and where that does
    /// not fit, it goes to the next line. An inline-block that is positioned was a break, too.
    /// </summary>
    [Theory]
    [InlineData("80.5px", "mmm<a>*eeeee jjjj</a>", "mmm@0,0 eeeee@24,0 jjjj@0,16", "0,16")]
    [InlineData("80.5px", "kk mmm<a>*eeeee</a>", "kk@0,0 mmm@0,16 eeeee@24,16", "0,32")]
    [InlineData("80.5px", "kk mmm*<a>eeeee</a>", "kk@0,0 mmm@0,16 eeeee@24,16", "0,32")]
    [InlineData("80.5px", "kk mmm *eeeee", "kk@0,0 mmm@24,0 eeeee@0,16", "0,16")]
    [InlineData("80.5px", "kk mmm <a>*eeeee</a>", "kk@0,0 mmm@24,0 eeeee@0,16", "0,16")]
    public void It_Is_No_Place_To_Break_A_Line(string width, string content, string words, string place)
    {
        foreach (string positioned in PositionedBlocks)
        {
            var laidOut = Lay($"<div style='width:{width}'>{content.Replace("*", positioned)}</div>");
            Assert.Equal((positioned, ("80.5x32", words, place)), (positioned, laidOut));
        }

        var beside = Lay($"<div style='width:{width}'>{content.Replace("*", "<b style='position:absolute;display:inline-block'>x</b>")}</div>");
        Assert.Equal(("80.5x32", words), (beside.Size, beside.Words));
    }

    /// <summary>
    /// The box is below a line that has anything on it before the box: content, or an inline box that starts with a margin, a border
    /// or padding, or that has ended with nothing in it, as an anchor does. Else it is at the top of the line, before the text.
    /// </summary>
    [Theory]
    [InlineData("<a>*bbbb</a>", "bbbb@0,0", "0,0")]
    [InlineData("<i style='display:inline-block;width:5px;height:5px'></i>*bbbb", "bbbb@5,0", "0,16")]
    [InlineData("&#160;*bbbb", "bbbb@8,0", "0,16")]
    [InlineData(" *bbbb", "bbbb@0,0", "0,0")]

    // An inline box with an edge at its start, also where the two of them cancel out.
    [InlineData("<a style='padding-left:6px'>*bbbb</a>", "bbbb@6,0", "0,16")]
    [InlineData("<a style='margin-left:6px'><b>*bbbb</b></a>", "bbbb@6,0", "0,16")]
    [InlineData("<a style='border-left-width:6px;border-left-style:solid'>*bbbb</a>", "bbbb@6,0", "0,16")]
    [InlineData("<a style='margin-left:-3px;padding-left:3px'>*bbbb</a>", "bbbb@0,0", "0,16")]
    [InlineData("<a style='padding-right:6px'>*bbbb</a>", "bbbb@0,0", "0,0")]
    [InlineData("<a style='padding-top:6px'>*bbbb</a>", "bbbb@0,0", "0,0")]
    [InlineData("<a style='padding-left:6px'></a>*bbbb", "bbbb@6,0", "0,16")]

    // One that has ended. A float or a positioned box in it is something, though it is not on the line.
    [InlineData("<a></a>*bbbb", "bbbb@0,0", "0,16")]
    [InlineData("<a><b></b></a>*bbbb", "bbbb@0,0", "0,16")]
    [InlineData("<a><u style='display:none'>n</u></a>*bbbb", "bbbb@0,0", "0,16")]
    [InlineData("<a><u style='position:absolute'>y</u></a>*bbbb", "bbbb@0,0", "0,0 0,0")]
    [InlineData("<a><u style='float:left'>f</u></a>*bbbb", "f@0,0 bbbb@8,0", "0,0")]
    [InlineData("<u style='float:left'>f</u>*bbbb", "f@0,0 bbbb@8,0", "0,0")]
    [InlineData("<u style='display:none'>n</u>*bbbb", "bbbb@0,0", "0,0")]
    public void It_Is_Below_What_Is_Before_It_On_The_Line(string content, string words, string place)
    {
        var laidOut = Lay($"<div style='width:200px'>{content.Replace("*", Block)}</div>");

        Assert.Equal(("200x16", words, place), laidOut);
    }

    /// <summary>
    /// An inline box that goes on to the next line with what is in it counts there, and not on the line before. So does one of
    /// right-to-left text, which starts on its right.
    /// </summary>
    [Theory]
    [InlineData("width:60px", "aaaa <a>*bbbb</a>", "aaaa@0,0 bbbb@0,16", "0,16")]
    [InlineData("width:60px", "aaaa <a style='padding-left:2px'>*bbbb</a>", "aaaa@0,0 bbbb@2,16", "0,32")]
    [InlineData("width:60px", "<a></a>aaaa <b>*bbbb</b>", "aaaa@0,0 bbbb@0,16", "0,16")]
    [InlineData("width:200px;direction:rtl", "אאאא *בב", "אאאא@168,0 בב@144,0", "192,16")]
    [InlineData("width:200px;direction:rtl", "<a style='padding-right:3px'>*אא</a>", "אא@181,0", "192,16")]
    [InlineData("width:200px;direction:rtl", "<a style='padding-left:3px'>*אא</a>", "אא@184,0", "192,0")]
    public void An_Inline_Box_Counts_On_The_Line_It_Starts_On(string style, string content, string words, string place)
    {
        var laidOut = Lay($"<div style='{style}'>{content.Replace("*", Block)}</div>");

        Assert.Equal((words, place), (laidOut.Words, laidOut.Places));
    }

    /// <summary>
    /// So does the line in vertical text, and the block is 16px wide. The place of the box is not turned with the lines there, as that
    /// of no positioned box is.
    /// </summary>
    [Fact]
    public void Vertical_Text_Goes_On_Past_It()
    {
        foreach (string positioned in PositionedBlocks)
        {
            var laidOut = Lay($"<div style='height:200px;writing-mode:vertical-rl'>aaaa {positioned}bbbb</div>");
            Assert.Equal((positioned, "16x200", "aaaa@0,0 bbbb@0,40"), (positioned, laidOut.Size, laidOut.Words));
        }
    }

    /// <summary>
    /// The run of text beside a block takes the box into its anonymous block, but not one that comes before all the text: that is
    /// at the top, before the block of the line. A second pass finds nothing left to do.
    /// </summary>
    [Fact]
    public void The_Box_Is_In_The_Anonymous_Block_Of_Its_Text()
    {
        var box = MarkupBoxes.Add(new LayoutTestPage("1024px").Block, $"<div style='display:inline-block'>{Block}aa {Block} bb{Block}"
            + $"<section style='display:block'>cc</section>{Block}<u style='position:absolute'>y</u>{Block}</div>");

        AnonymousBlockBoxes.Generate(box);
        AnonymousBlockBoxes.Generate(box);

        Assert.Equal(["div", null, "section", "div", null, "div"], box.Boxes.Select(child => child.HtmlTag?.Name));
        Assert.Equal([null, "div", null, "div"], box.Boxes[1].Boxes.Select(child => child.HtmlTag?.Name));
        Assert.Equal(["u"], box.Boxes[4].Boxes.Select(child => child.HtmlTag?.Name));
        Assert.All(box.Boxes[1].Boxes, child => Assert.Same(box.Boxes[1], child.ParentBox));
    }

    /// <summary>
    /// An application can have an older Broiler.HTML than this layout, whose anonymous blocks end at the box. The page is laid out
    /// as it was with that: with "bbbb" on the next line, and the box above it.
    /// </summary>
    [Theory]
    [InlineData("aaaa *bbbb")]
    [InlineData("aaaa * bbbb")]
    public void An_Older_Broiler_Html_Has_The_Text_On_Two_Lines(string content)
    {
        foreach (string positioned in PositionedBlocks)
        {
            var laidOut = Lay($"<div style='width:200px'>{content.Replace("*", positioned)}</div>", splitAtPositioned: true);
            Assert.Equal((positioned, ("200x32", "aaaa@0,0 bbbb@0,16", "0,16")), (positioned, laidOut));
        }
    }

    /// <summary>
    /// The size of the first <c>div</c> on a page, and how far the words in the flow and the positioned boxes in it are from its left
    /// and its top. The page is laid out twice.
    /// </summary>
    internal static (string Size, string Words, string Places) Lay(string markup, bool splitAtPositioned = false)
    {
        var page = new LayoutTestPage("1024px");
        MarkupBoxes.Add(page.Block, markup, splitAtPositioned: splitAtPositioned);
        var box = MarkupBoxes.Find(page.Block.Boxes[0], "div");

        page.Layout();
        var first = Measure();
        page.Layout();
        Assert.Equal((markup, first), (markup, Measure()));
        return first;

        (string, string, string) Measure() => (
            $"{LayoutTestPage.Rounded(box.Size.Width)}x{LayoutTestPage.Rounded(box.ActualBottom - box.Location.Y)}",
            string.Join(" ", MarkupBoxes.WordsIn(box).Where(IsInFlow).Select(word => $"{word.Text}@{Place(word.Left, word.Top)}")),
            string.Join(" ", MarkupBoxes.InDocumentOrder(box).Where(CssBoxHelper.IsOutOfFlowPositioned).Select(positioned => Place(positioned.Location.X, positioned.Location.Y))));

        string Place(double left, double top) => $"{LayoutTestPage.Rounded(left - box.Location.X)},{LayoutTestPage.Rounded(top - box.Location.Y)}";

        bool IsInFlow(CssRect word) => !word.IsImage && !string.IsNullOrWhiteSpace(word.Text)
            && word.OwnerBox.ParentBox!.Display != CssConstants.None && !CssLayoutEngine.IsInAbsposSubtree(word.OwnerBox, box);
    }
}
