using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A line starts where the line above it ends, and no further down, when vertical alignment makes that one taller (CSS 2.1
/// §9.4.2, §10.8.1).
/// </summary>
/// <remarks>
/// <para>
/// What <c>vertical-align</c> raises above the top of its line moves the line down until it starts there. The lines after it
/// moved as far, even where the flow had left the room for that already. It puts a 24px inline-block at the top of its line,
/// and begins the next line below it, 24px down. Aligned <c>bottom</c>, the inline-block then stands on the bottom of the
/// text, and reaches 8px above the line's top. The line moved 8px down for it, and so did the next one, away from it.
/// </para>
/// <para>
/// Every place here is Chromium 159's in a font of the same metrics: a character is 8px wide, and a line 16px tall. The blocks
/// are 500px wide.
/// </para>
/// </remarks>
public sealed class LineBelowTallerLineTests
{
    /// <summary>
    /// The second line starts below the inline-block on the first. It was 32px, 64px, 27.2px and 51.2px down below the first
    /// four; an inline-block aligned <c>top</c> moves nothing.
    /// </summary>
    [Theory]
    [InlineData("height:24px;vertical-align:bottom", 24)]
    [InlineData("height:40px;vertical-align:bottom", 40)]
    [InlineData("height:24px;vertical-align:middle", 24)]
    [InlineData("height:40px;vertical-align:middle", 40)]
    [InlineData("height:40px;vertical-align:top", 40)]
    public void The_Next_Line_Starts_Where_The_Taller_One_Ends(string box, double top)
    {
        var block = Lay($"<b style='display:inline-block;width:20px;{box}'></b> text beside a box that is taller than its line goes on below it");

        Assert.Equal(top, Top(block, "below"), 1);
        Assert.Equal(top + 16, block.Size.Height, 1);
    }

    /// <summary>
    /// Nor does it add up over the lines: after two lines of 24px, the third starts 48px down. It was 64px down, and the
    /// second 32px.
    /// </summary>
    [Fact]
    public void Each_Line_Starts_Where_The_One_Above_It_Ends()
    {
        const string Box = "<b style='display:inline-block;width:20px;height:24px;vertical-align:bottom'></b>";
        var block = Lay($"{Box} text on three lines, of which the first two have a box at their {Box} bottom, and the last one has none, "
            + "but it is below the others");

        Assert.Equal(24 + 8, Top(block, "bottom,"), 1); // The text is at the bottom of its line.
        Assert.Equal(48, Top(block, "others"), 1);
        Assert.Equal(64, block.Size.Height, 1);
    }

    private static CssBox Lay(string content)
    {
        var page = new LayoutTestPage("500px");
        var block = MarkupBoxes.Add(page.Block, $"<div>{content}</div>");
        page.Layout();
        return block;
    }

    /// <summary>How far down <paramref name="block"/> its last <paramref name="word"/> is.</summary>
    private static double Top(CssBox block, string word) =>
        MarkupBoxes.WordsIn(block).Last(w => w.Text == word).Top - block.ClientTop;
}
