using System;
using System.Collections.Generic;
using System.Drawing;


namespace Broiler.Layout.Engine;

internal partial class CssBox
{
    /// <inheritdoc/>
    /// <remarks>
    /// Not in vertical text. Its lines stand side by side across the box, which is as wide as they need without a limit.
    /// Nor in a video, a frame or another replaced box that has no natural size here. Its host gives it the 300px by
    /// 150px that browsers do, as its <c>width</c> and <c>height</c>, and those are not to be held to an empty box.
    /// </remarks>
    protected override bool KnowsWidthOfContent() =>
        !HasTurnedLimits() && (!IsReplaced || IsFormControl || TryGetNaturalReplacedSize(out _));

    /// <summary>
    /// Whether the content of this box has to be measured for its width or a limit of it: one that is
    /// <c>min-content</c>, <c>max-content</c> or <c>fit-content</c>.
    /// </summary>
    internal bool HasWidthByContent => IsIntrinsicSizingWidthKeyword(Width) || HasWidthLimitByContent;

    /// <summary>
    /// The same for the limits alone, those of the width that this box is laid out with
    /// (<see cref="CssBoxProperties.FrameMinWidth"/>).
    /// </summary>
    private bool HasWidthLimitByContent =>
        IsIntrinsicSizingWidthKeyword(FrameMaxWidth) || IsIntrinsicSizingWidthKeyword(FrameMinWidth);

    /// <summary>
    /// How wide <paramref name="size"/>, a <c>width</c>, <c>min-width</c> or <c>max-width</c> of this box, makes it
    /// from border edge to border edge where it is <c>min-content</c>, <c>max-content</c> or <c>fit-content</c> (CSS
    /// Sizing 3 §5.1): as wide as its content needs, whatever its <c>box-sizing</c> and its other sizes are.
    /// <see langword="false"/> for any other size. The words in the box have to be measured.
    /// </summary>
    /// <param name="available">The room for the border box. <c>fit-content</c> takes no more of it than the content
    /// needs, and goes past it only for what cannot be broken.</param>
    /// <remarks>
    /// Most of layout read such a size as a length, and that made it 0. A box with <c>max-width: max-content</c> was
    /// only as wide as its padding, and its text ran out of it, and <c>min-width: max-content</c> kept no box from
    /// getting narrower than its text.
    /// </remarks>
    internal bool TryGetWidthByContent(string? size, double available, out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (size is null || !IsIntrinsicSizingWidthKeyword(size))
            return false;

        borderBoxWidth = WidthByContent(size, available, MeasureWidthsByContent());
        return true;
    }

    private static double WidthByContent(string size, double available, (double Min, double Max) content)
    {
        var keyword = size.AsSpan().Trim();

        return keyword.Equals("min-content", StringComparison.OrdinalIgnoreCase) ? content.Min
            : keyword.Equals("max-content", StringComparison.OrdinalIgnoreCase) ? content.Max
            : Math.Min(Math.Max(content.Min, available), content.Max);
    }

    // What MeasureWidthsByContent found for the boxes in one whose content is being measured, until that is done.
    [ThreadStatic] private static Dictionary<CssBox, (double Min, double Max)>? _knownWidthsByContent;

    /// <summary>
    /// The min-content and the max-content width of this box from border edge to border edge, by what is in it alone,
    /// and not by a <c>width</c> or a limit of its own.
    /// </summary>
    /// <remarks>
    /// While the content of a box around this one is measured, this box is asked for its <c>width</c> and for each of
    /// its limits. Measured again each time, boxes with <c>width: min-content</c> and such a limit would take three times
    /// as long for each one more in each other.
    /// </remarks>
    private (double Min, double Max) MeasureWidthsByContent()
    {
        if (_knownWidthsByContent?.TryGetValue(this, out var known) == true)
            return known;

        var widths = MeasureUnknownWidthsByContent();

        if (_contentMeasurements > 0)
            (_knownWidthsByContent ??= [])[this] = widths;

        return widths;
    }

    private (double Min, double Max) MeasureUnknownWidthsByContent()
    {
        // The block that the box fix-up puts around a block-level image has the limits of the image, too.
        if ((CssLayoutEngine.WrappedImageOf(this) ?? this).TryGetReplacedWidthByItself(out double replaced))
            return (replaced, replaced);

        double min, max;

        if (!AppliesSizeContainment && TryComputeGridIntrinsicContentWidth(out double gridMin, out double gridMax))
            (min, max) = (ToBorderBoxWidth(gridMin), ToBorderBoxWidth(gridMax));
        else
            GetContentMinMaxWidth(out min, out max);

        min = double.IsNaN(min) ? 0 : min;

        // What that finds is the longest word, even in a line that does not wrap. That of a grid is in its columns.
        if (Display is not ("grid" or "inline-grid"))
            min = Math.Max(min, WidestUnwrappedLine(this, countsPre: true, byContentAlone: true));

        // Nothing in a text field says how wide it is, which browsers know. Its default style has a minimum instead.
        if (CssBoxHelper.IsFormControlWithDefaultMinWidth(this) && IsGiven(FrameMinWidth))
            min = Math.Max(min, ResolveSpecifiedWidthToBorderBox(ResolveMinWidthLength(0)));

        return (min, double.IsNaN(max) ? min : Math.Max(min, max));
    }

    /// <summary>
    /// The width from border edge to border edge that this box has without a <c>width</c> or a limit for it, where it is
    /// a replaced one with a natural size.
    /// </summary>
    private bool TryGetReplacedWidthByItself(out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (!TryGetNaturalReplacedSize(out SizeF natural))
            return false;

        if (this is CssBoxImage { Words: [CssRectImage { PixelDensity: > 0 and var density }] })
            natural = new SizeF((float)(natural.Width / density), (float)(natural.Height / density));

        bool declaresRatio = TryParseAspectRatio(AspectRatio, out double ratio) && ratio > 0;
        double? height = TryResolveSpecifiedReplacedContentHeight(out double stated) ? stated : null;
        var heightBounds = ToContentBoxBounds(ResolveBlockSizeBounds(), ToBorderBoxHeight(0));

        borderBoxWidth = ToBorderBoxWidth(ReplacedWidthByItself(natural.Width, natural.Height, height,
            declaresRatio ? ratio : natural.Width / natural.Height, declaresRatio ? EdgesInDeclaredRatio() : default, heightBounds));
        return true;
    }

    /// <summary>
    /// The content width of a replaced box without a <c>width</c> or a limit for it: its natural one, or the one that
    /// its <paramref name="statedHeight"/> gives it by its <paramref name="ratio"/>, with the height held to its limits.
    /// </summary>
    private static double ReplacedWidthByItself(
        double naturalWidth, double naturalHeight, double? statedHeight, double ratio, (double Width, double Height) edgesInRatio,
        ReplacedBoxSizing.Bounds heightBounds)
    {
        double width = naturalWidth, height = statedHeight ?? naturalHeight;

        ReplacedBoxSizing.Resolve(ref width, ref height, widthIsAuto: true, heightIsAuto: statedHeight is null, ratio, edgesInRatio,
            ReplacedBoxSizing.Bounds.Unconstrained, heightBounds);

        return width;
    }

    /// <summary>
    /// <paramref name="bounds"/>, the limits of the content width of this replaced box, with those that go by its
    /// content, which hold it to the width it has by itself (<see cref="ReplacedWidthByItself"/>).
    /// </summary>
    /// <remarks>
    /// They were passed over: an image of 60px with <c>width: 100%; max-width: max-content</c> was as wide as its block.
    /// Between <c>auto</c> margins it was gone, as the block that the box fix-up puts around it was 0px wide.
    /// </remarks>
    internal ReplacedBoxSizing.Bounds WithLimitsByContent(
        ReplacedBoxSizing.Bounds bounds, double naturalWidth, double naturalHeight, double? statedHeight, double ratio,
        (double Width, double Height) edgesInRatio, ReplacedBoxSizing.Bounds heightBounds)
    {
        bool holdsMin = IsIntrinsicSizingWidthKeyword(MinWidth), holdsMax = IsIntrinsicSizingWidthKeyword(MaxWidth);

        if (!holdsMin && !holdsMax)
            return bounds;

        double width = ReplacedWidthByItself(naturalWidth, naturalHeight, statedHeight, ratio, edgesInRatio, heightBounds);
        return new ReplacedBoxSizing.Bounds(holdsMin ? width : bounds.Min, holdsMax ? width : bounds.Max);
    }
}
