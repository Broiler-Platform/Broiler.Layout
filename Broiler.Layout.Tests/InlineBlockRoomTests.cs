using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// An inline-block with no width has the width of the whole block for its room (CSS 2.1 §10.3.9 with §10.3.5), whatever is
/// on its line before it and beside it, and goes to the next line where it does not fit on this one.
/// </summary>
/// <remarks>
/// <para>
/// It had what was left of its line. The second of two inline-blocks of 152px in a 300px block was squeezed into 140px, on two
/// lines, beside the first one, where browsers put it below the first, as wide as its text.
/// </para>
/// <para>
/// Every place and size here is the one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px
/// wide and a line 16px tall. A box is written as in <c>40,16 152x16</c>: how far its border box is from the left and the top
/// of the block's content, and how wide and tall it is.
/// </para>
/// </remarks>
public sealed class InlineBlockRoomTests
{
    /// <summary>An inline-block 152px wide on one line, which wraps and is not indented, whatever the text around it is.</summary>
    private const string Box = "<b style='display:inline-block;white-space:normal;text-indent:0'>aaaa bbbb cccc dddd</b>";

    /// <summary>An inline-block that has a width, 152px.</summary>
    private const string SizedBox = "<b style='display:inline-block;text-indent:0;width:152px'>aaaa</b>";

    [Theory]
    [InlineData("width:300px", $"{Box} {Box}", "0,0 152x16 | 0,16 152x16")]
    [InlineData("width:180px", $"word {Box}", "0,16 152x16")]
    [InlineData("width:180px", $"word{Box}", "0,16 152x16")]
    [InlineData("width:180px", $"{Box}{Box}", "0,0 152x16 | 0,16 152x16")]
    [InlineData("width:180px", $"word <u>{Box}</u>", "0,16 152x16")]
    [InlineData("width:180px", $"word<u style='padding-left:10px'> {Box}</u>", "0,16 152x16")]
    [InlineData("width:180px", $"word<br>{Box}", "0,16 152x16")]
    public void A_Box_That_Does_Not_Fit_Goes_To_The_Next_Line_As_Wide_As_Its_Content(string style, string markup, string expected) =>
        AssertPlaces(expected, style, markup);

    /// <summary>One wider than the block wraps its content at the block's edge, and there only.</summary>
    [Theory]
    [InlineData("width:120px", $"word {Box}", "0,16 120x32")]
    [InlineData("width:120px", $"word {Box} end", "0,16 120x32")]
    [InlineData("width:120px", $"{Box}", "0,0 120x32")]
    [InlineData("width:200px;padding:0 10px", $"word {Box} {Box}", "40,0 152x16 | 0,16 152x16")]
    public void A_Box_Is_As_Wide_As_The_Block_At_Most(string style, string markup, string expected) =>
        AssertPlaces(expected, style, markup);

    /// <summary>The room is less by the box's own margins, borders and padding, and its limits hold as before.</summary>
    [Theory]
    [InlineData("width:200px", "margin:0 5px;padding:0 4px;border:1px solid", "5,16 162x18")]
    [InlineData("width:150px", "margin:0 5px;padding:0 4px;border:1px solid", "5,16 140x34")]
    [InlineData("width:120px", "margin-right:-20px", "0,16 140x32")]
    [InlineData("width:180px", "margin-left:-20px", "20,0 152x16")]
    [InlineData("width:180px", "max-width:100px", "40,0 100x32")]
    [InlineData("width:180px", "min-width:170px", "0,16 170x16")]
    public void Its_Own_Edges_And_Limits_Count(string style, string boxStyle, string expected) =>
        AssertPlaces(expected, style, $"word <b style='display:inline-block;{boxStyle}'>aaaa bbbb cccc dddd</b>");

    /// <summary>
    /// CSS 2.1 §9.5: the floats narrow the line and not the box's room. A line too narrow for the box goes down past them.
    /// </summary>
    [Theory]
    [InlineData("width:300px", $"<i style='float:left;width:150px;height:30px'></i>{Box}", "0,30 152x16")]
    [InlineData("width:300px", $"<i style='float:right;width:150px;height:30px'></i>{Box}", "0,30 152x16")]
    [InlineData("width:120px", $"<i style='float:left;width:40px;height:30px'></i>{Box}", "0,30 120x32")]
    [InlineData("width:300px", $"<i style='float:left;width:120px;height:50px'></i>word {Box}", "120,16 152x16")]
    [InlineData("width:300px", $"<i style='float:left;width:160px;height:70px'></i>word {Box}", "0,70 152x16")]
    [InlineData("width:300px", $"<i style='float:left;width:140px;height:50px'></i>{Box} {Box}", "140,0 152x16 | 140,16 152x16")]
    [InlineData("width:300px", $"<i style='float:left;width:80px;height:30px'></i><i style='float:right;width:80px;height:50px'></i>word {Box}", "0,30 152x16")]
    [InlineData("width:300px", $"word {Box}<i style='float:left;width:80px;height:30px'></i>", "120,0 152x16")]
    public void Floats_Beside_The_Line_Do_Not_Narrow_The_Box(string style, string markup, string expected) =>
        AssertPlaces(expected, style, markup);

    /// <summary>
    /// CSS Text 3 §5.1: where the line may not break before the box, it overflows the line, as wide as elsewhere. Whether it
    /// may is for what holds both the box and what is before it.
    /// </summary>
    [Theory]
    [InlineData("width:300px;white-space:nowrap", $"{Box} {Box}", "0,0 152x16 | 160,0 152x16")]
    [InlineData("width:180px;white-space:nowrap", $"word {Box}", "40,0 152x16")]
    [InlineData("width:120px;white-space:nowrap", $"word {Box}", "40,0 120x32")]
    [InlineData("width:180px;white-space:pre", $"word {Box}", "40,0 152x16")]
    [InlineData("width:180px", $"<u style='white-space:nowrap'>word {Box}</u>", "40,0 152x16")]
    [InlineData("width:180px", $"word <u style='white-space:nowrap'>{Box}</u>", "0,16 152x16")]
    [InlineData("width:180px;white-space:nowrap", $"<u style='white-space:normal'>word {Box}</u>", "0,16 152x16")]
    public void A_Box_Overflows_A_Line_That_Does_Not_Wrap(string style, string markup, string expected) =>
        AssertPlaces(expected, style, markup);

    /// <summary>
    /// A block whose lines do not wrap keeps the first one beside the floats, however wide the box is: it is the block's
    /// <c>white-space</c> that says so. A box with a width of its own went below them, too.
    /// </summary>
    [Theory]
    [InlineData("width:300px;white-space:nowrap", $"<i style='float:left;width:150px;height:30px'></i>{Box}", "150,0 152x16")]
    [InlineData("width:300px;white-space:nowrap", $"<i style='float:left;width:150px;height:30px'></i>{SizedBox}", "150,0 152x16")]
    [InlineData("width:300px;white-space:pre", $"<i style='float:right;width:150px;height:30px'></i>{Box}", "0,0 152x16")]
    [InlineData("width:300px;white-space:nowrap", $"<i style='float:left;width:150px;height:30px'></i>word {Box}", "190,0 152x16")]
    [InlineData("width:300px;white-space:nowrap", $"<i style='float:left;width:150px;height:30px'></i><u style='white-space:normal'>{Box}</u>", "150,0 152x16")]
    [InlineData("width:300px", $"<i style='float:left;width:150px;height:30px'></i><u style='white-space:nowrap'>{Box}</u>", "0,30 152x16")]
    public void A_Line_That_Does_Not_Wrap_Stays_Beside_The_Floats(string style, string markup, string expected) =>
        AssertPlaces(expected, style, markup);

    /// <summary>
    /// CSS Text 3 §5.1: a line does not break before the first thing on it. What is no content only moves the box along:
    /// <c>text-indent</c>, the left edges of the inline boxes it is in, and an empty inline box before it. A box with a width of
    /// its own was put at the line's edge without them.
    /// </summary>
    [Theory]
    [InlineData("width:180px;text-indent:50px", Box, "50,0 152x16")]
    [InlineData("width:180px;text-indent:50px", SizedBox, "50,0 152x16")]
    [InlineData("width:120px;text-indent:50px", Box, "50,0 120x32")]
    [InlineData("width:120px;text-indent:-20px", Box, "-20,0 120x32")]
    [InlineData("width:180px;text-indent:50px", $"w {Box}", "0,16 152x16")]
    [InlineData("width:180px;text-indent:-40px", $"word {Box}", "0,0 152x16")]
    [InlineData("width:160px", $"<u style='padding-left:20px'>{Box}</u>", "20,0 152x16")]
    [InlineData("width:160px", $"<u style='padding-left:20px'>{SizedBox}</u>", "20,0 152x16")]
    [InlineData("width:160px", $"<u style='padding-left:10px'></u>{Box}", "10,0 152x16")]
    [InlineData("width:300px;text-indent:20px", $"<i style='float:left;width:150px;height:30px'></i>{Box}", "20,30 152x16")]
    [InlineData("width:300px", $"<i style='float:left;width:150px;height:30px'></i><u style='padding-left:20px'>{Box}</u>", "20,30 152x16")]
    public void The_First_Box_On_A_Line_Stays_On_It(string style, string markup, string expected) =>
        AssertPlaces(expected, style, markup);

    /// <summary>
    /// What is at the left edge of the line is content all the same: a box that takes no room, such as one that centres the next
    /// one vertically, and text that a negative margin or indent takes back there. The box went over it, on the same line.
    /// </summary>
    [Theory]
    [InlineData("width:100px", $"<i style='display:inline-block;vertical-align:top'></i>{SizedBox}", "0,16 152x16")]
    [InlineData("width:100px", $"<i style='display:inline-block;vertical-align:top;height:60px;margin-right:-4px'></i>{SizedBox}", "0,60 152x16")]
    [InlineData("width:100px", $"<u style='margin-right:-32px'>aaaa</u>{SizedBox}", "0,16 152x16")]
    [InlineData("width:100px;text-indent:-32px", $"aaaa{SizedBox}", "0,16 152x16")]
    public void A_Box_Is_Not_The_First_After_What_Is_At_The_Edge(string style, string markup, string expected) =>
        AssertPlaces(expected, style, markup);

    /// <summary>
    /// The inline boxes that open with the box begin the next line with it (CSS Text 3 §5), and their left edges are before it
    /// there. <paramref name="expectedLink"/> is where the first <c>u</c> is on each line. A box with a width of its own was at
    /// the line's edge, and the link's padding was gone.
    /// </summary>
    [Theory]
    [InlineData("width:180px", $"word <u style='padding-left:20px'>{Box}</u>", "20,16 152x16", "0,16 172x16")]
    [InlineData("width:180px", $"word <u style='padding-left:20px'>{SizedBox}</u>", "20,16 152x16", "0,16 172x16")]
    [InlineData("width:180px", $"word <u style='padding-left:10px'><u style='padding-left:5px'>{Box}</u></u>", "15,16 152x16", "0,16 167x16")]
    [InlineData("width:300px", $"<i style='float:left;width:130px;height:50px'></i>word <u style='padding-left:20px'>{Box}</u>", "20,50 152x16", "0,50 172x16")]
    [InlineData("width:180px", $"word <u style='padding-left:10px'>x {Box}</u>", "0,16 152x16", "40,0 18x16 | 0,16 152x16")]
    [InlineData("width:180px", $"word <u style='padding-left:10px'></u>{Box}", "0,16 152x16", "32,0 10x16")]
    public void The_Inline_Boxes_That_Open_With_The_Box_Go_Along(string style, string markup, string expected, string expectedLink)
    {
        var block = Layout(style, markup);

        Assert.Equal(expected, Places(block));
        Assert.Equal(expectedLink, string.Join(" | ", MarkupBoxes.Find(block, "u").Rectangles.Values.Select(piece => Place(block, piece))));
    }

    /// <summary>
    /// "aaaa bbbb " is 80px wide, and the space at its end is past the edge of a 77px block. An inline box that opens there goes
    /// along all the same, but not where white space or an empty inline box in it comes before the line breaks.
    /// </summary>
    [Theory]
    [InlineData("<u style='padding-left:6px'>{0}</u>", "6,16 64x16")]
    [InlineData("<u style='padding-left:6px'><u style='padding-left:3px'>{0}</u></u>", "9,16 64x16")]
    [InlineData("<u style='margin-left:-6px'>{0}</u>", "-6,16 64x16")]
    [InlineData("<u style='padding-left:6px'> {0}</u>", "0,16 64x16")]
    [InlineData("<u style='padding-left:6px'><u></u>{0}</u>", "0,16 64x16")]
    [InlineData("<u style='padding-left:6px'><u></u><u style='padding-left:3px'>{0}</u></u>", "3,16 64x16")]
    public void The_White_Space_Before_Them_May_Reach_Past_The_Line(string link, string expected) =>
        AssertPlaces(expected, "width:77px", "aaaa bbbb " + string.Format(link, "<b style='display:inline-block'>cccccccc</b>"));

    /// <summary>
    /// A positioned box in the inline box that opens there goes along too, whether an inline-block or text comes after it. Both
    /// were 0px in, without the link's padding.
    /// </summary>
    [Theory]
    [InlineData("<b style='display:inline-block'>cccccccc</b>")]
    [InlineData("cccccccc")]
    public void So_Does_A_Positioned_Box_In_Them(string content)
    {
        var block = Layout("width:77px", $"aaaa bbbb <u style='padding-left:6px'><s style='position:absolute'>x</s>{content}</u>");
        var word = MarkupBoxes.WordsIn(block).Single(word => word.Text == "cccccccc");

        Assert.Equal("6,16 8x16", Place(block, MarkupBoxes.Find(block, "s").Bounds));
        Assert.Equal((6, 16), (word.Left - block.ClientLeft, word.Top - block.ClientTop));
    }

    /// <summary>The other boxes that are placed on a line whole have the same room.</summary>
    [Theory]
    [InlineData("inline-flex")]
    [InlineData("inline-grid")]
    [InlineData("inline-table")]
    public void So_Do_Inline_Flex_Grid_And_Table_Boxes(string display)
    {
        string box = $"<b style='display:{display};white-space:normal'><div>aaaa bbbb cccc dddd</div></b>";

        AssertPlaces("0,16 152x16", "width:180px", $"word {box}");
        AssertPlaces("40,0 152x16", "width:180px;white-space:nowrap", $"word {box}");
        AssertPlaces("0,30 152x16", "width:300px", $"<i style='float:left;width:150px;height:30px'></i>{box}");
    }

    /// <summary>
    /// An item of a flex column is laid out as an inline-block too, each on a line of its own, and an indent of the column's text
    /// is none of its business: the first item was 50px narrower for it.
    /// </summary>
    [Theory]
    [InlineData("width:180px", "0,0 152x16 | 0,16 32x16")]
    [InlineData("width:120px", "0,0 120x32 | 0,32 32x16")]
    public void An_Item_Of_A_Column_Has_The_Whole_Column(string style, string expected) =>
        AssertPlaces(expected, $"display:flex;flex-direction:column;align-items:flex-start;text-indent:50px;{style}",
            "<b style='display:block;text-indent:0'>aaaa bbbb cccc dddd</b><b style='display:block;text-indent:0'>aaaa</b>");

    /// <summary>
    /// CSS Writing Modes 4 §7.3: the lines of a box of vertical text run down the page. Their room is the height of the block, or
    /// of the view, which is 768px tall, and what has to fit on the line is the box as it is once it is turned.
    /// </summary>
    [Theory]
    [InlineData("width:180px", "aaaa bbbb cccc dddd", "40,0 16x152")]
    [InlineData("width:60px", "aaaa bbbb cccc dddd", "40,0 16x152")]
    [InlineData("width:180px;height:100px", "aaaa bbbb cccc dddd", "40,0 32x100")]
    [InlineData("width:60px", "<div>aaaa</div><div>bbbb</div>", "0,16 32x32")]
    [InlineData("width:180px", "aaaa bbbb", "40,0 16x72")]
    public void Vertical_Text_Has_The_Height_There_Is(string style, string content, string expected) =>
        AssertPlaces(expected, style, $"word <b style='display:inline-block;writing-mode:vertical-rl;vertical-align:top'>{content}</b>");

    /// <summary>
    /// Controls, which were right with what is left of the line for room, too: lines on which every box fits, and a box with a
    /// width that goes to the next line.
    /// </summary>
    [Theory]
    [InlineData("width:320px", $"{Box} {Box}", "0,0 152x16 | 160,0 152x16")]
    [InlineData("width:200px", $"word {Box}", "40,0 152x16")]
    [InlineData("width:200px", $"<u style='padding-left:20px'>{Box}</u>", "20,0 152x16")]
    [InlineData("width:210px;text-indent:50px", Box, "50,0 152x16")]
    [InlineData("width:300px", $"<i style='float:left;width:140px;height:30px'></i>{Box}", "140,0 152x16")]
    [InlineData("width:200px;white-space:nowrap", $"word {Box}", "40,0 152x16")]
    [InlineData("width:180px", $"word {SizedBox}", "0,16 152x16")]
    [InlineData("width:180px", "word <b style='display:inline-block'>aaaa</b> <b style='display:inline-block'>bbbb cccc</b>", "40,0 32x16 | 80,0 72x16")]
    public void Control_Boxes_That_Fit_Stay_Where_They_Were(string style, string markup, string expected) =>
        AssertPlaces(expected, style, markup);

    private static void AssertPlaces(string expected, string style, string markup) => Assert.Equal(expected, Places(Layout(style, markup)));

    /// <summary>Lays a block out with the declarations of <paramref name="style"/> and the boxes of <paramref name="markup"/>, twice.</summary>
    private static CssBox Layout(string style, string markup)
    {
        var page = new LayoutTestPage("600px");
        var block = MarkupBoxes.Add(page.Block, $"<div style='{style}'>{markup}</div>");
        page.Layout();
        string first = Places(block);
        page.Layout();

        Assert.Equal(first, Places(block));
        return block;
    }

    /// <summary>The place and size of each <c>b</c> in <paramref name="block"/>.</summary>
    private static string Places(CssBox block) => string.Join(" | ", MarkupBoxes.FindAll(block, "b").Select(box => Place(block, box.Bounds)));

    private static string Place(CssBox block, System.Drawing.RectangleF box) =>
        $"{LayoutTestPage.Rounded(box.X - block.ClientLeft)},{LayoutTestPage.Rounded(box.Y - block.ClientTop)} "
        + $"{LayoutTestPage.Rounded(box.Width)}x{LayoutTestPage.Rounded(box.Height)}";
}
