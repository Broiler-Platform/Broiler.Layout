using System.Drawing;
using System.Runtime.ExceptionServices;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A font size that is relative to the parent's, as <c>smaller</c> or <c>calc(1em + 2px)</c>, applies once, to the element
/// that declares it. The text in it and the elements inside, however deep, have the size that comes to. The sizes and
/// widths are Chromium 159's, except where a comment says otherwise.
/// </summary>
/// <remarks>
/// Each box inherited the size as it was declared and applied it again: with <c>smaller</c> in 16px text, that of the
/// element was 10.7px, and that of an element inside it 8px. The step was 2pt, too, where browsers have a factor of 1.2.
/// </remarks>
public sealed class RelativeFontSizeTests
{
    private static readonly Uri BaseUrl = new("file:///relative-font-size.html");

    private readonly SizedFontEnvironment _environment = new();

    /// <summary>Four characters, which are 32px wide in the 16px text around, in the element and up to five elements deep in it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("smaller", 26.667)]
    [InlineData("larger", 38.4)]
    public void Text_Is_As_Wide_However_Deep_It_Is(string size, double width)
    {
        var page = Page("16px");
        var element = Inline(page, size);
        var texts = new List<CssBox> { Text(element) };
        for (int depth = 0; depth < 5; depth++)
        {
            element = Inline(element);
            texts.Add(Text(element));
        }

        Layout(page);

        Assert.All(texts, text => Assert.Equal(width, text.Words[0].Width, 2));
    }

    /// <summary>
    /// The same with a zoom on the text around, on the element, on another one inside it, or on all three: four characters
    /// in each of them.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("smaller", "2", "1", "1", 64, 53.333, 53.333)]
    [InlineData("smaller", "1", "2", "1", 32, 53.333, 53.333)]
    [InlineData("smaller", "1", "1", "2", 32, 26.667, 53.333)]
    [InlineData("smaller", "2", "1.5", "0.5", 64, 80, 40)]
    [InlineData("larger", "2", "1", "1", 64, 76.8, 76.8)]
    [InlineData("larger", "1", "2", "1", 32, 76.8, 76.8)]
    [InlineData("larger", "1", "1", "2", 32, 38.4, 76.8)]
    [InlineData("larger", "2", "1.5", "0.5", 64, 115.2, 57.6)]
    [InlineData("calc(1em + 2px)", "2", "1.5", "0.5", 64, 108, 54)]
    public void Zoom_Applies_To_The_Size_Once(
        string size, string zoomAround, string zoom, string zoomInside, double widthAround, double width, double widthInside)
    {
        var before = NativeZoom.Enabled;
        NativeZoom.Enabled = true;
        try
        {
            var page = Page("16px", zoomAround);
            var element = Inline(page, size, zoom);
            var inside = Inline(element, zoom: zoomInside);
            CssBox[] texts = [Text(page), Text(element), Text(inside), Text(Inline(inside))];

            Layout(page);

            Assert.Equal(widthAround, texts[0].Words[0].Width, 2);
            Assert.Equal(width, texts[1].Words[0].Width, 2);
            Assert.Equal(widthInside, texts[2].Words[0].Width, 2);
            Assert.Equal(widthInside, texts[3].Words[0].Width, 2);
        }
        finally
        {
            NativeZoom.Enabled = before;
        }
    }

    /// <summary>
    /// In 20px text. A calculation counts as a whole: only the first plain length in it did, 100px of
    /// <c>min(150%, 100px)</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("calc(1em + 2px)", 22)]
    [InlineData("calc(50% + 4px)", 14)]
    [InlineData("calc(1.5 * 100%)", 30)]
    [InlineData("calc(1rem + 2px)", 18)]
    [InlineData("calc(10px * 2)", 20)]
    [InlineData("calc(1em - 30px)", 0)]
    [InlineData("min(150%, 100px)", 30)]
    [InlineData("max(1em, 24px)", 24)]
    [InlineData("3ex", 30)]
    [InlineData("3ch", 30)]
    [InlineData("2ic", 40)]
    [InlineData("math", 20)]
    [InlineData("SMALLER", 16.667)]
    [InlineData("1.5EM", 30)]
    [InlineData("150%", 30)] // The last three were right.
    [InlineData("1.5em", 30)]
    [InlineData("1.17em", 23.467)] // 23.4px in Chromium: an em is rounded to a tenth of a point here.
    public void Other_Relative_Sizes_Apply_Once_As_Well(string size, double pixels)
    {
        var element = Inline(Page("20px"), size);

        AssertSize(pixels, element);
        AssertSize(pixels, Text(element));
        AssertSize(pixels, Text(Inline(Inline(element))));
    }

    /// <summary>Three elements, one inside the other, which all declare the size.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("20px", "smaller", 16.667, 13.889, 11.574)]
    [InlineData("20px", "larger", 24, 28.8, 34.56)]
    [InlineData("medium", "smaller", 13.333, 11.111, 9.259)]
    [InlineData("medium", "larger", 19.2, 23.04, 27.648)]
    [InlineData("20px", "calc(1em + 2px)", 22, 24, 26)]
    [InlineData("20px", "50%", 10, 5, 2.5)] // was right
    public void A_Size_Applies_Again_Where_It_Is_Declared_Again(
        string around, string size, double first, double second, double third)
    {
        var outer = Inline(Page(around), size);
        var middle = Inline(outer, size);
        var inner = Inline(middle, size);

        AssertSize(first, Text(outer));
        AssertSize(second, Text(middle));
        AssertSize(third, Text(inner));
    }

    /// <summary>
    /// <c>medium</c> is 13/16 of its size in the generic monospace family, and what is <c>smaller</c> than a keyword is, too,
    /// but not what is smaller than a length.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("medium", "smaller", 13.333, 10.833)]
    [InlineData("medium", "larger", 19.2, 15.6)]
    [InlineData("16px", "smaller", 13.333, 13.333)]
    [InlineData("16px", "larger", 19.2, 19.2)]
    public void What_Is_Smaller_Than_A_Keyword_Goes_By_The_Font_Family_Like_It(
        string pageSize, string size, double pixels, double monospacePixels)
    {
        var page = Page(pageSize);

        var element = Inline(page, size);
        var codeInside = Inline(element, family: CssConstants.Monospace);
        AssertSize(pixels, Text(element));
        AssertSize(monospacePixels, Text(codeInside));

        var code = Inline(page, size, family: CssConstants.Monospace);
        AssertSize(monospacePixels, Text(code));

        var otherInCode = Inline(Inline(page, family: CssConstants.Monospace), size, family: "serif");
        AssertSize(pixels, Text(otherInCode));
    }

    /// <summary>A keyword inside is that keyword, and not one that is <c>smaller</c>.</summary>
    [Fact(Timeout = 600000)]
    public void A_Keyword_In_Smaller_Text_Has_Its_Own_Size()
    {
        var medium = Inline(Inline(Page("medium"), "smaller"), "medium");

        Assert.Equal(CssConstants.Medium, medium.FontSize);
        Assert.Equal(12, Text(medium).ActualFont.Size, 3); // 16px
    }

    /// <summary>What has no parent goes by the initial size, 16px, and what is inside has the size that comes to.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("smaller", 13.333)]
    [InlineData("150%", 24)]
    [InlineData("2em", 32)]
    [InlineData("calc(1em + 2px)", 18)]
    public void The_Size_Of_The_Root_Is_Relative_To_The_Initial_One(string size, double pixels)
    {
        var root = Page("medium").ParentBox!.ParentBox!;
        root.FontSize = size;

        AssertSize(pixels, root);
        AssertSize(pixels, Text(Inline(root)));
    }

    /// <summary>
    /// Styles are applied before the viewport is known. A size that takes it, by its own units or by those of the text
    /// around, is resolved once it is, and may not be taken for 0 until then, which made <c>50%</c> in <c>2vw</c> text
    /// invisible.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("2vw", "smaller", 20)]
    [InlineData("2vw", "larger", 28.8)]
    [InlineData("2vw", "math", 24)]
    [InlineData("2vw", "50%", 12)]
    [InlineData("2vw", "1.5em", 36)]
    [InlineData("2vw", "calc(1em + 1vw)", 36)]
    [InlineData("20px", "calc(1em + 1vw)", 32)]
    [InlineData("min(40px, 3vw)", "smaller", 30)]
    [InlineData("min(40px, 3vw)", "50%", 18)]
    public void A_Size_That_Takes_The_Viewport_Waits_For_It(string around, string size, double pixels) => BeforeTheViewportIsKnown(setViewport =>
    {
        var element = Inline(Page(around), size);
        CssBox[] boxes = [element, Text(element), Text(Inline(element))];

        setViewport(1200, 900);

        Assert.All(boxes, box => AssertSize(pixels, box));
    });

    /// <summary>
    /// In 24px text, <c>smaller</c>, half of that, and 12px more than that, whichever has its font looked up first. The
    /// zoom, which is 2, is not in what the ones inside go by.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(false)]
    [InlineData(true)]
    public void Sizes_That_Wait_For_The_Viewport_Go_By_Each_Other(bool fromTheInside) => BeforeTheViewportIsKnown(setViewport =>
    {
        NativeZoom.Enabled = true; // on this thread, which ends with the test

        var smaller = Inline(Page("2vw", zoom: "2"), "smaller");
        var half = Inline(smaller, "50%");
        var calculated = Inline(half, "calc(1em + 1vw)");
        (CssBox Box, double Pixels)[] elements = [(smaller, 20), (half, 10), (calculated, 22)];

        setViewport(1200, 900);

        if (fromTheInside)
            Array.Reverse(elements);

        foreach (var (element, pixels) in elements)
        {
            Assert.Equal(2 * pixels, element.ActualFont.Size * 96 / 72, 2);
            Assert.Equal(2 * pixels, Text(element).ActualFont.Size * 96 / 72, 2);
        }
    });

    /// <summary>
    /// Styles are applied before the web fonts of the page are loaded, too, and a box keeps the font it finds. The line of
    /// 40px text had the height of the fallback font where there was a <c>50%</c> in it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("smaller")]
    [InlineData("50%")]
    [InlineData("0.5em")]
    [InlineData("calc(1em + 2px)")]
    [InlineData("inherit")]
    public void No_Font_Is_Looked_Up_To_Apply_A_Style(string size)
    {
        Text(Inline(Inline(Page("40px"), size), size));

        Assert.Equal(0, _environment.FontLookups);
    }

    /// <summary>The marker of a list item is as large as its text. The marker has no parent, and went by 16px text.</summary>
    [Fact(Timeout = 600000)]
    public void A_List_Marker_Is_As_Large_As_The_Text_Of_Its_Item()
    {
        var page = Page("40px");
        var list = Block(page);
        list.FontSize = "smaller";
        var item = Block(list);
        item.Display = CssConstants.ListItem;
        var text = Text(item);

        Layout(page);

        AssertSize(33.333, text);
        AssertSize(33.333, item.ListItemMarkerBox!);
    }

    /// <summary>
    /// The halves of an inline element with a block in it keep the size of the element: they are copies of it, in an
    /// anonymous block that has inherited the size.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Copy_Of_An_Element_Has_Its_Size_Wherever_It_Is()
    {
        var paragraph = Block(Page("20px"));
        paragraph.FontSize = "smaller";
        var element = Inline(paragraph, "larger");

        var half = new CssBox(Block(paragraph), element.HtmlTag, BaseUrl);
        half.InheritStyle(element, everything: true);

        AssertSize(20, element);
        AssertSize(20, Text(half));
    }

    [Theory(Timeout = 600000)]
    [InlineData("medium")]
    [InlineData("20px")]
    public void Inherit_Takes_The_Size_And_Does_Not_Apply_It(string around)
    {
        var element = Inline(Page(around), "smaller");

        Assert.Equal(element.ActualFont.Size, Text(Inline(element, "inherit")).ActualFont.Size, 3);
    }

    /// <summary>
    /// As every calculation did before. The parser has no container units, so this is readable text, but not the size it
    /// has in Chromium.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Calculation_That_Cannot_Be_Read_Goes_By_The_First_Length_In_It()
    {
        AssertSize(12, Text(Inline(Page("20px"), "max(12px, 5cqw)")));
    }

    /// <summary>The computed size, which painting reads as text, and the size of the font.</summary>
    private static void AssertSize(double pixels, CssBox box)
    {
        Assert.Equal(pixels, CssLengthParser.ParseLength(box.FontSize, 0, 0), 2);
        Assert.Equal(pixels, box.ActualFont.Size * 96 / 72, 2);
    }

    /// <summary>
    /// A block of text of a size, in a root element of the initial size, and that in a box like the one that the renderer
    /// has around every page.
    /// </summary>
    private CssBox Page(string fontSize, string zoom = "1")
    {
        var viewport = new CssBox(null, null, BaseUrl)
        {
            Display = CssConstants.Block,
            Location = new PointF(0, 0),
            Size = new SizeF(1024, 768),
            LayoutEnvironment = _environment,
        };

        var page = Block(Styled(viewport, "html", CssConstants.Block));
        page.FontSize = fontSize;
        page.Zoom = zoom;
        return page;
    }

    private static CssBox Block(CssBox parent) => Styled(parent, "div", CssConstants.Block);

    private static CssBox Inline(CssBox parent, string? fontSize = null, string zoom = "1", string? family = null)
    {
        var box = Styled(parent, "span", CssConstants.Inline);
        box.Zoom = zoom;
        if (family is not null)
            box.FontFamily = family;
        if (fontSize is not null)
            box.FontSize = fontSize;
        return box;
    }

    private static CssBox Text(CssBox parent)
    {
        var box = Styled(parent, tag: null, CssConstants.Inline);
        box.Text = "aaaa".AsMemory();
        box.ParseToWords();
        return box;
    }

    /// <summary>A box that has inherited its styles, as the cascade has each box do before it applies the declared ones.</summary>
    private static CssBox Styled(CssBox parent, string? tag, string display)
    {
        var box = new CssBox(parent, tag is null ? null : new HtmlTag(tag, false, null), BaseUrl);
        box.InheritStyle();
        box.Display = display;
        return box;
    }

    private void Layout(CssBox page)
    {
        page.ParentBox!.ParentBox!.PerformLayout(_environment);
        Assert.Empty(_environment.Errors);
    }

    /// <summary>
    /// Runs a test on a thread of its own, which has no viewport until the test sets one. A thread keeps its viewport, so
    /// one that other tests run on may have any.
    /// </summary>
    private static void BeforeTheViewportIsKnown(Action<Action<float, float>> test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try { test(CssLengthParser.SetViewportSize); }
            catch (Exception exception) { failure = ExceptionDispatchInfo.Capture(exception); }
        });
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
