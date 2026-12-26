using System.Text.RegularExpressions;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// What is positioned in a link that is broken around a block is placed by the whole link, from the start of its first piece to the end of
/// its last one, in every layout. A badge in the block was placed by what comes before the block in the link, as the rest is laid
/// out after the block. In the next layout it went by where the rest had been in this one, too, and jumped.
/// </summary>
/// <remarks>
/// <para>
/// In the markup, a number is a box so wide on a line, 20px tall, <c>D</c> a block 40px tall with the badge in it, <c>E</c> one 15px tall
/// without, and <c>*</c> the badge, 10px wide and tall. The links have <c>position: relative</c>. They are broken as Broiler.HTML does it
/// (<see cref="BrokenMarkup"/>).
/// </para>
/// <para>
/// The places are Chromium 159's, in a block 400px wide, whose content starts 30px along and 7px down the page, with
/// <c>font-size: 0; line-height: 0</c>. The badge is there in each of three layouts.
/// </para>
/// </remarks>
public sealed class PositionedInBrokenLinkTests
{
    /// <summary>A badge in the block, by each of its insets, and with several blocks, lines and links.</summary>
    [Theory]
    [InlineData("<a>D60</a>70", "left:4px;top:3px", "34,10")]
    [InlineData("<a>D60</a>70", "right:0;top:0", "80,7")]
    [InlineData("<a>D60</a>70", "left:0;bottom:0", "30,57")]
    [InlineData("<a>D60</a>70", "left:50%;top:50%", "60,37")]
    [InlineData("<a>D60</a>70", "left:0;top:100%", "30,67")]
    [InlineData("40<a>D60</a>", "left:0;top:0", "70,27")]
    [InlineData("40<a>50D60</a>70", "left:0;top:0", "70,27")]
    [InlineData("40<a>50D60</a>70", "right:0;bottom:0", "80,77")]
    [InlineData("100<a>50D20</a>", "left:0;top:0", "130,27")]
    [InlineData("100<a>50D20</a>", "right:0;bottom:0", "120,77")]
    [InlineData("<a style='padding:4px 10px 6px'>D60</a>70", "left:0;top:0", "30,3")]
    [InlineData("<a style='padding:4px 10px 6px;border:3px solid'>D60</a>70", "right:0;bottom:0", "90,63")]
    [InlineData("<a style='left:7px;top:3px'>D60</a>70", "left:0;top:0", "37,10")]
    [InlineData("<a style='left:7px;top:3px'>50D60</a>70", "right:0;bottom:0", "87,80")]
    [InlineData("60<a>300 300D300 200</a>", "left:0;top:0", "90,27")]
    [InlineData("60<a>300 300D300 200</a>", "right:0;bottom:0", "220,117")]
    [InlineData("<a>E20D30E60</a>", "left:0;top:0", "30,7")]
    [InlineData("<a>E20D30E60</a>", "right:0;bottom:0", "80,127")]
    [InlineData("50<a>60<div style='height:40px;margin-bottom:-90px'>*</div>20</a>", "left:0;bottom:0", "80,17")]
    [InlineData("<b>20<a>D60</a>30</b>", "right:0;bottom:0", "80,77")]
    [InlineData("<b style='position:relative;left:5px'>20<a style='top:4px'>30D60</a>30</b>", "left:0;top:0", "55,31")]
    [InlineData("<a>E60</a>10<a>D50</a>", "left:0;top:0", "100,42")]
    public void A_Badge_In_The_Block_Is_Placed_By_The_Whole_Link(string markup, string insets, string place) =>
        AssertPlace(markup, insets, place);

    /// <summary>A badge in the text of the link, which was placed by the piece of the link that it is in.</summary>
    [Theory]
    [InlineData("<a>50E60*</a>70", "left:0;top:0", "30,27")]
    [InlineData("<a>50E*60</a>70", "right:0;top:0", "80,27")]
    [InlineData("<a>50*E60</a>70", "right:0;bottom:0", "80,52")]
    [InlineData("40<a style='left:7px;top:3px'>*50E60</a>", "left:0;bottom:0", "77,55")]
    public void So_Is_One_In_Its_Text(string markup, string insets, string place) => AssertPlace(markup, insets, place);

    /// <summary>From right to left, the link starts at its right side, and ends at its left one.</summary>
    [Theory]
    [InlineData("<a>D60</a>70", "left:0;top:0", "370,7")]
    [InlineData("40<a>50D60</a>70", "left:0;top:0", "370,27")]
    [InlineData("40<a>50D60</a>70", "right:0;bottom:0", "380,77")]
    [InlineData("40<a style='padding:0 10px 0 5px'>D60</a>70", "right:4px;top:3px", "376,30")]
    [InlineData("100<a>50D20</a>", "left:0;top:0", "330,27")]
    [InlineData("100<a>50D20</a>", "right:0;bottom:0", "320,77")]
    public void So_Is_One_From_Right_To_Left(string markup, string insets, string place) =>
        AssertPlace(markup, insets, place, "direction:rtl");

    /// <summary>
    /// A box around the link takes the badge along when it is moved to its place. The badge went by where the rest of the link had been
    /// before that, over 100px away. In a table cell it was not taken along.
    /// </summary>
    [Theory]
    [InlineData("<div style='display:flex;height:200px;align-items:center;justify-content:center'><div><a>D60</a>70</div></div>", "left:0;top:0", "165,77")]
    [InlineData("<div style='display:flex;height:200px;align-items:center;justify-content:center'><div><a>D60</a>70</div></div>", "right:0;bottom:0", "215,127")]
    [InlineData("<div style='display:flex;flex-direction:column;height:200px;align-items:flex-end;justify-content:flex-end'><div><a>D60</a>70</div></div>", "right:0;bottom:0", "350,197")]
    [InlineData("<div style='display:table'><div style='display:table-row'><div style='display:table-cell;height:200px;vertical-align:middle'><a>D60</a>70</div></div></div>", "left:0;top:0", "30,77")]
    [InlineData("<div style='position:relative;height:200px'><div style='position:absolute;right:0;bottom:0'><a>D60</a>70</div></div>", "left:0;top:0", "300,147")]
    [InlineData("<div style='position:relative;left:9px;top:4px'><a>D60</a>70</div>", "right:0;bottom:0", "89,61")]
    [InlineData("<div style='float:right'><a>D60</a>70</div>", "left:0;top:0", "300,7")]
    public void A_Badge_Moves_With_What_Is_Around_The_Link(string markup, string insets, string place) =>
        AssertPlace(markup, insets, place);

    /// <summary>
    /// Where it has no inset, the badge is in its place among what is around it, or where a flex container or a grid has it. What is around
    /// it can have moved in the meantime: with the relative offset of the link, or as the content of a table cell.
    /// </summary>
    [Theory]
    [InlineData("<a><div>30*30</div>60</a>", "", "60,7")]
    [InlineData("<a style='left:7px;top:3px'><div>30*</div>60</a>", "display:block", "37,30")]
    [InlineData("40<a style='left:7px;top:3px'>50E60*</a>", "bottom:0", "97,55")]
    [InlineData("<a><div style='display:flex;justify-content:flex-end;height:30px'>*</div>60</a>", "top:0", "420,7")]
    [InlineData("<a><div><div style='display:table'><div style='display:table-row'><div style='display:table-cell;height:80px;vertical-align:middle'>30*</div></div></div></div>60</a>", "left:0", "30,37")]
    [InlineData("<a><div style='display:grid;grid-template-columns:100px 100px;justify-items:end;height:30px'>*</div>60</a>", "top:0", "420,7")]
    [InlineData("<a><div style='display:flex;flex-direction:column;height:60px'>30*</div>60</a>", "", "30,7")]
    [InlineData("<a><div style='display:grid;height:50px;align-items:end'>*</div>60</a>", "", "30,47")]
    public void A_Badge_Without_Insets_Is_Where_It_Would_Be(string markup, string insets, string place) =>
        AssertPlace(markup, insets, place);

    /// <summary>
    /// Percentages of the badge are of the whole link, which is 80px wide and 60px tall here, and its text has all the room in that. It had
    /// the 20px before the block.
    /// </summary>
    [Theory]
    [InlineData("left:10%;top:0;width:50%;height:50%;padding:0 10%;margin:0 5%", "", "42,27,56,30")]
    [InlineData("left:0;top:0", "30 30 30", "30,27,80,40")]
    public void A_Badge_Has_The_Room_Of_The_Whole_Link(string style, string content, string place) =>
        AssertBoxes($"<a>20<div style='height:40px'><u style='position:absolute;{style}'>{content}</u></div>80</a>", place);

    /// <summary>
    /// The columns in a badge do not wait for a layout of the flex item that the badge is in, which has had its last one: the badge is as
    /// tall as the 50px that they give their item.
    /// </summary>
    [Fact]
    public void The_Columns_In_A_Badge_Are_Finished() => AssertBoxes(
        "<a><div style='display:flex;flex-direction:column'><div style='max-width:100px'>20<u style='position:absolute;left:0;top:0'>"
            + "<div style='display:flex;flex-direction:column'><div style='display:flex;flex-direction:column'>"
            + "<div style='flex-basis:50px'><div style='width:20px;height:10px'></div></div></div></div></u></div></div>60</a>",
        "30,7,20,50");

    private static void AssertPlace(string markup, string insets, string place, string style = "") => AssertBoxes(
        markup.Replace("D", "<div style='height:40px'>*</div>").Replace("E", "<div style='height:15px'></div>")
            .Replace("*", $"<u style='position:absolute;width:10px;height:10px;{insets}'></u>"),
        place + ",10,10", style);

    /// <summary>Asserts that the box of the <c>&lt;u&gt;</c> in <paramref name="markup"/> is <paramref name="expected"/> in three layouts.</summary>
    private static void AssertBoxes(string markup, string expected, string style = "")
    {
        var page = new LayoutTestPage("400px", scalesFont: true);
        LayoutTestPage.Style(page.Block, "padding:7px 0 0 30px;font-size:0;line-height:0;" + style);
        markup = Regex.Replace(markup, "<a(?: style='([^']*)')?>", "<a style='position:relative;$1'>");
        markup = Regex.Replace(markup, @"(?<=^|>[^<]*)\d+", "<i style='display:inline-block;width:$0px;height:20px'></i>");
        BrokenMarkup.Add(page.Block, markup);
        var badge = MarkupBoxes.Find(page.Block, "u");

        for (int layout = 1; layout <= 3; layout++)
        {
            page.Layout();
            Assert.Equal($"layout {layout}: {expected}", $"layout {layout}: {LayoutTestPage.Boxes(badge)}");
        }
    }
}
