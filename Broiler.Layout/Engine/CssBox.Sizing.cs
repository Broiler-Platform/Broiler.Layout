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

        return AnonymousBlockAroundImage is null ? OwnZoom : 1.0;
    }

    /// <summary>
    /// The anonymous block that the box fix-up wrapped this block-level image in
    /// (<see cref="CssLayoutEngine.WrappedImageOf"/>), or null.
    /// </summary>
    private CssBox? AnonymousBlockAroundImage =>
        this is CssBoxImage && ParentBox is { } block && CssLayoutEngine.WrappedImageOf(block) == this ? block : null;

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
        // Nearly every limit is one of these, or a length.
        if (size is null or "" or "none" or "0" || char.IsAsciiDigit(size[0]))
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
    /// browsers do, as its <c>width</c> and <c>height</c>, and held to an empty box, it was 0px wide. An image has one once it
    /// is loaded, and its limits are read before that, for the block that the box fix-up puts around it.
    /// </remarks>
    protected override bool HasContentWidth() =>
        !IsReplaced || IsImage || IsFormControl || AppliesSizeContainment || TryGetNaturalReplacedSize(out _);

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

        // The width of a box is asked before what is in it is laid out. That of one that lines go through is asked by the
        // images in it (ContentWidthToFill), one after another, and those that are on a line already keep their size.
        if (IsPassedThroughByLines)
        {
            using (MeasureContent())
                EnsureDescendantWordsMeasured(LayoutEnvironment, onlyNew: true);
        }
        else
        {
            EnsureDescendantWordsMeasured(LayoutEnvironment);
        }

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

        if (TryResolveWidthFromOwnHeight(out minContent))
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
    /// An image fills the anonymous block around it (<see cref="FillingImage"/>) from border edge to border edge, whatever its
    /// <c>box-sizing</c>.
    /// </remarks>
    internal double ResolveSpecifiedWidthToContentBox(double cssWidth)
    {
        if (UsesBorderBoxSizing || FillsItsWrapper)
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

        if (!IsImageOrCanvas && FillingImage is null || IsInVerticalText)
        {
            basis = PercentageSizeBasisWidth();
            return basis > 0;
        }

        // A percentage refers to what is around an anonymous block, and not to the block (CSS 2.1 §9.2.1.1): that around an
        // image can be as wide as the image. A positioned box goes by another.
        bool isPositioned = Position is CssConstants.Absolute or CssConstants.Fixed;
        var box = isPositioned ? this : AnonymousBlockAroundImage ?? this;
        basis = Math.Max(0, box.PercentageSizeBasisWidth());

        // An image or a canvas knows whether it is being measured, or the anonymous block around it. When neither is, a
        // containing block can be 0px wide, as one is where an image has given way to nothing, and `max-width: 50%` is 0 in it.
        // Or it has no width yet.
        return _contentMeasurementDepth == 0 && !IsInsideContentMeasurement() && (basis > 0 || !box.IsInRoomWithoutWidth);
    }

    /// <summary>
    /// The positioned inline element that is the containing block of this box, or null where another box is.
    /// </summary>
    /// <remarks>
    /// Being positioned makes it a block (CSS2.1 §9.7), and it is laid out as one, but its <c>display</c> still reads
    /// <c>inline</c>, and <see cref="ContainingBlock"/> passes over it. An image with <c>min-width: 82%</c> in a link at the
    /// right of a 400px card was 82% of the card, while the link was as wide as the image is without: it stuck out of the
    /// card by 228px.
    /// </remarks>
    private CssBox? PositionedInlineAround()
    {
        if (CssBoxHelper.IsOutOfFlowPositioned(this))
            return null;

        for (var box = ParentBox; box is { Display: CssConstants.Inline }; box = box.ParentBox)
        {
            if (CssBoxHelper.IsOutOfFlowPositioned(box))
                return box;
        }

        return null;
    }

    /// <summary>
    /// The same for <see cref="CssBoxProperties.FrameMinHeight"/> and <see cref="CssBoxProperties.FrameMaxHeight"/>.
    /// </summary>
    private bool TryGetHeightLimitBasis(out double basis)
    {
        basis = 0;

        if (IsGridItemWithVerticalText())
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
        // The limits of an image are those of the block it fills, which is held to them unless it is as wide as its content.
        if (FillsItsWrapper)
        {
            return IsIntrinsicSizingWidthKeyword(ParentBox!.Width)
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
        bool inlineBasisIsDefinite = percentBasis is null
            ? TryGetWidthLimitBasis(out cbWidth) && !HasCyclicReplacedWidth
            : !double.IsNaN(cbWidth);
        string minWidth = FrameMinWidth, maxWidth = FrameMaxWidth;
        bool maxIsPercentage = IsPercentageWidth(maxWidth);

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
        if (IsSizeConstraintLength(maxWidth) && (inlineBasisIsDefinite || !maxIsPercentage))
        {
            double v = ParseUsedWidth(maxWidth, cbWidth);

            // A function of a percentage that comes to less than nothing is nothing, not none.
            if (maxIsPercentage)
                v = Math.Max(0, v);

            if (v >= 0 && !double.IsNaN(v))
                max = v;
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
    /// <c>height</c>, or its natural width, within what the ratio makes of the limits of the height.
    /// </summary>
    private double ReplacedWidthByContent(double naturalWidth, double ratio, (double Width, double Height) edgesInRatio)
    {
        if (!(ratio > 0))
            return naturalWidth;

        var heights = ToContentBoxBounds(ResolveBlockSizeBounds(), ToBorderBoxHeight(0));

        return TryResolveSpecifiedReplacedContentHeight(out double height)
            ? WidthOf(heights.Clamp(height))
            : new ReplacedBoxSizing.Bounds(heights.Min > 0 ? WidthOf(heights.Min) : 0, WidthOf(heights.Max)).Clamp(naturalWidth);

        double WidthOf(double height) => Math.Max(0, (height + edgesInRatio.Height) * ratio - edgesInRatio.Width);
    }

    /// <summary>
    /// The width a percentage <c>width</c>, <c>min-width</c> or <c>max-width</c> of this box refers to
    /// (CSS2.1 §10.1, §10.2): its containing block's content box, or the padding box a positioned box is
    /// placed in, or the area of a grid item (CSS Grid §6.2) once it has one. Not above 0 before the
    /// containing block has a width.
    /// </summary>
    /// <remarks>
    /// The limits of an image, and its width, took the border box: in a 400px block with 20px of
    /// padding, a wide image with <c>max-width: 100%</c> came out 440px wide and ran out of the block,
    /// where browsers make it 400px wide.
    /// </remarks>
    internal double PercentageSizeBasisWidth()
    {
        if (Position is CssConstants.Absolute or CssConstants.Fixed)
        {
            double width = PositionedContainingBlockWidth();

            return width <= 0 && FindPositionedContainingBlock() is { IsPassedThroughByLines: true } around
                ? around.ContentWidthToFill() + around.ActualPaddingLeft + around.ActualPaddingRight
                : width;
        }

        if (!FillsItsWrapper && (AnonymousBlockAroundImage ?? this).PositionedInlineAround() is { } inline
            && (inline.AvailableWidth > 0 || !inline.IsPositionedByUnknownWidth))
        {
            return inline.AvailableWidth;
        }

        if (ParentBox is { Display: "grid" or "inline-grid" } && GridAreaWidth is { } area)
            return area;

        return IsItemInAnonymousBlock
            ? ParentBox!.PercentageSizeBasisWidth()
            : ContainingBlock?.ContentWidthToFill() ?? 0;
    }

    /// <summary>
    /// Whether this is an image with a percentage in its width that is a flex or grid item, in the anonymous block that the
    /// box fix-up wrapped it in.
    /// </summary>
    /// <remarks>
    /// The block is laid out as the item, and is as wide as the image unless it is stretched. The image's percentages are
    /// of the container all the same: with <c>align-items: center</c> in a column 300px wide, an image of 60px with
    /// <c>width: 50%</c> is 150px wide, and not 30px. Where the block has the image's width, the image is 100% of the block.
    /// </remarks>
    private bool IsItemInAnonymousBlock =>
        this is CssBoxImage { HasPercentageWidth: true, HasHandedOverWidth: false }
        && Position is not (CssConstants.Absolute or CssConstants.Fixed)
        && AnonymousBlockAroundImage is { ParentBox.Display: "flex" or "inline-flex" or "grid" or "inline-grid" };

    /// <summary>
    /// Whether this is a table, or rows of one. They get their width last, from their cells, and have none while what is in
    /// those is laid out.
    /// </summary>
    private bool IsTableOrRows => Display is CssConstants.Table or CssConstants.InlineTable or CssConstants.TableRow
        or CssConstants.TableRowGroup or CssConstants.TableHeaderGroup or CssConstants.TableFooterGroup;

    /// <summary>
    /// Whether this is a cell that no table lays out, and that has no width for that reason. The box fix-up takes a table
    /// apart that comes after text in an inline box, as in <c>&lt;b&gt;text &lt;table&gt;</c>.
    /// </summary>
    private bool IsCellWithoutTable =>
        Display == CssConstants.TableCell && ParentBox is not { Display: CssConstants.TableRow };

    /// <summary>
    /// Whether the containing block of this box has no width that layout has found for it, or got the 0 it has from one that
    /// has none: one that a positioned box goes by (<see cref="IsPositionedByUnknownWidth"/>), or a box that lines go through.
    /// A box around an image that gives way has found its width from that.
    /// </summary>
    private bool IsInRoomWithoutWidth
    {
        get
        {
            for (var box = this; ;)
            {
                if (box.IsPositionedByUnknownWidth)
                    return true;

                box = CssBoxHelper.IsOutOfFlowPositioned(box) ? box.FindPositionedContainingBlock() : box.ContainingBlock;

                // One that the box fix-up has split is in the tree no more (see SplitPositionedAncestor).
                if (box.LayoutEnvironment is null || box.IsPassedThroughByLines)
                    return true;

                if (box.AvailableWidth > 0 || box.HasImageThatGivesWay || box.ParentBox is null)
                    return false;
            }
        }
    }

    /// <summary>
    /// Whether this box is positioned, and goes by a width that is not known while it is laid out: that of a table or its rows,
    /// or of an inline box that is positioned itself. Layout looks for the width of that on lines, and it is on none.
    /// </summary>
    private bool IsPositionedByUnknownWidth =>
        Position == CssConstants.Absolute && FindPositionedContainingBlock() is var around
        && (around.IsTableOrRows || around.Display == CssConstants.Inline && CssBoxHelper.IsOutOfFlowPositioned(around));

    /// <summary>
    /// Whether this box has no width of its own, as the lines of a block around it go through it. Where the box fix-up has
    /// left a block in an inline box, as in an inline-block, the inline flow of <see cref="CssLayoutEngine"/> goes through
    /// that block to its words and images, and through the blocks and tables in it, too, but not through what has a layout
    /// of its own. A cell without a table (<see cref="IsCellWithoutTable"/>) has none either.
    /// </summary>
    private bool IsPassedThroughByLines =>
        Size.Width <= 0
        && Display != CssConstants.Inline && !CssBoxHelper.IsAtomicInlineLevel(Display)
        && Float == CssConstants.None && Position is not (CssConstants.Absolute or CssConstants.Fixed)
        && ParentBox is { } parent
        && (IsCellWithoutTable || parent.IsInlineNonReplaced
            || parent.Display is not ("flex" or "grid") && parent.IsPassedThroughByLines);

    /// <summary>
    /// The width of this block's content box, which a percentage of a box in it refers to.
    /// </summary>
    /// <remarks>
    /// A block that lines go through (<see cref="IsPassedThroughByLines"/>) has no width, and an image with <c>display: block;
    /// width: 100%</c> in a link in an inline-block was 0px wide, in the anonymous block around it. Such a block is as wide as
    /// it would be in the block with the lines. While its content is measured, for a <c>max-width: max-content</c> say, that is
    /// not known: asked for it then, it would measure its content again, and so on without end.
    /// </remarks>
    private double ContentWidthToFill()
    {
        if (!IsPassedThroughByLines || IsInVerticalText || _contentMeasurementDepth > 0 || IsInsideContentMeasurement())
            return AvailableWidth;

        double basis = ContainingBlock.ContentWidthToFill();

        if (!TryGetWidthByContent(Width, basis, out double borderBoxWidth))
        {
            borderBoxWidth = IsSizeConstraintLength(Width)
                ? ResolveSpecifiedWidthToBorderBox(ParseUsedWidth(Width, basis))
                : basis - ActualMarginLeft - ActualMarginRight;
        }

        return Math.Max(0, HoldToWidthLimits(borderBoxWidth, basis)
            - ActualBorderLeftWidth - ActualBorderRightWidth - ActualPaddingLeft - ActualPaddingRight);
    }

    /// <summary>
    /// The used content width this box's specified <c>width</c> names, or <see langword="false"/>
    /// when there is none to use — <c>auto</c>, empty, an intrinsic-sizing keyword, <c>stretch</c>
    /// before the containing block has a width, as while its content is measured for one, or then a
    /// function with a percentage of that width. A replaced box then takes its inline axis from its
    /// natural size, or from the block axis through its ratio.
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
            || HasCyclicReplacedWidth)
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

        // CSS Sizing 4 §4: an author `aspect-ratio` is a *preferred* ratio that replaces the
        // natural one for filling in whichever axis is auto.
        double ratio = natural.Height > 0 ? natural.Width / natural.Height : 0;
        (double Width, double Height) edgesInRatio = default;

        if (TryParseAspectRatio(AspectRatio, out double preferred) && preferred > 0)
        {
            ratio = preferred;
            edgesInRatio = EdgesInDeclaredRatio();
        }

        ReplacedBoxSizing.Resolve(
            ref contentWidth, ref contentHeight, widthIsAuto, heightIsAuto, ratio, edgesInRatio,
            ResolveReplacedWidthBounds(widthIsAuto, natural.Width, ratio, edgesInRatio, limitBasis),
            ToContentBoxBounds(
                ignoresHeightLimits ? ReplacedBoxSizing.Bounds.Unconstrained : ResolveBlockSizeBounds(),
                ActualBorderTopWidth + ActualBorderBottomWidth + ActualPaddingTop + ActualPaddingBottom));
    }

    /// <summary>Whether this is a replaced box that comes with a size of its own, an image or a canvas.</summary>
    private bool IsImageOrCanvas => IsImage || IntrinsicReplacedSize is not null;

    /// <summary>
    /// Whether the <c>width</c> of this image or canvas is a percentage, or a function of one, of the width that is being
    /// measured from what the box adds to it.
    /// </summary>
    /// <remarks>
    /// Vertical text is laid out on its side, and measured by its height. A plain percentage in an image's <c>width</c> is
    /// none of that, and neither are its limits, but the box fix-up can have mixed the image's two sizes up: it gives an
    /// image <c>width: 100%</c> and the anonymous block around it the image's width, which is the block's height there. So
    /// only a function counts, as it did before plain percentages.
    /// </remarks>
    private bool HasCyclicReplacedWidth =>
        IsPercentageWidth(Width) && IsImageOrCanvas && IsInsideContentMeasurement()
        && (Width.Contains('(') || !IsInVerticalText);

    /// <summary>
    /// What this image or canvas adds to the least and to the greatest width of the content that is being measured, if its
    /// own <c>width</c> or a limit of it has a percentage of what comes out: a width of its content box. The anonymous
    /// block that an image fills adds the same with the padding and the borders of the image, where it has a width without a
    /// percentage. Where it has one with a percentage, the image is asked itself.
    /// </summary>
    /// <remarks>
    /// In the greatest width, a <c>width</c> with a percentage counts as <c>auto</c>, and a <c>max-width</c> with one as none.
    /// In the least, the box counts as 0 if either has one, so that it gives way where there is little room (CSS Sizing 3
    /// §5.2). Its <c>min-width</c> holds in both, where a percentage in it counts as 0. The width it was last measured with
    /// is none to go by: an inline-block has none before its content does, so <c>width: 100%</c> was 0 for an image in it,
    /// and both came out 0px wide.
    /// <para>
    /// A <c>stretch</c> size depends on the same width, but browsers let no box give way for one.
    /// </para>
    /// </remarks>
    internal bool TryGetCyclicReplacedWidths(out double least, out double greatest)
    {
        least = greatest = 0;

        if (FillingImage is { } filling)
        {
            if (IsPercentageWidth(Width) || !filling.TryGetCyclicReplacedWidths(out least, out greatest))
                return false;

            least = filling.ToBorderBoxWidth(least);
            greatest = filling.ToBorderBoxWidth(greatest);
            return true;
        }

        // Every box is asked each time its content is measured, and nearly none is one of these.
        if (!IsImageOrCanvas)
            return false;

        // The width and the limits of an image that fills the block around it are those of the block.
        var sized = FillsItsWrapper ? ParentBox! : this;
        bool widthIsPercentage = IsPercentageWidth(sized.Width);

        if (!widthIsPercentage && !IsPercentageWidth(sized.MaxWidth) && !IsPercentageWidth(sized.MinWidth))
            return false;

        // A block with `width: min-content`, say, is measured for its own width, too, and its image does not give way to it.
        if (!(widthIsPercentage ? this : sized).IsInsideContentMeasurement() || IsInVerticalText && !HasCyclicReplacedWidth)
            return false;

        // Layout reads a `stretch` size as a percentage, and an image that a flex column stretches has one for its width.
        bool givesWay = IsPercentageWidth(SpecifiedMaxWidth) && !sized.KeepsItsWidthInGrid
            || IsPercentageWidth(sized.SpecifiedWidth) && this is not CssBoxImage { IsStretchedInColumn: true };

        double edges = ActualBorderLeftWidth + ActualBorderRightWidth + ActualPaddingLeft + ActualPaddingRight;
        var limits = ToContentBoxBounds(sized.ResolveInlineSizeBounds(percentBasis: double.NaN), edges);
        NoteInMeasuredBoxes(out bool inCaption, out bool inUnknownRoom);

        // By its content, an image is as wide as it is by itself, if it has a size of its own. With such a `min-width`,
        // browsers let it give way to nothing.
        bool minByContent = IsSizeByContent(sized.MinWidth), maxByContent = IsSizeByContent(sized.MaxWidth);

        if ((minByContent || maxByContent) && (AppliesSizeContainment || TryGetNaturalReplacedSize(out _)))
        {
            MeasureContentWidths(out _, out double byItself);
            limits = new(minByContent ? byItself - edges : limits.Min, maxByContent ? byItself - edges : limits.Max);
        }

        if (!widthIsPercentage && IsSizeConstraintLength(sized.Width))
            greatest = limits.Clamp(sized.ResolveSpecifiedWidthToBorderBox(sized.ParseUsedWidth(sized.Width, 0)) - edges);
        else if (Words is [CssRectImage image])
            greatest = limits.Clamp(CssLayoutEngine.MeasureImageWidth(image));
        else if (AppliesSizeContainment)
            greatest = limits.Clamp(ContainedIntrinsicContentWidth);
        else if (IntrinsicReplacedSize is { } natural)
            ResolveReplacedContentSize(ZoomNaturalSize(natural.Width, natural.Height), availableInlineSize: 0, out greatest, out _);

        least = givesWay && !inUnknownRoom && !minByContent ? limits.Min : greatest;

        // A caption adds no more than its least width to its table (CSS 2.1 §17.5.2).
        if (inCaption)
            greatest = least;

        return true;
    }

    /// <summary>
    /// Whether this is an image, the anonymous block around one, or a canvas that is the item of a grid and has <c>width:
    /// max-content</c>. Browsers make a column as wide as that at the least, also with a percentage in the <c>max-width</c>.
    /// With <c>min-content</c> or <c>fit-content</c>, or in a box of its own, it gives way.
    /// </summary>
    private bool KeepsItsWidthInGrid =>
        IsMaxContentWide && (AnonymousBlockAroundImage ?? this).ParentBox is { Display: "grid" or "inline-grid" };

    /// <summary>
    /// Notes in each box being measured, from this image outwards, that there is an image in it that goes by its width
    /// (<see cref="HasImageThatGivesWay"/>).
    /// </summary>
    /// <remarks>
    /// That ends at a box with <c>width: max-content</c>, which is as wide as its content is by itself in any room. The
    /// image goes by the width of that box, and by none around it.
    /// </remarks>
    /// <param name="inCaption">Whether one of the boxes around the image is a table's caption.</param>
    /// <param name="inUnknownRoom">Whether one of the boxes is measured for a room that has no width yet, as it is positioned
    /// (<see cref="IsPositionedByUnknownWidth"/>) or in a cell without a table. The image would give way to nothing there.</param>
    private void NoteInMeasuredBoxes(out bool inCaption, out bool inUnknownRoom)
    {
        inCaption = inUnknownRoom = false;
        bool isMeasured = false;

        for (var box = ParentBox; box != null; box = box.ParentBox)
        {
            inUnknownRoom |= isMeasured && box.IsCellWithoutTable;
            isMeasured |= box._contentMeasurementDepth > 0;
            inUnknownRoom |= isMeasured && box.IsPositionedByUnknownWidth;

            if (box.IsMaxContentWide)
            {
                box.HasImageThatGivesWay = true;
                break;
            }

            inCaption |= box.Display == CssConstants.TableCaption;
            box.HasImageThatGivesWay |= box._contentMeasurementDepth > 0;
        }
    }

    /// <summary>Whether this box is as wide as its content is by itself, with <c>width: max-content</c>.</summary>
    private bool IsMaxContentWide => HasMinOrMaxContentWidth(out bool isMax) && isMax;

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
        UsesBorderBoxSizing && !AspectRatio.Contains(CssConstants.Auto, StringComparison.OrdinalIgnoreCase)
            ? (ActualPaddingLeft + ActualPaddingRight + ActualBorderLeftWidth + ActualBorderRightWidth,
               ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth)
            : default;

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

        ResolveReplacedContentSize(natural, availableInlineSize, out double contentWidth, out double contentHeight);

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
    /// hold it to. Those of a table are for the table algorithm, and an inline box takes none.
    /// </summary>
    internal bool HasWidthLimits =>
        (IsBlock || Display is CssConstants.ListItem or CssConstants.InlineBlock or "inline-flex" or "inline-grid")
        && (MaxWidthOnThePage is not (null or "" or "none") || MinWidthOnThePage is not (null or "" or "0" or CssConstants.Auto));

    /// <summary>
    /// Holds <paramref name="min"/> and <paramref name="max"/>, the least and the greatest border-box width measured from
    /// this box's content or its <c>width</c>, to its <c>max-width</c> and <c>min-width</c>, as what the box adds to the
    /// widths of the box around it is (CSS Sizing 3 §5.2).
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
    /// </remarks>
    /// <param name="content">The min- and max-content widths of the box, where they are known.</param>
    internal void HoldContributions(ref double min, ref double max, (double Min, double Max)? content = null)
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

        double most = IsSizeConstraintLength(maxWidth) && !maxWidth.Contains('%')
            ? ResolveSpecifiedWidthToBorderBox(ResolveMaxWidthLength(0)) : double.PositiveInfinity;
        double least = minWidth != "0" && IsSizeConstraintLength(minWidth) && !CssBoxHelper.IsFormControlWithDefaultMinWidth(this)
            ? ResolveSpecifiedWidthToBorderBox(ResolveMinWidthLength(0)) : double.NegativeInfinity;

        min = Hold(min, fitContent: minContent);
        max = Hold(max, fitContent: maxContent);

        double Hold(double width, double fitContent) => Math.Max(
            Math.Min(width, WidthOf(maxSize, fitContent) ?? most),
            WidthOf(minSize, fitContent) ?? least);

        double? WidthOf(ContentSize? size, double fitContent) => size switch
        {
            ContentSize.Min => minContent,
            ContentSize.Max => maxContent,
            ContentSize.Fit => fitContent,
            _ => null,
        };
    }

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
    /// Whether there is an image that can give way (see <see cref="TryGetCyclicReplacedWidths"/>) in the content of
    /// this box, as last measured, or one that otherwise goes by the width of the box.
    /// </summary>
    internal bool HasImageThatGivesWay { get; private set; }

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
            box.HasImageThatGivesWay = false;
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
    /// </remarks>
    protected override bool IsInsideContentMeasurement()
    {
        if (_contentMeasurements == 0)
            return false;

        for (var box = ParentBox; box != null; box = box.ParentBox)
        {
            if (box._contentMeasurementDepth > 0)
                return true;
        }

        return false;
    }

    /// <summary>The width of the longest word in this box, with the borders and padding around it.</summary>
    /// <param name="asMeasured">
    /// Whether every image counts with the width that it has now, which is how far it reaches once it is laid out, and not
    /// with the one that it adds to a box measured by its content (see <see cref="CssBoxImage.ContributedWidth"/> and
    /// <see cref="TryGetCyclicReplacedWidths"/>).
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
        // (or a nested grid item) sizes to its tracks, not its (often empty) text.
        if (TryComputeGridIntrinsicContentWidth(out double gridMin, out double gridMax))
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
    /// that is measured by its content. <see langword="false"/> where that is measured, too, and goes from its widest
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
    /// </remarks>
    internal bool TryGetWidthForContentMeasurement(out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (HasMinOrMaxContentWidth(out bool isMax))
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

        borderBoxWidth = ResolveSpecifiedWidthToBorderBox(width);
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
            minContent = maxContent = ContainedIntrinsicContentWidth;
            return true;
        }

        if (TryComputeGridIntrinsicContentWidth(out minContent, out maxContent))
            return true;

        if (!AppliesInlineSizeContainment)
            return false;

        if (!TryGetGridIntrinsicContentWidths(out minContent, out maxContent))
            minContent = maxContent = ContainedIntrinsicContentWidth;

        return true;
    }

    // ─────────────────────── CSS Sizing 4: aspect-ratio ───────────────────────

    /// <summary>
    /// CSS Sizing 4 §4: resolve the used border-box block (height) size of a box
    /// whose height is <c>auto</c> from its already-resolved used inline (width)
    /// size and its preferred <c>aspect-ratio</c>. The caller applies this only to
    /// in-flow block-level boxes, whose used width fills the containing block and
    /// so does not itself depend on the aspect ratio, making the transfer
    /// unambiguous.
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
    /// <summary>
    /// CSS Sizing 4 §4: whether this box's <c>auto</c> block (height) axis may be
    /// derived from its used inline (width) size and its preferred aspect ratio.
    /// <para>The transfer is only unambiguous when the used width does not itself
    /// depend on the height being transferred. That holds for an in-flow
    /// block-level box (whose auto width fills the containing block) and for
    /// <em>any</em> box carrying a specified, non-<c>auto</c> width — including a
    /// float or an inline-block, which would otherwise shrink-to-fit. The latter is
    /// what sizes an outer <c>&lt;svg&gt;</c>: SVG 2 §8.2 resolves its auto width to
    /// <c>100%</c>, and its viewBox ratio then gives the height (see
    /// <c>DomParser.ApplySvgReplacedSizing</c>).</para>
    /// <para>Absolutely positioned boxes stay out: their block size comes from the
    /// §10.6.4 inset constraint above, and their percentage heights always resolve
    /// against a definite containing block.</para>
    /// </summary>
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
    /// comes to what the ratio makes it. A table is as tall as its rows whatever it says (CSS2.1 §17.5.3).
    /// </para>
    /// <para>
    /// An item of a column is no taller for it than its <c>max-width</c> makes it through the ratio (CSS Flexbox
    /// §4.5): with a ratio of 2, <c>max-width: 60px</c> and 40px of content, 30px. Nor is it for the size that
    /// <c>contain-intrinsic-size</c> gives it instead of its content, or with a <c>height</c> that is that of its
    /// content.
    /// </para>
    /// </remarks>
    internal double LeastHeightBesideItsRatio(double contentHeight)
    {
        // A box that scrolls along one axis does along the other (CSS Overflow 3 §3.1).
        bool scrolls = !IsVisibleOverflow(Overflow) || !IsVisibleOverflow(OverflowX) || !IsVisibleOverflow(OverflowY);

        // The height that vertical text is laid out with is its width on the page.
        bool hasMinimum = HasTurnedLimits() ? IsMinWidthSpecified && !IsAutoSize(FrameMinHeight) : !HasAutomaticMinHeight(this);

        if (Display is not (CssConstants.Table or CssConstants.InlineTable)
            && (hasMinimum || scrolls
                || IsIntrinsicSizingHeightKeyword(FrameMaxHeight)
                || ContentVisibility.Equals("hidden", StringComparison.OrdinalIgnoreCase)))
        {
            return 0;
        }

        if (!IsFlexItem() || !ParentBox!.IsColumnFlexContainer())
            return contentHeight;

        if (AppliesSizeContainment || IsMeasuredForAHeightOfItsContent)
            return 0;

        double widest = ResolveInlineSizeBounds().Clamp(double.PositiveInfinity);

        return !double.IsPositiveInfinity(widest)
            && TryGetHeightOfItsRatio(ResolveSpecifiedWidthToBorderBox(widest), out double most)
                ? Math.Min(contentHeight, most)
                : contentHeight;
    }

    private bool CanTransferAspectRatioToBlockHeight
    {
        get
        {
            // CSS 2.1 §10.5: a percentage height whose containing block has no definite block size
            // *computes to* auto, so it qualifies for the transfer exactly as a written `auto` does.
            // An outer `<svg width="100%" height="100%">` — every conformance-checkers/html-svg page
            // — is that box, and without this arm it got no height at all once the percentage
            // stopped being (wrongly) resolved against the containing block's width.
            if (Height != CssConstants.Auto && !string.IsNullOrEmpty(Height)
                && !HeightPercentageResolvesToAuto())
            {
                return false;
            }

            if (Position == CssConstants.Absolute || Position == CssConstants.Fixed)
                return false;
            // A cell is as tall as its row, and browsers give it no ratio.
            if (IsImage || Display == CssConstants.TableCell)
                return false;

            if (!string.IsNullOrEmpty(Width) && Width != CssConstants.Auto)
                return true;

            // An item of a flex column has a width before it has a height, too, that of its content or of its line,
            // whatever it is laid out as inside. One with `display: flex` was as tall as its content.
            return (Display == CssConstants.Block && Float == CssConstants.None)
                || (IsFlexItem() && ParentBox!.IsColumnFlexContainer()
                    && Display is not (CssConstants.Table or CssConstants.InlineTable));
        }
    }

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

    private bool TryResolveAspectRatioBlockHeight(out double borderBoxHeight) =>
        TryGetHeightOfItsRatio(Size.Width, out borderBoxHeight);

    /// <summary>The border-box height that the preferred aspect ratio of this box gives it at a border-box width.</summary>
    private bool TryGetHeightOfItsRatio(double borderBoxWidth, out double borderBoxHeight)
    {
        borderBoxHeight = 0;

        if (!TryGetPreferredRatioForBlockTransfer(out double ratio))
            return false;

        if (!(borderBoxWidth > 0))
            return false;

        // aspect-ratio relates the two sizes of the box named by box-sizing
        // (CSS Sizing 4 §4): the border box under `box-sizing: border-box`,
        // otherwise the content box. Transfer width→height in that box (ratio is
        // width/height), then map back to a border-box height for ActualBottom.
        double specifiedHeight;
        if (UsesBorderBoxSizing)
        {
            specifiedHeight = borderBoxWidth / ratio;
        }
        else
        {
            double contentWidth = borderBoxWidth
                - ActualPaddingLeft - ActualPaddingRight
                - ActualBorderLeftWidth - ActualBorderRightWidth;
            if (!(contentWidth > 0))
                return false;
            specifiedHeight = contentWidth / ratio;
        }

        borderBoxHeight = ResolveSpecifiedHeightToBorderBox(specifiedHeight);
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

        // The ratio relates the two sizes of the box named by box-sizing, so the transfer
        // happens in that box and the result is mapped back to a border box — the mirror of
        // TryResolveAspectRatioBlockHeight, and the reason a bordered `box-sizing: content-box`
        // item cannot simply multiply.
        double specifiedWidth;
        if (UsesBorderBoxSizing)
        {
            specifiedWidth = borderBoxHeight * ratio;
        }
        else
        {
            double contentHeight = borderBoxHeight
                - ActualPaddingTop - ActualPaddingBottom
                - ActualBorderTopWidth - ActualBorderBottomWidth;
            if (!(contentHeight > 0))
                return false;
            specifiedWidth = contentHeight * ratio;
        }

        // CSS2.1 §10.4: the derived size is still subject to min-/max-width, and the clamp
        // happens in the box `box-sizing` names — the same frame the bounds are stated in —
        // before the result is mapped back to a border box. Clamping the border-box width
        // instead double-counts padding against the bound: a `content-box` item with
        // `padding: 0 20px; max-width: 60px` and a 100px transferred content width is 100px
        // wide (60 + 40), not the 60 a border-box clamp leaves.
        var bounds = onThePage ? WidthBoundsOnThePage() : ResolveInlineSizeBounds();
        borderBoxWidth = ResolveSpecifiedWidthToBorderBox(bounds.Clamp(specifiedWidth));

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
    /// </remarks>
    internal bool TryResolveAspectRatioAutoInlineWidth(out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        return (Width == CssConstants.Auto || string.IsNullOrEmpty(Width)) && TryResolveWidthFromOwnHeight(out borderBoxWidth);
    }

    /// <summary>The same whatever the <c>width</c> of the box is.</summary>
    private bool TryResolveWidthFromOwnHeight(out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (!TryParseAspectRatio(AspectRatio, out double ratio) || !(ratio > 0))
            return false;

        if (IsImage || TryGetNaturalReplacedSize(out _))
            return false;

        if (!TryGetDefiniteSpecifiedBorderBoxHeight(out double borderBoxHeight))
            return false;

        return TryResolveAspectRatioInlineWidth(borderBoxHeight, out borderBoxWidth);
    }

    /// <summary>
    /// The used border-box height this box's own <c>height</c> declares, or <c>false</c> when
    /// the block axis is indefinite. Mirrors the height resolution in
    /// <c>ResolveUsedBlockHeight</c>, which runs too late to size the inline axis from.
    /// </summary>
    private bool TryGetDefiniteSpecifiedBorderBoxHeight(out double borderBoxHeight)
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

        if (double.IsNaN(specifiedHeight) || double.IsInfinity(specifiedHeight) || !(specifiedHeight > 0))
            return false;

        borderBoxHeight = ResolveSpecifiedHeightToBorderBox(ClampSpecifiedHeightToMinMax(specifiedHeight));

        return borderBoxHeight > 0;
    }

    /// <summary>Parses an <c>aspect-ratio</c> value (<c>&lt;number&gt; [ /
    /// &lt;number&gt; ]?</c>, ignoring a leading/trailing <c>auto</c> keyword)
    /// into a width/height ratio. Returns <c>false</c> for <c>auto</c>/<c>none</c>
    /// or a non-positive ratio.</summary>
    internal static bool TryParseAspectRatio(string value, out double ratio)
    {
        ratio = 0;

        if (string.IsNullOrWhiteSpace(value))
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
            if (child.Float != CssConstants.None && child.Display != CssConstants.None)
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
