using Broiler.CSS;
using System;
using System.Globalization;


namespace Broiler.Layout.Engine;

internal partial class CssBox
{
    /// <summary>Whether the width, or the height, is <c>stretch</c>.</summary>
    internal bool StretchesWidth => IsStretch(SpecifiedWidth);
    internal bool StretchesHeight => IsStretch(SpecifiedHeight);

    /// <summary>Whether the width stretches, or is held to a width that does.</summary>
    private bool StretchesAcross => StretchesWidth || IsStretch(SpecifiedMinWidth) || IsStretch(SpecifiedMaxWidth);

    /// <summary>
    /// A <c>stretch</c> size of this box as a percentage of its containing block, less what lies between
    /// the two (CSS Sizing 3 §4.2): the box's margins, the insets of an absolutely positioned box, and
    /// the padding and border where the size is the content box's. Whatever its <c>box-sizing</c>, the
    /// box fills its containing block with its margins.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Layout knew neither <c>stretch</c> nor <c>-webkit-fill-available</c>, and read both as 0, as it
    /// does every size it doesn't know. A box with <c>width: stretch</c> had no width, and one with
    /// <c>max-width: -webkit-fill-available</c> was gone from the page. An image, which passes over the
    /// keywords it doesn't know, kept its natural size with either, and ran out of its block.
    /// </para>
    /// <para>
    /// It is a percentage because browsers treat the two alike where there is nothing to fill yet: in a
    /// containing block with an auto height, <c>height: stretch</c> is <c>auto</c>, <c>min-height:
    /// stretch</c> is 0 and <c>max-height: stretch</c> is <c>none</c>, and to a float around it a box
    /// with <c>width: stretch</c> is as wide as its content. Every place that reads a size does that for
    /// percentages already.
    /// </para>
    /// </remarks>
    protected override string StretchSize(string size, string initial, bool isWidth)
    {
        if (LayoutEnvironment is null || ParentBox is null)
            return size;

        // The table sizes its parts, and browsers let none of them stretch but the caption, which
        // CssLayoutEngineTable makes as wide as the table, as it does one with an auto width.
        if (Display.StartsWith("table-", StringComparison.Ordinal))
            return initial;

        // The grid itself holds an item to a minimum of its area, once it knows it (see HoldToStretch). A
        // percentage is worked out against the whole grid, and would make an item in the first of two
        // columns as wide as both.
        if (initial == "0" && ParentBox.Display is "grid" or "inline-grid" && Position is not (CssConstants.Absolute or CssConstants.Fixed))
            return initial;

        // A box with a vertical writing mode is laid out turned by a right angle, and so are its padding
        // and borders below, but not its margins and insets: its width is its height there.
        bool isOwnWidth = isWidth != (IsVerticalWritingMode(WritingMode) && WillBeVerticalTransposed());
        double around = StretchMargins(isOwnWidth);

        if (Position is CssConstants.Absolute or CssConstants.Fixed)
            around += StretchInsets(isOwnWidth);

        // A table's width is its border box's, as CssLayoutEngineTable reads it, though its height isn't.
        double least = 0;
        if (!isWidth || Display is not (CssConstants.Table or CssConstants.InlineTable))
        {
            double edges = isWidth
                ? ActualPaddingLeft + ActualPaddingRight + ActualBorderLeftWidth + ActualBorderRightWidth
                : ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth;

            if (UsesBorderBoxSizing)
                least = edges;
            else
                around += edges;
        }

        // These are used lengths, and a length in a function is zoomed where it is resolved.
        if (NativeZoom.Enabled && EffectiveZoom > 0)
        {
            around /= EffectiveZoom;
            least /= EffectiveZoom;
        }

        if (around == 0 && least == 0)
            return "100%";

        // Layout reads each size a few dozen times, and it seldom comes to something else.
        ref var last = ref isWidth ? ref _stretchWidth : ref _stretchHeight;

        if (last is null || last.Around != around || last.Least != least)
        {
            last = new StretchText(around, least, string.Create(CultureInfo.InvariantCulture,
                $"max({least:0.####}px, 100% {(around < 0 ? '+' : '-')} {Math.Abs(around):0.####}px)"));
        }

        return last.Text;
    }

    private StretchText? _stretchWidth;
    private StretchText? _stretchHeight;

    /// <summary>What <see cref="StretchSize"/> last came to along one axis, and from what.</summary>
    private sealed record StretchText(double Around, double Least, string Text);

    /// <summary>
    /// The <c>flex-basis</c> as layout reads it, a size along the main axis of the flex container this
    /// box is an item of: <c>stretch</c> worked out, and any other as it is.
    /// </summary>
    private string? UsedFlexBasis(bool isWidth) =>
        FlexBasis?.Trim() is { } basis ? ResolveStretch(basis, CssConstants.Auto, isWidth) : null;

    /// <summary>
    /// What the side margins take of the width a <c>stretch</c> size fills, or the top and bottom ones of
    /// the height. A block's margins that would collapse with its parent's, for all the parent has at that
    /// end, take nothing, whether or not they come to: a block with <c>height: stretch</c> in a plain 200px
    /// one is 200px tall, whatever its margins and wherever it stands.
    /// </summary>
    private double StretchMargins(bool isWidth)
    {
        double start = isWidth ? StretchMarginLeft : StretchMarginTop;
        double end = isWidth ? StretchMarginRight : StretchMarginBottom;

        // A block-level image is inline by now, in an anonymous block the host wrapped it in.
        bool isInlineLevel = CssBoxHelper.IsAtomicInlineLevel(Display)
            || Display == CssConstants.Inline && this is not CssBoxImage { IsBlockLevel: true };

        if (isInlineLevel || Float != CssConstants.None || Position is CssConstants.Absolute or CssConstants.Fixed)
            return start + end;

        // An anonymous block has no edges of its own.
        var parent = ParentBox;
        while (parent is { ParentBox: not null } && (parent.HtmlTag is null || parent.IsBlockifiedInlineSplit))
            parent = parent.ParentBox;

        // CSS2.1 §8.3.1: margins collapse where blocks follow one another, which is across in a vertical
        // writing mode, but not those of the root element, nor with those of the children of a box that
        // establishes a new block formatting context, as one with a writing mode of its own does (CSS
        // Writing Modes 3 §3.2).
        if (parent is not { ParentBox: { } outer } || isWidth != IsVerticalWritingMode(parent.WritingMode)
            || CssBoxHelper.IsRootElement(parent) || CssBoxHelper.EstablishesBfc(parent)
            || !string.Equals(parent.WritingMode, outer.WritingMode, StringComparison.OrdinalIgnoreCase))
            return start + end;

        if (parent.IsMirroredVerticalWritingMode())
            (start, end) = (end, start);

        return (CssBoxHelper.HasTopPaddingOrBorder(parent) ? start : 0)
            + (CssBoxHelper.HasBottomPaddingOrBorder(parent) ? end : 0);
    }

    /// <summary>
    /// What the insets of this absolutely positioned box take of its containing block (CSS Position 3
    /// §3.5). An auto inset takes nothing beside one that isn't; where both are auto, the box begins at
    /// its static position, and what lies before that is taken.
    /// </summary>
    private double StretchInsets(bool isWidth)
    {
        GetPositioningArea(out double left, out double top, out double width, out double height);

        string? start = isWidth ? Left : Top;
        string? end = isWidth ? Right : Bottom;
        bool hasStart = start is not (null or CssConstants.Auto);
        bool hasEnd = end is not (null or CssConstants.Auto);
        double size = isWidth ? width : height;

        if (hasStart || hasEnd)
            return (hasStart ? ParseUsedLength(start, size) : 0) + (hasEnd ? ParseUsedLength(end, size) : 0);

        if (_isOutOfTurnedFlow)
        {
            var position = StaticPositionInFlow;

            return isWidth
                ? position.FromRight ? left + width - position.X : position.X - left
                : position.FromBottom ? top + height - position.Y : position.Y - top;
        }

        // As ComputeStaticAndFloatPosition finds it: the width is asked before the box is placed there,
        // and the height after.
        if (isWidth)
        {
            if (InlineStaticPosition is { } inline)
                return inline.FromRight ? left + width - inline.X : inline.X - left;

            return StaticRightEdge() is { } right
                ? left + width - right
                : ContainingBlock.Location.X + ContainingBlock.ActualBorderLeftWidth + ContainingBlock.ActualPaddingLeft - left;
        }

        return Location.Y - ActualMarginTop - top;
    }
}
