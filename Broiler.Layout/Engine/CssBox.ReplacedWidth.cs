using Broiler.CSS;
using System;
using System.Globalization;


namespace Broiler.Layout.Engine;

/// <summary>
/// How wide an <c>&lt;svg&gt;</c>, an <c>&lt;iframe&gt;</c> or a <c>&lt;video&gt;</c> is by its content: with <c>max-content</c>,
/// <c>min-content</c> or <c>fit-content</c> for its <c>width</c>, or for a limit of that.
/// </summary>
/// <remarks>
/// <para>
/// Layout finds nothing in such a box that it could measure. Where its width is <c>auto</c>, the host gives it a length instead,
/// 300px or what the element's attributes say. But a keyword it leaves as it is, and that came to 0: an icon with
/// <c>width: fit-content</c> was gone.
/// </para>
/// <para>
/// A replaced box has a single width by its content, and browsers take each of the three for it (CSS Sizing 3 §5.1), whatever
/// room there is. So the keyword is that length here, as <c>stretch</c> is a percentage (<see cref="StretchSize"/>), and all
/// that reads a width goes by it.
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>How wide a replaced element is that tells neither a width nor a ratio (CSS 2.1 §10.3.2).</summary>
    private const string DefaultObjectWidth = "300px";

    /// <inheritdoc/>
    /// <remarks>
    /// It is what the ratio of the element makes of its height. Without either, it is what the <c>width</c> attribute of an
    /// <c>&lt;svg&gt;</c> says, or 300px. An element that tells nothing but a ratio, as an <c>&lt;svg&gt;</c> with a <c>viewBox</c>
    /// alone, fills its containing block, as far as its <c>max-height</c> lets it, and such a limit of its width holds nothing.
    /// </remarks>
    protected override string WidthOfReplacedContent(string size, string initial)
    {
        bool isSvg = IsElement(this, "svg"), isVideo = IsElement(this, "video");

        // On its side, in vertical text, the width is a height until the box is turned.
        if (!isSvg && !isVideo && !IsElement(this, "iframe") || LayoutEnvironment is null || HasVerticalLines())
            return initial == CssConstants.Auto ? size : initial;

        double width = 0, height = 0;
        bool hasWidth = isSvg && TryGetLengthOfAttribute("width", out width);
        bool hasHeight = isSvg && TryGetLengthOfAttribute("height", out height);
        (double Width, double Height) edgesInRatio = default;

        if (TryParseAspectRatio(AspectRatio, out double ratio) && ratio > 0)
            edgesInRatio = EdgesInDeclaredRatio();
        else if (hasWidth && hasHeight)
            ratio = height > 0 ? width / height : 0;
        else if (isSvg)
            ratio = RatioOfViewBox(GetAttribute("viewBox"));
        else if (isVideo)
            TryGetPresentationalRatio(out ratio);

        if (!hasWidth && ratio > 0 && !hasHeight && !TryResolveSpecifiedReplacedContentHeight(out _))
        {
            if (initial != CssConstants.Auto)
                return initial;

            string room = StretchSize("stretch", initial, isWidth: true);
            double most = ReplacedWidthByContent(double.PositiveInfinity, ratio, edgesInRatio);
            return double.IsPositiveInfinity(most) || !IsPercentageWidth(room) ? room : $"min({room}, {StatedLength(most)})";
        }

        if (!hasWidth)
            width = hasHeight && ratio > 0 ? height * ratio : ParseUsedWidth(DefaultObjectWidth, 0);

        return StatedLength(ReplacedWidthByContent(width, ratio, edgesInRatio));

        // The padding and the borders go on top, whichever box box-sizing names.
        string StatedLength(double contentWidth) => FormatCssPx(StatedWidthOfBorderBox(ToBorderBoxWidth(contentWidth)));
    }

    /// <summary>
    /// The length that <paramref name="name"/>, the <c>width</c> or <c>height</c> attribute of an <c>&lt;svg&gt;</c>, gives it: a
    /// number of pixels, or a length with its unit, but no percentage (SVG 2 §8.2).
    /// </summary>
    private bool TryGetLengthOfAttribute(string name, out double length)
    {
        length = 0;
        string value = GetAttribute(name).Trim();

        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pixels))
            value = FormatCssPx(pixels);

        if (!IsSizeConstraintLength(value) || value.Contains('%'))
            return false;

        length = Math.Max(0, ParseUsedWidth(value, 0));
        return double.IsFinite(length);
    }

    /// <summary>The ratio, width to height, that a <c>viewBox</c> of four numbers gives an <c>&lt;svg&gt;</c>, or 0 for none.</summary>
    private static double RatioOfViewBox(string viewBox)
    {
        string[] numbers = viewBox.Split([' ', ',', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

        return numbers.Length == 4
            && double.TryParse(numbers[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double width) && width > 0
            && double.TryParse(numbers[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double height) && height > 0
                ? width / height
                : 0;
    }
}
