using System.Drawing;
using Broiler.CSS;
using Broiler.Graphics.Color;
using Broiler.Graphics.Text;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A page to lay boxes out on: a 1024×768px root and, at its top left, a block of a given width to
/// hold them. For new tests to share, where each test class used to bring an environment of its own.
/// </summary>
/// <remarks>
/// The font is 16px, every character is 8px wide, and a line is 16px tall.
/// </remarks>
internal sealed class LayoutTestPage
{
    private static readonly Uri BaseUrl = new("file:///layout-test-page.html");

    private readonly TestEnvironment _environment = new();

    internal LayoutTestPage(string width)
    {
        Root = new CssBox(null, new HtmlTag("div", false, null), BaseUrl)
        {
            Display = CssConstants.Block,
            Location = new PointF(0, 0),
            Size = new SizeF(1024, 768),
            LayoutEnvironment = _environment,
        };

        Block = Box(Root, box => box.Width = width);
    }

    internal CssBox Root { get; }

    internal CssBox Block { get; }

    /// <summary>A block in <paramref name="parent"/>, after what it holds.</summary>
    internal static CssBox Box(CssBox parent, Action<CssBox>? style = null)
    {
        var box = new CssBox(parent, new HtmlTag("div", false, null), BaseUrl) { Display = CssConstants.Block };
        style?.Invoke(box);
        return box;
    }

    /// <summary>
    /// A block in <paramref name="parent"/>, after what it holds, with the declarations of
    /// <paramref name="style"/>, as <c>float:left;width:10px</c>.
    /// </summary>
    internal static CssBox Styled(CssBox parent, string style) => Box(parent, box => Style(box, style));

    /// <summary>Gives <paramref name="box"/> the declarations of <paramref name="style"/>.</summary>
    internal static void Style(CssBox box, string style)
    {
        foreach (var declaration in style.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = declaration.IndexOf(':');
            CssUtils.SetPropertyValue(box, declaration[..colon], declaration[(colon + 1)..]);
        }
    }

    /// <summary>A float in <paramref name="parent"/>, after what it holds.</summary>
    internal static CssBox Float(CssBox parent, string side, int width, int height, Action<CssBox>? style = null) =>
        Box(parent, box =>
        {
            box.Float = side;
            box.Width = width + "px";
            box.Height = height + "px";
            style?.Invoke(box);
        });

    /// <summary>The words of <paramref name="text"/> in <paramref name="parent"/>, after what it holds.</summary>
    internal static CssBox Words(CssBox parent, string text)
    {
        var box = new CssBox(parent, null, BaseUrl) { Display = CssConstants.Inline, Text = text.AsMemory() };
        box.ParseToWords();
        return box;
    }

    /// <summary>An image with a bitmap of the given size in <paramref name="parent"/>, after what it holds.</summary>
    internal static CssBox Image(CssBox parent, int width, int height, Action<CssBox>? style = null)
    {
        var tag = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = $"{width}x{height}" });
        var box = new CssBoxImage(parent, tag, BaseUrl) { Display = CssConstants.Inline };
        style?.Invoke(box);
        return box;
    }

    /// <summary>Lays the page out, and fails if layout reports an error, which it goes on after.</summary>
    internal void Layout()
    {
        Root.PerformLayout(_environment);
        Assert.Empty(_environment.Errors);
    }

    private sealed class TestEnvironment : ILayoutEnvironment
    {
        private static readonly ILayoutFont TheFont = new TestFont();

        internal List<string> Errors { get; } = [];

        public ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => TheFont;
        public SizeF MeasureText(ILayoutFont font, string text) => new(8 * text.Length, 16);
        public double GetWhitespaceWidth(ILayoutFont font) => 8;

        public void MeasureText(ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth)
        {
            charFit = Math.Min(text.Length, (int)(maxWidth / 8));
            charFitWidth = 8 * charFit;
        }

        public SizeF ViewportSize => new(1024, 768);
        public SizeF PageSize => ViewportSize;
        public PointF RootLocation => PointF.Empty;
        public SizeF ActualSize { get; set; }
        public int MarginTop => 0;

        public ImageIntrinsics GetImageIntrinsics(object imageHandle) => (ImageIntrinsics)imageHandle;
        public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => new TestImageLoader(onComplete);
        public bool AvoidAsyncImagesLoading => true;
        public bool AvoidImagesLateLoading => true;

        public BColor ParseColor(string value) => default;
        public bool AvoidGeometryAntialias => false;
        public string FormatListMarker(int number, string style) => number + ".";
        public void RequestRefresh(bool relayout) { }
        public void ReportLayoutError(string message, Exception? exception = null) => Errors.Add($"{message} {exception}");
    }

    /// <summary>Has an image at once, whose size is its <c>src</c>.</summary>
    private sealed class TestImageLoader(Action<object?, RectangleF, bool> onComplete) : ILayoutImageLoader
    {
        public object? Image { get; private set; }
        public RectangleF Rectangle => RectangleF.Empty;

        public void LoadImage(string src, IReadOnlyDictionary<string, string>? attributes, Uri baseUrl)
        {
            var size = src.Split('x').Select(int.Parse).ToArray();
            Image = new ImageIntrinsics(size[0], size[1], HasIntrinsicRatio: true);
            onComplete(Image, Rectangle, false);
        }

        public void Dispose() { }
    }

    private sealed class TestFont : ILayoutFont
    {
        public double Size => 12; // points
        public double Height => 16;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
