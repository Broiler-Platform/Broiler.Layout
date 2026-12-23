using System.Drawing;
using Broiler.Graphics.Color;
using Broiler.Graphics.Text;

namespace Broiler.Layout.Tests;

/// <summary>
/// Hands back a font of the size asked for, so that this can be read off it, and off the width of a text: every
/// character is half an em wide. A line is an em tall. For tests of font sizes to share.
/// </summary>
internal sealed class SizedFontEnvironment : ILayoutEnvironment
{
    internal List<string> Errors { get; } = [];

    /// <summary>How often a font was asked for.</summary>
    internal int FontLookups { get; private set; }

    public ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null)
    {
        FontLookups++;
        return new SizedFont(size);
    }

    public SizeF MeasureText(ILayoutFont font, string text) => new((float)(font.Height / 2 * text.Length), (float)font.Height);
    public double GetWhitespaceWidth(ILayoutFont font) => font.Height / 2;

    public void MeasureText(ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth)
    {
        charFit = Math.Min(text.Length, (int)(maxWidth / (font.Height / 2)));
        charFitWidth = font.Height / 2 * charFit;
    }

    public SizeF ViewportSize => new(1024, 768);
    public SizeF PageSize => ViewportSize;
    public PointF RootLocation => PointF.Empty;
    public SizeF ActualSize { get; set; }
    public int MarginTop => 0;

    public ImageIntrinsics GetImageIntrinsics(object imageHandle) => default;
    public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => null!;
    public bool AvoidAsyncImagesLoading => true;
    public bool AvoidImagesLateLoading => true;

    public BColor ParseColor(string value) => default;
    public bool AvoidGeometryAntialias => false;
    public string FormatListMarker(int number, string style) => string.Empty;
    public void RequestRefresh(bool relayout) { }
    public void ReportLayoutError(string message, Exception? exception = null) => Errors.Add($"{message} {exception}");

    private sealed class SizedFont(double size) : ILayoutFont
    {
        public double Size => size; // points
        public double Height => size * 96 / 72;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
