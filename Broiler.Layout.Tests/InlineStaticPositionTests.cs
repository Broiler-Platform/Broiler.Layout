using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS2.1 §10.3.7: an absolutely positioned box with neither <c>left</c> nor <c>right</c> goes where it
/// would be in the flow: among text to its place on its line, in either direction of the text, and
/// otherwise to the start of the block it is in.
/// </summary>
/// <remarks>
/// <para>
/// The box was put where the flow had come to it, from left to right and before the line was aligned, a
/// right-to-left one was mirrored and the white space at its end was removed. After "abc " in right-to-left
/// text it was 32px in, where browsers have it 156px in. With <c>justify-self</c>, in a
/// <c>&lt;span&gt;</c>, it was aligned to the sides of the span, which layout gives none, and stood at the
/// edge of the page; and moving what the span is in moved those, further with each layout.
/// </para>
/// <para>
/// The box is 20px wide and 10px tall, and the block 200px wide, 50px in on the page. The numbers are how
/// far the box is from the left and from the top of the block, for left-to-right and for right-to-left text,
/// measured in Chromium 159 with a font like the one here: 8px a character, in lines of 16px. In the
/// contents <c>(</c> and <c>)</c> are the tags of a span, <c>*</c> is the box, and <c>#</c> is an
/// inline-block of 30×10px. Every page is laid out twice, and comes out the same.
/// </para>
/// </remarks>
public sealed class InlineStaticPositionTests
{
    /// <summary>
    /// White space before the box counts only with something after it on the line; the third and the sixth
    /// row are the ones this was found with.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("*", 0, 180)]
    [InlineData("* abc", 0, 180)]
    [InlineData("abc *", 24, 156)]
    [InlineData("abc*", 24, 156)]
    [InlineData("abc *de", 32, 148)]
    [InlineData("abc (de *)", 48, 132)]
    [InlineData("(abc* de) fg", 24, 156)]
    [InlineData("abc ()*", 24, 156)]
    public void A_Box_Is_At_Its_Place_On_The_Line(string content, int leftToRight, int rightToLeft) =>
        AssertAcross(content, "", "", leftToRight, rightToLeft);

    /// <summary>
    /// <c>justify-self</c> aligns the box about that place, which has no width: to the other side of it
    /// with <c>end</c>. In a block it was aligned to the sides of the block.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("start", "abc (de *)", 48, 132)]
    [InlineData("center", "abc (de *)", 38, 142)]
    [InlineData("end", "abc (de *)", 28, 152)]
    [InlineData("normal", "abc *de", 32, 148)]
    [InlineData("center", "abc *de", 22, 158)]
    [InlineData("flex-end", "abc *de", 12, 168)]
    [InlineData("center", "* abc", -10, 190)]
    [InlineData("end", "()*", -20, 200)]
    public void Justify_Self_Aligns_It_About_The_Place(string justifySelf, string content, int leftToRight, int rightToLeft) =>
        AssertAcross(content, "", "justify-self:" + justifySelf, leftToRight, rightToLeft);

    /// <summary>
    /// <c>self-start</c> is the start of the box's own text and <c>start</c> that of the line, and
    /// <c>left</c> is on the left.
    /// </summary>
    /// <remarks>
    /// These follow CSS Box Alignment 3 §4 where Chromium 159 does not: in a right-to-left line it takes
    /// <c>left</c> for <c>start</c>, and has <c>self-start</c> and <c>self-end</c> the wrong way round.
    /// </remarks>
    [Theory(Timeout = 600000)]
    [InlineData("self-start", "ltr", 48, 152)]
    [InlineData("self-start", "rtl", 28, 132)]
    [InlineData("self-end", "ltr", 28, 132)]
    [InlineData("self-end", "rtl", 48, 152)]
    [InlineData("start", "ltr", 48, 132)]
    [InlineData("start", "rtl", 48, 132)]
    [InlineData("left", "ltr", 48, 152)]
    [InlineData("right", "ltr", 28, 132)]
    public void Start_And_End_Are_Those_Of_The_Line(string justifySelf, string boxDirection, int leftToRight, int rightToLeft) =>
        AssertAcross("abc (de *)", "", $"justify-self:{justifySelf};direction:{boxDirection}", leftToRight, rightToLeft);

    /// <summary>
    /// The start of a box of vertical text is its first line, on the right with <c>vertical-rl</c> and
    /// <c>sideways-rl</c> and on the left with <c>vertical-lr</c> and <c>sideways-lr</c>, in either direction
    /// of that text. In right-to-left lines see the remarks above.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("self-start", "vertical-rl", "ltr", 28, 132)]
    [InlineData("self-end", "vertical-rl", "ltr", 48, 152)]
    [InlineData("self-start", "vertical-lr", "rtl", 48, 152)]
    [InlineData("self-end", "vertical-lr", "rtl", 28, 132)]
    [InlineData("self-start", "sideways-rl", "ltr", 28, 132)]
    [InlineData("self-start", "sideways-lr", "rtl", 48, 152)]
    public void A_Box_Of_Vertical_Text_Starts_At_Its_First_Line(
        string justifySelf, string writingMode, string boxDirection, int leftToRight, int rightToLeft) =>
        AssertAcross("abc (de *)", "", $"justify-self:{justifySelf};writing-mode:{writingMode};direction:{boxDirection}", leftToRight, rightToLeft);

    /// <summary>The margins are outside the box: 3px above, 7px right, 4px below and 5px left of it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("start", "abc *", 29, 149)]
    [InlineData("center", "abc (de *)", 37, 141)]
    [InlineData("end", "abc (de *)", 21, 157)]
    public void Margins_Count(string justifySelf, string content, int leftToRight, int rightToLeft)
    {
        string box = "margin-top:3px;margin-right:7px;margin-bottom:4px;margin-left:5px;justify-self:" + justifySelf;

        Assert.Equal((leftToRight, 3), Place("ltr", content, "", box));
        Assert.Equal((rightToLeft, 3), Place("rtl", content, "", box));
    }

    /// <summary>
    /// What aligns the line moves the place with it. A full line here is 8px shorter than the block, and
    /// justification takes its last word, and the box before that, to the end of the block.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("left", "*", 0, -20)]
    [InlineData("left", "abc *", 24, -20)]
    [InlineData("left", "aaaa bbbb *cccc dddd eeee ffff", 80, 92)]
    [InlineData("center", "*", 100, 80)]
    [InlineData("center", "abc *", 112, 68)]
    [InlineData("center", "aaaa bbbb *cccc dddd eeee ffff", 84, 96)]
    [InlineData("center", "aaaa bbbb cccc dddd eeee *ffff", 196, -16)]
    [InlineData("right", "*", 200, 180)]
    [InlineData("right", "abc *", 200, 156)]
    [InlineData("right", "aaaa bbbb* cccc dddd eeee ffff", 80, 108)]
    [InlineData("justify", "*", 0, 180)]
    [InlineData("justify", "abc *", 24, 156)]
    [InlineData("justify", "aaaa bbbb cccc dddd *eeee ffff", 168, 12)]
    [InlineData("justify", "aaaa bbbb cccc dddd eeee *ffff", 200, -20)]
    public void The_Place_Moves_With_The_Line(string textAlign, string content, int leftToRight, int rightToLeft) =>
        AssertAcross(content, "text-align:" + textAlign, "", leftToRight, rightToLeft);

    /// <summary>A box alone on its line is after the indent.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 30, 150)]
    [InlineData(";text-align:center", 115, 65)]
    public void The_Indent_Comes_First(string textAlign, int leftToRight, int rightToLeft) =>
        AssertAcross("()*", "text-indent:30px" + textAlign, "", leftToRight, rightToLeft);

    /// <summary>
    /// 23 characters and a space, and "ffff", which does not fit on the line with them. The box stays on the
    /// line it follows, before the space, unless the next word takes along what it opened with.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("aaaa bbbb cccc dddd eee *ffff", 184, -4, 0)]
    [InlineData("aaaa bbbb cccc dddd eee* ffff", 184, -4, 0)]
    [InlineData("aaaa bbbb cccc dddd eee(* ffff)", 184, -4, 0)]
    [InlineData("aaaa bbbb cccc dddd eee( *ffff)", 184, -4, 0)]
    [InlineData("aaaa bbbb cccc dddd eee *(ffff)", 184, -4, 0)]
    [InlineData("aaaa bbbb cccc dddd eee (*ffff)", 0, 180, 16)]
    [InlineData("aaaa bbbb cccc dddd eee ( *ffff)", 184, -4, 0)]
    [InlineData("aaaa bbbb cccc dddd eee ( *)ffff", 184, -4, 0)]
    [InlineData("aaaa bbbb cccc dddd (eee ) *ffff", 184, -4, 0)]
    [InlineData("aaaa bbbb cccc dddd eee (* ffff)", 0, 180, 16)]
    [InlineData("aaaa bbbb cccc dddd eee ((*)ffff)", 0, 180, 16)]
    [InlineData("aaaa bbbb cccc dddd eee ()*ffff", 0, 180, 16)]
    [InlineData("aaaa bbbb cccc dddd eee () *ffff", 184, -4, 0)]
    [InlineData("aaaa bbbb cccc dddd (eee-*ffff)", 192, -12, 0)]
    [InlineData("aaaa bbbb cccc dddd eee ( (*ffff))", 0, 180, 16)]
    [InlineData("aaaa bbbb cccc dddd eee ( ()*ffff)", 0, 180, 16)]
    [InlineData("aaaa bbbb cccc dddd eee (ff* ffff)", 16, 164, 16)]
    [InlineData("aaaa bbbb cccc dddd eee *#", 184, -4, 0)]
    [InlineData("aaaa bbbb cccc dddd eee (*#)", 0, 180, 16)]
    [InlineData("aaaa bbbb cccc dddd eeeee *", 200, -20, 0)]
    [InlineData("aaaa bbbb cccc dddd eeeee* ffff", 200, -20, 0)]
    [InlineData("aaaa bbbb cccc dddd eeeee *ffff", 0, 180, 16)]
    public void A_Box_Goes_To_The_Next_Line_With_The_Inline_Box_It_Is_In(
        string content, int leftToRight, int rightToLeft, int top)
    {
        Assert.Equal((leftToRight, top), Place("ltr", content));
        Assert.Equal((rightToLeft, top), Place("rtl", content));
    }

    /// <summary>
    /// A wrapped link with 5px of padding that begins with the box begins the next line with its padding,
    /// before the box and before its text. The text lost it, and was under the box.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Wrapped_Inline_Box_Keeps_Its_Padding_Before_The_Box()
    {
        var page = Page("ltr", "aaaa bbbb cccc dddd eee (*ffff)", "", "", "padding-left:5px;padding-right:5px");

        Assert.Equal((5, 16), Place(page));
        var word = page.Box.ParentBox!.Boxes[1].Words[0];
        Assert.Equal((5, 16), (word.Left - page.Block.Location.X, word.Top - page.Block.Location.Y));
        Assert.Equal((175, 16), Place(Page("rtl", "aaaa bbbb cccc dddd eee (*ffff)", "", "", "padding-left:5px;padding-right:5px")));
    }

    /// <summary>
    /// What a line begins with keeps its padding there, 5px on each side, and what comes after it is after that:
    /// the word and each box, by how far they are from the left. A box at 184px or more is on the first line. The
    /// word was at the start of the second, unless it was right in the padded span, and so was a box after the span.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("(ffff)", 5)]
    [InlineData("((ffff))", 10)]
    [InlineData("(*)ffff", 10, 5)]
    [InlineData("(*)*ffff", 10, 5, 10)]
    [InlineData("(*)(*)ffff", 20, 5, 15)]
    [InlineData("(*)(ffff)", 15, 5)]
    [InlineData("((*)ffff)", 15, 10)]
    [InlineData("(*)()ffff", 20, 5)]
    [InlineData("*(ffff)", 5, 184)]
    [InlineData("*(*)ffff", 10, 184, 5)]
    public void What_Begins_A_Line_Keeps_Its_Padding(string content, int word, params int[] boxes) =>
        AssertSecondLine("aaaa bbbb cccc dddd eee " + content, "", word, boxes);

    /// <summary>
    /// A span that ends with nothing in it stays on the first line, and so does one with a box right after more
    /// white space, the box's place being inside the padding.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("()ffff", 0)]
    [InlineData("()*ffff", 0, 0)]
    [InlineData("()*()ffff", 10, 0)]
    [InlineData("()(*)ffff", 10, 5)]
    [InlineData("( *ffff)", 0, 189)]
    [InlineData("( *(ffff))", 5, 189)]
    public void What_Stays_On_A_Line_Keeps_Its_Padding_There(string content, int word, params int[] boxes) =>
        AssertSecondLine("aaaa bbbb cccc dddd eee " + content, "", word, boxes);

    /// <summary>
    /// In 187px the white space after "eee" does not fit. The boxes after it are on the second line then, and
    /// a span is on the first when more white space, or one that ends with nothing in it, follows it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("((ffff))", 10)]
    [InlineData("(*)*ffff", 10, 5, 10)]
    [InlineData("*ffff", 0, 0)]
    [InlineData("*()ffff", 10, 0)]
    [InlineData("( (ffff))", 5)]
    [InlineData("( *ffff)", 0, 0)]
    [InlineData("(()ffff)", 0)]
    public void White_Space_That_Does_Not_Fit_Takes_More_Along(string content, int word, params int[] boxes) =>
        AssertSecondLine("aaaa bbbb cccc dddd eee " + content, "width:187px", word, boxes);

    /// <summary>In right-to-left text the second line starts at the right, and the word is 32px wide.</summary>
    [Fact(Timeout = 600000)]
    public void A_Right_To_Left_Line_Begins_With_Its_Padding_Too()
    {
        var page = Page("rtl", "aaaa bbbb cccc dddd eee (*)*ffff", "", "", "padding-left:5px;padding-right:5px");
        page.Page.Layout();

        Assert.Equal([(175, 16), (170, 16)], Boxes(page.Block).Select(box => Offset(page, box.Location.X, box.Location.Y)));
        Assert.Equal((158, 16), LastWord(page));
    }

    /// <summary>
    /// A wrapped link is whole on the second line, the padding around its padded text included, and so is one
    /// around an inline-block. It was 5px short around the text, and 10px around the inline-block.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("((ffff))", 32)]
    [InlineData("((#))", 30)]
    public void A_Wrapped_Link_Is_Whole(string content, int width)
    {
        var page = Page("ltr", "aaaa bbbb cccc dddd eee " + content, "", "", "padding-left:5px;padding-right:5px");
        page.Page.Layout();

        var link = page.Block.Boxes[1];
        var rectangle = Assert.Single(link.Rectangles).Value;
        Assert.Equal((0, 10 + width + 10), (rectangle.X - page.Block.Location.X, rectangle.Width));
        Assert.Same(page.Block.LineBoxes[1], link.Rectangles.Keys.Single());
    }

    /// <summary>
    /// The second line starts 33px down, below an inline-block that is raised 20px on the first, and the
    /// box with it. It was a line's height down.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Box_Is_At_The_Top_Of_Its_Line_Wherever_That_Is()
    {
        foreach (var (direction, left) in new[] { ("ltr", 32), ("rtl", 148) })
        {
            var page = Page(direction, "aaaa # bbbb cccc dddd eeee *");
            LayoutTestPage.Style(page.Block.Boxes[1], "width:8px;vertical-align:20px");

            Assert.Equal((left, 33), Place(page));
        }
    }

    /// <summary>
    /// A box alone on its line is beside a float, and stays there when the text after it goes below: 12
    /// characters do not fit beside one that is 150px wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("left", 50, "*", 50, 180)]
    [InlineData("right", 50, "*", 0, 130)]
    [InlineData("left", 150, "*aaaaaaaaaaaa", 150, 180)]
    [InlineData("right", 150, "*aaaaaaaaaaaa", 0, 30)]
    public void A_Box_Is_Beside_The_Floats(string side, int width, string content, int leftToRight, int rightToLeft)
    {
        foreach (var (direction, left) in new[] { ("ltr", leftToRight), ("rtl", rightToLeft) })
        {
            var page = Page(direction, "", "");
            LayoutTestPage.Float(page.Block, side, width, 30);
            var box = Fill(page.Block, content, "", "")!;

            Assert.Equal((left, 0), Place(page with { Box = box }));
        }
    }

    /// <summary>
    /// <c>align-self</c> aligns the box in the height of its line: 16px, and 40px with that line height.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("start", "abc (de *)", "", 0)]
    [InlineData("center", "abc (de *)", "", 3)]
    [InlineData("end", "abc (de *)", "", 6)]
    [InlineData("center", "abc # *", "line-height:40px", 15)]
    [InlineData("end", "abc # *", "line-height:40px", 30)]
    [InlineData("end", "()*", "", -10)]
    public void Align_Self_Aligns_It_In_The_Line(string alignSelf, string content, string block, int top)
    {
        Assert.Equal(top, Place("ltr", content, block, "align-self:" + alignSelf).Top);
        Assert.Equal(top, Place("rtl", content, block, "align-self:" + alignSelf).Top);
    }

    /// <summary>A block that holds nothing else has no line to align the box on.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("justify-self:end")]
    [InlineData("justify-self:center")]
    [InlineData("align-self:end")]
    public void A_Box_Alone_In_Its_Block_Is_Not_Aligned(string box)
    {
        Assert.Equal((0, 0), Place("ltr", "*", "", box));
        Assert.Equal((180, 0), Place("rtl", "*", "", box));
    }

    /// <summary>
    /// A block-level box in a span is not on the line, but where a block would go there: at the start of the
    /// block, below what is before it on the line. It was right after that, like an inline one.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("abc (de * fg)", "", 0, 180, 16)]
    [InlineData("(* abc)", "", 0, 180, 0)]
    [InlineData("aaaa bbbb cccc dddd eeee (* ffff)", "", 0, 180, 16)]
    [InlineData("abc (de * fg)", "text-align:center;text-indent:20px;padding-left:10px;padding-right:10px", 10, 190, 16)]
    public void A_Block_Level_Box_Goes_Below_Its_Line(string content, string block, int leftToRight, int rightToLeft, int top)
    {
        Assert.Equal((leftToRight, top), Place("ltr", content, block, "display:block"));
        Assert.Equal((rightToLeft, top), Place("rtl", content, block, "display:block"));
    }

    /// <summary>With <c>unicode-bidi: plaintext</c> each line runs the way of its own text.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "אבג *", 156)]
    [InlineData("rtl", "abc *", 24)]
    public void A_Plaintext_Line_Has_Its_Own_Direction(string direction, string content, int left) =>
        Assert.Equal((left, 0), Place(direction, content, "unicode-bidi:plaintext"));

    /// <summary>
    /// The place goes with the block that holds the line: an inline-block of "abc " and the box, which the
    /// line it is on moves after the box is placed. With a <c>bottom</c> the box is laid out again once its
    /// containing block has a height. It was where the inline-block had been.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("center", "", 112, 68, 0)]
    [InlineData("right", "", 200, 156, 0)]
    [InlineData("center", "bottom:0", 112, 68, 6)]
    [InlineData("right", "bottom:0", 200, 156, 6)]
    public void The_Place_Moves_With_An_Inline_Block(string textAlign, string box, int leftToRight, int rightToLeft, int top)
    {
        foreach (var (direction, left) in new[] { ("ltr", leftToRight), ("rtl", rightToLeft) })
        {
            var page = Page(direction, "#", "text-align:" + textAlign);
            var inlineBlock = page.Block.Boxes[0];
            LayoutTestPage.Style(inlineBlock, $"width:auto;height:auto;direction:{direction}");

            Assert.Equal((left, top), Place(page with { Box = Fill(inlineBlock, "abc *", box, "")! }));
        }
    }

    /// <summary>
    /// The sides of the span, which nothing resets, moved by as much with each layout that moved the
    /// inline-block, and the box with them.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Another_Layout_Moves_Nothing()
    {
        var page = Page("ltr", "#", "text-align:right");
        var inlineBlock = page.Block.Boxes[0];
        LayoutTestPage.Style(inlineBlock, "width:auto;height:auto");
        page = page with { Box = Fill(inlineBlock, "abc (de *)", "justify-self:end", "")! };

        for (int i = 0; i < 4; i++)
            Assert.Equal((180, 0), Place(page));
    }

    /// <summary>
    /// A span with only the box and a <c>&lt;br&gt;</c> in it has no rectangle on its line, and is still what
    /// the box's <c>top</c> is measured from: 28px down, in an inline-block at the bottom of a line of 60px.
    /// Nothing gave the span a place, and the box was 28px further down with each layout.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Span_Without_A_Rectangle_Is_Where_It_Opens()
    {
        var page = Page("ltr", "##");
        LayoutTestPage.Style(page.Block.Boxes[0], "height:60px;vertical-align:top");
        var inlineBlock = page.Block.Boxes[1];
        LayoutTestPage.Style(inlineBlock, "width:auto;height:auto;vertical-align:bottom");
        page = page with { Box = Fill(inlineBlock, "abc(*)de", "top:5px", "position:relative")! };
        _ = new CssBox(page.Box.ParentBox, new HtmlTag("br", false, null), inlineBlock.BaseUrl) { Display = CssConstants.Block };

        for (int i = 0; i < 4; i++)
            Assert.Equal((54, 33), Place(page));
    }

    /// <summary>
    /// A host takes the <c>&lt;br&gt;</c> out of a span that holds the box and it, and it stands between two
    /// anonymous blocks. The text after it is a line below the box, in an inline-block at the bottom of a
    /// line of 60px. The <c>&lt;br&gt;</c> stayed where the last layout had moved it to, and the text was
    /// 28px further down with each layout.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void The_Text_After_The_Box_And_A_Br_Stays_In_Its_Place()
    {
        var page = Page("ltr", "##");
        LayoutTestPage.Style(page.Block.Boxes[0], "height:60px;vertical-align:top");
        var inlineBlock = page.Block.Boxes[1];
        LayoutTestPage.Style(inlineBlock, "width:auto;height:auto;vertical-align:bottom");
        page = page with { Box = Fill(Anonymous(inlineBlock), "(*)", "", "")! };
        _ = new CssBox(inlineBlock, new HtmlTag("br", false, null), inlineBlock.BaseUrl) { Display = CssConstants.Inline, Height = ".95em" };
        var text = LayoutTestPage.Words(Anonymous(inlineBlock), "abc");

        for (int i = 0; i < 4; i++)
        {
            Assert.Equal((30, 28), Place(page));
            Assert.Equal(28 + 16, text.Words[0].Top - page.Block.Location.Y, 1);
        }
    }

    /// <summary>
    /// Among blocks, too, the box starts at the right in right-to-left text, that of the block it is in and
    /// not of its containing block. It was at the left without a <c>justify-self</c> or <c>align-self</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "rtl", "auto", 40)]
    [InlineData("rtl", "ltr", "auto", 140)]
    [InlineData("rtl", "rtl", "auto", 170)]
    [InlineData("ltr", "rtl", "start", 40)]
    [InlineData("rtl", "ltr", "start", 140)]
    [InlineData("ltr", "rtl", "end", 170)]
    [InlineData("rtl", "ltr", "end", 10)]
    [InlineData("rtl", "ltr", "center", 75)]
    public void A_Box_Among_Blocks_Starts_Where_Its_Block_Does(string direction, string outer, string justifySelf, int left)
    {
        var page = Page(outer, "");
        var block = LayoutTestPage.Styled(page.Block, $"width:150px;margin-left:10px;margin-right:10px;direction:{direction}");
        LayoutTestPage.Words(LayoutTestPage.Styled(block, "direction:" + direction), "abc");
        var box = LayoutTestPage.Styled(block, $"position:absolute;width:20px;height:10px;direction:{direction};justify-self:{justifySelf}");

        Assert.Equal((left, 16), Place(page with { Box = box }));
    }

    /// <summary><c>start</c> is where the block's text starts, and <c>self-start</c> where the box's own does.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "rtl", "start", 0)]
    [InlineData("ltr", "rtl", "end", 180)]
    [InlineData("ltr", "rtl", "self-start", 180)]
    [InlineData("rtl", "ltr", "start", 180)]
    [InlineData("rtl", "ltr", "end", 0)]
    [InlineData("rtl", "ltr", "self-start", 0)]
    public void The_Direction_Of_The_Box_Is_Its_Own(string direction, string boxDirection, string justifySelf, int left)
    {
        var page = Page(direction, "");
        var box = LayoutTestPage.Styled(page.Block,
            $"position:absolute;width:20px;height:10px;direction:{boxDirection};justify-self:{justifySelf}");

        Assert.Equal((left, 0), Place(page with { Box = box }));
    }

    /// <summary>
    /// A table, which is as wide as its cells only once it is laid out, 70px, has its right side at the
    /// start of right-to-left text.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Table_Starts_At_The_Right_As_Wide_As_It_Is()
    {
        var page = Page("rtl", "");
        var table = LayoutTestPage.Styled(page.Block, "display:table;position:absolute;border-spacing:0");
        var row = LayoutTestPage.Styled(table, "display:table-row");
        LayoutTestPage.Words(LayoutTestPage.Styled(row, "display:table-cell;width:40px"), "a");
        LayoutTestPage.Words(LayoutTestPage.Styled(row, "display:table-cell;width:30px"), "a");

        Assert.Equal((130, 0), Place(page with { Box = table }));
        Assert.Equal(70, table.Size.Width, 1);
    }

    /// <summary>
    /// A box as wide as its content has the room from its place to the side of the containing block it
    /// extends to: "xxxx xxxx xxxx", 112px, after 120px of text is on two lines, and on one before them. It
    /// had the whole containing block, and ran out of it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("aaaaaaaaaaaaaaa *", "auto", 120, 0, 80, 32)]
    [InlineData("aaaaaaaaaaaaaaa *", "end", 8, 80, 112, 16)]
    [InlineData("aaaaaaaaaaaaaaa *", "center", 64, 24, 112, 16)]
    [InlineData("aaaaa *", "auto", 40, 48, 112, 16)]
    [InlineData("aaaaa *", "end", 0, 160, 40, 48)]
    [InlineData("aaaaa *", "center", 0, 120, 80, 32)]
    public void Content_Wraps_In_The_Room_Its_Place_Leaves(
        string content, string justifySelf, int leftToRight, int rightToLeft, int width, int height)
    {
        foreach (var (direction, left) in new[] { ("ltr", leftToRight), ("rtl", rightToLeft) })
        {
            var page = Page(direction, content, "", "width:auto;height:auto;justify-self:" + justifySelf);
            LayoutTestPage.Words(page.Box, "xxxx xxxx xxxx");

            Assert.Equal((left, 0), Place(page));
            Assert.Equal((width, height), (Math.Round(page.Box.Size.Width), Math.Round(page.Box.Size.Height)));
        }
    }

    /// <summary>
    /// The same in an 80px block 60px in: 140px to the right of its left side, and 140px to the left of its
    /// right one, are too few for 152px of text. A <c>stretch</c> width fills that room.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("auto", 60, 0)]
    [InlineData("stretch", 60, 0)]
    public void A_Box_Among_Blocks_Has_The_Room_Its_Block_Leaves(string width, int leftToRight, int rightToLeft)
    {
        foreach (var (direction, left) in new[] { ("ltr", leftToRight), ("rtl", rightToLeft) })
        {
            var page = Page(direction, "");
            var block = LayoutTestPage.Styled(page.Block, $"width:80px;margin-left:60px;margin-right:60px;direction:{direction}");
            var box = LayoutTestPage.Styled(block, $"position:absolute;width:{width};direction:{direction}");
            LayoutTestPage.Words(box, "xxxx xxxx xxxx xxxx");

            Assert.Equal((left, 0), Place(page with { Box = box }));
            Assert.Equal(140, box.Size.Width, 1);
        }
    }

    /// <summary>After "abc " on its line, a <c>stretch</c> width is the 176px on the far side of the place.</summary>
    [Fact(Timeout = 600000)]
    public void A_Stretch_Width_Fills_What_The_Place_Leaves()
    {
        foreach (var (direction, left) in new[] { ("ltr", 24), ("rtl", 0) })
        {
            var page = Page(direction, "abc *", "", "width:stretch");

            Assert.Equal((left, 0), Place(page));
            Assert.Equal(176, page.Box.Size.Width, 1);
        }
    }

    /// <summary>
    /// A grid container's children are not on lines of text: a positioned one is at the start of the
    /// container, here inside 6px and 4px of padding. It was after the items before it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", 6)]
    [InlineData("rtl", 176)]
    public void A_Child_Of_A_Grid_Container_Is_At_Its_Start(string direction, int left)
    {
        var page = Page(direction, "");
        var grid = LayoutTestPage.Styled(page.Block, $"display:grid;padding-left:6px;padding-right:4px;direction:{direction}");
        LayoutTestPage.Words(LayoutTestPage.Box(grid), "abc");
        LayoutTestPage.Words(LayoutTestPage.Box(grid), "abc");
        var box = LayoutTestPage.Styled(grid, "position:absolute;width:20px;height:10px");

        Assert.Equal((left, 0), Place(page with { Box = box }));
    }

    /// <summary>
    /// A page of no given width is laid out in unbounded space first, and again as wide as what is on it.
    /// Nothing is at the far right of that space, or the page would be that wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("*")]
    [InlineData("abc *")]
    public void Nothing_Is_At_The_Right_Of_Unbounded_Space(string content)
    {
        var page = Page("rtl", content, "width:auto;margin-left:0");
        LayoutTestPage.Style(page.Page.Block, "width:auto");
        var among = LayoutTestPage.Styled(page.Page.Block, "direction:rtl");
        var box = LayoutTestPage.Styled(among, "position:absolute;width:20px;height:10px");
        page.Page.Root.Size = new SizeF(99999, 0);

        page.Page.Layout();

        Assert.InRange(page.Box.Location.X, -20, 100);
        Assert.InRange(box.Location.X, -20, 100);
    }

    /// <summary>
    /// In a <c>vertical-rl</c> containing block, where <c>justify-self</c> is about the height, a box in a
    /// span is as far across the page as one in the block is, however often the page is laid out. It went by
    /// the sides of the span.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void In_Vertical_Text_A_Span_Has_No_Sides_Either()
    {
        const string Vertical = "writing-mode:vertical-rl;height:200px";

        Assert.Equal(
            Place("ltr", "abc *", Vertical, "justify-self:end").Left,
            Place("ltr", "abc (de *)", Vertical, "justify-self:end").Left);
    }

    /// <summary>
    /// Lays <paramref name="content"/> out, with 5px of padding in its spans, and checks how far its last word and
    /// each box in it are from the left: the word on the second line, and a box on the first from 184px.
    /// </summary>
    private static void AssertSecondLine(string content, string block, int word, int[] boxes)
    {
        var page = Page("ltr", content, block, "", "padding-left:5px;padding-right:5px");
        page.Page.Layout();

        Assert.Equal((word, 16), LastWord(page));
        Assert.Equal(
            boxes.Select(x => (x, x < 184 ? 16 : 0)),
            Boxes(page.Block).Select(box => Offset(page, box.Location.X, box.Location.Y)));
    }

    private static IEnumerable<CssBox> Boxes(CssBox parent) =>
        parent.Boxes.SelectMany(box => box.Position == CssConstants.Absolute ? [box] : Boxes(box));

    private static (int Left, int Top) LastWord(TestPage page)
    {
        var word = page.Block.LineBoxes.SelectMany(line => line.Words).Last();
        return Offset(page, word.Left, word.Top);
    }

    private static (int Left, int Top) Offset(TestPage page, double x, double y) => (
        (int)Math.Round(x - page.Block.Location.X, MidpointRounding.AwayFromZero),
        (int)Math.Round(y - page.Block.Location.Y, MidpointRounding.AwayFromZero));

    private static void AssertAcross(string content, string block, string box, int leftToRight, int rightToLeft)
    {
        Assert.Equal((leftToRight, 0), Place("ltr", content, block, box));
        Assert.Equal((rightToLeft, 0), Place("rtl", content, block, box));
    }

    /// <summary>A page with the block, and the positioned box in it.</summary>
    private sealed record TestPage(LayoutTestPage Page, CssBox Block, CssBox Box);

    private static TestPage Page(string direction, string content, string block = "", string box = "", string span = "")
    {
        var page = new LayoutTestPage("800px");
        var container = LayoutTestPage.Styled(page.Block,
            $"position:relative;width:200px;margin-left:50px;direction:{direction};{block}");
        return new TestPage(page, container, Fill(container, content, $"direction:{direction};{box}", span)!);
    }

    /// <summary>Puts <paramref name="content"/> in <paramref name="parent"/>, and returns the positioned box in it.</summary>
    private static CssBox? Fill(CssBox parent, string content, string boxStyle, string spanStyle)
    {
        CssBox? box = null;
        int start = 0;

        for (int i = 0; i <= content.Length; i++)
        {
            char c = i < content.Length ? content[i] : '\0';

            if (c != '\0' && !"()*#".Contains(c))
                continue;

            if (i > start)
                LayoutTestPage.Words(parent, content[start..i]);

            start = i + 1;

            switch (c)
            {
                case '(':
                    parent = LayoutTestPage.Styled(parent, "display:inline;" + spanStyle);
                    break;
                case ')':
                    parent = parent.ParentBox!;
                    break;
                case '*':
                    box = LayoutTestPage.Styled(parent, "display:inline;position:absolute;width:20px;height:10px;" + boxStyle);
                    break;
                case '#':
                    LayoutTestPage.Styled(parent, "display:inline-block;width:30px;height:10px");
                    break;
            }
        }

        return box;
    }

    private static CssBox Anonymous(CssBox parent) =>
        new(parent, null, parent.BaseUrl) { Display = CssConstants.Block };

    private static (int Left, int Top) Place(string direction, string content, string block = "", string box = "") =>
        Place(Page(direction, content, block, box));

    /// <summary>
    /// Lays the page out twice, and returns how far the box is from the left and the top of the block, in
    /// whole pixels, both times.
    /// </summary>
    private static (int Left, int Top) Place(TestPage page)
    {
        page.Page.Layout();
        var first = page.Box.Bounds;

        page.Page.Layout();
        Assert.Equal(first, page.Box.Bounds);

        return Offset(page, first.X, first.Y);
    }
}
