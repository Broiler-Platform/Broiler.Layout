using Broiler.CSS;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;


namespace Broiler.Layout.Engine;

/// <summary>
/// CSS Grid Level 1 — a bounded, real track-sizing grid layout pass.
///
/// The main renderer approximates <c>display:grid</c> with a single stacked
/// column (see <see cref="ApplyGridStacking"/> / <see cref="ApplyGridAutoPlacement"/>
/// in CssBox.cs). This partial adds a real track-based pass that runs the §8.5
/// grid-item placement algorithm (line-based placement, spanning,
/// <c>grid-auto-flow</c> row/column with sparse/dense packing, implicit tracks) and
/// a bounded §11 track-sizing algorithm covering <c>&lt;length&gt;</c> and
/// <c>&lt;percentage&gt;</c>, alone or in a math function (<c>calc(50% - 1rem)</c>),
/// <c>&lt;flex&gt;</c> (<c>fr</c>), <c>auto</c>,
/// <c>min-content</c>, <c>max-content</c>, <c>minmax()</c>, <c>fit-content()</c>,
/// <c>repeat(&lt;int&gt;, …)</c>, and <c>repeat(auto-fill, &lt;fixed-track-list&gt;)</c>
/// or <c>auto-fit</c> in its place (§7.2.3 repeat-to-fill). The explicit grid, with its
/// named areas and lines, is in CssBox.GridTemplate.cs.
///
/// Intrinsic column sizing draws its content contributions from
/// <see cref="GetMinMaxWidth"/> (a layout-independent measure); intrinsic row
/// sizing lays each item out in its column first and uses the height it has there
/// (see <see cref="IsLaidOutInItsGridArea"/>). Of an item that is measured on the grid's
/// lines instead, as an image is, it uses the height it had there, and declines
/// (falls back to the approximation) when a narrowed column would have reflowed that,
/// so it never sizes a row from a stale measurement. Negative grid lines
/// (e.g. <c>grid-column: -2</c>) resolve against the explicit track count.
/// Anything still out of scope (functions such as <c>calc()</c> in a track list, or
/// <c>masonry</c>) makes the pass decline, confining the new behaviour to grids it
/// can size correctly.
/// </summary>
internal partial class CssBox
{
    /// <summary>Resolved placement of one grid item, 0-indexed, end-exclusive.</summary>
    private struct GridPlacement
    {
        public CssBox Item;
        public int? RowStart;   // null = auto
        public int RowSpan;
        public int? ColStart;   // null = auto
        public int ColSpan;
        public int PlacedRow;
        public int PlacedCol;
    }

    // Upper bound on any resolved grid line index / span or implicit track count.
    // Grids past this are declined (fall back to the approximation) so a
    // pathological placement — e.g. grid-row: 100000 — cannot allocate huge track
    // arrays or spin the placement search. Real content stays well under this.
    private const int MaxGridLine = 1000;

    /// <summary>The kind of a single (min or max) track sizing function.
    /// <c>FitContent</c> is only ever a track's <em>max</em> (its min is auto):
    /// <c>fit-content(L)</c> = <c>max(min-content, min(L, max-content))</c>.</summary>
    private enum GridSizeKind { Fixed, Percent, Fr, Auto, MinContent, MaxContent, FitContent }

    /// <summary>One side (min or max) of a track sizing function.</summary>
    private readonly struct GridSize(CssBox.GridSizeKind kind, double value = 0, bool valueIsPercent = false,
        Func<double, double>? calculation = null)
    {
        public readonly GridSizeKind Kind = kind;
        public readonly double Value = value; // px for Fixed, flex factor for Fr, limit for FitContent; else 0
        public readonly bool ValueIsPercent = valueIsPercent; // FitContent only: the limit is a percentage magnitude

        /// <summary>
        /// For a percentage in a math function, as in <c>calc(50% - 1rem)</c>, the pixels that comes to for
        /// the basis of the percentage. <see cref="Value"/> is 0 then.
        /// </summary>
        public readonly Func<double, double>? Calculation = calculation;

        /// <summary>The pixels that a percentage comes to, alone or in a function.</summary>
        public double PercentageOf(double basis) => Calculation?.Invoke(basis) ?? basis * Value / 100.0;

        public bool IsIntrinsic => Kind is GridSizeKind.Auto or GridSizeKind.MinContent
            or GridSizeKind.MaxContent or GridSizeKind.FitContent;
    }

    /// <summary>A track's <c>minmax(min, max)</c> sizing function.</summary>
    private readonly struct GridTrackSpec(CssBox.GridSize min, CssBox.GridSize max)
    {
        public readonly GridSize Min = min;
        public readonly GridSize Max = max;
    }

    /// <summary>
    /// One grid item's span and content contributions along one axis. <c>Minimum</c> is what it asks of a
    /// track with an <c>auto</c> minimum (CSS Grid §6.6), which an item that scrolls its content, or has a
    /// <c>min-width</c> or <c>min-height</c>, lets become smaller than its content; and
    /// <c>MinimumAcrossFlexible</c> what it asks of several, one of which is flexible.
    /// </summary>
    private readonly struct AxisItem(
        int start, int span, double minimum, double minimumAcrossFlexible, double minContent, double maxContent)
    {
        public readonly int Start = start;
        public readonly int Span = span;
        public readonly double Minimum = minimum;
        public readonly double MinimumAcrossFlexible = minimumAcrossFlexible;
        public readonly double MinContent = minContent;
        public readonly double MaxContent = maxContent;
    }

    /// <summary>
    /// Runs the real track-sizing grid pass. Returns <c>true</c> when it laid the
    /// container out (caller must not run the approximation), <c>false</c> to
    /// decline (unsupported track syntax, no in-flow items, or a
    /// row measurement that a narrowed column would have invalidated).
    /// </summary>
    private bool TryApplyGridTrackLayout()
    {
        _gridTrackLayoutApplied = false;
        GridBaselineItem = null;

        // A grid can have no width, as a flex item in which everything is empty, or a subgrid whose
        // parent's auto columns collapsed to 0. It still sizes its rows and places its items in them.
        double contentWidth = Math.Max(0, Size.Width - ActualPaddingLeft - ActualPaddingRight
            - ActualBorderLeftWidth - ActualBorderRightWidth);

        // CSS Grid Level 2 §7.3 (subgrid): an axis whose template is `subgrid`
        // takes its tracks from the parent grid over the item's spanned area. The
        // parent's track pass resolves and records those sizes (SubgridColumn/RowSizes)
        // and re-runs this layout; until then the axis is unresolved and the pass
        // declines, falling back to the approximation.
        bool colSubgrid = SubgridColumnSizes != null && StartsWithSubgrid(GridTemplateColumns);
        bool rowSubgrid = SubgridRowSizes != null && StartsWithSubgrid(GridTemplateRows);
        bool anySubgrid = colSubgrid || rowSubgrid;

        // CSS Grid Level 2 §7.3: an axis that declares `subgrid` but has no
        // inherited tracks yet (SubgridColumn/RowSizes still null) is unresolved —
        // either this box has no grid to subgrid onto (a true orphan) or its parent
        // grid has not recorded the inherited sizes yet. For THIS pass the axis
        // computes to `none` and the box lays out as a standalone grid: crucially
        // its *other*, non-subgridded axis (e.g. `grid-auto-rows` on a column
        // subgrid) still sizes correctly, so the grid gets its proper block size
        // instead of collapsing. A true orphan keeps this result; a real subgrid is
        // re-run by its parent's LayoutSubgridItem once the inherited sizes exist,
        // which replaces this standalone layout with the true subgridded one.
        //
        // Unflagged browsers reach this for the subgridded children of a
        // `display: grid-lanes` container: the (unsupported) grid-lanes display is
        // dropped to block, so the child grids have no grid parent and their
        // `grid-template-columns: subgrid …` falls back this way — including the
        // nested `subgrid > subgrid` case — matching the Chromium reference for the
        // WPT css-grid/grid-lanes grid-subgridded-to-grid-lanes suite.
        bool colOrphanSubgrid = SubgridColumnSizes == null && StartsWithSubgrid(GridTemplateColumns);
        bool rowOrphanSubgrid = SubgridRowSizes == null && StartsWithSubgrid(GridTemplateRows);
        bool anyOrphanSubgrid = colOrphanSubgrid || rowOrphanSubgrid;

        // Available content-box sizes and gaps for resolving repeat(auto-fill, …)
        // track counts (CSS Grid §7.2.3.1). The inline size is the container's
        // already-clamped used content width; the block size is a definite height
        // (or a definite min-height when the height is indefinite), else 0 → one
        // repetition. Gaps enter the repeat-to-fill count, so resolve them here.
        double autoRepeatColGap = ResolveGridGap(ColumnGap, contentWidth);
        double autoRepeatBlock = ComputeAutoRepeatBlockSize(out bool autoRepeatBlockFromMin);
        double autoRepeatRowGap = ResolveGridGap(RowGap, autoRepeatBlock);

        // Parse both axes' explicit track lists into sizing functions. A null list
        // (none/empty or an out-of-scope token) declines the whole pass; an orphan
        // subgrid axis contributes no explicit tracks (its `subgrid` computed to none).
        // A repeat(auto-fill, …) or repeat(auto-fit, …) template is expanded to a concrete track list here.
        AutoRepeat colRepeat = default, rowRepeat = default;

        List<GridTrackSpec>? colSpecs = colSubgrid ? FixedTrackSpecs(SubgridColumnSizes)
            : colOrphanSubgrid ? []
            : ParseTrackListMaybeAutoRepeat(GridTemplateColumns, contentWidth, autoRepeatColGap, out colRepeat);

        List<GridTrackSpec>? rowSpecs = rowSubgrid ? FixedTrackSpecs(SubgridRowSizes)
            : rowOrphanSubgrid ? []
            : ParseTrackListMaybeAutoRepeat(GridTemplateRows, autoRepeatBlock, autoRepeatRowGap, out rowRepeat, autoRepeatBlockFromMin);

        // When one axis is a resolved subgrid (or an orphan subgrid resolved to
        // none), the other axis may legitimately be implicit-only (e.g. a column
        // subgrid with `grid-auto-rows`): treat a none/empty track list there as
        // zero explicit tracks so the placed items generate implicit tracks, rather
        // than declining.
        if (anySubgrid || anyOrphanSubgrid)
        {
            if (colSpecs == null && IsNoneOrEmptyTemplate(GridTemplateColumns)) colSpecs = [];
            if (rowSpecs == null && IsNoneOrEmptyTemplate(GridTemplateRows)) rowSpecs = [];

            // A bare `auto` template is one explicit auto-sized track, but
            // ParseTrackList lumps it in with `none` (returns null so the general
            // path declines to the approximation). For a subgrid/standalone grid,
            // keep it as a real auto track so a nested item taller than the implicit
            // grid-auto-* size grows the track instead of the pass declining — the
            // `grid-lanes > .subgrid { grid-template-rows: auto }` outer grids that
            // wrap a taller inner subgrid (WPT grid-subgridded-to-grid-lanes) need this.
            if (colSpecs == null && IsBareAutoTemplate(GridTemplateColumns))
                colSpecs = [AutoTrackSpec];

            if (rowSpecs == null && IsBareAutoTemplate(GridTemplateRows))
                rowSpecs = [AutoTrackSpec];
        }

        // An axis with no explicit template (`none`/empty) but a `grid-auto-*`
        // sizing function is implicit-only: its tracks come entirely from
        // auto-placement (§7.5). Treat the empty template as zero explicit tracks
        // so the placed items generate implicit tracks, rather than declining the
        // whole pass — this is the common `display:grid` + `grid-auto-columns/rows`
        // shape (the css-grid alignment suite, whose grids omit templates), which
        // the approximation renders collapsed. An *unsupported* token (subgrid,
        // fit-content, …) still parses to null and declines below.
        // A bare `auto` template names one track like those, and its grid is taken on the same terms.
        bool colImplicitOnly = colSpecs == null && (colSpecs = ImplicitAxisSpecs(GridTemplateColumns)) != null;
        bool rowImplicitOnly = rowSpecs == null && (rowSpecs = ImplicitAxisSpecs(GridTemplateRows)) != null;

        if (colSpecs == null || rowSpecs == null)
            return false;

        // The implicit-only (`none` template + grid-auto-*) path is a newly enabled
        // takeover from the baseline-aware cross-axis approximation, so it declines
        // for the two shapes this bounded pass sizes worse than that approximation:
        //   • baseline self-alignment (`align-self: baseline`, `justify-items: last
        //     baseline`, …) synthesizes a shared baseline across a column/row
        //     (CSS Align §9) this pass does not compute — it would fall to start;
        //   • an item whose used block size the pass cannot trust from a single
        //     measurement — a replaced or form-control item — where sizing
        //     an auto row from the measured height collapses or mis-stretches the
        //     item. One laid out in its area (IsLaidOutInItsGridArea) has the height
        //     it has there: a flex or grid container was among those declined, and a
        //     table, and a `1fr 1fr` grid holding one was laid out as a single column.
        // Grids with an explicit template on the affected axis keep going through
        // this pass exactly as before; only the implicit-only takeover is gated.

        // Implicit tracks (grid-auto-columns/rows); default 'auto'.
        GridTrackSpec implicitCol = ParseSingleImplicitSpec(GridAutoColumns);
        GridTrackSpec implicitRow = ParseSingleImplicitSpec(GridAutoRows);

        var colNames = ParseLineNames(GridTemplateColumns, colRepeat.Repetitions);
        var rowNames = ParseLineNames(GridTemplateRows, rowRepeat.Repetitions);

        bool hasAreas = AddNamedAreas(colSpecs, implicitCol, colNames, rowSpecs, implicitRow, rowNames);

        // The item-shape half of that gate exists to protect a track whose size
        // comes from an item's measurement. When every track on both axes is a
        // definite fixed length — templates and `grid-auto-*` alike — no
        // measurement reaches a track at all, so no item shape can mis-size one and
        // the gate has nothing left to protect. Declining anyway is what left an
        // `inline-grid { grid-auto-columns: 15px; grid-auto-rows: 8px }` holding a
        // nested grid to the approximation, which ignores the child's
        // `grid-column: 3 / span 4` and stretches it across the whole container
        // (WPT css-grid/subgrid/repeat-auto-fill-002/-003/-004). The baseline half
        // stays unconditional: a shared baseline shifts items *within* a row, which
        // fixed tracks do not make safe.
        // Neither half holds for a grid with named areas, or with as many tracks as fit: one
        // column would lose all that it is for, and is worse whatever its items are.
        if ((colImplicitOnly || rowImplicitOnly) && !hasAreas && colRepeat.Tracks == 0 && rowRepeat.Tracks == 0
            && !ImplicitAxesAreInScope(colSpecs, implicitCol, rowSpecs, implicitRow))
            return false;

        // Implicit tracks are allowed to carry the whole axis for a subgrid, an
        // orphan subgrid, or an implicit-only (`none` template + grid-auto-*) axis;
        // the placed items below generate them. Any other empty axis is degenerate
        // and declines to the approximation.
        bool implicitTracksAllowed = anySubgrid || anyOrphanSubgrid || colImplicitOnly || rowImplicitOnly;

        if (colSpecs.Count == 0 && rowSpecs.Count == 0 && !anyOrphanSubgrid && !(colImplicitOnly && rowImplicitOnly))
            return false;

        if (!implicitTracksAllowed && (colSpecs.Count == 0 || rowSpecs.Count == 0))
            return false;

        if (colSpecs.Count > MaxGridLine || rowSpecs.Count > MaxGridLine)
            return false;

        // Collect in-flow grid items in document order. Absolutely-positioned
        // children are gathered separately: they take no part in track sizing or
        // auto-placement, but when the grid container is their containing block
        // (i.e. it is positioned) their grid area forms their containing block
        // (CSS Grid §9), which the abspos pass below resolves once tracks exist.
        bool gridIsAbsposContainingBlock = IsPositioned;

        int explicitCols = colSpecs.Count, explicitRows = rowSpecs.Count;

        if (!TryCollectGridPlacements(explicitCols, explicitRows, colNames, rowNames,
                gridIsAbsposContainingBlock, out var placements, out List<CssBox>? absposItems))
            return false;

        // A grid with no in-flow items has the tracks of its explicit grid, and is as
        // tall as those; with no rows there, the pass declines to the approximation. It
        // must not when the grid carries absolutely-positioned children, though: their
        // grid areas are their containing blocks (CSS Grid §9), and those areas come
        // from the explicit template, which sizes perfectly well with nothing placed in
        // it. Declining here left every abspos child of an item-less grid resolving
        // against the container's padding box instead — the whole of
        // css-grid/abspos/grid-sizing-positioned-items-001, whose eight grids hold
        // nothing but abspos children.
        if (placements.Count == 0 && absposItems == null && explicitRows == 0)
            return false;

        if (!TryPlaceGridItems(placements, explicitCols, explicitRows,
                out int explicitColStart, out int explicitRowStart, out int colCount, out int rowCount))
            return false;

        if (placements.Count > 0)
            GridBaselineItem = placements.MinBy(static p => (p.PlacedRow, p.PlacedCol)).Item;

        int[]? colLinesLeft = CollapseEmptyTracks(colRepeat, placements, areColumns: true, explicitColStart, colSpecs, ref colCount);
        int[]? rowLinesLeft = CollapseEmptyTracks(rowRepeat, placements, areColumns: false, explicitRowStart, rowSpecs, ref rowCount);

        // A subgridded axis adopts the parent grid's gutter (CSS Grid L2 §7.3).
        double colGap = colSubgrid && SubgridColumnGap.HasValue
            ? SubgridColumnGap.Value
            : ResolveGridGap(ColumnGap, contentWidth);

        // ── Column axis (inline) ── content contributions are layout-independent.
        var colItems = new List<AxisItem>(placements.Count);
        foreach (var p in placements)
        {
            // Laid out as a block of the whole grid, the item had its side margins solved for that,
            // but its containing block is its grid area (CSS Grid §6.2): see PlaceItemInArea.
            p.Item.SetSolvedSideMargins(null, null);

            // A percentage margin refers to the area these size, and counts for nothing in it. Until then, an item has the area
            // of the last layout of the page. One that has been laid out on the lines has its padding by that, too, which
            // UseGridAreaAsPercentageBasis goes from, and so it keeps that.
            double? lastArea = p.Item.GridAreaWidth;
            p.Item.GridAreaWidth = 0;
            colItems.Add(ColumnContribution(p));

            if (!p.Item.IsLaidOutInItsGridArea && !p.Item.IsCanvasItem(out _))
                p.Item.GridAreaWidth = lastArea;
        }

        // CSS Grid §11.7: the default (normal) / explicit stretch content
        // distribution grows auto tracks to fill the container; a packing/spacing
        // justify-content leaves them at content size and positions them instead.
        bool stretchCols = IsStretchContentDistribution(JustifyContent);
        double[]? colSizes = ResolveTrackSizes(colSpecs, implicitCol, colCount,
            contentWidth, definite: true, colGap, contentWidth, colItems, stretchCols,
            explicitStart: explicitColStart);

        if (colSizes == null)
            return false;

        _hasColumns = true;

        // CSS Writing Modes §3: an `rtl` inline (column) axis runs right→left, so a
        // cell's physical x mirrors within the content box. Mirroring the resolved
        // (LTR) column edges also flips justify-content start↔end correctly, but for
        // `left` and `right`, which are where they are.
        bool rtl = string.Equals(Direction, "rtl", StringComparison.OrdinalIgnoreCase);
        string justifyContent = !rtl ? JustifyContent : JustifyContent?.Trim().ToLowerInvariant() switch
        {
            "left" => "end",
            "right" => "start",
            _ => JustifyContent!,
        };
        double[] colStartEdge = BuildTrackEdgesAligned(colSizes, colGap, contentWidth, justifyContent, out double[] colEndEdge);
        double contentLeft = Location.X + ActualBorderLeftWidth + ActualPaddingLeft;
        double contentTop = Location.Y + ActualBorderTopWidth + ActualPaddingTop;

        double AreaLeft(GridPlacement p) => rtl
            ? contentLeft + contentWidth - colEndEdge[p.PlacedCol + p.ColSpan - 1]
            : contentLeft + colStartEdge[p.PlacedCol];

        // Over several columns, that is with the space that `justify-content` puts between them. The rows were sized without
        // it: a heading over two 20px columns 200px apart broke after every word, and its row was as tall as that made it.
        double AreaWidth(GridPlacement p) => colEndEdge[p.PlacedCol + p.ColSpan - 1] - colStartEdge[p.PlacedCol];

        // ── Row axis (block) ── heights are width-dependent, so only trust a
        // measured height when the item's final column width did not shrink it
        // below its max-content (which would have reflowed the content taller).
        // The row axis is definite when 'height' is a length, or a percentage of a
        // definite height, or 'top' and 'bottom' make it one. Derive the definite
        // content-box height straight from those declarations — Size.Height at this
        // point may be a measurement, not the specified height — so it can drive
        // fr/percentage rows. An indefinite height must not.
        bool rowDefinite = TryGetDefiniteBlockContentHeight(out double definiteHeight) || rowSubgrid;
        double rowBasis = rowDefinite ? definiteHeight : 0;
        double rowGap = rowSubgrid && SubgridRowGap.HasValue
            ? SubgridRowGap.Value
            : ResolveGridGap(RowGap, rowBasis);

        foreach (var p in placements)
        {
            if (p.Item.IsLaidOutInItsGridArea)
                continue;

            double colWidth = AreaWidth(p);

            // The item's grid area is its containing block from here on, and its percentage
            // margins and padding refer to the area's width, the padding counted into what follows.
            UseGridAreaAsPercentageBasis(p.Item, colWidth);

            if (p.Item.TrySizeCanvasItem(colWidth) || p.Item.TrySizeByContentInArea(colWidth))
                continue;

            GridItemInlineContribution(p.Item, out _, out double maxW);

            double marginX = p.Item.ActualMarginLeft + p.Item.ActualMarginRight;
            // The item was measured at the container width; if its resolved column
            // area is narrower than that max-content width, its measured height is
            // stale — decline any content-based row sizing rather than guess, and
            // before any other item is laid out in its area, which the approximation
            // would only do again. An empty box has nothing that could reflow, and a
            // table with limits is laid out again at the width that it has there.
            if (GridItemHeightFollowsItsWidth(p.Item) && !(p.Item.IsHorizontalTable && p.Item.HasWidthLimits)
                && RowNeedsMeasuredHeight(rowSpecs, implicitRow, p.PlacedRow - explicitRowStart, p.RowSpan, rowDefinite)
                && colWidth + 0.5 < maxW + marginX)
                return false;
        }

        var rowItems = new List<AxisItem>(placements.Count);

        // How tall each row is by the items found so far, which has the next item where it will be unless
        // the rows are stretched, or items span them.
        var rowHeights = new double[rowCount];

        for (int t = 0; t < rowCount; t++)
        {
            int e = t - explicitRowStart;
            var least = e >= 0 && e < rowSpecs.Count ? rowSpecs[e].Min : implicitRow.Min;
            rowHeights[t] = least.Kind == GridSizeKind.Fixed ? least.Value : 0;
        }

        foreach (var p in placements)
        {
            double colWidth = AreaWidth(p);

            if (p.Item.IsLaidOutInItsGridArea)
            {
                p.Item.GridAreaWidth = colWidth;
                p.Item.GridAreaHeight = double.NaN;

                // Rows with sizes of their own take nothing from the item. It is laid out once, then, as
                // tall as they make it: see PlaceItemInArea.
                if (!RowNeedsMeasuredHeight(rowSpecs, implicitRow, p.PlacedRow - explicitRowStart, p.RowSpan, rowDefinite))
                    continue;

                double rowTop = contentTop + p.PlacedRow * rowGap;
                for (int t = 0; t < p.PlacedRow; t++)
                    rowTop += rowHeights[t];

                FindItemContentHeight(p.Item, AreaLeft(p), rowTop, colWidth);
            }
            else
            {
                // Its content was laid out at the width it was measured at; an item that takes its
                // area's width is laid out again at it before its height sizes the rows.
                RelayoutItemAtAreaWidth(p.Item, colWidth);
                TakeHeightWithoutItsArea(p.Item);
            }

            double marginY = p.Item.ActualMarginTop + p.Item.ActualMarginBottom;

            // CSS Grid L2 §7.3: a row-subgrid item spanning several of this grid's
            // rows contributes its *own* per-track content sizes to those rows, not
            // one lumped height distributed equally. Without this a subgrid over
            // auto rows flattens differently-sized rows to the average (e.g. the
            // row-subgrid-grid-gap reftest's 30/50/30 rows collapsed to
            // 36.6/36.6/36.6). Expand into one AxisItem per spanned row when the
            // subgrid's children resolve cleanly; otherwise fall through to the
            // single lumped item below.
            if (p.RowSpan > 1
                && StartsWithSubgrid(p.Item.GridTemplateRows)
                && TryGetSubgridRowContributions(p.Item, p.RowSpan) is { } perRow)
            {
                double perRowMargin = marginY / p.RowSpan;

                for (int t = 0; t < p.RowSpan; t++)
                {
                    double th = perRow[t] + perRowMargin;
                    if (th < 0) th = 0;
                    rowItems.Add(new AxisItem(p.PlacedRow + t, 1, th, th, th, th));
                }

                continue;
            }

            // A replaced item with a definite block-size records its height on its
            // image word (measured through the container line box), leaving the box
            // ActualBottom at 0; trust the definite block-size for the row instead
            // of that stale zero (WPT css-grid/nested-grid-item-block-size-001).
            double replacedH = GridReplacedItemDefiniteBorderBoxHeight(p.Item);
            double h = (replacedH > 0 ? replacedH : p.Item.ActualBottom - p.Item.Location.Y) + marginY;

            if (h < 0) h = 0;
            if (p.RowSpan == 1) rowHeights[p.PlacedRow] = Math.Max(rowHeights[p.PlacedRow], h);
            rowItems.Add(RowContribution(p, h, marginY));
        }

        bool hasHeight = rowDefinite;

        if (SizeRows(rowSpecs, implicitRow, rowCount, explicitRowStart, rowItems, ref rowDefinite, ref definiteHeight,
                ref rowGap, out double intrinsicRowHeight, out double[] rowStartEdge, out double[] rowEndEdge) is not { } rowSizes)
            return false;

        if (rowDefinite && !hasHeight)
            HeightBeforeItsRowsFlexed = ToBorderBoxHeight(intrinsicRowHeight);

        // CSS Grid §12.1: the columns are sized once more where the rows give an item another width to ask for.
        if (FindImageWidthsInTheRows(placements, colItems, rowStartEdge, rowEndEdge)
            && ResolveTrackSizes(colSpecs, implicitCol, colCount, contentWidth, definite: true, colGap, contentWidth, colItems,
                stretchCols, explicitStart: explicitColStart) is { } sizesInTheRows)
        {
            colSizes = sizesInTheRows;
            colStartEdge = BuildTrackEdgesAligned(colSizes, colGap, contentWidth, justifyContent, out colEndEdge);

            foreach (var p in placements)
            {
                if (p.Item.IsLaidOutInItsGridArea)
                    p.Item.GridAreaWidth = AreaWidth(p);
                else
                    UseGridAreaAsPercentageBasis(p.Item, AreaWidth(p));
            }
        }

        foreach (var p in placements)
        {
            double areaTop = contentTop + rowStartEdge[p.PlacedRow];
            double areaBottom = contentTop + rowEndEdge[p.PlacedRow + p.RowSpan - 1];

            PlaceItemInArea(p.Item, AreaLeft(p), areaTop, AreaWidth(p), areaBottom - areaTop);

            // CSS Grid L2 §7.3: a subgrid item, now sized to its grid area, takes
            // its tracks in the subgridded axis from this grid's tracks over the
            // spanned range and lays its own items into them.
            LayoutSubgridItem(p, colSizes, rowSizes, colGap, rowGap);
        }

        // CSS Box Alignment §9: baseline self-alignment. Items in a row that ask
        // for align-self:baseline share a baseline — each is shifted in the block
        // axis so its first baseline sits on the group's shared (max) baseline.
        AlignGridRowBaselines(placements);

        // The grid's block size is that of its row tracks, with the space that align-content puts
        // between them, but not before or after. Every grid-template-rows track contributes even when
        // unoccupied, so a 4-track template with items in only the first 3 rows still sizes to all four.
        double gridHeight = rowSizes.Length > 0 ? rowEndEdge[^1] - rowStartEdge[0] : 0;

        // §7.2.1: an indefinite-height grid keeps its intrinsic block size even
        // after percentage rows resolved against it, whether they leave trailing
        // space then or reach out of the grid.
        if (!rowDefinite)
            gridHeight = intrinsicRowHeight;
        else if (TryGetContentHeightOfItsRatio(out _))
            gridHeight = definiteHeight;

        double borderBoxHeight = ActualPaddingTop + ActualPaddingBottom
            + ActualBorderTopWidth + ActualBorderBottomWidth + gridHeight;

        ActualBottom = Location.Y + borderBoxHeight;
        ActualRight = CalculateActualRight();
        Size = new SizeF(Size.Width, (float)borderBoxHeight);

        // The absolutely positioned children are laid out in their areas once the grid has its height
        // (LayOutAbsposAgainstResolvedHeight), which can be another than its rows make up.
        if (absposItems != null)
            FindAbsposGridLines(absposItems,
                new GridAxisPositions(colStartEdge, colEndEdge, colSizes.Length, colGap, colLinesLeft),
                new GridAxisPositions(rowStartEdge, rowEndEdge, rowSizes.Length, rowGap, rowLinesLeft),
                explicitCols, explicitRows, explicitColStart, explicitRowStart, colNames, rowNames, rtl);

        _gridTrackLayoutApplied = true;
        return true;
    }

    /// <summary>
    /// Sizes the rows of this grid by <paramref name="rowItems"/>, what the items ask of them, and finds where each of them
    /// starts and ends. Returns null where the pass declines them.
    /// </summary>
    /// <param name="rowDefinite">Whether the grid has a height, <paramref name="definiteHeight"/>, to size them in. It has one
    /// after this, too, if they share what its <c>min-height</c> or <c>max-height</c> holds it to.</param>
    /// <param name="intrinsicRowHeight">How tall they are together by their items.</param>
    private double[]? SizeRows(List<GridTrackSpec> rowSpecs, GridTrackSpec implicitRow, int rowCount, int explicitRowStart,
        List<AxisItem> rowItems, ref bool rowDefinite, ref double definiteHeight, ref double rowGap,
        out double intrinsicRowHeight, out double[] rowStartEdge, out double[] rowEndEdge)
    {
        (intrinsicRowHeight, rowStartEdge, rowEndEdge) = (0, [], []);

        bool stretchRows = IsStretchContentDistribution(AlignContent);
        double rowBasis = rowDefinite ? definiteHeight : 0;
        double[]? rowSizes = ResolveTrackSizes(rowSpecs, implicitRow, rowCount,
            rowBasis, rowDefinite, rowGap, rowBasis, rowItems, stretchRows,
            explicitStart: explicitRowStart);

        if (rowSizes == null)
            return null;

        // CSS Grid §7.2.1: percentage rows against an indefinite block size are
        // sized as 'auto' above (definite=false), producing the grid's intrinsic
        // block size; they are then resolved against that intrinsic height for
        // layout while the container keeps the intrinsic height (so a shrunken
        // percentage row leaves trailing space rather than collapsing the grid).
        // Mirrors the same-cell stacking path (TryApplyStackingRowTracks). For a
        // grid with no percentage rows this is a no-op and intrinsicRowHeight
        // equals the plain track sum, so non-percentage grids are unaffected.
        intrinsicRowHeight = SumTrackSizes(rowSizes, rowGap);

        // An aspect ratio gives a grid a height to size its rows in, but the grid is as tall as they are where that is
        // more, and what depends on its height is sized again then.
        if (GrowsWithItsRows(intrinsicRowHeight, ref definiteHeight))
        {
            double grownGap = ResolveGridGap(RowGap, definiteHeight);

            if (ResolveTrackSizes(rowSpecs, implicitRow, rowCount, definiteHeight, definite: true, grownGap, definiteHeight,
                    rowItems, stretchRows, explicitStart: explicitRowStart) is { } grownSizes)
            {
                (rowSizes, rowGap) = (grownSizes, grownGap);
            }
        }

        // CSS Grid §11.7, §11.8: the height that `min-height` gives a grid whose rows make up less is there for
        // them to share, as one that is specified is. A `max-height` holds flexible rows back, and no others.
        // Where the text is vertical, the rows are side by side, and `min-width` and `max-width` do.
        if (!rowDefinite)
        {
            double edges = ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth;
            double held = ToContentBoxBounds(ResolveBlockSizeBounds(), edges).Clamp(intrinsicRowHeight);

            if (Math.Abs(held - intrinsicRowHeight) > 0.01
                && (held > intrinsicRowHeight || implicitRow.Max.Kind == GridSizeKind.Fr
                    || rowSpecs.Exists(spec => spec.Max.Kind == GridSizeKind.Fr))
                && ResolveTrackSizes(rowSpecs, implicitRow, rowCount, held, definite: true, rowGap, held, rowItems,
                    stretchRows, explicitStart: explicitRowStart) is { } heldSizes)
            {
                (rowSizes, rowDefinite, definiteHeight) = (heldSizes, true, held);
            }
        }

        if (!rowDefinite)
            ResolvePercentRowTracksAgainstIntrinsic(rowSpecs, implicitRow, rowSizes, intrinsicRowHeight);

        // CSS Box Alignment §5 (content distribution): when the tracks do not
        // fill the container along an axis, justify-content (inline) / align-content
        // (block) positions or spaces them within the leftover room. The block axis
        // only has leftover room when the container's block size is definite — or,
        // for an indefinite height, when a percentage row shrank below the locked
        // intrinsic height above.
        double rowContainerSize = rowDefinite ? definiteHeight : intrinsicRowHeight;
        rowStartEdge = BuildTrackEdgesAligned(rowSizes, rowGap, rowContainerSize, AlignContent, out rowEndEdge);
        return rowSizes;
    }

    /// <summary>
    /// How tall this grid's border box was in its last layout before its rows shared what its <c>min-height</c> or
    /// <c>max-height</c> holds it to, or null where they share nothing like that.
    /// </summary>
    internal double? HeightBeforeItsRowsFlexed { get; set; }

    /// <summary>
    /// The item whose baseline this grid's is (CSS Grid §10.6): the first in the first of its rows that has any, wherever it is
    /// in the document. Null before the track pass has placed the items, and where it declines.
    /// </summary>
    internal CssBox? GridBaselineItem { get; private set; }

    /// <summary>
    /// Whether the track pass has sized the columns of this grid in the layout in progress. An item fills its area then, also one
    /// that is 0px wide. Where the pass declines a grid that is 0px wide, so is the one column that stands for all of its own,
    /// and the items are as wide as they need instead.
    /// </summary>
    private bool _hasColumns;

    /// <summary>Set once the definite-track pass has positioned this grid's items,
    /// so the flex/grid cross-axis approximation does not re-align them.</summary>
    private bool _gridTrackLayoutApplied;

    /// <summary>
    /// Makes the width of <paramref name="item"/>'s grid area, <paramref name="areaWidth"/>, the
    /// width its percentage margins and padding refer to, and moves and grows what it was measured
    /// with by the change in its padding.
    /// </summary>
    /// <remarks>
    /// CSS Grid §6.2: a grid item's containing block is its grid area, which is known once the
    /// grid's columns are sized. The item is measured before that, as wide as its content, and its
    /// percentages referred to its own width then: an empty item with <c>padding-top: 50%</c> had
    /// none, the rows were sized without it, and the item, stretched to a 100px column afterwards,
    /// was as tall as its row where browsers make it 50px. So the height the rows are sized from
    /// grows by the growth of the item's padding at its top and bottom, the item's content moves by
    /// the growth at its top and left, where it would have been laid out with the area's padding, and
    /// an item that keeps its own width grows by the growth at its left and right.
    /// </remarks>
    private static void UseGridAreaAsPercentageBasis(CssBox item, double areaWidth)
    {
        double top = item.ActualPaddingTop, right = item.ActualPaddingRight;
        double bottom = item.ActualPaddingBottom, left = item.ActualPaddingLeft;

        item.GridAreaWidth = areaWidth;

        double growTop = item.ActualPaddingTop - top, growRight = item.ActualPaddingRight - right;
        double growBottom = item.ActualPaddingBottom - bottom, growLeft = item.ActualPaddingLeft - left;

        if (Math.Abs(growTop) < 0.01 && Math.Abs(growRight) < 0.01
            && Math.Abs(growBottom) < 0.01 && Math.Abs(growLeft) < 0.01)
            return;

        // OffsetLeft and OffsetTop move the item with its content; only the content moves here.
        var location = item.Location;
        item.OffsetLeft(growLeft);
        item.OffsetTop(growTop);
        item.Location = location;

        item.Size = new SizeF(
            (float)(item.Size.Width + growLeft + growRight),
            (float)(item.Size.Height + growTop + growBottom));
    }

    /// <summary>
    /// An item's inline-axis content contribution (min-content, max-content) for
    /// track sizing. A percentage width resolves against the track being sized, so
    /// it contributes its content size (as if <c>auto</c>) rather than the resolved
    /// percentage; a width of its own is the item's border box by its
    /// <c>box-sizing</c>, and any other uses the standard measure. All are held to
    /// the item's limits (<see cref="HoldContributions"/>).
    /// </summary>
    private static void GridItemInlineContribution(CssBox item, out double min, out double max)
    {
        if (item.TryMeasureCanvasItem(out min, out max))
            return;

        string w = item.Width;
        if (IsPercentage(w) && item.TryGetWidthByItsHeight(out min))
            max = min;
        else if (!string.IsNullOrEmpty(w) && w.EndsWith('%'))
            item.GetContentMinMaxWidth(out min, out max);
        else if (item.IsSizedByItsGridArea && !item.IsTable && IsLength(w))
        {
            max = item.ResolveSpecifiedWidthToBorderBox(item.ParseLengthWithLineHeight(w, 0));
            min = item.LeastBorderBoxWidth(max);
        }
        else
            item.GetMinMaxWidth(out min, out max);

        if (item.IsLaidOutOnItsSide || item.IsHorizontalTable || item.TellsItsSizeByAttributes)
        {
            item.HoldContributions(ref min, ref max);

            // As for an image, below.
            if (w == "max-content" && item.IsHorizontalTable)
                min = max;

            return;
        }

        if (!item.IsSizedByItsGridArea)
            return;

        if (w == "min-content" && !item.HasNaturalWidth)
            max = min;

        double least = IsLength(w) ? 0 : item.LeastWidthInItsRow(min);
        item.HoldContributions(ref min, ref max);
        (min, max) = (Math.Max(min, least), Math.Max(max, least));

        // Browsers let an image with `max-content` for its width be no narrower than that, whatever its `max-width` is.
        if (w == "max-content" || CssLayoutEngine.BlockLevelImageOf(item)?.Width == "max-content")
            min = max;

        static bool IsLength(string size) => IsSizeConstraintLength(size) && !IsPercentageWidth(size);
    }

    /// <summary>What <paramref name="placement"/>'s item asks of the columns it is in, its margins included.</summary>
    private static AxisItem ColumnContribution(GridPlacement placement)
    {
        var item = placement.Item;
        GridItemInlineContribution(item, out double min, out double max);
        double margins = item.ActualMarginLeft + item.ActualMarginRight;

        return new AxisItem(placement.PlacedCol, placement.ColSpan,
            GridItemMinimumWidth(item, min, acrossFlexible: false) + margins,
            GridItemMinimumWidth(item, min, acrossFlexible: true) + margins,
            min + margins, max + margins);
    }

    /// <summary>
    /// What <paramref name="placement"/>'s item, <paramref name="height"/> tall with its <paramref name="margins"/>, asks of the
    /// rows it is in.
    /// </summary>
    private static AxisItem RowContribution(GridPlacement placement, double height, double margins) =>
        new(placement.PlacedRow, placement.RowSpan,
            GridItemMinimumHeight(placement.Item, height, margins, acrossFlexible: false),
            GridItemMinimumHeight(placement.Item, height, margins, acrossFlexible: true), height, height);

    /// <summary>The image that <paramref name="item"/> is, if its height or a limit of that is a percentage of its rows.</summary>
    private static CssBoxImage? ImageWithAPercentageOfItsRows(CssBox item) =>
        CssLayoutEngine.BlockLevelImageOf(item) is { IsInVerticalText: false } image && HasAPercentageForItsHeight(image) ? image : null;

    /// <summary>
    /// Finds how wide the images are whose heights, or limits of those, are percentages of their rows, now that these are
    /// sized, and puts that in <paramref name="contributions"/>, what the items ask of their columns. Returns whether any is of
    /// another width than before.
    /// </summary>
    /// <remarks>
    /// Boxes that hold such images can be of another width, too, and so can those whose aspect ratios make widths of their
    /// heights. They would have to be measured and laid out again for it.
    /// </remarks>
    private bool FindImageWidthsInTheRows(
        List<GridPlacement> placements, List<AxisItem> contributions, double[] rowStartEdge, double[] rowEndEdge)
    {
        bool isAnyOther = false;

        for (int i = 0; i < placements.Count; i++)
        {
            var p = placements[i];

            if (ImageWithAPercentageOfItsRows(p.Item) is not { } image)
                continue;

            p.Item.GridAreaHeight = rowEndEdge[p.PlacedRow + p.RowSpan - 1] - rowStartEdge[p.PlacedRow];

            double width = image.ToBorderBoxWidth(image.ContentWidthWithoutPercentages()) + SideMarginsWithoutPercentages(image);
            var before = contributions[i];

            if (Math.Abs(width - before.MaxContent) < 0.01)
                continue;

            contributions[i] = new AxisItem(before.Start, before.Span, Math.Min(before.Minimum, width),
                Math.Min(before.MinimumAcrossFlexible, width),
                before.MinContent < before.MaxContent ? Math.Min(before.MinContent, width) : width, width);
            isAnyOther = true;
        }

        return isAnyOther;
    }

    /// <summary>
    /// <see cref="FindImageWidthsInTheRows"/> while the grid is measured by its content, if that takes no layout: where there
    /// are images alone in the rows that are as tall as their items, or items with nothing in them.
    /// </summary>
    /// <remarks>
    /// Elsewhere an image counts as wide as it is without the percentage. The columns can turn out narrower than the grid then.
    /// </remarks>
    private void FindImageWidthsWithoutALayout(List<GridPlacement> placements, List<AxisItem> contributions,
        List<GridTrackSpec> rowSpecs, GridTrackSpec implicitRow, int rowCount, int explicitRowStart)
    {
        if (!placements.Exists(static placement => ImageWithAPercentageOfItsRows(placement.Item) is not null))
            return;

        bool rowDefinite = TryGetDefiniteBlockContentHeight(out double definiteHeight);
        double rowGap = ResolveGridGap(RowGap, rowDefinite ? definiteHeight : 0);
        var rowItems = new List<AxisItem>(placements.Count);

        foreach (var p in placements)
        {
            if (!RowNeedsMeasuredHeight(rowSpecs, implicitRow, p.PlacedRow - explicitRowStart, p.RowSpan, rowDefinite))
                continue;

            double? height = CssLayoutEngine.BlockLevelImageOf(p.Item) is { IsInVerticalText: false } image
                ? image.ToBorderBoxHeight(image.ContentHeightWithoutPercentages()) + image.ActualMarginTop + image.ActualMarginBottom
                : HeightWithoutItsArea(p.Item);

            if (height is not { } known)
                return;

            double margins = p.Item.ActualMarginTop + p.Item.ActualMarginBottom;
            rowItems.Add(RowContribution(p, Math.Max(0, known + margins), margins));
        }

        if (SizeRows(rowSpecs, implicitRow, rowCount, explicitRowStart, rowItems, ref rowDefinite, ref definiteHeight, ref rowGap,
                out _, out double[] rowStartEdge, out double[] rowEndEdge) is not null)
            FindImageWidthsInTheRows(placements, contributions, rowStartEdge, rowEndEdge);
    }

    /// <summary>
    /// The least width <paramref name="item"/> asks of tracks with an <c>auto</c> minimum (CSS Grid §6.6): of
    /// an item whose width goes by its area, as an <c>auto</c> one, a percentage and <c>fit-content</c> do, its
    /// <c>min-width</c>, or nothing beyond its padding and border where it scrolls its content or spans several
    /// tracks and one of them is flexible, and of any other <paramref name="minContent"/>.
    /// </summary>
    private static double GridItemMinimumWidth(CssBox item, double minContent, bool acrossFlexible)
    {
        if (!item.IsSizedByItsGridArea && !item.IsCanvasItem(out _) || HasWidthOfItsOwn(item))
            return minContent;

        double margins = 0;

        // The block around an image has none of the image's widths, unless they come with `auto` margins
        // (CssLayoutEngine.WrappedImageOf).
        if (CssLayoutEngine.BlockLevelImageOf(item) is { IsInVerticalText: false } image)
        {
            margins = SideMarginsWithoutPercentages(image);
            item = image;
        }

        string minWidth = item.FrameMinWidth;

        if (HasWidthOfItsOwn(item) || IsSizeByContent(minWidth))
            return minContent;

        // The border box of a table has its borders and padding, too, but its own layout sees to that.
        if (item.IsMinWidthOnThePageSpecified && !string.IsNullOrEmpty(minWidth) && minWidth != CssConstants.Auto)
            return margins + Math.Max(item.ToBorderBoxWidth(0), item.ResolveSpecifiedWidthToBorderBox(item.ResolveMinWidthLength(0)));

        return acrossFlexible || IsScrolled(item.OverflowX)
            ? margins + item.ActualPaddingLeft + item.ActualPaddingRight + item.ActualBorderLeftWidth + item.ActualBorderRightWidth
            : minContent;

        static bool HasWidthOfItsOwn(CssBox box) =>
            !string.IsNullOrEmpty(box.Width) && box.Width != CssConstants.Auto && !IsPercentageWidth(box.Width)
            && ContentSizeOf(box.Width) != ContentSize.Fit;
    }

    /// <summary>
    /// The side margins of <paramref name="image"/>, which are not those of the block around it. A percentage in them counts for
    /// nothing in the columns, as in those of any other item.
    /// </summary>
    private static double SideMarginsWithoutPercentages(CssBoxImage image) =>
        (IsPercentage(image.MarginLeft) ? 0 : image.ActualMarginLeft) + (IsPercentage(image.MarginRight) ? 0 : image.ActualMarginRight);

    /// <summary>
    /// The least height <paramref name="item"/> asks of tracks with an <c>auto</c> minimum, its margins
    /// <paramref name="margins"/> included, as <see cref="GridItemMinimumWidth"/> has it for the width.
    /// </summary>
    private static double GridItemMinimumHeight(CssBox item, double content, double margins, bool acrossFlexible)
    {
        if (!item.IsSizedByItsGridArea && !item.TellsItsSizeByAttributes)
            return content;

        // The block around an image has none of the image's heights (CssLayoutEngine.WrappedImageOf).
        if (CssLayoutEngine.BlockLevelImageOf(item) is { IsInVerticalText: false } image)
        {
            margins += image.ActualMarginTop + image.ActualMarginBottom;
            item = image;
        }

        if (!string.IsNullOrEmpty(item.Height) && item.Height != CssConstants.Auto && !item.Height.Contains('%')
                && ContentSizeOf(item.Height) != ContentSize.Fit
            || IsIntrinsicSizingHeightKeyword(item.MinHeightOnThePage))
            return content;

        bool hasMinimum = item.IsMinHeightOnThePageSpecified && !IsAutoSize(item.MinHeightOnThePage);

        if (!hasMinimum && !acrossFlexible && !IsScrolled(item.OverflowY))
            return content;

        double edges = item.ActualPaddingTop + item.ActualPaddingBottom + item.ActualBorderTopWidth + item.ActualBorderBottomWidth;
        double minimum = hasMinimum ? item.ToContentBoxBounds(item.ResolveBlockSizeBounds(percentBasis: 0), edges).Min : 0;

        return Math.Min(content, Math.Max(0, minimum + edges + margins));
    }

    /// <summary>
    /// Whether <paramref name="item"/> can be of another height at another width: whether it holds anything,
    /// or has an aspect ratio. Vertical text is as high as its lines are long, at any width.
    /// </summary>
    private static bool GridItemHeightFollowsItsWidth(CssBox item) =>
        !item.IsLaidOutOnItsSide
        && (item.Boxes.Count > 0 || item.Words.Count > 0 || item.IsReplaced || TryParseAspectRatio(item.AspectRatio, out _));

    /// <summary>
    /// CSS Grid §4 + §8.3: collects this container's in-flow children as grid
    /// placements in order-modified document order, resolving each one's <c>grid-row</c>/
    /// <c>grid-column</c> against the two explicit track counts. Absolutely-
    /// positioned children take no part in track sizing or auto-placement and come
    /// back separately in <paramref name="absposItems"/> — only when
    /// <paramref name="collectAbspos"/> says this container is their containing
    /// block, in which case their grid areas are resolved once tracks exist
    /// (§9). Returns <c>false</c> for an implausibly large placement, which
    /// declines the caller's whole pass.
    /// </summary>
    private bool TryCollectGridPlacements(int explicitCols, int explicitRows,
        IReadOnlyDictionary<string, List<int>> colNames, IReadOnlyDictionary<string, List<int>> rowNames,
        bool collectAbspos, out List<GridPlacement> placements, out List<CssBox>? absposItems)
    {
        placements = [];
        absposItems = null;

        // A grid that is as wide as its content is measured before its first layout sorts its items by `order`, and was as wide
        // then as the columns that they would make without it. Few grids have an item with one.
        IEnumerable<CssBox> children = Boxes.Exists(static child => child.Order != "0")
            ? Boxes.OrderBy(static child => ParseOrder(child.Order))
            : Boxes;

        foreach (var child in children)
        {
            if (child.Display == CssConstants.None)
                continue;

            // CSS Grid §4: every in-flow child becomes a grid item, EXCEPT a
            // contiguous run of collapsible white space that is not contained in
            // a non-anonymous box — such an anonymous box "is not rendered (just
            // as if it were display:none)" and must not occupy a track. Broiler's
            // box tree keeps the inter-item white space between block-level grid
            // items as anonymous whitespace-only boxes; left in, each auto-places
            // into its own phantom track and inflates the grid (e.g. the
            // grid-lanes subgrid reftests gained spurious rows).
            if (IsCollapsibleWhitespaceItem(child))
                continue;

            if (child.Position == CssConstants.Absolute || child.Position == CssConstants.Fixed)
            {
                if (collectAbspos)
                    (absposItems ??= []).Add(child);

                continue;
            }

            var placed = child.PlacedInGrid;
            var (rowStart, rowSpan) = ParseGridLine(placed.GridRow, explicitRows, rowNames);
            var (colStart, colSpan) = ParseGridLine(placed.GridColumn, explicitCols, colNames);

            // Decline rather than lay out an implausibly large grid. A negative
            // start references a leading implicit track (normalised by
            // TryPlaceGridItems), so bound its magnitude too.
            if (rowSpan > MaxGridLine || colSpan > MaxGridLine
                || Math.Abs(rowStart ?? 0) > MaxGridLine || Math.Abs(colStart ?? 0) > MaxGridLine)
                return false;

            placements.Add(new GridPlacement
            {
                Item = child,
                RowStart = rowStart,
                RowSpan = rowSpan,
                ColStart = colStart,
                ColSpan = colSpan,
            });
        }

        return true;
    }

    /// <summary>
    /// CSS Grid §8.3 + §8.5: normalises leading implicit tracks, runs
    /// auto-placement over <paramref name="placements"/>, and reports the track
    /// count each axis ends up with (explicit template plus any implicit tracks the
    /// placement generated) together with the index the explicit tracks start at.
    /// Returns <c>false</c> for a grid this bounded pass declines to lay out.
    /// </summary>
    private bool TryPlaceGridItems(List<GridPlacement> placements, int explicitCols, int explicitRows,
        out int explicitColStart, out int explicitRowStart, out int colCount, out int rowCount)
    {
        colCount = 0;
        rowCount = 0;

        // CSS Grid §8.3: a definite line that resolves before the explicit grid
        // (a negative index here) references a *leading* implicit track. Normalise
        // by shifting every placement right/down so the leftmost/topmost referenced
        // line is index 0; the explicit grid then begins at explicitColStart /
        // explicitRowStart. leading == 0 for every grid without a before-grid line,
        // so those are byte-identical to before. Auto-placement starts at the first
        // line of the implicit grid (§8.5), and so in the leading tracks.
        int minCol = 0, minRow = 0;

        foreach (var p in placements)
        {
            if (p.ColStart.HasValue) minCol = Math.Min(minCol, p.ColStart.Value);
            if (p.RowStart.HasValue) minRow = Math.Min(minRow, p.RowStart.Value);
        }

        explicitColStart = -minCol;
        explicitRowStart = -minRow;

        if (explicitColStart > 0 || explicitRowStart > 0)
        {
            for (int i = 0; i < placements.Count; i++)
            {
                var p = placements[i];
                p.ColStart += explicitColStart;
                p.RowStart += explicitRowStart;
                placements[i] = p;
            }
        }

        bool flowRow = (GridAutoFlow ?? "row").IndexOf("column", StringComparison.OrdinalIgnoreCase) < 0;
        bool dense = (GridAutoFlow ?? "").Contains("dense", StringComparison.OrdinalIgnoreCase);

        PlaceItems(placements, explicitCols + explicitColStart, explicitRows + explicitRowStart, flowRow, dense);

        // Track counts after placement, including any implicit tracks.
        int maxColEnd = 0, maxRowEnd = 0;
        foreach (var p in placements)
        {
            maxColEnd = Math.Max(maxColEnd, p.PlacedCol + p.ColSpan);
            maxRowEnd = Math.Max(maxRowEnd, p.PlacedRow + p.RowSpan);
        }

        if (maxColEnd > MaxGridLine || maxRowEnd > MaxGridLine)
            return false;

        // The explicit tracks occupy [explicitColStart, explicitColStart+count); any
        // leading implicit tracks precede them, so the axis is at least that wide. One
        // without explicit tracks has those that the items are in, and no others.
        colCount = explicitCols > 0 ? Math.Max(maxColEnd, explicitColStart + explicitCols) : maxColEnd;
        rowCount = explicitRows > 0 ? Math.Max(maxRowEnd, explicitRowStart + explicitRows) : maxRowEnd;

        return true;
    }

    /// <summary>
    /// §8.5 grid item placement: resolves each item's final (row, column) origin.
    /// Works in generic (major, minor) coordinates so a single body serves both
    /// <c>grid-auto-flow: row</c> (major = row, minor = column) and
    /// <c>column</c> (major = column, minor = row).
    /// </summary>
    private static void PlaceItems(List<GridPlacement> items, int explicitCols, int explicitRows, bool flowRow, bool dense)
    {
        // Map (row, col) <-> (major, minor) for the active flow direction.
        int MajorStart(GridPlacement p) => (flowRow ? p.RowStart : p.ColStart) ?? -1;
        bool MajorAuto(GridPlacement p) => (flowRow ? p.RowStart : p.ColStart) == null;
        bool MinorAuto(GridPlacement p) => (flowRow ? p.ColStart : p.RowStart) == null;
        int MinorStart(GridPlacement p) => (flowRow ? p.ColStart : p.RowStart) ?? -1;
        int MajorSpan(GridPlacement p) => flowRow ? p.RowSpan : p.ColSpan;
        int MinorSpan(GridPlacement p) => flowRow ? p.ColSpan : p.RowSpan;

        var occupied = new HashSet<long>();
        long Key(int row, int col) => ((long)row << 20) ^ (uint)col;

        bool Fits(int major, int minor, int majorSpan, int minorSpan)
        {
            if (major < 0 || minor < 0)
                return false;

            for (int a = 0; a < majorSpan; a++)
            {
                for (int i = 0; i < minorSpan; i++)
                {
                    int row = flowRow ? major + a : minor + i;
                    int col = flowRow ? minor + i : major + a;

                    if (occupied.Contains(Key(row, col)))
                        return false;
                }
            }

            return true;
        }

        void Mark(int major, int minor, int majorSpan, int minorSpan)
        {
            for (int a = 0; a < majorSpan; a++)
            {
                for (int i = 0; i < minorSpan; i++)
                {
                    int row = flowRow ? major + a : minor + i;
                    int col = flowRow ? minor + i : major + a;
                    occupied.Add(Key(row, col));
                }
            }
        }

        void Commit(int index, int major, int minor)
        {
            var p = items[index];

            p.PlacedRow = flowRow ? major : minor;
            p.PlacedCol = flowRow ? minor : major;

            items[index] = p;
            Mark(major, minor, MajorSpan(p), MinorSpan(p));
        }

        // The number of tracks along the minor (fixed) axis. Extended by any
        // definite placement or auto span that reaches past the explicit grid.
        int minorCount = flowRow ? explicitCols : explicitRows;
        for (int i = 0; i < items.Count; i++)
        {
            var p = items[i];

            if (!MinorAuto(p))
                minorCount = Math.Max(minorCount, MinorStart(p) + MinorSpan(p));

            minorCount = Math.Max(minorCount, MinorSpan(p));
        }

        if (minorCount < 1) minorCount = 1;

        // Phase 1 — items definite in both axes.
        for (int i = 0; i < items.Count; i++)
        {
            var p = items[i];
            if (!MajorAuto(p) && !MinorAuto(p))
                Commit(i, MajorStart(p), MinorStart(p));
        }

        // Phase 2 — items locked to a major line (definite major, auto minor).
        int p2CursorMajor = -1, p2CursorMinor = 0;
        for (int i = 0; i < items.Count; i++)
        {
            var p = items[i];

            if (MajorAuto(p) || !MinorAuto(p))
                continue;

            int major = MajorStart(p);
            int minor;

            if (dense)
            {
                minor = 0;
            }
            else
            {
                if (p2CursorMajor != major) { p2CursorMajor = major; p2CursorMinor = 0; }
                minor = p2CursorMinor;
            }

            while (!Fits(major, minor, MajorSpan(p), MinorSpan(p)))
                minor++;

            Commit(i, major, minor);

            if (!dense) p2CursorMinor = minor + MinorSpan(p);

            // Past the last track, it adds those it is in for all that follow (§8.5 step 3).
            minorCount = Math.Max(minorCount, minor + MinorSpan(p));
        }

        // Phase 4 — remaining items (auto major), in document order, sharing one
        // auto-placement cursor.
        int cursorMajor = 0, cursorMinor = 0;

        for (int i = 0; i < items.Count; i++)
        {
            var p = items[i];
            if (!MajorAuto(p))
                continue;

            if (dense) { cursorMajor = 0; cursorMinor = 0; }

            if (!MinorAuto(p))
            {
                // Definite minor, auto major: move the cursor to the item's minor
                // line — if that means moving backwards along the minor axis, the
                // cursor has wrapped, so advance the major line (§8.5 step 4). Then
                // walk the major axis forward until the item fits.
                int minor = MinorStart(p);
                if (!dense && minor < cursorMinor)
                    cursorMajor++;

                cursorMinor = minor;

                int major = cursorMajor;
                while (!Fits(major, minor, MajorSpan(p), MinorSpan(p)))
                    major++;

                Commit(i, major, minor);
                cursorMajor = major; // cursorMinor already equals the item's minor
            }
            else
            {
                // Auto in both axes: advance along the minor axis, wrapping to the
                // next major line when the item would overflow the minor track count.
                int major = cursorMajor, minor = cursorMinor;
                while (true)
                {
                    if (minor + MinorSpan(p) > minorCount)
                    {
                        minor = 0;
                        major++;
                        continue;
                    }

                    if (Fits(major, minor, MajorSpan(p), MinorSpan(p)))
                        break;

                    minor++;
                }

                Commit(i, major, minor);
                if (!dense) { cursorMajor = major; cursorMinor = minor + MinorSpan(p); }
            }
        }
    }

    /// <summary>
    /// Sizes and positions one grid item within its resolved grid area. A
    /// stretched item fills the area (minus its margins); any other keeps its own
    /// size and is aligned in the area. Empty items — the common check-layout
    /// case — carry no content to reflow, so the border box is set directly
    /// (mirroring <see cref="ApplyGridAutoPlacement"/>). One with content is laid
    /// out at that size first (<see cref="FinishItemLayout"/>), if it has not been.
    /// </summary>
    private void PlaceItemInArea(CssBox item, double areaLeft, double areaTop, double areaWidth, double areaHeight)
    {
        // CSS Box Alignment §4.3 / CSS Grid §6.1: an auto-sized grid item fills its
        // area only under the (default) stretch self-alignment. A positional or
        // baseline align-self/justify-self (self-start, center, baseline, …) keeps
        // the item at its content size and positions it in the area instead — a
        // `stretch` size always fills it, and a percentage is one of it, regardless.
        bool heightFills = ItemFillsAreaHeight(item);
        bool isLaidOutHere = item.IsLaidOutInItsGridArea;
        item.TrySizeCanvasItem(areaWidth, areaHeight);
        item.GridAreaHeight = areaHeight;

        // Rows with sizes of their own did not ask for its height, and an image can have another in its area.
        if (isLaidOutHere && (!heightFills || item.HasCaptionsBesideItsLimits)
            && !FindImageHeightInItsArea(item, areaLeft, areaTop, areaWidth) && item._gridItemLayout!.ContentHeight == null)
        {
            FindItemContentHeight(item, areaLeft, areaTop, areaWidth);
        }

        double newWidth = ItemWidthInArea(item, areaWidth);
        // A replaced item with a definite block-size measured its height onto its
        // image word, so item.Size.Height is a stale 0 here; use the definite
        // block-size (column-independent) rather than filling or keeping the zero.
        double replacedDefiniteH = GridReplacedItemDefiniteBorderBoxHeight(item);
        double newHeight = replacedDefiniteH > 0 ? replacedDefiniteH : ItemHeightInArea(item, areaHeight);

        // The lines of vertical text are as long as the item is high, and break again where its area makes it lower.
        if (item.IsLaidOutOnItsSide && item.HasTurnedLimits() && item.Boxes.Count > 0 && newHeight < item.Size.Height - 0.5)
        {
            RelayoutItem(item, ItemFillsAreaWidth(item) ? newWidth : null, newHeight);
            newWidth = ItemWidthInArea(item, areaWidth);
        }

        // CSS Sizing 4 §4: an item whose inline axis is not stretched has an *auto* inline
        // size, so a preferred aspect ratio takes it from the block size the area just gave
        // it. Ordinary boxes only ever transfer width→height, because their auto width fills
        // the containing block and so is known first; a non-stretching justify-self is the
        // case where that is not true and the transfer has to run the other way. Without it
        // the item kept the width it had filled its containing block with and the ratio never
        // applied at all — WPT css-grid/alignment/grid-item-aspect-ratio-justify-self-001 asks
        // for 16×32 in a 24×32 area and got 24×32.
        if (replacedDefiniteH <= 0 && ItemWidthFollowsItsHeight(item, newHeight, areaHeight)
            && item.TryResolveAspectRatioInlineWidth(newHeight, out double ratioWidth, onThePage: true))
        {
            newWidth = HasHeightGivenInItsArea(item) ? item.AtLeastAsWideAsItsContent(ratioWidth, areaWidth) : ratioWidth;
        }

        double targetLeft = areaLeft + item.ActualMarginLeft + OffsetInAreaWidth(item, areaWidth, newWidth);
        double targetTop = areaTop + item.ActualMarginTop + OffsetInAreaHeight(item, areaHeight, newHeight);

        if (isLaidOutHere)
        {
            FinishItemLayout(item, targetLeft, targetTop, newWidth, newHeight,
                isDefinite: heightFills || item.Height.Contains('%')
                    || item.HasAreaSizeByRatio && !item.TryGetContentHeightOfItsRatio(out _));

            // The cells of a table can need more than the area has.
            if (item.IsTable && item._gridItemLayout!.IsLaidOut)
            {
                (newWidth, newHeight) = (Math.Max(newWidth, item.Size.Width), Math.Max(newHeight, item.Size.Height));
                targetLeft = areaLeft + item.ActualMarginLeft + OffsetInAreaWidth(item, areaWidth, newWidth);
                targetTop = areaTop + item.ActualMarginTop + OffsetInAreaHeight(item, areaHeight, newHeight);
            }
        }
        else
        {
            // That leaves it where it would be as a block of the grid.
            RelayoutItemThatSizesItsOwnChildren(item, newWidth, newHeight);
        }

        // What is in it has been laid out in the height it has without such a limit (HoldItemToItsLimits). Where nothing in it goes
        // by that, the item was not laid out again, and is still to be held.
        if (item.HasHeightLimitsByContent && item.IsSizedByItsGridArea)
        {
            newHeight = HoldItemToItsLimits(item, newHeight, areaHeight, byContent: true);
            targetTop = areaTop + item.ActualMarginTop + OffsetInAreaHeight(item, areaHeight, newHeight);
        }

        MoveItemTo(item, targetLeft, targetTop);

        double heightBefore = item.Size.Height;
        item.Size = new SizeF((float)newWidth, (float)newHeight);
        item.ActualRight = item.Location.X + newWidth;
        item.ActualBottom = item.Location.Y + newHeight;

        // When the grid container was laid out through the inline path
        // (ContainsInlinesOnly → CreateLineBoxes), each item div acquired a
        // per-line-box entry in its Rectangles map sized to the inline-block it
        // was measured as (typically the full container width/height). That map
        // is what the paint walker uses for the item's own background/border
        // (Fragment.InlineRects), so leaving it in place would paint the item at
        // its pre-grid inline size even though we just resized the border box.
        // Grid items are blockified (CSS Grid §4), so their background is always a
        // single border box — clear the stale inline rects and let paint fall
        // back to Location+Size.
        item.RectanglesReset();

        // What its bottom edge places went by the height its content gave it.
        if (isLaidOutHere && item._gridItemLayout!.IsLaidOut && Math.Abs(newHeight - heightBefore) > 0.5)
            item.LayOutAbsposAgainstResolvedHeight(LayoutEnvironment);
    }

    /// <summary>
    /// Lays an item out again once the grid has given it its area, when what is inside it depends
    /// on the size it was given.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A grid item is measured before its track is sized and resized afterwards, which is fine for
    /// a block — its content sits at the block-start either way. It is not fine for a flex
    /// container: its line's cross size, and so how far its own items stretch, is decided from its
    /// height, and at measure time that height was still auto. Resizing the box alone leaves a
    /// container that is the right size holding items sized for the wrong one — visibly, items that
    /// are zero-tall inside a strip that is a hundred pixels tall.
    /// </para>
    /// <para>
    /// This is the shape half of WPT's own reference files: <c>css-page/margin-boxes</c> states the
    /// margin ring as a grid of flex strips, and 26 of its 36 references rendered blank because of
    /// it. The item is laid out against the size it now has by stating that size as its
    /// <c>width</c>/<c>height</c> for the pass — the same device the flex row path uses to lay an
    /// item out at its resolved width.
    /// </para>
    /// </remarks>
    private void RelayoutItemThatSizesItsOwnChildren(CssBox item, double borderBoxWidth, double borderBoxHeight)
    {
        // Only flex containers: nothing else in the box tree reads its own used height while laying
        // its children out, so for anything else this pass would cost a layout and change nothing.
        // The width, which a block's children do read, is the item's already: see
        // RelayoutItemAtAreaWidth.
        if (item.Display is not ("flex" or "inline-flex"))
            return;

        if (borderBoxWidth <= 0 || borderBoxHeight <= 0 || item.Boxes.Count == 0)
            return;

        RelayoutItem(item, borderBoxWidth, borderBoxHeight);
    }

    /// <summary>
    /// Lays an item that takes its grid area's width out again at that width, before the rows are
    /// sized from its height.
    /// </summary>
    /// <remarks>
    /// The grid measures an item before it sizes its tracks, as wide as the item's content, and the
    /// item's content was laid out at that width. Resized to its area afterwards, the item kept it:
    /// in a 200px column, a block holding a word with a background of its own was 9.6px wide, the
    /// word's width, where browsers make it fill the item; a child with <c>width: 50%</c> was half
    /// the word; a child with <c>padding-top: 56.25%</c>, the intrinsic-ratio pattern of responsive
    /// embeds, had no height, and the row was sized without it. Laid out again at its area's width,
    /// the item's content takes the width it will have, and its height, which the rows are sized
    /// from, is the one that width gives. An item with vertical text has its height already, which is how long
    /// its lines are, and as a block of the grid they would be as long as that is wide.
    /// </remarks>
    private void RelayoutItemAtAreaWidth(CssBox item, double areaWidth)
    {
        double borderBoxWidth = areaWidth - item.ActualMarginLeft - item.ActualMarginRight;

        if (item.IsHorizontalTable)
            borderBoxWidth = TableWidthInArea(item, areaWidth);
        else if (!ItemFillsAreaWidth(item))
            borderBoxWidth = HoldToStretch(item, item.Size.Width, borderBoxWidth, isWidth: true);

        if (borderBoxWidth <= 0 || item.Boxes.Count == 0
            || Math.Abs(borderBoxWidth - item.Size.Width) < 0.5
            || StartsWithSubgrid(item.GridTemplateColumns) || StartsWithSubgrid(item.GridTemplateRows))
            return;

        RelayoutItem(item, borderBoxWidth, item.IsLaidOutOnItsSide ? item.Size.Height : null);
    }

    /// <summary>
    /// <paramref name="size"/>, the width or the height of an item's border box, held to
    /// <paramref name="filled"/>, the one that fills its area with its margins, where the item's minimum or
    /// maximum is <c>stretch</c>.
    /// </summary>
    private static double HoldToStretch(CssBox item, double size, double filled, bool isWidth)
    {
        // In a grid with vertical text, its height is laid out as a width.
        var (minimum, maximum) = isWidth != item.HasLimitsTurnedWithItsContainer
            ? (item.SpecifiedMinWidth, item.SpecifiedMaxWidth) : (item.SpecifiedMinHeight, item.SpecifiedMaxHeight);

        if (IsStretch(maximum) && size > filled || IsStretch(minimum) && size < filled)
            return Math.Max(0, filled);

        return size;
    }

    /// <summary>
    /// Lays <paramref name="item"/> out at the given border-box width and height, where they are
    /// given, by stating them as its <c>width</c> and <c>height</c> for the pass. Without one, it
    /// has the one it declares or its content gives it. An item that <see cref="LayOutItem"/> gives no place is left
    /// where block layout puts it, for the caller to move into its area.
    /// </summary>
    private void RelayoutItem(CssBox item, double? borderBoxWidth, double? borderBoxHeight)
    {
        if (LayoutEnvironment is not { } environment)
            return;

        var stated = item.StatedSizes;
        string minWidth = item.SpecifiedMinWidth, maxWidth = item.SpecifiedMaxWidth;
        string minHeight = item.SpecifiedMinHeight, maxHeight = item.SpecifiedMaxHeight;
        bool isOfItsArea = item.IsLaidOutInItsGridArea || item.IsEmptyInItsGridArea;
        bool hasPercentageLimits = isOfItsArea
            && (minWidth.Contains('%') || maxWidth.Contains('%') || minHeight.Contains('%') || maxHeight.Contains('%'));

        // The width it is laid out with is stated within both of its limits, so where one of them goes, the other goes with
        // it: a minimum of 30px would not win over a maximum of 20px. In a grid with vertical text, that width is its height.
        bool turned = item.HasTurnedLimits();
        bool hasPercentageOfTheWidth = turned
            ? minHeight.Contains('%') || maxHeight.Contains('%')
            : minWidth.Contains('%') || maxWidth.Contains('%');

        if (borderBoxWidth is { } width)
            item.StateBorderBoxWidth(width);

        if (borderBoxHeight is { } height)
        {
            item.StateBorderBoxHeight(height);
        }
        else if (isOfItsArea && item.HeightOnThePage.Contains('%'))
        {
            // It refers to the area's height, which is not known yet, and not to the grid's.
            item.StateHeight(CssConstants.Auto);
        }

        // Nor do its limits refer to the grid's size. The width, and a height that is given, are held to them.
        if (hasPercentageLimits)
        {
            bool IsOff(string limit, bool isOfTheWidth) => limit.Contains('%') || isOfTheWidth && hasPercentageOfTheWidth;

            if (IsOff(minWidth, !turned)) item.MinWidth = "0";
            if (IsOff(maxWidth, !turned)) item.MaxWidth = "none";
            if (IsOff(minHeight, turned)) item.MinHeight = "0";
            if (IsOff(maxHeight, turned)) item.MaxHeight = "none";
        }

        // The pass can have the item where it does not stay, and everything it touches there is
        // recorded in the document's running extent — so the extent is snapshotted across it. The
        // item's real geometry is the grid's to report, once every item is placed: see
        // RecordGridItemExtents.
        var documentExtent = environment.ActualSize;

        try
        {
            item.PerformLayout(environment);
        }
        finally
        {
            item.StatedSizes = stated;

            if (hasPercentageLimits)
            {
                (item.MinWidth, item.MaxWidth) = (minWidth, maxWidth);
                (item.MinHeight, item.MaxHeight) = (minHeight, maxHeight);
            }

            environment.ActualSize = documentExtent;
        }

        // Its side margins were solved for the whole grid, and its containing block is its area.
        item.SetSolvedSideMargins(null, null);
        var (usedWidth, usedHeight) = (borderBoxWidth ?? item.Size.Width, borderBoxHeight ?? item.Size.Height);

        // A table is as large as its cells need at the least, whatever it is given.
        if (item.IsTable)
            (usedWidth, usedHeight) = (Math.Max(usedWidth, item.Size.Width), Math.Max(usedHeight, item.Size.Height));

        item.Size = new SizeF((float)usedWidth, (float)usedHeight);
        item.RectanglesReset();
    }

    /// <summary>States the <c>width</c> that makes this item's border box <paramref name="borderBoxWidth"/> wide.</summary>
    private void StateBorderBoxWidth(double borderBoxWidth) =>
        StateWidth(FormatGridPx(StatedWidthOfBorderBox(borderBoxWidth)));

    /// <summary>States the <c>height</c> that makes this item's border box <paramref name="borderBoxHeight"/> tall.</summary>
    private void StateBorderBoxHeight(double borderBoxHeight) =>
        StateHeight(FormatGridPx(StatedHeight(UsesBorderBoxSizing
            ? borderBoxHeight
            : borderBoxHeight - ActualPaddingTop - ActualPaddingBottom - ActualBorderTopWidth - ActualBorderBottomWidth)));

    private static string FormatGridPx(double value) =>
        Math.Max(0, value).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "px";

    /// <summary>Where the tracks of one axis of a grid are, counted from its content edge.</summary>
    /// <param name="LinesLeft">Where tracks have collapsed, how many of those before each line are left
    /// (<see cref="CollapseEmptyTracks"/>).</param>
    private readonly record struct GridAxisPositions(double[] StartEdges, double[] EndEdges, int Tracks, double Gap, int[]? LinesLeft)
    {
        /// <summary>
        /// Where an area between two lines starts and ends: after the gutter at its first line, and before the one at
        /// its last. A line the grid does not have is as good as none; the first one it has without any tracks, too.
        /// </summary>
        public (double? Start, double? End) Between(int? startLine, int? endLine)
        {
            int lines = LinesLeft?.Length ?? Tracks + 1;
            double? start = null, end = null;

            if (startLine is { } s && s >= 0 && s < lines)
            {
                int before = LinesLeft?[s] ?? s;

                // Of the tracks that have collapsed at the end, each is after the gutter that is left of theirs.
                start = before < Tracks ? StartEdges[before]
                    : EndEdges[Math.Max(Tracks, 1) - 1] + (s < lines - 1 && Tracks > 0 ? Gap : 0);
            }

            if (endLine is { } e && e >= 0 && e < lines)
            {
                int before = LinesLeft?[e] ?? e;
                end = before > 0 ? EndEdges[before - 1] : StartEdges[0];
            }

            return (start, end);
        }
    }

    /// <summary>
    /// CSS Grid §9: finds where the lines are that <paramref name="items"/>, the absolutely positioned
    /// children of this grid, name with <c>grid-column</c> and <c>grid-row</c>.
    /// </summary>
    private void FindAbsposGridLines(List<CssBox> items, GridAxisPositions columns, GridAxisPositions rows,
        int explicitCols, int explicitRows, int explicitColStart, int explicitRowStart,
        IReadOnlyDictionary<string, List<int>> colNames, IReadOnlyDictionary<string, List<int>> rowNames,
        bool rtl)
    {
        double contentLeft = ActualBorderLeftWidth + ActualPaddingLeft;
        double contentRight = Size.Width - ActualBorderRightWidth - ActualPaddingRight;
        double contentTop = ActualBorderTopWidth + ActualPaddingTop;

        foreach (var item in items)
        {
            var (startLine, endLine) = ParseAbsposGridLines(item.GridColumn, explicitCols, explicitColStart, colNames);
            var (topLine, bottomLine) = ParseAbsposGridLines(item.GridRow, explicitRows, explicitRowStart, rowNames);
            var (start, end) = columns.Between(startLine, endLine);
            var (top, bottom) = rows.Between(topLine, bottomLine);

            // The columns of a right-to-left grid run from its right side to its left.
            var lines = rtl
                ? new GridAreaLines(contentRight - end, contentTop + top, contentRight - start, contentTop + bottom)
                : new GridAreaLines(contentLeft + start, contentTop + top, contentLeft + end, contentTop + bottom);
            item.AbsposGridLines = lines == default ? null : lines;
        }
    }

    // ─────────────────────────────── Subgrid ────────────────────────────────

    /// <summary>
    /// CSS Grid Level 2 §7.3: resolve a subgrid item's inherited tracks from this
    /// grid's sized tracks over the item's spanned area, then re-run the item's
    /// own grid layout so its children flow into those tracks. A no-op unless the
    /// item is itself a grid container declaring <c>subgrid</c> on an axis.
    /// </summary>
    private static void LayoutSubgridItem(GridPlacement p, double[] colSizes, double[] rowSizes, double colGap, double rowGap)
    {
        var item = p.Item;

        if (item.Display is not ("grid" or "inline-grid"))
            return;

        bool colSub = StartsWithSubgrid(item.GridTemplateColumns);
        bool rowSub = StartsWithSubgrid(item.GridTemplateRows);

        if (!colSub && !rowSub)
            return;

        if (colSub)
        {
            item.SubgridColumnSizes = SliceTrackSizes(colSizes, p.PlacedCol, p.ColSpan);
            item.SubgridColumnGap = colGap;
        }

        if (rowSub)
        {
            item.SubgridRowSizes = SliceTrackSizes(rowSizes, p.PlacedRow, p.RowSpan);
            item.SubgridRowGap = rowGap;
        }

        item.TryApplyGridTrackLayout();
    }

    /// <summary>
    /// CSS Grid L2 §7.3: the per-track block-axis content contributions a
    /// row-subgrid makes to the <paramref name="parentSpan"/> parent rows it
    /// spans — the max content height of the subgrid's children placed in each
    /// subgridded row. Returns <c>null</c> to decline (keeping the caller's lumped
    /// single-item sizing) unless every in-flow child is explicitly placed on a
    /// single, in-range row, so auto-placement and multi-row spans stay on the
    /// existing conservative path. The subgrid's children have already been laid
    /// out (its standalone/orphan pass), so their measured heights are available.
    /// </summary>
    private static double[]? TryGetSubgridRowContributions(CssBox subgrid, int parentSpan)
    {
        if (parentSpan <= 0)
            return null;

        var contrib = new double[parentSpan];
        bool any = false;

        foreach (var child in subgrid.Boxes)
        {
            if (child.Display == CssConstants.None || IsCollapsibleWhitespaceItem(child))
                continue;

            if (child.Position is CssConstants.Absolute or CssConstants.Fixed)
                continue;

            var (rowStart, rowSpan) = ParseGridLine(child.PlacedInGrid.GridRow, parentSpan);
            if (!rowStart.HasValue || rowSpan != 1)
                return null;

            int idx = rowStart.Value;
            if (idx < 0 || idx >= parentSpan)
                return null;

            double marginY = child.ActualMarginTop + child.ActualMarginBottom;
            double h = (child.ActualBottom - child.Location.Y) + marginY;

            if (h < 0) h = 0;
            if (h > contrib[idx])
                contrib[idx] = h;

            any = true;
        }

        return any ? contrib : null;
    }

    /// <summary>The <paramref name="span"/> track sizes starting at <paramref name="start"/>
    /// (clamped to the available tracks).</summary>
    private static double[] SliceTrackSizes(double[] sizes, int start, int span)
    {
        int n = Math.Max(0, Math.Min(span, sizes.Length - start));
        var slice = new double[n];

        for (int i = 0; i < n; i++)
            slice[i] = sizes[start + i];

        return slice;
    }

    /// <summary>
    /// CSS Grid §4: an anonymous box holding only collapsible white space is not
    /// rendered and generates no grid item. True only for an anonymous box (no
    /// element), with no child boxes, whose text is entirely white space and
    /// whose <c>white-space</c> would collapse it (i.e. not a <c>pre*</c> value
    /// that preserves it).
    /// </summary>
    private static bool IsCollapsibleWhitespaceItem(CssBox child)
        => child.HtmlTag == null
           && child.Boxes.Count == 0
           && child.WhiteSpace != CssConstants.Pre
           && child.WhiteSpace != CssConstants.PreWrap
           && child.WhiteSpace != CssConstants.PreLine
           && child.Text.Span.IsWhiteSpace();

    /// <summary>True when a track template's first token is the <c>subgrid</c> keyword.</summary>
    private static bool StartsWithSubgrid(string template)
    {
        if (string.IsNullOrWhiteSpace(template))
            return false;

        string t = template.TrimStart();
        return t.StartsWith("subgrid", StringComparison.OrdinalIgnoreCase)
            && (t.Length == 7 || (!char.IsLetterOrDigit(t[7]) && t[7] != '-'));
    }

    /// <summary>True for a <c>none</c>/empty track template (no explicit tracks).</summary>
    private static bool IsNoneOrEmptyTemplate(string template)
        => string.IsNullOrWhiteSpace(template)
            || template.Trim().Equals("none", StringComparison.OrdinalIgnoreCase);

    /// <summary>True for a bare <c>auto</c> track template (one auto-sized track).</summary>
    private static bool IsBareAutoTemplate(string template)
        => template != null && template.Trim().Equals("auto", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The explicit tracks of an axis that is implicit but for them: none with a <c>none</c> template, and
    /// one like those auto-placement adds with a bare <c>auto</c>. Null with any other template.
    /// </summary>
    private static List<GridTrackSpec>? ImplicitAxisSpecs(string template) =>
        IsNoneOrEmptyTemplate(template) ? []
        : IsBareAutoTemplate(template) ? [AutoTrackSpec]
        : null;

    /// <summary>A single <c>auto</c> min/max track sizing function.</summary>
    private static GridTrackSpec AutoTrackSpec
        => new(new GridSize(GridSizeKind.Auto), new GridSize(GridSizeKind.Auto));

    /// <summary>Build fixed (px) track-sizing functions from inherited subgrid sizes.</summary>
    private static List<GridTrackSpec>? FixedTrackSpecs(double[]? sizes)
    {
        if (sizes == null)
            return null;

        var specs = new List<GridTrackSpec>(sizes.Length);
        foreach (var s in sizes)
        {
            var g = new GridSize(GridSizeKind.Fixed, s);
            specs.Add(new GridTrackSpec(g, g));
        }

        return specs;
    }

    /// <summary>
    /// True when this grid or any of its in-flow items requests baseline
    /// self-alignment on either axis (<c>align-items</c>/<c>justify-items</c> on
    /// the container, or <c>align-self</c>/<c>justify-self</c> on an item). Baseline
    /// alignment needs a synthesized shared baseline the bounded track pass does not
    /// compute, so callers use this to decline to the baseline-aware approximation.
    /// </summary>
    private bool GridUsesBaselineSelfAlignment()
    {
        if (MentionsBaseline(AlignItems) || MentionsBaseline(JustifyItems))
            return true;

        foreach (var child in Boxes)
        {
            if (child.Display == CssConstants.None)
                continue;

            if (child.Position == CssConstants.Absolute || child.Position == CssConstants.Fixed)
                continue;

            if (MentionsBaseline(child.AlignSelf) || MentionsBaseline(child.JustifySelf))
                return true;
        }

        return false;
    }

    /// <summary>True when an alignment value is (or ends with) the
    /// <c>baseline</c> keyword — covering <c>baseline</c>, <c>first baseline</c>,
    /// and <c>last baseline</c>.</summary>
    private static bool MentionsBaseline(string value) => !string.IsNullOrEmpty(value)
            && value.Contains("baseline", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True when every track an axis can produce is a definite fixed length — each
    /// explicit sizing function in <paramref name="specs"/> on both its
    /// <c>minmax()</c> sides, and the <c>grid-auto-*</c> function any implicit track
    /// takes. Such an axis is sized entirely from its declarations, so nothing an
    /// item measures can change a track size on it. <c>grid-auto-*</c> defaults to
    /// <c>auto</c>, so an axis that declares none is not fixed.
    /// </summary>
    private static bool AllTrackSizesAreFixed(List<GridTrackSpec> specs, GridTrackSpec implicitSpec)
    {
        if (implicitSpec.Min.Kind != GridSizeKind.Fixed || implicitSpec.Max.Kind != GridSizeKind.Fixed)
            return false;

        foreach (var spec in specs)
            if (spec.Min.Kind != GridSizeKind.Fixed || spec.Max.Kind != GridSizeKind.Fixed)
                return false;

        return true;
    }

    /// <summary>
    /// Whether the track pass sizes a grid with an implicit axis at least as well as the approximation
    /// does: see where <see cref="TryApplyGridTrackLayout"/> asks.
    /// </summary>
    private bool ImplicitAxesAreInScope(List<GridTrackSpec> colSpecs, GridTrackSpec implicitCol,
        List<GridTrackSpec> rowSpecs, GridTrackSpec implicitRow) =>
        !GridUsesBaselineSelfAlignment()
        && (AllTrackSizesAreFixed(colSpecs, implicitCol) && AllTrackSizesAreFixed(rowSpecs, implicitRow)
            || GridImplicitPathItemsAreSimple());

    /// <summary>
    /// True when every in-flow item of this grid is a box whose used block size the
    /// bounded track pass can trust — used to gate the implicit-only takeover away
    /// from item shapes the pass sizes worse than the approximation it replaces (see
    /// the caller). One laid out in its area (<see cref="IsLaidOutInItsGridArea"/>)
    /// has the height it has there, and an empty box one that no width changes. Of
    /// the rest, which are measured once on the grid's lines, an item is *not*
    /// simple when it is a table or a nested flex or grid container (whose intrinsic
    /// block size the single measurement can under-size — collapsing an auto row),
    /// is a replaced element or form control (whose stretch/aspect-ratio sizing
    /// differs from a plain box), or is a scroll container.
    /// </summary>
    private bool GridImplicitPathItemsAreSimple()
    {
        // The approximation has no rows that the height of an <svg> could be a percentage of.
        bool needsItsRows = Boxes.Exists(static child => child.TellsItsSizeByAttributes && IsPercentage(child.SpecifiedHeight));

        foreach (var child in Boxes)
        {
            if (child.Display == CssConstants.None)
                continue;

            if (child.Position == CssConstants.Absolute || child.Position == CssConstants.Fixed)
                continue;

            if (child.IsLaidOutInItsGridArea || child.IsSizedByItsGridArea && !GridItemHeightFollowsItsWidth(child))
                continue;

            // The host makes a scroll container of every <svg>, but there is nothing in it here that would scroll.
            if (needsItsRows && child.TellsItsSizeByAttributes)
                continue;

            if (child.Display is "flex" or "inline-flex" or "grid" or "inline-grid"
                or CssConstants.Table or CssConstants.InlineTable)
                return false;

            bool isImg = child.IsImage
                || (child.HtmlTag != null && child.HtmlTag.Name.Equals("img", StringComparison.OrdinalIgnoreCase));

            if (isImg)
            {
                // A replaced image whose block-size (height) is a definite length
                // — `block-size:55vw`, `height:200px`, … — can size an auto row
                // safely: its used height has no reflow dependence on the resolved
                // column width, so the row's measured-height contribution is stable
                // (WPT css-grid/nested-grid-item-block-size-001, whose img nested in
                // `display:grid` otherwise collapses to height 0 under the fallback
                // approximation). An image with an indefinite/percentage/ratio-only
                // block size still declines — its height would change with the
                // column, which this bounded pass measures once and cannot re-solve.
                if (!GridReplacedItemHasDefiniteBlockSize(child))
                    return false;

                continue;
            }

            if (child.HtmlTag != null)
            {
                string tag = child.HtmlTag.Name;
                if (tag.Equals("button", StringComparison.OrdinalIgnoreCase)
                    || tag.Equals("input", StringComparison.OrdinalIgnoreCase)
                    || tag.Equals("select", StringComparison.OrdinalIgnoreCase)
                    || tag.Equals("textarea", StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            if (child.IsScrollContainer)
                return false;
        }

        return true;
    }

    /// <summary>
    /// True when a replaced (image) grid item carries a definite block-size — a
    /// non-auto, non-percentage length on its block axis (the <c>Height</c> getter
    /// maps <c>block-size</c>/writing-mode onto physical height), resolved through
    /// the length parser so viewport/font units (<c>55vw</c>, <c>10rem</c>) count.
    /// Such an item's used height is fixed independent of its resolved column
    /// width, so sizing an auto row from its single measurement is safe — unlike a
    /// ratio-only or percentage-height image whose height follows the column.
    /// </summary>
    private static bool GridReplacedItemHasDefiniteBlockSize(CssBox item) =>
        CssLayoutEngine.TryResolveDefiniteImageLength(item, item.Height, out _);

    /// <summary>
    /// CSS Grid §5.1 / Sizing 3: the grid container's intrinsic (min-content and
    /// max-content) **content-box** widths —
    /// the sum of its column track sizes plus gaps, for a horizontal writing mode
    /// (a vertical grid's physical-width axis is the rows, applied through the
    /// rotation — declined below). The column axis is the one the real pass would
    /// resolve: the <c>grid-template-columns</c> tracks, plus every *implicit*
    /// column that auto-placement or a definite <c>grid-column</c> generates (§7.5),
    /// each sized from <c>grid-auto-columns</c>. Bounded to tracks that are all
    /// definite fixed lengths (a plain length or a <c>minmax()</c> with fixed sides
    /// — <c>repeat(&lt;int&gt;,…)</c> already expanded by
    /// <see cref="ParseTrackList"/>): declines for <c>fr</c>/<c>auto</c>/
    /// content/percentage/<c>auto-fill</c> tracks, whose size needs the real track
    /// pass (and the items). <c>grid-auto-columns</c> defaults to <c>auto</c>, and a
    /// grid with implicit columns like that beside its template is as wide as
    /// <see cref="TryGetGridIntrinsicContentWidths"/> finds it, or, where that
    /// declines, as the template alone, which was the answer for all of them; one
    /// with no template is declined. Lets a shrink-to-fit grid (float, <c>inline-grid</c>,
    /// <c>fit-content</c>/<c>min-content</c>/<c>max-content</c>) size to its tracks
    /// instead of collapsing to its (often empty) inline content (WPT css-grid
    /// grid-gutters-and-tracks-001, …-margin-border-padding-vertical-rl, and the
    /// <c>grid-auto-columns</c> grids of
    /// css-grid/…/track-sizing/column-subgrid-auto-fill-008).
    /// </summary>
    private bool TryComputeGridIntrinsicContentWidth(out double minContent, out double maxContent)
    {
        minContent = maxContent = 0;

        if (Display is not ("grid" or "inline-grid"))
            return false;

        // Vertical writing modes lay the grid out in a logical frame and rotate it,
        // so the physical-width axis (rows) must be applied through the rotation —
        // out of scope here; its columns are measured by TryGetGridIntrinsicContentWidths.
        if (IsVerticalWritingMode(WritingMode))
            return false;

        // The areas can make more columns than the template has, which their items size.
        if (!IsNoneOrEmptyTemplate(GridTemplateAreas) && TryGetGridIntrinsicContentWidths(out minContent, out maxContent))
            return true;

        var specs = ParseTrackList(GridTemplateColumns);

        // A `none`/empty template is not "no grid": the axis is implicit-only and
        // takes all of its tracks from auto-placement, sized by grid-auto-columns.
        // An *unsupported* token (subgrid, auto-fill, a bare `auto`, …) also parses
        // to null and still declines — its size needs the real track pass.
        if (specs == null && IsNoneOrEmptyTemplate(GridTemplateColumns))
            specs = [];

        if (specs == null || specs.Count > MaxGridLine)
            return false;

        double least = 0, most = 0;
        foreach (var spec in specs)
        {
            if (!IsFixed(spec))
                return false;                 // needs the real track pass

            least += Math.Max(0, spec.Min.Value);
            most += Math.Max(0, spec.Max.Value);
        }

        GridTrackSpec implicitCol = ParseSingleImplicitSpec(GridAutoColumns);

        if (specs.Count == 0 && !IsFixed(implicitCol))
            return false;

        bool isCounted = TryCountGridIntrinsicColumns(specs.Count, out int colCount);

        if (IsFixed(implicitCol))
        {
            if (!isCounted)
                return false;

            // Every column the placement produced beyond the template — the leading
            // implicit tracks a before-grid line references as well as the trailing
            // ones — is an implicit track, and gaps are charged between all of the
            // columns rather than just the template's (§7.2).
            least += (colCount - specs.Count) * Math.Max(0, implicitCol.Min.Value);
            most += (colCount - specs.Count) * Math.Max(0, implicitCol.Max.Value);
        }
        else if (isCounted && colCount > specs.Count && TryGetGridIntrinsicContentWidths(out minContent, out maxContent))
        {
            return true;
        }
        else
        {
            colCount = specs.Count;
        }

        double gaps = ResolveGridGap(ColumnGap, 0) * (colCount - 1);
        minContent = least + gaps;
        maxContent = most + gaps;
        return true;

        static bool IsFixed(GridTrackSpec spec) =>
            spec.Min.Kind == GridSizeKind.Fixed && spec.Max.Kind == GridSizeKind.Fixed;
    }

    /// <summary>
    /// CSS Grid §5.2: the min- and max-content widths of this grid's content box, which are what its columns
    /// and the gaps between them add up to when they are sized with no more room than their items need, and
    /// with all they ask for. With vertical text, those are the widths it is laid out with, on its side.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every intrinsic measurement took a grid for a block container, unless its columns all have a length
    /// (<see cref="TryComputeGridIntrinsicContentWidth"/>): each item started a line of its own, and the grid
    /// measured as its widest item. A flex item with two <c>auto</c> columns of 40 and 30px was 40px wide, and
    /// what followed it was drawn over its second column.
    /// </para>
    /// <para>
    /// The columns are found as the track pass finds them. A grid it declines has its items stacked in one
    /// column, by the approximation, and does measure as the widest of them.
    /// </para>
    /// </remarks>
    /// <returns><see langword="false"/> for anything but a grid that the track pass lays out.</returns>
    internal bool TryGetGridIntrinsicContentWidths(out double minContent, out double maxContent)
    {
        minContent = maxContent = 0;

        if (Display is not ("grid" or "inline-grid"))
            return false;

        double gap = ResolveGridGap(ColumnGap, 0);
        double columnsSize = AutoRepeatInlineLimit(out bool isMinimumWidth);
        double rowsSize = ComputeAutoRepeatBlockSize(out bool isMinimum);
        var colSpecs = ParseTrackListMaybeAutoRepeat(GridTemplateColumns, columnsSize, gap, out var colRepeat, isMinimumWidth);
        var rowSpecs = ParseTrackListMaybeAutoRepeat(
            GridTemplateRows, rowsSize, ResolveGridGap(RowGap, rowsSize), out var rowRepeat, isMinimum);
        bool isImplicit = colSpecs == null || rowSpecs == null;

        colSpecs ??= ImplicitAxisSpecs(GridTemplateColumns);
        rowSpecs ??= ImplicitAxisSpecs(GridTemplateRows);

        if (colSpecs is null or { Count: > MaxGridLine } || rowSpecs is null or { Count: > MaxGridLine })
            return false;

        var implicitCol = ParseSingleImplicitSpec(GridAutoColumns);
        var implicitRow = ParseSingleImplicitSpec(GridAutoRows);
        var colNames = ParseLineNames(GridTemplateColumns, colRepeat.Repetitions);
        var rowNames = ParseLineNames(GridTemplateRows, rowRepeat.Repetitions);

        bool hasAreas = AddNamedAreas(colSpecs, implicitCol, colNames, rowSpecs, implicitRow, rowNames);

        if (isImplicit && !hasAreas && colRepeat.Tracks == 0 && rowRepeat.Tracks == 0
            && !ImplicitAxesAreInScope(colSpecs, implicitCol, rowSpecs, implicitRow))
            return false;

        if (!TryCollectGridPlacements(colSpecs.Count, rowSpecs.Count, colNames, rowNames,
                collectAbspos: false, out var placements, out _)
            || placements.Count == 0 && colSpecs.Count == 0
            || !TryPlaceGridItems(placements, colSpecs.Count, rowSpecs.Count,
                out int explicitColStart, out int explicitRowStart, out int colCount, out int rowCount))
            return false;

        CollapseEmptyTracks(colRepeat, placements, areColumns: true, explicitColStart, colSpecs, ref colCount);
        CollapseEmptyTracks(rowRepeat, placements, areColumns: false, explicitRowStart, rowSpecs, ref rowCount);

        using var measuring = MeasureContent();
        var items = new List<AxisItem>(placements.Count);

        // Under inline-size containment, the columns are as wide as they are with nothing in them.
        if (!AppliesInlineSizeContainment)
        {
            foreach (var placement in placements)
            {
                placement.Item.GridAreaHeight = double.NaN;
                items.Add(ColumnContribution(placement));
            }

            FindImageWidthsWithoutALayout(placements, items, rowSpecs, implicitRow, rowCount, explicitRowStart);

            foreach (var placement in placements)
                placement.Item.GridAreaHeight = null;
        }

        double[]? Sizes(bool atLeast) => ResolveTrackSizes(colSpecs, implicitCol, colCount,
            containerSize: 0, definite: false, gap, percentBasis: 0, items,
            explicitStart: explicitColStart, atLeast: atLeast);

        if (Sizes(atLeast: true) is not { } least || Sizes(atLeast: false) is not { } most)
            return false;

        minContent = SumTrackSizes(least, gap);
        maxContent = Math.Max(minContent, SumTrackSizes(most, gap));
        return true;
    }

    /// <summary>
    /// The width that an <c>auto-fill</c> or <c>auto-fit</c> of this grid's columns fills while the grid is as wide as its
    /// content (CSS Grid §7.2.3.2): that of its <c>max-width</c> (<see cref="CssBoxProperties.FrameMaxWidth"/>) if it has a
    /// length for one, or else that of its <c>min-width</c> (<see cref="CssBoxProperties.FrameMinWidth"/>), which they reach
    /// (<paramref name="isMinimum"/>), or 0 for one repetition.
    /// </summary>
    /// <remarks>
    /// The minimum did not count: a float with <c>min-width: 250px</c> and <c>repeat(auto-fill, 100px)</c> was 250px wide with
    /// two columns, where browsers give it three, and 300px.
    /// </remarks>
    private double AutoRepeatInlineLimit(out bool isMinimum)
    {
        isMinimum = false;

        if (IsSizeConstraintLength(FrameMaxWidth) && !FrameMaxWidth.Contains('%'))
            return ResolveSpecifiedWidthToContentBox(ResolveMaxWidthLength(0));

        if (!IsSizeConstraintLength(FrameMinWidth) || FrameMinWidth.Contains('%'))
            return 0;

        isMinimum = true;
        return ResolveSpecifiedWidthToContentBox(ResolveMinWidthLength(0));
    }

    /// <summary>
    /// The number of columns the real track pass would resolve for this grid: the
    /// explicit template extended by every implicit column that auto-placement or a
    /// definite <c>grid-column</c> generates, leading implicit tracks included. Runs
    /// the same collection and placement that pass runs, so the two agree on the
    /// count; declines (<c>false</c>) wherever it would, and for a row template this
    /// size query cannot resolve — auto-placement flows through the rows, and a
    /// <c>repeat(auto-fill, …)</c> row count needs a block size that is not
    /// available while an inline size is still being computed.
    /// </summary>
    private bool TryCountGridIntrinsicColumns(int explicitCols, out int colCount)
    {
        colCount = explicitCols;

        var rowSpecs = ParseTrackList(GridTemplateRows) ?? ImplicitAxisSpecs(GridTemplateRows);

        if (rowSpecs == null || rowSpecs.Count > MaxGridLine)
            return false;

        if (!TryCollectGridPlacements(explicitCols, rowSpecs.Count,
                ParseLineNames(GridTemplateColumns), ParseLineNames(GridTemplateRows),
                collectAbspos: false, out var placements, out _))
            return false;

        // Nothing placed: the explicit template is the whole axis, exactly as
        // before. With no template either there are no tracks at all, so an
        // item-less implicit-only grid keeps the content-based fallback.
        if (placements.Count == 0)
            return explicitCols > 0;

        return TryPlaceGridItems(placements, explicitCols, rowSpecs.Count,
                   out _, out _, out colCount, out _)
               && colCount > 0;
    }

    /// <summary>
    /// The definite border-box block-size (height) of a replaced (image) grid
    /// item, or <c>0</c> when its block size is not a definite length. A replaced
    /// element measured through its container's line box (the inline path used for
    /// a grid holding an <c>&lt;img&gt;</c>) records its height on its image word,
    /// not on the box's <c>ActualBottom</c> — which stays <c>0</c> — so the track
    /// pass must read the definite block-size straight from the declaration to size
    /// its auto row and place the item, rather than the stale zero measurement.
    /// The specified <c>block-size</c> is the content box (content-box sizing) or
    /// the border box (border-box sizing).
    /// </summary>
    private static double GridReplacedItemDefiniteBorderBoxHeight(CssBox item)
    {
        if (!item.IsImage && !(item.HtmlTag != null && item.HtmlTag.Name.Equals("img", StringComparison.OrdinalIgnoreCase)))
            return 0;

        if (!CssLayoutEngine.TryResolveDefiniteImageLength(item, item.Height, out double h))
            return 0;

        return item.ResolveSpecifiedHeightToBorderBox(h);
    }

    /// <summary>
    /// True when a grid item's used self-alignment on an axis is <c>stretch</c>
    /// (so an auto-sized item fills the area). Resolves <c>align-self</c>/
    /// <c>justify-self</c> of <c>auto</c>/<c>normal</c> to the container's
    /// <c>align-items</c>/<c>justify-items</c>, whose own initial value
    /// (<c>normal</c>) is stretch. Any positional or baseline value
    /// (<c>start</c>, <c>center</c>, <c>self-end</c>, <c>baseline</c>, …) is not
    /// stretch, so the item is content-sized and then positioned.
    /// </summary>
    /// <summary>CSS Box Alignment §9.3 typical ascent fraction of the line box —
    /// the baseline sits this far below the first line's top (matches the inline
    /// layout's <c>TypicalAscentRatio</c>).</summary>
    private const double BaselineAscentRatio = 0.8;

    /// <summary>
    /// CSS Box Alignment §9 (baseline self-alignment, block axis): within each
    /// grid row, the items whose <c>align-self</c> resolves to (first) baseline
    /// form a baseline-sharing group. Their shared baseline is the lowest of the
    /// individual first baselines; every item is shifted down so its own first
    /// baseline lands on it (the group's tallest-ascent item stays, shorter items
    /// drop). A group of one needs no shift.
    /// </summary>
    private void AlignGridRowBaselines(List<GridPlacement> placements)
    {
        Dictionary<int, List<CssBox>>? byRow = null;

        foreach (var p in placements)
        {
            if (!ResolvesToFirstBaseline(p.Item.AlignSelf, AlignItems))
                continue;

            (byRow ??= []).TryGetValue(p.PlacedRow, out var list);

            if (list == null)
                byRow[p.PlacedRow] = list = [];

            list.Add(p.Item);
        }

        if (byRow == null)
            return;

        foreach (var group in byRow.Values)
        {
            if (group.Count < 2)
                continue;

            double shared = double.MinValue;
            var baselines = new double[group.Count];

            for (int i = 0; i < group.Count; i++)
            {
                baselines[i] = GridItemFirstBaselineY(group[i]);
                if (baselines[i] > shared)
                    shared = baselines[i];
            }

            for (int i = 0; i < group.Count; i++)
            {
                double shift = shared - baselines[i];

                if (shift <= 0.5)
                    continue;

                group[i].OffsetTop(shift);
                group[i].ActualBottom += shift;
            }
        }
    }

    /// <summary>Absolute Y of a grid item's first baseline: its first line box's
    /// baseline, approximated as the font ascent below the content-box top.</summary>
    private static double GridItemFirstBaselineY(CssBox item)
    {
        double ascent = item.ActualFont.Height * BaselineAscentRatio;
        return item.Location.Y + item.ActualBorderTopWidth + item.ActualPaddingTop + ascent;
    }

    /// <summary>True when a grid item's used <c>align-self</c>/<c>justify-self</c>
    /// resolves to (first) <c>baseline</c> — resolving <c>auto</c>/<c>normal</c>
    /// through the container's <c>align-items</c>/<c>justify-items</c>.</summary>
    private static bool ResolvesToFirstBaseline(string self, string items)
    {
        string v = self;
        if (string.IsNullOrEmpty(v) || v == "auto" || v == "normal")
            v = items;

        v = (v ?? "").Trim().ToLowerInvariant();

        if (v.StartsWith("safe ")) v = v[5..].Trim();
        else if (v.StartsWith("unsafe ")) v = v[7..].Trim();

        return v == "baseline" || v == "first baseline" || v == "first-baseline";
    }

    /// <summary>
    /// A grid item's alignment along one axis: its own, or that of the grid's items where it has none, and
    /// <c>normal</c> where they have none either, which is what <c>justify-items: legacy</c> says.
    /// </summary>
    private static (string Keyword, bool Safe) UsedSelfAlignment(string self, string items)
    {
        if (string.IsNullOrEmpty(self) || self == "auto" || self == "normal")
            self = items;

        var (keyword, safe) = ParseBoxAlignment(self);
        return (keyword is "" or "auto" or "legacy" ? "normal" : keyword, safe);
    }

    private static bool SelfAlignmentStretches(string self, string items) =>
        UsedSelfAlignment(self, items).Keyword is "normal" or "stretch";

    /// <summary>
    /// True when a grid item's used self-alignment on an axis is the initial <c>normal</c> — the
    /// case CSS Box Alignment §6.1 resolves differently for a replaced box (as <c>start</c>) than
    /// for everything else (as <c>stretch</c>). An explicit <c>stretch</c> is not <c>normal</c> and
    /// stretches whatever the box is.
    /// </summary>
    private static bool IsNormalAlignment(string self, string items) =>
        UsedSelfAlignment(self, items).Keyword == "normal";

    /// <summary>
    /// How far from the near edge of its area, its left or its top, an item's self-alignment puts it, with
    /// <paramref name="free"/> of the area left over beside it.
    /// </summary>
    /// <remarks>
    /// That is negative where the item is larger than its area, which it then overflows on the side its
    /// alignment leaves, or on both when it is centred, unless the alignment is <c>safe</c> (CSS Box
    /// Alignment §4.4). Such an item was put at the area's near edge, whatever its alignment.
    /// </remarks>
    /// <param name="startIsFar">Whether the grid's text starts at the far edge.</param>
    /// <param name="selfStartIsFar">Whether the item's own does, which <c>self-start</c> and
    /// <c>self-end</c> go by.</param>
    private static double GridAxisAlignmentOffset(string self, string items, double free, bool startIsFar, bool selfStartIsFar)
    {
        var (alignment, safe) = UsedSelfAlignment(self, items);

        if (safe && free < 0)
            alignment = "start";

        return alignment switch
        {
            "center" => free / 2,
            "end" or "flex-end" => startIsFar ? 0 : free,
            "self-end" => selfStartIsFar ? 0 : free,
            "right" => free,
            "left" => 0,
            "self-start" => selfStartIsFar ? free : 0,
            // An item that its maximum keeps from filling its area is at the start of it, too.
            _ => startIsFar ? free : 0,
        };
    }

    // ─────────────────────────── Track-list parsing ───────────────────────────

    /// <summary>
    /// Parses a track list (<c>&lt;track-size&gt;</c> values and
    /// <c>repeat(&lt;int&gt;, …)</c>) into sizing functions. Returns <c>null</c> for
    /// <c>none</c>/empty or when any out-of-scope token appears (<c>subgrid</c>,
    /// <c>fit-content()</c>, <c>repeat(auto-fill/auto-fit, …)</c>) — the signal to
    /// decline the pass and use the existing approximation.
    /// </summary>
    private List<GridTrackSpec>? ParseTrackList(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string v = value.Trim();
        if (v.Equals("none", StringComparison.OrdinalIgnoreCase)
            || v.Equals("auto", StringComparison.OrdinalIgnoreCase)
            || v.Contains("subgrid", StringComparison.OrdinalIgnoreCase)
            || v.Contains("masonry", StringComparison.OrdinalIgnoreCase))
            return null;

        var specs = new List<GridTrackSpec>();
        return ParseTrackTokens(v, specs, depth: 0) ? specs : null;
    }

    /// <summary>
    /// Parses a track list, expanding a top-level <c>repeat(auto-fill, …)</c> or
    /// <c>repeat(auto-fit, …)</c> to a concrete list of tracks from the axis's
    /// available size, and says in <paramref name="repeat"/> which of them that made.
    /// Templates without an auto-repeat fall through to
    /// <see cref="ParseTrackList(string)"/> unchanged; an auto-repeat that
    /// cannot be resolved (non-fixed repeated tracks, or combined with subgrid)
    /// returns <c>null</c> to decline.
    /// </summary>
    private List<GridTrackSpec>? ParseTrackListMaybeAutoRepeat(string? value,
        double availableSize, double gap, out AutoRepeat repeat, bool fillMinimum = false)
    {
        var expanded = ExpandAutoRepeatTrackList(value, availableSize, gap, fillMinimum, out bool hasAutoRepeat, out repeat);
        if (hasAutoRepeat)
            return expanded;               // resolved list, or null to decline

        return ParseTrackList(value);  // no auto-repeat — ordinary parse
    }

    /// <summary>
    /// CSS Grid §7.2.3.1 (repeat-to-fill): when <paramref name="value"/> contains a
    /// top-level <c>repeat(auto-fill, &lt;fixed-track-list&gt;)</c>, or an
    /// <c>auto-fit</c> in its place, computes the
    /// number of repetitions that fit in <paramref name="availableSize"/> (gaps
    /// included) and returns the fully expanded track list. Sets
    /// <paramref name="hasAutoRepeat"/> only when a genuine auto-repeat is present
    /// (a <c>repeat()</c> counted by auto-fill/auto-fit — not the keyword inside a
    /// line name); returns <c>null</c> (declining the pass) for an auto-repeat this
    /// bounded pass cannot resolve — non-fixed repeated tracks, or a repeated block
    /// that would exceed <see cref="MaxGridLine"/> tracks. The empty tracks of an
    /// <c>auto-fit</c> are the caller's to collapse once the items are placed
    /// (<see cref="CollapseEmptyTracks"/>).
    /// </summary>
    private List<GridTrackSpec>? ExpandAutoRepeatTrackList(string? value,
        double availableSize, double gap, bool fillMinimum, out bool hasAutoRepeat, out AutoRepeat repeat)
    {
        repeat = default;
        hasAutoRepeat = false;
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string v = value.Trim();

        // Fast path: auto-fill/auto-fit as a repeat count must spell the keyword, so
        // its absence proves there is no auto-repeat (this method is only reached off
        // the non-subgrid track-parsing path).
        if (v.IndexOf("auto-fill", StringComparison.OrdinalIgnoreCase) < 0
            && v.IndexOf("auto-fit", StringComparison.OrdinalIgnoreCase) < 0)
            return null;                    // no auto-repeat — caller uses ParseTrackList

        var before = new List<GridTrackSpec>();
        var auto = new List<GridTrackSpec>();
        var after = new List<GridTrackSpec>();
        bool seenAuto = false, isFit = false;

        int i = 0, n = v.Length;
        while (i < n)
        {
            while (i < n && char.IsWhiteSpace(v[i])) i++;
            if (i >= n) break;
            if (v[i] == '[')                // named-line brackets carry no size
            {
                int close = v.IndexOf(']', i);
                if (close < 0) return null;
                i = close + 1;
                continue;
            }

            string token = ReadTrackToken(v, ref i);
            if (token.Length == 0) continue;

            // Only a repeat() whose *count* argument is auto-fill/auto-fit is an
            // auto-repeat; the keyword appearing inside a line name (e.g.
            // [auto-fill-start]) is not, and must fall through to the ordinary parse.
            string? autoKind = AutoRepeatCountKind(token);
            if (autoKind != null)
            {
                if (seenAuto)
                    return null;            // at most one auto-repeat per track list
                seenAuto = true;
                isFit = autoKind == "auto-fit";
                string inner = token[7..^1];
                int comma = inner.IndexOf(',');
                if (comma < 0) return null;
                if (!ParseTrackTokens(inner[(comma + 1)..], auto, depth: 1))
                    return null;
            }
            else
            {
                var bucket = seenAuto ? after : before;
                if (!ParseTrackTokens(token, bucket, depth: 1))
                    return null;            // bad fixed token / integer repeat
            }
        }

        if (!seenAuto || auto.Count == 0)
            return null;                    // keyword was only a line name → not auto-repeat

        hasAutoRepeat = true;

        // Every track in the repeated block must have a definite (fixed) size — the
        // repeat count is undefined otherwise (§7.2.3.1) — and counts for a pixel at
        // the least, or there would be no end of them.
        double sumAuto = 0;
        foreach (var s in auto)
        {
            if (!TryFixedTrackSize(s, availableSize, out double px)) return null;
            sumAuto += Math.Max(1, px);
        }

        double sumFixed = 0;

        foreach (var s in before) sumFixed += TryFixedTrackSize(s, availableSize, out double px) ? px : 0;
        foreach (var s in after) sumFixed += TryFixedTrackSize(s, availableSize, out double px) ? px : 0;

        int nFixed = before.Count + after.Count;
        int nAuto = auto.Count;

        // When available is a definite size, the largest k ≥ 1 that does not overflow
        // it (floor); when it is a definite *min* size (fillMinimum), the smallest
        // k ≥ 1 that reaches it (ceil) — §7.2.3.2. Both from
        // sumFixed + k·sumAuto + (nFixed + k·nAuto − 1)·gap  vs  available.
        int k = 1;
        double denom = sumAuto + nAuto * gap;
        if (availableSize > 0 && !double.IsInfinity(availableSize) && !double.IsNaN(availableSize)
            && denom > 0)
        {
            double numer = availableSize - sumFixed - (nFixed - 1) * gap;
            double kf = numer / denom;
            k = fillMinimum
                ? (kf > 1 ? (int)Math.Ceiling(kf - 1e-6) : 1)
                : (kf >= 1 ? (int)Math.Floor(kf + 1e-6) : 1);
        }

        if (k < 1) k = 1;

        // Bound the expansion so a tiny track in a large area cannot allocate a
        // pathological number of tracks.
        long total = nFixed + (long)k * nAuto;
        if (total > MaxGridLine)
            return null;

        var result = new List<GridTrackSpec>(before.Count + k * nAuto + after.Count);
        result.AddRange(before);

        for (int r = 0; r < k; r++)
            result.AddRange(auto);

        result.AddRange(after);
        repeat = new AutoRepeat(before.Count, k * nAuto, k, isFit);
        return result;
    }

    /// <summary>
    /// Classifies a single track-list token: returns <c>"auto-fill"</c> or
    /// <c>"auto-fit"</c> when it is a <c>repeat()</c> whose first (count) argument is
    /// that keyword, else <c>null</c>. Distinguishes a genuine auto-repeat from the
    /// keyword merely occurring inside a line-name token.
    /// </summary>
    private static string? AutoRepeatCountKind(string token)
    {
        if (!token.StartsWith("repeat(", StringComparison.OrdinalIgnoreCase) || !token.EndsWith(')'))
            return null;

        string inner = token[7..^1];
        int comma = inner.IndexOf(',');
        
        if (comma < 0) return null;
        
        string count = inner[..comma].Trim();
        
        if (count.Equals("auto-fill", StringComparison.OrdinalIgnoreCase)) return "auto-fill";
        if (count.Equals("auto-fit", StringComparison.OrdinalIgnoreCase)) return "auto-fit";
        
        return null;
    }

    /// <summary>
    /// The definite pixel size of a fixed track (used for repeat-to-fill counting): its
    /// maximum if that is one, and no less than a minimum that is one, or else its
    /// minimum. A percentage, alone or in a function, is one of the size available, and
    /// nothing without one. Returns <c>false</c> for intrinsic/flex tracks, whose size
    /// is not definite until layout.
    /// </summary>
    private static bool TryFixedTrackSize(GridTrackSpec spec, double availableSize, out double px)
    {
        double? min = Definite(spec.Min), max = Definite(spec.Max);
        px = Math.Max(0, Math.Max(max ?? 0, min ?? 0));
        return max != null || min != null;

        double? Definite(GridSize size) =>
            size.Kind == GridSizeKind.Fixed ? size.Value
            : size.Kind == GridSizeKind.Percent ? size.PercentageOf(Math.Max(0, availableSize))
            : null;
    }

    /// <summary>
    /// Available content-box block size for resolving <c>repeat(auto-fill, …)</c>
    /// row counts: the definite content height when <c>height</c> is a length,
    /// raised to a definite <c>min-height</c> (each reduced to the content box under
    /// <c>box-sizing:border-box</c>). Returns 0 when the block size is indefinite,
    /// which resolves auto-fill to a single repetition.
    /// </summary>
    private double ComputeAutoRepeatBlockSize(out bool fromMinConstraint)
    {
        // A definite (used) block size fills the repeat with the largest count that
        // does not overflow it (§7.2.3.2 — floor); an *indefinite* block size with a
        // definite min-height instead fills with the smallest count that reaches the
        // minimum (ceil). Report which case produced the returned size so the caller
        // rounds the repeat count the correct way.
        fromMinConstraint = false;
        bool hasDefinite = TryGetDefiniteBlockContentHeight(out double dh);
        double h = hasDefinite ? dh : 0;
        string minHeight = FrameMinHeight;
        if (!string.IsNullOrEmpty(minHeight) && minHeight != "0"
            && !minHeight.Equals(CssConstants.Auto, StringComparison.OrdinalIgnoreCase)
            && !minHeight.EndsWith('%'))
        {
            double mh = ParseUsedHeight(minHeight, 0);
            if (!double.IsNaN(mh) && !double.IsInfinity(mh) && mh > 0)
            {
                if (UsesBorderBoxSizing)
                    mh -= ActualPaddingTop + ActualPaddingBottom
                        + ActualBorderTopWidth + ActualBorderBottomWidth;
                if (mh > h)
                {
                    h = mh;
                    // Only a min-height with no definite used height fills to the
                    // minimum (ceil); when a definite height exists the used size is
                    // definite even if the min raised it, so it still floors.
                    if (!hasDefinite) fromMinConstraint = true;
                }
            }
        }
        return h > 0 ? h : 0;
    }

    private bool ParseTrackTokens(string v, List<GridTrackSpec> specs, int depth)
    {
        if (depth > 4)
            return false; // guard against pathological nesting
        int i = 0, n = v.Length;
        while (i < n)
        {
            while (i < n && char.IsWhiteSpace(v[i])) i++;
            if (i >= n) break;

            // Named-line brackets ([name]) carry no size — skip them.
            if (v[i] == '[')
            {
                int close = v.IndexOf(']', i);
                if (close < 0) return false;
                i = close + 1;
                continue;
            }

            string token = ReadTrackToken(v, ref i);
            if (token.Length == 0) continue;

            if (token.StartsWith("repeat(", StringComparison.OrdinalIgnoreCase) && token.EndsWith(')'))
            {
                string inner = token[7..^1];
                int comma = inner.IndexOf(',');
                
                if (comma < 0) return false;
                
                string countStr = inner[..comma].Trim();
                
                if (!int.TryParse(countStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)
                    || count < 1 || count > 1000)
                    return false; // auto-fill / auto-fit / bad count — decline
                
                var repeated = new List<GridTrackSpec>();
                
                if (!ParseTrackTokens(inner[(comma + 1)..], repeated, depth + 1))
                    return false;
                
                for (int r = 0; r < count; r++)
                    specs.AddRange(repeated);
                
                continue;
            }

            if (!TryParseTrackSpec(token, out GridTrackSpec spec))
                return false;
            
            specs.Add(spec);
        }
        
        return specs.Count > 0;
    }

    /// <summary>Parses one <c>&lt;track-size&gt;</c> token into a sizing function.</summary>
    private bool TryParseTrackSpec(string token, out GridTrackSpec spec)
    {
        spec = default;
        string t = token.Trim();
        
        if (t.Length == 0)
            return false;

        if (t.StartsWith("minmax(", StringComparison.OrdinalIgnoreCase) && t.EndsWith(')'))
        {
            string inner = t[7..^1];
            int comma = SplitTopLevelComma(inner);

            if (comma < 0) return false;

            if (!TryParseGridSize(inner[..comma].Trim(), allowFr: false, out GridSize min))
                return false;

            if (!TryParseGridSize(inner[(comma + 1)..].Trim(), allowFr: true, out GridSize max))
                return false;

            spec = new GridTrackSpec(min, max);
            return true;
        }

        // fit-content(<length-percentage>): modelled as minmax(auto, fit-content(L)).
        // The track's used size is max(min-content, min(L, max-content)) (§7.2.3).
        if (t.StartsWith("fit-content(", StringComparison.OrdinalIgnoreCase) && t.EndsWith(')'))
        {
            string inner = t[12..^1].Trim();

            if (inner.EndsWith('%'))
            {
                if (!double.TryParse(inner.AsSpan(0, inner.Length - 1),
                        NumberStyles.Float, CultureInfo.InvariantCulture, out double pct) || pct < 0)
                    return false;

                spec = new GridTrackSpec(new GridSize(GridSizeKind.Auto),
                    new GridSize(GridSizeKind.FitContent, pct, valueIsPercent: true));

                return true;
            }

            if (inner.Contains('('))
            {
                if (!TryParseGridCalculation(inner, out GridSize calculated))
                    return false;

                spec = new GridTrackSpec(new GridSize(GridSizeKind.Auto),
                    new GridSize(GridSizeKind.FitContent, calculated.Value,
                        valueIsPercent: calculated.Kind == GridSizeKind.Percent, calculated.Calculation));

                return true;
            }

            double limit = ParseUsedLength(inner, 0);

            if (double.IsNaN(limit) || double.IsInfinity(limit) || limit < 0)
                return false;

            spec = new GridTrackSpec(new GridSize(GridSizeKind.Auto),
                new GridSize(GridSizeKind.FitContent, limit));

            return true;
        }

        if (!TryParseGridSize(t, allowFr: true, out GridSize size))
            return false;

        // A standalone <flex> implies an automatic minimum: minmax(auto, <flex>).
        if (size.Kind == GridSizeKind.Fr)
            spec = new GridTrackSpec(new GridSize(GridSizeKind.Auto), size);
        else
            spec = new GridTrackSpec(size, size);

        return true;
    }

    private bool TryParseGridSize(string token, bool allowFr, out GridSize size)
    {
        size = default;
        string t = token.Trim().ToLowerInvariant();
        if (t.Length == 0)
            return false;

        switch (t)
        {
            case "auto": size = new GridSize(GridSizeKind.Auto); return true;
            case "min-content": size = new GridSize(GridSizeKind.MinContent); return true;
            case "max-content": size = new GridSize(GridSizeKind.MaxContent); return true;
        }

        if (t.EndsWith("fr", StringComparison.Ordinal))
        {
            if (!allowFr) return false;

            if (double.TryParse(t.AsSpan(0, t.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out double fr)
                && fr >= 0)
            {
                size = new GridSize(GridSizeKind.Fr, fr);
                return true;
            }

            return false;
        }

        if (t.EndsWith('%'))
        {
            // Percentage magnitude; resolved against the axis basis at sizing time.
            if (double.TryParse(t.AsSpan(0, t.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out double pct)
                && pct >= 0)
            {
                size = new GridSize(GridSizeKind.Percent, pct);
                return true;
            }
            return false;
        }

        if (t.Contains('('))
            return TryParseGridCalculation(t, out size);

        // A <length>. Resolve em-relative and absolute units to pixels now, with this
        // grid's zoom (the percent basis is irrelevant for a non-percentage length).
        double px = ParseUsedLength(t, 0);

        if (double.IsNaN(px) || double.IsInfinity(px) || px < 0)
            return false;

        size = new GridSize(GridSizeKind.Fixed, px);
        return true;
    }

    /// <summary>
    /// The size of a track in a math function: a length, or a percentage if there is one in it. Any other
    /// functional notation is out of scope. A calculation that comes out below 0 counts as 0
    /// (CSS Values 4 §10.12).
    /// </summary>
    private bool TryParseGridCalculation(string function, out GridSize size)
    {
        size = default;

        if (!CssLengthParser.IsValidLength(function))
            return false;

        size = function.Contains('%')
            ? new GridSize(GridSizeKind.Percent, calculation: basis => Math.Max(0, Resolve(basis)))
            : new GridSize(GridSizeKind.Fixed, Math.Max(0, Resolve(basis: 0)));

        return true;

        double Resolve(double basis) => ParseUsedLength(function, basis);
    }

    private static int SplitTopLevelComma(string s)
    {
        int paren = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '(') paren++;
            else if (c == ')') paren--;
            else if (c == ',' && paren == 0) return i;
        }
        return -1;
    }

    /// <summary>
    /// Grid gap: <c>normal</c>/empty computes to 0 (unlike multicol). A length has this grid's zoom, and a
    /// percentage none of its own, as <paramref name="percentBasis"/>, the size of this grid, has it.
    /// </summary>
    private double ResolveGridGap(string gap, double percentBasis)
    {
        if (string.IsNullOrEmpty(gap) || gap == "normal")
            return 0;

        double v = ParseUsedLength(gap, percentBasis);
        return v > 0 ? v : 0;
    }

    private GridTrackSpec ParseSingleImplicitSpec(string autoTracks)
    {
        if (!string.IsNullOrWhiteSpace(autoTracks))
        {
            int start = 0;
            if (TryParseTrackSpec(ReadTrackToken(autoTracks.Trim(), ref start), out GridTrackSpec spec))
                return spec;
        }

        // Default grid-auto-rows/columns is 'auto'.
        return new GridTrackSpec(new GridSize(GridSizeKind.Auto), new GridSize(GridSizeKind.Auto));
    }

    /// <summary>
    /// Reads the token at <paramref name="i"/> of a track list, and moves on behind it. It goes on to white
    /// space outside of parentheses (<c>repeat(...)</c>, <c>minmax(...)</c>) or to the end of a function, which
    /// needs none after it: minifiers write <c>calc(1rem + 4px)20px</c>.
    /// </summary>
    private static string ReadTrackToken(string v, ref int i)
    {
        int start = i, paren = 0;

        while (i < v.Length && (paren > 0 || !char.IsWhiteSpace(v[i])))
        {
            char c = v[i++];
            if (c == '(') paren++;
            else if (c == ')' && --paren == 0) break;
        }

        return v[start..i];
    }

    /// <summary>
    /// True when a row's sizing function is content-based (auto/min-content/
    /// max-content in its max), so the item's measured height feeds the track
    /// size and must not have been invalidated by a narrowed column.
    /// </summary>
    private static bool RowNeedsMeasuredHeight(List<GridTrackSpec> rowSpecs, GridTrackSpec implicitRow,
        int start, int span, bool rowDefinite)
    {
        for (int i = 0; i < span; i++)
        {
            int t = start + i;
            GridTrackSpec s = t >= 0 && t < rowSpecs.Count ? rowSpecs[t] : implicitRow;

            if (s.Max.IsIntrinsic || s.Min.IsIntrinsic)
                return true;

            // A percentage row against an indefinite height resolves to 'auto',
            // so it too is content-sized from the measured height, and a flexible
            // one is as tall as what is in it (§11.7), if its minimum is a length, too.
            if (!rowDefinite && (s.Max.Kind is GridSizeKind.Percent or GridSizeKind.Fr || s.Min.Kind == GridSizeKind.Percent))
                return true;
        }

        return false;
    }

    /// <summary>Total pixel extent of all <paramref name="sizes"/> plus the gaps
    /// between them — the grid's content-box size along that axis.</summary>
    private static double SumTrackSizes(double[] sizes, double gap)
    {
        if (sizes == null || sizes.Length == 0) return 0;

        double total = 0;
        foreach (double s in sizes) total += s;

        total += (sizes.Length - 1) * gap;
        return total > 0 ? total : 0;
    }

    /// <summary>
    /// CSS Grid §7.2.1: re-resolve pure-percentage row tracks against the grid's
    /// computed intrinsic block size after the indefinite-height pass sized them as
    /// 'auto'. Only a track sized purely by percentage (min and max the same
    /// percentage — i.e. <c>grid-template-rows: 60%</c>) becomes definite here;
    /// mixed intrinsic/percentage tracks keep their auto-derived size.
    /// </summary>
    private static void ResolvePercentRowTracksAgainstIntrinsic(List<GridTrackSpec> specs,
        GridTrackSpec implicitSpec, double[] sizes, double intrinsicHeight)
    {
        if (sizes == null || intrinsicHeight < 0) return;
        for (int t = 0; t < sizes.Length; t++)
        {
            GridTrackSpec spec = t < specs.Count ? specs[t] : implicitSpec;

            if (spec.Min.Kind == GridSizeKind.Percent && spec.Max.Kind == GridSizeKind.Percent
                && spec.Min.Value == spec.Max.Value && spec.Min.Calculation == spec.Max.Calculation)
            {
                double px = spec.Max.PercentageOf(intrinsicHeight);
                if (!double.IsNaN(px) && !double.IsInfinity(px) && px >= 0)
                    sizes[t] = px;
            }
        }
    }

    // ─────────────────────────── Track sizing (§11) ───────────────────────────

    /// <summary>
    /// Bounded CSS Grid §11 track sizing: resolves each of <paramref name="count"/>
    /// tracks to a pixel size. Fixed/percentage tracks resolve directly; intrinsic
    /// tracks (auto/min-content/max-content) start at the least their items need and
    /// grow to what their content asks for as far as there is room; <c>fr</c> tracks
    /// split the leftover space. Returns <c>null</c> to decline (a percentage against
    /// an indefinite basis, or a negative/degenerate result). With
    /// <paramref name="atLeast"/>, no track gets more than its items need, as for the
    /// grid's min-content size.
    /// </summary>
    private static double[]? ResolveTrackSizes(List<GridTrackSpec> explicitSpecs, GridTrackSpec implicitSpec,
        int count, double containerSize, bool definite, double gap, double percentBasis,
        List<AxisItem> items, bool stretchAutoTracks = false, int explicitStart = 0, bool atLeast = false)
    {
        if (count < 1) return [];

        var baseSize = new double[count];
        var growth = new double[count];       // growth limit; double.PositiveInfinity when unbounded
        var isFr = new bool[count];
        var frFactor = new double[count];
        var minKind = new GridSizeKind[count]; // effective (percent already resolved)
        var maxKind = new GridSizeKind[count];
        var fitLimit = new double[count];      // FitContent tracks only: the L in fit-content(L)

        for (int t = 0; t < count; t++)
        {
            // The explicit tracks occupy [explicitStart, explicitStart+Count);
            // leading (before) and trailing (after) tracks use the implicit spec.
            int e = t - explicitStart;
            GridTrackSpec spec = e >= 0 && e < explicitSpecs.Count ? explicitSpecs[e] : implicitSpec;

            // Resolve percentages against the axis basis: a percentage against a
            // definite basis is a fixed length; against an indefinite one it
            // behaves as 'auto' (CSS Grid §7.2.1 / §11.5).
            (GridSizeKind minK, double minPx) = ResolveEffective(spec.Min, percentBasis, definite);
            (GridSizeKind maxK, double maxPx) = ResolveEffective(spec.Max, percentBasis, definite);

            minKind[t] = minK;
            maxKind[t] = maxK;

            baseSize[t] = minK == GridSizeKind.Fixed ? Math.Max(0, minPx) : 0;

            if (maxK == GridSizeKind.Fr)
            {
                isFr[t] = true;
                frFactor[t] = maxPx; // ResolveEffective returns the flex factor here
                growth[t] = double.PositiveInfinity;
            }
            else if (maxK == GridSizeKind.Fixed)
            {
                growth[t] = Math.Max(baseSize[t], Math.Max(0, maxPx));
            }
            else
            {
                if (maxK == GridSizeKind.FitContent) fitLimit[t] = Math.Max(0, maxPx);
                growth[t] = double.PositiveInfinity; // auto / min-/max-content / fit-content
            }
        }

        // Where all the tracks that an item is in have a length for their maximum, it asks for no more than those together of the
        // ones with an `auto` minimum, unless it has a size or a minimum of its own (§6.6): around 120px, `minmax(auto, 80px)` is
        // 80px wide.
        var most = (double[])growth.Clone();

        double MinimumOf(AxisItem it)
        {
            double room = (it.Span - 1) * gap;
            for (int t = Math.Max(0, it.Start); t < Math.Min(count, it.Start + it.Span); t++) room += most[t];
            return Math.Max(it.MinimumAcrossFlexible, Math.Min(it.Minimum, room));
        }

        // An item in one track sizes it by itself (§11.5 step 2), but for a flexible one.
        foreach (var it in items)
        {
            int t = it.Start;

            if (it.Span != 1 || t < 0 || t >= count || isFr[t]) continue;

            if (IsContentSized(minKind[t]))
            {
                baseSize[t] = Math.Max(baseSize[t], minKind[t] switch
                {
                    GridSizeKind.MaxContent => it.MaxContent,
                    GridSizeKind.MinContent => it.MinContent,
                    _ => MinimumOf(it),
                });
            }

            if (IsContentSized(maxKind[t]))
            {
                double asked = maxKind[t] == GridSizeKind.MinContent ? it.MinContent : it.MaxContent;
                growth[t] = double.IsPositiveInfinity(growth[t]) ? asked : Math.Max(growth[t], asked);
            }
        }

        HoldGrowthLimits();

        // Those in several grow the content-sized ones of them for what is missing, the ones over the fewest
        // tracks first (step 3).
        var spans = new SortedSet<int>();
        foreach (var it in items)
            if (it.Span > 1) spans.Add(it.Span);

        foreach (int span in spans)
        {
            var spanning = items.FindAll(it => it.Span == span && !SpansFlexible(it));

            GrowTracksForItems(spanning, MinimumOf, baseSize, growth, gap,
                t => IsContentSized(minKind[t]), t => IsContentSized(maxKind[t]));
            GrowTracksForItems(spanning, it => it.MinContent, baseSize, growth, gap,
                t => minKind[t] is GridSizeKind.MinContent or GridSizeKind.MaxContent, t => IsContentSized(maxKind[t]));
            GrowTracksForItems(spanning, it => it.MaxContent, baseSize, growth, gap,
                t => minKind[t] is GridSizeKind.MaxContent, t => maxKind[t] is GridSizeKind.Auto or GridSizeKind.MaxContent);
            HoldGrowthLimits();

            // Of the growth limits, those that no item has set yet grow before the others.
            var limits = (double[])growth.Clone();

            foreach (var it in spanning)
                for (int t = Math.Max(0, it.Start); t < Math.Min(count, it.Start + span); t++)
                    if (double.IsPositiveInfinity(growth[t])) growth[t] = baseSize[t];

            GrowTracksForItems(spanning, it => it.MinContent, growth, limits, gap,
                t => IsContentSized(maxKind[t]), t => true);
            GrowTracksForItems(spanning, it => it.MaxContent, growth, limits, gap,
                t => IsContentSized(maxKind[t]) && maxKind[t] != GridSizeKind.MinContent, t => true);
            HoldGrowthLimits();
        }

        // The items over a flexible track, also those in one alone, grow the flexible ones only, by their factors (step 4).
        var flexible = items.FindAll(SpansFlexible);
        GrowFlexibleTracks(it => it.Span == 1 && minKind[it.Start] == GridSizeKind.Auto ? it.Minimum : it.MinimumAcrossFlexible, IsContentSized);
        GrowFlexibleTracks(static it => it.MinContent, static kind => kind is GridSizeKind.MinContent or GridSizeKind.MaxContent);
        GrowFlexibleTracks(static it => it.MaxContent, static kind => kind is GridSizeKind.MaxContent);

        // Each of them goes by the sizes that the tracks had before all of them, and a track is as large as the one that asks it
        // for most. In a 100px grid with `1fr 1fr`, an item of 20px over both columns left them to one of 120px in the first,
        // where browsers give the second its half of the 20px.
        void GrowFlexibleTracks(Func<AxisItem, double> asked, Func<GridSizeKind, bool> grows)
        {
            double[]? grown = null;

            foreach (var it in flexible)
            {
                int start = Math.Max(0, it.Start), end = Math.Min(count, it.Start + it.Span), growing = 0;
                double space = asked(it) - (it.Span - 1) * gap, factors = 0;

                for (int t = start; t < end; t++)
                {
                    space -= baseSize[t];
                    if (isFr[t] && grows(minKind[t])) (growing, factors) = (growing + 1, factors + frFactor[t]);
                }

                if (growing == 0 || space <= 0) continue;
                grown ??= (double[])baseSize.Clone();

                for (int t = start; t < end; t++)
                    if (isFr[t] && grows(minKind[t]))
                        grown[t] = Math.Max(grown[t], baseSize[t] + space * (factors > 0 ? frFactor[t] / factors : 1.0 / growing));
            }

            baseSize = grown ?? baseSize;
        }

        // Nothing asks a track that is still unbounded for more, and a flexible one takes what the others
        // leave of the space, below.
        for (int t = 0; t < count; t++)
        {
            if (isFr[t] || double.IsPositiveInfinity(growth[t]))
                growth[t] = baseSize[t];
        }

        // fit-content(L) = max(min-content, min(L, max-content)) (§7.2.3): the track stops growing at L, if
        // anything asks it to grow; and no track stops before the size it has.
        void HoldGrowthLimits()
        {
            for (int t = 0; t < count; t++)
            {
                if (maxKind[t] == GridSizeKind.FitContent && !double.IsPositiveInfinity(growth[t]))
                    growth[t] = Math.Min(growth[t], fitLimit[t]);
                growth[t] = Math.Max(growth[t], baseSize[t]);
            }
        }

        bool SpansFlexible(AxisItem it)
        {
            int start = Math.Max(0, it.Start), end = Math.Min(count, it.Start + it.Span);
            return start < end && Array.IndexOf(isFr, true, start, end - start) >= 0;
        }

        var sizes = new double[count];
        Array.Copy(baseSize, sizes, count);

        if (atLeast)
            return sizes;

        double totalGap = (count - 1) * gap;

        double available = double.PositiveInfinity;

        if (definite)
        {
            available = containerSize - totalGap;
            foreach (double size in sizes) available -= size;
        }

        GrowTracks(sizes, growth, available);

        // Distribute leftover space to flexible (fr) tracks.
        double sumFr = 0;

        for (int t = 0; t < count; t++) if (isFr[t]) sumFr += frFactor[t];

        if (sumFr > 0)
        {
            double unit = definite
                ? FindFlexFraction(sizes, isFr, frFactor, 0, count, containerSize - totalGap)
                : FindFlexFractionOfContent(sizes, isFr, frFactor, items, gap);

            for (int t = 0; t < count; t++)
                if (isFr[t]) sizes[t] = Math.Max(sizes[t], frFactor[t] * unit);
        }

        // CSS Grid §11.7 "Stretch auto Tracks": under the default (normal) content
        // distribution, leftover space in a definite container is shared equally
        // among the tracks with an 'auto' max sizing function. fr tracks already
        // absorbed free space, so skip when any is present.
        if (stretchAutoTracks && definite && sumFr == 0)
        {
            double used = 0;
            for (int t = 0; t < count; t++) used += sizes[t];
            double free = containerSize - used - (count - 1) * gap;

            if (free > 0.5)
            {
                int autoCount = 0;
                for (int t = 0; t < count; t++) if (maxKind[t] == GridSizeKind.Auto) autoCount++;
                if (autoCount > 0)
                {
                    double share = free / autoCount;
                    for (int t = 0; t < count; t++)
                        if (maxKind[t] == GridSizeKind.Auto) sizes[t] += share;
                }
            }
        }

        for (int t = 0; t < count; t++)
        {
            if (double.IsNaN(sizes[t]) || double.IsInfinity(sizes[t]) || sizes[t] < 0)
                return null;
        }

        return sizes;
    }

    /// <summary>
    /// CSS Grid §11.6: grows the tracks from their base sizes, <paramref name="sizes"/>, by equal shares of the
    /// space there is for that, <paramref name="free"/>, each as far as its limit. Returns what is left of it.
    /// </summary>
    /// <remarks>
    /// A track as wide as its content was that however little room there was: in a 200px grid with no
    /// template, an item of 272px of text made the column 272px wide, where browsers make it 200px and wrap
    /// the text.
    /// </remarks>
    private static double GrowTracks(double[] sizes, double[] limits, double free)
    {
        int growing = 0;

        for (int t = 0; t < sizes.Length; t++)
            if (sizes[t] < limits[t]) growing++;

        // Each round ends with a track at its limit, or with no space left.
        while (growing > 0 && free > 0.001)
        {
            double share = free / growing;
            growing = 0;

            for (int t = 0; t < sizes.Length; t++)
            {
                if (sizes[t] >= limits[t])
                    continue;

                double grown = Math.Min(limits[t], sizes[t] + share);
                free -= grown - sizes[t];
                sizes[t] = grown;

                if (grown < limits[t]) growing++;
            }
        }

        return free;
    }

    /// <summary>
    /// CSS Grid §11.5.1: grows <paramref name="sizes"/>, the base sizes or the growth limits of the tracks, for
    /// each of <paramref name="items"/>, over as many of them each, to have the room it asks for.
    /// </summary>
    /// <remarks>
    /// The tracks that grow do so as far as <paramref name="limits"/> first, and share what is then missing.
    /// They shared all of it: beside a card 20px tall in the first of two rows, an item 60px tall over both made
    /// them 40 and 20px tall, where browsers leave the first as it is and give the second, which holds nothing
    /// else, the 40px.
    /// </remarks>
    /// <param name="grows">Whether a track grows for the items.</param>
    /// <param name="growsOn">Whether it does past its limit, if any of those an item is over does.</param>
    private static void GrowTracksForItems(List<AxisItem> items, Func<AxisItem, double> asked, double[] sizes,
        double[] limits, double gap, Func<int, bool> grows, Func<int, bool> growsOn)
    {
        var grown = (double[])sizes.Clone();

        foreach (var item in items)
        {
            int start = Math.Max(0, item.Start), end = Math.Min(sizes.Length, item.Start + item.Span);
            if (start >= end) continue;

            var own = sizes[start..end];
            var upTo = new double[own.Length];
            double missing = asked(item) - (item.Span - 1) * gap;
            bool anyGrowsOn = false;

            for (int i = 0; i < own.Length; i++)
            {
                bool isGrowing = grows(start + i);
                missing -= own[i];
                upTo[i] = isGrowing ? limits[start + i] : own[i];
                anyGrowsOn |= isGrowing && growsOn(start + i);
            }

            missing = GrowTracks(own, upTo, missing);

            for (int i = 0; i < own.Length; i++)
                upTo[i] = grows(start + i) && (!anyGrowsOn || growsOn(start + i)) ? double.PositiveInfinity : own[i];

            GrowTracks(own, upTo, missing);

            for (int i = 0; i < own.Length; i++)
                grown[start + i] = Math.Max(grown[start + i], own[i]);
        }

        grown.CopyTo(sizes, 0);
    }

    private static bool IsContentSized(GridSizeKind kind) =>
        kind is GridSizeKind.Auto or GridSizeKind.MinContent or GridSizeKind.MaxContent or GridSizeKind.FitContent;

    /// <summary>
    /// CSS Grid §11.7.1: how much <c>1fr</c> is where the tracks from <paramref name="start"/> up to
    /// <paramref name="end"/> fill <paramref name="space"/>. A track whose content is wider than its share
    /// keeps that width, and the rest share what it leaves; factors that add up to less than 1 take only
    /// that part of the space.
    /// </summary>
    private static double FindFlexFraction(
        double[] sizes, bool[] isFlexible, double[] factors, int start, int end, double space)
    {
        var flexes = (bool[])isFlexible.Clone();

        while (true)
        {
            double left = space, sum = 0;

            for (int t = start; t < end; t++)
            {
                if (flexes[t]) sum += factors[t];
                else left -= sizes[t];
            }

            double unit = Math.Max(0, left) / Math.Max(1, sum);
            bool again = false;

            // A grid as wide as its content has a width that comes from these very sizes, and is only kept as a float.
            for (int t = start; t < end; t++)
            {
                if (flexes[t] && factors[t] * unit < sizes[t] - 0.01)
                    (flexes[t], again) = (false, true);
            }

            if (!again)
                return unit;
        }
    }

    /// <summary>
    /// CSS Grid §11.7: how much <c>1fr</c> is where the grid has no size of its own along the axis, as its
    /// height mostly: enough for every item in a flexible track to have what its content asks for.
    /// </summary>
    private static double FindFlexFractionOfContent(
        double[] sizes, bool[] isFlexible, double[] factors, List<AxisItem> items, double gap)
    {
        double unit = 0;

        for (int t = 0; t < sizes.Length; t++)
            if (isFlexible[t]) unit = Math.Max(unit, sizes[t] / Math.Max(1, factors[t]));

        foreach (var item in items)
        {
            int start = Math.Max(0, item.Start), end = Math.Min(sizes.Length, item.Start + item.Span);

            if (start < end && Array.IndexOf(isFlexible, true, start, end - start) >= 0)
            {
                unit = Math.Max(unit, FindFlexFraction(
                    sizes, isFlexible, factors, start, end, item.MaxContent - (end - start - 1) * gap));
            }
        }

        return unit;
    }

    /// <summary>
    /// Resolves a sizing function to its effective kind + pixel value for one axis.
    /// A percentage becomes a fixed length against a definite basis, or <c>auto</c>
    /// against an indefinite one. Fixed lengths pass through; <c>fr</c> returns its
    /// flex factor as the value; intrinsic kinds return 0.
    /// </summary>
    private static (GridSizeKind kind, double value) ResolveEffective(GridSize size, double basis, bool definite)
    {
        switch (size.Kind)
        {
            case GridSizeKind.Fixed:
                return (GridSizeKind.Fixed, size.Value);

            case GridSizeKind.Percent:
                return definite
                    ? (GridSizeKind.Fixed, size.PercentageOf(basis))
                    : (GridSizeKind.Auto, 0);

            case GridSizeKind.Fr:
                return (GridSizeKind.Fr, size.Value);

            case GridSizeKind.FitContent:
                // The fit-content limit: a length passes through; a percentage
                // resolves against the axis basis, or — against an indefinite basis —
                // the limit is treated as max-content (fit-content → minmax(auto,
                // max-content)), so the track becomes a plain max-content track.
                if (!size.ValueIsPercent)
                    return (GridSizeKind.FitContent, size.Value);
                return definite
                    ? (GridSizeKind.FitContent, size.PercentageOf(basis))
                    : (GridSizeKind.MaxContent, 0);

            default:
                return (size.Kind, 0);
        }
    }

    /// <summary>
    /// Builds cumulative track-edge arrays for the given <paramref name="sizes"/>,
    /// inserting <paramref name="gap"/> between tracks.
    /// </summary>
    private static double[] BuildTrackEdges(double[] sizes, double gap, out double[] endEdge)
    {
        int count = Math.Max(sizes.Length, 1);
        var startEdge = new double[count];

        endEdge = new double[count];

        double cursor = 0;

        for (int i = 0; i < count; i++)
        {
            double size = i < sizes.Length ? sizes[i] : 0;
            startEdge[i] = cursor;
            endEdge[i] = cursor + size;
            cursor += size + gap;
        }

        return startEdge;
    }

    /// <summary>
    /// Builds cumulative track-edge arrays, positioning the whole track set within
    /// <paramref name="containerSize"/> according to the axis's content-distribution
    /// value (<c>justify-content</c> for columns, <c>align-content</c> for rows) when
    /// the tracks leave free space. Positional values (start/center/end) offset the
    /// set, and let one that is larger than the grid reach out of it at both ends or
    /// the start; distribution values (space-between/around/evenly) also widen the
    /// spacing between tracks, where there is space to share. With no free space this
    /// matches <see cref="BuildTrackEdges"/>.
    /// </summary>
    private static double[] BuildTrackEdgesAligned(double[] sizes, double gap,
        double containerSize, string contentAlign, out double[] endEdge)
    {
        int count = Math.Max(sizes.Length, 1);
        var startEdge = new double[count];
        endEdge = new double[count];

        double sum = 0;
        for (int i = 0; i < sizes.Length; i++) sum += sizes[i];
        double free = containerSize - sum - (count - 1) * gap;

        double leading = 0, between = gap;
        if (free > 0.5 || free < -0.5 && contentAlign?.Trim().ToLowerInvariant() is "center" or "end" or "flex-end" or "right"
                or "unsafe center" or "unsafe end" or "unsafe flex-end" or "unsafe right")
            ResolveContentDistribution(contentAlign, free, count, gap, out leading, out between);

        double cursor = leading;
        for (int i = 0; i < count; i++)
        {
            double size = i < sizes.Length ? sizes[i] : 0;
            startEdge[i] = cursor;
            endEdge[i] = cursor + size;
            cursor += size + between;
        }

        return startEdge;
    }

    /// <summary>
    /// True when a <c>justify-content</c>/<c>align-content</c> value leaves auto
    /// tracks stretching to fill the container — the initial <c>normal</c> (and the
    /// explicit <c>stretch</c>). Any packing/spacing keyword (start/center/end/
    /// space-*) suppresses the stretch and instead positions the tracks.
    /// </summary>
    private static bool IsStretchContentDistribution(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        string v = value.Trim().ToLowerInvariant();
        return v == "normal" || v == "stretch";
    }

    /// <summary>
    /// CSS Box Alignment §5: resolves a content-distribution value into a leading
    /// offset for the first track and the spacing to insert between adjacent tracks
    /// (the base <paramref name="gap"/> plus any distributed free space). Only the
    /// physical (LTR / top-to-bottom) mapping is handled; <c>normal</c>/<c>stretch</c>
    /// and unrecognised values pack at the start (track growth for stretch is done
    /// during sizing, not here).
    /// </summary>
    private static void ResolveContentDistribution(string value, double free, int count,
        double gap, out double leading, out double between)
    {
        leading = 0;
        between = gap;

        string v = (value ?? "").Trim().ToLowerInvariant();

        if (v.StartsWith("safe ")) v = v[5..].Trim();
        else if (v.StartsWith("unsafe ")) v = v[7..].Trim();

        switch (v)
        {
            case "center":
                leading = free / 2;
                break;

            case "end":
            case "flex-end":
            case "right":
                leading = free;
                break;

            case "space-between":
                // ≥2 tracks share the free space between them; a single track packs
                // at the start.
                if (count > 1) between = gap + free / (count - 1);
                break;

            case "space-around":
                // Free space as equal gaps around every track (half at each end).
                {
                    double unit = free / count;
                    between = gap + unit;
                    leading = unit / 2;
                }
                break;

            case "space-evenly":
                // Free space as equal gaps between and outside every track.
                {
                    double unit = free / (count + 1);
                    between = gap + unit;
                    leading = unit;
                }
                break;

            default:
                // start / flex-start / left / normal / stretch / baseline → pack start.
                break;
        }
    }
}
