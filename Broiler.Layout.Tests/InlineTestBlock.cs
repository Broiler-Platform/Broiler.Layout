using System.Drawing;
using System.Globalization;
using System.Xml.Linq;
using Broiler.CSS;
using Broiler.Graphics.Color;
using Broiler.Graphics.Text;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A block of inline content, given as markup, for tests to share that say where words stand on their
/// lines: <c>aa &lt;b style='padding-left:5px'&gt;bb&lt;/b&gt;</c>. Its elements and texts become the
/// boxes that Broiler.HTML makes of them.
/// </summary>
/// <remarks>
/// The block's font is 16px and its lines 20px. Every character, the space among them, is half as wide as
/// the font is tall, 8px here: unlike that of <see cref="LayoutTestPage"/>, the font scales.
/// </remarks>
internal sealed class InlineTestBlock
{
    private static readonly Uri BaseUrl = new("file:///inline-test-block.html");

    private readonly TestEnvironment _environment;
    private readonly CssBox _root;

    /// <param name="content">The markup.</param>
    /// <param name="style">The declarations of the block, as <c>text-align:right</c>.</param>
    /// <param name="width">The width of the block's content.</param>
    /// <param name="prepare">What to do before the block is laid out that markup cannot say.</param>
    /// <param name="fontOf">The font of a size in points, if not the one of the remarks.</param>
    internal InlineTestBlock(
        string content, string style = "", int width = 151, Action<InlineTestBlock>? prepare = null, Func<double, ILayoutFont>? fontOf = null)
    {
        _environment = new TestEnvironment(fontOf ?? (static size => new TestFont(size)));
        _root = new CssBox(null, new HtmlTag("div", false, null), BaseUrl)
        {
            Display = CssConstants.Block,
            Size = new SizeF(1024, 768),
            LayoutEnvironment = _environment,
        };

        Block = new CssBox(_root, new HtmlTag("div", false, null), BaseUrl) { Display = CssConstants.Block };
        LayoutTestPage.Style(Block, $"width:{width}px;font-size:16px;line-height:20px;{style}");
        Fill(Block, XElement.Parse($"<div>{content}</div>", LoadOptions.PreserveWhitespace));
        prepare?.Invoke(this);
        Layout();
    }

    internal CssBox Block { get; }

    /// <summary>
    /// How far each word starts from the left of the block's content, in the order of the text, the lines
    /// apart by a bar: <c>0 24 | 0</c>. A space that is a word of its own is left out.
    /// </summary>
    internal string Lefts => LeftsOf(Block);

    /// <summary>
    /// The same for this block and all the boxes in it that have words on lines of their own, in the order of the
    /// markup, apart by two bars: <c>0 24 | 0 || 60</c>.
    /// </summary>
    internal string AllLefts => string.Join(" || ", Descendants(Block).Prepend(Block)
        .Where(box => box.LineBoxes.Exists(line => line.Words.Count > 0)).Select(LeftsOf));

    private string LeftsOf(CssBox box) => string.Join(" | ", box.LineBoxes.Select(line => string.Join(' ',
        line.Words.Where(word => !word.IsSpaces || word.IsImage).Select(word => Number(word.Left - Block.ClientLeft)))));

    /// <summary>
    /// How far each word in the block, on lines of its own or of a box in it, is from the top of the block's content, in
    /// the order of the markup: <c>42 58</c>. Words that are not displayed are left out.
    /// </summary>
    internal string Tops => string.Join(' ', Displayed(Block).SelectMany(box => box.Words)
        .Where(word => !word.IsSpaces || word.IsImage).Select(word => Number(word.Top - Block.ClientTop)));

    /// <summary>
    /// Where the block and the elements in it are, in the order of the markup and without the inline ones
    /// (<see cref="LayoutTestPage.Boxes"/>).
    /// </summary>
    internal string Boxes => LayoutTestPage.Boxes(Descendants(Block).Prepend(Block)
        .Where(box => box.HtmlTag != null && box.Display != CssConstants.Inline).ToArray());

    /// <summary>Lays the block out, again after the first time, and fails if layout reports an error.</summary>
    internal void Layout()
    {
        _root.PerformLayout(_environment);
        Assert.Empty(_environment.Errors);
    }

    /// <summary>The one box of the element <paramref name="name"/>.</summary>
    internal CssBox Element(string name) => Descendants(Block).Single(box => box.HtmlTag?.Name == name);

    /// <summary>
    /// The left and the width of the one rectangle the element <paramref name="name"/> has on the block's
    /// lines, from the left of the block's content.
    /// </summary>
    internal (double Left, double Width) RectangleOf(string name)
    {
        var rectangle = Element(name).Rectangles.Values.Single();
        return (rectangle.X - Block.ClientLeft, rectangle.Width);
    }

    /// <summary>
    /// How far each element <paramref name="name"/> starts from the left of the block's content, in the order
    /// of the text: a box placed on its line whole, or a positioned one.
    /// </summary>
    internal string LeftsOf(string name) => string.Join(' ', Descendants(Block).Where(box => box.HtmlTag?.Name == name).Select(box =>
    {
        // Its background is painted where its rectangle on the line is, and what is in it goes by its own place.
        foreach (var rectangle in box.Rectangles.Values)
            Assert.Equal(rectangle.X, box.Location.X, 0.01);

        return Number(box.Location.X - Block.ClientLeft);
    }));

    /// <summary>
    /// Fails unless the words start at <paramref name="expected"/> (<see cref="Lefts"/>), to a tenth of a
    /// pixel: Chromium, where the numbers are measured, puts them on 64ths.
    /// </summary>
    internal static void AssertLefts(string expected, string content, string style = "", int width = 151) =>
        new InlineTestBlock(content, style, width).AssertLefts(expected);

    /// <inheritdoc cref="AssertLefts(string, string, string, int)"/>
    internal void AssertLefts(string expected) => AssertNear(expected, Lefts);

    /// <summary>Fails unless the elements <paramref name="name"/> start at <paramref name="expected"/> (<see cref="LeftsOf(string)"/>).</summary>
    internal void AssertLeftsOf(string name, string expected) => AssertNear(expected, LeftsOf(name));

    /// <summary>
    /// Fails unless the numbers in <paramref name="actual"/> are the expected ones, to a tenth of a pixel, with
    /// the bars between the same ones.
    /// </summary>
    internal static void AssertNear(string expected, string actual)
    {
        string[] wanted = expected.Split(' '), found = actual.Split(' ');

        bool same = wanted.Length == found.Length && wanted.Zip(found).All(pair => pair.First == pair.Second
            || (pair.First != "|" && pair.Second != "|" && Math.Abs(Parse(pair.First) - Parse(pair.Second)) < 0.11));

        Assert.True(same, $"Expected: {expected}\nActual:   {actual}");
    }

    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static double Parse(string number) => double.Parse(number, CultureInfo.InvariantCulture);

    private static void Fill(CssBox parent, XElement element)
    {
        foreach (var node in element.Nodes())
        {
            var child = node as XElement;
            var tag = child == null ? null : new HtmlTag(child.Name.LocalName, false, null);
            var box = tag is { Name: "img" } ? new CssBoxImage(parent, tag, BaseUrl) : new CssBox(parent, tag, BaseUrl);
            box.InheritStyle();
            box.Display = CssConstants.Inline;

            if (child != null)
            {
                LayoutTestPage.Style(box, (string?)child.Attribute("style") ?? "");
                Fill(box, child);
            }
            else
            {
                box.Text = ((XText)node).Value.AsMemory();
                box.ParseToWords();
            }
        }
    }

    private static IEnumerable<CssBox> Descendants(CssBox box) =>
        box.Boxes.SelectMany(child => Descendants(child).Prepend(child));

    /// <summary>The box and those in it, without what is not displayed.</summary>
    private static IEnumerable<CssBox> Displayed(CssBox box) =>
        box.Display == CssConstants.None ? [] : box.Boxes.SelectMany(Displayed).Prepend(box);

    private sealed class TestEnvironment(Func<double, ILayoutFont> fontOf) : ILayoutEnvironment
    {
        internal List<string> Errors { get; } = [];

        public ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => fontOf(size);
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
        public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => new LayoutTestPage.ImageLoader(onComplete);
        public bool AvoidAsyncImagesLoading => true;
        public bool AvoidImagesLateLoading => true;
        public BColor ParseColor(string value) => default;
        public bool AvoidGeometryAntialias => false;
        public string FormatListMarker(int number, string style) => string.Empty;
        public void RequestRefresh(bool relayout) { }
        public void ReportLayoutError(string message, Exception? exception = null) => Errors.Add($"{message} {exception}");
    }

    /// <summary>A font of a size in points, as tall in pixels as that is.</summary>
    private sealed class TestFont(double size) : ILayoutFont
    {
        public double Size => size;
        public double Height => size * 4 / 3;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
