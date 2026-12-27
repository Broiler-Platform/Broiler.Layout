using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Text;

namespace Broiler.Layout.Tests;

/// <summary>Provides a 16px font with the text measurement used by the calling fixture.</summary>
internal class FixedFontLayoutEnvironment : ILayoutEnvironment
{
    private static readonly ILayoutFont Font = new FixedFont();
    private readonly bool _measurePerCharacter;

    protected FixedFontLayoutEnvironment(bool measurePerCharacter)
    {
        _measurePerCharacter = measurePerCharacter;
    }

    internal static FixedFontLayoutEnvironment FixedTextWidth() => new(measurePerCharacter: false);
    internal static FixedFontLayoutEnvironment WidthPerCharacter() => new(measurePerCharacter: true);

    public ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => Font;
    public SizeF MeasureText(ILayoutFont font, string text) => new(GetTextWidth(text), 16);

    public void MeasureText(ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth)
    {
        charFit = text.Length;
        charFitWidth = GetTextWidth(text);
    }

    private int GetTextWidth(string text) => _measurePerCharacter ? 8 * text.Length : 8;

    public double GetWhitespaceWidth(ILayoutFont font) => 4;
    public ImageIntrinsics GetImageIntrinsics(object imageHandle) => default;
    public BColor ParseColor(string value) => default;
    public void RequestRefresh(bool relayout) { }
    public SizeF ViewportSize => new(1024, 768);
    public PointF RootLocation => PointF.Empty;
    public SizeF ActualSize { get; set; }
    public bool AvoidGeometryAntialias => false;
    public SizeF PageSize => new(1024, 768);
    public int MarginTop => 0;
    public void ReportLayoutError(string message, Exception? exception = null) { }
    public bool AvoidAsyncImagesLoading => true;
    public bool AvoidImagesLateLoading => true;
    public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => null!;
    public virtual string FormatListMarker(int number, string style) => string.Empty;

    private sealed class FixedFont : ILayoutFont
    {
        public double Size => 16;
        public double Height => 16;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
