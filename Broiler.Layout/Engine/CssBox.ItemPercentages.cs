using System;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// The height that a row flex container stretches an item to, for the percentages in the item.
/// </summary>
/// <remarks>
/// <para>
/// CSS Flexbox §9.8: that height is definite, and percentages refer to it. An item is laid out for the height of its
/// content first, though, where they count as <c>auto</c>, and a row that knows its height only by its items lays one with
/// percentages in it out once more, in the height it stretches the item to. Until then, what is in such an item leaves its
/// own last layouts to that (<see cref="LeavesHeightsToALaterLayout"/>), or nests of them would double the work at every
/// level.
/// </para>
/// <para>
/// A row with one line and a height of its own, or one by its aspect ratio, has its items laid out in that from the
/// start, and measured, too (<see cref="TryGetHeightInItsRow"/>).
/// </para>
/// <para>
/// The items of a column are flexed to their heights, and laid out in them (<see cref="WillResolvePercentages"/>).
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>
    /// Whether <c>column-count</c> or <c>column-width</c> cuts this flex item into columns, which they do to blocks.
    /// </summary>
    private bool IsMultiColumnItem =>
        IsMultiColumn && !IsFlexContainer()
        && Display is not ("grid" or "inline-grid" or CssConstants.Table or CssConstants.InlineTable);

    /// <summary>
    /// Whether an image in <paramref name="container"/>, or another box with an aspect ratio, gets its width from a
    /// percentage of the container's height.
    /// </summary>
    private static bool HoldsWidthsFromTheHeightOf(CssBox container) =>
        container.Boxes.Exists(child => child.Display != CssConstants.None
            && (HasAspectRatio(child) && IsAutoSize(child.Width) && HasAPercentageForItsHeight(child)
                || child.HasNoHeightForPercentages && HoldsWidthsFromTheHeightOf(child)));

    /// <summary>Whether the height of <paramref name="box"/>, or a limit of it, is a percentage.</summary>
    private static bool HasAPercentageForItsHeight(CssBox box) =>
        IsPercentage(box.HeightOnThePage) || IsPercentage(box.MinHeightOnThePage) || IsPercentage(box.MaxHeightOnThePage);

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

    /// <summary>
    /// The height of this row's content box, where the row has a definite height of its own, or one that its aspect ratio
    /// makes of its width.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One that is a percentage is known once the row's layout has begun, and is not looked up before that: each row in a
    /// nest would have the whole nest around it gone through twice as often as the one in it.
    /// </para>
    /// <para>
    /// What is in the row can make it taller than its ratio does. As browsers have it, the items are measured by the height
    /// of the ratio then, too, and laid out again in the one they come to (<see cref="StretchFlexLineItems"/>).
    /// </para>
    /// </remarks>
    private bool TryGetHeightOfItsLine(out double contentHeight)
    {
        contentHeight = 0;

        if (_flexedHeightIsDefinite is false)
            return false;

        if (IsHeightOfContent(Height))
        {
            if (TryGetInsetDerivedContentHeight(out contentHeight))
                return true;

            if (HeightForPercentages(null) is not { } heightOfItsRatio)
                return false;

            contentHeight = heightOfItsRatio;
            return true;
        }

        if (!IsPercentage(Height))
            contentHeight = ResolveSpecifiedHeightToContentBox(ParseUsedHeight(Height, 0));
        else if (Size.Height > 0 && !HeightPercentageResolvesToAuto())
            contentHeight = Size.Height - ToBorderBoxHeight(0);
        else
            return false;

        contentHeight = ClampToContentHeightBounds(Math.Max(0, contentHeight));
        return true;
    }

    /// <summary>
    /// Whether this row stretches <paramref name="child"/> across its line, and what is in it goes by the height that
    /// gives it: a flex container or a grid (<see cref="StretchesFlexOrGridContainer"/>), a box in which something refers to
    /// its height, or one with vertical text, whose lines are as long as it is high.
    /// </summary>
    private bool GoesByItsStretchedHeight(CssBox child) =>
        (InlineFloats.IsFlexOrGridContainer(child) || child._heightReferences != HeightReferences.None || child.IsLaidOutOnItsSide)
        && IsInFlowFlexItem(child) && StretchesAcrossRow(child);

    /// <summary>
    /// Whether this row flex container lays <paramref name="item"/> out again at the height it stretches it to, for the
    /// percentages in it. A flex container or a grid is laid out in its height for more than that
    /// (<see cref="WillStretchRowItem"/>).
    /// </summary>
    private bool WillStretchItemForPercentages(CssBox item) =>
        IsRowFlexContainer() && item.HoldsUnresolvedPercentages && !InlineFloats.IsFlexOrGridContainer(item)
        && GoesByItsStretchedHeight(item);
}
