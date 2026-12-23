using System;
using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// Pins the native CSS <c>zoom</c> behaviour of <c>word-spacing</c> (increment 5's bounded text-measurement
/// follow-up), and what a value comes to at the font size of its box. <c>word-spacing</c> is a used length that feeds
/// the per-word-gap advance (<see cref="CssBoxProperties.ActualWordSpacing"/>), so it scales by the box's
/// <see cref="CssBoxProperties.EffectiveZoom"/> — the whitespace-glyph part already rides the zoomed font. It is
/// resolved like the other lengths of the box, a calculation term by term, and is byte-identical while
/// <see cref="NativeZoom"/> is off. (<c>letter-spacing</c> is not laid out by the engine at all, so there is
/// nothing to scale for it.)
/// </summary>
/// <remarks>
/// The EchoFont has the size it is asked for, and its space is 0px wide, so all there is to
/// <see cref="CssBoxProperties.ActualWordSpacing"/> is the word spacing. Where the words of a text go by it is in
/// <see cref="WordSpacingTests"/>.
/// </remarks>
public sealed class ZoomWordSpacingTests
{
    private static readonly Uri BaseUrl = new("file:///zoom-wordspacing.html");

    private static CssBox Box(string zoom)
    {
        var b = new CssBox(null, null, BaseUrl) { Location = new PointF(0, 0), Size = new SizeF(400, 400), Zoom = zoom };
        b.LayoutEnvironment = new EchoFontEnvironment();
        b.FontSize = "16px";
        return b;
    }

    private static readonly EchoFontEnvironment Env = new();

    private static double Measure(string zoom, string wordSpacing)
    {
        var b = Box(zoom);
        b.WordSpacing = wordSpacing;
        b.MeasureWordSpacing(Env);
        return b.ActualWordSpacing;
    }

    private static void WithNativeZoom(Action body)
    {
        var prev = NativeZoom.Enabled;
        NativeZoom.Enabled = true;
        try { body(); }
        finally { NativeZoom.Enabled = prev; }
    }

    [Fact(Timeout = 600000)]
    public void WordSpacing_Advance_Scales_By_EffectiveZoom()
    {
        // The EchoFont reports a zero whitespace-glyph width, so ActualWordSpacing is purely the
        // (zoom-scaled) word-spacing contribution; the zoomed value is exactly EffectiveZoom × the plain one.
        double plain = Measure("1", "10px");
        Assert.Equal(10, plain, 4);
        WithNativeZoom(() =>
        {
            double zoomed = Measure("2", "10px");
            Assert.Equal(2.0, zoomed / plain, 4);
        });
    }

    [Fact(Timeout = 600000)]
    public void EmWordSpacing_Rides_The_Zoomed_Font_Once()
    {
        // An em word-spacing scales through the zoomed font (GetEmHeight), not a second time: the zoomed
        // 0.5em value is exactly twice the un-zoomed one under zoom:2.
        double plain = Measure("1", "0.5em");
        Assert.Equal(8, plain, 4);
        WithNativeZoom(() =>
        {
            double zoomed = Measure("2", "0.5em");
            Assert.Equal(2.0, zoomed / plain, 4);
        });
    }

    [Fact(Timeout = 600000)]
    public void Disabled_LeavesWordSpacing_Unscaled()
    {
        // Flag off: a zoomed box measures the same word-spacing as an un-zoomed one — byte-identical.
        Assert.Equal(Measure("1", "10px"), Measure("2", "10px"), 6);
    }

    /// <summary>
    /// It was counted twice, and only the first length of a calculation the second time, neither of its terms with the
    /// zoom: <c>calc(1em + 4px)</c> came to 35px, and to 67px with <c>zoom: 2</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("1", "10px", 10)]
    [InlineData("1", "1em", 16)]
    [InlineData("1", "calc(1em + 4px)", 20)]
    [InlineData("1", "-4px", -4)]
    [InlineData("1", "50%", 8)]
    [InlineData("2", "10px", 20)]
    [InlineData("2", "1em", 32)]
    [InlineData("2", "calc(1em + 4px)", 40)]
    [InlineData("2", "calc(50% + 4px)", 24)]
    public void WordSpacing_Comes_To_Exactly_Its_Value(string zoom, string wordSpacing, double expected) =>
        WithNativeZoom(() =>
        {
            var box = Box(zoom);
            box.WordSpacing = wordSpacing;
            box.MeasureWordSpacing(Env);

            Assert.Equal(expected, box.ActualWordSpacing, 4);
            // It is the first length of the box to need the font, which is zoomed once all the same.
            Assert.Equal(zoom == "2" ? 32 : 16, box.GetEmHeight(), 4);
        });

    /// <summary>
    /// A 16px element has the value, and the text of a 32px one in it inherits that. An <c>em</c> is of the 16px, where
    /// it was declared, and a percentage of the 32px (CSS Text 4 §8.1). Each has the zoom of both elements.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("10px", "1", "1", 10)]
    [InlineData("1em", "1", "1", 16)]
    [InlineData("-.25em", "1", "1", -4)]
    [InlineData("calc(1em + 4px)", "1", "1", 20)]
    [InlineData("50%", "1", "1", 16)]
    [InlineData("calc(50% + 1em)", "1", "1", 32)]
    [InlineData("1em", "2", "1", 32)]
    [InlineData("calc(1em + 4px)", "2", "1", 40)]
    [InlineData("calc(1em + 4px)", "1", "2", 40)]
    [InlineData("calc(1em + 4px)", "2", "1.5", 60)]
    public void An_Element_Inside_Inherits_What_It_Comes_To(string wordSpacing, string zoom, string zoomInside, double expected) =>
        WithNativeZoom(() =>
        {
            var declaring = Box(zoom);
            declaring.WordSpacing = wordSpacing;

            var inside = Inheriting(declaring);
            inside.FontSize = "32px";
            inside.Zoom = zoomInside;

            var text = Inheriting(inside);
            text.MeasureWordSpacing(Env);

            Assert.Equal(expected, text.ActualWordSpacing, 4);
        });

    [Fact(Timeout = 600000)]
    public void A_Rem_Is_Of_The_Font_Size_Of_The_Root()
    {
        var root = new CssBox(null, new HtmlTag("html", false, null), BaseUrl) { LayoutEnvironment = Env, FontSize = "10px" };
        var box = Inheriting(root);
        box.FontSize = "16px";
        box.WordSpacing = "1rem";
        box.MeasureWordSpacing(Env);

        Assert.Equal(10, box.ActualWordSpacing, 4);
    }

    /// <summary>
    /// An element inherits before its own style is applied. A value of its own goes by its own font size, 32px, and not
    /// by the 16px of the element around it, whose value it had inherited.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void An_Element_With_A_Value_Of_Its_Own_Goes_By_Its_Own_Font_Size()
    {
        var around = Box("1");
        around.WordSpacing = "2em";
        var element = Inheriting(around);
        element.FontSize = "32px";
        element.WordSpacing = "1em";
        var text = Inheriting(element);
        element.MeasureWordSpacing(Env);
        text.MeasureWordSpacing(Env);

        Assert.Equal(32, element.ActualWordSpacing, 4);
        Assert.Equal(32, text.ActualWordSpacing, 4);
    }

    /// <summary>
    /// The viewport is not known, either, when styles are inherited: a <c>vw</c> is 0 then. An <c>em</c> of text sized
    /// by it is 32px here.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void An_Em_Of_Text_Sized_By_The_Viewport_Is_Resolved_When_That_Is_Known()
    {
        double textOfItsOwn = 0, textInside = 0;

        // The viewport is one for each thread, and a new one has none, like the first page in a process.
        var thread = new Thread(() =>
        {
            var declaring = Box("1");
            declaring.FontSize = "4vw";
            declaring.WordSpacing = "calc(1em + 4px)";
            var ownText = Inheriting(declaring);
            var inside = Inheriting(declaring);
            inside.FontSize = "16px";
            var insideText = Inheriting(inside);

            CssLengthParser.SetViewportSize(800, 600);
            ownText.MeasureWordSpacing(Env);
            insideText.MeasureWordSpacing(Env);
            (textOfItsOwn, textInside) = (ownText.ActualWordSpacing, insideText.ActualWordSpacing);
        });
        thread.Start();
        thread.Join();

        Assert.Equal(36, textOfItsOwn, 4);
        Assert.Equal(36, textInside, 4);
    }

    /// <summary>
    /// An inline element that holds a block is replaced by copies of itself before and after the block. What was in it
    /// still goes by its font size, 16px here.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void An_Em_Is_That_Of_An_Element_Taken_Out_Of_The_Tree()
    {
        var root = Box("1");
        var declaring = Inheriting(root);
        declaring.WordSpacing = "1em";
        var block = Inheriting(declaring);
        block.FontSize = "32px";
        var text = Inheriting(block);
        var copy = new CssBox(root, null, BaseUrl);
        copy.InheritStyle(declaring, everything: true);

        block.ParentBox = root;
        declaring.ParentBox = null;
        text.MeasureWordSpacing(Env);
        copy.MeasureWordSpacing(Env);

        Assert.Equal(16, text.ActualWordSpacing, 4);
        Assert.Equal(16, copy.ActualWordSpacing, 4);
    }

    /// <summary>
    /// The web fonts of a page are loaded after its styles are inherited. A font looked up before that is not one of
    /// them, and the box would keep it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Inheriting_It_Looks_No_Font_Up()
    {
        var environment = new EchoFontEnvironment();
        var declaring = Box("1");
        declaring.LayoutEnvironment = environment;
        declaring.WordSpacing = "calc(1em + 4px)";

        Inheriting(Inheriting(declaring));

        Assert.Equal(0, environment.FontsLookedUp);
    }

    private static CssBox Inheriting(CssBox parent)
    {
        var box = new CssBox(parent, null, BaseUrl);
        box.InheritStyle();
        return box;
    }

    private sealed class EchoFontEnvironment : ILayoutEnvironment
    {
        internal int FontsLookedUp { get; private set; }

        public Broiler.Graphics.Text.ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null)
        {
            FontsLookedUp++;
            return new EchoFont(size);
        }

        public SizeF MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text) => SizeF.Empty;
        public void MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth) { charFit = 0; charFitWidth = 0; }
        public double GetWhitespaceWidth(Broiler.Graphics.Text.ILayoutFont font) => 0;
        public Broiler.Layout.ImageIntrinsics GetImageIntrinsics(object imageHandle) => default;
        public Broiler.Graphics.Color.BColor ParseColor(string value) => default;
        public void RequestRefresh(bool relayout) { }
        public SizeF ViewportSize => new(1000, 1000);
        public PointF RootLocation => PointF.Empty;
        public SizeF ActualSize { get; set; }
        public bool AvoidGeometryAntialias => false;
        public SizeF PageSize => new(1000, 1000);
        public int MarginTop => 0;
        public void ReportLayoutError(string message, Exception? exception = null) { }
        public bool AvoidAsyncImagesLoading => true;
        public bool AvoidImagesLateLoading => true;
        public Broiler.Layout.ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => null!;
        public string FormatListMarker(int number, string style) => string.Empty;
    }

    private sealed class EchoFont(double size) : Broiler.Graphics.Text.ILayoutFont
    {
        public double Size { get; } = size;
        public double Height => Size;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
