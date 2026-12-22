using System;
using System.Drawing;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// Pins the native CSS <c>zoom</c> length increment: absolute (<c>px</c>/…) and <c>rem</c> used lengths
/// scale by <see cref="CssBoxProperties.EffectiveZoom"/> (padding, margin, border width, box size);
/// font-relative (<c>em</c>) lengths scale through the zoomed font metrics (once, not twice); percentages
/// resolve against their zoomed basis and are not re-scaled here; the terms of a calculation each scale by
/// their unit, in the parser. Gated by <see cref="NativeZoom"/>.
/// </summary>
public sealed class ZoomLengthTests
{
    private static readonly Uri BaseUrl = new("file:///zoom-len.html");

    private static CssBox Root()
    {
        var root = new CssBox(null, null, BaseUrl) { Location = new PointF(0, 0), Size = new SizeF(400, 400) };
        root.LayoutEnvironment = new EchoFontEnvironment();
        root.FontSize = "16px";
        return root;
    }

    private static CssBox Box(CssBox parent, string zoom = "normal")
    {
        var b = new CssBox(parent, null, BaseUrl) { Location = new PointF(0, 0), Size = new SizeF(200, 200), Zoom = zoom };
        b.FontSize = "16px";
        return b;
    }

    private static CssBox ZoomedRoot(string fontSize)
    {
        var root = Root();
        root.Zoom = "2";
        root.FontSize = fontSize;
        Box(root); // the root has no tag, so an only child would count as the root element
        return root;
    }

    private static void WithNativeZoom(Action body)
    {
        var prev = NativeZoom.Enabled;
        NativeZoom.Enabled = true;
        try { body(); }
        finally { NativeZoom.Enabled = prev; }
    }

    [Fact(Timeout = 600000)]
    public void AbsolutePadding_Margin_Border_Scale_By_EffectiveZoom()
    {
        var box = Box(Root(), "2");
        box.PaddingLeft = "10px";
        box.MarginTop = "8px";
        box.BorderLeftWidth = "3px";
        box.BorderLeftStyle = "solid";

        WithNativeZoom(() =>
        {
            Assert.Equal(20, box.ActualPaddingLeft, 3);
            Assert.Equal(16, box.ActualMarginTop, 3);
            Assert.Equal(6, box.ActualBorderLeftWidth, 3);
        });
    }

    [Fact(Timeout = 600000)]
    public void NestedZoom_Compounds_On_Lengths()
    {
        var outer = Box(Root(), "2");
        var inner = Box(outer, "1.5"); // effectiveZoom 3
        inner.PaddingLeft = "10px";

        WithNativeZoom(() => Assert.Equal(30, inner.ActualPaddingLeft, 3));
    }

    [Fact(Timeout = 600000)]
    public void EmLength_Scales_Once_Through_The_Zoomed_Font()
    {
        var plain = Box(Root());
        plain.PaddingLeft = "2em";                 // 2 × 16px font
        var zoomed = Box(Root(), "2");
        zoomed.PaddingLeft = "2em";                // 2 × (16px × 2) font — scaled once, via the font

        WithNativeZoom(() =>
            Assert.Equal(2.0, zoomed.ActualPaddingLeft / plain.ActualPaddingLeft, 3));
    }

    [Theory(Timeout = 600000)]
    [InlineData("calc(1em + 4px)", 40)]   // (16 + 4) × 2
    [InlineData("calc(1lh + 4px)", 48)]   // (20 + 4) × 2, by the line height of the box
    [InlineData("calc(1rlh + 4px)", 68)]  // (30 + 4) × 2, by that of the root
    public void Calculation_Scales_Each_Term_Once_As_The_First_Length_Resolved(string padding, double expected)
    {
        // The parser zooms the terms of a calculation. The font size and the line heights, which this
        // padding is the first to need, were parsed while it did, so they were zoomed there and by their
        // own box, and stayed cached like that: on the box, and on the root, which has no zoom.
        var root = Root();
        root.LineHeight = "30px";
        Box(root); // the root has no tag, so an only child would count as the root element
        var box = Box(root, "2");
        box.LineHeight = "20px";
        box.PaddingLeft = padding;

        WithNativeZoom(() =>
        {
            Assert.Equal(expected, box.ActualPaddingLeft, 3);

            Assert.Equal(32, box.GetEmHeight(), 3);
            Assert.Equal(40, box.ActualLineHeight, 3);
            Assert.Equal(16, root.GetEmHeight(), 3);
            Assert.Equal(30, root.ActualLineHeight, 3);
        });
    }

    [Theory(Timeout = 600000)]
    [InlineData("10px")]
    [InlineData("2em")]
    [InlineData("calc(1em + 4px)")]
    public void Calculation_Scales_Each_Term_Once_After_Another_Length(string margin)
    {
        var box = Box(Root(), "2");
        box.MarginTop = margin;
        box.PaddingLeft = "calc(1em + 4px)";

        WithNativeZoom(() =>
        {
            _ = box.ActualMarginTop;
            Assert.Equal(40, box.ActualPaddingLeft, 3);
        });
    }

    [Fact(Timeout = 600000)]
    public void Calculation_Scales_Each_Term_Once_After_A_Calculated_Gap()
    {
        // Gaps and insets are resolved by ParseUsedLength, not by the same method as the padding.
        var box = Box(Root(), "2");
        box.ColumnGap = "calc(1em + 4px)";
        box.PaddingLeft = "calc(1em + 4px)";

        WithNativeZoom(() =>
        {
            Assert.Equal(40, box.ResolveColumnGap(), 3);
            Assert.Equal(40, box.ActualPaddingLeft, 3);
        });
    }

    /// <summary>Lengths of a box that can be a calculation, by property, and the used value of each.</summary>
    private static readonly Dictionary<string, Func<CssBox, double>> UsedLengths = new()
    {
        ["line-height"] = box => box.ActualLineHeight,
        ["border-top-width"] = box => box.ActualBorderTopWidth,
        ["border-right-width"] = box => box.ActualBorderRightWidth,
        ["border-bottom-width"] = box => box.ActualBorderBottomWidth,
        ["border-left-width"] = box => box.ActualBorderLeftWidth,
        ["outline-width"] = box => box.ActualOutlineWidth,
        ["outline-offset"] = box => box.ActualOutlineOffset,
        ["padding-left"] = box => box.ActualPaddingLeft,
    };

    /// <summary>A box with a 16px font and <paramref name="zoom"/>, and with <paramref name="length"/> for all of them.</summary>
    private static CssBox BoxOf(string length, string zoom)
    {
        var box = Box(Root(), zoom);
        box.BorderTopStyle = box.BorderRightStyle = box.BorderBottomStyle = box.BorderLeftStyle = box.OutlineStyle = "solid";

        foreach (string property in UsedLengths.Keys)
            CssUtils.SetPropertyValue(box, property, length);

        return box;
    }

    [Theory(Timeout = 600000)]
    [InlineData("calc(1em + 4px)", 40)]    // (16 + 4) × 2
    [InlineData("calc(2px + 2px)", 8)]     // (2 + 2) × 2
    [InlineData("calc(1rem + 4px)", 40)]
    [InlineData("max(10px, 0.5em)", 20)]   // the larger of 10 × 2 and 0.5 × 32
    [InlineData("3px", 6)]                 // from here on controls, which were right before, too
    [InlineData("1em", 32)]
    public void Borders_And_Outlines_Scale_Each_Term_Once(string length, double expected)
    {
        // Of a calculation only the font was zoomed: calc(1em + 4px) was 36px, and calc(2px + 2px) 4px.
        var box = BoxOf(length, "2");

        WithNativeZoom(() => Assert.All(UsedLengths, used => Assert.Equal(expected, used.Value(box), 3)));
    }

    [Theory(Timeout = 600000)]
    [InlineData("line-height")]
    [InlineData("border-top-width")]
    [InlineData("border-right-width")]
    [InlineData("border-bottom-width")]
    [InlineData("border-left-width")]
    [InlineData("outline-width")]
    [InlineData("outline-offset")]
    [InlineData("padding-left")]
    public void Calculations_Scale_Each_Term_Once_Whichever_Is_Resolved_First(string first)
    {
        // The first one resolves the font. If the parser had its zoom set by then, that would be zoomed twice, and
        // every length after it would be 72px instead of 40px.
        var box = BoxOf("calc(1em + 4px)", "2");

        WithNativeZoom(() =>
        {
            Assert.Equal(40, UsedLengths[first](box), 3);
            Assert.Equal(32, box.GetEmHeight(), 3);
            Assert.All(UsedLengths, used => Assert.Equal(40, used.Value(box), 3));
        });
    }

    [Fact(Timeout = 600000)]
    public void Calculations_Disabled_Unscaled()
    {
        var box = BoxOf("calc(1em + 4px)", "2");

        Assert.All(UsedLengths, used => Assert.Equal(20, used.Value(box), 3));
    }

    [Theory(Timeout = 600000)]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    public void Borders_Scale_In_A_Vertical_Writing_Mode(string writingMode)
    {
        // Layout reads the borders of such a box by another way, which had no zoom at all: the box was 136px by 61px.
        var root = Root();
        root.Display = "block";
        var box = Box(root, "2");
        box.Display = "block";
        box.WritingMode = writingMode;
        box.Width = "50px";
        box.Height = "30px";
        box.BorderLeftWidth = "calc(1em + 4px)";
        box.BorderLeftStyle = "solid";
        box.BorderTopWidth = "1px";
        box.BorderTopStyle = "solid";

        WithNativeZoom(() => root.PerformLayout(root.LayoutEnvironment!));

        Assert.Equal(140, box.Size.Width, 1);  // ((16 + 4) + 50) × 2
        Assert.Equal(62, box.Size.Height, 1);  // (1 + 30) × 2
    }

    [Theory(Timeout = 600000)]
    [InlineData("calc(1em + 4px)", 40)]  // (16 + 4) × 2
    [InlineData("max(1em, 30px)", 60)]   // 30 × 2, not the 32px of the zoomed font
    [InlineData("calc(10px + 10px)", 40)]
    [InlineData("1.5rem", 48)]           // 24 × 2
    [InlineData("calc(1.5rem)", 48)]
    [InlineData("1rlh", 60)]             // the 30px of the root × 2
    [InlineData("calc(1rlh + 4px)", 68)] // (30 + 4) × 2
    [InlineData("1.5lh", 72)]            // 1.5 × the 24px of the parent × 2
    [InlineData("calc(1lh + 4px)", 56)]  // (24 + 4) × 2
    // Right before, too.
    [InlineData("20px", 40)]
    [InlineData("1.5", 48)]
    [InlineData("150%", 48)]
    public void LineHeight_Scales_Each_Term_Once(string lineHeight, double expected)
    {
        var root = Root();
        root.LineHeight = "30px";
        Box(root); // the root has no tag, so an only child would count as the root element
        var parent = Box(root);
        parent.LineHeight = "24px";
        var box = Box(parent, "2");
        box.LineHeight = lineHeight;

        WithNativeZoom(() =>
        {
            Assert.Equal(expected, box.ActualLineHeight, 3);

            // What it goes by is looked up on the way, and stays cached.
            Assert.Equal(32, box.GetEmHeight(), 3);
            Assert.Equal(24, parent.ActualLineHeight, 3);
            Assert.Equal(30, root.ActualLineHeight, 3);
        });
    }

    [Fact(Timeout = 600000)]
    public void LineHeight_Scales_Each_Term_Once_As_The_First_To_Need_That_Of_The_Root()
    {
        // The parent above has a line height of its own, and resolving that resolves the root's. This one has
        // none, so the root's is looked up for the box, which must happen before the parser has its zoom.
        var root = Root();
        root.LineHeight = "30px";
        Box(root);
        var box = Box(Box(root), "2");
        box.LineHeight = "calc(1rlh + 4px)";

        WithNativeZoom(() =>
        {
            Assert.Equal(68, box.ActualLineHeight, 3);
            Assert.Equal(30, root.ActualLineHeight, 3);
        });
    }

    [Theory(Timeout = 600000)]
    [InlineData("1rlh", 180)]             // 30 × 2 × 1.5 × 2
    [InlineData("calc(1rlh + 4px)", 204)] // (30 + 4) × 6
    [InlineData("1.5lh", 216)]            // 1.5 × 24 × 6
    [InlineData("1.5rem", 144)]           // 24 × 6
    public void LineHeight_Scales_Once_By_Each_Zoom_From_The_Root_Down(string lineHeight, double expected)
    {
        // The line height of the root has the root's zoom, and that of the parent both of theirs.
        var root = Root();
        root.Zoom = "2";
        root.LineHeight = "30px";
        Box(root);
        var parent = Box(root, "1.5");
        parent.LineHeight = "24px";
        var box = Box(parent, "2");
        box.LineHeight = lineHeight;
        box.PaddingLeft = "1rlh";
        box.PaddingRight = "calc(1rlh + 4px)";

        WithNativeZoom(() =>
        {
            Assert.Equal(expected, box.ActualLineHeight, 3);
            Assert.Equal(180, box.ActualPaddingLeft, 3);
            Assert.Equal(204, box.ActualPaddingRight, 3);
            Assert.Equal(60, root.ActualLineHeight, 3);
        });
    }

    [Theory(Timeout = 600000)]
    [InlineData("medium", "1rem", 32)]             // 16 × 2, by the initial font size
    [InlineData("medium", "5rem", 160)]            // 80 × 2
    // Right before, too.
    [InlineData("medium", "calc(1rem + 4px)", 40)] // (16 + 4) × 2
    [InlineData("16px", "1rem", 32)]               // 16 × 2
    [InlineData("125%", "1rem", 40)]               // 20 × 2
    public void RemLength_Scales_Once_Below_A_Zoomed_Root(string rootFontSize, string length, double expected)
    {
        var root = ZoomedRoot(rootFontSize);
        root.Display = "block";
        var padded = Box(root);
        padded.Display = "block";
        padded.PaddingLeft = length;
        var wide = Box(root);
        wide.Display = "block";
        wide.Width = length;

        WithNativeZoom(() =>
        {
            root.PerformLayout(root.LayoutEnvironment);
            Assert.Equal(expected, padded.ActualPaddingLeft, 3);
            Assert.Equal(expected, wide.Size.Width, 3);
        });
    }

    [Theory(Timeout = 600000)]
    [InlineData("medium")]
    [InlineData("xx-small")]
    [InlineData("small")]
    [InlineData("large")]
    [InlineData("xx-large")]
    [InlineData("larger")]
    [InlineData("smaller")]
    [InlineData("math")]
    [InlineData("")]     // not set, which counts as medium
    // Right before, too.
    [InlineData("16px")]
    [InlineData("125%")]
    public void RemLength_Scales_Once_By_Each_Zoom_From_The_Root_Down(string rootFontSize)
    {
        // What 1rem is without any zoom, so that this does not go by the size a keyword stands for.
        var plainRoot = Root();
        plainRoot.FontSize = rootFontSize;
        plainRoot.PaddingLeft = "1rem";
        double rem = plainRoot.ActualPaddingLeft;

        // A keyword is no length, so the font of the root gives its size, and that has the root's zoom.
        var root = ZoomedRoot(rootFontSize);
        var parent = Box(root);
        var box = Box(parent, "1.5");
        var inner = Box(box, "3");
        foreach (var b in new[] { root, parent, box, inner })
            b.PaddingLeft = "1rem";

        WithNativeZoom(() =>
        {
            Assert.Equal(rem * 9, inner.ActualPaddingLeft, 3); // × 2 × 1.5 × 3
            Assert.Equal(rem * 3, box.ActualPaddingLeft, 3);   // × 2 × 1.5
            Assert.Equal(rem * 2, parent.ActualPaddingLeft, 3);
            Assert.Equal(rem * 2, root.ActualPaddingLeft, 3);
        });
    }

    [Fact(Timeout = 600000)]
    public void OutlineWidth_And_Offset_Scale_By_EffectiveZoom()
    {
        // Paint-only lengths (increment 5): outline does not affect layout, but its used width/offset
        // still scale by the element's zoom so the painted outline tracks the zoomed box.
        var box = Box(Root(), "2");
        box.OutlineStyle = "solid";
        box.OutlineWidth = "3px";
        box.OutlineOffset = "5px";

        WithNativeZoom(() =>
        {
            Assert.Equal(6, box.ActualOutlineWidth, 3);
            Assert.Equal(10, box.ActualOutlineOffset, 3);
        });
    }

    [Fact(Timeout = 600000)]
    public void OutlineWidth_Keyword_Scales_By_EffectiveZoom()
    {
        var box = Box(Root(), "2");
        box.OutlineStyle = "solid";
        box.OutlineWidth = "thick"; // medium/thick keyword resolves to px, then scales like an absolute width

        WithNativeZoom(() => Assert.Equal(10, box.ActualOutlineWidth, 3)); // thick = 5px × 2
    }

    [Fact(Timeout = 600000)]
    public void ComputedStyleIr_Carries_EffectiveZoom_For_PaintOnly_Lengths()
    {
        // The paint layer resolves a few paint-only lengths (e.g. text-shadow offsets) from raw strings
        // rather than the zoomed box geometry, so the ComputedStyle IR carries EffectiveZoom as the hook
        // it scales them by. 1.0 while off; the compounded factor when a zoomed box is built.
        var zoomed = Box(Root(), "2");
        Assert.Equal(1.0, Broiler.Layout.IR.ComputedStyleBuilder.FromBox(zoomed).EffectiveZoom, 6); // flag off
        WithNativeZoom(() =>
            Assert.Equal(2.0, Broiler.Layout.IR.ComputedStyleBuilder.FromBox(zoomed).EffectiveZoom, 6));
    }

    [Fact(Timeout = 600000)]
    public void BorderRadius_Absolute_Scales_By_EffectiveZoom()
    {
        // Paint-only used length (increment 5): an absolute corner radius scales with the box's zoom.
        var box = Box(Root(), "2");
        box.CornerNwRadius = "8px";
        box.CornerSeRadius = "4px";

        WithNativeZoom(() =>
        {
            Assert.Equal(16, box.ActualCornerNw, 3);
            Assert.Equal(8, box.ActualCornerSe, 3);
        });
    }

    [Fact(Timeout = 600000)]
    public void BorderRadius_Percent_ResolvesAgainstZoomedBox_NotReScaled()
    {
        // A `%` radius resolves against the box's own (already zoom-scaled) border box, so it carries the
        // full factor and is not re-scaled: 25% of the 200px box width = 50, unchanged by the zoom flag.
        var box = Box(Root(), "2");
        box.CornerNwRadius = "25%"; // box Size.Width is 200

        WithNativeZoom(() => Assert.Equal(50, box.ActualCornerNw, 3));
    }

    [Theory(Timeout = 600000)]
    [InlineData("calc(1rem + 4px)", 40)]  // (16 + 4) × 2
    [InlineData("max(10px, 1.5em)", 48)]  // 1.5 × the 32px of the zoomed font, not twice that
    [InlineData("calc(25% + 4px)", 58)]   // 25% of the zoomed 200px, + 4 × 2
    public void BorderRadius_Calculation_Scales_Each_Term_Once(string radius, double expected)
    {
        var box = Box(Root(), "2");
        box.CornerNwRadius = radius;

        WithNativeZoom(() => Assert.Equal(expected, box.ActualCornerNw, 3));
    }

    [Fact(Timeout = 600000)]
    public void BorderRadius_Disabled_Unscaled()
    {
        var box = Box(Root(), "2");
        box.CornerNwRadius = "8px";
        Assert.Equal(8, box.ActualCornerNw, 3);
    }

    [Fact(Timeout = 600000)]
    public void Outline_Disabled_Unscaled()
    {
        var box = Box(Root(), "2");
        box.OutlineStyle = "solid";
        box.OutlineWidth = "3px";
        box.OutlineOffset = "5px";

        Assert.Equal(3, box.ActualOutlineWidth, 3);
        Assert.Equal(5, box.ActualOutlineOffset, 3);
    }

    [Fact(Timeout = 600000)]
    public void Disabled_LeavesLengths_Unscaled()
    {
        var box = Box(Root(), "2");
        box.PaddingLeft = "10px";
        box.BorderLeftWidth = "3px";
        box.BorderLeftStyle = "solid";

        Assert.Equal(10, box.ActualPaddingLeft, 3);
        Assert.Equal(3, box.ActualBorderLeftWidth, 3);
    }

    [Theory(Timeout = 600000)]
    [InlineData("medium", 16)]
    [InlineData("125%", 20)]
    public void Disabled_LeavesRemLengths_Unscaled(string rootFontSize, double expected)
    {
        var box = Box(ZoomedRoot(rootFontSize), "1.5");
        box.PaddingLeft = "1rem";

        Assert.Equal(expected, box.ActualPaddingLeft, 3);
    }

    private sealed class EchoFontEnvironment : ILayoutEnvironment
    {
        public Broiler.Graphics.Text.ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => new EchoFont(size);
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
