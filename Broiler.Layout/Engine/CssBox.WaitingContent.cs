using Broiler.CSS;
using System;

namespace Broiler.Layout.Engine;

/// <summary>
/// What is in a column with a height is left out of the layouts that an item around the column gets before
/// the one that counts.
/// </summary>
/// <remarks>
/// <para>
/// A column lays an item out on a line first, again at the width it stretches it to, and again at the height
/// it flexes it to. What is in the item was laid out in all three, and in a nest of columns with a height,
/// each in a growing item of the one around it, that was twice as much with every level: 17,409 boxes for ten
/// levels, and 53 now.
/// </para>
/// <para>
/// A column without a height leaves its items to the later layout as well
/// (<see cref="LeavesItemsToALaterLayout"/>), but has to lay them out before to know how tall it is. One with a
/// height is as large whatever is in it, and leaves out all of that.
/// </para>
/// <para>
/// Whether the later layout comes is not known yet: an item that grows can turn out to have its height already.
/// Nor does it come because of what waits for it. When the container of the item would leave the item at the
/// layout it had, it asks whether the item needs another (<see cref="StillNeedsLayoutAtItsHeight"/>), and what
/// waits in it is laid out for the answer, where it is. That is late, but in all else as in the layout it was
/// left out of: a row in it, for one, leaves the columns it stretches to the next layout of the item, and so
/// there is one.
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>
    /// How to lay out what is in this column, where that was left out of the column's last layout. Null where
    /// it was not.
    /// </summary>
    private WaitingContent? _waitingContent;

    /// <param name="Height">The height of the column's content box.</param>
    /// <param name="IsOnALine">
    /// Whether the column was laid out on a line (<c>CssLayoutEngine.FlowInlineBlock</c>), and not as a block.
    /// </param>
    /// <param name="LeftOutBefore">What <see cref="_leftOut"/> was.</param>
    private sealed record WaitingContent(
        double Height, bool IsOnALine, (long LayoutPass, float Width) LeftOutBefore);

    /// <summary>Whether what is in this column was left out of its last layout, and is still to be laid out.</summary>
    internal bool HasWaitingContent => _waitingContent is not null;

    /// <summary>
    /// Whether what is in a column waits for the next layout of this flex item. The column is the item itself,
    /// or in it.
    /// </summary>
    private bool _holdsWaitingContent;

    /// <summary>While what has waited in this column is laid out: the item it has waited for.</summary>
    private CssBox? _hasWaitedFor;

    /// <summary>
    /// The last layout of the page in which this column left out items that it would have flexed, and how wide
    /// it was then. See <see cref="LeftItsItemsOutBefore"/>.
    /// </summary>
    private (long LayoutPass, float Width) _leftOut;

    /// <summary>
    /// Leaves what is in this box out of the layout the box is in, where it can wait for the next one of an item
    /// that the box is, or is in, and returns whether it does. The box is a column with a height then, and gets
    /// its size and its place all the same.
    /// </summary>
    /// <param name="isOnALine">See <see cref="WaitingContent"/>.</param>
    internal bool LeavesItsContentToALaterLayout(bool isOnALine)
    {
        // Vertical text is turned, a legend placed and columns are filled once what is in the box is laid out. Nor does one that
        // is held to the height of its content get its size before that.
        if (_hasWaitedFor is not null || Display != "flex" || !IsColumnFlexContainer()
            || InVerticalFrameLayout || IsFieldset || IsMultiColumn || HasHeightLimitsByContent
            || TryGetDefiniteMainAxisContentHeight() is not { } height || FindItemToWaitFor() is not { } item)
        {
            return false;
        }

        _waitingContent = new(height, isOnALine, _leftOut);
        item._holdsWaitingContent = true;

        // On a line, a column does not flex its items where it is stretched after (CssLayoutEngine.LayOutOnLines).
        if (!isOnALine || ItemLaidOutAgainByAStretch() is null)
            _leftOut = (LayoutPass, Size.Width);

        return true;
    }

    /// <summary>
    /// Whether the last layout of this item of a column found the height of its content, and did so only because the
    /// column left the item out of an earlier one (<see cref="LeftItsItemsOutBefore"/>).
    /// </summary>
    /// <remarks>
    /// An item whose content was measured before is laid out at its flexed height alone. This one was laid out without
    /// a height, so that a percentage of it came to nothing, and is laid out at its flexed height as well, even if that
    /// is the one measured.
    /// </remarks>
    private bool _isMeasuredLate;

    /// <summary>Forgets what waits in this box, as another layout of it begins.</summary>
    internal void ForgetWaitingContent()
    {
        _waitingContent = null;
        _holdsWaitingContent = _isMeasuredLate = false;
    }

    /// <summary>
    /// The item whose next layout what is in this box can wait for: the one that
    /// <see cref="FindItemLaidOutAgain"/> gives, where all between the two goes by the size of this box alone.
    /// Null where there is none.
    /// </summary>
    private CssBox? FindItemToWaitFor()
    {
        if (FindItemLaidOutAgain() is not { } item)
            return null;

        for (var box = this; box != item; box = box.ParentBox)
        {
            if (box.ParentBox is not { } parent || !parent.GoesOnlyByTheSizeOf(box))
                return null;
        }

        return item;
    }

    /// <summary>
    /// Whether this box lays <paramref name="child"/> out, and all else in it, alike whatever is in the child, as
    /// long as that is as large: a block and a flex container do.
    /// </summary>
    /// <remarks>
    /// Not so an inline-block, a table cell or a list item, which is aligned by the lines in it; a grid, which
    /// makes an item wider without laying it out again; <c>line-clamp</c>, which counts the lines of all that is
    /// in a box; nor <c>column-count</c>, which cuts that into columns. And a positioned box can be laid out again
    /// after all these are. A row that aligned its items by their baselines would not either, but none does yet:
    /// they stand at the start or at the end of their line.
    /// </remarks>
    private bool GoesOnlyByTheSizeOf(CssBox child) =>
        child.Position is not (CssConstants.Absolute or CssConstants.Fixed)
        && Display is "flex" or CssConstants.Block && !IsMultiColumn && ResolveLineClamp() is null;

    private bool IsMultiColumn =>
        ColumnCount is not (null or "" or CssConstants.Auto) || ColumnWidth is not (null or "" or CssConstants.Auto);

    /// <summary>
    /// Whether the flex container of this item has to lay it out once more, at the height it has settled on
    /// (<see cref="NeedsLayoutAtItsHeight"/>). The <paramref name="container"/> asks where nothing else makes it
    /// do so, as what waits in the item is laid out for the answer.
    /// </summary>
    private bool StillNeedsLayoutAtItsHeight(ILayoutEnvironment g, CssBox container)
    {
        if (!NeedsLayoutAtItsHeight)
            LayOutWhatWaits(g, container);

        return NeedsLayoutAtItsHeight;
    }

    /// <summary>
    /// Lays out what still waits in the items of this flex container, which is done with them.
    /// </summary>
    private void LayOutWhatWaitsInItems(ILayoutEnvironment g)
    {
        foreach (var item in Boxes)
            item.LayOutWhatWaits(g, container: this);
    }

    /// <summary>
    /// Lays out what waits for the next layout of this item, which gets none from its
    /// <paramref name="container"/>. But where that is a column that its row is still to stretch, or is in an item
    /// that is laid out again itself, it goes on waiting, for those.
    /// </summary>
    private void LayOutWhatWaits(ILayoutEnvironment g, CssBox container)
    {
        if (!_holdsWaitingContent)
            return;

        bool canGoOnWaiting = container.GoesOnlyByTheSizeOf(this);

        if (canGoOnWaiting && container.IsColumnFlexContainer() && container.IsStretchedByItsRow())
        {
            // The column can lay this item out again then after all.
            container._holdsWaitingContent = true;
        }
        else if (canGoOnWaiting && container.FindItemToWaitFor() is { } outer)
        {
            outer._holdsWaitingContent = true;
            _holdsWaitingContent = false;
        }
        else
        {
            LayOutWhatWaitsFor(g, item: this);
        }
    }

    /// <summary>
    /// Lays out what waits in this box for <paramref name="item"/>, which the box is or is in, or for an item in
    /// the box.
    /// </summary>
    private void LayOutWhatWaitsFor(ILayoutEnvironment g, CssBox item)
    {
        if (_waitingContent is { } waiting)
            LayOutWaitingContent(g, waiting, item);

        // The columns in that have left what is in them to the item in turn, and come next.
        foreach (var child in Boxes)
        {
            if (GoesOnlyByTheSizeOf(child))
                child.LayOutWhatWaitsFor(g, child._holdsWaitingContent ? child : item);
        }

        _holdsWaitingContent = false;
    }

    /// <summary>
    /// Lays out what is in this column, as the layout it was left out of would have. The column has its place
    /// and its size.
    /// </summary>
    private void LayOutWaitingContent(ILayoutEnvironment g, WaitingContent waiting, CssBox item)
    {
        var size = Size;
        var stated = StatedSizes;

        _waitingContent = null;
        _hasWaitedFor = item;
        _leftOut = waiting.LeftOutBefore;

        // Its own can be a percentage of a height that an item around it had in that layout alone.
        StateBorderBoxHeight(ToBorderBoxHeight(waiting.Height));

        try
        {
            if (waiting.IsOnALine)
                CssLayoutEngine.LayOutOnLines(g, this);
            else
                LayoutBlockChildren(g);

            Size = size;
            LayOutAbsposAgainstResolvedHeight(g);
        }
        catch (Exception ex)
        {
            LayoutEnvironment.ReportLayoutError("Exception in box layout", ex);
        }
        finally
        {
            Size = size;
            StatedSizes = stated;
            _hasWaitedFor = null;
        }
    }

    /// <summary>
    /// Whether this column would have flexed its items in an earlier layout, in this layout of the page and at
    /// the width it has now, but it, or a column around it, left them out of that. It would know how tall their
    /// content makes them by now (<see cref="TryGetContentHeight"/>).
    /// </summary>
    private bool LeftItsItemsOutBefore()
    {
        for (var box = this; box is not null && box != _layoutRoot; box = box.ParentBox)
        {
            if (box._leftOut.LayoutPass == LayoutPass && Math.Abs(box._leftOut.Width - box.Size.Width) < 0.01)
                return true;
        }

        return false;
    }
}
