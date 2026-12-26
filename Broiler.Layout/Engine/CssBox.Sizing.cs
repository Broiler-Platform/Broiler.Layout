using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using System;
using System.Drawing;
using System.Globalization;


namespace Broiler.Layout.Engine;

internal partial class CssBox : CssBoxProperties, IDisposable
{
    private protected bool UsesBorderBoxSizing =>
        BoxSizing != null && BoxSizing.Equals("border-box", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The border-box width that <paramref name="cssWidth"/> gives this box as its <c>width</c>,
    /// <c>min-width</c> or <c>max-width</c>, whichever box its <c>box-sizing</c> has that measure.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Sizing 3 §3.3: under <c>border-box</c> the border and padding are in it already, and what they
    /// leave of it is the content box's, but never less than nothing. So the box is as wide as its border
    /// and padding at the least. It was as wide as it was told to be, and as tall: on a page with
    /// <c>* { box-sizing: border-box }</c>, the usual arrow, 10px borders around <c>width: 0; height: 0</c>,
    /// was 0px by 0px and not drawn, where browsers make it 20px by 20px.
    /// </para>
    /// <para>
    /// Not so a table. It is as wide as its cells need at the least, whatever width it is given, and its own
    /// layout finds out how wide that is, with half of its borders where they collapse. Nor a box whose sizes
    /// alone are turned (<see cref="HasOnlyItsSizesTurned"/>).
    /// </para>
    /// <para>
    /// The anonymous block around a block-level image can have the image's width (<see cref="FillingImage"/>). That
    /// measures the box the image's <c>box-sizing</c> names, and the block is as wide as the image's border box. It has no
    /// padding, borders or <c>box-sizing</c> itself, and was as wide as the width alone: in 400px, an image with
    /// <c>margin: 0 auto; padding: 10px; width: 100px</c> stuck out of it by 20px and started at 150px, where browsers
    /// start it at 140px.
    /// </para>
    /// </remarks>
    internal double ResolveSpecifiedWidthToBorderBox(double cssWidth)
    {
        if (FillingImage is { } image)
            return image.ResolveSpecifiedWidthToBorderBox(cssWidth);

        double edges = ActualPaddingLeft + ActualPaddingRight + ActualBorderLeftWidth + ActualBorderRightWidth;

        if (!UsesBorderBoxSizing)
            return edges + Math.Max(0, cssWidth);

        bool isTable = Display is CssConstants.Table or CssConstants.InlineTable;
        return Math.Max(isTable || HasOnlyItsSizesTurned() ? 0 : edges, cssWidth);
    }

    /// <summary>
    /// Whether this box gives its height as its width, and its width as its height, but has its borders and
    /// padding where they are on the page: a box with vertical text outside of the frame it is laid out in, as
    /// where the box around it is measured by it. Its borders are not those of the size then, and no floor for it.
    /// </summary>
    private bool HasOnlyItsSizesTurned() => HasVerticalLines() && !InVerticalFrameLayout;

    /// <summary>
    /// What to state as this box's <c>width</c> for a layout that is to make it <paramref name="usedWidth"/> wide.
    /// </summary>
    /// <remarks>
    /// A used width has the box's <c>zoom</c> in it, and a stated one is zoomed when it is resolved, so it is stated
    /// without.
    /// </remarks>
    internal double StatedWidth(double usedWidth) => usedWidth / EffectiveZoom;

    /// <summary>
    /// What to state as this box's <c>height</c> for a layout that is to make it <paramref name="usedHeight"/> tall:
    /// without the zoom, as <see cref="StatedWidth"/>.
    /// </summary>
    internal double StatedHeight(double usedHeight) => usedHeight / EffectiveZoom;

    /// <summary>
    /// States <paramref name="width"/> as the <c>width</c> that this box's container gives it for a pass, until the
    /// container puts back what its <see cref="CssBoxProperties.StatedSizes"/> were.
    /// </summary>
    /// <remarks>
    /// It is the width as the container has it. A box with vertical text in one without is turned after its layout, and
    /// the width that it has for its container is the height of that layout. In a container that is laid out on its side
    /// as well, the two have the same width.
    /// </remarks>
    internal void StateWidth(string width) =>
        StatedSizes = IsLaidOutOnItsSide ? (StatedSizes.Width, width) : (width, StatedSizes.Height);

    /// <summary>States the <c>height</c> that this box's container gives it for a pass, as <see cref="StateWidth"/>.</summary>
    internal void StateHeight(string height) =>
        StatedSizes = IsLaidOutOnItsSide ? (height, StatedSizes.Height) : (StatedSizes.Width, height);

    /// <summary>
    /// What to state as this box's <c>width</c> for a layout that is to make its border box
    /// <paramref name="borderBoxWidth"/> wide: the inverse of <see cref="ResolveSpecifiedWidthToBorderBox"/>, without the
    /// zoom, as <see cref="StatedWidth"/>.
    /// </summary>
    internal double StatedWidthOfBorderBox(double borderBoxWidth)
    {
        if (FillingImage is { } image)
            return image.StatedWidthOfBorderBox(borderBoxWidth);

        return StatedWidth(Math.Max(0, UsesBorderBoxSizing
            ? borderBoxWidth
            : borderBoxWidth - ActualPaddingLeft - ActualPaddingRight - ActualBorderLeftWidth - ActualBorderRightWidth));
    }

    /// <summary>
    /// The image that fills this box, if this is the anonymous block around a block-level image
    /// (<see cref="CssLayoutEngine.WrappedImageOf"/>) and has the width of that; otherwise null.
    /// </summary>
    /// <remarks>
    /// The box fix-up hands it the width of an image with an <c>auto</c> side margin, the limits of the width and both side
    /// margins, and gives the image <c>width: 100%</c>. Nothing else gives an anonymous block a margin, so an <c>auto</c> one
    /// tells. A positioned image is a percentage of another box, and vertical text, which is laid out on its side, has the
    /// two sizes of the image mixed up by then.
    /// </remarks>
    private CssBoxImage? FillingImage =>
        CssLayoutEngine.WrappedImageOf(this) is { } image
        && (IsSpecifiedMarginLeftAuto || IsSpecifiedMarginRightAuto)
        && !IsVerticalWritingMode(WritingMode)
        && image.Position is not (CssConstants.Absolute or CssConstants.Fixed)
            ? image
            : null;

    /// <summary>Whether this is an image that fills the anonymous block around it (<see cref="FillingImage"/>).</summary>
    private protected bool FillsItsWrapper => this is CssBoxImage && ParentBox?.FillingImage == this;

    /// <inheritdoc/>
    /// <remarks>
    /// The box fix-up hands the width, its limits and the side margins of a block-level image to the anonymous block it
    /// wraps the image in (<see cref="CssLayoutEngine.WrappedImageOf"/>). So that block has the image's zoom, and the image
    /// takes it from there. Otherwise an image with <c>display: block; margin: 0 auto; width: 20px; height: 10px</c> and a
    /// <c>zoom: 2</c> of its own would be as wide as the block, 20px, and 20px tall.
    /// </remarks>
    protected override double GetZoomInParent()
    {
        if (CssLayoutEngine.WrappedImageOf(this) is { } image)
            return image.OwnZoom;

        return this is CssBoxImage && ParentBox is { } wrapper && CssLayoutEngine.WrappedImageOf(wrapper) == this ? 1.0 : OwnZoom;
    }

    /// <summary>CSS Sizing 3: <c>true</c> for a content-based intrinsic width
    /// keyword (<c>min-content</c>, <c>max-content</c>, <c>fit-content</c> /
    /// <c>fit-content()</c>) that resolves to the box's content size rather than a
    /// length against the containing block.</summary>
    private static bool IsIntrinsicSizingWidthKeyword(string value)
    {
        if (string.IsNullOrEmpty(value))
            return false;

        string v = value.Trim();
        return v.Equals("min-content", StringComparison.OrdinalIgnoreCase)
            || v.Equals("max-content", StringComparison.OrdinalIgnoreCase)
            || v.Equals("fit-content", StringComparison.OrdinalIgnoreCase)
            || v.StartsWith("fit-content(", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>CSS Sizing 3: <c>true</c> for a content-based intrinsic <c>height</c>
    /// keyword. A block box's min-/max-/fit-content block size is its content
    /// height, so such a height must not be treated as a specified length (which,
    /// under <c>box-sizing:border-box</c>, would wrongly reinterpret the already
    /// content-derived height as a border-box value and drop the border/padding);
    /// leave the content-computed <c>ActualBottom</c> in place and let the §10.7
    /// min-/max-height clamp apply.</summary>
    internal static bool IsIntrinsicSizingHeightKeyword(string value) =>
        IsIntrinsicSizingWidthKeyword(value);

    /// <summary>The sizes that go by the content of a box (CSS Sizing 3 §5.1).</summary>
    private enum ContentSize
    {
        /// <summary><c>min-content</c>: that of the widest thing in it that cannot be broken.</summary>
        Min,

        /// <summary><c>max-content</c>: that of its widest line, where nothing wraps.</summary>
        Max,

        /// <summary><c>fit-content</c>: the second, but no wider than there is room for, down to the first.</summary>
        Fit,
    }

    /// <summary>
    /// The size by its content that <paramref name="size"/> names, or null where it is another, as a length.
    /// <c>fit-content()</c> is <c>fit-content</c>, as it is for the <c>width</c> (<see cref="IsIntrinsicSizingWidthKeyword"/>).
    /// </summary>
    private static ContentSize? ContentSizeOf(string? size)
    {
        // Every width is asked, each time it is read. Nearly all of them are shorter than these, or a length.
        if (size is null || size.Length < "max-content".Length || char.IsAsciiDigit(size[0]))
            return null;

        return size.Trim().ToLowerInvariant() switch
        {
            "min-content" => ContentSize.Min,
            "max-content" => ContentSize.Max,
            "fit-content" => ContentSize.Fit,
            var function => function.StartsWith("fit-content(", StringComparison.Ordinal) ? ContentSize.Fit : null,
        };
    }

    /// <summary>Whether <paramref name="size"/> goes by the content, as <c>max-content</c> does.</summary>
    internal static bool IsSizeByContent(string? size) => ContentSizeOf(size) is not null;

    /// <inheritdoc/>
    /// <remarks>
    /// Not for a frame, a video or another replaced box without a natural size here. The host gives it the 300px by 150px that
    /// browsers do, as its <c>width</c> and <c>height</c>, and measured as the empty box it is here, it was 0px wide
    /// (<see cref="WidthOfReplacedContent"/> says how wide it is). An image has a natural size once it is loaded, and its limits
    /// are read before that, for the block that the box fix-up puts around it.
    /// </remarks>
    protected override bool HasContentWidth() =>
        !IsReplaced || IsImage || IsFormControl || AppliesSizeContainment || AppliesInlineSizeContainment
        || TryGetNaturalReplacedSize(out _);

    /// <summary>
    /// The border-box width that <paramref name="size"/>, the <c>width</c>, <c>min-width</c> or <c>max-width</c> of this
    /// box, comes to where it goes by the content, as <c>max-content</c> does; <see langword="false"/> for any other size.
    /// </summary>
    /// <remarks>
    /// Read as a length, such a limit came to 0: a box with <c>max-width: max-content</c> was as wide as its padding, its
    /// text in it a word to a line, and <c>min-width: max-content</c> held nothing. It is the content box that is as wide
    /// as the content, whichever box <c>box-sizing</c> names, so the padding and borders always go on top.
    /// </remarks>
    /// <param name="containingWidth">The width of this box's containing block, which <c>fit-content</c> keeps it in.</param>
    internal bool TryGetWidthByContent(string? size, double containingWidth, out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (!IsSizeByContent(size))
            return false;

        // The width of a box is asked before what is in it is laid out.
        EnsureDescendantWordsMeasured(LayoutEnvironment);
        MeasureContentWidths(out double min, out double max);

        borderBoxWidth = WidthByContent(size, containingWidth, min, max) ?? 0;
        return true;
    }

    /// <summary>
    /// The same for a box whose least and greatest widths by its content are known, or null for a size that does not go
    /// by the content.
    /// </summary>
    internal double? WidthByContent(string? size, double containingWidth, double min, double max) => ContentSizeOf(size) switch
    {
        ContentSize.Min => min,
        ContentSize.Max => max,
        ContentSize.Fit => Math.Min(max, Math.Max(min, RoomIn(containingWidth))),
        _ => null,
    };

    /// <summary>
    /// How wide the border box of this box can be in a containing block <paramref name="containingWidth"/> wide, with its
    /// margins, and with its insets where it is positioned. For vertical text both widths are heights on the page.
    /// </summary>
    private double RoomIn(double containingWidth)
    {
        // The containing block of a grid item is its area (CSS Grid §6.2), and the item is laid out in the whole grid.
        if (IsSizedByItsGridArea && GridAreaWidth is { } areaWidth)
            containingWidth = areaWidth;

        if (HasVerticalLines())
            return containingWidth - ActualMarginTop - ActualMarginBottom;

        return OutOfFlowAvailableWidth(containingWidth) - ActualMarginLeft - ActualMarginRight;
    }

    /// <summary>
    /// The min- and max-content widths of this box from border edge to border edge, whatever its own <c>width</c>: what
    /// <see cref="TryGetWidthByContent"/> takes the keywords for.
    /// </summary>
    private void MeasureContentWidths(out double minContent, out double maxContent)
    {
        // The block that the box fix-up wraps a block-level image in has the image's limits
        // (CssLayoutEngine.WrappedImageOf), and the image has a width of 100% there.
        if (CssLayoutEngine.WrappedImageOf(this) is { } image)
        {
            image.MeasureContentWidths(out minContent, out maxContent);
            return;
        }

        // Of a replaced box, and of one whose height gives it a width by its ratio (CSS Sizing 4 §4), that is both.
        if (TryGetNaturalReplacedSize(out SizeF natural))
        {
            double width = TryParseAspectRatio(AspectRatio, out double ratio) && ratio > 0
                ? ReplacedWidthByContent(natural.Width, ratio, EdgesInDeclaredRatio())
                : ReplacedWidthByContent(natural.Width, natural.Width / natural.Height, default);
            minContent = maxContent = ToBorderBoxWidth(width);
            return;
        }

        if (TryGetTransferredWidth(out minContent) || TryResolveWidthFromOwnHeight(out minContent))
        {
            maxContent = minContent;
            return;
        }

        double edges;

        using (MeasureContent())
        {
            edges = ToBorderBoxWidth(0);

            if (TryGetContentIndependentWidths(out minContent, out maxContent))
                (minContent, maxContent) = (edges + minContent, edges + maxContent);
            else
                GetContentMinMaxWidth(out minContent, out maxContent);
        }

        // A percentage in the padding of a grid item counts for nothing while the item is measured.
        double padding = ToBorderBoxWidth(0) - edges;

        // Some text has no width, as that of an <object> in inline boxes.
        minContent = double.IsNaN(minContent) ? ToBorderBoxWidth(0) : minContent + padding;
        maxContent = double.IsNaN(maxContent) ? minContent : maxContent + padding;

        var transferred = TransferredWidthBounds();
        (minContent, maxContent) = (transferred.Clamp(minContent), transferred.Clamp(maxContent));
    }

    /// <summary>
    /// The border-box height that <paramref name="cssHeight"/> gives this box as its <c>height</c>,
    /// <c>min-height</c> or <c>max-height</c>: its border and padding at the least, as
    /// <see cref="ResolveSpecifiedWidthToBorderBox"/> has it for the width.
    /// </summary>
    internal double ResolveSpecifiedHeightToBorderBox(double cssHeight)
    {
        double edges = ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth;

        if (!UsesBorderBoxSizing)
            return edges + Math.Max(0, cssHeight);

        return Math.Max(HasOnlyItsSizesTurned() ? 0 : edges, cssHeight);
    }

    /// <summary>The inverse of <see cref="ResolveSpecifiedHeightToBorderBox"/>: the content-box
    /// height a specified <c>height</c> names. A percentage child resolves against this, not against
    /// the border box (CSS2.1 §10.5 — percentages are relative to the containing block's
    /// <em>content</em> height).</summary>
    internal double ResolveSpecifiedHeightToContentBox(double cssHeight)
    {
        if (UsesBorderBoxSizing)
            cssHeight -= ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth;

        return Math.Max(0, cssHeight);
    }

    /// <summary>The same for the width: the content-box width that a specified <c>width</c> names.</summary>
    /// <remarks>
    /// An image that fills the anonymous block around it (<see cref="CssBoxImage.FillsItsBlock"/>) does so from border edge to
    /// border edge, whatever its <c>box-sizing</c>.
    /// </remarks>
    internal double ResolveSpecifiedWidthToContentBox(double cssWidth)
    {
        if (UsesBorderBoxSizing || this is CssBoxImage { FillsItsBlock: true })
            cssWidth -= ActualPaddingLeft + ActualPaddingRight + ActualBorderLeftWidth + ActualBorderRightWidth;

        return Math.Max(0, cssWidth);
    }

    /// <summary>
    /// CSS2.1 §10.7: clamp a specified (author-declared) height to
    /// <c>min-height</c>/<c>max-height</c> in the same box-sizing frame (both share
    /// it), returning the clamped specified value — the caller normalizes to the
    /// border box via <see cref="ResolveSpecifiedHeightToBorderBox"/>. A percentage
    /// min-/max-height against an indefinite (auto-height) flow containing block is
    /// treated as its initial value (<c>0</c>/<c>none</c>), per §10.7.
    /// </summary>
    private double ClampSpecifiedHeightToMinMax(double specifiedHeight) =>
        ResolveBlockSizeBounds().Clamp(specifiedHeight);

    /// <summary>
    /// Whether this box is laid out on its side in a containing block that is not, so that a limit of its width until it is
    /// turned lies along the height of that (<see cref="HasTurnedLimits"/>). In a box with vertical text both are laid out on
    /// their sides, and a positioned box is placed in the containing block as that is on the page
    /// (<see cref="GetAbsoluteContainingBlockPaddingBox"/>).
    /// </summary>
    private bool IsTurnedInItsContainingBlock() =>
        HasTurnedLimits() && (Position is CssConstants.Absolute or CssConstants.Fixed || !ContainingBlock.HasVerticalLines());

    /// <summary>
    /// What a percentage in <see cref="CssBoxProperties.FrameMinWidth"/> or <see cref="CssBoxProperties.FrameMaxWidth"/>
    /// refers to, or <see langword="false"/> where that is not known, and the percentage holds nothing.
    /// </summary>
    private bool TryGetWidthLimitBasis(out double basis)
    {
        basis = 0;

        if (IsGridItemWithVerticalText())
            return false;

        if (IsTurnedInItsContainingBlock())
            return TryGetPercentageBlockSizeBasis(out basis) || TryGetLineLengthInAnAutoHeight(out basis);

        basis = PercentageSizeBasisWidth();
        return basis > 0;
    }

    /// <summary>
    /// The same for <see cref="CssBoxProperties.FrameMinHeight"/> and <see cref="CssBoxProperties.FrameMaxHeight"/>.
    /// </summary>
    private bool TryGetHeightLimitBasis(out double basis)
    {
        basis = 0;

        // The containing block of a grid item is its grid area (CSS Grid §6.2), and not the grid. How high that is shows only
        // when the grid has sized its rows, and it holds the item to the limit then (ItemHeightInArea).
        if (IsSizedByItsGridArea || IsGridItemWithVerticalText())
            return false;

        if (!IsTurnedInItsContainingBlock())
            return TryGetPercentageBlockSizeBasis(out basis);

        // A <body> with vertical text makes the <html> around it vertical, too, which is as wide as that text then, unless
        // it has a width of its own (CSS Writing Modes 4 §8).
        if (EstablishesPrincipalWritingMode && ContainingBlock is { ParentBox: not null } html && IsAutoSize(html.Width))
            return false;

        basis = PercentageSizeBasisWidth();
        return basis > 0;
    }

    /// <summary>
    /// Whether this is a grid item with vertical text that its grid lays out before it knows the item's area, which is what a
    /// percentage refers to. It holds the item to its limits there (<see cref="ItemWidthInArea"/>).
    /// </summary>
    private bool IsGridItemWithVerticalText() =>
        HasTurnedLimits() && ParentBox is { Display: "grid" or "inline-grid" }
        && Position is not (CssConstants.Absolute or CssConstants.Fixed) && !IsSizedByItsGridArea;

    /// <summary>
    /// How long the lines of this box with vertical text are taken to have room for in a containing block without, whose
    /// height is <c>auto</c>: as high as the view is, or as the <c>max-height</c> of that block lets it be
    /// (CSS Writing Modes 4 §7.3.1). Not in a view without a height of its own.
    /// </summary>
    private bool TryGetLineLengthInAnAutoHeight(out double length)
    {
        length = 0;

        if (Position is CssConstants.Absolute or CssConstants.Fixed
            || LayoutEnvironment is not { ViewportSize.Height: > 0 and < UnlimitedHeight })
        {
            return false;
        }

        // The limits of a cell count here, too, though they do not hold the cell itself.
        CssBox block = ContainingBlock;
        double edges = block.ToBorderBoxHeight(0);
        double mostHeight = block.ToContentBoxBounds(block.ResolveDeclaredBlockSizeBounds(), edges).Clamp(double.PositiveInfinity);
        length = Math.Min(LayoutEnvironment.ViewportSize.Height, mostHeight);
        return length > 0;
    }

    /// <summary>
    /// How long the lines of this box with vertical text can be in a containing block without: as high as that is, or as
    /// <see cref="TryGetLineLengthInAnAutoHeight"/> has it. Those that do not wrap are longer where they need more, as they
    /// count whole in the least width. A grid holds its items to their areas once it knows those.
    /// </summary>
    internal double RoomForVerticalLines() =>
        TryGetPercentageBlockSizeBasis(out double height) || TryGetLineLengthInAnAutoHeight(out height)
            ? height : double.PositiveInfinity;

    /// <summary>
    /// CSS2.1 §10.4: the limits of the width this box is laid out with, its <c>min-width</c>/<c>max-width</c> unless
    /// it has vertical text (<see cref="CssBoxProperties.FrameMinWidth"/>), as used lengths, in the frame
    /// <c>box-sizing</c> names (the caller converts). A percentage resolves against the containing
    /// block's inline size, which is always definite; <c>max-width: none</c> is
    /// <see cref="double.PositiveInfinity"/>.
    /// </summary>
    /// <param name="percentBasis">What a percentage refers to where that is not the containing block's width
    /// as the box finds it: for a grid item, the width of its area, and <see cref="double.NaN"/> before it has one.</param>
    internal ReplacedBoxSizing.Bounds ResolveInlineSizeBounds(double? percentBasis = null)
    {
        // The limits of an image are those of the block it fills, which is held to them unless it is as wide as its content, or
        // the image floats in it and is measured for the box around both.
        if (FillsItsWrapper)
        {
            return IsIntrinsicSizingWidthKeyword(ParentBox!.Width) || Float != CssConstants.None && percentBasis is double.NaN
                ? ParentBox.ResolveInlineSizeBounds(percentBasis)
                : ReplacedBoxSizing.Bounds.Unconstrained;
        }

        // CSS Sizing 3 §5.1: an inline-axis percentage resolves against a containing block width
        // that is not known yet whenever this box is being measured to *decide* that width — a
        // shrink-to-fit float, an inline-block, a table cell. Such a percentage takes the
        // property's initial value (0 for min-width, none for max-width) rather than resolving
        // against nothing, which is the rule the block axis already follows below.
        //
        // Resolving it anyway is not merely imprecise, it inverts the result: the basis is zero,
        // so `max-width: calc(100% - 8px)` parses to a *negative* length that clamps to zero and
        // the box disappears. That is the MediaWiki thumbnail — the skin caps the photograph at
        // `calc(100% - (2 * 3px) - (2 * 1px))` inside a `float: right` figure, so the image came
        // out zero pixels wide, the figure shrank to its caption, and the article reflowed
        // around a thumbnail that was not there. A plain `max-width: 100%` reached zero the same
        // way but clamped to the same zero the box already had, which is why only the calc()
        // form was visible.
        double cbWidth = percentBasis ?? 0;
        bool inlineBasisIsDefinite = percentBasis is null ? TryGetWidthLimitBasis(out cbWidth) : !double.IsNaN(cbWidth);
        string minWidth = FrameMinWidth, maxWidth = FrameMaxWidth;

        // CSS Sizing 3 §5.2.1: while a box around this one is measured by its content, a percentage minimum refers to the
        // very width that is being measured, and is resolved against zero: `calc(10% + 20px)` is 20px. That box has a
        // width all the same: a float has all there is room for, and any box what the layout before this gave it. Taken
        // of that, `min-width: 50%` on a 100px image made a float in 400px 200px wide, where browsers make it 100px
        // wide, and `min-width: 150%` made an inline-block wider with every layout.
        double minBasis = inlineBasisIsDefinite && (percentBasis is not null || !IsInsideContentMeasurement()) ? cbWidth : 0;

        double min = 0;
        if (IsSizeConstraintLength(minWidth))
        {
            double v = ParseUsedWidth(minWidth, minBasis);
            if (v > 0 && !double.IsNaN(v))
                min = v;
        }

        double max = double.PositiveInfinity;
        if (IsSizeConstraintLength(maxWidth) && (inlineBasisIsDefinite || !maxWidth.Contains('%')))
        {
            double v = ParseUsedWidth(maxWidth, cbWidth);

            // A function of a percentage that comes to less than nothing is nothing, not none.
            if (v >= 0 || IsPercentageWidth(maxWidth) && !double.IsNaN(v))
                max = Math.Max(0, v);
        }

        return new ReplacedBoxSizing.Bounds(min, max);
    }

    /// <summary>
    /// Whether a <c>min-*</c>/<c>max-*</c> value is a length, percentage or math function this can
    /// resolve — as opposed to a keyword (<c>none</c>, <c>auto</c>, <c>fit-content</c>,
    /// <c>min-content</c>, <c>stretch</c>, <c>inherit</c>, …), which is left unconstrained.
    /// </summary>
    /// <remarks>
    /// The guard is load-bearing, not defensive: <see cref="CssLengthParser.ParseLength(string, double, double, bool)"/> resolves
    /// an unrecognised unit to <c>0px</c>, so handing it <c>max-width: fit-content</c> would clamp
    /// the box to nothing rather than leave it alone.
    /// </remarks>
    internal static bool IsSizeConstraintLength(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        string t = value.Trim();

        // `none` is max-*'s initial value. Zero is *not* excluded: it is min-*'s initial value and
        // a no-op there, but `max-height: 0` is a real clamp (WPT CSS2/normal-flow/max-height-101).
        if (t.Equals("none", StringComparison.OrdinalIgnoreCase))
            return false;

        char c0 = t[0];
        if (char.IsAsciiDigit(c0) || c0 == '.')
            return true;

        if ((c0 == '+' || c0 == '-') && t.Length > 1 && (char.IsAsciiDigit(t[1]) || t[1] == '.'))
            return true;

        return t.StartsWith("calc(", StringComparison.OrdinalIgnoreCase)
            || t.StartsWith("min(", StringComparison.OrdinalIgnoreCase)
            || t.StartsWith("max(", StringComparison.OrdinalIgnoreCase)
            || t.StartsWith("clamp(", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// CSS2.1 §10.7: the limits of the height this box is laid out with, its <c>min-height</c>/<c>max-height</c> unless
    /// it has vertical text (<see cref="CssBoxProperties.FrameMinHeight"/>), as used lengths, in the frame
    /// <c>box-sizing</c> names (the caller converts). A percentage against an <em>indefinite</em>
    /// containing block takes the property's initial value — <c>0</c> for <c>min-height</c>,
    /// <c>none</c> for <c>max-height</c> — so an unresolvable percentage never clamps anything.
    /// </summary>
    /// <param name="percentBasis">What a percentage refers to where that is not the containing block's height
    /// as the box finds it: for a grid item, the height of its area.</param>
    /// <remarks>
    /// There are none for a cell, which is as tall as its row. CSS2.1 §10.7 leaves open what its limits do, and browsers pass
    /// over both: with <c>max-height: 20px</c>, a cell was 20px tall around a 60px block. They only hold what some of the
    /// boxes in it refer to (<see cref="ResolveDeclaredBlockSizeBounds"/>).
    /// </remarks>
    internal ReplacedBoxSizing.Bounds ResolveBlockSizeBounds(double? percentBasis = null) =>
        Display == CssConstants.TableCell ? ReplacedBoxSizing.Bounds.Unconstrained : ResolveDeclaredBlockSizeBounds(percentBasis);

    /// <summary>
    /// <paramref name="borderBoxHeight"/> held to this box's <c>max-height</c> and <c>min-height</c> (CSS2.1 §10.7);
    /// <c>min-height</c> wins where they conflict, as <see cref="HoldToWidthLimits"/> has it for the width.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One that goes by the content held nothing: with <c>height: 10px; min-height: fit-content</c>, a box around one 40px tall
    /// was 10px tall, where browsers make it 40px tall.
    /// </para>
    /// <para>
    /// Those of a table hold its height (see <see cref="LeastTableHeight"/>), and not the rows, which may need more.
    /// </para>
    /// </remarks>
    /// <param name="contentHeight">How tall its content makes this box, from border edge to border edge.</param>
    internal double HoldToHeightLimits(double borderBoxHeight, double contentHeight)
    {
        bool goByContent = HasHeightLimitsByContent;

        if (IsTable || goByContent && HasHeightWithinLimitsByContent)
            return borderBoxHeight;

        var lengths = ResolveBlockSizeBounds();

        if (lengths.IsUnconstrained && !goByContent)
            return borderBoxHeight;

        double least = ResolveSpecifiedHeightToBorderBox(lengths.Min), most = ResolveSpecifiedHeightToBorderBox(lengths.Max);

        // Nothing is in the box yet where its column flexes it before it lays it out. The other limit can be a percentage of the
        // area that a grid has for the box.
        if (goByContent && !WaitsForItsColumn)
        {
            if (_gridItemLayout is { IsInProgress: true, HeightLimits: { } limits })
                (least, most) = limits;

            (least, most) = WithLimitsByContent(least, most, contentHeight);
        }

        return Math.Max(least, Math.Min(borderBoxHeight, most));
    }

    /// <summary>
    /// <paramref name="least"/> and <paramref name="most"/>, the border-box heights that the lengths among <c>min-height</c> and
    /// <c>max-height</c> come to, with the height by the content in place of each that goes by it.
    /// </summary>
    /// <param name="contentHeight">As in <see cref="HoldToHeightLimits"/>.</param>
    private (double Least, double Most) WithLimitsByContent(double least, double most, double contentHeight)
    {
        double byContent = HeightByContent(contentHeight);

        // With such a width, browsers make the box as tall by its ratio as it is by its height, or by those lengths. Here not
        // every box gets that width.
        if (GetsItsWidthFromItsHeight)
        {
            if (TryGetDefiniteSpecifiedBorderBoxHeight(out double own))
                byContent = HasWidthOfItsAreaUntilPlaced ? own : Math.Max(byContent, own);

            byContent = Math.Max(least, Math.Min(byContent, most));
        }

        return (IsSizeByContent(FrameMinHeight) ? byContent : least, IsSizeByContent(FrameMaxHeight) ? byContent : most);
    }

    /// <summary>The same for the height of the content box, where what is in it comes to <paramref name="extent"/>.</summary>
    private double HoldToContentHeightLimits(double height, double extent)
    {
        double edges = ToBorderBoxHeight(0);
        return Math.Max(0, HoldToHeightLimits(height + edges, extent + edges) - edges);
    }

    /// <summary>
    /// Whether this box is laid out at a height that its container has held to its limits already, also to those that go by its
    /// content. What is in it can be a percentage of that height, and come to more than what they were found by.
    /// </summary>
    /// <remarks>
    /// A column does that. A row stretches the box whatever is in it, and so do a grid, which holds it last
    /// (<see cref="HoldItemToItsLimits"/>), and a column one with vertical text. The width that a row gives one with vertical text
    /// goes by nothing in it either. But if an aspect ratio makes the limits, browsers go by how high the box is before the row
    /// stretches it.
    /// </remarks>
    private bool HasHeightWithinLimitsByContent =>
        IsStated(StatedSizes.Height) && _gridItemLayout is not { IsInProgress: true }
        && (!IsFlexItem()
            || (IsLaidOutOnItsSide
                ? ParentBox!.IsRowFlexContainer() && HasAspectRatio(this) && IsStated(StatedSizes.Width)
                : ParentBox!.IsColumnFlexContainer()));

    /// <summary>Whether <paramref name="size"/>, one of the <see cref="CssBoxProperties.StatedSizes"/>, is one that a container
    /// has stated, and not that the box is to find its own.</summary>
    private static bool IsStated(string? size) => size is not null && !IsAutoSize(size);

    /// <summary>
    /// The border-box height that <c>fit-content</c>, <c>min-content</c> and <c>max-content</c> are for this box, as its
    /// <c>height</c>, <c>min-height</c> or <c>max-height</c>, once it has its width: the one that its aspect ratio makes of
    /// that, as browsers have it, or without a ratio that of its content, <paramref name="contentHeight"/>. An image and a
    /// <c>&lt;canvas&gt;</c> have a ratio by their natural size.
    /// </summary>
    internal double HeightByContent(double contentHeight)
    {
        if (TryGetNaturalReplacedSize(out SizeF natural))
        {
            double ratio = RatioOfReplacedBox(natural, out var edgesInRatio);
            return ToBorderBoxHeight(ReplacedHeightOf(Size.Width - ToBorderBoxWidth(0), ratio, edgesInRatio));
        }

        return TryGetHeightOfItsRatio(Size.Width, out double height) ? height : contentHeight;
    }

    /// <summary>
    /// How tall its content made this box, from border edge to border edge, when it was last laid out as a block or as an item.
    /// </summary>
    internal double HeightOfContent { get; private set; }

    /// <summary>
    /// Whether the <c>min-height</c> or the <c>max-height</c> of this box goes by its content, as <c>fit-content</c> does.
    /// </summary>
    /// <remarks>
    /// Such a limit holds nothing for a table or a cell, which is as tall as its rows, or its row; nor for a field, which is as
    /// tall as its lines, whatever text is in it; nor for a <c>&lt;fieldset&gt;</c>, as in browsers. An <c>&lt;svg&gt;</c>, a frame
    /// and a video tell their height (<see cref="TryGetHeightOfReplacedContent"/>). Of an image and a <c>&lt;canvas&gt;</c>, layout
    /// has the natural size, but not in vertical text: it is laid out on its side there, and that size is not.
    /// </remarks>
    internal bool HasHeightLimitsByContent =>
        (IsSizeByContent(FrameMinHeight) || IsSizeByContent(FrameMaxHeight))
        && !IsTable && Display != CssConstants.TableCell && !IsFieldset
        && (AppliesSizeContainment || TellsItsSizeByAttributes || (IsReplaced
            ? !HasVerticalLines() && TryGetNaturalReplacedSize(out _)
            : !CssBoxHelper.IsFormControlWithDefaultMinWidth(this)));

    /// <summary>
    /// Whether browsers give this box its width by its aspect ratio, from its height or the limits of that: it has none of its
    /// own, and no column stretches it.
    /// </summary>
    private bool GetsItsWidthFromItsHeight =>
        IsFlexItem() && ParentBox!.IsColumnFlexContainer()
            ? GetsItsWidthFromItsRatio(this)
            : IsAutoSize(OwnWidth) && IsSizedByItsRatio(this);

    /// <summary>What <see cref="ResolveBlockSizeBounds"/> is for any box but a cell, for that as well.</summary>
    private ReplacedBoxSizing.Bounds ResolveDeclaredBlockSizeBounds(double? percentBasis = null)
    {
        // The height that what has waited in this column is laid out in is within them already.
        if (_hasWaitedFor is not null)
            return ReplacedBoxSizing.Bounds.Unconstrained;

        string minHeight = FrameMinHeight, maxHeight = FrameMaxHeight;

        double min = 0;
        if (IsSizeConstraintLength(minHeight)
            && TryResolveBlockSizeLength(minHeight, ref percentBasis, out double minLength)
            && minLength > 0)
        {
            min = minLength;
        }

        double max = double.PositiveInfinity;
        if (IsSizeConstraintLength(maxHeight)
            && TryResolveBlockSizeLength(maxHeight, ref percentBasis, out double maxLength)
            && maxLength >= 0)
        {
            max = maxLength;
        }

        return new ReplacedBoxSizing.Bounds(min, max);
    }

    /// <summary>Resolves one block-axis length, looking the percentage basis up at most once (it
    /// walks the ancestor chain) and reporting <see langword="false"/> when a percentage has no
    /// definite basis to resolve against.</summary>
    private bool TryResolveBlockSizeLength(string value, ref double? percentBasis, out double length)
    {
        length = 0;

        if (value.Contains('%'))
        {
            if (percentBasis is null)
                percentBasis = TryGetHeightLimitBasis(out double basis) ? basis : double.NaN;

            if (double.IsNaN(percentBasis.Value))
                return false;
        }

        length = ParseUsedHeight(value, percentBasis ?? 0);
        return !double.IsNaN(length) && !double.IsInfinity(length);
    }

    /// <summary>Moves a min/max bound out of the frame <c>box-sizing</c> names and into the content
    /// box, so it can clamp a content-box size. A no-op under the default <c>content-box</c>.</summary>
    internal ReplacedBoxSizing.Bounds ToContentBoxBounds(ReplacedBoxSizing.Bounds bounds, double borderAndPadding)
    {
        if (borderAndPadding <= 0 || !UsesBorderBoxSizing)
            return bounds;

        return new ReplacedBoxSizing.Bounds(
            Math.Max(0, bounds.Min - borderAndPadding),
            double.IsPositiveInfinity(bounds.Max) ? bounds.Max : Math.Max(0, bounds.Max - borderAndPadding));
    }

    /// <summary>
    /// What <c>min-width</c> and <c>max-width</c> hold the content box of this replaced box to, whose own width and ratio,
    /// or 0 for none, are given. A limit that goes by the content, as <c>max-content</c>, is the width that the box has
    /// where its <c>width</c> is <c>auto</c>.
    /// </summary>
    /// <remarks>
    /// Such a limit held nothing: <c>width: 100%; max-width: max-content</c>, for an image that is to fill its block but
    /// not to be larger than it is, made one of 40px 500px wide in a block of that width.
    /// </remarks>
    /// <param name="widthIsAuto">Whether the box has that width already. Then, such a maximum changes nothing, and such a
    /// minimum leaves nothing to a maximum, over which it wins.</param>
    /// <param name="edgesInRatio">See <see cref="ReplacedBoxSizing.Resolve"/>.</param>
    /// <param name="limitBasis">As in <see cref="ResolveInlineSizeBounds"/>.</param>
    internal ReplacedBoxSizing.Bounds ResolveReplacedWidthBounds(
        bool widthIsAuto, double naturalWidth, double ratio, (double Width, double Height) edgesInRatio, double? limitBasis = null)
    {
        var bounds = ToContentBoxBounds(ResolveInlineSizeBounds(limitBasis), ToBorderBoxWidth(0));

        if (widthIsAuto)
            return IsSizeByContent(MinWidth) ? ReplacedBoxSizing.Bounds.Unconstrained : bounds;

        // An image that fills the block around it still has the limits that hold that block. They do not hold it once more:
        // with `min-width: 50%; max-width: max-content`, the block is as wide as the minimum, and the image, too.
        if (FillsItsWrapper)
            return bounds;

        if (IsSizeByContent(MinWidth))
            bounds = bounds with { Min = ReplacedWidthByContent(naturalWidth, ratio, edgesInRatio) };

        if (IsSizeByContent(MaxWidth))
            bounds = bounds with { Max = ReplacedWidthByContent(naturalWidth, ratio, edgesInRatio) };

        return bounds;
    }

    /// <summary>
    /// How wide the content box of a replaced box is where its <c>width</c> is <c>auto</c>: what the ratio makes of its
    /// <c>height</c>, or its natural width, within what the ratio makes of the limits of the height. One of those that goes by
    /// the content, too, is what the ratio makes of the natural width.
    /// </summary>
    /// <param name="holdsByContent">Whether one of those holds the box at all.</param>
    private double ReplacedWidthByContent(
        double naturalWidth, double ratio, (double Width, double Height) edgesInRatio, bool holdsByContent = true)
    {
        if (!(ratio > 0))
            return naturalWidth;

        var heights = ToContentBoxBounds(ResolveBlockSizeBounds(), ToBorderBoxHeight(0));

        if (holdsByContent)
            heights = WithHeightByContent(heights, ReplacedHeightOf(naturalWidth, ratio, edgesInRatio));

        return TryResolveSpecifiedReplacedContentHeight(out double height)
            ? WidthOf(heights.Clamp(height))
            : new ReplacedBoxSizing.Bounds(heights.Min > 0 ? WidthOf(heights.Min) : 0, WidthOf(heights.Max)).Clamp(naturalWidth);

        double WidthOf(double height) => Math.Max(0, (height + edgesInRatio.Height) * ratio - edgesInRatio.Width);
    }

    /// <summary>
    /// What <c>min-height</c> and <c>max-height</c> hold the content box of this replaced box to, as
    /// <see cref="ResolveReplacedWidthBounds"/> has it for the width. A limit that goes by the content is the height that the box
    /// has where its <c>height</c> is <c>auto</c>: what the ratio makes of its width.
    /// </summary>
    /// <remarks>
    /// Such a limit held nothing: with <c>height: 100px; max-height: max-content</c>, an image of 40px by 20px was 200px by
    /// 100px, where browsers make it 40px by 20px.
    /// </remarks>
    /// <param name="width">How wide the box is before <paramref name="widthBounds"/> hold it: what its <c>width</c> says, or its
    /// natural width.</param>
    /// <param name="naturalHeight">Its height without a ratio.</param>
    internal ReplacedBoxSizing.Bounds ResolveReplacedHeightBounds(
        double width, double naturalHeight, double ratio, (double Width, double Height) edgesInRatio,
        ReplacedBoxSizing.Bounds widthBounds) =>
        WithHeightByContent(
            ToContentBoxBounds(ResolveBlockSizeBounds(), ToBorderBoxHeight(0)),
            ratio > 0 ? ReplacedHeightOf(widthBounds.Clamp(width), ratio, edgesInRatio) : naturalHeight);

    /// <summary>What the ratio of a replaced box makes of a <paramref name="width"/> of its content box.</summary>
    private static double ReplacedHeightOf(double width, double ratio, (double Width, double Height) edgesInRatio) =>
        Math.Max(0, (width + edgesInRatio.Width) / ratio - edgesInRatio.Height);

    /// <summary>
    /// <paramref name="bounds"/>, what the lengths among <c>min-height</c> and <c>max-height</c> hold this replaced box to, with
    /// <paramref name="height"/> in place of each that goes by the content.
    /// </summary>
    /// <remarks>
    /// Not for a <c>&lt;canvas&gt;</c> whose size is contained. It has no size by itself, and is measured here as if it had one.
    /// </remarks>
    private ReplacedBoxSizing.Bounds WithHeightByContent(ReplacedBoxSizing.Bounds bounds, double height) =>
        HasHeightLimitsByContent && (IsImage || !AppliesSizeContainment)
            ? new(IsSizeByContent(FrameMinHeight) ? height : bounds.Min, IsSizeByContent(FrameMaxHeight) ? height : bounds.Max)
            : bounds;

    /// <summary>
    /// The width a percentage <c>width</c>, <c>min-width</c> or <c>max-width</c> of this box refers to
    /// (CSS2.1 §10.1, §10.2): its containing block's content box, or the padding box a positioned box is
    /// placed in. Not above 0 before the containing block has a width.
    /// </summary>
    /// <remarks>
    /// The limits of an image, and its width, took the border box: in a 400px block with 20px of
    /// padding, a wide image with <c>max-width: 100%</c> came out 440px wide and ran out of the block,
    /// where browsers make it 400px wide.
    /// <para>
    /// The anonymous block around a block-level image is there for the layout alone, and its containing block is
    /// the image's: in a grid, its area. That made no difference but where the block is as wide as the image, as an
    /// item is that its column flex container or its grid does not stretch: a 60px image with <c>width: 50%</c>,
    /// centred in 200px, was half of itself, 30px wide, where browsers make it 100px wide.
    /// </para>
    /// </remarks>
    internal double PercentageSizeBasisWidth()
    {
        if (Position is CssConstants.Absolute or CssConstants.Fixed)
            return PositionedContainingBlockWidth();

        if (IsInVerticalText)
            return ContainingBlock?.AvailableWidth ?? 0;

        var block = BlockAroundThisImage;

        if (block?.ParentBox?.Display is "grid" or "inline-grid")
            return block.GridAreaWidth ?? block.AvailableWidth;

        return (block ?? this).ContainingBlockWidth;
    }

    /// <summary>
    /// The anonymous block around this box, if it is a block-level image (<see cref="CssLayoutEngine.WrappedImageOf"/>). It is
    /// there for the layout alone, and its containing block is that of the image. Not in vertical text, where the box fix-up
    /// mixes up the two sizes of the image.
    /// </summary>
    private CssBox? BlockAroundThisImage =>
        this is CssBoxImage && !IsInVerticalText && ParentBox is { } block && CssLayoutEngine.WrappedImageOf(block) == this ? block : null;

    /// <summary>
    /// Whether the box this one is in has vertical text. That is laid out on its side, and an image or a <c>&lt;canvas&gt;</c>
    /// in it is not: it is measured by the size it was laid out with last there.
    /// </summary>
    internal bool IsInVerticalText => ParentBox is { } parent && IsVerticalWritingMode(parent.WritingMode);

    /// <summary>
    /// What a percentage in the <c>min-width</c> or <c>max-width</c> of this box refers to as it is laid out:
    /// <see cref="PercentageSizeBasisWidth"/>, also where that is 0. In vertical text it is null:
    /// <see cref="ResolveInlineSizeBounds"/> finds it then.
    /// </summary>
    internal double? LimitBasisWidth() => IsInVerticalText ? null : Math.Max(0, PercentageSizeBasisWidth());

    /// <summary>
    /// What a percentage in the <c>width</c> of this box refers to as it is laid out, if it is a replaced one:
    /// <see cref="PercentageSizeBasisWidth"/>, but not less than 0. For an image that fills the block around it
    /// (<see cref="CssBoxImage.FillsItsBlock"/>) it is what that leaves between the margins of the image.
    /// </summary>
    /// <remarks>
    /// A positioned image is given <c>width: 100%</c> as well, but is a percentage of another box. So it is as wide as its own
    /// <c>width</c> makes it, which is <see cref="double.NaN"/> here where that goes by the content.
    /// </remarks>
    internal double WidthBasis()
    {
        if (this is not CssBoxImage { FillsItsBlock: true } image)
            return Math.Max(0, PercentageSizeBasisWidth());

        if (Position is not (CssConstants.Absolute or CssConstants.Fixed))
            return Math.Max(0, ParentBox!.AvailableWidth - ActualMarginLeft - ActualMarginRight);

        return IsIntrinsicSizingWidthKeyword(image.DeclaredWidth!)
            ? double.NaN
            : ResolveSpecifiedWidthToBorderBox(ParseUsedWidth(image.DeclaredWidth, PercentageSizeBasisWidth()));
    }

    /// <summary>
    /// The used content width this box's specified <c>width</c> names, or <see langword="false"/>
    /// when there is none to use — <c>auto</c>, empty, an intrinsic-sizing keyword, or <c>stretch</c>
    /// before the containing block has a width, as while its content is measured for one, or a percentage
    /// where <paramref name="availableInlineSize"/> is <see cref="double.NaN"/> for that. A replaced
    /// box then takes its inline axis from its natural size, or from the block axis through its
    /// ratio.
    /// </summary>
    /// <remarks>
    /// Where the anonymous block that an image fills (<see cref="FillingImage"/>) is as wide as its content, there is nothing
    /// to fill, and the image has no width, as with the keyword itself.
    /// </remarks>
    internal bool TryResolveSpecifiedReplacedContentWidth(double availableInlineSize, out double contentWidth)
    {
        contentWidth = 0;

        string width = FillsItsWrapper ? ParentBox!.Width : Width;

        if (width == CssConstants.Auto || string.IsNullOrEmpty(width) || IsIntrinsicSizingWidthKeyword(width)
            || StretchesWidth && availableInlineSize <= 0
            || double.IsNaN(availableInlineSize) && IsPercentageWidth(Width))
            return false;

        double specified = ParseUsedWidth(Width, availableInlineSize);
        if (double.IsNaN(specified) || double.IsInfinity(specified) || specified < 0 && !IsPercentageWidth(Width))
            return false;

        // A function of a percentage that comes to less than nothing is nothing, not auto.
        contentWidth = ResolveSpecifiedWidthToContentBox(specified);
        return true;
    }

    /// <summary>
    /// The used content height this box's specified <c>height</c> names, or <see langword="false"/>
    /// when there is none to use — <c>auto</c>, an intrinsic-sizing keyword, or (CSS2.1 §10.5) a
    /// percentage with no definite basis to resolve against, which computes to <c>auto</c>. A
    /// replaced box then takes its block axis from its natural size, or from the inline axis
    /// through its ratio.
    /// </summary>
    internal bool TryResolveSpecifiedReplacedContentHeight(out double contentHeight)
    {
        contentHeight = 0;

        if (Height == CssConstants.Auto || string.IsNullOrEmpty(Height) || IsIntrinsicSizingHeightKeyword(Height))
            return false;

        double basis = 0;
        if (Height.Contains('%') && !TryGetPercentageBlockSizeBasis(out basis))
            return false;

        double specified = ParseUsedHeight(Height, basis);
        if (double.IsNaN(specified) || double.IsInfinity(specified) || specified < 0)
            return false;

        contentHeight = ResolveSpecifiedHeightToContentBox(specified);
        return true;
    }

    /// <summary>
    /// CSS2.1 §10.3.2/§10.6.2 then §10.4: the used <em>content</em> size of a replaced box that
    /// carries a natural size (<see cref="CssBoxProperties.IntrinsicReplacedSize"/> — a
    /// <c>&lt;canvas&gt;</c>). An axis the author left <c>auto</c> comes from the natural size, or
    /// from the other axis through the ratio when that one is stated; then the min/max constraints
    /// are applied to both together.
    /// </summary>
    /// <remarks>
    /// Shared by the atomic inline-level path (<see cref="CssLayoutEngine"/>'s inline flow) and the
    /// block-level one (<see cref="ResolveBlockUsedWidth"/> / <see cref="ResolveUsedBlockHeight"/>),
    /// so a <c>display: block</c> canvas is sized by the same rules as an inline one.
    /// </remarks>
    /// <param name="natural">The natural size with the box's zoom in it (<see cref="ZoomNaturalSize"/>).</param>
    /// <param name="ignoresHeightLimits">Whether to size it without its <c>min-height</c> and
    /// <c>max-height</c>.</param>
    /// <param name="limitBasis">What a percentage in its <c>min-width</c> or <c>max-width</c> refers to, see
    /// <see cref="ResolveInlineSizeBounds"/>.</param>
    internal void ResolveReplacedContentSize(
        SizeF natural, double availableInlineSize, out double contentWidth, out double contentHeight,
        bool ignoresHeightLimits = false, double? limitBasis = null)
    {
        bool widthIsAuto = !TryResolveSpecifiedReplacedContentWidth(availableInlineSize, out contentWidth);
        bool heightIsAuto = !TryResolveSpecifiedReplacedContentHeight(out contentHeight);

        if (widthIsAuto)
            contentWidth = natural.Width;
        if (heightIsAuto)
            contentHeight = natural.Height;

        double ratio = RatioOfReplacedBox(natural, out var edgesInRatio);
        var widthBounds = ResolveReplacedWidthBounds(widthIsAuto, natural.Width, ratio, edgesInRatio, limitBasis);
        var heightBounds = ignoresHeightLimits
            ? ReplacedBoxSizing.Bounds.Unconstrained
            : ResolveReplacedHeightBounds(contentWidth, natural.Height, ratio, edgesInRatio, widthBounds);

        ReplacedBoxSizing.Resolve(
            ref contentWidth, ref contentHeight, widthIsAuto, heightIsAuto, ratio, edgesInRatio, widthBounds, heightBounds);
    }

    /// <summary>The ratio that a replaced box of a <paramref name="natural"/> size is sized by, or 0 for none.</summary>
    /// <remarks>
    /// CSS Sizing 4 §4: an author <c>aspect-ratio</c> is a <em>preferred</em> ratio that replaces the natural one for filling in
    /// whichever axis is <c>auto</c>.
    /// </remarks>
    /// <param name="edgesInRatio">See <see cref="ReplacedBoxSizing.Resolve"/>.</param>
    private double RatioOfReplacedBox(SizeF natural, out (double Width, double Height) edgesInRatio)
    {
        if (TryParseAspectRatio(AspectRatio, out double preferred) && preferred > 0)
        {
            edgesInRatio = EdgesInDeclaredRatio();
            return preferred;
        }

        edgesInRatio = default;
        return natural.Height > 0 ? natural.Width / natural.Height : 0;
    }

    /// <summary>
    /// <paramref name="contentHeight"/>, the height of the content box of a replaced box of a <paramref name="natural"/> size,
    /// held to its <c>min-height</c> and <c>max-height</c> before the box has its width. One that goes by the content is what the
    /// ratio makes of the natural width then, whatever <c>width</c> the box is given.
    /// </summary>
    private double HoldReplacedContentHeight(double contentHeight, SizeF natural)
    {
        double ratio = RatioOfReplacedBox(natural, out var edgesInRatio);

        return ResolveReplacedHeightBounds(
            natural.Width, natural.Height, ratio, edgesInRatio, ReplacedBoxSizing.Bounds.Unconstrained).Clamp(contentHeight);
    }

    /// <summary>
    /// The padding and the borders of this box, across and down, where the <c>aspect-ratio</c> it declares is one of its border
    /// box, and nothing where it is one of the content box.
    /// </summary>
    /// <remarks>
    /// CSS Sizing 4 §4: a declared ratio is that of the box <c>box-sizing</c> names, but one with <c>auto</c> is that of the
    /// content box, as a natural one is. An image had each as one of its content box: under <c>border-box</c>, with
    /// <c>width: 200px; padding: 10px; aspect-ratio: 2</c>, it was 110px high, where browsers make it 100px high.
    /// </remarks>
    internal (double Width, double Height) EdgesInDeclaredRatio() =>
        HasRatioOfItsBorderBox
            ? (ActualPaddingLeft + ActualPaddingRight + ActualBorderLeftWidth + ActualBorderRightWidth,
               ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth)
            : default;

    /// <summary>
    /// Whether the <c>aspect-ratio</c> that this box declares is one of its border box (<see cref="EdgesInDeclaredRatio"/>).
    /// </summary>
    private bool HasRatioOfItsBorderBox =>
        UsesBorderBoxSizing && !AspectRatio.Contains(CssConstants.Auto, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A natural size of this box, zoomed as browsers zoom it: with <c>zoom: 2</c>, a canvas of 20 × 10 is 40 × 20.
    /// </summary>
    internal SizeF ZoomNaturalSize(double width, double height)
    {
        double zoom = EffectiveZoom;
        return new SizeF((float)(width * zoom), (float)(height * zoom));
    }

    /// <summary>
    /// The natural (intrinsic) size of a replaced box, with its zoom, from whichever source it has one: the
    /// <c>width</c>/<c>height</c> content attributes a <c>&lt;canvas&gt;</c> records in
    /// <see cref="CssBoxProperties.IntrinsicReplacedSize"/>, or the decoded bitmap behind an
    /// <c>&lt;img&gt;</c>'s word. <see langword="false"/> for every non-replaced box, and for a
    /// replaced one whose content has not loaded (which has no natural size to offer).
    /// </summary>
    private bool TryGetNaturalReplacedSize(out SizeF natural)
    {
        // CSS Containment 2 §3.2: a size-contained replaced element "must be treated as having no
        // natural dimensions and no natural aspect ratio" — the bitmap or the canvas attributes are
        // contents like any other, and just as unobservable from outside.
        if (AppliesSizeContainment)
        {
            natural = default;
            return false;
        }

        if (IntrinsicReplacedSize is { Width: > 0, Height: > 0 } declared)
        {
            natural = ZoomNaturalSize(declared.Width, declared.Height);
            return true;
        }

        if (LayoutEnvironment != null
            && Words.Count == 1 && Words[0] is CssRectImage { Image: not null } imageWord
            && LayoutEnvironment.GetImageIntrinsics(imageWord.Image) is { Width: > 0, Height: > 0 } bitmap)
        {
            natural = ZoomNaturalSize(bitmap.Width, bitmap.Height);
            return true;
        }

        natural = default;
        return false;
    }

    /// <summary>
    /// CSS2.1 §10.3.4/§10.6.5: the used border-box size of a <em>block-level or out-of-flow</em>
    /// replaced box. Both axes come from the replaced rules (§10.3.2/§10.6.2), never from the
    /// containing block's width or from an inset constraint equation — an
    /// <c>&lt;img position:absolute; left:4em; right:0; top:4em; bottom:0&gt;</c> keeps its natural
    /// size and lets <c>right</c>/<c>bottom</c> give way, rather than stretching across the inset
    /// box (WPT CSS2/positioning/abspos-025).
    /// </summary>
    internal bool TryResolveReplacedBorderBoxSize(double availableInlineSize, out double width, out double height)
    {
        width = 0;
        height = 0;

        if (!TryGetNaturalReplacedSize(out SizeF natural))
            return false;

        ResolveReplacedContentSize(natural, availableInlineSize, out double contentWidth, out double contentHeight,
            limitBasis: LimitBasisWidth());

        // ResolveReplacedContentSize answers in *content* sizes — that is the frame the natural
        // size and the ratio are stated in, and the one its min/max clamp works in. So the border
        // box is the content box plus the edges, always. Converting with
        // ResolveSpecifiedWidthToBorderBox instead treated the number as an author-specified
        // length, which under `box-sizing: border-box` is already inclusive — so the padding and
        // border were dropped: a 16x16 image with `padding: 1px 2px 3px 4px; box-sizing:
        // border-box` reported a 16x16 border box where its content alone is 16x16 and the box is
        // 22x20 (css-flexbox/image-as-flexitem-size-007), and one sized from the other axis
        // through its ratio came out the content size in both.
        width = Math.Max(0, contentWidth
            + ActualBorderLeftWidth + ActualBorderRightWidth + ActualPaddingLeft + ActualPaddingRight);
        height = Math.Max(0, contentHeight
            + ActualBorderTopWidth + ActualBorderBottomWidth + ActualPaddingTop + ActualPaddingBottom);
        return true;
    }

    /// <summary>
    /// Whether this box has a <c>min-width</c> or a <c>max-width</c> for <see cref="HoldContributions"/> to
    /// hold it to, or a limit of its height that holds its width through its <c>aspect-ratio</c>. An inline box takes none,
    /// and those of a table with vertical text hold its rows, not its columns.
    /// </summary>
    internal bool HasWidthLimits =>
        (IsBlock || Display is CssConstants.ListItem or CssConstants.InlineBlock or "inline-flex" or "inline-grid"
            || IsHorizontalTable)
        && (MaxWidthOnThePage is not (null or "" or "none") || MinWidthOnThePage is not (null or "" or "0" or CssConstants.Auto)
            || HasLimitsToTransfer);

    /// <summary>
    /// Holds <paramref name="min"/> and <paramref name="max"/>, the least and the greatest border-box width measured from
    /// this box's content or its <c>width</c>, to its <c>max-width</c> and <c>min-width</c>, as what the box adds to the
    /// widths of the box around it is (CSS Sizing 3 §5.2). Without a length for its <c>width</c>, they are held to what
    /// <see cref="TransferredWidthBounds"/> makes of its <c>max-height</c> and <c>min-height</c> before that.
    /// </summary>
    /// <remarks>
    /// A box as wide as its content took no notice of the limits of the blocks in it: a float around a
    /// block with <c>min-width: 400px</c> was as wide as the text in the block, and one around a paragraph
    /// with <c>max-width: 100px</c> as wide as the paragraph is without, where browsers make them 400 and
    /// 100px wide.
    /// <para>
    /// A percentage refers to the width being measured: a maximum with one holds nothing, and a minimum
    /// takes it for zero (§5.2.1). <c>fit-content</c> is <c>min-content</c> in the least width, for want of
    /// any room, and <c>max-content</c> in the greatest. The form controls are left out for the minimums they
    /// have by default (see <see cref="CssBoxHelper.IsFormControlWithDefaultMinWidth"/>).
    /// </para>
    /// <para>
    /// A box with vertical text in one without is measured by the length of its lines, which is its height, as only its
    /// layout tells how wide they make it. Whatever that comes to, it is within the limits of its width.
    /// </para>
    /// <para>
    /// The limits of a table were left out, for the table algorithm to hold it to: a float around one with
    /// <c>min-width: 200px</c> was as wide as what the cells hold, and the table ran out of it, where browsers make both
    /// 200px wide. It is no narrower than its columns need, whatever they are (<see cref="WidthForColumns"/>).
    /// </para>
    /// </remarks>
    /// <param name="content">The min- and max-content widths of the box, where they are known.</param>
    /// <param name="throughItsRatio">Whether the limits of its height hold it as well.</param>
    internal void HoldContributions(
        ref double min, ref double max, (double Min, double Max)? content = null, bool throughItsRatio = true)
    {
        if (!HasWidthLimits || HasVerticalLines() && !HasTurnedLimits())
            return;

        if (IsLaidOutOnItsSide)
        {
            var bounds = WidthBoundsOnThePage(percentBasis: double.NaN);
            bounds = new(ResolveSpecifiedWidthToBorderBox(bounds.Min), ResolveSpecifiedWidthToBorderBox(bounds.Max));
            (min, max) = (bounds.Clamp(min), bounds.Clamp(max));
            return;
        }

        string maxWidth = FrameMaxWidth, minWidth = FrameMinWidth;
        var (maxSize, minSize) = (ContentSizeOf(maxWidth), ContentSizeOf(minWidth));
        double minContent = min, maxContent = max;

        // Those are the widths of the content already, unless the box has a width of its own. The content is measured
        // again only for a length, which was found without it: in a nest of boxes with such limits, that would double
        // the work at every level otherwise.
        bool hasLength = IsSizeConstraintLength(Width) && !IsPercentageWidth(Width);

        if (content is { } known)
            (minContent, maxContent) = known;
        else if (hasLength && (maxSize ?? minSize) is not null)
            MeasureContentWidths(out minContent, out maxContent);
        else if (HasMinOrMaxContentWidth(out _) && _contentWidths is { } measured)
            (minContent, maxContent) = measured;

        // An image can be narrower in a box around it, but not by a limit that goes by its own width.
        if (HasNaturalWidth)
            minContent = maxContent;

        if (throughItsRatio)
        {
            var transferred = TransferredWidthBounds();
            (minContent, maxContent) = (transferred.Clamp(minContent), transferred.Clamp(maxContent));

            if (!hasLength)
                (min, max) = (transferred.Clamp(min), transferred.Clamp(max));
        }

        // An item of a flex row that flexes from a length for its width adds that where it cannot flex to anything else, as
        // browsers have it: `min-width: fit-content` is `min-content` in both then, unless the item can grow, and `max-width:
        // fit-content` is `max-content` in both, unless it can shrink, or the row wraps.
        if (hasLength && ParentBox is { } row && row.IsRowFlexContainer() && IsAutoSize(FlexBasis))
        {
            if (minSize == ContentSize.Fit && ParseFlexFactor(FlexGrow, 0) == 0)
                minSize = ContentSize.Min;

            if (maxSize == ContentSize.Fit && ParseFlexFactor(FlexShrink, 1) == 0 && row.FlexWrap is not ("wrap" or "wrap-reverse"))
                maxSize = ContentSize.Max;
        }

        double most = IsSizeConstraintLength(maxWidth) && !maxWidth.Contains('%') && !IsNoLimitOfATable(maxWidth, ResolveMaxWidthLength(0))
            ? ResolveSpecifiedWidthToBorderBox(ResolveMaxWidthLength(0)) : double.PositiveInfinity;
        double least = minWidth != "0" && IsSizeConstraintLength(minWidth) && !CssBoxHelper.IsFormControlWithDefaultMinWidth(this)
            ? ResolveSpecifiedWidthToBorderBox(ResolveMinWidthLength(0)) : double.NegativeInfinity;

        // A table that takes all the room there is does not need it.
        double maxContentAtLeast = IsHorizontalTable && minSize == ContentSize.Max && maxContent >= CssLayoutEngineTable.AllTheRoom
            ? CssLayoutEngineTable.GetContentWidths(this, needsEnd: true).Greatest : maxContent;

        double columns = WidthForColumns();
        min = Math.Max(Hold(min, fitContent: minContent), columns);
        max = Math.Max(Hold(max, fitContent: maxContent), columns);

        double Hold(double width, double fitContent) => Math.Max(
            Math.Min(width, WidthOf(maxSize, maxContent, fitContent) ?? most),
            WidthOf(minSize, maxContentAtLeast, fitContent) ?? least);

        double? WidthOf(ContentSize? size, double maxContent, double fitContent) => size switch
        {
            ContentSize.Min => minContent,
            ContentSize.Max => maxContent,
            ContentSize.Fit => fitContent,
            _ => null,
        };
    }

    /// <summary>
    /// The least and the greatest width of this table's border box by its <c>min-width</c> and <c>max-width</c>
    /// in a containing block <paramref name="containingWidth"/> wide (see <see cref="BorderBoxWidthLimits"/>).
    /// </summary>
    /// <remarks>
    /// Beside floats, <c>stretch</c> and <c>fit-content</c> are within the room that they leave, as the width of the table is.
    /// </remarks>
    internal (double Least, double Most) TableWidthLimits(double containingWidth)
    {
        var (least, most) = BorderBoxWidthLimits(containingWidth, isOnALine: true);

        if (WidthBesideFloats is double room)
        {
            least = GoesByTheRoom(SpecifiedMinWidth) ? Math.Min(least, room) : least;
            most = GoesByTheRoom(SpecifiedMaxWidth) ? Math.Min(most, room) : most;
        }

        return (least, most);

        static bool GoesByTheRoom(string limit) => IsStretch(limit) || ContentSizeOf(limit) == ContentSize.Fit;
    }

    /// <summary>
    /// The border-box width that <paramref name="limit"/>, the <c>min-width</c> or the <c>max-width</c> of this box, holds it
    /// to where it is laid out, if that goes by the content, as <c>max-content</c> does; <see langword="false"/> for any other.
    /// </summary>
    /// <remarks>
    /// In its own layout, a table goes by its columns otherwise than for a box around it that measures it (see
    /// <see cref="CssLayoutEngineTable.GetContentWidths"/>). Chromium goes by that measurement for a positioned one.
    /// </remarks>
    private bool TryGetWidthLimitByContent(string limit, double containingWidth, bool isMinimum, out double borderBoxWidth)
    {
        bool needsEnd = isMinimum && ContentSizeOf(limit) == ContentSize.Max;

        if (!IsHorizontalTable || !IsSizeByContent(limit) || !needsEnd && CssBoxHelper.IsOutOfFlowPositioned(this))
            return TryGetWidthByContent(limit, containingWidth, out borderBoxWidth);

        EnsureDescendantWordsMeasured(LayoutEnvironment);
        var (least, greatest) = CssLayoutEngineTable.GetContentWidths(this, needsEnd);
        borderBoxWidth = WidthByContent(limit, containingWidth, least, greatest) ?? 0;
        return true;
    }

    /// <summary>
    /// Whether this is a table, and <paramref name="maximum"/> a function for its <c>max-width</c> that the style engine cannot
    /// read (<see cref="IsFunctionNotRead"/>). The table takes that for none, as it does for its <c>width</c>.
    /// </summary>
    private bool IsNoLimitOfATable(string maximum, double length) =>
        Display is CssConstants.Table or CssConstants.InlineTable && IsFunctionNotRead(maximum, length);

    /// <summary>
    /// Whether <paramref name="size"/>, which comes to <paramref name="length"/>, is a function that the style engine cannot
    /// read, as <c>round()</c>. That comes to nothing, but so does <c>calc(10px - 20px)</c>, which it can read, and which is 0.
    /// </summary>
    internal static bool IsFunctionNotRead(string size, double length)
    {
        if (length > 0)
            return false;

        for (int open = size.IndexOf('('); open >= 0; open = size.IndexOf('(', open + 1))
        {
            int name = open;
            while (name > 0 && (char.IsAsciiLetter(size[name - 1]) || size[name - 1] == '-'))
                name--;

            if (size[name..open].ToLowerInvariant() is not ("" or "calc" or "min" or "max" or "clamp"))
                return true;
        }

        return double.IsNaN(length);
    }

    /// <summary>
    /// Whether this box is a table that declares a fixed layout: <c>table-layout: fixed</c> and a width of its own (CSS 2.1
    /// §17.5.2.1). What that comes to is not known before the width around the table is.
    /// </summary>
    /// <remarks>
    /// While a flex or a grid container lays out a table without a width, it states the one that it has found for
    /// it. That turned the fixed layout on: in a 400px row, a table with <c>table-layout: fixed; flex: 1</c>
    /// gave cells of 30px and 50px 200px each, where browsers give them 150px and 250px. In browsers, <c>min-content</c> and
    /// <c>fit-content</c> are widths for it, too. Here they are only where the container has stated what they come to.
    /// </remarks>
    internal bool HasFixedTableLayout =>
        Display is CssConstants.Table or CssConstants.InlineTable
        && string.Equals(TableLayout, "fixed", StringComparison.OrdinalIgnoreCase)
        && (CssLayoutEngineTable.IsTableWidth(OwnWidth) || IsStretch(OwnWidth)
            || ContentSizeOf(OwnWidth) is ContentSize.Min or ContentSize.Fit && CssLayoutEngineTable.IsTableWidth(Width));

    /// <summary>Whether this is a table with horizontal text, whose columns are beside one another.</summary>
    private bool IsHorizontalTable =>
        Display is CssConstants.Table or CssConstants.InlineTable && !IsVerticalWritingMode(WritingMode);

    /// <summary>
    /// The width that the columns of this box need where it is a table, from border edge to border edge: it is
    /// never narrower, whatever its <c>width</c> and its limits (CSS Tables 3). 0 for any other box, and for a table
    /// with vertical text, whose columns lie one below another.
    /// </summary>
    private double WidthForColumns() => IsHorizontalTable ? LeastTableWidth() : 0;

    /// <summary>
    /// <paramref name="borderBoxWidth"/>, that this box is given, or what its columns need where it is a table
    /// and that is more: a table is never narrower, whatever its <c>width</c> and its limits (CSS Tables 3).
    /// </summary>
    /// <remarks>
    /// The table algorithm sees to that, but a box is placed before it runs. A right float with
    /// <c>max-width: 60px</c> around 80px of columns began 60px from its block's right edge, and ran 20px
    /// past it.
    /// </remarks>
    internal double WidenToColumns(ILayoutEnvironment g, double borderBoxWidth)
    {
        // With neither a width nor a max-width, it is as wide as its content, and so are its columns.
        if (Display is not (CssConstants.Table or CssConstants.InlineTable)
            || !IsSizeConstraintLength(Width) && FrameMaxWidth is null or "" or "none")
        {
            return borderBoxWidth;
        }

        EnsureDescendantWordsMeasured(g);
        return Math.Max(borderBoxWidth, LeastTableWidth());
    }

    /// <summary>
    /// How narrow this table is at the least (see <see cref="CssLayoutEngineTable.GetLeastWidth"/>), which is
    /// measured once in a layout: each table around it asks for it again.
    /// </summary>
    private double LeastTableWidth()
    {
        if (_leastTableWidth is not { } known || known.LayoutPass != LayoutPass)
            _leastTableWidth = known = (LayoutPass, CssLayoutEngineTable.GetLeastWidth(this));

        return known.Width;
    }

    private (long LayoutPass, double Width)? _leastTableWidth;

    /// <summary>
    /// Holds <paramref name="borderBoxWidth"/>, the least or the greatest width that this table cell asks of its columns, to its
    /// <c>max-width</c> and <c>min-width</c>, where those are lengths. Browsers pass over a percentage there, and a keyword.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.4 leaves open what they do for a cell, and a cell took no notice of them. But pages cut a line off in a cell
    /// with <c>max-width: 0</c>, next to <c>white-space: nowrap</c>, <c>overflow: hidden</c> and an ellipsis: browsers let its
    /// column be as narrow as the other columns leave it.
    /// </remarks>
    internal double HoldCellWidth(double borderBoxWidth)
    {
        double width = CapCellWidth(borderBoxWidth);

        return IsLimitOfACell(MinWidth)
            ? Math.Max(width, ResolveSpecifiedWidthToBorderBox(ResolveMinWidthLength(0)))
            : width;
    }

    /// <summary>The same for the <c>max-width</c> alone, to which a cell's own <c>width</c> is held as well.</summary>
    internal double CapCellWidth(double borderBoxWidth) =>
        IsLimitOfACell(MaxWidth)
            ? Math.Min(borderBoxWidth, ResolveSpecifiedWidthToBorderBox(ResolveMaxWidthLength(0)))
            : borderBoxWidth;

    private bool IsLimitOfACell(string limit) =>
        IsSizeConstraintLength(limit) && !limit.Contains('%') && !IsVerticalWritingMode(WritingMode);

    // The intrinsic-width measurements of this box's content in progress, and of any box's content
    // on this thread: see IsInsideContentMeasurement.
    private int _contentMeasurementDepth;

    [ThreadStatic] private static int _contentMeasurements;

    /// <summary>
    /// Marks this box's content as being measured for its intrinsic width until disposed.
    /// </summary>
    private ContentMeasurement MeasureContent() => new(this);

    private readonly struct ContentMeasurement : IDisposable
    {
        private readonly CssBox _box;

        public ContentMeasurement(CssBox box)
        {
            _box = box;
            box._contentMeasurementDepth++;
            _contentMeasurements++;
        }

        public void Dispose()
        {
            _box._contentMeasurementDepth--;
            _contentMeasurements--;
        }
    }

    /// <summary>
    /// Whether the content of a box around this one is being measured for its intrinsic width.
    /// </summary>
    /// <remarks>
    /// A percentage margin or padding of this box then refers to a width that depends on the
    /// measurement, and CSS Sizing 3 §5.2.1 resolves such a cyclic percentage against zero for
    /// intrinsic size contributions: a float holding a block with <c>padding-left: 10%</c> and a
    /// word is as wide as the word, and the padding a tenth of that. The same section takes a
    /// cyclic percentage width for auto, as <see cref="ComputeShrinkToFitWidth"/> does. A float,
    /// or an absolutely positioned box, takes the width it has room for before it measures its
    /// content, and a percentage resolved against that made it as much wider.
    /// <para>
    /// Nor does what a side margin came to in an earlier layout count into the measurement, but the
    /// margin as it is specified: see <see cref="CssBoxProperties.SetSolvedSideMargins"/>.
    /// </para>
    /// <para>
    /// What is in an item of a column that wraps is not measured, but laid out, where that column finds its
    /// lines (<see cref="StackFlexColumnLines"/>). The item has its width then, and a percentage of it counts:
    /// it can make the item taller, and with that the lines other ones.
    /// </para>
    /// </remarks>
    protected override bool IsInsideContentMeasurement()
    {
        if (_contentMeasurements == 0)
            return false;

        for (var box = ParentBox; box != null; box = box.ParentBox)
        {
            if (box._contentMeasurementDepth > 0)
                return true;

            if (box.ParentBox is { IsFindingItsLines: true })
                return false;
        }

        return false;
    }

    /// <summary>The width of the longest word in this box, with the borders and padding around it.</summary>
    /// <param name="asMeasured">
    /// Whether every image counts with the width that it has now, which is how far it reaches once it is laid out, and not
    /// with the one that it adds to a box measured by its content (see <see cref="CssBoxImage.ContributedWidth"/>).
    /// </param>
    internal double GetMinimumWidth(bool asMeasured = false)
    {
        LayoutWorkTrace.Count(LayoutWorkTrace.Counters.IntrinsicCalls);
        using var trace = LayoutWorkTrace.Measure(LayoutWorkTrace.Ops.Intrinsic);
        using var measuring = MeasureContent();

        double maxWidth = 0;
        CssRect? maxWidthWord = null;
        CssBoxHelper.GetMinimumWidth_LongestWord(this, asMeasured, ref maxWidth, ref maxWidthWord);

        double padding = 0f;
        if (maxWidthWord != null)
        {
            var box = maxWidthWord.OwnerBox;
            while (box != null)
            {
                padding += box.ActualBorderRightWidth + box.ActualPaddingRight + box.ActualBorderLeftWidth + box.ActualPaddingLeft;
                box = box != this ? box.ParentBox : null;
            }
        }

        return maxWidth + padding;
    }

    /// <summary>
    /// Min/max-content width measured from this box's <em>content</em>, ignoring
    /// its own explicit width (a percentage width is resolved against the caller's
    /// context, so for grid track sizing it is treated as auto). Descendants'
    /// explicit widths are honoured. Used by the grid track-sizing algorithm.
    /// </summary>
    internal void GetContentMinMaxWidth(out double minWidth, out double maxWidth)
    {
        LayoutWorkTrace.Count(LayoutWorkTrace.Counters.IntrinsicCalls);
        using var trace = LayoutWorkTrace.Measure(LayoutWorkTrace.Ops.Intrinsic);
        using var measuring = MeasureContent();

        // CSS Containment 2 §3.2: a size-contained box measures as though it were empty, so there
        // are no contents here to measure.
        if (TryGetContainedIntrinsicWidth(out minWidth, out maxWidth))
            return;

        // The walk counts border and padding where they lie, on each line and each word's path.
        CssBoxHelper.GetMinMaxSumWords(this, out double min, out maxWidth, suppressExplicitWidthFor: this);
        minWidth = LeastWidth(min);
        if (maxWidth < minWidth)
            maxWidth = minWidth;
    }

    /// <summary>
    /// <paramref name="min"/>, or none where it comes of space without an end: a page whose width is not known is laid out in
    /// 99999px first, and an image with a <c>width</c> of 100% is that wide there.
    /// </summary>
    /// <remarks>
    /// It was none in any page, so a line of 12,000 characters that <c>white-space: pre</c> keeps on one would count for nothing
    /// in a flex item.
    /// </remarks>
    private double LeastWidth(double min) => min < 90999 || ContainingBlock is { Size.Width: < 90999 } ? min : 0;

    internal void GetMinMaxWidth(out double minWidth, out double maxWidth)
    {
        LayoutWorkTrace.Count(LayoutWorkTrace.Counters.IntrinsicCalls);
        using var trace = LayoutWorkTrace.Measure(LayoutWorkTrace.Ops.Intrinsic);
        using var measuring = MeasureContent();

        // CSS Containment 2 §3.2: a size-contained box measures as though it were empty, unless it
        // has a width. Ahead of the grid branch below for the same reason it is ahead of the word
        // walk: a contained grid's tracks are contents too, and are exactly as unobservable as its text.
        minWidth = maxWidth = 0;
        if (AppliesSizeContainment && !TryGetWidthForContentMeasurement(out _)
            && TryGetContainedIntrinsicWidth(out minWidth, out maxWidth))
        {
            return;
        }

        // A grid with a fixed track template contributes its physical-width track
        // sum (+ gaps + own border/padding) as both min- and max-content, rather
        // than the intrinsic width of its inline content — so a shrink-to-fit grid
        // (or a nested grid item) sizes to its tracks, not its (often empty) text. Not
        // where its height gives it its width through its aspect ratio.
        if (!TryGetTransferredWidth(out _) && TryComputeGridIntrinsicContentWidth(out double gridMin, out double gridMax))
        {
            double pb = ActualBorderLeftWidth + ActualBorderRightWidth
                      + ActualPaddingLeft + ActualPaddingRight;
            minWidth = gridMin + pb;
            maxWidth = gridMax + pb;
            return;
        }

        // The walk counts border and padding where they lie, on each line and each word's path.
        CssBoxHelper.GetMinMaxSumWords(this, out double min, out maxWidth);
        minWidth = LeastWidth(min);

        // It leaves out the white space at the edges of each line (CSS Text 3 §4.1.3), so a table
        // cell whose text has white space around it, as <td> Cell </td>, is as wide as one whose
        // text has none, and adjacent cells abut as in a real <table>
        // (CSS2 tables/table-anonymous-objects-*).
        if (maxWidth < minWidth)
            maxWidth = minWidth;
    }

    /// <summary>
    /// The preferred width of CSS2.1 §10.3.5 and §10.3.7, which a float, an absolutely positioned box or
    /// a box with a content-based <c>width</c> shrinks to fit: the max-content width of its content box.
    /// </summary>
    /// <remarks>
    /// Each child used to be measured by itself, as if it began a line, and only floats and atomic
    /// inline-level boxes were added up: a float holding "aa bb " and a <c>&lt;b&gt;</c> with "cc" was as
    /// wide as "aa bb", and "cc" went to a second line, where browsers make it as wide as all of it.
    /// The walk that measures an inline-block measures these boxes too now.
    /// </remarks>
    private double ComputeShrinkToFitWidth()
    {
        LayoutWorkTrace.Count(LayoutWorkTrace.Counters.IntrinsicCalls);
        using var trace = LayoutWorkTrace.Measure(LayoutWorkTrace.Ops.Intrinsic);
        using var measuring = MeasureContent();

        // A grid with a fixed track template shrink-to-fits to its physical-width
        // track sum (+ gaps), not the max-content of its inline content — an empty
        // or small-item grid would otherwise collapse (fit-content / float /
        // inline-grid grids). Content-box width; the caller adds border/padding.
        if (TryComputeGridIntrinsicContentWidth(out _, out double gridMaxContent))
            return gridMaxContent;

        // CSS Containment 2 §3.2: a size-contained box measures as though it were empty, here as in GetMinMaxWidth, unless
        // its height gives it a width through a ratio. In a flex column, one with `width: max-content` was 0px wide until
        // the column flexed it. It is laid out as a block then, and was as wide as the text in it.
        if (AppliesSizeContainment
            && !(TryGetPreferredRatioForBlockTransfer(out _) && TryGetDefiniteSpecifiedBorderBoxHeight(out _)))
        {
            return ContainedContentWidths().Greatest;
        }

        CssBoxHelper.GetMinMaxSumWords(this, out _, out double maxWidth, suppressExplicitWidthFor: this);

        return Math.Max(0, maxWidth - ActualBorderLeftWidth - ActualBorderRightWidth - ActualPaddingLeft - ActualPaddingRight);
    }

    // The min- and max-content widths that were measured last for a `width` of one of them, for HoldContributions, which follows.
    private (double Min, double Max)? _contentWidths;

    /// <summary>
    /// Whether the <c>width</c> of this box is <c>min-content</c> or <c>max-content</c>, and which:
    /// <paramref name="isMax"/> for the second.
    /// </summary>
    internal bool HasMinOrMaxContentWidth(out bool isMax)
    {
        isMax = string.Equals(Width, "max-content", StringComparison.OrdinalIgnoreCase);
        return isMax || string.Equals(Width, "min-content", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// How wide the <c>width</c> of this box makes it, from border edge to border edge, to a box around it
    /// that is measured by its content, or its <c>height</c> through its <c>aspect-ratio</c> where the width is no length
    /// (<see cref="TryGetWidthByItsHeight"/>). <see langword="false"/> where that is measured, too, and goes from its widest
    /// piece to its widest line: under <c>auto</c>, <c>fit-content</c> and a percentage.
    /// </summary>
    /// <remarks>
    /// A box with <c>width: max-content</c> does not get any narrower (CSS Sizing 3 §5.2). It was taken for one with
    /// <c>auto</c>, which is as wide at most: in 100px, a float around one that holds "some words of text" was 100px wide,
    /// where browsers make both 144px wide.
    /// <para>
    /// CSS Sizing 3 §5.2.1: a percentage is one of the width being measured, so it is treated as
    /// <c>auto</c>. Without this a <c>width: 100%</c> child resolves against the containing block and
    /// reports the full available width, ballooning a float/inline-block/abspos shrink-to-fit to the
    /// container (e.g. a float wrapping a <c>width: 100%</c> block, or an auto-fill grid item sized
    /// 100%, pinned to the viewport not its content).
    /// </para>
    /// <para>
    /// The length is resolved as it is when the box is laid out, so that the box has the room it will
    /// take. The layout of an atomic inline-level box and of a table does not know the line height for
    /// <c>lh</c>, nor how wide a "0" is for <c>ch</c>.
    /// </para>
    /// <para>
    /// A table takes what its columns need at the least. A float around one with <c>width: 20px</c> and 80px
    /// of cells was 20px wide, and the table ran out of it.
    /// </para>
    /// </remarks>
    internal bool TryGetWidthForContentMeasurement(out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if ((!IsSizeConstraintLength(Width) || IsPercentageWidth(Width)) && TryGetWidthByItsHeight(out borderBoxWidth))
        {
            _contentWidths = (borderBoxWidth, borderBoxWidth);
            return true;
        }

        // An image is as wide by these as by `auto`.
        if (HasMinOrMaxContentWidth(out bool isMax) && !HasNaturalWidth)
        {
            GetContentMinMaxWidth(out double min, out double max);
            _contentWidths = (min, max);
            borderBoxWidth = isMax ? max : min;
            return true;
        }

        if (!IsSizeConstraintLength(Width) || IsPercentageWidth(Width))
            return false;

        double basis = ContainingBlock?.Size.Width ?? 0;
        double width = Float == CssConstants.None && (CssBoxHelper.IsAtomicInlineLevel(Display) || Display == CssConstants.Table)
            ? ParseUsedWidth(Width, basis)
            : ParseLengthWithLineHeight(Width, basis);

        borderBoxWidth = Math.Max(ResolveSpecifiedWidthToBorderBox(width), WidthForColumns());
        return true;
    }

    /// <summary>
    /// The min- and max-content widths of this box's content box where they do not depend on what is in it:
    /// under size containment, which measures a box as if it were empty (CSS Containment 2 §3.2), or
    /// <see cref="AppliesInlineSizeContainment"/>, and for a grid whose tracks all have a fixed width.
    /// </summary>
    internal bool TryGetContentIndependentWidths(out double minContent, out double maxContent)
    {
        if (AppliesSizeContainment)
        {
            (minContent, maxContent) = ContainedContentWidths();
            return true;
        }

        if (TryComputeGridIntrinsicContentWidth(out minContent, out maxContent))
            return true;

        if (!AppliesInlineSizeContainment)
            return false;

        if (!TryGetGridIntrinsicContentWidths(out minContent, out maxContent))
            (minContent, maxContent) = ContainedContentWidths();

        return true;
    }

    // ─────────────────────── CSS Sizing 4: aspect-ratio ───────────────────────

    /// <summary>
    /// How tall a border box this box has at the least, whose content comes to
    /// <paramref name="contentHeight"/>, where a preferred aspect ratio would make it shorter.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Sizing 4 §5.1: as tall as its content, which is what <c>min-height: auto</c> comes to there. A
    /// <c>min-height</c>, <c>0</c> as well, replaces that, a scroll container's content scrolls instead of
    /// pushing its box out, and content that <c>content-visibility</c> hides takes no room. Nor does it count, as
    /// browsers have it, beside a <c>max-height</c> that is that of the content, <c>min-content</c> say, which
    /// comes to what the ratio makes it, or with a <c>height</c> that is a percentage of nothing: 64px wide with a
    /// ratio of 2 and <c>height: 50%</c>, a box is 32px tall whatever it holds. A table is as tall as its rows
    /// whatever it says (CSS2.1 §17.5.3).
    /// </para>
    /// <para>
    /// An item of a column is no taller for it than its <c>max-width</c> makes it through the ratio (CSS Flexbox
    /// §4.5): with a ratio of 2, <c>max-width: 60px</c> and 40px of content, 30px. Nor is it for the size that
    /// <c>contain-intrinsic-size</c> gives it instead of its content, or with a <c>height</c> that is that of its
    /// content. An item with vertical text is laid out on its side, and its height is across the column.
    /// </para>
    /// </remarks>
    internal double LeastHeightBesideItsRatio(double contentHeight)
    {
        // The height that vertical text is laid out with is its width on the page.
        bool hasMinimum = HasTurnedLimits() ? IsMinWidthSpecified && !IsAutoSize(FrameMinHeight) : !HasAutomaticMinHeight(this);

        if (Display is not (CssConstants.Table or CssConstants.InlineTable)
            && (hasMinimum || IsScrolled(OverflowY) || HasAPercentageOfNothing
                || IsIntrinsicSizingHeightKeyword(FrameMaxHeight)
                || ContentVisibility.Equals("hidden", StringComparison.OrdinalIgnoreCase)))
        {
            return 0;
        }

        if (!IsFlexItem() || !ParentBox!.IsColumnFlexContainer() || IsLaidOutOnItsSide)
            return contentHeight;

        if (AppliesSizeContainment || IsMeasuredForAHeightOfItsContent || IsIntrinsicSizingHeightKeyword(Height))
            return 0;

        double widest = ResolveInlineSizeBounds().Clamp(double.PositiveInfinity);

        return !double.IsPositiveInfinity(widest)
            && TryGetHeightOfItsRatio(ResolveSpecifiedWidthToBorderBox(widest), out double most)
                ? Math.Min(contentHeight, most)
                : contentHeight;
    }

    /// <summary>
    /// Whether the <c>height</c> of this box, which has none by it, is a percentage: of a containing block without a height, or
    /// of a grid area whose rows are not sized yet. While a column measures the content of the box, it states another, and the
    /// percentage can refer to the height of the column.
    /// </summary>
    private bool HasAPercentageOfNothing =>
        IsPercentage(Height) || _gridItemLayout is { IsForItsHeightAlone: true } && IsPercentage(OwnHeight);

    /// <summary>
    /// CSS Sizing 4 §4: whether this box's <c>auto</c> block (height) axis may be
    /// derived from its used inline (width) size and its preferred aspect ratio.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Any box has a width before it has a height: one of its own, that of its container, or that of its content, as a
    /// float, an inline-block and an item of a row have it. Without one of its own, only a block and an item of a column
    /// got a height from it, and a row with <c>aspect-ratio: 16/9</c> in a 320px block was as tall as its content.
    /// </para>
    /// <para>
    /// The width is also what sizes an outer <c>&lt;svg&gt;</c>: SVG 2 §8.2 resolves its auto width to <c>100%</c>, and its
    /// viewBox ratio then gives the height (see <c>DomParser.ApplySvgReplacedSizing</c>).
    /// </para>
    /// <para>
    /// Not that of an out-of-flow box that has its height between its insets
    /// (<see cref="GetsItsHeightBetweenInsets"/>), of an image, which has settled both sizes, or of a table without a
    /// width, which gets both from its own layout here. Vertical text has its height first on the page, but is laid out on its
    /// side, and its ratio is turned with it (<see cref="TurnedWithTheBox"/>), unless <see cref="HasItsHeightBeforeItsWidth"/>.
    /// </para>
    /// </remarks>
    private bool CanTransferAspectRatioToBlockHeight
    {
        get
        {
            // CSS 2.1 §10.5: a percentage height whose containing block has no definite block size
            // *computes to* auto, so it qualifies for the transfer exactly as a written `auto` does.
            // An outer `<svg width="100%" height="100%">` — every conformance-checkers/html-svg page
            // — is that box, and without this arm it got no height at all once the percentage
            // stopped being (wrongly) resolved against the containing block's width.
            // `fit-content`, `min-content` and `max-content` are what `auto` is here, too (see HeightByContent). So is the
            // height that a row states to lay a column out in, if it is the one that this gives the column already
            // (FinishStretchedFlexColumnLayout).
            if (Height != CssConstants.Auto && !string.IsNullOrEmpty(Height)
                && !IsIntrinsicSizingHeightKeyword(Height) && !HeightPercentageResolvesToAuto()
                && !(_flexedHeightIsDefinite is false && IsFlexContainer()))
            {
                return false;
            }

            if (GetsItsHeightBetweenInsets || HasItsHeightBeforeItsWidth)
                return false;
            // A cell is as tall as its row, and browsers give it no ratio.
            if (IsImage || Display == CssConstants.TableCell)
                return false;

            if (!string.IsNullOrEmpty(Width) && Width != CssConstants.Auto)
                return true;

            return Display is not (CssConstants.Table or CssConstants.InlineTable);
        }
    }

    /// <summary>
    /// Whether this box has vertical text without being laid out on its side for that: a positioned box in one that has it, too,
    /// is not, nor what is in it. Its height goes before its width, unless it has a width of its own.
    /// </summary>
    private bool HasItsHeightBeforeItsWidth =>
        IsVerticalWritingMode(WritingMode) && !HasVerticalLines()
        && (string.IsNullOrEmpty(Width) || Width == CssConstants.Auto || IsIntrinsicSizingWidthKeyword(Width));

    /// <summary>
    /// Whether this is an item of a flex column that is measured without the height that its aspect ratio gives it, and
    /// laid out in that after (<see cref="NoteHeightOfItsRatio"/>).
    /// </summary>
    private bool IsMeasuredWithoutItsRatio =>
        !IsFlowedWithItsContainer && !IsPercentage(Height)
        && ParentBox is { } container && container.WillFitColumnItemToItsRatio(this);

    /// <summary>
    /// The height of the content box that an aspect ratio gives this box from its width, where it has no other. Its
    /// <c>min-height</c> and <c>max-height</c> are still to hold it, and its content can make it taller
    /// (<see cref="HeightAroundItsContent"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The box is laid out in it as in a <c>height</c>: percentages in it refer to it, and a flex container or a grid
    /// aligns, stretches and flexes its items in it. The items of a 64px square with <c>align-items: center</c> were as far
    /// down in it as in a container that is as tall as they are, at its top.
    /// </para>
    /// <para>
    /// Not that of an item of a flex column. As browsers have it, what is in it is measured without it, and laid out again
    /// in it (<see cref="IsMeasuredWithoutItsRatio"/>): with 90px in the first of the rows <c>1fr 2fr</c>, such a grid is
    /// 270px tall, and 90px anywhere else.
    /// </para>
    /// </remarks>
    /// <param name="isMeasured">Whether that of an item of a flex column counts, too.</param>
    private bool TryGetContentHeightOfItsRatio(out double contentHeight, bool isMeasured = false)
    {
        contentHeight = 0;

        if (!isMeasured && IsMeasuredWithoutItsRatio || !TryGetAspectRatioBlockHeight(out double borderBoxHeight))
            return false;

        contentHeight = Math.Max(0, borderBoxHeight - ToBorderBoxHeight(0));
        return true;
    }

    /// <summary>
    /// How tall the content box of this flex container or grid is, whose lines, items or rows come to
    /// <paramref name="contentHeight"/>: <paramref name="definiteHeight"/>, if it has that, and otherwise as tall as they
    /// are, or as its aspect ratio makes it where that is taller. Its <c>min-height</c> and <c>max-height</c> hold it.
    /// </summary>
    private double HeightAroundItsContent(double contentHeight, double? definiteHeight = null) =>
        HoldToContentHeightLimits(definiteHeight ?? (TryGetContentHeightOfItsRatio(out double fromRatio)
            ? Math.Max(fromRatio, LeastHeightBesideItsRatio(ToBorderBoxHeight(contentHeight)) - ToBorderBoxHeight(0))
            : contentHeight), contentHeight);

    /// <summary>
    /// Whether the rows of this grid, <paramref name="rowsHeight"/> tall together, make it taller than
    /// <paramref name="height"/>, which its aspect ratio gives it. It is then set to the height they do.
    /// </summary>
    private bool GrowsWithItsRows(double rowsHeight, ref double height)
    {
        if (!TryGetContentHeightOfItsRatio(out _) || HeightAroundItsContent(rowsHeight) <= height + 0.01)
            return false;

        height = HeightAroundItsContent(rowsHeight);
        return true;
    }

    /// <summary>
    /// The height that percentages in this flex container or grid refer to: that of its aspect ratio, even where its
    /// content makes it taller, or else <paramref name="definiteHeight"/>, the one that it has otherwise, or null. Nor is
    /// there one where a column has flexed it to a height that is not definite (<see cref="_flexedHeightIsDefinite"/>).
    /// </summary>
    private double? HeightForPercentages(double? definiteHeight) =>
        TryGetContentHeightOfItsRatio(out double fromRatio) ? HoldToContentHeightLimits(fromRatio, fromRatio)
        : _flexedHeightIsDefinite is false ? null
        : definiteHeight;

    /// <summary>
    /// The height at which an aspect ratio has this column flex container, which wraps, break its lines, or null.
    /// </summary>
    /// <remarks>
    /// As an item of another column, too: browsers measure what is in it without that height, but in these lines.
    /// </remarks>
    private double? HeightItsRatioBreaksLinesAt() =>
        TryGetContentHeightOfItsRatio(out double fromRatio, isMeasured: true)
            ? HoldToContentHeightLimits(fromRatio, fromRatio) : null;

    /// <summary>
    /// The preferred aspect ratio the block-axis transfer uses: the box's own <c>aspect-ratio</c>,
    /// an outer <c>&lt;svg&gt;</c>'s <c>viewBox</c> ratio (SVG 2 §8.2), or — for a size-contained
    /// replaced element — the ratio its presentational <c>width</c>/<c>height</c> attributes declare.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The three are not interchangeable under CSS Containment 2 §3.2, which is the only reason this
    /// is a method rather than one expression. Size containment removes an element's <b>natural</b>
    /// ratio and leaves its <b>declared</b> one alone. A <c>viewBox</c> states a natural ratio, so it
    /// goes; the UA stylesheet's <c>aspect-ratio: attr(width) / attr(height)</c> (HTML §14.4) is a
    /// declaration, so it stays — WPT <c>css-contain/contain-size-replaced-002</c> and
    /// <c>css-flexbox/canvas-contain-size</c> are the two halves of that, and they pull in opposite
    /// directions.
    /// </para>
    /// <para>
    /// The awkward case is the middle one: Broiler's style pass records an outer <c>&lt;svg&gt;</c>'s
    /// <c>viewBox</c> ratio *into* <see cref="CssBoxProperties.AspectRatio"/> when the height is
    /// <c>auto</c>, so by the time it is read here a natural ratio is indistinguishable from a
    /// declared one. Comparing it back against the <c>viewBox</c> is what separates them, and it
    /// misreads only an author who declares the ratio their own <c>viewBox</c> already implies —
    /// where the two answers coincide anyway.
    /// </para>
    /// </remarks>
    private bool TryGetPreferredRatioForBlockTransfer(out double ratio)
    {
        bool contained = AppliesSizeContainment;
        bool hasViewBoxRatio = TryGetSvgViewBoxRatio(out double viewBoxRatio);

        if (TryParseAspectRatio(AspectRatio, out ratio) && ratio > 0)
        {
            bool isRecordedViewBoxRatio =
                hasViewBoxRatio && viewBoxRatio > 0 && Math.Abs(viewBoxRatio - ratio) < 1e-6;

            if (!contained || !isRecordedViewBoxRatio)
                return true;
        }

        if (!contained && hasViewBoxRatio && viewBoxRatio > 0)
        {
            ratio = viewBoxRatio;
            return true;
        }

        return TryGetContainedPresentationalRatio(out ratio) && ratio > 0;
    }

    /// <summary>
    /// CSS Sizing 4 §4: resolve the used border-box block (height) size of a box
    /// whose height is <c>auto</c> from its already-resolved used inline (width)
    /// size and its preferred <c>aspect-ratio</c>. The caller applies this only where
    /// <see cref="CanTransferAspectRatioToBlockHeight"/> has it.
    /// <para>The reference browser drops the experimental <c>display: grid-lanes</c>
    /// keyword to the element's default display (block; issue #1218) but still
    /// honours <c>aspect-ratio</c>, so a dropped grid-lanes container with an auto
    /// height is sized to a square — the <c>css-grid/grid-lanes/track-sizing/
    /// auto-repeat</c> cluster expects exactly this. Broiler previously ignored
    /// <c>aspect-ratio</c> on ordinary boxes and rendered a viewport-wide,
    /// min-height-tall bar, matching those references by only ~8%.</para>
    /// <para>Returns the transferred border-box height; the caller then applies the
    /// CSS2.1 §10.7 min-/max-height clamp (so a <c>min-height</c> floors the
    /// square). Returns <c>false</c> when there is no preferred aspect ratio,
    /// leaving every aspect-ratio-less box (the overwhelming majority) untouched.</para>
    /// </summary>
    private bool TryResolveAspectRatioBlockHeight(out double borderBoxHeight) =>
        TryGetHeightOfItsRatio(Size.Width, out borderBoxHeight);

    /// <summary>
    /// The ratio of the width to the height that this box is laid out with, where <paramref name="ratio"/> is the one that the
    /// author gives. A box with vertical text is laid out on its side.
    /// </summary>
    /// <param name="onThePage">Whether that of <see cref="WidthOnThePage"/> to <see cref="HeightOnThePage"/> is wanted. These
    /// are turned only where the container is laid out on its side, too.</param>
    private double TurnedWithTheBox(double ratio, bool onThePage = false) =>
        HasVerticalLines() && !(onThePage && IsLaidOutOnItsSide) ? 1 / ratio : ratio;

    /// <summary>The border-box height that the preferred aspect ratio of this box gives it at a border-box width.</summary>
    private bool TryGetHeightOfItsRatio(double borderBoxWidth, out double borderBoxHeight)
    {
        borderBoxHeight = 0;

        // The ratio that such an element has by itself is one of its content, whatever box-sizing says.
        if (TellsItsSizeByAttributes && !AppliesSizeContainment)
            return borderBoxWidth > 0 && TryGetHeightOfReplacedRatio(borderBoxWidth, out borderBoxHeight);

        if (!TryGetPreferredRatioForBlockTransfer(out double ratio))
            return false;

        if (!(borderBoxWidth > 0))
            return false;

        ratio = TurnedWithTheBox(ratio);

        // aspect-ratio relates the two sizes of the box named by box-sizing
        // (CSS Sizing 4 §4): the border box under `box-sizing: border-box`,
        // unless it is one with `auto`, otherwise the content box. Transfer
        // width→height in that box (ratio is width/height), then map back to a
        // border-box height for ActualBottom.
        borderBoxHeight = HasRatioOfItsBorderBox
            ? ResolveSpecifiedHeightToBorderBox(borderBoxWidth / ratio)
            : ToBorderBoxHeight(Math.Max(0, borderBoxWidth - ToBorderBoxWidth(0)) / ratio);
        return borderBoxHeight > 0
            && !double.IsNaN(borderBoxHeight) && !double.IsInfinity(borderBoxHeight);
    }

    /// <summary>
    /// CSS Sizing 4 §4 in the other direction: the used border-box <em>width</em> this box's
    /// <c>auto</c> inline axis takes from a definite block size and its preferred aspect ratio.
    /// </summary>
    /// <remarks>
    /// <para><see cref="TryResolveAspectRatioBlockHeight"/> is the width→height transfer, which
    /// is the one an ordinary in-flow box needs: its auto inline size fills the containing
    /// block, so the width is known first. This is the inverse, and it applies wherever the
    /// inline axis is <em>not</em> filled and so has no size of its own — a grid item whose
    /// <c>justify-self</c> is positional rather than stretching being the case it was written
    /// for. Until now only a replaced box could transfer this way
    /// (<see cref="ResolveReplacedContentSize"/>).</para>
    /// <para><paramref name="borderBoxHeight"/> is the block size the caller has already
    /// settled — for a grid item, the one its area gave it — because this transfer is only
    /// unambiguous when the block axis does not itself depend on the width being derived.</para>
    /// </remarks>
    /// <param name="onThePage">Whether the two are the sizes the box has on the page, and not those it is laid out with
    /// (<see cref="CssBoxProperties.FrameMinWidth"/>).</param>
    internal bool TryResolveAspectRatioInlineWidth(double borderBoxHeight, out double borderBoxWidth, bool onThePage = false)
    {
        borderBoxWidth = 0;

        if (!TryParseAspectRatio(AspectRatio, out double ratio) || !(ratio > 0))
            return false;

        if (!(borderBoxHeight > 0))
            return false;

        ratio = TurnedWithTheBox(ratio, onThePage);

        // The ratio relates the two sizes of the box named by box-sizing, so the transfer
        // happens in that box and the result is mapped back to a border box — the mirror of
        // TryResolveAspectRatioBlockHeight, and the reason a bordered `box-sizing: content-box`
        // item cannot simply multiply.
        //
        // CSS2.1 §10.4: the derived size is still subject to min-/max-width, which are lengths of
        // the box `box-sizing` names. Taken for lengths of the border box, they double-count
        // padding against the bound: a `content-box` item with `padding: 0 20px; max-width: 60px`
        // and a 100px transferred content width is 100px wide (60 + 40), not the 60 a border-box
        // clamp leaves.
        var bounds = onThePage ? WidthBoundsOnThePage() : ResolveInlineSizeBounds();
        borderBoxWidth = HoldToBounds(TransferredWidth(borderBoxHeight, ratio), bounds);

        return borderBoxWidth > 0
            && !double.IsNaN(borderBoxWidth) && !double.IsInfinity(borderBoxWidth);
    }

    /// <summary>
    /// CSS Sizing 4 §4: the used border-box width an <c>auto</c> inline axis takes from this
    /// box's own definite block size through its preferred aspect ratio — the case
    /// <see cref="TryResolveAspectRatioInlineWidth"/> serves for a grid item, resolved here
    /// from the box's own <c>height</c> rather than from one a caller has settled.
    /// </summary>
    /// <remarks>
    /// <para>This is the transfer that stops a block-level box stretching. A block's
    /// <c>auto</c> width normally fills its containing block, and
    /// <see cref="TryResolveAspectRatioBlockHeight"/> then derives the height from it; when the
    /// block size is definite the dependency runs the other way and the ratio sizes the inline
    /// axis instead, so <c>&lt;div style="height: 100px; aspect-ratio: 1/1"&gt;</c> is a 100px
    /// square rather than a viewport-wide 100px band. Every engine does this, and the WPT
    /// <c>css-sizing/aspect-ratio</c> tests state it directly.</para>
    /// <para>The block size is the box's own specified <c>height</c>, clamped by
    /// <c>min-height</c>/<c>max-height</c> — the transfer reads the <em>used</em> block size, so
    /// <c>height: 100px; min-height: 200px; aspect-ratio: 1/1</c> is a 200px square. A
    /// percentage height counts only when it resolves against a definite containing block
    /// (CSS2.1 §10.5); otherwise it computes to <c>auto</c> and there is nothing to transfer.</para>
    /// <para>Replaced boxes stay out: an <c>&lt;img&gt;</c> sizes from its natural size and ratio
    /// through <see cref="ResolveReplacedContentSize"/>, which already resolves both axes
    /// together.</para>
    /// <para>The box is no narrower than its content (<see cref="LeastWidthBesideItsRatio"/>), and as wide as it
    /// is to a box around it that is measured by its content (<see cref="TryGetWidthForContentMeasurement"/>):
    /// with <c>height: 5px; aspect-ratio: 2</c> around a 30px block, it was 10px wide, where browsers make
    /// it 30px wide. So it is with <c>max-content</c> and the like for its width, which went by the content alone.</para>
    /// </remarks>
    /// <param name="containingWidth">The width that a limit by the content, as <c>fit-content</c>, has room in.</param>
    internal bool TryResolveAspectRatioAutoInlineWidth(double containingWidth, out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (IsAutoSize(Width) ? FillsItsInsetsAcross : !IsIntrinsicSizingWidthKeyword(Width))
            return false;

        if (!TryGetTransferredWidth(out borderBoxWidth))
            return IsAutoSize(Width) && TryResolveWidthFromOwnHeight(out borderBoxWidth);

        EnsureDescendantWordsMeasured(LayoutEnvironment);
        borderBoxWidth = AtLeastAsWideAsItsContent(HoldToBounds(borderBoxWidth, ResolveInlineSizeBounds()));

        if (HasLimitsByContent)
            borderBoxWidth = HoldToWidthLimits(borderBoxWidth, containingWidth);

        return true;
    }

    /// <summary>
    /// The border-box width that the <c>height</c> of this box gives it through its ratio, within its <c>min-width</c> and
    /// <c>max-width</c>, also of a table and of vertical text, which <see cref="TryGetTransferredWidth"/> leaves out.
    /// </summary>
    private bool TryResolveWidthFromOwnHeight(out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (!TryParseAspectRatio(AspectRatio, out double ratio) || !(ratio > 0))
            return false;

        if (IsImage || TryGetNaturalReplacedSize(out _))
            return false;

        // An out-of-flow box that is told to fill the space between its `left` and `right` has its width from that.
        if (FillsItsInsetsAcross)
            return false;

        if (!TryGetDefiniteSpecifiedBorderBoxHeight(out double borderBoxHeight))
        {
            // It can have its height between its `top` and `bottom`, too.
            if (!TryGetInsetDerivedContentHeight(out double contentHeight))
                return false;

            borderBoxHeight = ToBorderBoxHeight(contentHeight);
        }

        return TryResolveAspectRatioInlineWidth(borderBoxHeight, out borderBoxWidth);
    }

    /// <summary>
    /// The used border-box height this box's own <c>height</c> declares, or <c>false</c> when
    /// the block axis is indefinite. Mirrors the height resolution in
    /// <c>ResolveUsedBlockHeight</c>, which runs too late to size the inline axis from.
    /// </summary>
    /// <param name="countsNone">Whether a height that comes to 0 is one, too.</param>
    private bool TryGetDefiniteSpecifiedBorderBoxHeight(out double borderBoxHeight, bool countsNone = false)
    {
        borderBoxHeight = 0;

        if (Height == CssConstants.Auto || string.IsNullOrEmpty(Height))
            return false;

        if (IsIntrinsicSizingHeightKeyword(Height)
            || string.Equals(Height, "inherit", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // CSS2.1 §10.5: a percentage against an auto-height containing block computes to auto.
        if (HeightPercentageResolvesToAuto())
            return false;

        double specifiedHeight = Height.Contains('%')
            ? ParseUsedLength(Height, PercentageHeightContainingBlockHeight())
            : ParseLengthWithLineHeight(Height, 0);

        if (double.IsNaN(specifiedHeight) || double.IsInfinity(specifiedHeight)
            || !(specifiedHeight > 0 || countsNone && specifiedHeight == 0 && IsSizeConstraintLength(Height)))
        {
            return false;
        }

        borderBoxHeight = ResolveSpecifiedHeightToBorderBox(ClampSpecifiedHeightToMinMax(specifiedHeight));

        return borderBoxHeight > 0 || countsNone;
    }

    /// <summary>Parses an <c>aspect-ratio</c> value (<c>&lt;number&gt; [ /
    /// &lt;number&gt; ]?</c>, ignoring a leading/trailing <c>auto</c> keyword)
    /// into a width/height ratio. Returns <c>false</c> for <c>auto</c>/<c>none</c>
    /// or a non-positive ratio.</summary>
    internal static bool TryParseAspectRatio(string value, out double ratio)
    {
        ratio = 0;

        // Most boxes have none, and are asked for it often.
        if (string.IsNullOrWhiteSpace(value) || value == CssConstants.Auto)
            return false;

        double w = double.NaN, h = 1;

        // The `/` is a token of the grammar, not a character of the numbers around it, so
        // whitespace may sit on either side of it — `1 / 2` and `1/2` are the same value, and
        // `1 / 2` is how most of the WPT css-sizing tests spell it. Splitting on whitespace can
        // therefore hand this loop the slash attached to the numerator, attached to the
        // denominator, in the middle of both, or entirely on its own; only the last of those has
        // no number in it at all, and rejecting that token used to reject the whole declaration.
        bool sawSlash = false;

        foreach (var token in value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Equals("auto", StringComparison.OrdinalIgnoreCase)
                || token.Equals("none", StringComparison.OrdinalIgnoreCase))
                continue;

            int slash = token.IndexOf('/');
            if (slash >= 0)
            {
                string numerator = token[..slash].Trim();
                string denominator = token[(slash + 1)..].Trim();

                if (numerator.Length > 0
                    && !double.TryParse(numerator, NumberStyles.Float, CultureInfo.InvariantCulture, out w))
                {
                    return false;
                }

                sawSlash = true;

                if (denominator.Length > 0
                    && !double.TryParse(denominator, NumberStyles.Float, CultureInfo.InvariantCulture, out h))
                {
                    return false;
                }
            }
            else if (double.IsNaN(w) && !sawSlash)
            {
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out w))
                    return false;
            }
            else
            {
                // A bare number after the numerator is the denominator (`1 / 1` split on space).
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out h))
                    return false;
            }
        }
        if (double.IsNaN(w) || !(w > 0) || !(h > 0))
            return false;

        ratio = w / h;
        return true;
    }

    /// <summary>
    /// CSS Sizing 3 §5.1: <c>true</c> when <paramref name="width"/> is one of
    /// the intrinsic sizing keywords (<c>min-content</c>, <c>max-content</c>,
    /// <c>fit-content</c>).
    /// </summary>
    private static bool IsIntrinsicWidthKeyword(string width) =>
        string.Equals(width, "min-content", StringComparison.OrdinalIgnoreCase)
        || string.Equals(width, "max-content", StringComparison.OrdinalIgnoreCase)
        || string.Equals(width, "fit-content", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// CSS Sizing 3 §5.1: <c>true</c> when <paramref name="width"/> is a percentage
    /// (e.g. <c>100%</c>) or a function of one (<c>calc(100% - 20px)</c>). Such a width
    /// resolves against the size being computed during a container's intrinsic
    /// (shrink-to-fit / max-content) pass, so it must be treated as <c>auto</c> there
    /// rather than resolved against the container's tentative width.
    /// </summary>
    /// <remarks>
    /// Only a plain percentage was: a float around a block with <c>width: calc(100% - 40px)</c> and a
    /// 60px word came out 960px wide in a 1000px page, where browsers make it 60px wide.
    /// </remarks>
    internal static bool IsPercentageWidth(string? width) => width is not null && width.Contains('%');

    /// <summary>
    /// Whether this box scrolls down to what is too tall for it: whether its <c>overflow-y</c> comes to <c>auto</c> or
    /// <c>scroll</c>.
    /// </summary>
    private bool ScrollsDown => OverflowY is CssConstants.Auto or CssConstants.Scroll;

    /// <summary>
    /// Computes the shrink-to-fit content width of this box: the maximum
    /// right edge of all child boxes (relative to this box) plus padding
    /// and border.  Used for abspos self-alignment where the box size is
    /// content-driven rather than stretched.
    /// </summary>
    private double GetShrinkToFitWidth()
    {
        // If there's an explicit CSS width, use it (plus border/padding).
        if (Width != CssConstants.Auto && !string.IsNullOrEmpty(Width))
            return Size.Width;

        double maxRight = 0;

        foreach (var child in Boxes)
        {
            if (child.Display == CssConstants.None) 
                continue;
            
            double childRight = (child.Location.X - Location.X)
                                + child.Size.Width
                                + child.ActualMarginRight;
            maxRight = Math.Max(maxRight, childRight);
        }

        if (maxRight <= 0) 
            return Size.Width;

        return maxRight + ActualPaddingRight + ActualBorderRightWidth;
    }

    /// <summary>
    /// Computes the shrink-to-fit content height of this box: the maximum
    /// bottom edge of all child boxes (relative to this box) plus padding
    /// and border.  Used for abspos self-alignment where the box size is
    /// content-driven rather than stretched.
    /// </summary>
    private double GetShrinkToFitHeight()
    {
        // If there's an explicit CSS height, use it (plus border/padding).
        if (Height != CssConstants.Auto && !string.IsNullOrEmpty(Height))
        {
            double h = ActualBottom - Location.Y;
            return h > 0 ? h : Size.Height;
        }

        double maxBottom = 0;
        
        foreach (var child in Boxes)
        {
            if (child.Display == CssConstants.None) 
                continue;
            
            double childBottom = (child.Location.Y - Location.Y)
                                 + (child.ActualBottom - child.Location.Y)
                                 + child.ActualMarginBottom;
            
            maxBottom = Math.Max(maxBottom, childBottom);
        }

        if (maxBottom <= 0)
        {
            double h = ActualBottom - Location.Y;
            return h > 0 ? h : Size.Height;
        }

        return maxBottom + ActualPaddingBottom + ActualBorderBottomWidth;
    }

    /// <summary>
    /// CSS2.1 §10.6.7: extends this box, the root of a formatting context laid out through line
    /// layout, to the bottom margin edge of the lowest float inside it, where its lines end above
    /// that.
    /// </summary>
    /// <remarks>
    /// A block-level root laid out that way gets this from <see cref="MarginBottomCollapse"/>.
    /// An atomic inline-level box, or a flex or grid item laid out as one, is laid out through
    /// <c>CssLayoutEngine.FlowInlineBlock</c> instead, which took its height from its lines alone.
    /// </remarks>
    internal void ContainDescendantFloats()
    {
        if (ResolveLineClamp() is not null)
            return;

        double contentBottom = ActualBottom - ActualPaddingBottom - ActualBorderBottomWidth;
        double floatBottom = contentBottom;

        FindMaxDescendantFloatBottom(this, ref floatBottom);

        if (floatBottom > contentBottom)
            ActualBottom = floatBottom + ActualPaddingBottom + ActualBorderBottomWidth;
    }

    /// <summary>
    /// Recursively finds the maximum bottom edge of any float in the
    /// subtree, stopping at nested BFC boundaries.  Used by the BFC
    /// root height calculation so that grandchild (and deeper) floats
    /// are properly contained.
    /// </summary>
    private static void FindMaxDescendantFloatBottom(CssBox box, ref double maxBottom)
    {
        foreach (var child in box.Boxes)
        {
            // A positioned box does not float (§9.7).
            if (child.Float != CssConstants.None && child.Display != CssConstants.None && !CssBoxHelper.IsOutOfFlowPositioned(child))
            {
                maxBottom = Math.Max(maxBottom, child.OuterBottom);
            }

            // Don't recurse into nested BFC roots — their floats are
            // contained by them, not by the outer BFC.
            if (!CssBoxHelper.EstablishesBfc(child))
                FindMaxDescendantFloatBottom(child, ref maxBottom);
        }
    }

    /// <summary>
    /// SVG 2 §8.2: the natural ratio (width ÷ height) an outer <c>&lt;svg&gt;</c>'s <c>viewBox</c>
    /// establishes, for the paths that need it when the style pass did not record it as an
    /// <c>aspect-ratio</c>. The attribute is four unitless numbers; anything else — a wrong count or
    /// a non-positive extent — is no ratio at all, the same reading the style pass takes.
    /// </summary>
    private bool TryGetSvgViewBoxRatio(out double ratio)
    {
        ratio = 0;
        if (HtmlTag == null || !HtmlTag.Name.Equals("svg", StringComparison.OrdinalIgnoreCase))
            return false;

        var viewBox = HtmlTag.TryGetAttribute("viewBox");
        if (string.IsNullOrWhiteSpace(viewBox))
            return false;

        var parts = viewBox.Split([' ', ',', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4
            || !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double width)
            || !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double height)
            || !(width > 0) || !(height > 0))
        {
            return false;
        }

        ratio = width / height;
        return true;
    }
}
