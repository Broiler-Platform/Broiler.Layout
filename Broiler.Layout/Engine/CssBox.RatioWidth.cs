using Broiler.CSS;
using System;


namespace Broiler.Layout.Engine;

/// <summary>
/// CSS Sizing 4 §5: the width that a <c>height</c>, a <c>min-height</c> or a <c>max-height</c> gives a box through its
/// <c>aspect-ratio</c>, where the box has no length for its <c>width</c>.
/// </summary>
/// <remarks>
/// <para>
/// A box around it that is as wide as its content counts that width. It counted what is in the box instead: a float around one
/// with <c>height: 50px; aspect-ratio: 2</c> and a 30px block in it was 30px wide, and the box, 100px wide, ran out of it.
/// </para>
/// <para>
/// A <c>height</c> gives the width outright (<see cref="TryGetWidthByItsHeight"/>). Without one, the other two are limits of the
/// width that the content gives (<see cref="TransferredWidthBounds"/>). A height that only comes from the content says nothing
/// of the width: with a ratio of 2 around a 30px by 40px block and no height, a float is 30px wide.
/// </para>
/// </remarks>
internal partial class CssBox
{
    // Whether what is being measured on this thread is the content of a box with a ratio, for LeastWidthBesideItsRatio.
    [ThreadStatic] private static bool _measuresLeastWidthBesideARatio;

    /// <summary>
    /// Whether the <c>aspect-ratio</c> that this box declares can give it its width. Not that of an image or a
    /// <c>&lt;canvas&gt;</c>, which settles both its sizes by its natural one (<see cref="ResolveReplacedContentSize"/>), nor
    /// that of a table or a cell, which has them by its rows and columns. Vertical text is laid out on its side, and its width
    /// is its height there.
    /// </summary>
    private bool TryGetRatioForItsWidth(out double ratio)
    {
        ratio = 0;

        // Every box that is measured is asked, and nearly all have the initial value.
        return AspectRatio is not (null or "" or CssConstants.Auto)
            && TryParseAspectRatio(AspectRatio, out ratio) && ratio > 0
            && Display is not (CssConstants.Table or CssConstants.InlineTable or CssConstants.TableCell)
            && !IsImage && !TryGetNaturalReplacedSize(out _)
            && !HasVerticalLines();
    }

    /// <summary>
    /// Whether this is an item of a flex column, which works out the width that its ratio gives it, from the height that the
    /// column flexes it to (<see cref="WidthFromItsRatio"/>). Before that, the item is laid out as wide as its content, whose
    /// height at that width is how far it can shrink.
    /// </summary>
    internal bool LeavesItsRatioToItsColumn =>
        IsFlexItem() && ParentBox!.IsColumnFlexContainer() && TryGetRatioForItsWidth(out _);

    /// <summary>
    /// The min- and max-content widths of this box, from border edge to border edge, for its layout on a line: those of
    /// <see cref="GetMinMaxWidth"/>, or of its content alone where it <see cref="LeavesItsRatioToItsColumn"/>.
    /// </summary>
    internal void GetMinMaxWidthOnALine(out double minWidth, out double maxWidth)
    {
        if (LeavesItsRatioToItsColumn)
            GetContentMinMaxWidth(out minWidth, out maxWidth);
        else
            GetMinMaxWidth(out minWidth, out maxWidth);
    }

    /// <summary>
    /// The border-box width that a <c>width</c> by the content, as <c>max-content</c>, comes to in <paramref name="room"/>, for
    /// the same layout; <see langword="false"/> for any other <c>width</c>.
    /// </summary>
    internal bool TryGetWidthByContentOnALine(double room, out double borderBoxWidth)
    {
        if (!TryGetWidthByContent(Width, room, out borderBoxWidth))
            return false;

        if (LeavesItsRatioToItsColumn)
        {
            GetContentMinMaxWidth(out double min, out double max);
            borderBoxWidth = WidthByContent(Width, room, min, max)!.Value;
        }
        else if (TryGetWidthByItsHeight(out double byItsHeight))
        {
            borderBoxWidth = byItsHeight;
        }

        return true;
    }

    /// <summary>
    /// The border-box width that <paramref name="ratio"/> makes of a border-box height. <see cref="EdgesInDeclaredRatio"/> says
    /// which box the ratio is one of.
    /// </summary>
    private double TransferredWidth(double borderBoxHeight, double ratio)
    {
        var inRatio = EdgesInDeclaredRatio();
        double contentHeight = Math.Max(0, borderBoxHeight - ToBorderBoxHeight(0));

        return ToBorderBoxWidth(Math.Max(0, (contentHeight + inRatio.Height) * ratio - inRatio.Width));
    }

    /// <summary>
    /// The border-box height that the <c>height</c> of this box gives it, within its <c>min-height</c> and <c>max-height</c>,
    /// 0 included. <see langword="false"/> for <c>auto</c>, and for a percentage of a height that is not known.
    /// </summary>
    private bool TryGetHeightToTransfer(out double borderBoxHeight)
    {
        borderBoxHeight = 0;

        return !(IsPercentage(Height) && PercentageHeightRefersToMeasuredWidth())
            && TryGetDefiniteSpecifiedBorderBoxHeight(out borderBoxHeight, countsNone: true);
    }

    /// <summary>
    /// The border-box width that its ratio makes of the <c>height</c> of this box, whatever is in the box, and whatever its
    /// <c>width</c>, <c>min-width</c> and <c>max-width</c>. A percentage gives a grid item none: it is one of the row, which has
    /// no height yet where the columns are measured.
    /// </summary>
    private bool TryGetTransferredWidth(out double borderBoxWidth)
    {
        borderBoxWidth = 0;

        if (!TryGetRatioForItsWidth(out double ratio)
            || IsPercentage(Height) && ParentBox is { Display: "grid" or "inline-grid" } && !CssBoxHelper.IsOutOfFlowPositioned(this)
            || !TryGetHeightToTransfer(out double borderBoxHeight))
        {
            return false;
        }

        borderBoxWidth = TransferredWidth(borderBoxHeight, ratio);
        return true;
    }

    /// <summary>
    /// The same, but no less than the content needs (<see cref="LeastWidthBesideItsRatio"/>): how wide a box with a
    /// <c>height</c> and no length for its <c>width</c> is, before its <c>min-width</c> and <c>max-width</c> hold it.
    /// </summary>
    internal bool TryGetWidthByItsHeight(out double borderBoxWidth)
    {
        if (!TryGetTransferredWidth(out borderBoxWidth))
            return false;

        borderBoxWidth = Math.Max(borderBoxWidth, LeastWidthBesideItsRatio());
        return true;
    }

    /// <summary>
    /// The least border-box width that this box has where its ratio makes its width of its height: that of its content, which is
    /// what <c>min-width: auto</c> comes to there (CSS Sizing 4 §5.1), or 0 where it has another minimum, or scrolls. The twin of
    /// <see cref="LeastHeightBesideItsRatio"/>.
    /// </summary>
    /// <remarks>
    /// Two things do not count in it. An image or a <c>&lt;canvas&gt;</c> with a percentage for its <c>width</c> or
    /// <c>max-width</c> can be as narrow as the box makes it (CSS Sizing 3 §5.2.2). Elsewhere, layout counts it whole
    /// (<see cref="TryGetWidthWhereItGivesWay"/>), but here that would undo the ratio of every box around a picture that is to
    /// fill it: with <c>img { max-width: 100% }</c>, one with <c>height: 50px; aspect-ratio: 1</c> would be as wide as the
    /// picture is by nature. And a box with vertical text in one without is measured by the length of its lines
    /// (<see cref="HoldContributions"/>), which says nothing of how wide they make it.
    /// </remarks>
    private double LeastWidthBesideItsRatio()
    {
        if (!HasAutomaticMinWidthBesideItsRatio)
            return 0;

        bool isInAnother = _measuresLeastWidthBesideARatio;
        _measuresLeastWidthBesideARatio = true;

        try
        {
            GetContentMinMaxWidth(out double least, out _);
            return double.IsNaN(least) ? 0 : least;
        }
        finally
        {
            _measuresLeastWidthBesideARatio = isInAnother;
        }
    }

    // A box that scrolls along one axis does along the other (CSS Overflow 3 §3.1). A `max-width` by the content is the very
    // width that the ratio gives, and lets the box be no wider.
    private bool HasAutomaticMinWidthBesideItsRatio =>
        IsVisibleOverflow(Overflow) && IsVisibleOverflow(OverflowX) && IsVisibleOverflow(OverflowY)
        && (!IsMinWidthSpecified || IsAutoSize(MinWidth)) && !IsSizeByContent(MaxWidth);

    /// <summary>
    /// <paramref name="borderBoxWidth"/> held to <paramref name="bounds"/>, lengths of the box that <c>box-sizing</c> names.
    /// </summary>
    private double HoldToBounds(double borderBoxWidth, ReplacedBoxSizing.Bounds bounds) => new ReplacedBoxSizing.Bounds(
        ResolveSpecifiedWidthToBorderBox(bounds.Min), ResolveSpecifiedWidthToBorderBox(bounds.Max)).Clamp(borderBoxWidth);

    /// <summary>
    /// <paramref name="borderBoxWidth"/>, which its ratio and its limits give this box, or more where its content needs that
    /// (<see cref="LeastWidthBesideItsRatio"/>), up to its <c>max-width</c>.
    /// </summary>
    /// <param name="percentBasis">See <see cref="ResolveInlineSizeBounds"/>.</param>
    private double AtLeastAsWideAsItsContent(double borderBoxWidth, double? percentBasis = null) => Math.Max(borderBoxWidth,
        Math.Min(LeastWidthBesideItsRatio(), ResolveSpecifiedWidthToBorderBox(ResolveInlineSizeBounds(percentBasis).Max)));

    /// <summary>
    /// The least width that this grid item asks of its columns where its <c>max-height</c> makes it narrower through its ratio
    /// than its content, which is <paramref name="minContent"/> wide at the least. Otherwise 0.
    /// </summary>
    /// <remarks>
    /// Browsers size the columns once more when the rows have their heights (CSS Grid §12.1). An item that its row stretches has
    /// a height then, beside which its content keeps its least width. So a grid is 30px wide around an item with
    /// <c>max-height: 10px; aspect-ratio: 2</c> and a 30px by 40px block in it, though the item is 20px wide, and with
    /// <c>align-self: start</c>, the grid is 20px wide, too. Layout sizes the columns only once, but here it knows how tall the
    /// item makes its row.
    /// </remarks>
    private double LeastWidthInItsRow(double minContent)
    {
        bool hasHeightOfItsRow = IsPercentage(Height)
            || !IsSpecifiedMarginTopAuto && !IsSpecifiedMarginBottomAuto && SelfAlignmentStretches(AlignSelf, ParentBox!.AlignItems);

        if (!hasHeightOfItsRow || !HasAutomaticMinWidthBesideItsRatio || TransferredWidthBounds().Max >= minContent)
            return 0;

        return Math.Min(minContent, ResolveSpecifiedWidthToBorderBox(ResolveInlineSizeBounds(percentBasis: double.NaN).Max));
    }

    /// <summary>
    /// Whether <see cref="LeastWidthBesideItsRatio"/> is being measured of a box around this one, and this is an image or a
    /// <c>&lt;canvas&gt;</c> that can be narrower in it, down to <paramref name="least"/>, from border edge to border edge.
    /// </summary>
    internal bool GivesWayToARatio(out double least)
    {
        least = 0;
        return _measuresLeastWidthBesideARatio && TryGetWidthWhereItGivesWay(out least);
    }

    /// <summary>Whether that is being measured, and this is a box with vertical text that does not count in it.</summary>
    internal bool IsUnknownBesideARatio => _measuresLeastWidthBesideARatio && IsLaidOutOnItsSide;

    /// <summary>
    /// The least and the greatest border-box width that its <c>min-height</c> and <c>max-height</c> let this box have through
    /// its ratio (CSS Sizing 4 §5.2). They are for a box without a length for its <c>width</c>, and its <c>min-width</c> and
    /// <c>max-width</c> win over them. A box with a <c>height</c> has none: that is held to the two itself, and gives the width
    /// (<see cref="TryGetWidthByItsHeight"/>).
    /// </summary>
    private ReplacedBoxSizing.Bounds TransferredWidthBounds()
    {
        if (!HasLimitsToTransfer || !TryGetRatioForItsWidth(out double ratio) || TryGetHeightToTransfer(out _))
            return ReplacedBoxSizing.Bounds.Unconstrained;

        bool hasUnknownPercentage =
            (IsPercentage(FrameMinHeight) || IsPercentage(FrameMaxHeight)) && PercentageHeightRefersToMeasuredWidth();
        var heights = ResolveBlockSizeBounds(hasUnknownPercentage ? double.NaN : null);

        return new ReplacedBoxSizing.Bounds(
            heights.Min > 0 ? TransferredWidth(ResolveSpecifiedHeightToBorderBox(heights.Min), ratio) : 0,
            double.IsPositiveInfinity(heights.Max)
                ? heights.Max : TransferredWidth(ResolveSpecifiedHeightToBorderBox(heights.Max), ratio));
    }

    /// <summary>
    /// Whether a percentage of the height of its containing block comes down to a width that is being measured, because a box
    /// around this one has its height from that width, by its own ratio. The height is not known then, though the box still has
    /// the width of its last layout, or of all the room there is, and with it a height.
    /// </summary>
    private bool PercentageHeightRefersToMeasuredWidth()
    {
        for (var block = ContainingBlock; block is { ParentBox: not null }; block = block.ContainingBlock)
        {
            if (block._contentMeasurementDepth == 0 && !block.IsInsideContentMeasurement())
                return false;

            if (block.HasDefiniteAspectRatioBlockHeight())
                return true;

            if (!IsPercentage(block.Height))
                return false;
        }

        return false;
    }

    /// <summary>Whether this box declares a ratio, and a limit of its height for <see cref="TransferredWidthBounds"/>.</summary>
    private bool HasLimitsToTransfer =>
        AspectRatio is not (null or "" or CssConstants.Auto)
        && (FrameMaxHeight is not (null or "" or "none") || FrameMinHeight is not (null or "" or "0" or CssConstants.Auto));
}
