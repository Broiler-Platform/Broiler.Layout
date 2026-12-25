using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A <c>text-indent</c> counts in the width of a box that is as wide as its content (CSS Text 3 §8.1, CSS Sizing 3 §5.1): the first
/// line in it is that much longer, and so is the first piece of that line.
/// </summary>
/// <remarks>
/// <para>
/// It did not count. As the indent is inherited, every such box in an indented paragraph was one indent too narrow, and its text
/// wrapped: with 50px, an inline-block holding "aaaa bbbb" was 72px wide and two lines tall.
/// </para>
/// <para>
/// Every size here is the one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px wide and a line
/// 16px tall. The markup is in a block 400px wide, unless it has one of its own around it, and its first <c>div</c> is measured.
/// </para>
/// </remarks>
public sealed class TextIndentContentWidthTests
{
    /// <summary>With an indent of 50px, "aaaa bbbb" needs 122px for one line, in every kind of box that takes its width from it.</summary>
    [Theory]
    [InlineData("<div style='float:left'>aaaa bbbb</div>")]
    [InlineData("<div style='display:inline-block'>aaaa bbbb</div>")]
    [InlineData("<div style='position:absolute'>aaaa bbbb</div>")]
    [InlineData("<div style='width:max-content'>aaaa bbbb</div>")]
    [InlineData("<div style='width:fit-content'>aaaa bbbb</div>")]
    [InlineData("<div style='width:10px;min-width:max-content'>aaaa bbbb</div>")]
    [InlineData("<div style='display:table'>aaaa bbbb</div>")]
    [InlineData("<section style='display:flex'><div>aaaa bbbb</div></section>")]
    [InlineData("<section style='display:flex;flex-direction:column;align-items:flex-start'><div>aaaa bbbb</div></section>")]
    [InlineData("<section style='display:grid;justify-items:start'><div>aaaa bbbb</div></section>")]
    [InlineData("<section style='display:block;float:left'><div>aaaa bbbb</div></section>")]
    [InlineData("<section style='display:inline-flex'><div>aaaa bbbb</div></section>")]
    [InlineData("<section style='display:inline-grid'><div>aaaa bbbb</div></section>")]
    [InlineData("<div style='float:left;display:flex;flex-direction:column'><b style='display:inline-block'>aaaa bbbb</b></div>")]
    public void A_Box_As_Wide_As_Its_Content_Has_Room_For_The_Indent(string markup) => AssertSize("122x16", "50px", markup);

    /// <summary>
    /// In no more room than that, it is as wide as its longest piece, and the first one has the indent before it: 50px and "aaaa".
    /// </summary>
    [Theory]
    [InlineData("<section style='display:block;width:60px'><div style='float:left'>aaaa bbbb</div></section>", "82x32")]
    [InlineData("<div style='width:min-content'>aaaa bbbb</div>", "82x32")]
    [InlineData("<div style='width:min-content'>aaaa bbbbbbbbbbbb</div>", "96x32")]
    [InlineData("<div style='width:min-content'><b>aaaa</b>bb cc</div>", "98x32")]
    [InlineData("<div style='width:min-content;white-space:nowrap'>aaaa bbbb</div>", "122x16")]
    [InlineData("<div style='max-width:min-content'>aaaa bbbb</div>", "82x32")]
    [InlineData("<section style='display:flex;width:60px'><div>aaaa bbbb</div><b>cc</b></section>", "82x32")]
    public void The_First_Piece_Of_The_First_Line_Has_The_Indent_Before_It(string markup, string size) => AssertSize(size, "50px", markup);

    /// <summary>
    /// An inline-block that starts a line at the indent is alone in another one here. It stuck out of that by the indent.
    /// </summary>
    [Fact]
    public void A_Box_Around_One_That_Starts_At_The_Indent_Reaches_As_Far_As_That()
    {
        const string markup = "<div style='display:inline-block'><s style='display:inline-block;width:72px;text-indent:0'>aaaa</s></div>";
        AssertSize("122x16", "50px", markup);
    }

    /// <summary>Only the first line has it, and not one after a <c>&lt;br&gt;</c>, a line break that is kept, or a block.</summary>
    [Theory]
    [InlineData("<div style='float:left'>aaaa<br>bbbb</div>", "82x32")]
    [InlineData("<div style='float:left'>aa<br>bbbbbbbbbbbb</div>", "96x32")]
    [InlineData("<div style='display:inline-block'>aa<br>bbbbbbbbbbbb</div>", "96x32")]
    [InlineData("<div style='float:left;white-space:pre'>aa&#10;bbbbbbbbbbbb</div>", "96x32")]
    [InlineData("<div style='float:left'><div>aa</div>bbbbbbbbbbbb</div>", "96x32")]
    [InlineData("<div style='float:left'><div></div>aaaa bbbb</div>", "72x16")]
    // A line that holds only the line break has it, too.
    [InlineData("<div style='float:left'><br>aaaa</div>", "50x32")]
    [InlineData("<div style='float:left;white-space:pre'>&#10;aaaa</div>", "50x32")]
    public void Lines_After_The_First_Do_Not_Have_It(string markup, string size) => AssertSize(size, "50px", markup);

    /// <summary>Each block has a first line of its own, with the indent of that block, and none where it holds blocks alone.</summary>
    [Theory]
    [InlineData("<div style='float:left'><div>aaaa bbbb</div><div>cc</div></div>", "122x32")]
    [InlineData("<div style='float:left'>aa<div>aaaa bbbb</div></div>", "122x32")]
    [InlineData("<div style='float:left'><div style='padding-left:10px'><div>aaaa bbbb</div></div></div>", "132x16")]
    [InlineData("<div style='float:left'><div style='text-indent:0'>aaaa bbbb</div></div>", "72x16")]
    [InlineData("<div style='float:left;text-indent:0'>aaaaaa<div style='text-indent:30px'>bbbb</div></div>", "62x32")]
    [InlineData("<div style='float:left'><div style='width:60px'>aaaa</div></div>", "60x16")]
    [InlineData("<div style='float:left'>aa <b style='float:left'><i>bb</i></b></div>", "132x16")]
    // What is after the legend of a fieldset is in a box of its own in browsers.
    [InlineData("<div style='float:left'><fieldset style='display:block'><legend style='display:block'>aa</legend>bbbbbbbb</fieldset></div>", "114x32")]
    public void Each_Block_Has_A_First_Line(string markup, string size) => AssertSize(size, "50px", markup);

    /// <summary>
    /// In an inline-block, the lines go through a block in an inline box, and none is indented there. So the block has room for its
    /// text without the indent, which would wrap in 52px. Chromium does indent it, and has it on one line in that.
    /// </summary>
    [Fact]
    public void A_Block_In_An_Inline_Box_Has_Room_For_Its_Text_As_It_Is_Laid_Out() =>
        Assert.EndsWith("x32", Size(Lay("-20px", "<div style='display:inline-block'><i>aa<div>aaaa bbbb</div></i></div>")));

    /// <summary>
    /// Broiler.HTML breaks an inline element around a block in it. What comes after the block counts without the indent, also where
    /// the block is empty and that is laid out with it, as in browsers. None had a height yet when the box was measured, all of them
    /// passed for empty, and the box had another width in the next layout. A positioned image leaves the first line to what comes next.
    /// </summary>
    [Theory]
    [InlineData("50px", "<div>aa</div>", "bbbbbbbb", "66x32")]
    [InlineData("50px", "<div><div>aa</div></div>", "bbbbbbbb", "66x32")]
    [InlineData("50px", "<div style='height:10px'></div>", "bbbb bbbb", "72x26")]
    [InlineData("50px", "<div></div>", "bbbb bbbb", "72x32")]
    [InlineData("-20px", "<div>aa</div>", "bbbb bbbb", "72x32")]
    [InlineData("50px", "<img src='10x10' style='position:absolute;display:block'/>", "bbbb bbbb", "122x16")]
    public void What_Comes_After_A_Block_In_An_Inline_Element_Does_Not_Have_It(string indent, string block, string after, string size)
    {
        var page = new LayoutTestPage("400px");
        var box = MarkupBoxes.Add(page.Block, $"<div style='float:left;text-indent:{indent}'></div>");
        var part = CssBoxHelper.CreateBlock(box, box.BaseUrl, new HtmlTag("b", false, null));
        part.IsBlockifiedInlineSplit = true;
        MarkupBoxes.Add(part, block);
        MarkupBoxes.Add(CssBoxHelper.CreateBlock(box, box.BaseUrl), $"<b>{after}</b>");

        page.Layout();
        Assert.Equal(size, Size(box));
        page.Layout();
        Assert.Equal("again: " + size, "again: " + Size(box));
    }

    /// <summary>
    /// It takes something on the line for the indent to count: an image, or an inline box, even an empty one. A float alone is on no
    /// line, nor is a block-level image, a positioned box or white space.
    /// </summary>
    [Theory]
    [InlineData("<div style='float:left'><img src='32x16'/></div>", 82)]
    [InlineData("<div style='float:left'><b></b></div>", 50)]
    [InlineData("<div style='float:left'><b style='padding-left:5px'></b></div>", 55)]
    [InlineData("<div style='float:left'><b style='display:inline-block'></b></div>", 50)]
    [InlineData("<div style='float:left'></div>", 0)]
    [InlineData("<div style='float:left'> </div>", 0)]
    [InlineData("<div style='float:left'><b style='position:absolute'>x</b></div>", 0)]
    [InlineData("<div style='float:left'><b style='float:left;width:100px'>x</b></div>", 100)]
    [InlineData("<div style='float:left'><b style='float:left;width:100px'>x</b><div></div></div>", 100)]
    [InlineData("<div style='float:left'><i><b style='float:left;width:100px'>x</b></i></div>", 150)]
    [InlineData("<div style='float:left'><b style='float:left;width:100px'>x</b>aaaa</div>", 182)]
    [InlineData("<div style='float:left'>aaaa<b style='float:left;width:100px'>x</b></div>", 182)]
    // A block with a formatting context of its own, beside a float: 30px, and 50px with "aaaa". An empty inline box is on a line before it.
    [InlineData("<div style='float:left'><b style='float:left;width:30px'>x</b><div style='overflow:hidden'>aaaa</div></div>", 112)]
    [InlineData("<div style='float:left'><i></i><b style='float:left;width:30px'>x</b><div style='overflow:hidden'>aaaa</div></div>", 82)]
    public void It_Counts_With_Something_On_The_Line(string markup, int width) => Assert.Equal(width, Lay("50px", markup).Size.Width, 1);

    /// <summary>
    /// Broiler.HTML puts a block-level image in an anonymous block, inline, as a flex or grid item is one. It is on no line.
    /// </summary>
    [Fact]
    public void A_Block_Level_Image_Is_On_No_Line()
    {
        var page = new LayoutTestPage("400px");
        var box = MarkupBoxes.Add(page.Block, "<div style='float:left;text-indent:50px'><img src='32x16' style='display:block'/></div>");
        var image = Assert.IsType<CssBoxImage>(MarkupBoxes.Find(box, "img"));
        image.ParentBox = CssBoxHelper.CreateBlock(box, box.BaseUrl);
        (image.IsBlockLevel, image.Display) = (true, CssConstants.Inline);
        page.Layout();

        Assert.Equal("32x16", Size(box));
    }

    /// <summary>
    /// The line may break after the floats that it begins with, so what comes next counts without the indent in the least width. Not
    /// where the text around them does not wrap, or an inline box with an edge begins before them.
    /// </summary>
    [Theory]
    [InlineData("<b style='float:left;width:8px;text-indent:0'>x</b>aaaa bb", 50)]
    [InlineData("<b style='float:left;width:8px;text-indent:0'>x</b><i style='padding-left:25px'>aaaa bb</i>", 57)]
    [InlineData("<i><b style='float:left;width:8px;text-indent:0'>x</b>aaaa bb</i>", 50)]
    [InlineData("<i style='padding-left:5px'><b style='float:left;width:8px;text-indent:0'>x</b>aaaa bb</i>", 87)]
    [InlineData("<i style='white-space:nowrap'><b style='float:left;width:8px;text-indent:0'>x</b>aaaa</i> bb", 82)]
    public void The_Line_May_Break_After_The_Floats_It_Begins_With(string content, int width) =>
        Assert.Equal(width, Lay("50px", $"<div style='width:min-content'>{content}</div>").Size.Width, 1);

    /// <summary>
    /// An indent of less than nothing makes the box narrower, but no narrower than the longest piece. The first line goes on in that
    /// width, too, for as long as its text is left of the box. The next text is on another line, though it may be in the same place.
    /// </summary>
    [Theory]
    [InlineData("-20px", "<div style='display:inline-block'>aaaa bbbb</div>", "52x16")]
    [InlineData("-50px", "<div style='display:inline-block'>aaaa bbbb</div>", "32x16")]
    [InlineData("-50px", "<div style='float:left;padding:0px 10px'>aaaa bbbb</div>", "52x16")]
    [InlineData("-50px", "<div style='float:left'>aaaa b</div>", "0x16")]
    [InlineData("-50px", "<div style='float:left'><b style='padding-right:7px'>aa</b></div>", "0x16")]
    [InlineData("-50px", "<div style='float:left'><b>aaaa</b> b</div>", "8x16")]
    [InlineData("-50px", "<div style='float:left'>aaaaaaaaa bb</div>", "46x16")]
    [InlineData("-50px", "<div style='width:min-content'>a b c d e f gg h i j</div>", "16x112")]
    [InlineData("-50px", "<div style='width:min-content;white-space:pre-wrap'>aaaa  b</div>", "8x16")]
    [InlineData("-50px", "<div style='float:left;white-space:nowrap'>aa bb cccc</div>", "30x16")]
    [InlineData("-50px", "<div style='float:left'>aaaa<br>bb</div>", "16x32")]
    [InlineData("-50px", "<div style='float:left'><b style='float:left;width:8px;text-indent:0'>x</b>aaaa</div>", "32x16")]
    // Text is taken out of sight like this, behind an icon.
    [InlineData("-9999px", "<div style='float:left;padding:0px 10px'>Follow us</div>", "20x16")]
    public void An_Indent_Of_Less_Than_Nothing_Makes_It_Narrower(string indent, string markup, string size) => AssertSize(size, indent, markup);

    /// <summary>
    /// A percentage is one of the width that is being measured, and counts for nothing. The line is indented by one of the width that
    /// comes of it all the same.
    /// </summary>
    [Theory]
    [InlineData("10%", "72x32", 7.2)]
    [InlineData("calc(10% + 20px)", "92x32", 29.2)]
    public void A_Percentage_Counts_For_Nothing_And_Is_One_Of_The_Width_Then(string indent, string size, double left)
    {
        var box = Lay(indent, "<div style='float:left'>aaaa bbbb</div>");

        Assert.Equal(size, Size(box));
        Assert.Equal(left, MarkupBoxes.WordsIn(box).First().Left - box.ClientLeft, 1);
    }

    /// <summary>
    /// The cells of a table have a first line each, and a caption has one. But an indent from around a <c>&lt;table&gt;</c> is not for
    /// what is in it: browsers' default style has <c>text-indent</c> start anew there, unlike in another box with
    /// <c>display: table</c>. The text in the cells was indented, and the second one ran out of the table.
    /// </summary>
    [Theory]
    [InlineData("div", "", "122 66", "50 172")]
    [InlineData("table", "", "72 16", "0 72")]
    [InlineData("table", "text-indent:30px", "102 46", "30 132")]
    public void Cells_Have_The_Indent_Unless_It_Is_From_Around_A_Table_Element(string tag, string style, string widths, string lefts)
    {
        var box = Lay("50px", $"<div style='float:left'><{tag} style='display:table;{style}'><p style='display:table-row'>"
            + $"<b style='display:table-cell'>aaaa bbbb</b><b style='display:table-cell'>cc</b></p></{tag}></div>");
        var words = MarkupBoxes.WordsIn(box).ToArray();

        Assert.Equal(widths, string.Join(" ", MarkupBoxes.FindAll(box, "b").Select(cell => LayoutTestPage.Rounded(cell.Size.Width))));
        Assert.Equal(lefts, string.Join(" ", new[] { words[0], words[2] }.Select(word => LayoutTestPage.Rounded(word.Left - box.ClientLeft))));
        Assert.Equal(16, box.ActualBottom - box.Location.Y, 1);
    }

    [Theory]
    [InlineData("aaaaaaaa", "114x32")]
    [InlineData("aa", "66x32")]
    public void A_Caption_Has_A_First_Line(string caption, string size) => AssertSize(size, "50px",
        $"<div style='display:table'><b style='display:table-caption'>{caption}</b><b style='display:table-cell'>c</b></div>");

    /// <summary>
    /// Nor is it for what is in a form control. The text of a button in a paragraph with an indent of 50px was at the right of the
    /// button. The size is that of the button in Chromium, which does not size the others by their text.
    /// </summary>
    [Theory]
    [InlineData("button")]
    [InlineData("input")]
    [InlineData("select")]
    [InlineData("textarea")]
    public void An_Indent_From_Around_A_Form_Control_Is_Not_For_What_Is_In_It(string tag)
    {
        var page = new LayoutTestPage("400px");
        var control = MarkupBoxes.Find(MarkupBoxes.Add(page.Block,
            $"<section style='display:block;text-indent:50px'><{tag} style='display:inline-block'>aaaa bbbb</{tag}></section>"), tag);
        page.Layout();

        Assert.Equal("72x16", Size(control));
        Assert.Equal(0, MarkupBoxes.WordsIn(control).First().Left - control.ClientLeft, 1);
    }

    /// <summary>A copy of a table takes all of its style over, its indent as well, as where it is split across columns.</summary>
    [Fact]
    public void A_Copy_Of_A_Table_Keeps_Its_Indent()
    {
        var table = LayoutTestPage.Tagged(new LayoutTestPage("400px").Block, "table", "text-indent:30px");
        var copy = LayoutTestPage.Tagged(table.ParentBox!, "table", "");
        copy.InheritStyle(table, everything: true);

        Assert.Equal("30px", copy.TextIndent);
    }

    /// <summary>
    /// The texts that are loose in a flex container are items with a first line each, also where nothing is between them but a box
    /// out of the flow.
    /// </summary>
    [Theory]
    [InlineData("row", 164)]
    [InlineData("column", 98)]
    public void Each_Text_In_A_Flex_Container_Has_A_First_Line(string direction, int width)
    {
        var page = new LayoutTestPage("400px");
        var box = MarkupBoxes.Add(page.Block, $"<div style='float:left;display:flex;flex-direction:{direction};text-indent:50px'></div>");
        LayoutTestPage.Words(CssBoxHelper.CreateBlock(box, box.BaseUrl), "aa");
        LayoutTestPage.Styled(box, "position:absolute");
        LayoutTestPage.Words(CssBoxHelper.CreateBlock(box, box.BaseUrl), " bbbbbb");
        page.Layout();

        Assert.Equal(width, box.Size.Width, 1);
    }

    private static void AssertSize(string expected, string indent, string markup) => Assert.Equal(expected, Size(Lay(indent, markup)));

    /// <summary>
    /// Lays <paramref name="markup"/> out in a block 400px wide with an indent, twice, and returns the box of the first <c>div</c> in it.
    /// </summary>
    private static CssBox Lay(string indent, string markup)
    {
        var page = new LayoutTestPage("400px");
        page.Block.TextIndent = indent;
        MarkupBoxes.Add(page.Block, markup);
        var box = MarkupBoxes.InDocumentOrder(page.Block).Skip(1).First(b => b.HtmlTag?.Name == "div");

        page.Layout();
        string size = Size(box);
        page.Layout();
        Assert.Equal("again: " + size, "again: " + Size(box));
        return box;
    }

    private static string Size(CssBox box) =>
        $"{LayoutTestPage.Rounded(box.Size.Width)}x{LayoutTestPage.Rounded(box.ActualBottom - box.Location.Y)}";
}
