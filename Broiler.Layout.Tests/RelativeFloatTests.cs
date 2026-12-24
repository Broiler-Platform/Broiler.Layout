using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A relative offset moves a float, and nothing around it (CSS 2.1 §9.4.3): lines, floats and blocks go beside it
/// and below it where it was placed, and so it is with a float in a box that has an offset.
/// </summary>
/// <remarks>
/// <para>
/// They went by where the offset had moved the float: after one of 60×20px at the left with <c>top: 5px</c>, the
/// second line of 20px began beside it, 60px in, and a block with <c>clear</c> began 25px down.
/// </para>
/// <para>
/// In the contents <c>[L60x20;top:5px]</c> is a float of 60×20px at the left with <c>position: relative</c> and
/// that offset, and <c>[R60x20]</c> one at the right. Each case has the places of the words from the left, those of
/// each line apart by a bar and those of each box by two, and of the block and the boxes in it, each as
/// <c>left,top,width,height</c>. The block is 151px wide and its lines are 20px tall, in a font whose characters
/// are 8px wide. The numbers are those of Chromium 159 for the same markup, but where a test says otherwise. Every
/// page is laid out twice, and is the same both times.
/// </para>
/// </remarks>
public sealed class RelativeFloatTests
{
    /// <summary>
    /// In the last two, "aaaa" does not fit beside the float, and its line goes below it, 20px down. It went where
    /// the float ended with its offset, 25px or 15px down, and the block was as much taller or shorter.
    /// </summary>
    [Theory]
    [InlineData("[L60x20;top:5px]aa bb cc dd ee ff", "60 84 108 132 | 0 24", "0,0,151,40 0,5,60,20")]
    [InlineData("[L60x20;top:30px]aa bb cc dd ee ff", "60 84 108 132 | 0 24", "0,0,151,40 0,30,60,20")]
    [InlineData("[L60x20;left:10px]aa bb cc dd ee ff", "60 84 108 132 | 0 24", "0,0,151,40 10,0,60,20")]
    [InlineData("[L60x20;left:-10px]aa bb cc dd ee ff", "60 84 108 132 | 0 24", "0,0,151,40 -10,0,60,20")]
    [InlineData("[L60x20;right:10px;bottom:-5px]aa bb cc dd ee ff", "60 84 108 132 | 0 24", "0,0,151,40 -10,5,60,20")]
    [InlineData("[L60x20;top:0.3em]aa bb cc dd ee ff", "60 84 108 132 | 0 24", "0,0,151,40 0,4.8,60,20")]
    [InlineData("[L60x20;left:50%]aa bb cc dd ee ff", "60 84 108 132 | 0 24", "0,0,151,40 75.5,0,60,20")]
    [InlineData("[L60x12;margin:4px 6px 4px 2px;top:5px]aa bb cc dd ee ff", "68 92 116 | 0 24 48", "0,0,151,40 2,9,60,12")]
    [InlineData("[R60x20;top:5px]aa bb cc dd ee ff gg hh ii jj", "0 24 48 72 | 0 24 48 72 96 120", "0,0,151,40 91,5,60,20")]
    [InlineData("[R60x20;right:10px]aa bb cc dd ee ff", "0 24 48 72 | 0 24", "0,0,151,40 81,0,60,20")]
    [InlineData("[R60x20;right:-10px]aa bb cc ddd ee ff", "0 24 48 | 0 32 56", "0,0,151,40 101,0,60,20")]
    [InlineData("[L60x20;top:5px][R40x40;left:-7px;top:-5px]aa bb cc dd ee ff gg hh", "60 84 | 0 24 48 72 | 0 24", "0,0,151,60 0,5,60,20 104,-5,40,40")]
    [InlineData("aa bb cc dd ee ff gg [L60x40;top:-20px]hh ii jj kk", "0 24 48 72 96 120 | 60 84 108 132 | 60", "0,0,151,60 0,0,60,40")]
    [InlineData("[L60x40;top:-50px]<p style='display:block'>aa bb cc dd ee ff gg</p>", "60 84 108 132 | 60 84 108", "0,0,151,40 0,-50,60,40 0,0,151,40")]
    [InlineData("[L130x20;top:5px]aaaa bb", "0 40", "0,0,151,40 0,5,130,20")]
    [InlineData("[L130x20;top:-5px]aaaa bb", "0 40", "0,0,151,40 0,-5,130,20")]
    public void Lines_Go_By_Where_The_Float_Was_Placed(string content, string lefts, string boxes) => AssertPage(content, lefts, boxes);

    /// <summary>
    /// The last line of right-aligned text is below the float, and is aligned in the whole width of the block. The
    /// first one is left out: lines do not go by a float at their right yet when they are aligned.
    /// </summary>
    [Fact]
    public void A_Line_Below_The_Float_Is_Aligned_In_The_Whole_Width() =>
        Assert.EndsWith(" | 111 135", Page("[R60x20;top:5px]aa bb cc dd ee ff", "text-align:right").Lefts);

    /// <summary>
    /// Another float goes beside this one where they fit by where it was placed, and otherwise below it, and no
    /// higher than there. In the first case it was 5px down, and in the second 70px in. In the fourth it is shorter than
    /// the offset, in the fifth it stands where the offset moves the first one away from, and in the sixth there is a
    /// block before both.
    /// </summary>
    [Theory]
    [InlineData("[L60x20;top:5px][L40x20]aa bb cc dd ee ff", "100 124 | 0 24 48 72", "0,0,151,40 0,5,60,20 60,0,40,20")]
    [InlineData("[L60x20;left:10px][L40x20]aa bb cc dd ee ff", "100 124 | 0 24 48 72", "0,0,151,40 10,0,60,20 60,0,40,20")]
    [InlineData("[L60x20;top:5px][R40x20]aa bb", "60 84", "0,0,151,20 0,5,60,20 111,0,40,20")]
    [InlineData("[L60x20;top:8px][L40x5]", "", "0,0,151,0 0,8,60,20 60,0,40,5")]
    [InlineData("[L60x20;top:-25px][L40x20]", "", "0,0,151,0 0,-25,60,20 60,0,40,20")]
    [InlineData("<p style='display:block;height:10px'/>[L60x20;top:5px][L40x20]", "", "0,0,151,10 0,0,151,10 0,15,60,20 60,10,40,20")]
    [InlineData("[L60x20;top:5px][L120x20]", "", "0,0,151,0 0,5,60,20 0,20,120,20")]
    [InlineData("[L60x20;top:-5px][L120x20]", "", "0,0,151,0 0,-5,60,20 0,20,120,20")]
    [InlineData("[L60x20;margin-bottom:6px;top:5px][L120x20]", "", "0,0,151,0 0,5,60,20 0,26,120,20")]
    [InlineData("[R60x20;right:10px][L85x20]", "", "0,0,151,0 81,0,60,20 0,0,85,20")]
    [InlineData("[R60x20;right:-10px][L95x20]", "", "0,0,151,0 101,0,60,20 0,20,95,20")]
    [InlineData("[R60x20;right:10px][R60x20]", "", "0,0,151,0 81,0,60,20 31,0,60,20")]
    [InlineData("[L60x20;left:10px][R85x20]", "", "0,0,151,0 10,0,60,20 66,0,85,20")]
    [InlineData("[L60x20;top:5px;left:9px][L40x20;top:-7px;left:3px][L50x20]", "", "0,0,151,0 9,5,60,20 63,-7,40,20 100,0,50,20")]
    [InlineData("[L60x20;top:5px][L30x10;clear:left]", "", "0,0,151,0 0,5,60,20 0,20,30,10")]
    [InlineData("[R60x20;top:-5px][R30x10;clear:both]", "", "0,0,151,0 91,-5,60,20 121,20,30,10")]
    public void Floats_Go_By_Where_The_Float_Was_Placed(string content, string lefts, string boxes) => AssertPage(content, lefts, boxes);

    /// <summary>
    /// A box that establishes a formatting context is as wide as the room beside the float, or goes below it where
    /// that is too narrow for it.
    /// </summary>
    [Theory]
    [InlineData("[L60x20;left:10px]<p style='display:block;overflow:hidden'>aa bb cc dd ee</p>", "60 84 108 132 | 60", "0,0,151,40 10,0,60,20 60,0,91,40")]
    [InlineData("[R60x20;right:10px]<p style='display:block;overflow:hidden'>aa bb cc dd ee</p>", "0 24 48 72 | 0", "0,0,151,40 81,0,60,20 0,0,91,40")]
    [InlineData("[L60x20;top:5px]<p style='display:block;overflow:hidden;width:120px'>aa</p>", "0", "0,0,151,40 0,5,60,20 0,20,120,20")]
    [InlineData("[L60x20;top:-5px]<p style='display:flow-root;width:120px'>aa</p>", "0", "0,0,151,40 0,-5,60,20 0,20,120,20")]
    [InlineData("[L60x20;left:10px]<p style='display:flow-root;width:85px'>aa</p>", "60", "0,0,151,20 10,0,60,20 60,0,85,20")]
    [InlineData("[L60x20;top:5px]<p style='display:table;width:120px;height:20px'/>", "", "0,0,151,40 0,5,60,20 0,20,120,20")]
    public void Blocks_Go_By_Where_The_Float_Was_Placed(string content, string lefts, string boxes) => AssertPage(content, lefts, boxes);

    /// <summary>
    /// A block with <c>clear</c> begins where the float ends without its offset, whether the float has a height of
    /// its own or that of its text.
    /// </summary>
    [Theory]
    [InlineData("[L60x20;top:5px]<p style='display:block;clear:left'>aa</p>", "0", "0,0,151,40 0,5,60,20 0,20,151,20")]
    [InlineData("[R60x20;top:-5px]<p style='display:block;clear:both'>aa</p>", "0", "0,0,151,40 91,-5,60,20 0,20,151,20")]
    [InlineData("[L60x20;height:auto;top:5px]aa</s><p style='display:block;clear:left'>bb</p>", "0 || 0", "0,0,151,40 0,5,60,20 0,20,151,20")]
    [InlineData("[L60x20;height:auto;top:-5px]aa</s><p style='display:block;clear:left'>bb</p>", "0 || 0", "0,0,151,40 0,-5,60,20 0,20,151,20")]
    public void A_Cleared_Block_Goes_By_Where_The_Float_Was_Placed(string content, string lefts, string boxes) => AssertPage(content, lefts, boxes);

    /// <summary>
    /// A box that contains its floats (§10.6.7) is as tall as they are without their offsets. The first was 25px tall.
    /// </summary>
    [Theory]
    [InlineData("<p style='display:block;overflow:hidden'>[L60x20;top:5px]</p>", "", "0,0,151,20 0,0,151,20 0,5,60,20")]
    [InlineData("<p style='display:block;overflow:hidden'>[L60x20;top:-5px]</p>", "", "0,0,151,20 0,0,151,20 0,-5,60,20")]
    [InlineData("<p style='display:block;overflow:hidden'>[L60x30;top:5px]aa</p>", "60", "0,0,151,30 0,0,151,30 0,5,60,30")]
    [InlineData("<p style='display:block;overflow:hidden'><q style='display:block'>[L60x20;top:5px]</q></p>", "", "0,0,151,20 0,0,151,20 0,0,151,0 0,5,60,20")]
    [InlineData("<p style='display:inline-block;vertical-align:top;width:90px'>[L60x30;top:5px]aa</p>", "60", "0,0,151,30 0,0,90,30 0,5,60,30")]
    [InlineData("<p style='display:inline-block;vertical-align:top;width:90px'>[L60x30;top:5px]<q style='display:block;height:10px'/></p>", "", "0,0,151,30 0,0,90,30 0,5,60,30 0,0,90,10")]
    [InlineData("<p style='display:flex'><q style='display:block'>[L60x30;top:5px]</q></p>", "", "0,0,151,30 0,0,151,30 0,0,60,30 0,5,60,30")]
    public void A_Box_Is_As_Tall_As_The_Floats_In_It_Where_They_Were_Placed(string content, string lefts, string boxes) => AssertPage(content, lefts, boxes);

    /// <summary>
    /// A float is moved with the block it is in once that is laid out: after the lines in the block, which are
    /// beside it, and before what comes after the block, which goes by where it was. The words in the second block
    /// were 70px in, and it was a line taller.
    /// </summary>
    [Theory]
    [InlineData(Moved + "[L60x50]aa bb</p><q style='display:block'>cc dd ee ff gg hh ii jj kk ll</q>", "70 94 || 60 84 108 132 | 60 84 108 132 | 0 24", "0,0,151,80 10,7,151,20 10,7,60,50 0,20,151,60")]
    [InlineData(Moved + "[L60x50;left:4px;top:3px]aa bb</p><q style='display:block'>cc dd ee ff gg</q>", "70 94 || 60 84 108 132 | 60", "0,0,151,60 10,7,151,20 14,10,60,50 0,20,151,40")]
    [InlineData(Moved + "<u style='display:block;position:relative;left:-30px'>[L60x50]aa bb</u></p><q style='display:block'>cc dd ee ff gg</q>", "40 64 || 60 84 108 132 | 60", "0,0,151,60 10,7,151,20 -20,7,151,20 -20,7,60,50 0,20,151,40")]
    [InlineData(Moved + "[R60x30]aa</p><q style='display:block'>bb cc dd eee ff gg hh</q>", "10 || 0 24 48 | 0 32 56 80", "0,0,151,60 10,7,151,20 101,7,60,30 0,20,151,40")]
    [InlineData(Moved + "[L60x30]aa</p>[L40x20]", "70", "0,0,151,20 10,7,151,20 10,7,60,30 60,20,40,20")]
    [InlineData(Moved + "[L60x30]aa</p><q style='display:block;overflow:hidden'>bb</q>", "70 || 60", "0,0,151,40 10,7,151,20 10,7,60,30 60,20,91,20")]
    [InlineData(Moved + "[L60x30]aa</p><q style='display:block;clear:both'>bb</q>", "70 || 0", "0,0,151,50 10,7,151,20 10,7,60,30 0,30,151,20")]
    [InlineData("<u style='display:block;overflow:hidden'>" + Moved + "[L60x30]aa</p></u>", "70", "0,0,151,30 0,0,151,30 10,7,151,20 10,7,60,30")]
    public void What_Comes_After_A_Moved_Block_Goes_By_Where_The_Float_In_It_Was_Placed(string content, string lefts, string boxes) => AssertPage(content, lefts, boxes);

    /// <summary>
    /// A block that holds nothing but floats has no height, and its offset does not give the block around it one.
    /// What came after that block began 7px down.
    /// </summary>
    [Theory]
    [InlineData("<u style='display:block'>" + Moved + "[L60x20]</p></u><q style='display:block'>aa bb cc dd ee ff</q>", "60 84 108 132 | 0 24", "0,0,151,40 0,0,151,0 10,7,151,0 10,7,60,20 0,0,151,40")]
    [InlineData("<u style='display:block;padding-bottom:1px'>" + Moved + "[L60x20]</p></u>", "", "0,0,151,1 0,0,151,1 10,7,151,0 10,7,60,20")]
    [InlineData("[L10x10]<u style='display:block;padding-bottom:1px'><p style='display:block;clear:left;position:relative;top:7px'>[L60x20]</p></u>", "", "0,0,151,11 0,0,10,10 0,0,151,11 0,17,151,0 0,17,60,20")]
    public void A_Moved_Block_Of_Nothing_But_Floats_Has_No_Height(string content, string lefts, string boxes) => AssertPage(content, lefts, boxes);

    /// <summary>
    /// A float in an inline box with an offset is moved with that, too, once the lines of the block are laid out.
    /// </summary>
    [Theory]
    [InlineData("aa <b style='position:relative;left:10px;top:7px'>bb [L60x20]cc</b> dd ee ff gg hh", "60 94 118 132 | 0 24 48 72", "0,0,151,40 10,7,60,20")]
    [InlineData("aa <b style='position:relative;left:10px;top:7px'>bb [L60x20;left:3px;top:4px]cc</b> dd ee ff gg hh", "60 94 118 132 | 0 24 48 72", "0,0,151,40 13,11,60,20")]
    [InlineData("<p style='display:block'>aa <b style='position:relative;left:10px;top:7px'>bb[L60x50]</b></p><q style='display:block'>cc dd ee ff gg hh ii jj kk ll</q>", "60 94 || 60 84 108 132 | 60 84 108 132 | 0 24", "0,0,151,80 0,0,151,20 10,7,60,50 0,20,151,60")]
    public void A_Float_In_A_Moved_Inline_Box_Keeps_Its_Room(string content, string lefts, string boxes) => AssertPage(content, lefts, boxes);

    /// <summary>
    /// The place is kept, not worked out from the offset, so what touches the float without the offset does not
    /// overlap it by a rounding error. In 32 bits, <c>2.3 + 20 - 2.3</c> is 0.8 millionths less than 20: worked out like
    /// that, the block after the first one would begin that far above the end of the float, and so beside it. In the
    /// last two, a margin that collapses through the top of the block around the float moves both, when the float has
    /// its offset already.
    /// </summary>
    [Theory]
    [InlineData("<p style='display:block;position:relative;top:2.3px'>[L60x20]aa</p><q style='display:block;overflow:hidden'>bb</q>", "60 || 0", "0,0,151,40 0,2.3,151,20 0,2.3,60,20 0,20,151,20")]
    [InlineData("<p style='display:block;position:relative;top:-3.2px'/>[R60x0]<q style='display:block;overflow:hidden'>bb</q>", "0", "0,0,151,20 0,-3.2,151,0 91,0,60,0 0,0,151,20")]
    [InlineData("<u style='display:flow-root'><q style='display:block'>[L60x20;top:4.8px]<p style='display:block;margin-top:16px'>aa bb cc dd ee ff</p></q></u>", "60 84 108 132 | 0 24", "0,0,151,56 0,0,151,56 0,16,151,40 0,20.8,60,20 0,16,151,40")]
    [InlineData("<u style='display:flow-root'><q style='display:block'>[L60x20;top:100.3px]<p style='display:block;margin-top:40px'>aa bb cc dd ee ff</p></q></u>", "60 84 108 132 | 0 24", "0,0,151,80 0,0,151,80 0,40,151,40 0,140.3,60,20 0,40,151,40")]
    public void An_Offset_Leaves_No_Rounding_Error(string content, string lefts, string boxes) => AssertPage(content, lefts, boxes);

    /// <summary>
    /// What a box holds is aligned in its height by where it was placed, with its offset or without: a float and its
    /// text, a block, an inline-block and what is in one. In the first cell the float was 46px down. The one without a
    /// height of its own is as tall as the float, which stays at its top. The last float is laid out three times to
    /// find the line it goes on, and its text has its offset once still. These are laid out once: again, text in a cell
    /// moves up, whatever offset it has.
    /// </summary>
    [Theory]
    [InlineData(Cell + "height:100px;vertical-align:middle'>[L60x20;top:12px]</q></u>", "", "0,0,151,100 0,0,60,100 0,0,60,100 0,52,60,20")]
    [InlineData(Cell + "height:100px;vertical-align:bottom'>[L60x20;top:-12px]</q></u>", "", "0,0,151,100 0,0,60,100 0,0,60,100 0,68,60,20")]
    [InlineData(Cell + "height:100px;vertical-align:middle'>[L60x20;height:auto;top:12px]aa</s></q></u>", "0", "0,0,151,100 0,0,60,100 0,0,60,100 0,52,60,20")]
    [InlineData(Cell + "height:100px;vertical-align:middle'><p style='display:block;position:relative;top:12px'>[L60x50]aa</p></q></u>", "60", "0,0,151,100 0,0,76,100 0,0,76,100 0,37,76,20 0,37,60,50")]
    [InlineData(Cell + "height:100px;vertical-align:middle'><p style='display:inline-block;vertical-align:top;width:60px;height:20px;position:relative;top:12px'/></q></u>", "", "0,0,151,100 0,0,60,100 0,0,60,100 0,52,60,20")]
    [InlineData(Cell + "height:100px;width:100px;vertical-align:middle;text-align:center'><p style='display:inline-block;vertical-align:top;width:60px;height:20px'>[L60x20;top:12px]</p></q></u>", "", "0,0,151,100 0,0,100,100 0,0,100,100 20,40,60,20 20,52,60,20")]
    [InlineData(Cell + "vertical-align:middle'>[L60x20;top:-12px]</q></u>", "", "0,0,151,20 0,0,60,20 0,0,60,20 0,-12,60,20")]
    [InlineData(Cell + "height:100px;align-content:center'>[L60x20;top:12px]<p style='display:block;height:10px'/></q></u>", "", "0,0,151,100 0,0,60,100 0,0,60,100 0,52,60,20 0,40,60,10")]
    [InlineData("<u style='display:block;height:100px;align-content:center'>[L60x20;top:12px]<p style='display:block;height:10px'/></u>", "", "0,0,151,100 0,0,151,100 0,52,60,20 0,40,151,10")]
    [InlineData("<u style='display:block;height:100px;align-content:end'>[L60x20;top:-12px]<p style='display:block;height:10px'/></u>", "", "0,0,151,100 0,0,151,100 0,68,60,20 0,80,151,10")]
    [InlineData(Cell + "height:200px'/><q style='display:table-cell;width:90px;vertical-align:bottom'>[L40x20]aaaaaaaa[L50x20;height:auto;top:-9px]aaa aaa</s></q></u>", "0 || 0 | 0", "0,0,151,200 0,0,90,200 0,0,0,200 0,0,90,200 0,120,40,20 0,151,50,40")]
    public void Content_Is_Aligned_By_Where_It_Was_Placed(string content, string lefts, string boxes) => AssertPage(content, lefts, boxes, layouts: 1);

    /// <summary>
    /// What a cell with an offset holds is in the middle of it, where it was placed, and so 12px below that with its
    /// own. The table in the second case is taller than its row needs, which moves the cell.
    /// </summary>
    [Theory]
    [InlineData("<u style='display:table'><q style='display:table-cell;height:100px;vertical-align:middle;position:relative;top:9px'>[L60x20;top:12px]</q></u>")]
    [InlineData("<u style='display:table;height:100px'><q style='display:table-cell;vertical-align:middle;position:relative;top:9px'>[L60x20;top:12px]</q></u>")]
    public void Content_Is_In_The_Middle_Of_A_Moved_Cell(string content)
    {
        var page = Page(content);

        AssertInTheMiddle(page.Element("s"), page.Element("q"));
    }

    /// <summary>So it is in a cell that spans two rows, the second of them collapsed.</summary>
    [Fact]
    public void Content_Is_In_The_Middle_Of_A_Moved_Cell_That_Spans_Rows()
    {
        var page = new LayoutTestPage("151px");
        var table = Styled(page.Block, "display:table");
        var row = Styled(table, "display:table-row");
        var cell = new CssBox(row, new HtmlTag("td", false, new Dictionary<string, string> { ["rowspan"] = "2" }), new Uri("file:///cell.html"));
        Style(cell, "display:table-cell;align-content:center;position:relative;top:9px");
        var box = Styled(cell, "float:left;width:60px;height:20px;position:relative;top:12px");
        Styled(row, "display:table-cell;height:100px");
        Styled(Styled(table, "display:table-row;visibility:collapse"), "display:table-cell;height:10px");
        page.Layout();

        AssertInTheMiddle(box, cell);
    }

    /// <summary>
    /// A float at the right with vertical text has its place once the text is turned, and is moved from there. The
    /// offset to the left was lost. The first line just fits beside where the float was placed.
    /// </summary>
    [Theory]
    [InlineData("left:-10px", 121, 0)]
    [InlineData("right:7px;top:5px", 124, 5)]
    public void A_Float_With_Vertical_Text_Is_Moved_And_Keeps_Its_Room(string offset, double left, double top)
    {
        var page = Page($"[R60x20;width:auto;height:auto;writing-mode:vertical-rl;{offset}]aaaaa</s>bb cc dd ee ffff gg hh ii jj kk");

        Assert.Equal("0 24 48 72 96 | 0 24 48 72 96", page.Lefts);
        Assert.Equal((left, top, 20, 40), Rounded(page.Element("s")));
    }

    /// <summary>
    /// A box with a line clamp ends below the last line it keeps, wherever the block with that is moved to. It was
    /// 28px tall.
    /// </summary>
    [Fact]
    public void A_Line_Clamp_Ends_The_Box_Where_Its_Last_Line_Was_Placed()
    {
        var page = Page("<u style='display:block;line-clamp:2'><p style='display:block;position:relative;top:-12px'>"
            + "aa bb cc dd ee ff gg hh ii jj kk ll mm nn oo pp qq</p></u>");

        Assert.Equal((0, 0, 151, 40), Rounded(page.Element("u")));
        Assert.Equal((0, -12, 151, 40), Rounded(page.Element("p")));
    }

    /// <summary>A rule goes below the block before it where that was placed. It was 37px down.</summary>
    [Fact]
    public void A_Rule_Goes_By_Where_The_Block_Before_It_Was_Placed()
    {
        var page = new LayoutTestPage("151px");
        Styled(page.Block, "height:20px;position:relative;top:12px");
        var rule = new CssBoxHr(page.Block, new HtmlTag("hr", false, null), new Uri("file:///rule.html"));
        Style(rule, "margin:5px 0;height:4px");
        page.Layout();

        Assert.Equal(25, rule.Location.Y);
    }

    /// <summary>
    /// On pages 768px tall, a break puts the box at the top of the next page and its offset moves it from there, and
    /// a box that fits on its page or begins one stays, whatever its offset. A float that would be cut in a box that
    /// is not to be broken goes to the next page as it does without an offset, a pixel down, and what clears it goes
    /// below it there. These are not measured.
    /// </summary>
    [Theory]
    [InlineData("<p style='display:block;height:50px;break-after:page'/>[L60x20;top:12px]", 780)]
    [InlineData("<p style='display:block;height:768px;break-after:page'/>[L60x20;top:12px]", 780)]
    [InlineData("<p style='display:block;height:768px;break-after:page'/>[L60x20;float:none;top:12px]", 780)]
    [InlineData("<p style='display:block;height:758px'/>[L60x20;overflow:hidden;break-inside:avoid;top:12px]<q style='display:block;clear:both'/>", 780, 788.0)]
    [InlineData("<p style='display:block;height:746px'/>[L60x20;overflow:hidden;break-inside:avoid;top:12px]<q style='display:block;clear:both'/>", 758, 766.0)]
    [InlineData("<p style='display:block;height:758px'/>[L60x20;top:12px]<q style='display:block;clear:both'/>", 781, 789.0, "page-break-inside:avoid")]
    [InlineData("<p style='display:block;height:758px'/>[L60x20;top:-12px]<q style='display:block;clear:both'/>", 757, 789.0, "page-break-inside:avoid")]
    [InlineData("<p style='display:block;height:746px'/>[L60x20;top:12px]<q style='display:block;clear:both'/>", 758, 766.0, "page-break-inside:avoid")]
    public void Pages_Break_By_Where_The_Box_Was_Placed(string content, double top, double? cleared = null, string style = "")
    {
        var page = Page(content, style);

        Assert.Equal(top, page.Element("s").Location.Y, 0.01);

        if (cleared is { } below)
            Assert.Equal(below, page.Element("q").Location.Y, 0.01);
    }

    /// <summary>
    /// A row that would be cut goes to the next page as it does where its cell has no offset, a pixel down. With the
    /// offset up, the cell was still found to be cut there, and layout moved the row down again without end.
    /// </summary>
    [Theory(Timeout = 60000)]
    [InlineData("0px", 769)]
    [InlineData("12px", 781)]
    [InlineData("-12px", 757)]
    public void A_Row_Goes_To_The_Next_Page_By_Where_Its_Cell_Was_Placed(string offset, double top)
    {
        const string row = "<p style='display:table-row'><q style='display:table-cell;height:{0}px'/></p>";
        var page = Page($"<u style='display:table;page-break-inside:avoid'>{row.Replace("{0}", "400")}{row.Replace("{0}", "350")}"
            + $"<b style='display:table-row'><i style='display:table-cell;height:30px;position:relative;top:{offset}'/></b></u>");

        Assert.Equal(top, page.Element("i").Location.Y, 0.01);
    }

    /// <summary>A block that has an offset, and is 10px right of where it was placed and 7px below that.</summary>
    private const string Moved = "<p style='display:block;position:relative;left:10px;top:7px'>";

    private const string Cell = "<u style='display:table'><q style='display:table-cell;";

    private static void AssertPage(string content, string lefts, string boxes, int layouts = 2)
    {
        var page = Page(content);

        for (int layout = 1; layout <= layouts; layout++)
        {
            if (layout > 1)
                page.Layout();

            Assert.Equal(lefts, page.AllLefts);
            Assert.Equal(boxes, page.Boxes);
        }
    }

    /// <summary>The cell is moved 9px down, and the box, which it holds, 12px from its middle.</summary>
    private static void AssertInTheMiddle(CssBox box, CssBox cell)
    {
        Assert.Equal(9, cell.Location.Y, 0.01);
        Assert.Equal(cell.Location.Y + cell.Size.Height / 2 + 12, box.Location.Y + box.Size.Height / 2, 0.01);
    }

    private static (double Left, double Top, double Width, double Height) Rounded(CssBox box) =>
        (Math.Round(box.Location.X, 1), Math.Round(box.Location.Y, 1), Math.Round(box.Size.Width, 1), Math.Round(box.Size.Height, 1));

    /// <summary>A block that holds <paramref name="content"/>. A float with text in it is closed there by <c>&lt;/s&gt;</c>.</summary>
    private static InlineTestBlock Page(string content, string style = "") => new(
        Regex.Replace(content, @"\[([LR])(\d+)x(\d+)([^\]]*)\]([^<\[]*</s>)?", match =>
            $"<s style='display:block;float:{(match.Groups[1].Value == "L" ? "left" : "right")};position:relative;"
            + $"width:{match.Groups[2]}px;height:{match.Groups[3]}px{match.Groups[4]}'"
            + (match.Groups[5].Success ? ">" + match.Groups[5] : "/>")), style);
}
