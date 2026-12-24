using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A float among a block's text is laid out once, however often it is placed.
/// </summary>
/// <remarks>
/// <para>
/// The lines were laid out again beside the floats, and where the text before a float had moved, all of them were laid out
/// again with what they hold, up to eight times. The sixty floats of the paragraph here took 540 layouts, nine for each. In
/// floats that are nested in each other, that multiplied at every level: eight levels of a right and a left float with text
/// between them took 6,560 layouts for their 16 floats, and each further level three times as many.
/// </para>
/// <para>
/// Serialized, because the counts are <see cref="LayoutWorkTrace"/>'s, which is one for the process.
/// </para>
/// </remarks>
[Collection(nameof(FloatLayoutCountTests))]
[CollectionDefinition(nameof(FloatLayoutCountTests), DisableParallelization = true)]
public sealed class FloatLayoutCountTests
{
    private const string Right = "<div style='float:right;width:200px;height:20px'></div>";

    /// <summary>What vertical alignment makes its line taller by, after the flow, so that the lines are laid out again.</summary>
    private const string Low = "<b style='vertical-align:-10px'>low</b> ";

    /// <summary>
    /// In a paragraph with sixty floats, and with lines that are laid out again for the ones vertical alignment makes taller.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData(Low)]
    public void Each_Float_Of_A_Paragraph_Is_Laid_Out_Once(string between)
    {
        string content = string.Concat(Enumerable.Repeat(
            $"{Right}aaaaa bbbbb {between}ccccccc ddddddd<div style='float:left;width:280px;height:40px'>e</div> ffff ", 30));

        AssertLaidOutOnce(content, floats: 60);
    }

    /// <summary>
    /// And nested in each other, twelve levels and twice as many: each left float holds a right one, text, and the next.
    /// </summary>
    [Theory]
    [InlineData(12, "")]
    [InlineData(24, "")]
    [InlineData(12, Low)]
    [InlineData(24, Low)]
    public void Each_Of_Nested_Floats_Is_Laid_Out_Once(int depth, string between)
    {
        string content = "end";

        for (int level = 0; level < depth; level++)
            content = $"{Right}aaaaa bbbbb {between}ccccccc ddddddd<div style='float:left;width:280px'>{content}</div> eee";

        AssertLaidOutOnce(content, floats: 2 * depth);
    }

    /// <summary>
    /// A line feed that ends the text begins no line, and a float after it is below the line before. That is laid out once, and so
    /// is the block in the inline-block on it.
    /// </summary>
    [Fact]
    public void The_Line_Before_A_Float_After_The_Last_Line_Feed_Is_Laid_Out_Once() => AssertLaidOutOnce(
        $"<div style='white-space:pre'><s style='display:inline-block'><div>aa</div></s>\n{Right}</div>", floats: 1, others: 2);

    /// <summary>
    /// Lays <paramref name="content"/> out in a block, and asserts that each of the floats in it is laid out once, and so are
    /// the <paramref name="others"/>, the root, the block of the page and the one around the content.
    /// </summary>
    private static void AssertLaidOutOnce(string content, int floats, int others = 0)
    {
        // One endless page, as on a screen: a float that a page ends in is laid out again where it is moved to.
        var page = new LayoutTestPage("500px") { View = new SizeF(1024, 99999) };
        var block = MarkupBoxes.Add(page.Block, $"<div>{content}</div>");
        Assert.Equal(floats, Count(block));

        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;

        try
        {
            page.Layout();
            Assert.Equal(floats + others + 3, LayoutWorkTrace.Counts()[LayoutWorkTrace.Counters.BoxesLaidOut]);
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }

    private static int Count(CssBox box) => box.Boxes.Sum(child => Count(child) + (child.Float == CssConstants.None ? 0 : 1));
}
