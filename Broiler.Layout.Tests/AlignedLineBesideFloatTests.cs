using static Broiler.Layout.Tests.InlineTestBlock;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS 2.1 §9.5: a float shortens the lines beside it, so a line that is aligned to the right, or centred,
/// is aligned in the room beside the float.
/// </summary>
/// <remarks>
/// <para>
/// It was aligned in the width of its block, and drawn over a float at the right. Justified lines were right.
/// </para>
/// <para>
/// Each number is how far a word starts from the left of its block, measured in Chromium 159 on the same
/// content in a font like the one here, with 8px characters. Lines are apart by a bar. The blocks are 151px
/// wide, and the floats 30px unless a test says otherwise.
/// </para>
/// </remarks>
public sealed class AlignedLineBesideFloatTests
{
    private const string Text = "aa bb cc dddd ee fff ggg hhh";
    private const string RightToLeftText = "אא בב גג דדדד הה ווו זזז חחח";

    /// <summary>Only the first line is beside the float. It was 30px further right, and 15px where it is centred.</summary>
    [Theory]
    [InlineData(Text, "text-align:right", "17 41 65 89 | 39 63 95 127")]
    [InlineData(Text, "text-align:end", "17 41 65 89 | 39 63 95 127")]
    [InlineData(Text, "text-align:center", "8.5 32.5 56.5 80.5 | 19.5 43.5 75.5 107.5")]
    [InlineData(RightToLeftText, "direction:rtl", "105 81 57 17 | 135 103 71 39")]
    [InlineData(RightToLeftText, "direction:rtl;text-align:center", "96.5 72.5 48.5 8.5 | 115.5 83.5 51.5 19.5")]
    public void A_Line_Ends_At_A_Float_At_The_Right(string text, string style, string lefts) =>
        AssertLefts(lefts, Float("right") + text, style);

    /// <summary>Controls, which pass before and after: a float at the left, and lines that start there.</summary>
    [Theory]
    [InlineData("left", Text, "text-align:right", "47 71 95 119 | 39 63 95 127")]
    [InlineData("left", Text, "text-align:center", "38.5 62.5 86.5 110.5 | 19.5 43.5 75.5 107.5")]
    [InlineData("left", RightToLeftText, "direction:rtl", "135 111 87 47 | 135 103 71 39")]
    [InlineData("right", RightToLeftText, "direction:rtl;text-align:left", "88 64 40 0 | 96 64 32 0")]
    [InlineData("right", RightToLeftText, "direction:rtl;text-align:justify", "105 75.3 45.7 0 | 135 103 71 39")]
    public void Control_Lines_That_Were_Clear_Of_The_Float(string side, string text, string style, string lefts) =>
        AssertLefts(lefts, Float(side) + text, style);

    /// <summary>A line goes by the floats beside it alone: the third here is below both of them.</summary>
    [Fact]
    public void Each_Line_Goes_By_The_Floats_Beside_It() =>
        AssertLefts("38.5 62.5 86.5 | 0.5 40.5 64.5 96.5 | 63.5",
            Float("left", width: 20) + Float("right", height: 40) + Text, "text-align:center");

    /// <summary>A float among the text is beside the line it comes to, or the one after it where it has no room there.</summary>
    [Theory]
    [InlineData("aa *bb", "81 105")]
    [InlineData("aa bb cc dddd ee *fff ggg", "23 47 71 95 135 | 65 97")]
    public void A_Float_Among_The_Text_Shortens_Its_Line(string content, string lefts) =>
        AssertLefts(lefts, content.Replace("*", Float("right")), "text-align:right");

    /// <summary>The same goes for the boxes on a line.</summary>
    [Theory]
    [InlineData("right", 81)]
    [InlineData("center", 40.5)]
    public void An_Inline_Block_Ends_At_The_Float(string textAlign, double left)
    {
        var block = new InlineTestBlock(
            Float("right") + "<s style='display:inline-block;width:40px;height:10px'/>", "text-align:" + textAlign);

        Assert.Equal((left, 40.0), block.RectangleOf("s"));
        Assert.Equal(left, block.Element("s").Location.X - block.Block.ClientLeft);
    }

    /// <summary>
    /// What reaches past the end of a right-to-left line does so at its left, and the words start at the float:
    /// the spaces that <c>pre-wrap</c> keeps where the line wraps, or an empty box with 8px of padding on each
    /// side. The 15 characters here leave 1px of the 121px beside the float.
    /// </summary>
    [Theory]
    [InlineData("אא בב גג דדד הה וווו", "white-space:pre-wrap", "105 81 57 25 1 | 119")]
    [InlineData("אא בב גג דדד הה    וווו", "white-space:pre-wrap", "105 81 57 25 1 | 119")]
    [InlineData("אא בב גג דדד הה <b style='padding-left:8px;padding-right:8px'/>", "", "105 81 57 25 1")]
    public void A_Right_To_Left_Line_Starts_At_The_Float_Whatever_Reaches_Past_Its_End(string content, string style, string lefts) =>
        AssertLefts(lefts, Float("right") + content, "direction:rtl;" + style);

    private static string Float(string side, int width = 30, int height = 20) =>
        $"<u style='display:block;float:{side};width:{width}px;height:{height}px'/>";
}
