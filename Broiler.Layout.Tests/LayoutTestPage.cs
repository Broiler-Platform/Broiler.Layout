using System.Drawing;
using System.Globalization;
using System.Xml.Linq;
using Broiler.CSS;
using Broiler.Dom;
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
    private readonly Dictionary<string, CssBox> _boxes = [];
    private readonly Dictionary<string, (HtmlTag Tag, DomElement Element)> _brokenBoxes = [];

    internal LayoutTestPage(string width)
    {
        // As a host does for every page it parses. The thread may be in the mode of another test's document still,
        // and in quirks mode the body fills the view.
        DocumentModeContext.CurrentQuirksMode = false;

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

    /// <summary>The size of the view, 1024×768px unless this is set.</summary>
    internal SizeF View { set => _environment.ViewportSize = value; }

    /// <summary>Where the font draws a text (<see cref="ILayoutEnvironment.MeasureInk"/>), which it cannot tell unless this is set.</summary>
    internal Func<string, RectangleF> Ink { set => _environment.Ink = value; }

    /// <summary>The box <see cref="Add(string)"/> made of the element with this <c>id</c>.</summary>
    internal CssBox this[string id] => _boxes[id];

    /// <summary>
    /// Adds the boxes of <paramref name="markup"/>, well-formed XML, to the block, as the renderer makes
    /// them: an inline box for <c>b</c>, <c>i</c> and <c>span</c>, a box as large as its width and height
    /// say for a <c>canvas</c>, a table's boxes for its elements, and a block for any other.
    /// </summary>
    /// <remarks>
    /// The renderer puts lines that have a block beside them in an anonymous block, <c>_</c> here, and
    /// breaks an inline box around a block in it, or a line break, into parts. Those say which box they
    /// are parts <c>of</c>, and the block which box it was <c>in</c>.
    /// </remarks>
    internal void Add(string markup) =>
        Add(Block, new DomDocument().CreateElement("body"), XElement.Parse($"<_>{markup}</_>", LoadOptions.PreserveWhitespace));

    private void Add(CssBox parent, DomElement parentElement, XElement markup)
    {
        foreach (var node in markup.Nodes())
        {
            if (node is XText text)
            {
                var words = new CssBox(parent, null, BaseUrl) { Display = CssConstants.Inline, Text = text.Value.AsMemory() };
                words.InheritStyle();
                words.ParseToWords();
                continue;
            }

            var source = (XElement)node;
            string name = source.Name.LocalName;

            if (name == "_")
            {
                var lines = new CssBox(parent, null, BaseUrl) { Display = CssConstants.Block };
                lines.InheritStyle();
                Add(lines, parentElement, source);
                continue;
            }

            var tag = new HtmlTag(name, false, source.Attribute("src") is { } src ? new Dictionary<string, string> { ["src"] = src.Value } : null);
            DomElement? element = null;

            if (source.Attribute("of")?.Value is { } broken)
            {
                tag = BrokenBox(broken).Tag;
            }
            else
            {
                element = parentElement.OwnerDocument.CreateElement(name);
                (source.Attribute("in")?.Value is { } around ? BrokenBox(around).Element : parentElement).AppendChild(element);
            }

            var box = name == "img" ? new CssBoxImage(parent, tag, BaseUrl) : new CssBox(parent, tag, BaseUrl);
            box.SourceElement = element;
            box.InheritStyle();
            box.Display = name switch
            {
                "b" or "i" or "span" or "wbr" or "img" or "option" => CssConstants.Inline,
                "canvas" => CssConstants.InlineBlock,
                "table" => CssConstants.Table,
                "caption" => CssConstants.TableCaption,
                "tr" => CssConstants.TableRow,
                "td" => CssConstants.TableCell,
                _ => CssConstants.Block,
            };

            if (name == "canvas")
                box.IntrinsicReplacedSize = new SizeF(Number(source, "width"), Number(source, "height"));

            if (source.Attribute("style") is { } style)
                Style(box, style.Value);

            // A block-level image is inline in the anonymous block that Broiler.HTML puts around it.
            if (box is CssBoxImage image && box.Display == CssConstants.Block)
            {
                image.IsBlockLevel = true;
                box.Display = CssConstants.Inline;
            }

            if (source.Attribute("id") is { } id)
                _boxes.Add(id.Value, box);

            Add(box, element ?? parentElement, source);
        }

        (HtmlTag Tag, DomElement Element) BrokenBox(string key)
        {
            if (!_brokenBoxes.TryGetValue(key, out var box))
            {
                box = (new HtmlTag("span", false, null), parentElement.OwnerDocument.CreateElement("span"));
                parentElement.AppendChild(box.Element);
                _brokenBoxes.Add(key, box);
            }

            return box;
        }

        static float Number(XElement element, string attribute) =>
            float.Parse(element.Attribute(attribute)!.Value, CultureInfo.InvariantCulture);
    }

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

    /// <summary>
    /// Gives <paramref name="box"/> the declarations of <paramref name="style"/>, longhands but for
    /// <c>margin</c> and <c>padding</c>.
    /// </summary>
    internal static void Style(CssBox box, string style)
    {
        foreach (var declaration in style.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = declaration.IndexOf(':');
            string name = declaration[..colon], value = declaration[(colon + 1)..];

            if (name is not ("margin" or "padding"))
            {
                CssUtils.SetPropertyValue(box, name, value);
                continue;
            }

            string[] sides = value.Split(' ');
            string right = sides[Math.Min(1, sides.Length - 1)];
            CssUtils.SetPropertyValue(box, name + "-top", sides[0]);
            CssUtils.SetPropertyValue(box, name + "-right", right);
            CssUtils.SetPropertyValue(box, name + "-bottom", sides.Length > 2 ? sides[2] : sides[0]);
            CssUtils.SetPropertyValue(box, name + "-left", sides.Length > 3 ? sides[3] : right);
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

        internal Func<string, RectangleF> Ink { get; set; } = static _ => RectangleF.Empty;

        public ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => TheFont;
        public SizeF MeasureText(ILayoutFont font, string text) => new(8 * text.Length, 16);
        public RectangleF MeasureInk(ILayoutFont font, string text) => Ink(text);
        public double GetWhitespaceWidth(ILayoutFont font) => 8;

        public void MeasureText(ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth)
        {
            charFit = Math.Min(text.Length, (int)(maxWidth / 8));
            charFitWidth = 8 * charFit;
        }

        public SizeF ViewportSize { get; set; } = new(1024, 768);
        public SizeF PageSize => ViewportSize;
        public PointF RootLocation => PointF.Empty;
        public SizeF ActualSize { get; set; }
        public int MarginTop => 0;

        public ImageIntrinsics GetImageIntrinsics(object imageHandle) => default;
        public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => new ImageLoader(onComplete);
        public bool AvoidAsyncImagesLoading => true;
        public bool AvoidImagesLateLoading => true;

        public BColor ParseColor(string value) => default;
        public bool AvoidGeometryAntialias => false;
        public string FormatListMarker(int number, string style) => number + ".";
        public void RequestRefresh(bool relayout) { }
        public void ReportLayoutError(string message, Exception? exception = null) => Errors.Add($"{message} {exception}");
    }

    private sealed class TestFont : ILayoutFont
    {
        public double Size => 12; // points
        public double Height => 16;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }

    /// <summary>Every image that has an address is there, and the page says how large it is.</summary>
    private sealed class ImageLoader(Action<object?, RectangleF, bool> onComplete) : ILayoutImageLoader
    {
        public object? Image { get; private set; }
        public RectangleF Rectangle => RectangleF.Empty;

        public void LoadImage(string src, IReadOnlyDictionary<string, string>? attributes, Uri baseUrl)
        {
            Image = string.IsNullOrEmpty(src) ? null : new object();
            onComplete(Image, RectangleF.Empty, false);
        }

        public void Dispose() { }
    }
}
