using System;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.IR;

/// <summary>
/// Creates a <see cref="ComputedStyle"/> snapshot from a <see cref="CssBoxProperties"/> instance.
/// This factory captures the current lazy-parsed computed values.
/// </summary>
internal static class ComputedStyleBuilder
{
    /// <summary>
    /// The <c>overflow</c> that a box is painted with, which is one keyword for both axes: a box that scrolls along one cuts
    /// off along the other as well, as that is <c>auto</c> there at the least (CSS Overflow 3 §3.1).
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Overflow 3 §3.3 / CSS 2.1 §11.1.1: the root element's overflow is
    /// applied to the viewport, and the root element's own used overflow
    /// becomes <c>visible</c>.  A clipping value on <c>&lt;html&gt;</c> must therefore not clip the element's
    /// own box — which, for a short document (e.g. an empty body with only
    /// absolutely positioned children), is much smaller than the viewport and
    /// would wrongly clip content that belongs on the canvas.  The viewport
    /// (== the render surface) provides the clip instead.
    /// </para>
    /// <para>
    /// Nor does a body cut the page off that has an overflow of its own beside that
    /// (<see cref="CssBox.ScrollsInPlaceOfTheViewport"/>).
    /// </para>
    /// <para>
    /// <c>clip</c> along one axis lets out what goes over the other edges of the box. One keyword cannot say that, so
    /// nothing is cut off there.
    /// </para>
    /// </remarks>
    private static string UsedOverflow(CssBoxProperties box, string? tagName)
    {
        if (string.Equals(tagName, "html", StringComparison.OrdinalIgnoreCase)
            || box is CssBox { ScrollsInPlaceOfTheViewport: true })
        {
            return CssConstants.Visible;
        }

        string x = box.OverflowX, y = box.OverflowY;

        if (x == y)
            return x;

        // Of two that scroll, `auto` says less, as it can be there for the other axis alone.
        if (CssBoxProperties.IsScrolled(x) && !(CssBoxProperties.IsScrolled(y) && x == CssConstants.Auto))
            return x;

        return CssBoxProperties.IsScrolled(y) ? y : CssConstants.Visible;
    }

    /// <summary>
    /// Snapshots the computed style of a CssBox, capturing all resolved actual values.
    /// </summary>
    /// <param name="isolationObservable">
    /// Whether an <c>isolation: isolate</c> on this box can make any difference to the picture —
    /// see <c>FragmentTreeBuilder.DocumentHasBlending</c>. When it cannot, the box computes to
    /// <c>isolation: auto</c> so paint does not open a compositing group whose only possible
    /// contribution is the one thing nothing in the document asks for.
    /// </param>
    /// <param name="rootFontSize">
    /// The root's font size (<see cref="CssBoxProperties.GetRootEmHeight"/>) where the caller has it already. It
    /// is the same for every box of a document, and a walk to the root to find.
    /// </param>
    public static ComputedStyle FromBox(CssBoxProperties box, string? tagName = null, bool isolationObservable = true,
        double? rootFontSize = null)
    {
        // The style has the sizes on the page. Those of vertical text are the other way round for its layout.
        bool isTurned = box.HasTurnedSizes;

        return new ComputedStyle
        {
            // Phase 2: Element classification
            Kind = box.Kind,

            // HTML tag name for canvas background propagation (CSS 2.1 §14.2)
            TagName = tagName,

            // Box model
            Display = box.Display,
            Position = box.Position,
            Float = box.Float,
            Clear = box.Clear,
            Overflow = UsedOverflow(box, tagName),
            Visibility = box.Visibility,
            Direction = box.Direction,

            // Dimensions (raw)
            Width = isTurned ? box.SpecifiedHeight : box.SpecifiedWidth,
            Height = isTurned ? box.SpecifiedWidth : box.SpecifiedHeight,
            MaxWidth = box.SpecifiedMaxWidth,

            // Computed dimensions
            ActualWidth = isTurned ? box.ActualHeight : box.ActualWidth,
            ActualHeight = isTurned ? box.ActualWidth : box.ActualHeight,

            // Spacing
            Margin = BoxEdges.Of(
                box.ActualMarginTop,
                box.ActualMarginRight,
                box.ActualMarginBottom,
                box.ActualMarginLeft),
            Border = BoxEdges.Of(
                box.ActualBorderTopWidth,
                box.ActualBorderRightWidth,
                box.ActualBorderBottomWidth,
                box.ActualBorderLeftWidth),
            Padding = BoxEdges.Of(
                box.ActualPaddingTop,
                box.ActualPaddingRight,
                box.ActualPaddingBottom,
                box.ActualPaddingLeft),

            // Corner radii
            ActualCornerNw = box.ActualCornerNw,
            ActualCornerNe = box.ActualCornerNe,
            ActualCornerSe = box.ActualCornerSe,
            ActualCornerSw = box.ActualCornerSw,
            CornerNwRadiusRaw = box.CornerNwRadius,
            CornerNeRadiusRaw = box.CornerNeRadius,
            CornerSeRadiusRaw = box.CornerSeRadius,
            CornerSwRadiusRaw = box.CornerSwRadius,

            // Typography
            FontFamily = box.FontFamily ?? string.Empty,
            FontSize = box.FontSizeForPainting,
            RootFontSize = rootFontSize ?? box.GetRootEmHeight(),
            FontStyle = box.FontStyle,
            FontVariant = box.FontVariant,
            FontWeight = box.FontWeight,
            TextAlign = box.TextAlign,
            TextDecoration = box.TextDecoration,
            TextDecorationStyle = box.TextDecorationStyle,
            TextDecorationThickness = box.ActualTextDecorationThickness,
            TextUnderlineOffset = box.ActualTextUnderlineOffset,
            ActualTextDecorationColor = box.ActualTextDecorationColor,
            WhiteSpace = box.WhiteSpace,
            WordBreak = box.WordBreak,
            VerticalAlign = box.VerticalAlign,
            ActualLineHeight = box.ActualLineHeight,
            ActualTextIndent = box.ActualTextIndent,
            ActualWordSpacing = box.ActualWordSpacing,

            // Colors
            ActualColor = box.ActualColor,
            ActualBackgroundColor = box.ActualBackgroundColor,
            ActualBackgroundGradient = box.ActualBackgroundGradient,
            ActualBackgroundGradientAngle = box.ActualBackgroundGradientAngle,

            // Border colors
            ActualBorderTopColor = box.ActualBorderTopColor,
            ActualBorderRightColor = box.ActualBorderRightColor,
            ActualBorderBottomColor = box.ActualBorderBottomColor,
            ActualBorderLeftColor = box.ActualBorderLeftColor,

            // Border styles
            BorderTopStyle = box.BorderTopStyle,
            BorderRightStyle = box.BorderRightStyle,
            BorderBottomStyle = box.BorderBottomStyle,
            BorderLeftStyle = box.BorderLeftStyle,

            // Outline (CSS UI §2)
            OutlineStyle = box.OutlineStyle,
            OutlineWidth = box.ActualOutlineWidth,
            OutlineOffset = box.ActualOutlineOffset,
            ActualOutlineColor = box.ActualOutlineColor,

            // Background
            BackgroundImage = box.BackgroundImage,
            BackgroundPosition = box.BackgroundPosition,
            BackgroundRepeat = box.BackgroundRepeat,
            BackgroundAttachment = box.BackgroundAttachment,
            BackgroundOrigin = box.BackgroundOrigin,
            BackgroundSize = box.BackgroundSize,

            // List
            ListStyleType = box.ListStyleType,
            ListStylePosition = box.ListStylePosition,
            ListStyleImage = box.ListStyleImage,
            ListStyle = box.ListStyle,

            // Phase 2: List attributes
            ListStart = box.ListStart,
            ListReversed = box.ListReversed,

            // Phase 2: Image source
            ImageSource = box.ImageSource,

            // Replaced content placement
            ObjectFit = box.ObjectFit,
            ObjectPosition = box.ObjectPosition,

            // Opacity
            Opacity = box.Opacity,

            // Compositing
            MixBlendMode = box.MixBlendMode,
            BackgroundBlendMode = box.BackgroundBlendMode,
            Filter = box.Filter,
            Isolation = isolationObservable ? box.Isolation : "auto",
            BackgroundClip = box.BackgroundClip,
            // CSS 2.1 §11.1.2's `clip` is the same rectangular clip `clip-path: inset()` names, so
            // it is resolved into one here rather than applied a second time in paint.
            ClipPath = ClipRect.EffectiveClipPath(box),
            Contain = box.Contain,
            OverflowClipMargin = box.ActualOverflowClipMargin,
            ContentVisibility = box.ContentVisibility,
            ColorScheme = box.ColorScheme,
            Transform = box.Transform,
            TransformOrigin = box.TransformOrigin,

            // Flex
            FlexDirection = box.FlexDirection,
            FlexGrow = box.FlexGrow,
            FlexShrink = box.FlexShrink,
            FlexBasis = box.FlexBasis,
            FlexWrap = box.FlexWrap,
            JustifyContent = box.JustifyContent,
            AlignItems = box.AlignItems,

            // Table
            BorderSpacing = box.BorderSpacing,
            BorderCollapse = box.BorderCollapse,
            EmptyCells = box.EmptyCells,
            ActualBorderSpacingHorizontal = box.ActualBorderSpacingHorizontal,
            ActualBorderSpacingVertical = box.ActualBorderSpacingVertical,

            // Box shadow
            BoxShadow = box.BoxShadow,

            // Text shadow
            TextShadow = box.TextShadow,

            // Zoom hook for paint-only lengths the paint layer resolves itself (e.g. text-shadow offsets).
            EffectiveZoom = box.EffectiveZoom,

            // Positioning
            Left = box.Left,
            Top = box.Top,

            // Content
            Content = box.Content,

            // Page
            PageBreakInside = box.PageBreakInside,
            Page = box.Page,
        };
    }
}
