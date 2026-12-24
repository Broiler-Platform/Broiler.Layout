using Broiler.CSS;
using System.Drawing;

namespace Broiler.Layout.Engine;

/// <summary>
/// A cell that is to be laid out again at the height of its row waits with that where a box around its table may be laid
/// out again itself.
/// </summary>
/// <remarks>
/// <para>
/// A table lays its cells out to find how tall its rows are, and those with something in them that refers to that, as
/// <c>height: 100%</c> does, once more after (<see cref="FinishInItsRow"/>). In a nest of tables with a height, that was
/// twice as much with every level, and more in columns, which lay an item out several times themselves: 32,763 boxes for
/// twelve tables, each beside a taller cell, and 1,860,318 with each in a column. It is 429 and 890 now.
/// </para>
/// <para>
/// So the cell waits for the nearest box around it that is not done yet: a cell that awaits the height of its own row, or
/// an item that its flex container or its grid may lay out again (<see cref="FindBoxToWaitFor"/>). If the box is laid out
/// again, so is all that is in it. If it is not, the cells that wait in it are finished where they are
/// (<see cref="FinishCellsIn"/>), or go on waiting, for a box further out.
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>
    /// Whether this cell has the height of its row, but what is in it is still as it was laid out for that.
    /// </summary>
    internal bool IsUnfinishedCell { get; private set; }

    /// <summary>
    /// Whether cells in this box, a cell itself or an item of a flex container or a grid, wait for its next layout.
    /// </summary>
    private bool _holdsUnfinishedCells;

    /// <summary>
    /// The nearest box, of this one and those it is in, that what is in a cell can wait for: a cell that awaits the height
    /// of its row, or an item that its flex container (<see cref="FindItemLaidOutAgain"/>) or its grid may lay out again
    /// (<see cref="IsLaidOutProvisionally"/>). Null where there is none, or a box on the way has to have its cells finished
    /// (<see cref="FinishesItsCells"/>).
    /// </summary>
    private CssBox? FindBoxToWaitFor()
    {
        CssBox? item = FindItemLaidOutAgain();

        for (CssBox? box = this; box is not null && !box.FinishesItsCells(); box = box.LaidOutIn)
        {
            if (box == item || box.Position != CssConstants.Absolute && box.IsLaidOutProvisionally)
                return box;
        }

        return null;
    }

    /// <summary>
    /// Whether the cells in this box have to be finished with it, and do not wait for a box around it.
    /// </summary>
    /// <remarks>
    /// So they are in a box that is laid out by where the lines of text in its tables are, and not only by how large those
    /// are: one that has its baseline from its first line, and one that cuts its lines into columns or turns them.
    /// </remarks>
    private bool FinishesItsCells() =>
        Display is CssConstants.InlineTable or "inline-flex" or "inline-grid"
        || IsMultiColumn || IsVerticalWritingMode(WritingMode);

    /// <summary>
    /// Whether the cells in this box, which have no box to wait for, are left to the next layout of a box around it all the
    /// same. Then there is one.
    /// </summary>
    /// <remarks>
    /// So they are where nothing goes by how large this layout makes that box. Where something does, they are finished in it:
    /// the line that an inline table is on goes by where the text in the table is, and so does the height of a cell around.
    /// But not in more than <see cref="MostFirstLayouts"/> such layouts in one another.
    /// </remarks>
    private bool LeavesCellsToALaterLayout()
    {
        if ((FindGridLayoutContext().ProvisionalBox ?? ItemLaidOutAgainByAStretch()) is { } box)
        {
            box.HasUnfinishedContent = true;
            return true;
        }

        CssBox? inner = FindBoxLaidOutAgain();
        int count = 0;

        for (CssBox? outer = inner; outer is not null; outer = outer.LaidOutIn?.FindBoxLaidOutAgain())
        {
            if (++count > MostFirstLayouts)
            {
                inner!.NeedsLayoutAtItsHeight = true;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// In how many layouts of boxes that are laid out again, one in the other, cells are finished that cannot wait.
    /// </summary>
    /// <remarks>
    /// In all of them, a nest of inline tables with <c>height: 1px</c> would take twice the work for each table in it, 28,668
    /// boxes for twelve. With two, it is 4,069. What is in fewer is laid out as if there were no limit.
    /// </remarks>
    private const int MostFirstLayouts = 2;

    /// <summary>
    /// The nearest box, of this one and those it is in, that is laid out again, with all that is in it, if it needs that
    /// (<see cref="NeedsLayoutAtItsHeight"/>): a cell that awaits its row, or a flex item. Null where there is none.
    /// </summary>
    private CssBox? FindBoxLaidOutAgain()
    {
        CssBox? item = FindItemLaidOutAgain();

        for (CssBox? box = this; box is not null; box = box.LaidOutIn)
        {
            if (box == item || box._awaitsItsRow)
                return box;
        }

        return null;
    }

    /// <summary>
    /// Finishes the cells that wait for the next layout of this item, which gets none from its
    /// <paramref name="container"/>, or lets them wait for a box around that. It is the counterpart of
    /// <see cref="LayOutWhatWaits"/>.
    /// </summary>
    private void FinishWaitingCells(ILayoutEnvironment g, CssBox container)
    {
        if (!_holdsUnfinishedCells)
            return;

        if (container.IsColumnFlexContainer() && container.IsStretchedByItsRow())
        {
            // The column can lay this item out again then after all.
            container._holdsUnfinishedCells = true;
            return;
        }

        _holdsUnfinishedCells = false;

        if (container.FindBoxToWaitFor() is { } later)
            later._holdsUnfinishedCells = true;
        else if (!container.LeavesCellsToALaterLayout())
            FinishCellsIn(g, waitedFor: this);
    }

    /// <summary>
    /// Finishes the cells in this box that have waited for <paramref name="waitedFor"/>, which the box is or is in, and
    /// returns whether there were any.
    /// </summary>
    /// <remarks>
    /// The boxes around such a cell have been laid out. What is positioned against one of them is placed as in that layout
    /// all the same: before the box has its height, and again once it has.
    /// </remarks>
    private bool FinishCellsIn(ILayoutEnvironment g, CssBox waitedFor)
    {
        bool hasUnfinishedCells = IsUnfinishedCell;
        SizeF size = Size;

        // Nothing in this box waits for that one again.
        _laidOutAgainIn = waitedFor.ParentBox;

        if (IsUnfinishedCell)
        {
            IsUnfinishedCell = false;
            LayOutInItsRow(g);
            AlignContentInItsRow(size.Height - _heightForItsContent);
        }
        else
        {
            if (PlacesAbsposByItsHeight)
                Size = new SizeF(size.Width, 0);

            foreach (CssBox child in Boxes)
                hasUnfinishedCells |= child.FinishCellsIn(g, waitedFor);

            Size = size;
        }

        if (hasUnfinishedCells)
        {
            LayOutAbsposAgainstResolvedHeight(g);

            // The marker of a list item stands on its first line, which can be in one of them.
            CreateListItemBox(g);
        }

        _laidOutAgainIn = null;
        return hasUnfinishedCells;
    }
}
