using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A collapsible space takes no room after another one, whatever inline boxes the two are in, nor at
/// the end of a line: not on the line, and not in the width of a box around it.
/// </summary>
/// <remarks>
/// <para>
/// CSS Text 3 §4.1.1: a collapsible space that follows another one collapses, also outside the inline
/// box of the first. The flow kept both where an element's edge was between them: "b" stood 24px in
/// after "a &lt;b&gt; b&lt;/b&gt;", "&lt;a&gt;a &lt;/a&gt; b" and "a &lt;i&gt;&lt;/i&gt; b", where
/// browsers put it 16px in.
/// </para>
/// <para>
/// §4.1.3: the space at the end of a line is removed. A box that does not wrap was measured with the
/// space after its last word, and went to the next line where only that did not fit: "foo &lt;span
/// style="white-space:nowrap"&gt;bar &lt;/span&gt;" took two lines of a 59px block, and of an
/// inline-block as wide as its text, where browsers keep it on one.
/// </para>
/// <para>
/// Every character is 8px wide here, a space too, and a line is 16px tall. The positions are
/// Chromium 159's in such a font, but where a test says otherwise. Words are written with how far
/// they are from the left of their block, and "/" between two lines: "foo@0 / bar@0".
/// </para>
/// </remarks>
public sealed class CollapsibleSpaceTests
{
    private const string NoWrap = "<span style='white-space:nowrap'>";
    private const string InlineBlock = "<s style='display:inline-block;width:10px;height:10px'></s>";
    private const string Positioned = "<i style='position:absolute;width:6px;height:6px'></i>";
    private const string PositionedBlock = "<div style='position:absolute;width:6px;height:6px'></div>";
    private const string Float = "<i style='float:right;width:6px;height:6px'></i>";

    [Theory]
    [InlineData("left", "a <b> b</b>", "a@0 b@16")]
    [InlineData("left", "<a>a </a> b", "a@0 b@16")]
    [InlineData("left", "a <i></i> b", "a@0 b@16")]
    [InlineData("right", "a <b> b</b>", "a@176 b@192")]
    [InlineData("right", "<a>a </a> b", "a@176 b@192")]
    [InlineData("right", "a <i></i> b", "a@176 b@192")]
    [InlineData("right", "aa <b> bb </b> ", "aa@160 bb@184")]
    [InlineData("center", "a <b> b</b>", "a@88 b@104")]
    [InlineData("center", "<a>a </a> b", "a@88 b@104")]
    [InlineData("center", "a <i></i> b", "a@88 b@104")]
    public void A_Space_After_A_Space_Takes_No_Room(string align, string markup, string expected) =>
        Assert.Equal(expected, Words(Layout($"width:200px;text-align:{align}", markup)));

    /// <summary>
    /// The same where the spaces are further apart, or there are more of them, or their boxes are
    /// apart by padding, which stays, and whichever of the values that collapse spaces they have. An
    /// inline-block between them is content, with a space on either side.
    /// </summary>
    [Theory]
    [InlineData("a <i> </i> b", "a@0 b@16")]
    [InlineData("a<i> </i> b", "a@0 b@16")]
    [InlineData("<i>a </i> <i> b</i>", "a@0 b@16")]
    [InlineData("a <i> <b> b</b></i>", "a@0 b@16")]
    [InlineData("<i><b>a </b> </i> b", "a@0 b@16")]
    [InlineData("a <i></i> <u></u> b", "a@0 b@16")]
    [InlineData("a <wbr> b", "a@0 b@16")]
    [InlineData("a <i style='display:none'>x</i> b", "a@0 b@16")]
    [InlineData("a <i style='position:absolute'>x</i> b", "a@0 x@16 b@16")]
    [InlineData("a <i style='float:right'>x</i> b", "a@0 x@192 b@16")]
    [InlineData("a <i style='padding-left:2px;padding-right:2px'> b </i> c", "a@0 b@18 c@36")]
    [InlineData("a <i style='white-space:nowrap'> b</i>", "a@0 b@16")]
    [InlineData("<i style='white-space:nowrap'>a </i> b", "a@0 b@16")]
    [InlineData("a <i style='white-space:pre-line'> b</i>", "a@0 b@16")]
    [InlineData("<i style='white-space:pre-line'>a </i> b", "a@0 b@16")]
    [InlineData("a " + InlineBlock + " b", "a@0 b@34")]
    public void It_Takes_None_Whatever_Is_Between_The_Two(string markup, string expected) =>
        Assert.Equal(expected, Words(Layout("width:200px", markup)));

    /// <summary>
    /// A box out of the flow is nothing before the space after it, also where it begins an inline box: the space follows the
    /// text before that, and stays. It was dropped, as at the start of a line, and "a" and "b" ran together, though a box
    /// around them was as wide as with the space.
    /// </summary>
    [Theory]
    [InlineData("a<b>" + Float + " b</b>", "a@0 b@16", 30)]
    [InlineData("a<b>" + Float + Float + " b</b>", "a@0 b@16", 36)]
    [InlineData("a<u><b>" + Float + " b</b></u>", "a@0 b@16", 30)]
    [InlineData("a<u>" + Float + "<b> b</b></u>", "a@0 b@16", 30)]
    [InlineData("a<b>" + PositionedBlock + " b</b>", "a@0 b@16", 24)]
    [InlineData("a<b>" + PositionedBlock + Float + " b</b>", "a@0 b@16", 30)]
    [InlineData("a<b><i style='display:none'></i>" + Float + " b</b>", "a@0 b@16", 30)]
    [InlineData("a<b>" + Positioned + " b</b>", "a@0 b@16", 24)] // Right before, too, as are the next four.
    [InlineData("a" + Float + "<b> b</b>", "a@0 b@16", 30)]
    [InlineData("a <b>" + Float + " b</b>", "a@0 b@16", 30)]
    [InlineData("a<b>" + Float + "b</b>", "a@0 b@8", 22)]
    [InlineData("<b>" + Float + " a</b> b", "a@0 b@16", 30)]
    public void It_Stays_After_A_Box_Out_Of_The_Flow(string markup, string expected, float width)
    {
        Assert.Equal(expected, Words(Layout("width:200px", markup)));
        Assert.Equal(width, Layout("display:inline-block", markup).Size.Width);
    }

    /// <summary>
    /// A space that <c>white-space</c> keeps does not collapse with one before it, and one after it
    /// does not collapse with it, nor at the start of a line that it starts.
    /// </summary>
    [Theory]
    [InlineData("pre")]
    [InlineData("pre-wrap")]
    [InlineData("break-spaces")]
    public void A_Kept_Space_Does_Not_Collapse(string whiteSpace)
    {
        string kept = $"<i style='white-space:{whiteSpace}'>";

        Assert.Equal("a@0 b@24", Words(Layout("width:200px", $"a {kept} b</i>")));
        Assert.Equal("a@0 b@24", Words(Layout("width:200px", $"{kept}a </i> b")));
        Assert.Equal("a@0 b@32", Words(Layout("width:200px", $"a {kept} </i> b")));
        Assert.Equal("b@16", Words(Layout("width:200px", $"{kept} </i> b")));

        Assert.Equal(32, Layout("display:inline-block", $"{kept}a </i> b").Size.Width);
        Assert.Equal(40, Layout("display:inline-block", $"a {kept} </i> b").Size.Width);
        Assert.Equal(24, Layout("display:inline-block", $"{kept} </i> b").Size.Width);
    }

    /// <summary>
    /// A positioned box that holds words itself, as an image does, is no part of the line. The line ends
    /// in the space it ended in before, if it did, and not in the box's own.
    /// </summary>
    [Theory]
    [InlineData("a ")]
    [InlineData("a")]
    public void A_Positioned_Box_Leaves_The_Line_As_It_Was(string before)
    {
        var page = new LayoutTestPage("200px");
        LayoutTestPage.Words(page.Block, before);
        LayoutTestPage.Words(page.Block, "x ").Position = CssConstants.Absolute;
        var after = LayoutTestPage.Words(page.Block, " b");
        page.Layout();

        Assert.Equal(16, after.Words[0].Left - page.Block.Location.X);
    }

    /// <summary>
    /// "aaaa " and a link with such a box and another positioned one before "bbbb", in a 50px block: the
    /// second box goes to the next line with the link it is in, as it does without the first.
    /// </summary>
    [Fact]
    public void A_Positioned_Box_Leaves_The_Boxes_That_Opened_As_They_Were()
    {
        var page = new LayoutTestPage("50px");
        LayoutTestPage.Words(page.Block, "aaaa ");
        var link = LayoutTestPage.Styled(page.Block, "display:inline");
        LayoutTestPage.Words(link, "x").Position = CssConstants.Absolute;
        var box = LayoutTestPage.Styled(link, "display:inline;position:absolute;width:6px;height:6px");
        LayoutTestPage.Words(link, "bbbb");
        page.Layout();

        Assert.Equal((0, 16), (box.Location.X - page.Block.Location.X, box.Location.Y - page.Block.Location.Y));
    }

    /// <summary>
    /// Of two spaces with different widths, the first is the one that stays, on the line and in the
    /// width of a box around it, also where that space is 0px wide or less and the other is not.
    /// </summary>
    [Theory]
    [InlineData("<i style='word-spacing:1.25rem'>a </i> b", "a@0 b@36", 44)]
    [InlineData("a <i style='word-spacing:1.25rem'> b</i>", "a@0 b@16", 24)]
    [InlineData("<i style='word-spacing:-0.5rem'>a </i> b", "a@0 b@8", 16)]
    [InlineData("<i style='word-spacing:-0.5rem'>a </i> <u></u> b", "a@0 b@8", 16)]
    [InlineData("<i style='word-spacing:-0.625rem'>a </i> b", "a@0 b@6", 14)]
    [InlineData("a <i style='word-spacing:-0.5rem'> b</i>", "a@0 b@16", 24)]
    public void The_First_Space_Stays(string markup, string expected, double width)
    {
        Assert.Equal(expected, Words(Layout("width:200px", markup)));

        foreach (string style in (string[])["display:inline-block", "float:left"])
        {
            var box = Layout(style, markup);
            Assert.Equal(expected, Words(box));
            Assert.Equal(width, box.Size.Width);
        }
    }

    /// <summary>
    /// With a <c>word-spacing</c> of -8px a space is 0px wide, and with one of -10px, -2px. It is a
    /// space all the same: the one after it collapses, and the end of the line takes it away.
    /// </summary>
    [Theory]
    [InlineData("-0.5rem", "aa <b> bb</b>", "aa@0 bb@16", 32)]
    [InlineData("-0.5rem", "<a>aa </a> bb", "aa@0 bb@16", 32)]
    [InlineData("-0.5rem", "aa <i></i> bb <u></u> ", "aa@0 bb@16", 32)]
    [InlineData("-0.625rem", "aa <b> bb</b>", "aa@0 bb@14", 30)]
    [InlineData("-0.625rem", "<a>aa </a> bb", "aa@0 bb@14", 30)]
    [InlineData("-0.625rem", "aa <i></i> bb <u></u> ", "aa@0 bb@14", 30)]
    public void A_Space_No_Wider_Than_Nothing_Is_A_Space(string wordSpacing, string markup, string expected, double width)
    {
        Assert.Equal(expected, Words(Layout($"width:200px;word-spacing:{wordSpacing}", markup)));

        var box = Layout($"display:inline-block;word-spacing:{wordSpacing}", markup);
        Assert.Equal(expected, Words(box));
        Assert.Equal(width, box.Size.Width);
    }

    /// <summary>
    /// An empty inline box stays between the spaces it was between: after the one that takes room, if
    /// that is before it.
    /// </summary>
    [Theory]
    [InlineData("text-align:left", "a <i></i> b", "16-16")]
    [InlineData("text-align:left", "a<i></i> b", "8-8")]
    [InlineData("text-align:left", "a<i></i> <u></u> b", "8-8")]
    [InlineData("text-align:left", "a <u></u> <i></i> b", "16-16")]
    [InlineData("text-align:left", "a <i style='padding-left:2px;padding-right:2px'></i> b", "16-20")]
    [InlineData("text-align:right", "a <i></i> b", "192-192")]
    [InlineData("text-align:center", "a <i></i> b", "104-104")]
    [InlineData("direction:rtl", "\u05D0 <i></i> \u05D1", "184-184")]
    [InlineData("text-align:justify;text-align-last:justify", "a <i></i> b", "192-192")]
    [InlineData("text-align:right", "a <i></i> ", "200-200")]
    public void An_Empty_Box_Keeps_Its_Place_Between_The_Spaces(string style, string markup, string expected)
    {
        var block = Layout("width:200px;" + style, markup);
        var rectangle = Assert.Single(Descendants(block).Single(box => box.HtmlTag?.Name == "i").Rectangles.Values);

        Assert.Equal(expected, $"{Number(rectangle.Left - block.Location.X)}-{Number(rectangle.Right - block.Location.X)}");
    }

    /// <summary>
    /// "aaaa", a link that starts with an empty box, a space and "bbbb", in a 40px block: the line
    /// breaks at the space in the link, whose empty box stays on the first line, whether the space is
    /// 8px wide or 0px. With one before the link as well, the line breaks there, and the link goes to
    /// the next line whole.
    /// </summary>
    [Theory]
    [InlineData("0", "aaaa<a><i></i> bbbb</a>", 0)]
    [InlineData("-0.5rem", "aaaa<a><i></i> bbbb</a>", 0)]
    [InlineData("0", "aaaa <a><i></i> bbbb</a>", 16)]
    [InlineData("-0.5rem", "aaaa <a><i></i> bbbb</a>", 16)]
    public void An_Empty_Box_Stays_On_Its_Side_Of_A_Break(string wordSpacing, string markup, double expectedTop)
    {
        var block = Layout($"width:40px;word-spacing:{wordSpacing}", markup);
        var rectangle = Assert.Single(Descendants(block).Single(box => box.HtmlTag?.Name == "i").Rectangles.Values);

        Assert.Equal("aaaa@0 / bbbb@0", Words(block));
        Assert.Equal(expectedTop, rectangle.Top - block.Location.Y);
    }

    /// <summary>
    /// A positioned box with no insets is where the flow comes to it (CSS 2.1 §10.3.7), and the spaces
    /// around it take room there as they do without it: after the first of two, and before the one at the
    /// end of a line. At a break it stays after a space, however wide and though it collapses, if that is
    /// on the line, and goes on with an inline box that opened since. Then it is as far in as the inline
    /// boxes it is in begin there: not one that ended before it, nor one that opened past the line's end.
    /// </summary>
    [Theory]
    [InlineData("width:200px", $"aaaa {Positioned} bbbb", 40, 0)]
    [InlineData("width:200px;text-align:right", $"aaaa {Positioned} bbbb", 168, 0)]
    [InlineData("width:200px;text-align:right", $"aaaa <u> </u> {Positioned}", 200, 0)]
    [InlineData("width:40px", $"aaaa <a style='padding-left:3px'> {Positioned}bbbb</a>", 3, 16)]
    [InlineData("width:36px", $"aaaa <a style='padding-left:3px'> {Positioned}bbbb</a>", 0, 16)]
    [InlineData("width:50px", $"aaaa <a style='padding-left:3px'> {Positioned}bbbb</a>", 35, 0)]
    [InlineData("width:50px", $"aaaa <a style='padding-left:3px'> <b>{Positioned}bbbb</b></a>", 3, 16)]
    [InlineData("width:50px;word-spacing:-0.5rem", $"aaaa <a style='padding-left:3px'> {Positioned}bbbb</a>", 35, 0)]
    [InlineData("width:50px", $"aaaa <u></u> {Positioned}bbbb", 32, 0)]
    [InlineData("width:40px", $"aaaa <u style='padding-left:6px'></u>{Positioned}bbbb", 0, 16)]
    [InlineData("width:40px", $"aaaa <u style='padding-left:6px'> </u>{Positioned}bbbb", 0, 16)]
    [InlineData("width:40px", $"aaaa<a style='padding-left:3px'>{Positioned} bbbb</a>", 35, 0)]
    [InlineData("width:40px;word-spacing:-0.5rem", $"aaaa<a style='padding-left:3px'>{Positioned} bbbb</a>", 35, 0)]
    public void A_Positioned_Box_Is_Where_The_Spaces_Leave_It(string style, string markup, double left, double top)
    {
        var block = Layout(style, markup);
        var box = Descendants(block).Single(box => box.Position == CssConstants.Absolute);

        Assert.Equal(left, box.Location.X - block.Location.X);
        Assert.Equal(top, box.Location.Y - block.Location.Y);
    }

    /// <summary>
    /// A box as wide as its content counts each space as the flow does, so what is in it stays on its
    /// lines, and it is no wider than they are: a space that collapses is not in its width, nor one at
    /// the end of a line, before a line break, a block, a float or the end of a box in it. Each of
    /// these came out a space too wide, or too narrow, and what ended the line went to the next one.
    /// </summary>
    [Theory]
    [InlineData("a <b> b</b>", 24, "a@0 b@16")]
    [InlineData("<a>a </a> b", 24, "a@0 b@16")]
    [InlineData("a <i></i> b", 24, "a@0 b@16")]
    [InlineData("a <i> </i> ", 8, "a@0")]
    [InlineData("<b>a</b> ", 8, "a@0")]
    [InlineData("a " + InlineBlock, 26, "a@0")]
    [InlineData("a <i></i> " + InlineBlock, 26, "a@0")]
    [InlineData("<i style='display:inline-block'>a </i> b", 24, "a@0 b@16")]
    [InlineData("a <i style='float:right'>x</i>", 16, "a@0 x@8")]
    [InlineData("<i style='float:right'>x </i>a", 16, "x@8 a@0")]
    [InlineData("aaa <br>b", 24, "aaa@0 / b@0")]
    [InlineData("aaa aaa<br>b ", 56, "aaa@0 aaa@32 / b@0")]
    [InlineData("<i>aaaaa<br>b </i> c", 40, "aaaaa@0 / b@0 c@16")]
    [InlineData("<i style='white-space:pre-line'>a \n</i>", 8, "a@0")]
    [InlineData("<p style='display:block'>aaa <i></i> </p><p style='display:block'>b</p>", 24, "aaa@0 / b@0")]
    [InlineData("<i>aaa <p style='display:block'>b ccc</p></i>", 40, "aaa@0 / b@0 ccc@16")]
    [InlineData("<i style='white-space:pre-line'><b>a</b> <b>b</b></i>", 24, "a@0 b@16")]
    public void A_Box_As_Wide_As_Its_Content_Counts_Spaces_As_The_Flow_Does(string markup, double width, string expected)
    {
        var box = Layout("display:inline-block", markup);

        Assert.Equal(width, box.Size.Width);
        Assert.Equal(expected, Words(box));
        Assert.Equal(expected.Contains('/') ? 32 : 16, box.Size.Height);
    }

    /// <summary>
    /// "bar " ends the content in a box that does not wrap: "foo bar" is 56px wide, and stays on one
    /// line of a 59px block, and of a box as wide as its content.
    /// </summary>
    [Theory]
    [InlineData("width:59px;text-align:left", 59, "foo@0 bar@32")]
    [InlineData("width:59px;text-align:right", 59, "foo@3 bar@35")]
    [InlineData("width:59px;text-align:center", 59, "foo@1.5 bar@33.5")]
    [InlineData("width:55px", 55, "foo@0 / bar@0")]
    [InlineData("display:inline-block", 56, "foo@0 bar@32")]
    public void A_Box_That_Does_Not_Wrap_Fits_Without_The_Space_At_Its_End(string style, double width, string expected)
    {
        var block = Layout(style, $"foo {NoWrap}bar </span>");

        Assert.Equal(expected, Words(block));
        Assert.Equal(width, block.Size.Width);
        Assert.Equal(expected.Contains('/') ? 32 : 16, block.Size.Height);
    }

    /// <summary>
    /// What closes with "bar" has to fit after it, where the space did: the padding, border and margin
    /// of the box and of the ones around it, and an empty box that does not wrap with it. With
    /// nothing but white space, empty boxes and boxes out of the flow after it, it still ends the
    /// line. "foo" and "bar" are on one line of a block <paramref name="needed"/> wide, and on two of
    /// one a pixel narrower.
    /// </summary>
    [Theory]
    [InlineData($"foo {NoWrap}bar </span>", 56)]
    [InlineData("foo <span style='white-space:nowrap;padding-right:4px'>bar </span>", 60)]
    [InlineData("foo <span style='white-space:nowrap;margin-right:-4px'>bar </span>", 52)]
    [InlineData("foo <span style='white-space:nowrap;border-right-style:solid;border-right-width:2px'>bar </span>", 58)]
    [InlineData($"foo <i style='padding-right:4px'>{NoWrap}bar </span> </i>", 60)]
    [InlineData($"foo <i style='padding-right:4px'>{NoWrap}bar </span></i><br>x", 60)]
    [InlineData($"foo {NoWrap}bar <i style='padding-right:4px'></i></span>", 60)]
    [InlineData($"foo {NoWrap}<b>bar </b> </span>", 56)]
    [InlineData($"foo {NoWrap}bar </span><i style='padding-right:4px'></i>", 56)]
    [InlineData($"foo {NoWrap}bar </span> <i> </i>", 56)]
    [InlineData($"foo {NoWrap}bar </span><wbr>", 56)]
    [InlineData($"foo {NoWrap}bar </span><i style='display:none'>x</i>", 56)]
    [InlineData($"foo {NoWrap}bar </span><i style='position:absolute'></i>", 56)]
    [InlineData($"foo {NoWrap}bar </span><i style='float:left'></i>", 56)]
    [InlineData($"foo {NoWrap}bar </span><br>", 56)]
    [InlineData($"foo {NoWrap}bar </span><i><br></i>", 56)]
    [InlineData($"foo {NoWrap}bar </span><div>x</div>", 56)]
    [InlineData($"<b>foo {NoWrap}bar </span><i style='display:block'>x</i></b>", 56)]
    [InlineData($"<b>foo {NoWrap}bar </span><i style='display:table'>x</i></b>", 56)]
    [InlineData($"<b>foo {NoWrap}bar </span><i style='display:list-item'>x</i></b>", 56)]
    public void What_Closes_With_The_Box_Has_To_Fit(string markup, int needed)
    {
        Assert.StartsWith("foo@0 bar@32", Words(Layout($"display:inline-block;width:{needed}px", markup)));
        Assert.StartsWith("foo@0 / bar@0", Words(Layout($"display:inline-block;width:{needed - 1}px", markup)));
    }

    /// <summary>
    /// Where more follows on the line, the space is on it, as before, and "bar " goes to the next line
    /// of a 59px block. Browsers count it there too.
    /// </summary>
    [Theory]
    [InlineData($"foo {NoWrap}bar </span>baz")]
    [InlineData($"foo {NoWrap}bar </span> baz")]
    [InlineData($"foo {NoWrap}bar <b>baz </b></span>")]
    [InlineData($"foo {NoWrap}bar </span><wbr>baz")]
    public void The_Space_Counts_Where_The_Line_Goes_On(string markup) =>
        Assert.Equal("foo@0 / bar@0 baz@32", Words(Layout("width:59px", markup)));

    /// <summary>
    /// "foo bar " is 64px wide, and that is what it takes for "bar" to be on the first line where more
    /// follows on it after a space.
    /// </summary>
    [Theory]
    [InlineData($"foo {NoWrap}bar </span> baz")]
    [InlineData($"foo {NoWrap}bar </span> <b>baz</b>")]
    [InlineData($"foo {NoWrap}bar </span> {InlineBlock}")]
    public void The_Space_Has_To_Fit_Where_The_Line_Goes_On(string markup)
    {
        Assert.StartsWith("foo@0 bar@32", Words(Layout("width:64px", markup)));
        Assert.StartsWith("foo@0 / bar@0", Words(Layout("width:63px", markup)));
    }

    /// <summary>
    /// A box that does not wrap and starts with a space: after a <c>&lt;wbr&gt;</c> or an inline-block the
    /// line may break before it, so the space has to fit too. "bar" is on the first line of a block
    /// <paramref name="needed"/> wide, and on the second of one a pixel narrower. It stayed on the first
    /// until the space alone did not fit, and ran past the block's edge. After another space the one it
    /// starts with takes no room.
    /// </summary>
    [Theory]
    [InlineData($"foo<wbr>{NoWrap} bar</span>", 56, "foo@0 bar@32")]
    [InlineData($"foo<wbr>{NoWrap} bar </span>", 56, "foo@0 bar@32")]
    [InlineData($"foo<wbr><i></i>{NoWrap} bar</span>", 56, "foo@0 bar@32")]
    [InlineData("foo<wbr><span style='white-space:nowrap;padding-right:4px'> bar </span>", 60, "foo@0 bar@32")]
    [InlineData($"foo <b>{InlineBlock}</b>{NoWrap} bar</span>", 74, "foo@0 bar@50")]
    [InlineData($"<i style='display:inline-block'>foo</i>{NoWrap} bar </span>", 56, "foo@0 bar@32")]
    [InlineData($"foo {NoWrap} bar </span>", 56, "foo@0 bar@32")]
    public void The_Space_A_Box_Starts_With_Has_To_Fit(string markup, int needed, string expected)
    {
        Assert.Equal(expected, Words(Layout($"width:{needed}px", markup)));
        Assert.Equal("foo@0 / bar@0", Words(Layout($"width:{needed - 1}px", markup)));
    }

    /// <summary>
    /// Control, which passes before and after: after text a line may not break at a space in a box that
    /// does not wrap, and "bar" stays beside "foo", past the edge of a 50px block, as in browsers.
    /// </summary>
    [Fact]
    public void Control_A_Space_In_The_Box_After_Text_Is_No_Break() =>
        Assert.Equal("foo@0 bar@32", Words(Layout("width:50px", $"foo{NoWrap} bar</span>")));

    /// <summary>
    /// Control, which passes before and after: a box that does not wrap, after text, and starts and
    /// ends with a space is measured with one of the two, and goes to the next line where it would run
    /// past the block's edge. (Browsers do not break the line at that space, and take "b c" along.)
    /// </summary>
    [Fact]
    public void Control_A_Box_That_Starts_With_A_Space_Does_Not_Run_Past_The_Edge() =>
        Assert.Equal("aaa@0 b@32 c@48 / dddd@0", Words(Layout("width:93px", $"aaa {NoWrap}b c</span>{NoWrap} dddd </span>")));

    /// <summary>
    /// Beside a float, "bar " has to fit in the room the float leaves, as it does without the space: a
    /// 41px float leaves 59px of a 100px block, and a 45px one 55px. The box was held against the
    /// block's edge alone, and "bar" ran on over the float.
    /// </summary>
    [Theory]
    [InlineData(41, "foo@0 bar@32")]
    [InlineData(45, "foo@0 / bar@0")]
    public void A_Box_That_Does_Not_Wrap_Fits_Beside_A_Float(int floatWidth, string expected) =>
        Assert.Equal(expected, Words(Layout("width:100px",
            $"<i style='float:right;width:{floatWidth}px;height:32px'></i>foo {NoWrap}bar </span>")));

    /// <summary>
    /// An 8px float goes beside "foo bar " where it fits beside "foo bar", 56px wide: on the first line
    /// of a 64px block, and below it in a 63px one, whether text follows the float or not.
    /// </summary>
    [Theory]
    [InlineData("foo bar <i style='float:right;width:8px;height:8px'></i>", 56, 55)]
    [InlineData("foo bar <i style='float:right;width:8px;height:8px'></i> baz", 56, 55)]
    [InlineData("foo <b>bar </b> <i style='float:right;width:8px;height:8px'></i> baz", 56, 55)]
    [InlineData("foo bar <i style='float:left;width:8px;height:8px'></i>", 0, 0)]
    public void A_Float_Fits_Beside_A_Line_Without_The_Space_At_Its_End(string markup, double beside, double below)
    {
        Assert.Equal((beside, 0), FloatPlace(64));
        Assert.Equal((below, 16), FloatPlace(63));

        (double Left, double Top) FloatPlace(int width)
        {
            var block = Layout($"width:{width}px", markup);
            var floated = Descendants(block).Single(box => box.Float != CssConstants.None);
            return (floated.Location.X - block.Location.X, floated.Location.Y - block.Location.Y);
        }
    }

    /// <summary>
    /// Lays <paramref name="markup"/> out in a block with the declarations of
    /// <paramref name="style"/>, and returns the block.
    /// </summary>
    private static CssBox Layout(string style, string markup)
    {
        var page = new LayoutTestPage("1000px");
        var block = MarkupBoxes.Add(page.Block, $"<div style=\"{style}\">{markup}</div>");
        page.Layout();
        return block;
    }

    /// <summary>
    /// Where the words in <paramref name="block"/> are, but for those that are only a kept space, in
    /// the order of its text.
    /// </summary>
    private static string Words(CssBox block)
    {
        var result = new List<string>();
        double lineTop = block.Location.Y;

        foreach (var word in Descendants(block).SelectMany(box => box.Words).Where(word => !word.IsSpaces))
        {
            if (word.Top > lineTop)
                result.Add("/");

            lineTop = word.Top;
            result.Add($"{word.Text}@{Number(word.Left - block.Location.X)}");
        }

        return string.Join(' ', result);
    }

    private static string Number(double value) => Math.Round(value, 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>The boxes in <paramref name="box"/> that are displayed, in the order of its content.</summary>
    private static IEnumerable<CssBox> Descendants(CssBox box) =>
        box.Boxes.Where(child => child.Display != CssConstants.None)
            .SelectMany(child => Descendants(child).Prepend(child));
}
