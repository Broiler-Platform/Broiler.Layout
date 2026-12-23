namespace Broiler.Layout.Tests;

/// <summary>
/// CSS 2.1 §9.5: a line that ends where a float starts, or starts where one ends, is not beside the float, and has the whole
/// width of its block.
/// </summary>
/// <remarks>
/// <para>
/// A box keeps its place in single precision, and a line in double. Of lines that are 18.4px tall the first ends at 18.4px,
/// and a float on the second starts at 18.3999996px: the first was taken to be beside it, by less than a millionth of a pixel.
/// So was a line below a float, where the float's height was rounded up.
/// </para>
/// <para>
/// <c>0-192</c> is where the words on a line start and end, from the left of a block 200px wide; lines are apart by a bar. All
/// of it is measured in Chromium 159 on the same markup, in a font like the one here: 8px a character.
/// </para>
/// </remarks>
public sealed class LineTouchingFloatTests
{
    /// <summary>
    /// The float comes after words that are on the second line, and is beside that one (§9.5.1, rule 7). The first broke
    /// after "cccc", with 112px of words, and before a left float it even started where the float ends, 60px in.
    /// </summary>
    [Theory]
    [InlineData("right", "0-192 | 0-112")]
    [InlineData("left", "0-192 | 60-172")]
    public void The_Line_Above_A_Float_Has_The_Whole_Width(string side, string lines) => AssertLines(lines,
        $"aaaa bbbb cccc dddd eeee ffff<div style='float:{side};width:60px;height:30px'></div> gggg hhhh");

    /// <summary>
    /// The float holds two lines, the first two here, and is as tall as the two beside it. The one below those broke after
    /// "eeee", as if it were beside the float too.
    /// </summary>
    [Fact]
    public void The_Line_Below_A_Float_Has_The_Whole_Width() => AssertLines(
        "140-196 | 140-180 | 0-72 | 0-128 | 0-184 | 0-32",
        "<div style='float:right;width:60px'>one two three</div>aaaa bbbb cccccccccccccccc dddd eeee ffffffff gggg hhhh");

    private static void AssertLines(string expected, string content) =>
        Assert.Equal(expected, MarkupBoxes.Lines($"<div style='line-height:18.4px'>{content}</div>", "200px"));
}
