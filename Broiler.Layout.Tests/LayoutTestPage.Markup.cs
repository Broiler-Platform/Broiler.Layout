using System.Drawing;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Broiler.CSS;
using Broiler.Dom;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <content>Boxes from markup, for tests whose pages are easier to read that way.</content>
internal sealed partial class LayoutTestPage
{
    private readonly Dictionary<string, CssBox> _boxes = [];
    private readonly Dictionary<string, (HtmlTag Tag, DomElement Element)> _brokenBoxes = [];

    /// <summary>The box <see cref="Add(string)"/> made of the element with this <c>id</c>.</summary>
    [IndexerName("BoxById")]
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
                Style(box, Longhands(style.Value));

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

    /// <summary>
    /// The declarations of <paramref name="style"/> with <c>margin</c> and <c>padding</c> as those of the four
    /// sides, as layout gets them.
    /// </summary>
    private static string Longhands(string style) => string.Join(';', style.Split(';').Select(declaration =>
    {
        string[] parts = declaration.Split(':');

        if (parts[0] is not ("margin" or "padding"))
            return declaration;

        string[] sides = parts[1].Split(' ');
        string right = sides[Math.Min(1, sides.Length - 1)];

        return $"{parts[0]}-top:{sides[0]};{parts[0]}-right:{right};"
             + $"{parts[0]}-bottom:{(sides.Length > 2 ? sides[2] : sides[0])};{parts[0]}-left:{(sides.Length > 3 ? sides[3] : right)}";
    }));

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
