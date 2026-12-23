using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A float with text before it stands beside the line of that text, and the text after it goes on there, also where there is a
/// <c>&lt;br&gt;</c> or a block in the same box (CSS 2.1 §9.2.1.1, §9.5).
/// </summary>
/// <remarks>
/// <para>
/// Beside a block, each run of text is in an anonymous block, and a float ended the run: "bb" in <c>aa &lt;i style="float:
/// left"&gt;x&lt;/i&gt; bb&lt;div&gt;cc&lt;/div&gt;</c> began a new line, the float went down with it, and the box was a line too
/// tall. Broiler.HTML makes the anonymous blocks of most boxes, as <see cref="MarkupBoxes"/> does here, and
/// <see cref="AnonymousBlockBoxes"/> those in an inline-block.
/// </para>
/// <para>
/// Every size and place here is the one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px wide
/// and a line 16px tall.
/// </para>
/// </remarks>
public sealed class FloatInTextTests
{
    /// <summary>The boxes that hold the content: the markup around it, whose first <c>div</c> is measured.</summary>
    private static readonly Dictionary<string, string> Boxes = new()
    {
        ["200px block"] = "<div style='width:200px'>{0}</div>",
        ["200px list item"] = "<div style='display:list-item;list-style-type:none;width:200px'>{0}</div>",
        ["float"] = "<div style='float:left'>{0}</div>",
        ["inline-block"] = "<div style='display:inline-block'>{0}</div>",
        ["table cell"] = "<section style='display:table'><p style='display:table-row'><div style='display:table-cell'>{0}</div></p></section>",
        ["flex item"] = "<section style='display:flex'><div>{0}</div></section>",
    };

    /// <summary>
    /// The content, how wide the lines in it are and how tall it is, and where its words are, with "right" for a character at the
    /// right side of the box.
    /// </summary>
    private static readonly (string Content, int Width, int Height, string Words)[] Contents =
    [
        ("aa <i style='float:left'>x</i> bb<br>cc", 48, 32, "aa@8,0 x@0,0 bb@32,0 cc@0,16"),
        ("aa <i style='float:right'>x</i> bb<br>cc", 48, 32, "aa@0,0 x@right,0 bb@24,0 cc@0,16"),
        ("aa <i style='float:left'>x</i> bb <i style='float:right'>y</i> cc<br>dd", 80, 32, "aa@8,0 x@0,0 bb@32,0 y@right,0 cc@56,0 dd@0,16"),
        ("aa <i style='float:left'>x</i> bb<div>cc</div>", 48, 32, "aa@8,0 x@0,0 bb@32,0 cc@0,16"),
        ("aa <i style='float:right'>x</i> bb<div>cc</div>", 48, 32, "aa@0,0 x@right,0 bb@24,0 cc@0,16"),
        ("<div>aa</div>bb <i style='float:left'>x</i> cc", 48, 32, "aa@0,0 bb@8,16 x@0,16 cc@32,16"),
        ("aa <img src='8x16' style='float:left'/> bb<br>cc", 48, 32, "aa@8,0 img@0,0 bb@32,0 cc@0,16"),
        ("aa <img src='8x16' style='float:right'/> bb<div>cc</div>", 48, 32, "aa@0,0 img@right,0 bb@24,0 cc@0,16"),

        // White space on one side of the float or on both is one space.
        ("<b>aa</b> <i style='float:left'>x</i> <b>bb</b><br>cc", 48, 32, "aa@8,0 x@0,0 bb@32,0 cc@0,16"),
        ("<b>aa</b><i style='float:left'>x</i><b>bb</b><br>cc", 40, 32, "aa@8,0 x@0,0 bb@24,0 cc@0,16"),

        // The float is the last thing before the <br> or the block.
        ("aa <i style='float:left'>x</i><br>cc", 24, 32, "aa@8,0 x@0,0 cc@0,16"),
        ("aa <i style='float:left'>x</i><div>cc</div>", 24, 32, "aa@8,0 x@0,0 cc@0,16"),
        ("aa<br>bb <i style='float:left'>x</i>", 24, 32, "aa@0,0 bb@8,16 x@0,16"),

        // It reaches the lines after its own, or a block that clears it.
        ("aa <i style='float:left;height:40px'>x</i> bb<br>cc<br>dd<br>ee", 48, 64, "aa@8,0 x@0,0 bb@32,0 cc@8,16 dd@8,32 ee@0,48"),
        ("aa <i style='float:left;height:40px'>x</i> bb<div style='clear:both'>cc</div>", 48, 56, "aa@8,0 x@0,0 bb@32,0 cc@0,40"),

        // A hidden box is no box at all.
        ("aa <u style='display:none'>n</u>bb<br>cc", 40, 32, "aa@0,0 bb@24,0 cc@0,16"),
        ("aa <u style='display:none'>n</u><i style='float:left'>x</i> bb<div>cc</div>", 48, 32, "aa@8,0 x@0,0 bb@32,0 cc@0,16"),

        // What was right already: the float at the start of a line, in an inline box, or with no text beside it.
        ("<i style='float:left'>x</i>aa bb<br>cc", 48, 32, "x@0,0 aa@8,0 bb@32,0 cc@0,16"),
        ("<i style='float:left'>x</i>aa bb<div>cc</div>", 48, 32, "x@0,0 aa@8,0 bb@32,0 cc@0,16"),
        ("aa<br><i style='float:left'>x</i>bb cc", 48, 32, "aa@0,0 x@0,16 bb@8,16 cc@32,16"),
        ("aa <i style='float:left'>x</i> bb cc", 72, 16, "aa@8,0 x@0,0 bb@32,0 cc@56,0"),
        ("aa <b><i style='float:left'>x</i> bb</b><br>cc", 48, 32, "aa@8,0 x@0,0 bb@32,0 cc@0,16"),
        ("aa <b><i style='float:left'>x</i> bb</b><div>cc</div>", 48, 32, "aa@8,0 x@0,0 bb@32,0 cc@0,16"),
    ];

    public static TheoryData<string, string, string, string> Pages()
    {
        var pages = new TheoryData<string, string, string, string>();

        foreach (string box in Boxes.Keys)
        {
            foreach (var (content, lines, height, words) in Contents)
            {
                int width = box.StartsWith("200px") ? 200 : lines;
                pages.Add(box, content, $"{width}x{height}", words.Replace("right", $"{width - 8}"));
            }
        }

        return pages;
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void The_Text_Goes_On_Beside_A_Float(string box, string content, string size, string words)
    {
        var laidOut = Lay(string.Format(Boxes[box], content));

        Assert.Equal(size, Size(laidOut));
        Assert.Equal(words, Words(laidOut));
    }

    /// <summary>With no text beside it, a float between two blocks is beside the second where there is room.</summary>
    [Theory]
    [InlineData("200px block", "200x32", "aa@0,0 x@0,16 bb@8,16")]
    [InlineData("200px list item", "200x32", "aa@0,0 x@0,16 bb@8,16")]
    [InlineData("float", "16x48", "aa@0,0 x@0,16 bb@0,32")]
    [InlineData("inline-block", "16x48", "aa@0,0 x@0,16 bb@0,32")]
    [InlineData("table cell", "16x48", "aa@0,0 x@0,16 bb@0,32")]
    [InlineData("flex item", "16x48", "aa@0,0 x@0,16 bb@0,32")]
    public void A_Float_Between_Two_Blocks_Is_Beside_The_Second(string box, string size, string words)
    {
        var laidOut = Lay(string.Format(Boxes[box], "<div>aa</div><i style='float:left'>x</i><div>bb</div>"));

        Assert.Equal(size, Size(laidOut));
        Assert.Equal(words, Words(laidOut));
    }

    /// <summary>
    /// An application can have an older Broiler.HTML than this layout, whose anonymous blocks end at a float. The box is as tall as
    /// it was with that, but it is as wide as it should be.
    /// </summary>
    [Theory]
    [InlineData("float")]
    [InlineData("table cell")]
    [InlineData("flex item")]
    public void A_Box_Whose_Text_Is_Split_At_Its_Floats_Is_As_Wide(string box)
    {
        foreach (var (content, width, _, _) in Contents)
        {
            // White space beside a float is gone there, which can be all that parts two words, and a hidden box parts text, too.
            if (content.StartsWith("<b>aa</b> ") || content.Contains("</u>bb"))
                continue;

            Assert.Equal((content, $"{width}"), (content, LayoutTestPage.Rounded(Lay(string.Format(Boxes[box], content), splitAtFloats: true).Size.Width)));
        }
    }

    /// <summary>
    /// A percentage of a height goes by the element that holds the text and the float, and not by the anonymous block that they are
    /// in (CSS 2.1 §9.2.1.1), which would leave the float without a height. The lines beside it are all three.
    /// </summary>
    [Theory]
    [InlineData("height:80px", "<br>cc<br>dd")]
    [InlineData("height:80px", "<div>cc</div><div>dd</div>")]
    [InlineData("display:inline-block;height:80px", "<div>cc</div><div>dd</div>")]
    [InlineData("float:left;height:80px", "<br>cc<br>dd")]
    [InlineData("display:inline-block;height:60px;min-height:80px", "<div>cc</div><div>dd</div>")]
    public void Half_The_Height_Is_That_Of_The_Element(string style, string rest)
    {
        var box = Lay($"<div style='{style}'>aa <i style='float:left;width:20px;height:50%'></i> bb{rest}</div>");

        Assert.Equal(40, MarkupBoxes.Find(box, "i").Size.Height, 1);
        Assert.Equal("aa@20,0 bb@44,0 cc@20,16 dd@20,32", Words(box));
    }

    /// <summary>So does a percentage of the height that a relatively positioned float is moved by (§9.4.3).</summary>
    [Theory]
    [InlineData("height:80px", "<br>cc", 40)]
    [InlineData("height:80px", "<div>cc</div>", 40)]
    [InlineData("display:inline-block;height:80px", "<div>cc</div>", 40)]
    [InlineData("display:inline-block", "<div>cc</div>", 0)]
    public void Half_The_Height_Down_Is_That_Of_The_Element(string style, string rest, int top)
    {
        var box = Lay($"<div style='{style}'>aa <i style='float:right;position:relative;top:50%'>x</i> bb{rest}</div>");

        Assert.Equal(top, MarkupBoxes.Find(box, "i").Location.Y - box.Location.Y, 1);
    }

    /// <summary>In a box as tall as its content, half of the height is none.</summary>
    [Fact]
    public void Half_Of_No_Height_Is_That_Of_The_Content()
    {
        var box = Lay("<div>aa <i style='float:left;height:50%'>x</i> bb<div>cc</div></div>");

        Assert.Equal(16, MarkupBoxes.Find(box, "i").Size.Height, 1);
    }

    /// <summary>
    /// A block that clears a float with half the height of the element is below it. The height was taken for half of the float's own,
    /// and the block stood beside it.
    /// </summary>
    [Theory]
    [InlineData("aa <i style='float:left;width:20px;height:50%'></i> bb<div style='clear:both'>cc</div>", "aa@20,0 bb@44,0 cc@0,40")]
    [InlineData("<i style='float:left;width:20px;height:50%'></i>bb<div style='clear:left'>cc</div>", "bb@20,0 cc@0,40")]
    [InlineData("aa <img src='20x20' style='float:left;height:50%'/> bb<div style='clear:both'>cc</div>", "aa@40,0 img@0,0 bb@64,0 cc@0,40")]
    public void A_Block_Clears_Half_The_Height_Of_The_Element(string content, string words)
    {
        Assert.Equal(words, Words(Lay($"<div style='height:80px'>{content}</div>")));
        Assert.Equal(words, Words(Lay($"<div style='display:inline-block;height:80px'>{content}</div>")));
    }

    /// <summary>
    /// An inline-block is a formatting context, and as tall as the floats in it reach, also those that are not its children
    /// (§10.6.7): in the text beside a block, or in a block. It ended at its blocks. A positioned box is no float (§9.7).
    /// </summary>
    [Theory]
    [InlineData("aa <i style='float:left;height:50px'>x</i> bb<div>cc</div>", 50)]
    [InlineData("<div>cc</div>aa <i style='float:left;height:50px;margin-bottom:4px'>x</i>", 70)]
    [InlineData("<p style='display:block'>aa<i style='float:left;height:50px'>x</i></p>", 50)]
    [InlineData("<i style='float:left;height:50px;margin-bottom:4px'>x</i><p style='display:block'>aa</p>", 54)]
    [InlineData("<i style='float:left;height:50px;margin-bottom:4px'>x</i><p style='display:block'>aaaaaaaaaa</p>", 70)]
    [InlineData("<p style='display:block'>aa<i style='float:left;height:10px'>x</i></p>", 16)]
    [InlineData("<p style='display:flow-root'>aa<i style='float:left;height:50px'>x</i></p>", 50)]
    [InlineData("<p style='display:block'>aa</p><i style='position:absolute;float:left;height:50px'>x</i>", 16)]
    public void An_Inline_Block_Holds_All_Floats_In_It(string content, int height)
    {
        var box = Lay($"<div style='display:inline-block;width:80px;padding-bottom:3px'>{content}</div>");

        Assert.Equal(height + 3, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// The line after a <c>&lt;br&gt;</c> begins beside a float on the left that reaches it, or below where it does not fit there. An
    /// inline-block and a flex item lay out lines with nothing but <c>&lt;br&gt;</c>s between them in one go, and the line began under
    /// the float.
    /// </summary>
    [Theory]
    [InlineData("<i style='float:left;width:20px;height:40px'></i>aa<br>bb<br>cc<br>dd", "aa@20,0 bb@20,16 cc@20,32 dd@0,48")]
    [InlineData("<i style='float:left;width:20px;height:40px'></i>aa<br><b>bb</b> cc", "aa@20,0 bb@20,16 cc@44,16")]
    [InlineData("<i style='float:right;width:20px;height:40px'></i>aa<br>bb", "aa@0,0 bb@0,16")]
    [InlineData("<i style='float:left;width:20px;height:40px'></i>aa<br>bbbbbbbbb", "aa@20,0 bbbbbbbbb@0,40")]
    [InlineData("aa<br>bb <i style='float:left;width:20px;height:40px'></i><br>cc", "aa@0,0 bb@20,16 cc@20,32")]
    public void The_Line_After_A_Line_Break_Is_Beside_The_Float(string content, string words)
    {
        Assert.Equal(words, Words(Lay($"<div style='display:inline-block;width:80px'>{content}</div>")));
        Assert.Equal(words, Words(Lay($"<section style='display:flex'><div style='width:80px'>{content}</div></section>")));
        Assert.Equal(words, Words(Lay($"<div style='width:80px'>{content}</div>")));
    }

    /// <summary>
    /// A float at the start of a line is not taken into the anonymous block of the text before it: after a line break that
    /// <c>white-space</c> keeps, at whose end that block ends, or after nothing but a positioned box, which would move with it.
    /// </summary>
    [Theory]
    [InlineData("white-space:pre-wrap", "aa&#10;bb&#10;<i style='float:left'>x</i><div>cc</div>", "aa@0,0 bb@0,16 x@0,32 cc@8,32")]
    [InlineData("white-space:pre-line", "aa <b>bb&#10;</b><i style='float:left'>x</i><div>cc</div>", "aa@0,0 bb@24,0 x@0,16 cc@8,16")]
    [InlineData("white-space:pre-wrap", "aa&#10;<i style='float:left'>x</i>bb<div>cc</div>", "aa@0,0 x@0,16 bb@8,16 cc@0,32")]
    [InlineData("white-space:normal", "<div>aa</div><b style='position:absolute'>t</b><i style='float:left'>x</i><div>cc</div>", "aa@0,0 t@0,16 x@0,16 cc@8,16")]
    public void A_Float_At_The_Start_Of_A_Line_Stays_There(string style, string content, string words)
    {
        var box = Lay($"<div style='display:inline-block;width:200px;{style}'>{content}</div>");

        Assert.Equal(words, Words(box));
    }

    /// <summary>The text around a float is in one anonymous block with it, and a second pass finds nothing left to do.</summary>
    [Fact]
    public void The_Float_Is_In_The_Anonymous_Block_Of_Its_Text()
    {
        var box = MarkupBoxes.Add(new LayoutTestPage("1024px").Block,
            "<div style='display:inline-block'><i style='float:left'>x</i>aa <i style='float:left'>y</i> bb<u style='display:none'>n</u><i style='float:left'>z</i><div>cc</div></div>");

        AnonymousBlockBoxes.Generate(box);
        AnonymousBlockBoxes.Generate(box);

        Assert.Equal(["i", null, "div"], box.Boxes.Select(child => child.HtmlTag?.Name));
        Assert.Equal([null, "i", null, "u", "i"], box.Boxes[1].Boxes.Select(child => child.HtmlTag?.Name));
        Assert.All(box.Boxes[1].Boxes, child => Assert.Same(box.Boxes[1], child.ParentBox));
    }

    private static CssBox Lay(string markup, bool splitAtFloats = false)
    {
        var page = new LayoutTestPage("1024px");
        MarkupBoxes.Add(page.Block, markup, splitAtFloats);
        page.Layout();
        return MarkupBoxes.Find(page.Block.Boxes[0], "div");
    }

    private static string Size(CssBox box) =>
        $"{LayoutTestPage.Rounded(box.Size.Width)}x{LayoutTestPage.Rounded(box.ActualBottom - box.Location.Y)}";

    /// <summary>The words in a box and the floated images, each with its place in the box, as <c>aa@8,0 img@0,0</c>.</summary>
    private static string Words(CssBox box) =>
        string.Join(" ", MarkupBoxes.WordsIn(box).Where(IsShown).Select(word => word.IsImage
            ? Place("img", word.OwnerBox.Location.X, word.OwnerBox.Location.Y)
            : Place(word.Text!, word.Left, word.Top)));

    private static bool IsShown(CssRect word) =>
        (word.IsImage || !string.IsNullOrWhiteSpace(word.Text)) && word.OwnerBox.ParentBox!.Display != CssConstants.None;

    private static string Place(string name, double left, double top) => FormattableString.Invariant($"{name}@{left:0.#},{top:0.#}");
}
