using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// Where the limits of an image or a canvas conflict, the minimum wins, and the other side follows from it by the ratio
/// (CSS2.1 §10.4), wherever the box is. <see cref="ReplacedBoxSizingTests"/> has more of the limits themselves.
/// </summary>
/// <remarks>
/// The maximum won where the natural size is larger than it: with <c>min-width: 120px; max-width: 60px</c>, a box that is
/// 100px by 50px by nature, as each one is here, was 60px by 30px, where browsers make it 120px by 60px. All sizes are
/// Chromium 159's.
/// </remarks>
public sealed class ReplacedLimitConflictTests
{
    private static readonly Uri BaseUrl = new("file:///replaced-limit-conflict.html");

    /// <summary>The style of a container, and of the box in it.</summary>
    private static readonly (string Container, string Style)[] Places =
    [
        ("", ""),
        ("", "display:block;"),
        ("", "float:left;"),
        ("position:relative", "position:absolute;left:5px;top:5px;"),
        ("display:flex;flex-direction:column;align-items:flex-start", ""),
        ("display:flex;align-items:flex-start", ""),
        ("display:grid;justify-items:start;align-items:start", ""),
    ];

    [Theory]
    [InlineData("min-width:120px;max-width:60px", 120, 60)]
    [InlineData("min-width:80px;max-width:60px", 80, 40)]
    [InlineData("min-height:120px;max-height:30px", 240, 120)]
    [InlineData("min-width:120px;max-width:60px;padding:10px", 140, 80)]
    [InlineData("min-width:120px;max-width:60px;padding:10px;box-sizing:border-box", 120, 70)]
    // Right before: the size is below both limits, or the width is stated.
    [InlineData("min-width:300px;max-width:200px", 300, 150)]
    [InlineData("width:90px;min-width:120px;max-width:60px", 120, 60)]
    public void The_Minimum_Wins_Wherever_The_Box_Is(string limits, double width, double height)
    {
        var cases = from element in new[] { "img", "canvas" } from place in Places select (element, place.Container, place.Style);

        Assert.All(cases, box => Assert.Equal((width, height), Lay(box.element, box.Container, box.Style + limits)));
    }

    /// <summary>The size of an element of 100px by 50px on a page of its own, laid out as Broiler.HTML does.</summary>
    private static (double, double) Lay(string element, string container, string style)
    {
        var page = new LayoutTestPage("800px");
        var parent = LayoutTestPage.Styled(page.Block, container);

        CssBox box = element == "img"
            ? new CssBoxImage(parent, new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "100x50" }), BaseUrl)
                { Display = CssConstants.Inline }
            : new CssBox(parent, new HtmlTag("canvas", false, null), BaseUrl)
                { Display = CssConstants.InlineBlock, IntrinsicReplacedSize = new SizeF(100, 50) };

        LayoutTestPage.Style(box, style);
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        page.Layout();

        // An image on a line has its size in its rectangle there.
        var border = box.Bounds is { Width: 0, Height: 0 } ? box.Rectangles.Values.Single() : box.Bounds;
        return (Math.Round(border.Width, 1), Math.Round(border.Height, 1));
    }
}
