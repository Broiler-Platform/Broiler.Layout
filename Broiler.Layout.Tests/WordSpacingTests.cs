using static Broiler.Layout.Tests.InlineTestBlock;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Text 3 §8.1: <c>word-spacing</c> is added to the width of each space of an element, and is inherited.
/// </summary>
/// <remarks>
/// It was not inherited, and an element's text is in a box of its own, so it did nothing to the spaces in a
/// text. Those between two elements were too wide, by 17.5px with <c>word-spacing: 10px</c>, and a negative
/// one widened them as well. Each number is how far a word starts from the left of a 300px block, measured in
/// Chromium 159 in a font like the one here, whose characters are 8px wide at 16px.
/// </remarks>
public sealed class WordSpacingTests
{
    [Theory]
    [InlineData("10px", "0 34 68 102 136")]
    [InlineData("1px", "0 25 50 75 100")]
    [InlineData("-4px", "0 20 40 60 80")]
    [InlineData(".25em", "0 28 56 84 112")]
    [InlineData("50%", "0 32 64 96 128")]
    [InlineData("0", "0 24 48 72 96")]
    [InlineData("normal", "0 24 48 72 96")]
    public void Each_Space_Is_As_Much_Wider(string spacing, string lefts) =>
        AssertLefts(lefts, "aa bb <b>cc dd</b> ee", "word-spacing:" + spacing, 300);

    /// <summary>
    /// The element inherits the 4px that <c>.25em</c> comes to in the block's font, not a quarter of its own,
    /// 8px: its space is 16 + 4px wide.
    /// </summary>
    [Fact]
    public void An_Element_Inherits_The_Length() =>
        AssertLefts("0 28 56 108 152", "aa bb <b style='font-size:32px'>cc dd</b> ee", "word-spacing:.25em", 300);

    [Fact]
    public void An_Element_Can_Set_It_Back() =>
        AssertLefts("0 34 68 92 126", "aa bb <b style='word-spacing:normal'>cc dd</b> ee", "word-spacing:10px", 300);

    /// <summary>A box as wide as its content is wide enough for it: "aa bb" takes 16 + 8 + 10 + 16px.</summary>
    [Fact]
    public void A_Box_As_Wide_As_Its_Content_Has_Room_For_It()
    {
        var block = new InlineTestBlock("<u style='display:inline-block'>aa bb</u>", "word-spacing:10px", 300);

        Assert.Equal(50, block.RectangleOf("u").Width, 0.1);
        Assert.Single(block.Element("u").LineBoxes);
    }
}
