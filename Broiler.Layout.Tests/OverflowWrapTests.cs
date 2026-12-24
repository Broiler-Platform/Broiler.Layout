using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// With <c>overflow-wrap: break-word</c> or <c>anywhere</c>, a word that does not fit on a line breaks where the line ends (CSS Text 3
/// §5.5), whatever elements it goes through.
/// </summary>
/// <remarks>
/// <para>
/// It was broken for the width of the block, in each text by itself: a word that goes on in a <c>b</c> or a link ran out of the
/// block, and one beside a float went below that.
/// </para>
/// <para>
/// The lines are those of Chromium 159 with the same markup in a font of the same metrics: a character is 8px wide, and a line 16px
/// tall. Each line is where it begins, from the left and the top of the block, and its text.
/// </para>
/// </remarks>
public sealed class OverflowWrapTests
{
    [Theory]
    [InlineData(21, "overflow-wrap:break-word", "mn abcd<b>efgh</b> op", "0,0 mn | 0,16 ab | 0,32 cd | 0,48 ef | 0,64 gh | 0,80 op")]
    [InlineData(45, "overflow-wrap:break-word", "mn abcd<b>efgh</b> op", "0,0 mn | 0,16 abcde | 0,32 fgh | 0,48 op")]
    [InlineData(37, "overflow-wrap:break-word", "mn abcd<b>efgh</b> op", "0,0 mn | 0,16 abcd | 0,32 efgh | 0,48 op")]
    [InlineData(29, "overflow-wrap:anywhere", "mn abcd<b>efgh</b> op", "0,0 mn | 0,16 abc | 0,32 def | 0,48 gh | 0,64 op")]
    [InlineData(29, "overflow-wrap:break-word", "<b>ab</b><i>cd</i><b>efgh</b>", "0,0 abc | 0,16 def | 0,32 gh")]
    [InlineData(45, "overflow-wrap:break-word", "mn ab<i style='display:none'>x</i>cdefgh op", "0,0 mn | 0,16 abcde | 0,32 fgh | 0,48 op")]
    [InlineData(37, "overflow-wrap:break-word", "ab<b>cdefghijkl</b>mn op", "0,0 abcd | 0,16 efgh | 0,32 ijkl | 0,48 mn | 0,64 op")]
    [InlineData(45, "overflow-wrap:break-word", "mn ab-cd<b>efghijkl</b> op", "0,0 mn | 0,16 ab- | 0,32 cdefg | 0,48 hijkl | 0,64 op")]
    [InlineData(45, "overflow-wrap:break-word;white-space:pre-wrap", "mn abcd<b>efgh</b> op", "0,0 mn | 0,16 abcde | 0,32 fgh | 0,48 op")]
    [InlineData(45, "overflow-wrap:break-word;text-align:right", "mn abcd<b>efgh</b> op", "29,0 mn | 5,16 abcde | 21,32 fgh | 29,48 op")]
    [InlineData(37, "overflow-wrap:break-word;text-indent:8px", "abcdef gh", "8,0 abc | 0,16 def | 0,32 gh")]
    public void The_Word_Breaks_Where_The_Line_Ends(int width, string style, string content, string lines) =>
        AssertLines(width, style, content, lines);

    /// <summary>What an element ends with after the word is on the line with the last character of it.</summary>
    [Theory]
    [InlineData(25, "overflow-wrap:break-word", "mn ab<b style='padding-right:8px'>cdef</b>gh op", "0,0 mn | 0,16 abc | 0,32 de | 0,48 f g | 0,64 h | 0,80 op")]
    [InlineData(37, "overflow-wrap:break-word", "mn abcd<b style='padding:0 4px'>efgh</b>ij op", "0,0 mn | 0,16 abcd | 4,32 efg | 0,48 h ij | 0,64 op")]
    [InlineData(37, "overflow-wrap:break-word", "mn <b style='margin-right:8px'><i>abcd</i></b>ef", "0,0 mn | 0,16 abc | 0,32 d ef")]
    [InlineData(29, "overflow-wrap:break-word", "ab<b style='padding-right:8px'>c</b>de fg", "0,0 ab | 0,16 c d | 0,32 e | 0,48 fg")]
    [InlineData(29, "overflow-wrap:break-word", "mn <b style='padding-right:16px'>cdef-</b>gh", "0,0 mn | 0,16 cde | 0,32 f | 0,48 - | 0,64 gh")]
    [InlineData(37, "overflow-wrap:break-word", "mn <b style='padding-right:16px'>cdef </b>gh", "0,0 mn | 0,16 cdef | 0,32 gh")]
    public void It_Leaves_Room_For_What_Ends_After_It(int width, string style, string content, string lines) =>
        AssertLines(width, style, content, lines);

    /// <summary>The same with a box that holds its text itself, as that of a <c>::before</c> can.</summary>
    [Fact]
    public void It_Leaves_Room_For_What_Its_Own_Box_Ends_With()
    {
        var page = Page(37, "overflow-wrap:break-word", "mn <b style='padding:0 4px'></b>ij", out var block);
        var box = MarkupBoxes.Find(block, "b");
        box.Text = "efgh".AsMemory();
        box.ParseToWords();
        page.Layout();
        Assert.Equal("0,0 mn | 4,16 efg | 0,32 h ij", MarkupBoxes.Lines(block));
    }

    /// <summary>Beside a float, the word breaks for the room there is. It goes below the float only if no character fits.</summary>
    [Theory]
    [InlineData(45, "overflow-wrap:break-word", "<i style='float:left;width:16px;height:20px'></i>mn abcdefgh op", "16,0 mn | 16,16 abc | 0,32 defgh | 0,48 op")]
    [InlineData(37, "overflow-wrap:break-word", "<i style='float:right;width:16px;height:40px'></i>mn abcd<b>efgh</b>ij op", "0,0 mn | 0,16 ab | 0,32 cd | 0,48 efgh | 0,64 ij | 0,80 op")]
    [InlineData(21, "overflow-wrap:break-word", "<i style='float:left;width:16px;height:20px'></i>ab cd", "0,20 ab | 0,36 cd")]
    public void It_Breaks_Beside_A_Float(int width, string style, string content, string lines) => AssertLines(width, style, content, lines);

    /// <summary>The text that a character is in says whether the line may break after it.</summary>
    [Theory]
    [InlineData(45, "overflow-wrap:break-word", "mn abcd<b style='overflow-wrap:normal'>efgh</b>ij op", "0,0 mn | 0,16 abcd | 0,32 efghi | 0,48 j op")]
    [InlineData(45, "overflow-wrap:break-word", "<b style='overflow-wrap:normal'>mn abcd</b>efgh op", "0,0 mn | 0,16 abcde | 0,32 fgh | 0,48 op")]
    [InlineData(45, "overflow-wrap:break-word", "mn abcd<b style='white-space:nowrap'>efgh</b>ij op", "0,0 mn | 0,16 abcd | 0,32 efghi | 0,48 j op")]
    [InlineData(45, "overflow-wrap:normal", "mn abcd<b style='overflow-wrap:break-word'>efgh</b>ij op", "0,0 mn | 0,16 abcde | 0,32 fghij | 0,48 op")]
    [InlineData(45, "overflow-wrap:break-word", "<b style='white-space:nowrap'>mn abcd<i style='white-space:normal'>efgh</i></b> op", "0,0 mn abcde | 0,16 fgh | 0,32 op")]
    public void Only_Some_Of_It_Can_Break(int width, string style, string content, string lines) => AssertLines(width, style, content, lines);

    /// <summary>Controls, which pass before and after.</summary>
    [Theory]
    [InlineData(45, "overflow-wrap:normal", "mn abcd<b>efgh</b> op", "0,0 mn | 0,16 abcdefgh | 0,32 op")]
    [InlineData(45, "overflow-wrap:break-word;white-space:nowrap", "mn abcd<b>efgh</b> op", "0,0 mn abcdefgh op")]
    [InlineData(69, "overflow-wrap:break-word", "mn abcd<b>efgh</b> op", "0,0 mn | 0,16 abcdefgh | 0,32 op")]
    [InlineData(93, "overflow-wrap:break-word", "mn abcd<b>efgh</b> op", "0,0 mn abcdefgh | 0,16 op")]
    [InlineData(37, "overflow-wrap:break-word", "mn abcdefgh op", "0,0 mn | 0,16 abcd | 0,32 efgh | 0,48 op")]
    public void It_Does_Not_Break_Where_It_Fits_Or_May_Not(int width, string style, string content, string lines) =>
        AssertLines(width, style, content, lines);

    /// <summary>In another width, the words break anew, also those that the line looks ahead to.</summary>
    [Theory]
    [InlineData("ab cd<b>efgh</b> ij", 21, 61)]
    [InlineData("ab cd<b>efgh</b> ij", 21, 69)]
    [InlineData("ab cd<b>efghkl</b>mn ij", 37, 85)]
    [InlineData("ab cd<b>efghijklmnopqr</b> st", 21, 69)]
    [InlineData("ab cd<b>efgh</b> ij", 85, 29)]
    public void Laid_Out_Again_They_Break_For_The_New_Width(string content, int first, int second)
    {
        var again = Page(first, "overflow-wrap:break-word", content, out var block);
        again.Layout();
        again.Block.Width = second + "px";
        again.Layout();

        var once = Page(second, "overflow-wrap:break-word", content, out var other);
        once.Layout();
        Assert.Equal(MarkupBoxes.Lines(other), MarkupBoxes.Lines(block));
    }

    /// <summary>
    /// A box that goes by its content is as wide as the whole word at least, as with <c>overflow-wrap: normal</c>, also once the word
    /// has been broken beside a float in it. As wide as the pieces, it would be narrower with each layout.
    /// </summary>
    [Fact]
    public void A_Broken_Word_Still_Counts_Whole_In_The_Width_Of_Its_Box()
    {
        var page = Page(40, "float:left;overflow-wrap:break-word", "<i style='float:left;width:16px;height:16px'></i>abcdefgh", out var block);

        for (int layout = 0; layout < 3; layout++)
        {
            page.Layout();
            Assert.Equal((64, "16,0 abcdef | 0,16 gh"), (Math.Round(block.Size.Width, 1), MarkupBoxes.Lines(block)));
        }
    }

    private static LayoutTestPage Page(int width, string style, string content, out CssBox block)
    {
        var page = new LayoutTestPage(width + "px");
        block = MarkupBoxes.Add(page.Block, $"<div style='{style}'>{content}</div>");
        return page;
    }

    private static void AssertLines(int width, string style, string content, string lines)
    {
        var page = Page(width, style, content, out var block);

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal(lines, MarkupBoxes.Lines(block));
        }
    }
}
