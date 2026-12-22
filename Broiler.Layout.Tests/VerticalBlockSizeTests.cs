using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>The sizes of blocks with vertical lines.</summary>
/// <remarks>
/// A character is 8px wide on the test page, an em and a line are 16px. The text is two lines, of four and of two ideographs.
/// </remarks>
public sealed class VerticalBlockSizeTests
{
    private readonly LayoutTestPage _page = new("400px");

    /// <summary>A block with only a height was as wide as it was high, and one with only a width as high as it was wide.</summary>
    [Theory]
    [InlineData("vertical-rl", null, null, 32, 64)]
    [InlineData("vertical-rl", null, "120px", 32, 120)]
    [InlineData("vertical-lr", null, "120px", 32, 120)]
    [InlineData("vertical-rl", "100px", null, 100, 64)]
    [InlineData("vertical-rl", "100px", "120px", 100, 120)]
    [InlineData("vertical-rl", null, "32px", 48, 32)]
    public void A_Block_Without_A_Width_Is_As_Wide_As_Its_Lines_Need(string mode, string? width, string? height, float expectedWidth, float expectedHeight)
    {
        foreach (string? placement in new[] { null, CssConstants.InlineBlock, "float" })
        {
            CssBox block = Text(_page.Block, mode, "四文字行/二字", box =>
            {
                box.Width = width ?? CssConstants.Auto;
                box.Height = height ?? CssConstants.Auto;
                if (placement == "float")
                    box.Float = CssConstants.Left;
                else if (placement is not null)
                    box.Display = placement;
            });
            _page.Layout();

            Assert.Equal((placement, new SizeF(expectedWidth, expectedHeight)), (placement, block.Size));
        }
    }

    private static CssBox Element(CssBox parent, string name, Action<CssBox> style)
    {
        var box = new CssBox(parent, new HtmlTag(name, false, null), new Uri("file:///vertical-page.html")) { Display = CssConstants.Block };
        style(box);
        return box;
    }

    /// <summary>A block with a text, whose lines "/" separates.</summary>
    private static CssBox Text(CssBox parent, string mode, string text, Action<CssBox>? style = null)
    {
        CssBox block = LayoutTestPage.Box(parent, box =>
        {
            box.WritingMode = mode;
            style?.Invoke(box);
        });

        foreach (string line in text.Split('/'))
        {
            if (block.Boxes.Count > 0)
                Element(block, "br", box => box.WritingMode = mode);

            CssBox words = LayoutTestPage.Words(block, line);
            words.InheritStyle();
            words.Display = CssConstants.Inline;
            words.ParseToWords();
        }

        return block;
    }
}
