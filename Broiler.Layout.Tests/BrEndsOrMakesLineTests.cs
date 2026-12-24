using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A <c>&lt;br&gt;</c> ends the line before it, or makes an empty one where nothing is on that line: after another
/// <c>&lt;br&gt;</c>, after a block and at the start of one, whatever inline elements these are in.
/// </summary>
/// <remarks>
/// <para>
/// Layout asked whether there is any text in the inline element before a <c>&lt;br&gt;</c>, and not whether that text is still on
/// the line: <c>&lt;b&gt;bbbb&lt;br&gt;&lt;/b&gt;&lt;br&gt;eeee</c> was two lines tall in an inline-block and in a flex item,
/// where browsers make it three.
/// </para>
/// <para>
/// Broiler.HTML marks the <c>&lt;br&gt;</c>s it takes to make an empty line, with a height of .95em, and it does not look into
/// inline elements either. So all the pages here are laid out twice, with every <c>&lt;br&gt;</c> marked and with none.
/// </para>
/// <para>
/// Every size is the one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px wide, and a line
/// 20px tall. The words are given by lines: "aa//bb" is "aa" on the first and "bb" on the third.
/// </para>
/// </remarks>
public sealed class BrEndsOrMakesLineTests
{
    private const string InlineBlock = "<s style='display:inline-block;width:8px;height:8px'></s>";

    // What is on no line. The x is left out of the lines that are compared.
    private const string Hidden = "<i style='display:none'>x</i>";
    private const string Positioned = "<i style='position:absolute'>x</i>";
    private const string Float = "<i style='float:right'>x</i>";

    private static readonly Uri BaseUrl = new("file:///br-ends-or-makes-line.html");

    /// <summary>
    /// The boxes that hold the content: the markup around it, whose first <c>div</c> is measured. In the first two, Broiler.HTML
    /// puts the lines between the <c>&lt;br&gt;</c>s into anonymous blocks. In the others, layout flows them in one pass.
    /// </summary>
    private static readonly Dictionary<string, string> Boxes = new()
    {
        ["block"] = "<div style='width:200px'>{0}</div>",
        ["float"] = "<div style='float:left;width:200px'>{0}</div>",
        ["inline-block"] = "<div style='display:inline-block;width:200px'>{0}</div>",
        ["flex item"] = "<section style='display:flex'><div style='width:200px'>{0}</div></section>",
        ["grid item"] = "<section style='display:grid'><div style='width:200px'>{0}</div></section>",
        ["block in an inline-block"] = "<section style='display:inline-block'><div style='width:200px'>{0}</div></section>",
        ["block in a flex item"] = "<section style='display:flex'><article style='display:block'><div style='width:200px'>{0}</div></article></section>",
    };

    private static readonly (string Content, int Height, string Lines)[] Contents =
    [
        // After an inline element that ends with a <br>.
        ("<b>bbbb<br></b><br>eeee", 60, "bbbb//eeee"),
        ("<b>bbbb<br></b><br><br>eeee", 80, "bbbb///eeee"),
        ("<i><b>bbbb<br></b></i><br>eeee", 60, "bbbb//eeee"),
        ("<b>bbbb<br> </b> <br>eeee", 60, "bbbb//eeee"),
        ("<b>aa<br><br></b><br>bb", 80, "aa///bb"),

        // The text before that is outside of the element, or the second <br> is in one, too.
        ("aa<b><br></b><br>bb", 60, "aa//bb"),
        ("aa<br><b><br>bb</b>", 60, "aa//bb"),
        ("aa<br><b><br></b>bb", 60, "aa//bb"),
        ("<b>aa<br></b><i><br></i>bb", 60, "aa//bb"),
        ("aa<b><br></b><i><br></i><u><br></u>bb", 80, "aa///bb"),

        // At the start, and after a block.
        ("<br>aa", 40, "/aa"),
        ("<b><br></b><br>aa", 60, "//aa"),
        ("<div>aa</div><br>bb", 60, "aa//bb"),
        ("<div><s style='display:inline-block'>aa</s></div><br>bb", 60, "aa//bb"),

        // What is on no line makes no difference.
        ("<b>aa<br></b><i></i><br>bb", 60, "aa//bb"),
        ("<b>aa<br>" + Hidden + "</b><br>bb", 60, "aa//bb"),
        ("<b>aa<br>" + Positioned + "</b><br>bb", 60, "aa//bb"),
        ("<b>aa<br>" + Float + "</b><br>bb", 60, "aa//bb"),

        // After what is on the line, the <br> only ends it.
        ("<a>one</a><br>two", 40, "one/two"),
        ("bbbb<br><br>eeee", 60, "bbbb//eeee"),
        ("<b>aa<br>bb</b><br>cc", 60, "aa/bb/cc"),
        ("<b><br>aa</b><br>bb", 60, "/aa/bb"),
        ("<div>aa</div>bb<br>cc", 60, "aa/bb/cc"),
        ("<b>aa</b><i></i><br>bb", 40, "aa/bb"),
        ("<b>aa</b> <i> </i> <br>bb", 40, "aa/bb"),
        ("<b>aa</b>" + Hidden + "<br>bb", 40, "aa/bb"),
        ("<b>aa</b>" + Positioned + "<br>bb", 40, "aa/bb"),
        ("<b>aa</b>" + Float + "<br>bb", 40, "aa/bb"),

        // An inline-block, a canvas and a no-break space are on the line like a word.
        ("<b>" + InlineBlock + "</b><br>bb", 40, "/bb"),
        ("<b>" + InlineBlock + " </b><br>bb", 40, "/bb"),
        ("<b>aa<br>" + InlineBlock + "</b><br>bb", 60, "aa//bb"),
        ("<b>" + InlineBlock + "<br></b><br>bb", 60, "//bb"),
        ("<b><canvas width='8' height='8' style='width:8px;height:8px'></canvas></b><br>bb", 40, "/bb"),
        ("<b>&#160;</b><br>bb", 40, "/bb"),
        ("<b>aa<br>&#160;</b><br>bb", 60, "aa//bb"),

        // An empty inline element makes a line by its padding, a border or a margin at its left or right, or by those of the
        // element around it, and the <br> ends that line. By what it has above or below, it makes none.
        ("<a style='padding-left:6px'></a><br>bb", 40, "/bb"),
        ("aa<br><a style='margin-right:6px'></a> <br>bb", 60, "aa//bb"),
        ("aa<br><b style='padding-left:6px'><i></i><br>bb</b>", 60, "aa//bb"),
        ("<a style='padding-left:6px'></a><br><i></i><br>bb", 60, "//bb"),
        ("aa<br><a style='padding-top:6px'></a><br>bb", 60, "aa//bb"),

        // Beside a float, the lines are laid out twice, each as tall as it was. That goes for the one with the empty element, and
        // not for what is left over around the <br>.
        (Float + "<a style='padding-left:6px'></a><br>bb", 40, "/bb"),
        (Float + "<a style='padding-left:6px'></a><br>", 20, ""),
        (Float + "aa<br><a style='padding-left:6px'></a><br><br>bb", 80, "aa///bb"),

        // Without an empty element in it, the one with the padding makes no line, and the <br> does. White space is none.
        ("aa<br><b style='padding-left:6px'> " + Positioned + "<br>bb</b>", 60, "aa//bb"),

        // At the end, an empty line is as tall as anywhere else, and the <br> that only ends a line begins no other one.
        ("aa<br>", 20, "aa"),
        ("aa<br><br>", 40, "aa/"),
        ("aa<br><br><br>", 60, "aa//"),
        ("<br>", 20, ""),
        ("<br><br>", 40, "/"),
        ("<b>aa<br><br></b>", 40, "aa/"),
        ("<b>aa<br></b> <i><br></i> ", 40, "aa/"),
        ("aa<br><br>" + Hidden + Positioned + "<i></i>", 40, "aa/"),
        ("<div>aa<br><br></div>", 40, "aa/"),
        ("<div>aa<br><br></div><div>bb<br></div>", 60, "aa//bb"),
        ("<b style='vertical-align:20px'>aa</b><br><br>", 60, "aa//"),
        ("<b style='line-height:40px'>aa<br><br></b>", 80, "aa///"),

        // It is no less tall than the others where the element that the <br> is in has a smaller line height.
        ("<b style='line-height:10px'>aa<br><br>bb</b>", 60, "aa//bb"),
        ("<b style='line-height:10px'>aa<br><br></b>", 40, "aa/"),
        ("aa<br><b style='line-height:10px'><br></b>bb", 60, "aa//bb"),

        // So is a block with nothing in it, which the last four of the boxes have on their lines.
        ("aa<div style='height:20px'></div>", 40, "aa/"),
    ];

    /// <summary>
    /// With <c>white-space: pre</c> or <c>pre-wrap</c>, a line feed ends a line, too, and a <c>&lt;br&gt;</c> after it makes an
    /// empty one.
    /// </summary>
    private static readonly (string Content, int Height, string Lines)[] KeptLineFeeds =
    [
        ("aa\n<br>bb", 60, "aa//bb"),
        ("<b>aa\n</b><br>bb", 60, "aa//bb"),
        ("aa\n\n<br>bb", 80, "aa///bb"),
        ("aa\n<br><br>bb", 80, "aa///bb"),
        ("aa<br>\nbb", 60, "aa//bb"),
        ("aa\n<i></i><br>bb", 60, "aa//bb"),
        ("aa\n<b><br></b>bb", 60, "aa//bb"),
        ("<b>aa\n<br></b><br>bb", 80, "aa///bb"),
        ("aa\nbb<br>cc", 60, "aa/bb/cc"),

        // Nothing but line feeds before the <br>, or after it.
        ("\n<br>bb", 60, "//bb"),
        ("<b>\n</b><br>bb", 60, "//bb"),
        ("<b>\n<br></b>bb", 60, "//bb"),
        ("\n\n<br>bb", 80, "///bb"),
        ("aa\n<br>\n", 60, "aa//"),
        ("aa<br>\n", 40, "aa/"),

        // Nothing but an empty element with padding is on the line that the line feed ends, or on the one after it.
        ("<a style='padding-left:6px'></a>\n<br>bb", 60, "//bb"),
        ("aa\n<a style='padding-left:6px'></a><br>bb", 60, "aa//bb"),

        // The space is on the second line, and the <br> ends that.
        ("aa\n <br>bb", 60, "aa//bb"),
        ("<b> </b><br>bb", 40, "/bb"),
    ];

    public static TheoryData<string, string, int, string> Pages() => InEachBox(Contents);

    public static TheoryData<string, string, int, string> PagesWithLineFeeds() => InEachBox(KeptLineFeeds);

    private static TheoryData<string, string, int, string> InEachBox((string Content, int Height, string Lines)[] contents)
    {
        var pages = new TheoryData<string, string, int, string>();

        foreach (string box in Boxes.Keys)
        {
            foreach (var (content, height, lines) in contents)
                pages.Add(box, content, height, lines);
        }

        return pages;
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void The_Box_Has_The_Lines_It_Has_In_Browsers(string box, string content, int height, string lines) =>
        AssertLines(height, lines, page => Add(page, box, content));

    /// <summary>
    /// <c>aa</c>, a line feed and <c>&lt;br&gt;bb</c> are three lines. They were two in a block, where the line after the line feed
    /// is not laid out if there is nothing on it.
    /// </summary>
    [Theory]
    [MemberData(nameof(PagesWithLineFeeds))]
    public void It_Has_Them_Where_White_Space_Keeps_Line_Feeds(string box, string content, int height, string lines)
    {
        foreach (string whiteSpace in new[] { "pre", "pre-wrap" })
            AssertLines(height, lines, page => Add(page, box, content), whiteSpace);
    }

    /// <summary>
    /// In an inline-block that holds a block as well, each run of inline content is in an anonymous block, and a hidden box ends
    /// the run. What is before the anonymous block tells then, for a <c>&lt;br&gt;</c> at the start of it.
    /// </summary>
    [Theory]
    [InlineData("<b>aa<br></b><br>bb", 80, "aa//bb/zz")]
    [InlineData("aa<b><br></b><br>bb", 80, "aa//bb/zz")]
    [InlineData("aa" + Hidden + "<b><br></b>bb", 60, "aa/bb/zz")]
    [InlineData("aa" + Hidden + "<b><br></b><br>bb", 80, "aa//bb/zz")]
    [InlineData("aa<br>" + Hidden + "<b><br></b>bb", 80, "aa//bb/zz")]
    public void It_Has_Them_Beside_A_Block_In_An_Inline_Block(string content, int height, string lines) =>
        AssertLines(height, lines, page => Add(page, "inline-block", content + "<div>zz</div>"));

    /// <summary>
    /// A line feed at the end of such an anonymous block begins no line in it. So the <c>&lt;br&gt;</c> at the start of the next one
    /// makes that line.
    /// </summary>
    [Theory]
    [InlineData("aa\n<br>bb", 80, "aa//bb/zz")]
    [InlineData("<b>aa\n<br></b><br>bb", 100, "aa///bb/zz")]
    [InlineData("aa\n" + Hidden + "<b><br></b>bb", 80, "aa//bb/zz")]
    public void It_Has_Them_There_With_Line_Feeds_Too(string content, int height, string lines) =>
        AssertLines(height, lines, page => Add(page, "inline-block", content + "<div>zz</div>"), "pre-wrap");

    /// <summary>
    /// The text before an element with lines of its own is on none of them: a <c>&lt;br&gt;</c> at the start of it makes an empty
    /// line. In a positioned one it did not.
    /// </summary>
    [Theory]
    [InlineData("position:absolute")]
    [InlineData("float:left")]
    [InlineData("display:inline-block")]
    public void At_The_Start_Of_An_Element_With_Its_Own_Lines_It_Makes_An_Empty_One(string style)
    {
        foreach (string box in Boxes.Keys)
            AssertLines(40, "/bb", page => MarkupBoxes.Find(Add(page, box, $"aa<i style='{style}'><br>bb</i>"), "i"));
    }

    /// <summary>
    /// In a flex item, Broiler.HTML breaks an element in another one, and makes a block of it there. The flow begins a line after
    /// each of its parts, and the <c>&lt;br&gt;</c> after a part still ends the line of that.
    /// </summary>
    [Fact]
    public void A_Br_After_A_Part_That_Is_A_Block_Ends_The_Line_Of_The_Part() =>
        AssertLines(60, "aa/bb/cc", page =>
        {
            var item = Add(page, "flex item", "<i><b>aa<br>bb</b></i><br>cc");
            var element = MarkupBoxes.Find(item, "b");
            Break(element);
            element.Display = CssConstants.Block;
            element.IsBlockifiedInlineSplit = true;
            return item;
        });

    /// <summary>
    /// An image is on the line, too, unless it is a block. Broiler.HTML makes it inline then all the same, alone in an anonymous
    /// block, and the <c>&lt;br&gt;</c> after an image that is 8px tall only ended its line.
    /// </summary>
    [Theory]
    [InlineData(false, 40, 20)]
    [InlineData(true, 48, 28)]
    public void After_An_Image_That_Is_A_Block_It_Makes_An_Empty_Line(bool isBlockLevel, int height, int top)
    {
        var page = new LayoutTestPage("200px");
        LayoutTestPage.Style(page.Block, "line-height:20px");
        var tag = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "8x8" });
        _ = new CssBoxImage(CssBoxHelper.CreateBlock(page.Block, BaseUrl), tag, BaseUrl) { Display = CssConstants.Inline, IsBlockLevel = isBlockLevel };
        LayoutTestPage.Tagged(page.Block, "br", "line-height:20px");
        MarkupBoxes.Add(CssBoxHelper.CreateBlock(page.Block, BaseUrl), "<b>bb</b>");

        page.Layout();

        Assert.Equal(height, page.Block.Size.Height, 1);
        Assert.Equal(top, page.Block.Boxes[2].Location.Y, 1);
    }

    /// <summary>
    /// A <c>::before</c> with <c>display: block</c> has no tag, as an anonymous block has none, but it is a block of its own. The
    /// <c>&lt;br&gt;</c> after it only ended the line in it.
    /// </summary>
    [Fact]
    public void After_Generated_Content_That_Is_A_Block_It_Makes_An_Empty_Line() =>
        AssertLines(60, "aa//bb", page =>
        {
            var block = MarkupBoxes.Add(page, "<div><br>bb</div>");
            var before = CssBoxHelper.CreateBlock(block, BaseUrl, before: block.Boxes[0]);
            before.Content = "'aa'";
            LayoutTestPage.Words(before, "aa");
            return block;
        });

    /// <summary>
    /// The text beside an inline-block is level with its last line, and that beside an inline flex container with its first one,
    /// also where that is an empty line.
    /// </summary>
    /// <remarks>
    /// An inline-block with nothing on its lines is one, too: it was 0px tall, and is as tall as they are. The last line is
    /// the last one in the content, and not the lowest, which one block after the other can have where the first one is too
    /// low for its lines. An offset moves it, and nothing beside the box (CSS 2.1 §9.4.3). A flex or grid container at the end
    /// counts with the first line of its first item.
    /// </remarks>
    [Theory]
    [InlineData("inline-block", "aa<br>", 20, 0)]
    [InlineData("inline-block", "aa<br><br>", 40, 20)]
    [InlineData("inline-block", "<b>aa<br><br></b><br>", 60, 40)]
    [InlineData("inline-block", "<br>", 20, 0)]
    [InlineData("inline-block", "<br><br>", 40, 20)]
    [InlineData("inline-block", "<div>aa</div><div><br></div>", 40, 20)]
    [InlineData("inline-block", "aa<br><br><b style='padding-left:6px'></b>", 60, 40)]
    [InlineData("inline-block", "<div style='height:20px'>aa<br><br><br><br></div><div>bb</div>", 40, 20)]
    [InlineData("inline-block", "<div>aa</div><div style='position:relative;top:9px'>bb<br><br></div>", 60, 40)]
    [InlineData("inline-block", "<div>aa</div><div style='position:relative;top:-90px'>bb</div>", 40, 20)]
    [InlineData("inline-block", "<b style='vertical-align:20px'>aa</b><br><br>", 60, 40)]
    [InlineData("inline-block", "<b style='line-height:10px'>aa<br><br></b>", 40, 20)]
    [InlineData("inline-block", "<b style='font-size:26px;line-height:32px'>aa<br><br></b>", 64, 41)]
    [InlineData("inline-block", "<div>aa</div><div><br style='line-height:10px'/></div>", 40, 20)]
    [InlineData("inline-block", "<section style='display:flex'><article style='display:block;padding-top:20px'>aa</article></section>", 40, 20)]
    [InlineData("inline-block", "<section style='display:flex'><article style='display:block'>aa<br><br></article></section>", 40, 0)]
    [InlineData("inline-block", "<section style='display:flex;align-items:flex-end'><article style='display:block'>aa</article><article style='display:block'>bb<br>cc</article></section>", 40, 20)]
    [InlineData("inline-block", "<section style='display:grid'><article style='display:block'>aa<br>bb</article></section><div>cc<br><br></div>", 80, 60)]
    [InlineData("inline-flex", "aa<br><br>", 40, 0)]
    [InlineData("inline-flex", "<br>aa", 40, 0)]
    [InlineData("inline-flex", "<br><br>", 40, 0)]
    [InlineData("inline-flex", "<div><br></div><div style='margin-top:-10px'>aa</div>", 30, 0)]
    public void Text_Beside_The_Box_Is_Level_With_An_Empty_Line_Too(string display, string content, int height, int top)
    {
        var page = new LayoutTestPage("800px", scalesFont: true);
        LayoutTestPage.Style(page.Block, "line-height:20px");
        var line = CssBoxHelper.CreateBlock(page.Block, BaseUrl);
        MarkupBoxes.Add(line, "<b>x</b>");
        var box = Add(line, "inline-block", content);
        box.Width = CssConstants.Auto;

        if (display == "inline-flex")
        {
            var container = CssBoxHelper.CreateBox(line, BaseUrl, new HtmlTag("section", false, null));
            (container.Display, box.Display) = (display, CssConstants.Block);
            box.ParentBox = container;
        }

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();

            Assert.Equal((height, top, height), (box.Size.Height, Math.Round(MarkupBoxes.WordsIn(line).First().Top - 2 - box.Location.Y, 3), line.Size.Height));
        }
    }

    /// <summary>
    /// With nothing beside the <c>&lt;br&gt;</c> in an element, Broiler.HTML makes a block of the element. The line is still one
    /// of the block around it, and no less tall than the others there.
    /// </summary>
    [Fact]
    public void A_Br_Alone_In_An_Element_Makes_A_Line_Of_The_Block() =>
        AssertLines(20, "", page =>
        {
            var block = Add(page, "block", "<b style='line-height:10px'><br></b>");
            var element = new CssBox(block, new HtmlTag("b", false, null), BaseUrl) { Display = CssConstants.Block, IsBlockifiedInlineSplit = true, LineHeight = "10px" };
            var br = Brs(block).Single();
            br.ParentBox = element;
            block.Boxes.RemoveAll(child => child != element);
            return block;
        });

    /// <summary>
    /// In quirks mode, a block with no text of its own on a line does not count for the height of that, and the element that the
    /// <c>&lt;br&gt;</c> is in does alone (br-line-height-shrink-quirks, and br-line-height-shrink for the other mode).
    /// </summary>
    [Theory]
    [InlineData("block", true, 10)]
    [InlineData("block", false, 20)]
    [InlineData("flex item", true, 10)]
    [InlineData("flex item", false, 20)]
    public void In_Quirks_Mode_An_Empty_Line_Goes_By_The_Element_Alone(string box, bool isQuirksMode, int height)
    {
        try
        {
            AssertLines(height, "", page =>
            {
                DocumentModeContext.CurrentQuirksMode = isQuirksMode;
                return Add(page, box, "<b style='line-height:10px'><br></b>");
            });
        }
        finally
        {
            DocumentModeContext.CurrentQuirksMode = false;
        }
    }

    /// <summary>
    /// The flow has room for the strut below an inline-block with only another one in it, and begins the line after the
    /// <c>&lt;br&gt;</c> 5px too low. That is left over, and the list item ends with the line above it.
    /// </summary>
    [Fact]
    public void The_Line_That_Is_Left_Over_After_A_Br_Is_None() =>
        AssertLines(20, "aa", page =>
        {
            var item = Add(page, "block in a flex item", "<s style='display:inline-block'><s style='display:inline-block;vertical-align:top'>aa</s></s><br>");
            (item.Display, item.Kind) = (CssConstants.ListItem, BoxKind.ListItem);
            return item;
        });

    /// <summary>
    /// Broiler.HTML asks this of a line it has put in an anonymous block, before layout: whether a <c>&lt;br&gt;</c> after it ends
    /// that line.
    /// </summary>
    [Theory]
    [InlineData("<b>aa</b>", true)]
    [InlineData("<b>aa</b> <i></i> ", true)]
    [InlineData("<b>" + InlineBlock + " </b>", true)]
    [InlineData("<b>aa<br></b>", false)]
    [InlineData("<b>aa<br></b> <i></i> ", false)]
    [InlineData("<b></b>", false)]
    public void Broiler_Html_Can_Ask_Whether_A_Br_Ends_A_Line(string content, bool endsLine)
    {
        var line = CssBoxHelper.CreateBlock(new LayoutTestPage("200px").Block, BaseUrl);
        MarkupBoxes.Add(line, content);

        Assert.Equal(endsLine, CssLayoutEngine.BrEndsLineOf(line));
    }

    /// <summary>
    /// Puts one of the <see cref="Boxes"/> on a page, with content in it as Broiler.HTML hands it over, and returns the one to
    /// measure.
    /// </summary>
    private static CssBox Add(CssBox page, string box, string content)
    {
        var added = MarkupBoxes.Find(MarkupBoxes.Add(page, string.Format(Boxes[box], content)), "div");
        var lines = added.Boxes.Where(child => child.HtmlTag == null && child.IsBlock).ToArray();

        if (box is "block" or "float")
        {
            foreach (var line in lines.Length == 0 ? [added] : lines)
                Break(line);
        }
        else if (lines.Length > 0)
        {
            var children = added.Boxes.SelectMany(child => lines.Contains(child) ? child.Boxes : [child]).ToArray();
            added.Boxes.Clear();

            foreach (var child in children)
                child.ParentBox = added;
        }

        return added;
    }

    /// <summary>
    /// Breaks the inline elements in <paramref name="block"/> that a <c>&lt;br&gt;</c> is in. Each line gets an anonymous block, with
    /// a copy of the elements around it, and the <c>&lt;br&gt;</c>s are between those.
    /// </summary>
    private static void Break(CssBox block)
    {
        if (!block.Boxes.Exists(IsBroken))
            return;

        var around = new List<HtmlTag>();
        CssBox? line = null;
        var children = block.Boxes.ToArray();
        block.Boxes.Clear();
        Array.ForEach(children, Place);

        void Place(CssBox box)
        {
            if (box.IsBrElement)
            {
                EndOfLine();
                line = null;
                box.ParentBox = block;
            }
            else if (IsBroken(box))
            {
                around.Add(box.HtmlTag!);
                Array.ForEach(box.Boxes.ToArray(), Place);
                around.RemoveAt(around.Count - 1);
            }
            else
                box.ParentBox = EndOfLine();
        }

        static bool IsBroken(CssBox box) => box.IsBrElement
            || (box is { Display: CssConstants.Inline, Float: CssConstants.None } && !CssBoxHelper.IsOutOfFlowPositioned(box) && box.Boxes.Exists(IsBroken));

        CssBox EndOfLine()
        {
            var end = line ??= CssBoxHelper.CreateBlock(block, BaseUrl);

            foreach (var element in around)
            {
                end = end.Boxes.LastOrDefault(box => box.HtmlTag == element) ?? CssBoxHelper.CreateBox(end, BaseUrl, element);
                end.Display = CssConstants.Inline;
            }

            return end;
        }
    }

    /// <summary>
    /// Lays out the box that <paramref name="add"/> puts on a page, with all <c>&lt;br&gt;</c>s marked and with none, twice each. It
    /// is <paramref name="height"/> tall each time, with its words on the <paramref name="lines"/>.
    /// </summary>
    private static void AssertLines(int height, string lines, Func<CssBox, CssBox> add, string whiteSpace = "normal")
    {
        foreach (string mark in new[] { CssConstants.Auto, ".95em" })
        {
            var page = new LayoutTestPage("800px");
            LayoutTestPage.Style(page.Block, $"line-height:20px;white-space:{whiteSpace}");
            var box = add(page.Block);

            foreach (var br in Brs(box))
                br.Height = mark;

            for (int layout = 0; layout < 2; layout++)
            {
                page.Layout();

                Assert.Equal(height, box.Size.Height, 1);
                Assert.Equal(lines, Lines(box));
            }
        }
    }

    private static IEnumerable<CssBox> Brs(CssBox box) => box.Boxes.SelectMany(Brs).Concat(box.Boxes.Where(child => child.IsBrElement));

    /// <summary>The words in <paramref name="box"/>, with a slash between two lines.</summary>
    private static string Lines(CssBox box)
    {
        string[] lines = new string[(int)Math.Round(box.Size.Height / 20)];

        foreach (var word in MarkupBoxes.WordsIn(box).Where(word => word is { IsSpaces: false, Text: not "x" }))
            lines[(int)((word.Top - box.ClientTop) / 20)] += word.Text;

        return string.Join('/', lines);
    }
}
