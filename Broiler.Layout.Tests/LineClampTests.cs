using System;
using System.Drawing;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Overflow 4 §5 <c>line-clamp</c> / <c>max-lines</c> / <c>block-ellipsis</c> and
/// the legacy <c>-webkit-line-clamp</c> of CSS Overflow 3 §6.
/// </summary>
/// <remarks>
/// <para>
/// The weight here is on <see cref="CssBox.ResolveLineClamp"/> rather than on the
/// cutting, because that is where the rules are and where they are easy to get
/// wrong: the two spellings are <em>not</em> aliases, they disagree about which
/// boxes they apply to, and the engine's blanket
/// <c>-webkit-*</c>-to-unprefixed cascade aliasing means a lone
/// <c>-webkit-line-clamp</c> also arrives spelled <c>line-clamp</c>. A resolver
/// that simply preferred the unprefixed property would clamp a plain block that
/// WPT says must not be clamped, and would do it for a document that never used
/// the unprefixed property at all.
/// </para>
/// <para>
/// Each case names the WPT reftest that pins it, so a future change that trades
/// one of these away can see what it is trading.
/// </para>
/// </remarks>
public sealed class LineClampTests
{
    private static readonly Uri BaseUrl = new("file:///line-clamp.html");

    // The plain shorthand: any block container, no opt-in needed
    // (css/css-overflow/line-clamp/line-clamp-001).
    [Fact(Timeout = 600000)]
    public void LineClamp_Clamps_A_Plain_Block()
    {
        var box = Block();
        box.LineClamp = "4";

        Assert.Equal((4, "…"), box.ResolveLineClamp());
    }

    // `max-lines` alone clamps but implies no ellipsis — only the `line-clamp`
    // shorthand sets `block-ellipsis: auto`.
    [Fact(Timeout = 600000)]
    public void MaxLines_Alone_Clamps_Without_An_Ellipsis()
    {
        var box = Block();
        box.MaxLines = "3";

        Assert.Equal((3, string.Empty), box.ResolveLineClamp());
    }

    [Theory]
    [InlineData(CssConstants.None, "…")]        // initial value; the shorthand's `auto`
    [InlineData(CssConstants.Auto, "…")]
    [InlineData("\"...\"", "...")]              // a <string> keeps its own characters
    [InlineData("'\\2026'", "…")]               // ...including as an escape
    public void BlockEllipsis_Selects_What_Is_Placed(string declared, string expected)
    {
        var box = Block();
        box.LineClamp = "2";
        box.BlockEllipsis = declared;

        Assert.Equal((2, expected), box.ResolveLineClamp());
    }

    // -------- the legacy spelling's opt-in --------

    // -webkit-line-clamp on something that is not a legacy box does nothing
    // (webkit-line-clamp-001: a plain block, expecting all five of its lines).
    [Fact(Timeout = 600000)]
    public void WebkitLineClamp_Does_Not_Clamp_A_Plain_Block()
    {
        var box = Block();
        box.WebkitLineClamp = "3";

        Assert.Null(box.ResolveLineClamp());
    }

    // ...nor on a legacy box laid out along the inline axis (webkit-line-clamp-015).
    [Fact(Timeout = 600000)]
    public void WebkitLineClamp_Does_Not_Clamp_A_Horizontal_Legacy_Box()
    {
        var box = Block();
        box.LegacyWebkitBoxDisplay = "-webkit-box";
        box.WebkitBoxOrient = "horizontal";
        box.WebkitLineClamp = "3";

        Assert.Null(box.ResolveLineClamp());
    }

    [Theory]
    [InlineData("vertical")]
    [InlineData("block-axis")]
    public void WebkitLineClamp_Clamps_A_Vertical_Legacy_Box(string orient)
    {
        var box = Block();
        box.LegacyWebkitBoxDisplay = "-webkit-box";
        box.WebkitBoxOrient = orient;
        box.WebkitLineClamp = "3";

        Assert.Equal((3, "…"), box.ResolveLineClamp());
    }

    // -------- the two spellings together --------

    // The case the cascade's vendor aliasing creates on its own: a document that
    // declared only `-webkit-line-clamp` is handed both properties with the same
    // value. The legacy rules must still be the ones that decide, or every such
    // document clamps a box that must not be clamped.
    [Fact(Timeout = 600000)]
    public void An_Aliased_WebkitLineClamp_Does_Not_Become_A_Plain_Clamp()
    {
        var box = Block();
        box.WebkitLineClamp = "3";
        box.LineClamp = "3";        // what the cascade's -webkit-* alias adds

        Assert.Null(box.ResolveLineClamp());
    }

    // line-clamp-034: both spellings, value 4, on a plain block — expects no
    // clamping at all, because -webkit-line-clamp's `continue: -webkit-discard`
    // is `auto` outside a legacy box and overrides the shorthand's `discard`.
    [Fact(Timeout = 600000)]
    public void WebkitLineClamp_Suppresses_LineClamp_On_A_Plain_Block()
    {
        var box = Block();
        box.LineClamp = "4";
        box.WebkitLineClamp = "4";

        Assert.Null(box.ResolveLineClamp());
    }

    // line-clamp-019: `line-clamp: 2` then `-webkit-line-clamp: 4` on a vertical
    // legacy box — expects four lines, the legacy property's count.
    [Fact(Timeout = 600000)]
    public void WebkitLineClamp_Wins_On_A_Legacy_Box()
    {
        var box = Block();
        box.LegacyWebkitBoxDisplay = "-webkit-box";
        box.WebkitBoxOrient = "vertical";
        box.LineClamp = "2";
        box.WebkitLineClamp = "4";

        Assert.Equal((4, "…"), box.ResolveLineClamp());
    }

    // -------- what is not a clamp at all --------

    [Theory]
    [InlineData(CssConstants.None)]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("auto")]
    [InlineData("")]
    public void Only_A_Positive_Integer_Clamps(string value)
    {
        var box = Block();
        box.LineClamp = value;

        Assert.Null(box.ResolveLineClamp());
    }

    // CSS Overflow 4 §5: max-lines applies to block containers. A flex or grid
    // container has no inline formatting context of its own, so a clamp declared
    // on one does nothing (line-clamp-029 sets `line-clamp: 4` on a horizontal
    // `-webkit-box` — a legacy *flex* container — and expects five lines).
    [Theory]
    [InlineData("flex")]
    [InlineData("inline-flex")]
    [InlineData("grid")]
    [InlineData("inline-grid")]
    [InlineData(CssConstants.Table)]
    public void A_Clamp_On_A_Non_Block_Container_Does_Nothing(string display)
    {
        var box = Block();
        box.Display = display;
        box.LineClamp = "2";

        Assert.Null(box.ResolveLineClamp());
    }

    [Theory]
    [InlineData(CssConstants.Block)]
    [InlineData(CssConstants.InlineBlock)]
    [InlineData("flow-root")]
    [InlineData(CssConstants.ListItem)]
    [InlineData(CssConstants.TableCell)]
    public void A_Clamp_On_A_Block_Container_Applies(string display)
    {
        var box = Block();
        box.Display = display;
        box.LineClamp = "2";

        Assert.NotNull(box.ResolveLineClamp());
    }

    // The value that a form control shows is no content of the page, and stays as it is
    // (line-clamp-form-input-001, line-clamp-form-textarea-001). A button has content, and is clamped
    // (line-clamp-form-button-001).
    [Theory]
    [InlineData("input", false)]
    [InlineData("textarea", false)]
    [InlineData("select", false)]
    [InlineData("BUTTON", true)]
    public void A_Clamp_Leaves_The_Value_Of_A_Form_Control_Alone(string tag, bool isClamped)
    {
        var box = new CssBox(null, new HtmlTag(tag, false, null), BaseUrl) { Display = CssConstants.InlineBlock, LineClamp = "2" };

        Assert.Equal(isClamped, box.ResolveLineClamp() is not null);
    }

    // -------- the legacy display mapping --------

    // The keyword cannot simply be dropped the way `grid-lanes` is: an unmapped
    // display is neither IsBlock nor IsInline, and such a box lays out and paints
    // nothing at all. Vertical is the orientation `-webkit-line-clamp` needs, and
    // a vertical legacy box stacks its children exactly as a block container does
    // — which is also how the WPT references draw the clamped result.
    [Theory]
    [InlineData("-webkit-box", "vertical", CssConstants.Block)]
    [InlineData("-webkit-inline-box", "vertical", CssConstants.InlineBlock)]
    [InlineData("-webkit-box", "horizontal", "flex")]
    [InlineData("-webkit-inline-box", "horizontal", "inline-flex")]
    public void LegacyWebkitBoxDisplay_Maps_By_Orientation(string display, string orient, string expected)
    {
        var box = Block();
        box.WebkitBoxOrient = orient;

        Assert.Equal(expected, CssUtils.NormalizeDisplayValue(display, box));
    }

    // The orientation usually arrives after `display` in author order, so the
    // mapping has to be redone when it does — otherwise every legacy box is
    // mapped as horizontal, which is the one orientation that does not clamp.
    [Fact(Timeout = 600000)]
    public void Setting_The_Orientation_Remaps_An_Already_Applied_Legacy_Display()
    {
        var box = Block();
        CssUtils.SetPropertyValue(box, "display", "-webkit-box");
        Assert.Equal("flex", box.Display);      // no orientation yet: the initial, horizontal

        CssUtils.SetPropertyValue(box, "-webkit-box-orient", "vertical");
        Assert.Equal(CssConstants.Block, box.Display);
        Assert.Equal("-webkit-box", box.LegacyWebkitBoxDisplay);
    }

    // A later non-legacy `display` has to clear the record, or the box stays
    // eligible for a legacy clamp it no longer opts into.
    [Fact(Timeout = 600000)]
    public void A_Later_Plain_Display_Clears_The_Legacy_Record()
    {
        var box = Block();
        CssUtils.SetPropertyValue(box, "display", "-webkit-box");
        CssUtils.SetPropertyValue(box, "display", CssConstants.Block);

        Assert.Null(box.LegacyWebkitBoxDisplay);
    }

    // -------- the cut itself --------

    // Four lines of one-word text in a container clamped to two: the last two
    // line boxes are discarded and the container is sized to the two it kept.
    [Fact(Timeout = 600000)]
    public void Clamping_Discards_The_Lines_Past_The_Limit_And_Shrinks_The_Container()
    {
        var (root, clamp) = TreeWithLines(lines: 4);
        clamp.LineClamp = "2";
        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(2, TotalLineBoxes(clamp));

        // The four lines are identical, so keeping two must halve the container --
        // stated against the unclamped layout rather than against a line height,
        // so the case says "sized to what it kept" and nothing about metrics.
        Assert.Equal(UnclampedHeight(lines: 4) / 2, clamp.ActualBottom - clamp.Location.Y, 3);
    }

    // The control: the same tree with no clamp keeps all four. Without it, a
    // change that dropped every line but the first would pass the case above.
    [Fact(Timeout = 600000)]
    public void An_Unclamped_Container_Keeps_Every_Line()
    {
        var (root, clamp) = TreeWithLines(lines: 4);
        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(4, TotalLineBoxes(clamp));
        Assert.Equal(2 * UnclampedHeight(lines: 2), clamp.ActualBottom - clamp.Location.Y, 3);
    }

    /// <summary>The laid-out height of the same container with no clamp on it.</summary>
    private static double UnclampedHeight(int lines)
    {
        var (root, clamp) = TreeWithLines(lines);
        root.PerformLayout(root.LayoutEnvironment);
        return clamp.ActualBottom - clamp.Location.Y;
    }

    // A limit at or above the line count changes nothing — in particular it must
    // not place an ellipsis, because nothing was discarded.
    [Fact(Timeout = 600000)]
    public void A_Limit_The_Content_Does_Not_Reach_Changes_Nothing()
    {
        var (root, clamp) = TreeWithLines(lines: 3);
        clamp.LineClamp = "3";
        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(3, TotalLineBoxes(clamp));
        Assert.DoesNotContain("…", AllWords(clamp), StringComparison.Ordinal);
    }

    // CSS Overflow 4 §4: the ellipsis is an anonymous inline in the *clamped
    // container's* root inline box, so it is owned by that container and takes
    // its font and colour — block-ellipsis-002 clamps a teal bold italic
    // container and expects a teal bold italic ellipsis.
    [Fact(Timeout = 600000)]
    public void The_Ellipsis_Is_Owned_By_The_Clamped_Container()
    {
        var (root, clamp) = TreeWithLines(lines: 4);
        clamp.LineClamp = "2";
        root.PerformLayout(root.LayoutEnvironment);

        var ellipsis = Assert.Single(EllipsisWords(clamp));
        Assert.Same(clamp, ellipsis.OwnerBox);
    }

    // `continue: discard` drops the box, not just its text: a child left with no
    // line of its own must not paint its background or borders either.
    [Fact(Timeout = 600000)]
    public void A_Child_Left_With_Nothing_Is_Flagged_Away_From_The_Fragment_Tree()
    {
        var (root, clamp) = TreeWithLines(lines: 4);
        clamp.LineClamp = "2";
        root.PerformLayout(root.LayoutEnvironment);

        Assert.Collection(clamp.Boxes,
            first => Assert.False(first.ClampedAway),
            second => Assert.False(second.ClampedAway),
            third => Assert.True(third.ClampedAway),
            fourth => Assert.True(fourth.ClampedAway));
    }

    // -------- where the ellipsis goes --------

    // These blocks are 151px wide and clamped to two lines, and the numbers are how far each word
    // starts from the left of its block, the lines apart by a bar and the ellipsis last. The places
    // of the words are measured in Chromium 159, in a font like the one here, whose characters are
    // all 8px wide, "…" too. So is that of the ellipsis if its line keeps all of its words. If not,
    // Chromium cuts inside the word that is in the way, and here the whole word is given back.
    // In the contents, [R60x20] is a float of 60×20px at the right.

    private const string Latin = "aa bb cc dd ee ff aa bb cc dd ee ff aa bb cc dd ee ff";
    private const string Hebrew = "אא בב גג דד הה וו אא בב גג דד הה וו אא בב גג דד הה וו";

    // The line ends at the float, 91px along, however it is aligned. The ellipsis went by the edge of
    // the block: it was 88px, 91px, 89.5px, 91px and 88px along, over the float.
    [Theory]
    [InlineData("", "0 24 48 72 | 0 24 48 64")]
    [InlineData("text-align:right", "3 27 51 75 | 3 27 51 67")]
    [InlineData("text-align:center", "1.5 25.5 49.5 73.5 | 1.5 25.5 49.5 65.5")]
    [InlineData("text-align:justify", "0 25 50 75 | 0 25 50 66")]
    [InlineData("padding:0 9px 0 7px;border:2px solid", "0 24 48 72 | 0 24 48 64")]
    public void The_Ellipsis_Is_Not_Over_A_Float_Beside_Its_Line(string style, string lefts) =>
        AssertClamped(lefts, "[R60x60]" + Latin, style);

    // A line from right to left ends at its left, with its last words and the ellipsis. The ellipsis
    // was at the right of the first word, past the edge of the block, and only that word was left.
    [Theory]
    [InlineData(Hebrew, "", "135 111 87 63 39 15 | 135 111 87 63 39 15 7")]
    [InlineData("[R60x60]" + Hebrew, "", "75 51 27 3 | 75 51 27 19")]
    [InlineData("[L60x60]" + Hebrew, "", "135 111 87 63 | 135 111 87 79")]
    [InlineData("[L60x60]" + Hebrew, ";padding:0 9px 0 7px;border:2px solid", "135 111 87 63 | 135 111 87 79")]
    [InlineData(Hebrew, ";text-align:center", "127.5 103.5 79.5 55.5 31.5 7.5 | 127.5 103.5 79.5 55.5 31.5 23.5")]
    [InlineData(Hebrew, ";text-align:justify", "135 108 81 54 27 0 | 135 108 81 54 27 19")]
    public void The_Ellipsis_Is_At_The_Left_End_Of_A_Right_To_Left_Line(string content, string style, string lefts) =>
        AssertClamped(lefts, content, "direction:rtl" + style);

    // An aligned line stays where it is, and gives a word back rather than have the ellipsis leave the
    // block. Chromium keeps the word and lets the ellipsis stick out, where `overflow: hidden` hides
    // it. The first three are controls, which passed before.
    [Theory]
    [InlineData(Latin, "", "0 24 48 72 96 120 | 0 24 48 72 96 120 136")]
    [InlineData(Latin, "text-align:right", "15 39 63 87 111 135 | 15 39 63 87 111 127")]
    [InlineData(Latin, "text-align:center", "7.5 31.5 55.5 79.5 103.5 127.5 | 7.5 31.5 55.5 79.5 103.5 119.5")]
    [InlineData(Hebrew, "direction:rtl;text-align:left", "120 96 72 48 24 0 | 120 96 72 48 24 16")]
    public void An_Aligned_Line_Keeps_The_Ellipsis_In_The_Block(string content, string style, string lefts) =>
        AssertClamped(lefts, content, style);

    // Five Hebrew words stand the other way round after "aa" on the second line. The one that the ellipsis takes the
    // place of is at the right, the first of them in the text.
    [Fact(Timeout = 600000)]
    public void The_Ellipsis_Takes_The_Place_Of_The_Word_That_Is_Seen_There() =>
        AssertClamped("15 39 63 87 111 135 | 15 39 63 87 111 127", "aa bb cc dd ee ff aa בב גג דד הה וו zz zz", "text-align:right");

    // The floats beside any part of the line take room from it, and no others: not one that ends
    // above it or begins below it, but one that reaches 5px down beside it. The 40px line is beside
    // the last 20px of a 30px wide float, and beside a 60px wide one below that. The raised text
    // moves the line after it from beside the last 5px of the float to below it.
    [Theory]
    [InlineData("[R60x20]" + Latin, "", "0 24 48 72 | 0 24 48 72 96 120 136")]
    [InlineData("[R30x40][R60x20;clear:right]" + Latin, "", "0 24 48 72 96 | 0 24 48 72 96 112")]
    [InlineData("[R60x25]" + Latin, "", "0 24 48 72 | 0 24 48 64")]
    [InlineData("[L30x60][R40x60]" + Latin, "", "30 54 78 | 30 54 78 94")]
    [InlineData("[R30x40][R60x20;clear:right]aa bb cc dd ee <b style='line-height:40px'>ff</b> aa bb cc dd ee ff", "", "0 24 48 72 96 | 0 24 48 64")]
    [InlineData("[R60x25]aa <b style='vertical-align:10px'>bb</b> cc dd\nee ff aa bb\ncc dd", "white-space:pre-line", "0 24 48 72 | 0 24 48 72 88")]
    [InlineData("[L60x20]" + Hebrew, "direction:rtl", "135 111 87 63 | 135 111 87 63 39 15 7")]
    [InlineData("[L30x40][L60x20;clear:left]" + Hebrew, "direction:rtl", "135 111 87 63 39 | 135 111 87 63 39 31")]
    [InlineData("[L60x25]" + Hebrew, "direction:rtl", "135 111 87 63 | 135 111 87 79")]
    [InlineData("[L30x60][R40x60]" + Hebrew, "direction:rtl", "95 71 47 | 95 71 47 39")]
    [InlineData("[L30x40][L60x20;clear:left]אא בב גג דד הה <b style='line-height:40px'>וו</b> אא בב גג דד הה וו", "direction:rtl", "135 111 87 63 39 | 135 111 87 79")]
    [InlineData("[L60x25]אא <b style='vertical-align:10px'>בב</b> גג דד\nהה וו אא בב\nגג דד", "direction:rtl;white-space:pre-line", "135 111 87 63 | 135 111 87 63 55")]
    public void The_Ellipsis_Goes_By_The_Floats_Beside_Its_Line(string content, string style, string lefts) =>
        AssertClamped(lefts, content, style);

    // line-clamp-with-floats-018: a line just as long as its room beside the float gives back what the
    // ellipsis takes, four characters here and so two words. (Its lines are apart by a <br> there.)
    [Fact(Timeout = 600000)]
    public void The_Ellipsis_Takes_Its_Room_From_A_Line_That_Fills_It()
    {
        var block = new InlineTestBlock(
            WithFloats("[R40x60]XXXXXXXXXXXXXXX\nXXXXXXXXXXXXXXX\nX X X X X X X X\nXXXXXXXXXXXXXXX"),
            "width:160px;white-space:pre-line;line-clamp:3;block-ellipsis:\"XXXX\"");

        block.AssertLefts("0 | 0 | 0 16 32 48 64 80 88");
        Assert.Equal("XXXX", block.Block.LineBoxes[^1].Words[^1].Text);
    }

    // CSS 2.1 §9.4.3: an offset moves a block with its lines and the floats in it, but no other float,
    // and nothing is laid out anew for it. The line keeps the room it had: beside the float that went
    // along with it or stayed behind, and in the fourth without the float it has come to lie beside.
    [Theory]
    [InlineData("", "[R60x60]<div style='position:relative;top:100px'>" + Latin + "</div>", "0 24 48 64")]
    [InlineData("", "<div style='position:relative;top:100px'>[R60x60]" + Latin + "</div>", "0 24 48 64")]
    [InlineData("", "<div style='position:relative;left:10px'>[R60x60]" + Latin + "</div>", "10 34 58 74")]
    [InlineData("", "[R60x16]<div style='position:relative;top:-16px'>" + Latin + "</div>", "0 24 48 72 96 120 136")]
    [InlineData("direction:rtl", "[L60x60]<div style='position:relative;top:100px'>" + Hebrew + "</div>", "135 111 87 79")]
    [InlineData("direction:rtl", "<div style='position:relative;top:100px'>[L60x60]" + Hebrew + "</div>", "135 111 87 79")]
    [InlineData("direction:rtl", "<div style='position:relative;left:10px'>[L60x60]" + Hebrew + "</div>", "145 121 97 89")]
    [InlineData("direction:rtl", "[L60x16]<div style='position:relative;top:-16px'>" + Hebrew + "</div>", "135 111 87 63 39 15 7")]
    public void The_Ellipsis_Goes_By_The_Room_Its_Line_Was_Laid_Out_In(string style, string content, string lefts)
    {
        var page = new LayoutTestPage("151px");
        var clamp = MarkupBoxes.Add(page.Block, $"<div style='{Clamp}{style}'>{WithFloats(content)}</div>");
        page.Layout();

        var line = clamp.Boxes.Single(box => box.HtmlTag?.Name == "div").LineBoxes[^1];
        Assert.Equal("…", line.Words[^1].Text);
        Assert.Equal(lefts, string.Join(' ', line.Words.Select(word => LayoutTestPage.Rounded(word.Left - clamp.ClientLeft))));
    }

    // All six words and the ellipsis are as wide as the block, in all but the last two. Places and
    // widths are kept in 32 bits, and what they add up to can be a millionth of a pixel off: at
    // 13.3px, and in a block that starts at a fraction of a pixel, the last word was one too many.
    [Theory]
    [InlineData(Latin, "width:144px", "0 24 48 72 96 120 | 0 24 48 72 96 120 136")]
    [InlineData(Latin, "width:119.7px;font-size:13.3px", "0 19.95 39.9 59.85 79.8 99.75 | 0 19.95 39.9 59.85 79.8 99.75 113.05")]
    [InlineData(Hebrew, "width:144px;direction:rtl", "128 104 80 56 32 8 | 128 104 80 56 32 8 0")]
    [InlineData(Hebrew, "width:144px;direction:rtl;margin-left:0.7px", "128 104 80 56 32 8 | 128 104 80 56 32 8 0")]
    [InlineData(Latin, "width:143px", "0 24 48 72 96 120 | 0 24 48 72 96 112")]
    [InlineData(Hebrew, "width:143px;direction:rtl", "127 103 79 55 31 7 | 127 103 79 55 31 23")]
    public void A_Line_That_Has_Just_The_Room_Keeps_All_Of_Its_Words(string content, string style, string lefts) =>
        AssertClamped(lefts, content, style);

    // The last word on the line is kept also if it leaves the ellipsis no room (a control).
    [Fact(Timeout = 600000)]
    public void A_Line_Keeps_Its_Last_Word() =>
        AssertClamped("0 24 48 72 96 120 | 0 144", "aa bb cc dd ee ff aaaaaaaaaaaaaaaaaa bb cc", "");

    // An empty line has the ellipsis where it is aligned, which was at the left edge of the page.
    [Theory]
    [InlineData("aa bb\n\ncc dd", "", "0 24 | 0")]
    [InlineData("aa bb\n\ncc dd", "text-align:center", "55.5 79.5 | 75.5")]
    [InlineData("[L60x60]aa bb\n\ncc dd", "", "60 84 | 60")]
    [InlineData("אא בב\n\nגג דד", "direction:rtl", "135 111 | 143")]
    [InlineData("אא בב\n\nגג דד", "direction:rtl;text-align:center", "79.5 55.5 | 67.5")]
    [InlineData("[R60x60]אא בב\n\nגג דד", "direction:rtl", "75 51 | 83")]
    public void An_Empty_Line_Has_The_Ellipsis_At_Its_Start(string content, string style, string lefts) =>
        AssertClamped(lefts, content, "margin-left:30px;white-space:pre-line;" + style);

    // `unicode-bidi: plaintext` gives each line the direction of its own text.
    [Theory]
    [InlineData("aa bb\nאא בב\ncc dd", "", "0 24 | 135 111 103")]
    [InlineData("אא בב\naabb\nגג דד", ";direction:rtl", "135 111 | 0 32")]
    public void The_Ellipsis_Goes_By_The_Direction_Of_The_Line(string content, string style, string lefts) =>
        AssertClamped(lefts, content, "white-space:pre-line;unicode-bidi:plaintext" + style);

    // A line without a single word has none to put the ellipsis after. It starts the line, where it
    // was at the left edge of the page. (After the box would be better, as browsers have it.)
    [Theory]
    [InlineData("", 0)]
    [InlineData("direction:rtl", 143)]
    public void A_Line_Without_Words_Has_The_Ellipsis_In_The_Block(string style, double left)
    {
        var block = new InlineTestBlock("<u style='display:inline-block;width:140px;height:10px'/> aa bb",
            "margin-left:30px;line-clamp:1;" + style).Block;

        var ellipsis = Assert.Single(block.LineBoxes[^1].Words);
        Assert.Equal(("…", left), (ellipsis.Text, ellipsis.Left - block.ClientLeft));
    }

    // -------- helpers --------

    /// <summary>What clamps a block to two lines on the web, as the legacy box it takes.</summary>
    private const string Clamp = "display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow:hidden;";

    /// <summary>
    /// Fails unless the words of the clamped block start at <paramref name="lefts"/>, with the ellipsis last.
    /// </summary>
    private static void AssertClamped(string lefts, string content, string style)
    {
        var block = new InlineTestBlock(WithFloats(content), Clamp + style);

        block.AssertLefts(lefts);
        Assert.Equal("…", block.Block.LineBoxes[^1].Words[^1].Text);
    }

    private static string WithFloats(string content) => Regex.Replace(content, @"\[([LR])(\d+)x(\d+)([^\]]*)\]", match =>
        $"<s style='display:block;float:{(match.Groups[1].Value == "L" ? "left" : "right")};"
        + $"width:{match.Groups[2]}px;height:{match.Groups[3]}px{match.Groups[4]}'/>");

    /// <summary>
    /// A root holding a clamp container whose <paramref name="lines"/> children are
    /// one-line blocks — the shape a <c>&lt;br&gt;</c>-separated container takes,
    /// where the lines being counted belong to several boxes rather than one.
    /// </summary>
    private static (CssBox Root, CssBox Clamp) TreeWithLines(int lines)
    {
        var root = new CssBox(null, null, BaseUrl)
        {
            Location = new PointF(0, 0),
            Size = new SizeF(400, 400),
            Display = CssConstants.Block,
            FontSize = "16px",
            LayoutEnvironment = new StubLayoutEnvironment(),
        };

        var clamp = new CssBox(root, null, BaseUrl)
        {
            Location = new PointF(0, 0),
            Size = new SizeF(400, 0),
            Display = CssConstants.Block,
            FontSize = "16px",
        };

        for (int i = 0; i < lines; i++)
        {
            var lineBlock = new CssBox(clamp, null, BaseUrl)
            {
                Location = new PointF(0, 0),
                Size = new SizeF(400, 0),
                Display = CssConstants.Block,
                FontSize = "16px",
                };

            var text = new CssBox(lineBlock, null, BaseUrl)
            {
                Display = CssConstants.Inline,
                FontSize = "16px",
                    Text = $"Line{i + 1}".AsMemory(),
            };
            text.ParseToWords();
        }

        return (root, clamp);
    }

    private static int TotalLineBoxes(CssBox box)
    {
        int count = box.LineBoxes.Count;

        foreach (var child in box.Boxes)
        {
            if (!child.ClampedAway)
                count += TotalLineBoxes(child);
        }

        return count;
    }

    private static string AllWords(CssBox box)
    {
        var text = string.Empty;

        foreach (var line in box.LineBoxes)
            foreach (var word in line.Words)
                text += word.Text;

        foreach (var child in box.Boxes)
        {
            if (!child.ClampedAway)
                text += AllWords(child);
        }

        return text;
    }

    private static List<CssRect> EllipsisWords(CssBox box)
    {
        List<CssRect> found = [];

        foreach (var line in box.LineBoxes)
            foreach (var word in line.Words)
                if (word.Text == "…")
                    found.Add(word);

        foreach (var child in box.Boxes)
        {
            if (!child.ClampedAway)
                found.AddRange(EllipsisWords(child));
        }

        return found;
    }

    private static CssBox Block() =>
        new(null, null, BaseUrl)
        {
            Display = CssConstants.Block,
            LayoutEnvironment = new StubLayoutEnvironment(),
        };

    private sealed class StubLayoutEnvironment : ILayoutEnvironment
    {
        public Broiler.Graphics.Text.ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => new StubFont(size);
        public SizeF MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text) => new((float)(text.Length * 8), (float)font.Height);
        public void MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth) { charFit = text.Length; charFitWidth = text.Length * 8; }
        public double GetWhitespaceWidth(Broiler.Graphics.Text.ILayoutFont font) => 8;
        public ImageIntrinsics GetImageIntrinsics(object imageHandle) => default;
        public Broiler.Graphics.Color.BColor ParseColor(string value) => default;
        public void RequestRefresh(bool relayout) { }
        public SizeF ViewportSize => new(1000, 1000);
        public PointF RootLocation => PointF.Empty;
        public SizeF ActualSize { get; set; }
        public bool AvoidGeometryAntialias => false;
        public SizeF PageSize => new(1000, 1000);
        public int MarginTop => 0;
        public void ReportLayoutError(string message, Exception? exception = null) { }
        public bool AvoidAsyncImagesLoading => true;
        public bool AvoidImagesLateLoading => true;
        public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => null!;
        public string FormatListMarker(int number, string style) => string.Empty;
    }

    private sealed class StubFont(double size) : Broiler.Graphics.Text.ILayoutFont
    {
        public double Size { get; } = size;
        public double Height => Size;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
