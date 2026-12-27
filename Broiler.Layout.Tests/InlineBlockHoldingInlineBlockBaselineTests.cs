using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An inline-block whose last line holds another box that stands on the line whole, as a <c>&lt;label&gt;</c> holds a field,
/// stands on that line's baseline (CSS 2.1 §10.8.1).
/// </summary>
/// <remarks>
/// It stood on its bottom margin edge, and the line around it was higher by what the strut has below the baseline: a row of
/// labels with fields was 4px higher than in browsers. Words are 16px tall and 8px wide a letter, and stand on a baseline
/// 12.8px below their top.
/// </remarks>
public sealed class InlineBlockHoldingInlineBlockBaselineTests
{
    /// <param name="wordTop">Where the word beside it is.</param>
    /// <param name="height">How high the line around both is.</param>
    [Theory]
    // The text in the inner box is on the line that all of the text is on.
    [InlineData("inline-block", "", 0, 16)]
    [InlineData("inline-block", "padding:5px", 5, 26)]
    [InlineData("inline-flex", "padding:5px", 5, 26)]
    [InlineData("inline-block", "height:40px", 0, 40)]
    // It stands on its bottom edge, 12.8px below the top of the text, and the strut reaches 3.2px further down.
    [InlineData("inline-block", "height:40px;overflow:hidden", 27.2, 43.2)]
    // It has no part in where the baseline is, but in how high the line is.
    [InlineData("inline-block", "height:40px;vertical-align:top", 0, 40)]
    public void It_Stands_On_The_Line_With_That_Box(string display, string style, double wordTop, double height)
    {
        var page = new LayoutTestPage("320px");
        var outer = Inline(page.Block, CssConstants.InlineBlock, "");
        Words(outer, "a");
        Words(Inline(outer, display, style), "b");
        var beside = Words(page.Block, "c");
        page.Layout();

        Assert.Equal(wordTop, beside.Words[0].Top - page.Block.Location.Y, 1);
        Assert.Equal(height, page.Block.Size.Height, 1);
    }

    private static CssBox Inline(CssBox parent, string display, string style)
    {
        var box = Tagged(parent, "span", style);
        box.Display = display;
        return box;
    }
}
