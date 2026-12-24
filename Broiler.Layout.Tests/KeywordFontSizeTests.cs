using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.Layout.Tests;

/// <summary>
/// What the absolute-size keywords of <c>font-size</c> stand for: one size in most fonts, and another where the generic
/// <c>monospace</c> is the only family. For some of them that is another one again in quirks mode. All sizes are
/// Chromium 159's.
/// </summary>
/// <remarks>
/// Each was 16px plus or minus a few points, and 13/16 of that in monospace: <c>xx-large</c> was 21.3px instead of 32px.
/// <c>xxx-large</c> had no size, so its text was invisible, and so was that of <c>-webkit-xxx-large</c>, the older name of it.
/// </remarks>
public sealed class KeywordFontSizeTests
{
    private static readonly Uri BaseUrl = new("file:///keyword-font-size.html");

    private readonly SizedFontEnvironment _environment = new();

    [Theory(Timeout = 600000)]
    [InlineData("xx-small", 9, 9, 9)]
    [InlineData("x-small", 10, 10, 9)]
    [InlineData("small", 13, 12, 10)]
    [InlineData("medium", 16, 13, 13)]
    [InlineData("large", 18, 16, 16)]
    [InlineData("x-large", 24, 20, 20)]
    [InlineData("xx-large", 32, 26, 26)]
    [InlineData("xxx-large", 48, 39, 40)]
    [InlineData(" XXX-Large ", 48, 39, 40)]
    [InlineData("-webkit-xxx-large", 48, 39, 40)]
    public void A_Keyword_Has_The_Size_It_Has_In_Browsers(
        string keyword, double pixels, double monospacePixels, double quirksMonospacePixels)
    {
        double[] sizes =
        [
            SizeOnPage(keyword, "serif", quirks: false),
            SizeOnPage(keyword, "serif", quirks: true),
            SizeOnPage(keyword, "monospace", quirks: false),
            SizeOnPage(keyword, "monospace", quirks: true),
        ];

        Assert.Equal([pixels, pixels, monospacePixels, quirksMonospacePixels], sizes);
    }

    [Theory(Timeout = 600000)]
    [InlineData("monospace", 12)]
    [InlineData(" Monospace ", 12)]
    [InlineData("monospace, monospace", 13)]
    [InlineData("monospace, serif", 13)]
    [InlineData("Courier, monospace", 13)]
    [InlineData("\"monospace\"", 13)]
    public void Only_The_Generic_Monospace_Family_Alone_Has_Sizes_Of_Its_Own(string family, double pixels) =>
        InMode(quirks: false, () => AssertSize(pixels, Html("small", family)));

    /// <summary>What a box inherits is the keyword, and not the size it has where it is declared.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("small", 13, 12)]
    [InlineData("large", 18, 16)]
    [InlineData("xxx-large", 48, 39)]
    public void A_Keyword_Is_Sized_By_The_Family_It_Is_Inherited_Into(
        string keyword, double pixels, double monospacePixels) => InMode(quirks: false, () =>
    {
        var html = Html(keyword, "serif");
        var code = Box(html, "code", family: "monospace");
        var inCode = Box(code, "span", family: "sans-serif");
        var byKeyword = Box(inCode, "code", "inherit", "monospace");

        Assert.All([html, code, inCode, byKeyword], box => Assert.Equal(keyword, box.FontSize));
        AssertSize(pixels, html);
        AssertSize(monospacePixels, code);
        AssertSize(pixels, inCode);
        AssertSize(monospacePixels, byKeyword);
    });

    /// <summary>
    /// What is <c>smaller</c> or <c>larger</c> than a keyword is 13/16 as large where the family changes to monospace, and
    /// 16/13 as large where it changes back. The keyword around has other ratios: <c>large</c> is 18px, and 16px in monospace.
    /// </summary>
    /// <param name="pixels">In an element with <paramref name="size"/>, and next in a monospace one inside it.</param>
    /// <param name="inCode">In an element with <paramref name="size"/> in monospace text, and next in another font inside it.</param>
    [Theory(Timeout = 600000)]
    [InlineData("xx-small", "smaller", 7.5, 6.0938, 7.5, 9.2308)]
    [InlineData("small", "smaller", 10.8333, 8.8021, 10, 12.3077)]
    [InlineData("small", "larger", 15.6, 12.675, 14.4, 17.7231)]
    [InlineData("medium", "smaller", 13.3333, 10.8333, 10.8333, 13.3333)]
    [InlineData("large", "smaller", 15, 12.1875, 13.3333, 16.4103)]
    [InlineData("large", "larger", 21.6, 17.55, 19.2, 23.6308)]
    [InlineData("x-large", "smaller", 20, 16.25, 16.6667, 20.5128)]
    [InlineData("xxx-large", "larger", 57.6, 46.8, 46.8, 57.6)]
    public void What_Is_Smaller_Or_Larger_Than_A_Keyword_Scales_With_The_Family(
        string keyword, string size, double pixels, double monospaceInside, double inCode, double otherInside) =>
        InMode(quirks: false, () =>
    {
        var html = Html(keyword, "serif");
        var element = Box(html, "span", size);
        AssertSize(pixels, element);
        AssertSize(monospaceInside, Box(element, "code", family: "monospace"));
        AssertSize(monospaceInside, Box(html, "code", size, "monospace"));

        var code = Box(html, "code", family: "monospace");
        element = Box(code, "span", size);
        AssertSize(inCode, element);
        AssertSize(otherInside, Box(element, "span", family: "serif"));
        AssertSize(otherInside, Box(code, "span", size, "serif"));
    });

    [Fact(Timeout = 600000)]
    public void What_Is_Smaller_Than_A_Keyword_Goes_By_Its_Size_In_Quirks_Mode() => InMode(quirks: true, () =>
    {
        var smaller = Box(Html("small", "monospace"), "span", "smaller"); // than 10px

        AssertSize(8.3333, smaller);
        AssertSize(10.2564, Box(smaller, "span", family: "serif"));
    });

    /// <summary>
    /// Painting resolves some lengths in em by itself, as those of a transform, and has the font size as text. The one
    /// keyword that it gets is <c>medium</c>, which is 16px then. Another would not say which of its sizes it is.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("medium", "serif", "medium")]
    [InlineData("medium", "monospace", "9.75pt")]
    [InlineData("large", "serif", "13.5pt")]
    [InlineData("large", "monospace", "12.0pt")] // 16px as well, but not by the name of large
    [InlineData("xxx-large", "serif", "36.0pt")]
    [InlineData("-webkit-xxx-large", "serif", "36.0pt")]
    [InlineData("20px", "monospace", "20.0px")]
    public void Painting_Has_The_Size_As_A_Length(string size, string family, string expected) =>
        InMode(quirks: false, () => Assert.Equal(expected, ComputedStyleBuilder.FromBox(Html(size, family)).FontSize));

    /// <summary>
    /// The font size in px of a page with the keyword on its <c>&lt;html&gt;</c>. A padding of <c>1rem</c> and the text have
    /// to agree with it.
    /// </summary>
    private double SizeOnPage(string keyword, string family, bool quirks)
    {
        double pixels = 0;
        InMode(quirks, () =>
        {
            var html = Html(keyword, family);
            var block = Box(html, "div");
            block.PaddingLeft = "1rem";
            var text = Text(block);

            html.ParentBox!.PerformLayout(_environment);

            Assert.Empty(_environment.Errors);
            pixels = Pixels(html);
            Assert.Equal(pixels, block.ActualPaddingLeft, 3);
            Assert.Equal(4 * pixels / 2, text.Words[0].Width, 3);
        });

        return pixels;
    }

    private static void AssertSize(double pixels, CssBox box)
    {
        Assert.Equal(pixels, Pixels(box), 3);
        Assert.Equal(pixels, Pixels(Text(box)), 3);
    }

    private static double Pixels(CssBox box) => box.ActualFont.Size * 96 / 72;

    /// <summary>An <c>&lt;html&gt;</c>, in a root without a tag, as the renderer has one around every page.</summary>
    private CssBox Html(string fontSize, string family)
    {
        var root = new CssBox(null, null, BaseUrl)
        {
            Display = CssConstants.Block,
            Location = new PointF(0, 0),
            Size = new SizeF(1024, 768),
            LayoutEnvironment = _environment,
        };

        return Box(root, "html", fontSize, family);
    }

    /// <summary>A box that has inherited its styles, as the cascade has each box do before it applies the declared ones.</summary>
    private static CssBox Box(CssBox parent, string? tag, string? fontSize = null, string? family = null)
    {
        var box = new CssBox(parent, tag is null ? null : new HtmlTag(tag, false, null), BaseUrl);
        box.InheritStyle();
        box.Display = tag is "html" or "div" ? CssConstants.Block : CssConstants.Inline;
        if (fontSize is not null)
            box.FontSize = fontSize;
        if (family is not null)
            box.FontFamily = family;
        return box;
    }

    /// <summary>Four characters, each half an em wide.</summary>
    private static CssBox Text(CssBox parent)
    {
        var box = Box(parent, tag: null);
        box.Text = "aaaa".AsMemory();
        box.ParseToWords();
        return box;
    }

    /// <summary>
    /// Runs a test in the mode that its sizes are for, and puts that of the thread back after it. Standards mode has to be
    /// set as well: a pooled thread may be in the mode of another test's document still.
    /// </summary>
    private static void InMode(bool quirks, Action test)
    {
        var previous = DocumentModeContext.CurrentQuirksMode;
        DocumentModeContext.CurrentQuirksMode = quirks;
        try
        {
            test();
        }
        finally
        {
            DocumentModeContext.CurrentQuirksMode = previous;
        }
    }
}
