using Broiler.CSS;
using System;


namespace Broiler.Layout.Engine;

/// <summary>
/// CSS Sizing 3 §5.2: how wide an image or a <c>&lt;canvas&gt;</c> makes a box around it that is measured by its content.
/// </summary>
/// <remarks>
/// <para>
/// A percentage refers to the width that is being measured. The greatest width such a box asks for is then the one it has
/// without the percentage: its natural one, or the one its height and ratio give it. And one with a percentage for its
/// <c>width</c> or <c>max-width</c> is compressible (§5.2.2): it asks for no more than its <c>min-width</c>, so the box around
/// it can be narrower than it is, and it then takes its percentage of that.
/// </para>
/// <para>
/// Both widths were the one the image was measured with last, against a containing block that had no width yet, or the one of
/// an earlier layout. A 300px image with <c>max-width: 100%</c> made a float in a 200px block 300px wide, and one with
/// <c>width: 100%</c> made it 0px wide, where browsers make both 200px wide.
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>
    /// The least and the greatest width that the content box of this image or <c>&lt;canvas&gt;</c> asks for.
    /// <see langword="false"/> for any other box.
    /// </summary>
    internal bool TryGetReplacedContentWidths(out double min, out double max)
    {
        if (this is CssBoxImage { IsInVerticalText: false } image)
        {
            max = image.ContentWidthWithoutPercentages();
        }
        else if (Words.Count == 0 && IntrinsicReplacedSize is { Width: > 0, Height: > 0 } natural)
        {
            // In vertical text, it is measured as it is laid out (IsInVerticalText).
            double? unknown = IsInVerticalText ? null : double.NaN;
            ResolveReplacedContentSize(ZoomNaturalSize(natural.Width, natural.Height),
                unknown ?? ContainingBlock?.Size.Width ?? 0, out max, out _, limitBasis: unknown);
        }
        else
        {
            min = max = 0;
            return false;
        }

        min = IsCompressible ? LeastContentWidth() : max;

        if (_compressesImages)
            max = min;

        return true;
    }

    /// <summary>
    /// The least width this box asks for where its <c>width</c> makes it <paramref name="borderBoxWidth"/> wide.
    /// </summary>
    internal double LeastWidth(double borderBoxWidth) =>
        IsCompressible ? ResolveSpecifiedWidthToBorderBox(ResolveInlineSizeBounds(double.NaN).Min) : borderBoxWidth;

    /// <summary>
    /// The width of the widest line of this box where nothing wraps, but with the compressible images on it as narrow as they
    /// can be. That is the least a line that does not wrap needs.
    /// </summary>
    private double WidthWithImagesCompressed()
    {
        bool before = _compressesImages;
        _compressesImages = true;

        try
        {
            GetMinMaxWidth(out _, out double width);
            return width;
        }
        finally
        {
            _compressesImages = before;
        }
    }

    // Whether the measurement in progress on this thread is one of WidthWithImagesCompressed.
    [ThreadStatic] private static bool _compressesImages;

    /// <summary>
    /// Whether this is an image, the anonymous block around a block-level one, or a <c>&lt;canvas&gt;</c>, that a percentage
    /// lets be as narrow as the box around it.
    /// </summary>
    private bool IsCompressible
    {
        get
        {
            var image = this as CssBoxImage ?? CssLayoutEngine.WrappedImageOf(this);

            if (image is null && IntrinsicReplacedSize is null)
                return false;

            var box = image ?? this;

            // As browsers have it, a `min-width` that goes by the content is the whole width of the image.
            return (IsPercentageWidth(image?.DeclaredWidth ?? box.SpecifiedWidth) || IsPercentageWidth(box.SpecifiedMaxWidth))
                && !IsIntrinsicSizingWidthKeyword(box.MinWidth);
        }
    }

    /// <summary>
    /// Whether this is an image, the anonymous block around a block-level one, or a <c>&lt;canvas&gt;</c>. By
    /// <c>min-content</c>, <c>max-content</c> or <c>fit-content</c>, one is as wide as it is by nature: that it can be narrower
    /// (<see cref="IsCompressible"/>) is for the box around it.
    /// </summary>
    private bool HasNaturalWidth =>
        (this as CssBoxImage ?? CssLayoutEngine.WrappedImageOf(this)) is not null || IntrinsicReplacedSize is not null;

    /// <summary>The width that <c>min-width</c> holds the content box to. A percentage of it counts for nothing.</summary>
    private double LeastContentWidth() => ToContentBoxBounds(ResolveInlineSizeBounds(double.NaN), ToBorderBoxWidth(0)).Min;
}
