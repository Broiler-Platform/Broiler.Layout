using System;
using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// Text whose only family is the generic <c>monospace</c>, sized by the keyword <c>medium</c>, is 13px
/// where other text is 16px, as browsers make it, and so are <c>kbd</c> and <c>code</c> in such text. A
/// second family, or a size given as a length, leaves it alone. Measured in Chromium. The sizes of the
/// other keywords are in <see cref="KeywordFontSizeTests"/>.
/// </summary>
/// <remarks>
/// It was 16px, a quarter larger than browsers draw it: reCAPTCHA's demo index sets its link to the
/// demo's sources in a <c>&lt;kbd&gt;</c>.
/// </remarks>
public sealed class MonospaceFontSizeTests
{
    private static readonly Uri BaseUrl = new("file:///monospace.html");

    [Theory(Timeout = 600000)]
    [InlineData("monospace", null, 9.75)]
    [InlineData("monospace", "16px", 12)]
    [InlineData("monospace, monospace", null, 12)]
    [InlineData("sans-serif", null, 12)]
    public void A_Keyword_Size_Is_Smaller_For_Monospace_Alone(string family, string? size, double points)
    {
        var root = new CssBox(null, new HtmlTag("html", false, null), BaseUrl)
        {
            Display = CssConstants.Block,
            Location = new PointF(0, 0),
            Size = new SizeF(1024, 768),
            LayoutEnvironment = new SizedFontEnvironment(),
        };
        var body = new CssBox(root, new HtmlTag("body", false, null), BaseUrl) { Display = CssConstants.Block };
        var code = new CssBox(body, new HtmlTag("code", false, null), BaseUrl) { Display = CssConstants.Inline };
        body.InheritStyle();
        code.InheritStyle();
        code.FontFamily = family;
        if (size is not null)
            code.FontSize = size;

        Assert.Equal(points, code.ActualFont.Size, 3);
    }
}
