using Broiler.CSS;
using System;

namespace Broiler.Layout.Engine;

/// <summary>
/// Percentages of the height of a flex item, which has a definite one only once its container has flexed or
/// stretched it.
/// </summary>
/// <remarks>
/// <para>
/// CSS Flexbox §9.8: the height that a row stretches an item to is definite, and so is the one that a column with
/// a definite height flexes an item to, and a percentage of it resolves. Before that, the item is laid out for the
/// height of its content, in which a percentage is <c>auto</c>. It was left at that where it turned out to have
/// the right height already, and a row never laid a block out in the height it stretched it to: a box with
/// <c>height: 50%</c> in an item beside a 100px one was 0px tall.
/// </para>
/// <para>
/// Such an item is laid out once more, at its final height, but no other: in most, nothing would come out
/// differently. Which they are is known before the layout begins (<see cref="NotePercentagesOfItemHeights"/>), so
/// that what is in one can leave to the later layout what that does again (<see cref="FindItemLaidOutAgain"/>).
/// Done in both, it would double with every level of a nest.
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>What in a flex item goes by the item's height, once that is definite.</summary>
    [Flags]
    private enum HeightReferences
    {
        None = 0,

        /// <summary>
        /// A <c>stretch</c> size, or a percentage in a multi-column item. It counts where the item gets another height than
        /// that of its content, but browsers do not lay the item out again for it alone.
        /// </summary>
        AtAnotherHeight = 1,

        /// <summary>A percentage.</summary>
        Percentage = 2,
    }

    /// <summary>
    /// What refers to the height of this flex item in it or, if it is a column, to that of an item of its own, which is
    /// definite once the column's is.
    /// </summary>
    private HeightReferences _refersToItsHeight;

    private bool HoldsPercentagesOfItsHeight => (_refersToItsHeight & HeightReferences.Percentage) != 0;

    /// <summary>Finds what refers to the heights of the flex items in this box.</summary>
    private void NotePercentagesOfItemHeights()
    {
        bool holdsFlexItems = IsFlexContainer();

        foreach (var child in Boxes)
        {
            child.NotePercentagesOfItemHeights();

            if (!holdsFlexItems)
                continue;

            child._refersToItsHeight = FindReferencesToTheHeightAround(child);

            if (child.Display is "flex" or "inline-flex" or "grid" or "inline-grid" && IsPercentage(child.RowGap))
                child._refersToItsHeight |= HeightReferences.Percentage;

            if (child.IsMultiColumnItem && child._refersToItsHeight != HeightReferences.None)
                child._refersToItsHeight = HeightReferences.AtAnotherHeight;
        }
    }

    /// <summary>
    /// How what is in <paramref name="parent"/> refers to the height of the flex item that this is, or is in without
    /// another box between the two that has a height.
    /// </summary>
    private static HeightReferences FindReferencesToTheHeightAround(CssBox parent)
    {
        // Those in a grid refer to the grid areas, and those in a table to the cells.
        if (parent.Display is "grid" or "inline-grid" or CssConstants.Table or CssConstants.InlineTable)
            return HeightReferences.None;

        bool isColumn = parent.IsColumnFlexContainer();
        var found = HeightReferences.None;

        foreach (var child in parent.Boxes)
        {
            if (child.Display == CssConstants.None || child.Position is CssConstants.Absolute or CssConstants.Fixed)
                continue;

            found |= child.FindReferencesToTheHeightAround();

            if (isColumn && IsPercentage(child.UsedFlexBasis(isWidth: false)))
                found |= HeightReferences.Percentage;

            if (isColumn && IsAutoSize(child.HeightOnThePage))
                found |= child._refersToItsHeight;
        }

        return found;
    }

    /// <summary>How this box refers to the height around it, or what is in it does if it has none itself.</summary>
    private HeightReferences FindReferencesToTheHeightAround()
    {
        var found = Of(HeightOnThePage, SpecifiedHeightOnThePage)
            | Of(MinHeightOnThePage, SpecifiedMinHeight) | Of(MaxHeightOnThePage, SpecifiedMaxHeight);

        if (Position == CssConstants.Relative && (IsPercentage(Top) || IsPercentage(Bottom)))
            found |= HeightReferences.Percentage;

        if (HasNoHeightForPercentages)
            found |= FindReferencesToTheHeightAround(this);

        return found;

        // A `stretch` size is laid out as a percentage (StretchSize).
        static HeightReferences Of(string size, string specified) =>
            !IsPercentage(size) ? HeightReferences.None
            : IsStretch(specified) ? HeightReferences.AtAnotherHeight
            : HeightReferences.Percentage;
    }

    /// <summary>Whether <c>column-count</c> or <c>column-width</c> cuts this flex item into columns, which they do to blocks.</summary>
    private bool IsMultiColumnItem =>
        IsMultiColumn && !IsFlexContainer()
        && Display is not ("grid" or "inline-grid" or CssConstants.Table or CssConstants.InlineTable);

    /// <summary>
    /// Whether what is in this box refers to the height around the box: in an inline box, also one that is a block here
    /// for the blocks in it, and in an anonymous one.
    /// </summary>
    private bool HasNoHeightForPercentages =>
        Display == CssConstants.Inline || HtmlTag is null || IsBlockifiedInlineSplit;

    /// <summary>Whether the height of <paramref name="box"/>, or a limit of it, is a percentage.</summary>
    private static bool HasAPercentageForItsHeight(CssBox box) =>
        IsPercentage(box.HeightOnThePage) || IsPercentage(box.MinHeightOnThePage) || IsPercentage(box.MaxHeightOnThePage);

    /// <summary>
    /// Whether an image in <paramref name="parent"/>, or another box with an aspect ratio, gets its width from a percentage
    /// of the height that <see cref="FindReferencesToTheHeightAround(CssBox)"/> is about.
    /// </summary>
    private static bool HoldsWidthsFromTheHeightAround(CssBox parent) =>
        parent.Boxes.Exists(child => child.Display != CssConstants.None
            && (HasAspectRatio(child) && IsAutoSize(child.Width) && HasAPercentageForItsHeight(child)
                || child.HasNoHeightForPercentages && HoldsWidthsFromTheHeightAround(child)));

    /// <summary>
    /// The height of this flex item's content box where that is definite before the item is laid out, though it is
    /// <c>auto</c>: where a row with one line and a definite height of its own stretches the item (CSS Flexbox §9.8). Not
    /// that of a grid or a table, in which percentages refer to the grid areas and the cells, nor that of a multi-column
    /// item, which browsers measure without it.
    /// </summary>
    /// <remarks>
    /// The items of the row are measured with it, too. In a row with <c>height: 60px</c>, an item around a 200x100 image
    /// with <c>height: 100%</c> is as wide as that makes the image, 120px.
    /// </remarks>
    internal bool TryGetHeightInItsRow(out double contentHeight)
    {
        contentHeight = 0;

        if (!IsAutoSize(Height) || Display is "grid" or "inline-grid" or CssConstants.Table or CssConstants.InlineTable
            || IsMultiColumnItem || !IsFlexItem() || ParentBox is not { } row
            || !row.IsRowFlexContainer() || row.FlexWrap is "wrap" or "wrap-reverse"
            || IsVerticalWritingMode(WritingMode) || IsVerticalWritingMode(row.WritingMode)
            || !row.StretchesAcrossRow(this) || !row.TryGetHeightOfItsLine(out double lineHeight))
        {
            return false;
        }

        contentHeight = Math.Max(0, (row.StretchedFlexItemHeight(this, lineHeight) ?? 0) - ToBorderBoxHeight(0));
        return true;
    }

    /// <summary>The height of this row's content box, where the row has a definite height of its own.</summary>
    /// <remarks>
    /// One that is a percentage is known once the row's layout has begun, and is not looked up before that: each row in a
    /// nest would have the whole nest around it gone through twice as often as the one in it.
    /// </remarks>
    private bool TryGetHeightOfItsLine(out double contentHeight)
    {
        contentHeight = 0;

        if (_flexedHeightIsDefinite is false || IsIntrinsicSizingHeightKeyword(Height))
            return false;

        if (IsAutoSize(Height))
            return TryGetInsetDerivedContentHeight(out contentHeight);

        if (!IsPercentage(Height))
            contentHeight = ResolveSpecifiedHeightToContentBox(ParseUsedHeight(Height, 0));
        else if (Size.Height > 0 && !HeightPercentageResolvesToAuto())
            contentHeight = Size.Height - ToBorderBoxHeight(0);
        else
            return false;

        contentHeight = ClampToContentHeightBounds(Math.Max(0, contentHeight));
        return contentHeight > 0;
    }

    /// <summary>
    /// Whether this row stretches <paramref name="child"/> across its line, and what is in it goes by the height that
    /// gives it: a flex container (<see cref="StretchesFlexContainer"/>), or a box in which something refers to its height.
    /// </summary>
    private bool GoesByItsStretchedHeight(CssBox child) =>
        (child.IsFlexContainer() || child._refersToItsHeight != HeightReferences.None)
        && IsInFlowFlexItem(child) && StretchesAcrossRow(child) && !IsVerticalWritingMode(child.WritingMode);

    /// <summary>
    /// Whether this row stretches <paramref name="child"/> across its line, and percentages of the height that gives it
    /// have come to nothing in the child's own layout, as it had no height in that. With an <c>aspect-ratio</c> it had one.
    /// </summary>
    private bool MissesItsStretchedHeight(CssBox child) =>
        child.HoldsPercentagesOfItsHeight && GoesByItsStretchedHeight(child) && !child.HasDefiniteAspectRatioBlockHeight();

    /// <summary>
    /// Whether this flex container lays <paramref name="item"/> out again after the layout the item is in, so that
    /// percentages of the height that the item gets, which is definite, resolve.
    /// </summary>
    private bool WillLayOutItemForPercentages(CssBox item)
    {
        if (!item.HoldsPercentagesOfItsHeight || !IsInFlowFlexItem(item) || IsVerticalWritingMode(WritingMode))
            return false;

        // A flex container in a row is laid out in its height for more than that (WillStretchRowItem).
        if (IsRowFlexContainer())
        {
            return !item.IsFlexContainer() && MissesItsStretchedHeight(item)
                && (FlexWrap is "wrap" or "wrap-reverse" || TryGetDefiniteContentHeight() is null);
        }

        return IsColumnFlexContainer() && item._flexedHeightIsDefinite is null && IsAutoSize(item.HeightOnThePage)
            && (GivesItsItemsDefiniteHeights() || HasDefiniteFlexedHeight(item));
    }
}
