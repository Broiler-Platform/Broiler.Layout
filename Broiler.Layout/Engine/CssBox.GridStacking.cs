using Broiler.CSS;
using System;
using System.Collections.Generic;
using System.Drawing;


namespace Broiler.Layout.Engine;

internal partial class CssBox : CssBoxProperties, IDisposable
{
    /// <summary>
    /// CSS Grid Level 1 §8.5: When all grid items share the same
    /// grid-row and grid-column (e.g. grid-row: 1; grid-column: 1),
    /// they overlap in the same grid cell.  Reposition them to the
    /// container's content-area top-left so they stack visually with
    /// later items painted on top.
    /// </summary>
    /// <returns><c>true</c> if stacking was applied; <c>false</c>
    /// if items are not all in the same cell.</returns>
    private bool ApplyGridStacking()
    {
        bool allSameCell = true;
        string? firstRow = null, firstCol = null;

        foreach (var child in Boxes)
        {
            if (child.Position == CssConstants.Absolute || child.Position == CssConstants.Fixed)
                continue;

            if (child.Display == CssConstants.None)
                continue;

            var cr = child.PlacedInGrid.GridRow;
            var cc = child.PlacedInGrid.GridColumn;

            // Items without explicit grid placement use auto.
            if (string.IsNullOrEmpty(cr) || cr == "auto" || string.IsNullOrEmpty(cc) || cc == "auto")
            {
                allSameCell = false;
                break;
            }

            if (firstRow == null)
            {
                firstRow = cr;
                firstCol = cc;
            }
            else if (cr != firstRow || cc != firstCol)
            {
                allSameCell = false;
                break;
            }
        }

        if (!allSameCell || firstRow == null)
            return false;

        double cellLeft = Location.X + ActualPaddingLeft + ActualBorderLeftWidth;
        double cellTop = Location.Y + ActualPaddingTop + ActualBorderTopWidth;
        double columnWidth = Size.Width - ActualPaddingLeft - ActualPaddingRight
            - ActualBorderLeftWidth - ActualBorderRightWidth;
        double maxBottom = cellTop;

        foreach (var child in Boxes)
        {
            if (child.Position == CssConstants.Absolute || child.Position == CssConstants.Fixed)
                continue;

            if (child.Display == CssConstants.None)
                continue;

            // CSS Grid Level 1 §6.1: an auto-width grid item with the default
            // (stretch) justify-self fills its column — the same rule the
            // multi-row auto-placement path applies. Same-cell items are still
            // stretched to the container's content width so they paint as the
            // full-width blue bars the check-layout grid reftests expect.
            StretchGridItemToColumnWidth(child, cellLeft, cellTop, columnWidth);
        }

        // If the grid declares explicit rows, size those tracks and place the
        // items in them (heights, block-axis alignment, container height). This
        // runs at the container's final width — unlike the definite-track pass,
        // which the shrink-to-fit measurement invokes at content width — so a
        // stretched-column grid sizes its percentage/fixed rows correctly here.
        // Declines (keeping the plain content-height stacking below) for a
        // none/auto or out-of-scope rows template.
        if (TryApplyStackingRowTracks(cellLeft, cellTop, columnWidth))
            return true;

        foreach (var child in Boxes)
        {
            if (child.Position is not (CssConstants.Absolute or CssConstants.Fixed) && child.Display != CssConstants.None)
                maxBottom = Math.Max(maxBottom, PlaceItemInColumn(child, cellLeft, cellTop, columnWidth));
        }

        ActualBottom = maxBottom + ActualPaddingBottom + ActualBorderBottomWidth;
        return true;
    }

    /// <summary>
    /// Sizes an explicit <c>grid-template-rows</c> for the same-cell stacking
    /// path and re-places every in-flow item within its resolved row track (via
    /// <see cref="PlaceItemInArea"/>, so heights, block-axis alignment and the
    /// stale-inline-rect reset all match the definite-track pass). All items share
    /// one grid line here (the stacking precondition), so a single row band
    /// serves them. Sets the container's block size from the sized tracks and
    /// returns <c>true</c>; returns <c>false</c> to leave plain content-height
    /// stacking in place when the rows template is none/auto or out of scope.
    /// </summary>
    private bool TryApplyStackingRowTracks(double cellLeft, double cellTop, double columnWidth)
    {
        double em = GetEmHeight();
        List<GridTrackSpec>? rowSpecs = ParseTrackList(GridTemplateRows, em);

        if (rowSpecs == null || rowSpecs.Count == 0 || rowSpecs.Count > MaxGridLine)
            return false;

        var (rowStartN, rowSpan) = ParseGridLine(GridRowOfFirstInFlowItem(), rowSpecs.Count);
        int rowStart = rowStartN ?? 0;

        if (rowStart < 0 || rowSpan < 1 || rowStart + rowSpan > MaxGridLine)
            return false;

        // Tallest same-cell item's margin-box height feeds the occupied track's
        // content contribution.
        double contentH = 0;

        foreach (var child in Boxes)
        {
            if (child.Position is CssConstants.Absolute or CssConstants.Fixed || child.Display == CssConstants.None)
                continue;

            double h = (child.ActualBottom - child.Location.Y) + child.ActualMarginTop + child.ActualMarginBottom;

            if (h > contentH)
                contentH = h;
        }

        int rowCount = Math.Max(rowSpecs.Count, rowStart + rowSpan);
        GridTrackSpec implicitRow = ParseSingleImplicitSpec(GridAutoRows, em);
        bool rowDefinite = TryGetDefiniteBlockContentHeight(out double definiteHeight);
        double rowBasis = rowDefinite ? definiteHeight : 0;
        double rowGap = ResolveGridGap(RowGap, rowBasis, em);

        var rowItems = new List<AxisItem> { new(rowStart, rowSpan, contentH, contentH, contentH, contentH) };
        double[]? rowSizes = ResolveTrackSizes(rowSpecs, implicitRow, rowCount,
            rowBasis, rowDefinite, rowGap, rowBasis, rowItems);

        if (rowSizes == null)
            return false;

        // CSS Grid §7.2.1: percentage rows against an indefinite block size are
        // sized as 'auto' for the intrinsic height above, then resolved against
        // that intrinsic height for layout while the container keeps it.
        double intrinsic = SumTrackSizes(rowSizes, rowGap);

        if (!rowDefinite)
            ResolvePercentRowTracksAgainstIntrinsic(rowSpecs, implicitRow, rowSizes, intrinsic);

        double[] rowStartEdge = BuildTrackEdges(rowSizes, rowGap, out double[] rowEndEdge);
        double areaTop = cellTop + rowStartEdge[rowStart];
        double areaBottom = cellTop + rowEndEdge[rowStart + rowSpan - 1];
        double areaHeight = areaBottom - areaTop;

        foreach (var child in Boxes)
        {
            if (child.Position is CssConstants.Absolute or CssConstants.Fixed || child.Display == CssConstants.None)
                continue;

            PlaceItemInArea(child, cellLeft, areaTop, columnWidth, areaHeight);
        }

        // A definite-height grid keeps its specified content height (rows may
        // overflow it or leave trailing space); an indefinite one sizes to the
        // intrinsic (pass-1) row height.
        double gridContentHeight = rowDefinite ? definiteHeight : intrinsic;
        ActualBottom = Location.Y + ActualBorderTopWidth + ActualPaddingTop
            + gridContentHeight + ActualPaddingBottom + ActualBorderBottomWidth;

        return true;
    }

    /// <summary>The <c>grid-row</c> of the first in-flow grid item (all in-flow
    /// items share it on the stacking path, so any one is representative).</summary>
    private string? GridRowOfFirstInFlowItem()
    {
        foreach (var child in Boxes)
        {
            if (child.Position is CssConstants.Absolute or CssConstants.Fixed || child.Display == CssConstants.None)
                continue;

            return child.PlacedInGrid.GridRow;
        }

        return null;
    }

    /// <summary>
    /// CSS Grid Level 1 §6.1 / CSS Box Alignment §6.2: stretch a grid item to
    /// its column's content width when it has an <c>auto</c> used width under the
    /// default (<c>normal</c>/<c>stretch</c>) justify-self. Shared by the
    /// same-cell stacking path and the multi-row auto-placement path so both
    /// fill the column the same way. An item that is laid out in its grid area
    /// has the column for one, and is laid out as wide as that makes it.
    /// </summary>
    private void StretchGridItemToColumnWidth(CssBox child, double columnLeft, double rowTop, double columnWidth)
    {
        bool isAutoWidth = child.Width == CssConstants.Auto || string.IsNullOrEmpty(child.Width);

        if (child.IsLaidOutInItsGridArea)
        {
            child.GridAreaWidth = columnWidth;
            FindItemContentHeight(child, columnLeft, rowTop, columnWidth);
        }
        else if (isAutoWidth && SelfAlignmentStretches(child.JustifySelf, JustifyItems))
        {
            double targetWidth = columnWidth - child.ActualMarginLeft - child.ActualMarginRight;

            if (targetWidth > 0 && Math.Abs(child.Size.Width - targetWidth) > 0.5)
            {
                child.Size = new SizeF((float)targetWidth, child.Size.Height);
                child.ActualRight = child.Location.X + targetWidth;

                // The inline layout path (CreateLineBoxes) recorded per-line-box
                // rectangles the paint walker uses for the item's own
                // background/border; leaving them would paint the item at its
                // pre-stretch inline width. Grid items are blockified, so clear
                // the stale inline rects and let paint fall back to Location+Size.
                child.RectanglesReset();

                // A stretched table grid item is sized to the column width like
                // any other stretched item, but — unlike a block — its cell grid
                // was already shrink-wrapped to content by the table formatting
                // algorithm and does not reflow from a bare Size change. Re-run
                // that algorithm with the filled width made definite so the
                // columns (and their centered cell content) span the column
                // instead of hugging the content (WPT table-grid-item-dynamic-002).
                if ((child.Display == CssConstants.Table || child.Display == CssConstants.InlineTable) && child.LayoutEnvironment != null)
                {
                    string savedWidth = child.SpecifiedWidth;
                    float savedX = child.Location.X, savedY = child.Location.Y;
                    double filledWidth = child.UsesBorderBoxSizing
                        ? targetWidth
                        : Math.Max(0, targetWidth - child.ActualPaddingLeft - child.ActualPaddingRight
                          - child.ActualBorderLeftWidth - child.ActualBorderRightWidth);

                    // Make the filled width definite and re-run the box's own
                    // layout (not just the table algorithm) so the §10.7 min-height
                    // clamp still applies — a bare table-engine call would drop the
                    // table's min-height and collapse it to content height.
                    child.Width = child.StatedWidth(filledWidth).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "px";
                    child.PerformLayout(child.LayoutEnvironment);
                    child.Width = savedWidth;

                    // PerformLayout may reposition the box; the caller offsets it
                    // into its cell next, so restore the pre-relayout origin.
                    child.OffsetLeft(savedX - child.Location.X);
                    child.OffsetTop(savedY - child.Location.Y);
                    child.Size = new SizeF((float)targetWidth, child.Size.Height);
                    child.ActualRight = child.Location.X + targetWidth;
                }
            }
        }
    }

    /// <summary>
    /// Places an item in the grid's one column, by its <c>auto</c> margins or its justify-self, with its margin
    /// box at <paramref name="rowTop"/>. Shared by the same two paths. Returns where the margin box ends.
    /// </summary>
    private double PlaceItemInColumn(CssBox child, double columnLeft, double rowTop, double columnWidth)
    {
        double left = columnLeft + child.ActualMarginLeft + OffsetInAreaWidth(child, columnWidth, child.Size.Width);
        double top = rowTop + child.ActualMarginTop;

        if (child.IsLaidOutInItsGridArea)
            FinishItemLayout(child, left, top, child.Size.Width, child.Size.Height, isDefinite: false);

        MoveItemTo(child, left, top);

        // What the line it was measured on has recorded of where it is painted is another place where that was
        // mirrored, for right-to-left text. An inline box is nowhere else than there: see PlaceItemInArea.
        if (child.Display != CssConstants.Inline)
            child.RectanglesReset();

        return top + child.Size.Height + child.ActualMarginBottom;
    }

    /// <summary>
    /// Called from <see cref="CssLayoutEngine.FlowInlineBlock"/> after
    /// CreateLineBoxes to apply grid stacking or auto-placement for grid
    /// containers that are laid out via the inline-block path.
    /// </summary>
    internal void ApplyGridLayoutAfterInline()
    {
        StartGridItemLayout();

        // Prefer the real track-sizing pass; it declines (returns false) a grid it
        // cannot size, and the single-column approximation below lays that out.
        if (!TryApplyGridTrackLayout())
        {
            if (DescribeApproximatedTemplates(GridTemplateColumns, GridTemplateRows, GridTemplateAreas) is { } templates)
                Diagnostics.LayoutDiagnostics.ReportFallback("grid", templates);

            _gridItemsShareACell = ApplyGridStacking();

            if (!_gridItemsShareACell)
                ApplyGridAutoPlacement();
        }

        RecordGridItemExtents();
    }

    /// <summary>Whether <see cref="ApplyGridStacking"/> last placed this grid's items in one cell.</summary>
    private bool _gridItemsShareACell;

    /// <summary>
    /// How a grid the track-sizing pass declined is described to a host, or <see langword="null"/> when
    /// there is nothing to report: a grid that declares no template is an implicit grid, and for it the
    /// auto-placement below is the layout, not a stand-in for one.
    /// </summary>
    internal static string? DescribeApproximatedTemplates(string? columns, string? rows, string? areas = null)
    {
        static bool Declared(string? template) =>
            !string.IsNullOrWhiteSpace(template)
            && !template.Trim().Equals("none", StringComparison.OrdinalIgnoreCase);

        if (!Declared(columns) && !Declared(rows) && !Declared(areas))
            return null;

        return $"grid-template-columns: {(Declared(columns) ? columns!.Trim() : "none")}; " +
               $"grid-template-rows: {(Declared(rows) ? rows!.Trim() : "none")} " +
               (Declared(areas) ? $"with grid-template-areas: {areas!.Trim()} " : "") +
               "laid out by the stacking/auto-placement approximation, not by track sizing";
    }

    /// <summary>
    /// CSS Grid Level 1: Auto-placement for grid items that are not all
    /// in the same cell.  The inline layout path (CreateLineBoxes) places
    /// grid items as inline-blocks on a single line, if it does not leave
    /// them to be laid out here.  This method puts them into proper grid
    /// rows (one item per row for a single-column grid) and applies
    /// justify-self within the column.
    /// </summary>
    private void ApplyGridAutoPlacement()
    {
        double cellLeft = Location.X + ActualPaddingLeft + ActualBorderLeftWidth;
        double cellTop = Location.Y + ActualPaddingTop + ActualBorderTopWidth;
        double columnWidth = Size.Width - ActualPaddingLeft - ActualPaddingRight
            - ActualBorderLeftWidth - ActualBorderRightWidth;

        double currentY = cellTop;
        
        foreach (var child in Boxes)
        {
            if (child.Position == CssConstants.Absolute || child.Position == CssConstants.Fixed)
                continue;

            if (child.Display == CssConstants.None)
                continue;

            // CSS Grid Level 1 §6.1: Grid items with auto/normal/stretch
            // justify-self and auto width should stretch to fill the column.
            StretchGridItemToColumnWidth(child, cellLeft, currentY, columnWidth);
            currentY = PlaceItemInColumn(child, cellLeft, currentY, columnWidth);
        }

        ActualBottom = currentY + ActualPaddingBottom + ActualBorderBottomWidth;
    }
}
