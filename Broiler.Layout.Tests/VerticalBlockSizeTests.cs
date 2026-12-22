using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>The sizes of blocks with vertical lines, and how long the lines are on a page that is vertical as a whole.</summary>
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

    /// <summary>The lines were as long as the view is wide, and ran out of it at the bottom.</summary>
    [Theory]
    [InlineData("html")]
    [InlineData("body")]
    public void The_Lines_Of_A_Vertical_Page_Go_Down_To_The_Bottom_Of_The_View(string vertical)
    {
        _page.View = new SizeF(1024, 160);
        (CssBox html, CssBox body) = Page(vertical);
        CssBox text = Text(body, "vertical-rl", new string('字', 12));
        _page.Layout();

        // 160px less the margins, the border and the padding at the top and the bottom.
        Assert.Equal(vertical == "html" ? 160 : 160 - 20 - 30 - 2 - 8, vertical == "html" ? html.Size.Height : text.Size.Height);
        Assert.Equal(160 - 20 - 30, body.Size.Height);
        Assert.Equal(6 * 16, text.Boxes[0].Words.Where(word => word.Left == text.Boxes[0].Words[0].Left).Sum(word => word.Height));
    }

    /// <summary>Where a host lets the page be as high as it likes, its lines stay as long as the view is wide.</summary>
    [Fact]
    public void Without_A_Height_The_Lines_Are_As_Long_As_The_View_Is_Wide()
    {
        _page.View = new SizeF(1024, 99999);
        (CssBox html, _) = Page("html");
        _page.Layout();

        Assert.Equal(1024, html.Size.Height);
    }

    /// <summary>The boxes of a page, of which <c>html</c> or <c>body</c> makes it vertical, with insets on <c>body</c>.</summary>
    private (CssBox Html, CssBox Body) Page(string vertical)
    {
        CssBox html = Element(_page.Root, "html", box => box.WritingMode = vertical == "html" ? "vertical-rl" : "horizontal-tb");
        return (html, Element(html, "body", box =>
        {
            box.WritingMode = "vertical-rl";
            (box.MarginTop, box.MarginBottom) = vertical == "html" ? ("0", "0") : ("20px", "30px");
            (box.MarginLeft, box.MarginRight) = vertical == "html" ? ("20px", "30px") : ("0", "0");
            (box.BorderTopStyle, box.BorderTopWidth, box.PaddingBottom) = (CssConstants.Solid, "2px", "8px");
        }));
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
