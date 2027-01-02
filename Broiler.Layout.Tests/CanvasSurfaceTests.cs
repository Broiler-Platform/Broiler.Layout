using System.Drawing;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A canvas on which a script draws is an image in the layout. The host names what is drawn by a number, as it changes while the
/// document stays as it is.
/// </summary>
/// <remarks>It was a PNG in the document (<c>data-broiler-canvas-bitmap</c>), so each picture of an animation was another document.</remarks>
public sealed class CanvasSurfaceTests
{
    private static readonly Uri BaseUrl = new("https://example.test/");

    private static CssBox Canvas(string? surface, string tag = "canvas", CssBox? parent = null)
    {
        var attributes = new Dictionary<string, string> { ["width"] = "40", ["height"] = "20" };
        if (surface is not null)
            attributes[CssBoxHelper.CanvasSurfaceAttribute] = surface;
        return CssBoxHelper.CreateBox(new HtmlTag(tag, false, attributes), BaseUrl, parent);
    }

    [Theory]
    [InlineData("7", true)]
    [InlineData("18446744073709551615", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("-1", false)]
    [InlineData(" 7", false)]
    [InlineData("data:image/png;base64,AAAA", false)]
    public void A_Canvas_With_A_Number_Is_An_Image(string? surface, bool isImage) =>
        Assert.Equal(isImage, Canvas(surface) is CssBoxImage);

    /// <summary>The attribute is for canvases. On anything else, a page may have written it itself.</summary>
    [Fact]
    public void No_Other_Element_Is() => Assert.IsNotType<CssBoxImage>(Canvas("7", "div"));

    /// <summary>
    /// The host is asked for the surface, with the natural size of the canvas: its picture can have another size for a moment, or there
    /// is none yet. Nothing is loaded.
    /// </summary>
    [Theory]
    [InlineData("", 40, 20)]
    [InlineData("width:80px", 80, 40)]
    [InlineData("width:80px;height:10px", 80, 10)]
    [InlineData("max-width:10px", 10, 5)]
    public void The_Host_Has_The_Picture_And_The_Canvas_Its_Size(string style, double width, double height)
    {
        var environment = new Environment();
        var root = new CssBox(null, new HtmlTag("div", false, null), BaseUrl)
        {
            Display = "block",
            Size = new SizeF(1024, 768),
            LayoutEnvironment = environment,
        };
        var canvas = Canvas("7", parent: root);
        (canvas.Display, canvas.IntrinsicReplacedSize) = ("inline-block", new SizeF(40, 20));
        LayoutTestPage.Style(canvas, style);

        canvas.MeasureWordsSize(environment);
        canvas.MeasureWordsSize(environment);

        Assert.Equal(["surface 7 of 40x20"], environment.Asked);
        Assert.Equal((width, height), (canvas.Words[0].Width, canvas.Words[0].Height));
    }

    /// <summary>A loader of a host that knows nothing of canvases has no image for one.</summary>
    [Fact]
    public void A_Loader_Without_Surfaces_Has_No_Image()
    {
        var loader = new LoaderWithoutSurfaces();
        ((ILayoutImageLoader)loader).LoadSurface(7, new SizeF(40, 20));

        Assert.Equal("", loader.Source);
    }

    private sealed class Environment() : FixedFontLayoutEnvironment(measurePerCharacter: true), ILayoutEnvironment
    {
        public List<string> Asked { get; } = [];

        ILayoutImageLoader ILayoutEnvironment.CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => new Loader(this, onComplete);

        ImageIntrinsics ILayoutEnvironment.GetImageIntrinsics(object imageHandle) =>
            imageHandle is SizeF size ? new ImageIntrinsics(size.Width, size.Height, true, size.Width / size.Height, true) : default;
    }

    private sealed class Loader(Environment environment, Action<object?, RectangleF, bool> onComplete) : ILayoutImageLoader
    {
        public object? Image { get; private set; }
        public RectangleF Rectangle => RectangleF.Empty;

        public void LoadImage(string src, IReadOnlyDictionary<string, string>? attributes, Uri baseUrl) => environment.Asked.Add($"image {src}");

        public void LoadSurface(ulong id, SizeF size)
        {
            environment.Asked.Add($"surface {id} of {size.Width}x{size.Height}");
            Image = size;
            onComplete(Image, RectangleF.Empty, false);
        }

        public void Dispose() { }
    }

    private sealed class LoaderWithoutSurfaces : ILayoutImageLoader
    {
        public string? Source { get; private set; }
        public object? Image => null;
        public RectangleF Rectangle => RectangleF.Empty;
        public void LoadImage(string src, IReadOnlyDictionary<string, string>? attributes, Uri baseUrl) => Source = src;
        public void Dispose() { }
    }
}
