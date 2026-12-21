using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A percentage <c>line-height</c> is a percentage of the box's font size.
/// </summary>
/// <remarks>
/// CSS2.1 §10.8.1. It was taken of the box's own height, as that stood when the line height was
/// first read. That is before the box has a height, so it came to 0 and the lines were as tall as
/// their words. The font here is 16px, and each block holds three words, each on a line of its own.
/// The places are those Chromium gives.
/// </remarks>
public sealed class PercentageLineHeightTests
{
    private readonly LayoutTestPage _page = new("60px");

    /// <summary>
    /// The lines are the percentage of 16px apart, and the block after them starts below the third.
    /// At 150% and at 200% the lines were 16px apart too.
    /// </summary>
    [Theory]
    [InlineData("150%", 24)]
    [InlineData("200%", 32)]
    [InlineData("100%", 16)] // a control: right before too, by the words' own height
    [InlineData("1.5", 24)]  // a control
    [InlineData("24px", 24)] // a control
    public void Lines_Are_A_Percentage_Of_The_Font_Size_Apart(string lineHeight, double expected)
    {
        var words = ThreeLines(lineHeight);
        var next = Box(_page.Root, box => box.Height = "10px");
        _page.Layout();

        AssertApart(expected, words);
        Assert.Equal(3 * expected, next.Location.Y, 1);
    }

    /// <summary>
    /// A box with a set height has the same lines, also laid out again, when that height is known
    /// from the start.
    /// </summary>
    [Theory]
    [InlineData("100px")]
    [InlineData("40px")]
    public void The_Height_Of_The_Box_Does_Not_Matter(string height)
    {
        _page.Block.Height = height;
        var words = ThreeLines("150%");

        _page.Layout();
        AssertApart(24, words);

        _page.Layout();
        AssertApart(24, words);
    }

    /// <summary>
    /// <c>rlh</c> is the root's line height: at 150% of 16px, a box <c>2rlh</c> tall is 48px. It was
    /// twice 150% of the root's own height.
    /// </summary>
    [Fact]
    public void Root_Line_Height_Units_Go_By_The_Root_Font_Size()
    {
        _page.Root.LineHeight = "150%";
        var box = Box(_page.Block, b => b.Height = "2rlh");
        _page.Layout();

        Assert.Equal(48, box.ActualBottom - box.Location.Y, 1);
    }

    private List<CssRect> ThreeLines(string lineHeight)
    {
        _page.Block.LineHeight = lineHeight;
        return Words(_page.Block, "aaaa bbbb cccc").Words;
    }

    private static void AssertApart(double expected, List<CssRect> words)
    {
        Assert.Equal(expected, words[1].Top - words[0].Top, 1);
        Assert.Equal(expected, words[2].Top - words[1].Top, 1);
    }
}
