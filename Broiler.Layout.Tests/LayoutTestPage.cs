using System.Drawing;
using System.Globalization;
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
/// The font is 16px, every character is 8px wide, and a line is 16px tall, whatever size a box asks for, unless the page
/// scales its font.
/// </remarks>
internal sealed class LayoutTestPage
{
    private static readonly Uri BaseUrl = new("file:///layout-test-page.html");

    private readonly TestEnvironment _environment;

    /// <param name="width">The width of the block.</param>
    /// <param name="scalesFont">
    /// Whether the font has the size a box asks for, zoomed or not, as lengths in <c>em</c> need it, with characters and
    /// lines as much larger or smaller.
    /// </param>
    internal LayoutTestPage(string width, bool scalesFont = false)
    {
        _environment = new TestEnvironment(scalesFont);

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

    /// <summary>How far right and down what is on the page reaches, after a layout of it.</summary>
    internal SizeF Extent => _environment.ActualSize;

    /// <summary>Where the font draws a text (<see cref="ILayoutEnvironment.MeasureInk"/>), which it cannot tell unless this is set.</summary>
    internal Func<string, RectangleF> Ink { set => _environment.Ink = value; }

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
    /// Gives <paramref name="box"/> the declarations of <paramref name="style"/>. Of the shorthands that the
    /// style engine splits before layout sees them, it knows <c>margin</c>, <c>padding</c>, and a
    /// <c>border</c> of a width and a style.
    /// </summary>
    internal static void Style(CssBox box, string style)
    {
        string[] sides = ["top", "right", "bottom", "left"];

        foreach (var declaration in style.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = declaration.IndexOf(':');
            string name = declaration[..colon], value = declaration[(colon + 1)..];
            string[] values = value.Split(' ');

            for (int side = 0; side < 4 && name is "margin" or "padding"; side++)
            {
                // A side that is not given is as the one across from it, and the right one as the top one.
                int given = side < values.Length ? side : side == 3 && values.Length > 1 ? 1 : 0;
                CssUtils.SetPropertyValue(box, $"{name}-{sides[side]}", values[given]);
            }

            for (int side = 0; side < 4 && name == "border"; side++)
            {
                CssUtils.SetPropertyValue(box, $"border-{sides[side]}-width", values[0]);
                CssUtils.SetPropertyValue(box, $"border-{sides[side]}-style", values.Length > 1 ? values[1] : "none");
            }

            if (name is not ("margin" or "padding" or "border"))
                CssUtils.SetPropertyValue(box, name, value);
        }
    }

    /// <summary>A block for a <paramref name="tag"/> element in <paramref name="parent"/>, with the declarations of <paramref name="style"/>.</summary>
    internal static CssBox Tagged(CssBox parent, string tag, string style)
    {
        var box = new CssBox(parent, new HtmlTag(tag, false, null), BaseUrl) { Display = CssConstants.Block };
        Style(box, style);
        return box;
    }

    /// <summary>
    /// How far the border box of <paramref name="box"/> is from the left of the content box of
    /// <paramref name="container"/>, and how wide it is, to a tenth of a pixel.
    /// </summary>
    internal static (double Left, double Width) Place(CssBox container, CssBox box) =>
        (Math.Round(box.Location.X - container.ClientLeft, 1), Math.Round(box.Size.Width, 1));

    /// <summary>
    /// Adds a block with the declarations of <paramref name="style"/> to a box, and <paramref name="content"/>
    /// to that block. The calls are nested as the boxes are.
    /// </summary>
    internal static Action<CssBox> Item(string style, params Action<CssBox>[] content) => parent =>
    {
        var box = Styled(parent, style);
        foreach (var add in content)
            add(box);
    };

    /// <summary>
    /// How far each box in <paramref name="box"/> is from the top of its content box, and how tall it is, as
    /// <c>0+10 10+80</c>, with the same of what is in it in brackets after it. What an anonymous block holds
    /// stands in its place.
    /// </summary>
    internal static string Heights(CssBox box) =>
        string.Join(" ", box.Boxes.SelectMany(child => child.HtmlTag is null ? child.Boxes : [child])
            .Where(child => child.HtmlTag is not null).Select(child =>
            {
                string content = Heights(child);
                string height = $"{Rounded(child.Location.Y - box.ClientTop)}+{Rounded(child.Size.Height)}";
                return content.Length == 0 ? height : $"{height}({content})";
            }));

    /// <summary>
    /// How far each box in <paramref name="box"/> is from the left and from the top of its content box, and how
    /// wide and tall it is, as <c>0,0 20x40 100,0 20x40</c>, with the same of what is in it in brackets after it.
    /// </summary>
    internal static string Places(CssBox box) =>
        string.Join(" ", box.Boxes.Where(child => child.HtmlTag is not null).Select(child =>
        {
            string content = Places(child);
            string place = $"{Rounded(child.Location.X - box.ClientLeft)},{Rounded(child.Location.Y - box.ClientTop)} "
                + $"{Rounded(child.Size.Width)}x{Rounded(child.Size.Height)}";
            return content.Length == 0 ? place : $"{place}({content})";
        }));

    /// <summary><paramref name="value"/> to a tenth of a pixel, and never as <c>-0</c>.</summary>
    internal static string Rounded(double value) =>
        (Math.Round(value, 1, MidpointRounding.AwayFromZero) + 0.0).ToString(CultureInfo.InvariantCulture);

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

    /// <summary>
    /// Where <paramref name="boxes"/> are, each as <c>left,top,width,height</c> of its border box from the top
    /// left of the page, to a tenth of a pixel.
    /// </summary>
    internal static string Boxes(params CssBox[] boxes) => string.Join(" ", boxes.Select(box => string.Create(
        CultureInfo.InvariantCulture, $"{box.Location.X:0.#},{box.Location.Y:0.#},{box.Size.Width:0.#},{box.Size.Height:0.#}")));

    /// <summary>
    /// Where the items of a grid with the declarations of <paramref name="style"/> are, alone on a page that is 800px wide:
    /// one box, 20px tall, with the declarations of each of <paramref name="items"/>.
    /// </summary>
    internal static string GridItems(string style, params string[] items)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;" + style);
        var boxes = Array.ConvertAll(items, item => Styled(grid, "height:20px;" + item));
        page.Layout();
        return Boxes(boxes);
    }

    /// <summary>
    /// Where each box in <paramref name="box"/> is on the page and how large, as <c>0,0 30x40</c>, with the same of
    /// what is in it in brackets after it. An inline box, and a row of a table and a group of them, have no place of their
    /// own, and what is in them stands for them.
    /// </summary>
    internal static string PlacesOnThePage(CssBox box) =>
        string.Join(" ", box.Boxes.Where(child => child.HtmlTag is not null).Select(child =>
        {
            string content = PlacesOnThePage(child);

            if (child.Display is CssConstants.Inline or CssConstants.TableRow || AnonymousTableBoxes.IsRowGroup(child.Display))
                return content;

            string place = $"{Rounded(child.Location.X)},{Rounded(child.Location.Y)} "
                + $"{Rounded(child.Size.Width)}x{Rounded(child.ActualBottom - child.Location.Y)}";
            return content.Length == 0 ? place : $"{place}({content})";
        }).Where(static place => place.Length > 0));

    /// <summary>
    /// Puts <paramref name="content"/> in an 800px wide block, and asserts its <see cref="PlacesOnThePage"/> after one layout
    /// and after another.
    /// </summary>
    internal static void AssertPlaces(string expected, params Action<CssBox>[] content)
    {
        var page = new LayoutTestPage("800px");

        foreach (var add in content)
            add(page.Block);

        page.Layout();
        Assert.Equal(expected, PlacesOnThePage(page.Block));
        page.AssertNothingWaits();
        page.Layout();
        Assert.Equal("again: " + expected, "again: " + PlacesOnThePage(page.Block));
        page.AssertNothingWaits(" after another layout");
    }

    /// <summary>Lays the page out, and fails if layout reports an error, which it goes on after.</summary>
    internal void Layout()
    {
        _environment.ActualSize = SizeF.Empty;
        Root.PerformLayout(_environment);
        Assert.Empty(_environment.Errors);
    }

    /// <summary>
    /// Fails if a box on the page still waits for a layout at the height its flex container has settled on
    /// (<see cref="CssBox.NeedsLayoutAtItsHeight"/>), or it or something in it for any at all
    /// (<see cref="CssBox.WaitsToBeLaidOut"/>, <see cref="CssBox.HasWaitingContent"/>,
    /// <see cref="CssBox.HasUnfinishedContent"/>). After a layout of the page none does.
    /// </summary>
    internal void AssertNothingWaits(string where = "") => AssertNothingWaits(Root, where);

    private static void AssertNothingWaits(CssBox box, string where)
    {
        Assert.False(box.NeedsLayoutAtItsHeight, "a box waits for a layout at its height" + where);
        Assert.False(box.WaitsToBeLaidOut, "a positioned box waits to be laid out" + where);
        Assert.False(box.HasWaitingContent, "what is in a column waits to be laid out" + where);
        Assert.False(box.HasUnfinishedContent, "something in a box waits to be finished" + where);

        foreach (var child in box.Boxes)
            AssertNothingWaits(child, where);
    }

    private sealed class TestEnvironment(bool scalesFont) : ILayoutEnvironment
    {
        private static readonly ILayoutFont TheFont = new TestFont(12);

        internal List<string> Errors { get; } = [];

        internal Func<string, RectangleF> Ink { get; set; } = static _ => RectangleF.Empty;

        public ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) =>
            scalesFont ? new TestFont(size) : TheFont;

        public SizeF MeasureText(ILayoutFont font, string text) => new((float)(CharacterWidth(font) * text.Length), (float)font.Height);
        public RectangleF MeasureInk(ILayoutFont font, string text) => Ink(text);
        public double GetWhitespaceWidth(ILayoutFont font) => CharacterWidth(font);

        public void MeasureText(ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth)
        {
            charFit = Math.Min(text.Length, (int)(maxWidth / CharacterWidth(font)));
            charFitWidth = CharacterWidth(font) * charFit;
        }

        private static double CharacterWidth(ILayoutFont font) => font.Height / 2;

        public SizeF ViewportSize { get; set; } = new(1024, 768);
        public SizeF PageSize => ViewportSize;
        public PointF RootLocation => PointF.Empty;
        public SizeF ActualSize { get; set; }
        public int MarginTop => 0;

        public ImageIntrinsics GetImageIntrinsics(object imageHandle) => (ImageIntrinsics)imageHandle;
        public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => new ImageLoader(onComplete);
        public bool AvoidAsyncImagesLoading => true;
        public bool AvoidImagesLateLoading => true;

        public BColor ParseColor(string value) => default;
        public bool AvoidGeometryAntialias => false;
        public string FormatListMarker(int number, string style) => number + ".";
        public void RequestRefresh(bool relayout) { }
        public void ReportLayoutError(string message, Exception? exception = null) => Errors.Add($"{message} {exception}");
    }

    /// <summary>Finds an image of the size its source names, as <c>20x10</c>, and none for any other source.</summary>
    internal sealed class ImageLoader(Action<object?, RectangleF, bool> onComplete) : ILayoutImageLoader
    {
        public object? Image { get; private set; }
        public RectangleF Rectangle => RectangleF.Empty;

        public void LoadImage(string src, IReadOnlyDictionary<string, string>? attributes, Uri baseUrl)
        {
            if (src?.Split('x') is [var width, var height])
                Image = new ImageIntrinsics(int.Parse(width), int.Parse(height), HasIntrinsicRatio: true);

            onComplete(Image, Rectangle, false);
        }

        public void Dispose() { }
    }

    private sealed class TestFont(double size) : ILayoutFont
    {
        public double Size => size; // points
        public double Height => size * 4 / 3;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
