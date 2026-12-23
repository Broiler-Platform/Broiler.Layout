using System;
using System.Drawing;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// Pins CSS2.1 §10.3.7 (inline axis) / §10.6.4 (block axis) auto-margin centring for
/// absolutely-positioned and fixed boxes — <see cref="CssBox.ResolveOverconstrainedAutoMargins"/>.
/// When both opposing insets and a definite size are specified and <em>both</em> margins on that
/// axis are <c>auto</c>, the auto margins take equal shares of the leftover space, centring the box
/// (the engine equivalent of <c>inset:0; margin:auto</c>). In the inline axis one <c>auto</c> margin
/// takes it all, and what width the box is makes no difference (see
/// <see cref="PositionedSideMarginTests"/>). A one-inset box, or one without <c>auto</c> margins, is left
/// to the existing rules — so ordinary abspos layout is unchanged.
/// </summary>
public sealed class AutoMarginCenteringTests
{
    private static readonly Uri BaseUrl = new("file:///auto-margin.html");

    private static CssBox Box(CssBox? parent, SizeF size, string position)
    {
        var b = new CssBox(parent, null, BaseUrl) { Location = new PointF(0, 0), Size = size, Position = position };
        if (parent == null)
            b.LayoutEnvironment = new FakeLayoutEnvironment();
        return b;
    }

    // A 100×100 box, insets all 0, margins all auto, definite size → both margins resolve to the
    // equal half-excess so the box centres in the 300×300 containing block.
    private static CssBox CenteredBox(string position = "fixed")
    {
        var root = Box(null, new SizeF(1000, 1000), "static");
        var b = Box(root, new SizeF(100, 100), position);
        b.Width = "100px";
        b.Height = "100px";
        b.Left = "0"; b.Right = "0"; b.Top = "0"; b.Bottom = "0";
        b.MarginLeft = "auto"; b.MarginRight = "auto";
        b.MarginTop = "auto"; b.MarginBottom = "auto";
        return b;
    }

    [Theory]
    [InlineData("fixed")]
    [InlineData("absolute")]
    public void BothInsets_BothMarginsAuto_DefiniteSize_Centres(string position)
    {
        var b = CenteredBox(position);
        b.ResolveOverconstrainedAutoMargins(300, 300);
        // excess = 300 - 0 - 0 - 100 = 200 → each margin 100.
        Assert.Equal(100, b.ActualMarginLeft, 3);
        Assert.Equal(100, b.ActualMarginRight, 3);
        Assert.Equal(100, b.ActualMarginTop, 3);
        Assert.Equal(100, b.ActualMarginBottom, 3);
    }

    [Fact(Timeout = 600000)]
    public void SurvivesAfterMarginAlreadyReadAsAuto()
    {
        // Reading ActualMargin* first rewrites the specified `auto` string to "0" (used value);
        // the centring must still recognise the margin was specified auto (latched flag).
        var b = CenteredBox();
        _ = b.ActualMarginLeft; _ = b.ActualMarginRight;
        _ = b.ActualMarginTop; _ = b.ActualMarginBottom;
        b.ResolveOverconstrainedAutoMargins(300, 300);
        Assert.Equal(100, b.ActualMarginLeft, 3);
        Assert.Equal(100, b.ActualMarginTop, 3);
    }

    [Fact(Timeout = 600000)]
    public void OnlyOneInset_NotTouched()
    {
        var b = CenteredBox();
        b.Right = "auto"; // only left is set → not over-constrained
        b.Bottom = "auto";
        b.ResolveOverconstrainedAutoMargins(300, 300);
        Assert.Equal(0, b.ActualMarginLeft, 3);
        Assert.Equal(0, b.ActualMarginTop, 3);
    }

    [Fact(Timeout = 600000)]
    public void NonAutoMargin_NotTouched()
    {
        var b = CenteredBox();
        b.MarginLeft = "5px"; // one margin non-auto → the other takes the space, no centring
        b.MarginTop = "5px";
        b.ResolveOverconstrainedAutoMargins(300, 300);
        Assert.Equal(5, b.ActualMarginLeft, 3);
        Assert.Equal(5, b.ActualMarginTop, 3);
    }

    [Fact(Timeout = 600000)]
    public void AutoWidth_NotCentredHorizontally()
    {
        var b = CenteredBox();
        b.Width = "auto"; // width auto → §10.3.7 solves for width, not margins
        b.Size = new SizeF(300, 100);
        b.ResolveOverconstrainedAutoMargins(300, 300);
        Assert.Equal(0, b.ActualMarginLeft, 3);
        // vertical still centres (height is definite)
        Assert.Equal(100, b.ActualMarginTop, 3);
    }

    [Fact(Timeout = 600000)]
    public void IntrinsicWidth_ShrinkWrapped_IsCentred()
    {
        // A `width: fit-content` box shrink-wraps (ResolveBlockUsedWidth resolves Size.Width before
        // positioning); the auto margins then centre that resolved size, just like an explicit width.
        var root = Box(null, new SizeF(1000, 1000), "static");
        var b = Box(root, new SizeF(100, 100), "fixed");
        b.Width = "fit-content";              // intrinsic keyword, size already resolved to 100 above
        b.Height = "100px";
        b.Left = "0"; b.Right = "0"; b.Top = "0"; b.Bottom = "0";
        b.MarginLeft = "auto"; b.MarginRight = "auto";
        b.MarginTop = "auto"; b.MarginBottom = "auto";
        b.ResolveOverconstrainedAutoMargins(300, 300);
        // excess = 300 - 0 - 0 - 100 = 200 → each margin 100.
        Assert.Equal(100, b.ActualMarginLeft, 3);
        Assert.Equal(100, b.ActualMarginRight, 3);
    }

    [Fact(Timeout = 600000)]
    public void AutoWidth_HeldByMaxWidth_IsCentred()
    {
        var b = CenteredBox();
        b.Width = "auto";
        b.MaxWidth = "100px"; // §10.4: the rules apply again with this for the width, which it is now
        b.ResolveOverconstrainedAutoMargins(300, 300);
        Assert.Equal(100, b.ActualMarginLeft, 3);
        Assert.Equal(100, b.ActualMarginRight, 3);
    }

    [Fact(Timeout = 600000)]
    public void ExcessNegative_MarginsZero()
    {
        var root = Box(null, new SizeF(1000, 1000), "static");
        var b = Box(root, new SizeF(400, 100), "fixed");
        b.Width = "400px"; b.Height = "100px";
        b.Left = "0"; b.Right = "0"; b.Top = "0"; b.Bottom = "0";
        b.MarginLeft = "auto"; b.MarginRight = "auto";
        b.MarginTop = "auto"; b.MarginBottom = "auto";
        b.ResolveOverconstrainedAutoMargins(300, 300);
        // 400 wider than the 300 CB → negative excess clamps to 0.
        Assert.Equal(0, b.ActualMarginLeft, 3);
    }

    [Fact(Timeout = 600000)]
    public void AnotherHeight_CentresAgain()
    {
        // What the margins came to is not what they are specified as, even where nothing has read them.
        var b = CenteredBox();
        b.ResolveOverconstrainedAutoMargins(300, 300);
        b.ResolveOverconstrainedAutoMargins(300, 500);
        Assert.Equal(200, b.ActualMarginTop, 3);
        Assert.Equal(200, b.ActualMarginBottom, 3);
    }

    private sealed class FakeLayoutEnvironment : Broiler.Layout.ILayoutEnvironment
    {
        private static readonly Broiler.Graphics.Text.ILayoutFont TheFont = new FakeFont();
        public Broiler.Graphics.Text.ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => TheFont;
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

    private sealed class FakeFont : Broiler.Graphics.Text.ILayoutFont
    {
        public double Size => 16;
        public double Height => 16;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
