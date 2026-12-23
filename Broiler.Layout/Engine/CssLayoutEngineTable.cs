using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;


namespace Broiler.Layout.Engine;

internal sealed class CssLayoutEngineTable
{
    private readonly CssBox _tableBox;

    private CssBox? _headerBox;
    private CssBox? _footerBox;

    private readonly List<CssBox> _bodyrows = [];
    private readonly List<CssBox> _columns = [];
    private readonly List<CssBox> _allRows = [];

    // The header group's rows, which come before all others.
    private int _headerRowCount;

    // How many rows a cell spans that says more than one (see CountSpannedRows).
    private readonly Dictionary<CssBox, int> _rowSpans = [];

    // CSS2.1 §17.4.1: table-caption boxes are laid out as block boxes above
    // (caption-side:top, the default) or below the table box, spanning the
    // table's width. Broiler previously dropped them entirely, so caption text
    // never rendered; collect them here to lay out in LayoutCells.
    private readonly List<CssBox> _captions = [];

    // The widest of the captions' min-content contributions, which the table is at least as wide
    // as (see WidenToCaptions).
    private double _captionMinWidth;

    private int _columnCount;

    private bool _widthSpecified;

    // The width of the grid area that the table is asked for its width in (see GetUsedWidth), otherwise null.
    private double? _areaWidth;

    private double[] _columnWidths = null!;
    private double[]? _columnMinWidths;
    private double[] _columnMaxWidths = [];

    // What the columns were given by their column elements and their cells (see
    // CalculateCountAndWidth): the widest length, and the largest percentage of the table, as a
    // fraction; NaN where they were given none. A column given both goes by the percentage.
    private double[] _columnLengths = [];
    private double[] _columnPercentages = [];

    // Whether a cell starts in the column. One that none starts in and that was given no width
    // holds nothing of its own, and takes no part in sharing widths out, as in browsers.
    private bool[] _cellStarts = [];

    // As much as Chromium has for all the room there is.
    private const double Most = 1_000_000;

    private CssLayoutEngineTable(CssBox tableBox) => _tableBox = tableBox;

    /// <summary>
    /// The least and the greatest width that the columns of <paramref name="tableBox"/> take together, with the spacing between
    /// and around them (CSS 2.1 §17.6.1), for a box around the table that goes by its content.
    /// </summary>
    /// <remarks>
    /// <para>
    /// They are what the layout of the table starts from. A column is as wide as the widest of its cells, whichever row that
    /// is in, but the table was measured by the widest of its rows, as a block is by the widest of its lines: in a flex item
    /// around "aaaa aaaa aa" and "b" above "a" and "bbbb bbbb bb", in cells that do not wrap, the table was 192px wide and the item
    /// 104px, so the next item covered the second column.
    /// </para>
    /// <para>
    /// The fixed table layout algorithm lets the content of a cell run out of it (CSS 2.1 §17.5.2.1). With a percentage for its
    /// <c>width</c>, such a table goes from the lengths that column elements and the cells in the first row give its columns up
    /// to all the room there is, whatever is in it. Pages cut lines off in these tables, with <c>white-space: nowrap</c>,
    /// <c>overflow: hidden</c> and an ellipsis in the cells: with the lines counted, one in an item of a flex row pushed the next
    /// item out of the row. One with a length for its width goes down to the same as an item of a flex row itself, where there is
    /// no room for that width, and up to what its first row takes where nothing wraps. No other row has a say in its columns.
    /// </para>
    /// <para>
    /// Chromium measures a table without cells with the spacing on both sides as well.
    /// </para>
    /// </remarks>
    internal static void MeasureWidths(CssBox tableBox, out double least, out double greatest)
    {
        var table = new CssLayoutEngineTable(tableBox);
        table.AssignBoxKinds();
        table.InsertEmptyBoxes(tableBox.BaseUrl);

        // There is no end to the room in a page without a width, which is laid out in 99999px first.
        CssBox root = tableBox;
        while (root.ParentBox is { } parent)
            root = parent;

        bool canFillRoom = root.Size.Width < 90999;
        bool isPercentage = CssBox.IsPercentageWidth(tableBox.DeclaredWidth);

        table._isFixedLayout = table.IsFixedLayout && (!isPercentage || canFillRoom);
        table.ReadColumns();
        least = table.GetLeastWidthOfColumns();

        greatest = table.IsFixedLayout && isPercentage ? Most
            : canFillRoom && table.ScalesToPercentages() ? table.GetAutoWidth(Most)
            : table.GetColumnMaxWidths().Sum();

        double spacing = table.GetSpacingAcross();
        least += spacing;
        greatest = Math.Max(least, greatest + spacing);
    }

    /// <summary>
    /// How wide <paramref name="tableBox"/> is by its content, from border edge to border edge: as its columns are at their
    /// narrowest and at their widest, and never less than its captions need.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §17.5.2: the first is its width where its <c>width</c> is less, or where it is an item of a flex container that
    /// has less room for it.
    /// </remarks>
    internal static (double Least, double Greatest) GetContentWidths(CssBox tableBox)
    {
        MeasureWidths(tableBox, out double least, out double greatest);
        double captions = 0;

        foreach (CssBox child in tableBox.Boxes)
        {
            if (child.Display == CssConstants.TableCaption)
                captions = Math.Max(captions, GetCaptionMinContribution(child));
        }

        return (Math.Max(captions, tableBox.ToBorderBoxWidth(least)), Math.Max(captions, tableBox.ToBorderBoxWidth(greatest)));
    }

    /// <summary>
    /// How wide the layout of <paramref name="tableBox"/> makes it, from border edge to border edge, for what places the
    /// table before that.
    /// </summary>
    /// <param name="areaWidth">How wide the grid area is that the table is in, which is its containing block then.</param>
    /// <param name="fillsArea">Whether the table is as wide as its area where its <c>width</c> is <c>auto</c>, and not as its
    /// content fits in there.</param>
    internal static double GetUsedWidth(CssBox tableBox, double? areaWidth = null, bool fillsArea = false)
    {
        var table = new CssLayoutEngineTable(tableBox) { _areaWidth = areaWidth, _widthSpecified = fillsArea };
        table.PrepareBoxes(tableBox.BaseUrl);
        table.DetermineWidths();
        return table.GetTableWidth();
    }

    /// <summary>
    /// Whether the percentages of its columns make the table wider to a box around it, so that each holds the content of its
    /// column: with <c>width: 10%</c>, a cell of 16px makes it 160px wide.
    /// </summary>
    /// <remarks>
    /// Browsers do that in its layout, and measure it so for a float, say. But not where a cell, a flex container or a grid is
    /// anywhere around it, whose other content would be left with no more than the least it needs.
    /// </remarks>
    private bool ScalesToPercentages()
    {
        if (HasMaxContentWidth)
            return false;

        for (CssBox? box = _tableBox.ParentBox; box != null; box = box.ParentBox)
        {
            if (box.Display is CssConstants.TableCell or "flex" or "inline-flex" or "grid" or "inline-grid")
                return false;
        }

        return true;
    }

    private bool HasMaxContentWidth => _tableBox.HasMinOrMaxContentWidth(out bool isMax) && isMax;

    /// <summary>
    /// Resolves the collapsed borders of a table in the collapsing border model that has not been
    /// laid out yet, so that what is measured before that counts the halves of the borders its cells
    /// and it take (see <see cref="ResolveCollapsedBorders"/>), not their own borders whole.
    /// </summary>
    internal static void EnsureCollapsedBorders(CssBox tableBox)
    {
        if (tableBox.CollapsedBorders != null
            || !string.Equals(tableBox.BorderCollapse, CssConstants.Collapse, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        new CssLayoutEngineTable(tableBox).PrepareBoxes(tableBox.BaseUrl);
    }

    public static void PerformLayout(ILayoutEnvironment g, CssBox tableBox, Uri baseUrl)
    {
        ArgumentNullException.ThrowIfNull(g);
        ArgumentNullException.ThrowIfNull(tableBox);

        using var trace = LayoutWorkTrace.Measure(LayoutWorkTrace.Ops.Table);

        try
        {
            var table = new CssLayoutEngineTable(tableBox);
            table.Layout(g, baseUrl);
        }
        catch (Exception ex)
        {
            tableBox.LayoutEnvironment.ReportLayoutError("Failed table layout", ex);
        }
    }


    private void Layout(ILayoutEnvironment g, Uri baseUrl)
    {
        MeasureWords(_tableBox, g);
        PrepareBoxes(baseUrl);
        DetermineWidths();

        //Actually layout cells!
        LayoutCells(g);
    }

    /// <summary>
    /// Gives the columns their widths: by the table's <c>width</c> or the room there is for it, then within its
    /// <c>max-width</c> and its <c>min-width</c>, and never less than its cells and its captions need.
    /// </summary>
    private void DetermineWidths()
    {
        // Determine Row and Column Count, and ColumnWidths
        var availCellSpace = CalculateCountAndWidth();

        // CSS 2.1 §17.5.2.1: the fixed table layout algorithm sizes the columns from their own
        // widths and the first row's alone, and a cell's content that is wider overflows it. There
        // was no such algorithm: a table with `table-layout: fixed; width: 100px` holding a 400px
        // block was 400px wide, where browsers keep it 100px.
        if (IsFixedLayout)
            DetermineFixedColumnWidths(availCellSpace);
        else
            DetermineColumnWidths(availCellSpace);

        HoldToWidthLimits();

        // However wide that makes it, the table is as wide as its captions need.
        WidenToCaptions();
    }

    /// <summary>Finds the rows, columns and captions of the table, and gives it and its cells the borders and padding they have.</summary>
    private void PrepareBoxes(Uri baseUrl)
    {
        // get the table boxes into the proper fields
        AssignBoxKinds();

        // Insert EmptyBoxes for vertical cell spanning.
        InsertEmptyBoxes(baseUrl);

        // CSS2.1 §17.6.2.1: resolve conflicting borders at each shared cell edge
        // before sizing, so the used (winning) border widths drive cell layout.
        ResolveCollapsedBorders();

        // CSS 2.1 §17.6.2: in the collapsing border model a table has no padding. In the separated
        // model it has, between its border and the spacing around its cells, and its `width` counts
        // it as it counts the border. The padding was dropped in both: `padding: 10px` around an x
        // left the table 8px wide and the x at its corner, where browsers make it 28px wide.
        if (_tableBox.BorderCollapse == CssConstants.Collapse)
            _tableBox.PaddingLeft = _tableBox.PaddingTop = _tableBox.PaddingRight = _tableBox.PaddingBottom = "0";
    }

    /// <summary>
    /// Sorts the boxes in the table: its rows, its captions and its column elements. The rows and cells it
    /// lacked are there, since <see cref="AnonymousTableBoxes.GenerateMissingChildren"/>.
    /// </summary>
    private void AssignBoxKinds()
    {
        foreach (var box in _tableBox.Boxes)
        {
            switch (box.Display)
            {
                case CssConstants.TableCaption:
                    _captions.Add(box);
                    break;

                case CssConstants.TableRow:
                    _bodyrows.Add(box);
                    break;

                case CssConstants.TableRowGroup:
                    _bodyrows.AddRange(RowsIn(box));
                    break;
                
                // CSS 2.1 §17.2: only the first header group and the first footer group are one.
                case CssConstants.TableHeaderGroup:
                    if (_headerBox != null)
                        _bodyrows.AddRange(RowsIn(box));
                    else
                        _headerBox = box;
                    break;
                
                case CssConstants.TableFooterGroup:
                    if (_footerBox != null)
                        _bodyrows.AddRange(RowsIn(box));
                    else
                        _footerBox = box;
                    break;
                
                case CssConstants.TableColumn:
                    for (int i = 0; i < GetSpan(box); i++)
                        _columns.Add(box);
                    break;
                
                case CssConstants.TableColumnGroup:
                    // The columns in it, not the white space around them; or its own, with none in it.
                    var columns = box.Boxes.FindAll(static child => child.Display == CssConstants.TableColumn);
                    if (columns.Count == 0)
                        columns.Add(box);

                    foreach (CssBox column in columns)
                    {
                        int span = GetSpan(column);
                        for (int i = 0; i < span; i++)
                            _columns.Add(column);
                    }
                    break;
            }
        }

        if (_headerBox != null)
            _allRows.AddRange(RowsIn(_headerBox));

        _headerRowCount = _allRows.Count;
        _allRows.AddRange(_bodyrows);

        if (_footerBox != null)
            _allRows.AddRange(RowsIn(_footerBox));

        CountSpannedRows();

        static IEnumerable<CssBox> RowsIn(CssBox group) =>
            group.Boxes.Where(static child => child.Display == CssConstants.TableRow);
    }

    /// <summary>
    /// Whether <paramref name="box"/>, which is in a row, takes columns there: a cell does, and so does
    /// the room that one spanning rows takes in the rows below it. What is not displayed is in the row as
    /// well, and takes none.
    /// </summary>
    private static bool TakesColumns(CssBox box) => box.Display == CssConstants.TableCell || box is CssSpacingBox;

    /// <summary>
    /// Finds how many rows each cell spans: no more than are left of its row group. A hidden row is none,
    /// so a cell may well say more, as in a group of which only the first row is displayed.
    /// </summary>
    private void CountSpannedRows()
    {
        int left = 0;

        for (int i = _allRows.Count - 1; i >= 0; i--)
        {
            bool isLast = i == _allRows.Count - 1 || _allRows[i + 1].ParentBox != _allRows[i].ParentBox;
            left = isLast ? 1 : left + 1;

            foreach (CssBox cell in _allRows[i].Boxes)
            {
                if (cell.Display == CssConstants.TableCell && HtmlTableSpans.GetRowSpan(cell) is var rows and > 1)
                    _rowSpans[cell] = Math.Min(rows, left);
            }
        }
    }

    private void InsertEmptyBoxes(Uri baseUrl)
    {
        if (_tableBox._tableFixed)
            return;

        int currow = 0;
        List<CssBox> rows = _bodyrows;

        foreach (CssBox row in rows)
        {
            for (int k = 0; k < row.Boxes.Count; k++)
            {
                CssBox cell = row.Boxes[k];
                int rowspan = GetRowSpan(cell);
                int realcol = GetCellRealColumnIndex(row, cell); //Real column of the cell

                for (int i = currow + 1; i < currow + rowspan; i++)
                {
                    int colcount = 0;
                    int j = 0;
                    for (; j < rows[i].Boxes.Count; j++)
                    {
                        if (!TakesColumns(rows[i].Boxes[j]))
                            continue;

                        if (colcount == realcol)
                            break;

                        colcount++;
                        realcol -= GetColSpan(rows[i].Boxes[j]) - 1;
                    }

                    // At the end, if the row has no cell in that column: the last row it spans grows
                    // to the height of the cell where it finds this box.
                    if (colcount <= realcol)
                        rows[i].Boxes.Insert(j, new CssSpacingBox(_tableBox, cell, _headerRowCount + currow + rowspan - 1, baseUrl));
                }
            }

            currow++;
        }

        _tableBox._tableFixed = true;
    }

    private double CalculateCountAndWidth()
    {
        ReadColumns();
        return GetAvailableCellWidth();
    }

    /// <summary>Counts the columns, and reads the widths that the column elements and the cells in them ask for.</summary>
    private void ReadColumns()
    {
        // Columns. Count the effective grid columns, not just the number of
        // physical cell boxes, because a one-cell row can span several columns.
        foreach (CssBox row in _allRows)
            _columnCount = Math.Max(_columnCount, GetColumnSpanCount(row));

        // A column element past the last cell makes a column of its own only if it gives it a width.
        if (!IsFixedLayout)
        {
            for (int i = _columns.Count - 1; i >= _columnCount; i--)
            {
                if (GetColumnElementWidth(_columns[i]) is (double.NaN, double.NaN))
                    _columns.RemoveAt(i);
            }
        }

        _columnCount = Math.Max(_columnCount, _columns.Count);

        //Initialize column widths array with NaNs
        _columnWidths = new double[_columnCount];
        for (int i = 0; i < _columnWidths.Length; i++)
            _columnWidths[i] = double.NaN;

        // CSS 2.1 §17.5.2.2: a column is at least as wide as its column element and as each cell in
        // it, so both count. Browsers take a column element for one more cell with that width and
        // nothing in it. A cell spanning columns gives its width to them together (see
        // MeasureColumns).
        _columnLengths = (double[])_columnWidths.Clone();
        _columnPercentages = (double[])_columnWidths.Clone();
        _cellStarts = new bool[_columnCount];

        for (int i = 0; i < _columns.Count; i++)
            GiveWidth(i, GetColumnElementWidth(_columns[i]));

        foreach (CssBox row in SizingRows)
        {
            int column = 0;

            foreach (CssBox cell in row.Boxes)
            {
                if (!TakesColumns(cell))
                    continue;

                int colspan = GetColSpan(cell);

                if (cell.Display == CssConstants.TableCell)
                {
                    _cellStarts[column] = true;

                    if (colspan == 1)
                        GiveWidth(column, GetOwnWidth(cell));
                }

                column += colspan;
            }
        }
    }

    private static int GetColumnSpanCount(CssBox row)
    {
        int count = 0;
        
        foreach (CssBox cell in row.Boxes)
        {
            if (TakesColumns(cell))
                count += GetColSpan(cell);
        }
        
        return count;
    }

    /// <summary>
    /// The width <paramref name="box"/>, a cell or a column element, has of its own: a length, for
    /// a cell that of its border box, or a percentage of the table, as a fraction (see
    /// <see cref="IsPercentage"/>); NaN for the one it is not, and both for <c>auto</c>.
    /// </summary>
    private static (double Length, double Percentage) GetOwnWidth(CssBox box)
    {
        string width = box.Width;
        if (string.IsNullOrEmpty(width) || width == CssConstants.Auto)
            return (double.NaN, double.NaN);

        if (width.Contains('%'))
            return (double.NaN, IsPercentage(box, width, out double percentage) ? percentage : double.NaN);

        double length = box.ParseUsedWidth(width, 1);
        if (!(length > 0))
            return (double.NaN, double.NaN);

        // CSS 2.1 §17.5.2.2: a column is as wide as its cells' border boxes, and a cell's
        // width is its content box's, as any box's is, unless its box-sizing says
        // otherwise. It was taken for the border box: a cell 50px wide with 5px of
        // padding made a 50px column, where browsers make it 60px.
        return (box.Display == CssConstants.TableCell ? box.CapCellWidth(box.ResolveSpecifiedWidthToBorderBox(length)) : length, double.NaN);
    }

    /// <summary>
    /// The width a column element gives each of its columns: its own (see <see cref="GetOwnWidth"/>),
    /// or, for a <c>&lt;col&gt;</c> without a length, that of the column group it is in.
    /// </summary>
    private static (double Length, double Percentage) GetColumnElementWidth(CssBox column)
    {
        var width = GetOwnWidth(column);

        if (double.IsNaN(width.Length) && column.ParentBox is { Display: CssConstants.TableColumnGroup } group)
            width.Length = GetOwnWidth(group).Length;

        return width;
    }

    /// <summary>Gives a column the width of a column element or a cell in it, where it is wider than what it has.</summary>
    private void GiveWidth(int column, (double Length, double Percentage) width)
    {
        _columnLengths[column] = double.MaxNumber(_columnLengths[column], width.Length);
        _columnPercentages[column] = double.MaxNumber(_columnPercentages[column], width.Percentage);
    }

    /// <summary>
    /// Whether the table is laid out by the fixed table layout algorithm (CSS 2.1 §17.5.2.1): its
    /// <c>table-layout</c> is <c>fixed</c> and it has a width of its own. Browsers lay a table with
    /// an <c>auto</c> width out by the automatic algorithm, whatever its <c>table-layout</c>, and
    /// whatever width the flex container or the grid gives it that it is an item of. So they do one
    /// with <c>width: max-content</c>, but not with the other keywords.
    /// </summary>
    private bool IsFixedLayout => _isFixedLayout ??=
        string.Equals(_tableBox.TableLayout, "fixed", StringComparison.OrdinalIgnoreCase)
        && _tableBox.DeclaredWidth is { } width
        && (CssBox.IsStretch(width) || TryGetTableWidth(width, stretches: false, out _)
            || CssBox.IsSizeByContent(width) && !width.Equals("max-content", StringComparison.OrdinalIgnoreCase));

    private bool? _isFixedLayout;

    /// <summary>The rows that the columns get their widths from: all of them, or the first in the fixed algorithm.</summary>
    private IEnumerable<CssBox> SizingRows => IsFixedLayout ? _allRows.Take(1) : _allRows;

    /// <summary>
    /// CSS 2.1 §17.5.2.1, the fixed table layout algorithm: a column whose column element has a
    /// width has that width; any other takes its width from the cell in the first row that starts
    /// in it, divided over the columns the cell spans; and the columns left share the room the
    /// table has left equally. When every column has a width and together they fall short of the
    /// table's, each is widened in proportion to its width. The rows after the first and the
    /// content of the cells take no part: content wider than its column overflows it.
    /// </summary>
    /// <remarks>
    /// A cell's width is its content box's unless its <c>box-sizing</c> says otherwise, and its
    /// padding and borders are added to it for its column, which holds its border box.
    /// </remarks>
    private void DetermineFixedColumnWidths(double availCellSpace)
    {
        _columnWidths = GetGivenColumnWidths(availCellSpace);

        double used = 0;
        int unsized = 0;

        foreach (double width in _columnWidths)
        {
            if (double.IsNaN(width))
                unsized++;
            else
                used += width;
        }

        double room = Math.Max(0, availCellSpace - used);

        for (int i = 0; i < _columnWidths.Length; i++)
        {
            if (unsized > 0)
            {
                if (double.IsNaN(_columnWidths[i]))
                    _columnWidths[i] = room / unsized;
            }
            else if (used > 0)
            {
                _columnWidths[i] += room * _columnWidths[i] / used;
            }
        }
    }

    /// <summary>
    /// The widths of the columns that <see cref="DetermineFixedColumnWidths"/> starts from, those of the column elements and
    /// of the cells in the first row, and NaN where they have none.
    /// </summary>
    /// <param name="availCellSpace">The room that a percentage is of, or NaN where it is not known, and a percentage gives none.</param>
    private double[] GetGivenColumnWidths(double availCellSpace)
    {
        var widths = new double[_columnCount];
        Array.Fill(widths, double.NaN);

        for (int i = 0; i < _columns.Count && i < widths.Length; i++)
        {
            double width = SpecifiedWidth(_columns[i], availCellSpace);

            if (width > 0)
                widths[i] = width;
        }

        if (_allRows.Count > 0)
        {
            int column = 0;

            foreach (var cell in _allRows[0].Boxes)
            {
                if (!TakesColumns(cell))
                    continue;

                int span = GetColSpan(cell);
                double width = cell.Display == CssConstants.TableCell ? SpecifiedWidth(cell, availCellSpace) : 0;

                if (width > 0)
                {
                    width = cell.ResolveSpecifiedWidthToBorderBox(width);

                    for (int j = column; j < Math.Min(widths.Length, column + span); j++)
                    {
                        if (double.IsNaN(widths[j]))
                            widths[j] = width / span;
                    }
                }

                column += span;
            }
        }

        return widths;
    }

    /// <summary>
    /// The width <paramref name="box"/> has of its own, a percentage of the table's room; 0 for <c>auto</c>, and for a
    /// percentage where that room is NaN.
    /// </summary>
    private static double SpecifiedWidth(CssBox box, double availCellSpace)
    {
        if (string.IsNullOrEmpty(box.Width) || box.Width == CssConstants.Auto
            || double.IsNaN(availCellSpace) && CssBox.IsPercentageWidth(box.Width))
        {
            return 0;
        }

        double width = box.ParseUsedWidth(box.Width, availCellSpace);
        return double.IsNaN(width) ? 0 : width;
    }

    /// <summary>
    /// Shares the table's width out over its columns by the automatic table layout algorithm: its
    /// own, or for an auto width, the one its columns take (see <see cref="GetAutoWidth"/>).
    /// </summary>
    /// <remarks>
    /// CSS Tables 3: a table shares its width out over its columns as it shares out a spanning cell's
    /// (see <see cref="ShareOut"/>), from their minimums. What some columns left once they reached
    /// their maximums was split evenly over the columns without a width instead. In a 1024px page, a
    /// table with <c>width: 100%</c> gave "Some longer text here" and "short" 572.93px and 451.07px,
    /// where browsers give them 835.22px and 188.78px, and an empty column beside a y took 96px of
    /// 200px, where browsers give it none. A table narrower than its columns' widths took theirs:
    /// with <c>width: 60px</c>, two 50px columns made it 100px wide, where browsers keep it 60px
    /// wide, with 30px columns.
    /// </remarks>
    private void DetermineColumnWidths(double availCellSpace)
    {
        if (_columnCount > 0)
            ShareOutOverColumns(_widthSpecified ? availCellSpace : GetAutoWidth(availCellSpace));
    }

    /// <summary>
    /// The width the columns of a table with an auto width take together: their maximums, or as
    /// much more as it takes for each percentage to hold its column's maximum, and for what the
    /// percentages leave to hold the maximums of the other columns, but no more than
    /// <paramref name="availCellSpace"/>, the room there is for them.
    /// </summary>
    /// <remarks>
    /// The percentages were taken of the room there is: in a 1000px block, a 50% column beside
    /// another, each holding an x, was 500px wide, where browsers make both as wide as the x. And a
    /// column given a length kept it where the lengths took more than the room: in a 100px block,
    /// columns of 60px and 80px made the table 140px wide, where browsers make it 100px wide.
    /// </remarks>
    private double GetAutoWidth(double availCellSpace)
    {
        double[] mins = GetColumnMinWidths(), maxes = _columnMaxWidths;
        double width = 0, lengths = 0, others = 0, percentages = 0, forPercentages = 0;

        for (int i = 0; i < _columnCount; i++)
        {
            width += maxes[i];
            lengths += Kind(i) == LengthKind ? maxes[i] : mins[i];

            if (!HasPercentage(i))
            {
                others += maxes[i];
                continue;
            }

            percentages += _columnPercentages[i];

            if (maxes[i] > 0)
                forPercentages = Math.Max(forPercentages, maxes[i] / _columnPercentages[i]);
        }

        if (others > 0)
            forPercentages = Math.Max(forPercentages, percentages < 1 ? others / (1 - percentages) : double.PositiveInfinity);

        width = Math.Min(Math.Max(width, forPercentages), availCellSpace);

        // An absolutely positioned table has the room of its containing block, but gets that of its parent here. Narrowed to
        // that, the columns could come out narrower than the lengths they were given, so there those are kept.
        return width < lengths && CssBoxHelper.IsOutOfFlowPositioned(_tableBox) ? lengths : width;
    }

    /// <summary>
    /// CSS 2.1 §10.4, CSS Tables 3: holds the table to its <c>max-width</c> and its <c>min-width</c>, but never below its
    /// columns' minimums. The columns share out the width that leaves them as they share out any width the table is given.
    /// </summary>
    /// <remarks>
    /// <para>
    /// They were narrowed to their minimums, past those where that was not enough, and given what that left evenly.
    /// <c>max-width: 20px</c> made a table around "xxxxxx" 20px wide, the word running out of it, where browsers make it
    /// 48px wide; with <c>width: 100%</c> and <c>max-width: 300px</c>, "xxxxxx" and "y" had 170px and 130px, where browsers
    /// give them 257.14px and 42.86px.
    /// </para>
    /// <para>
    /// Nothing read the <c>min-width</c>, and the fixed algorithm neither of them: with <c>min-width: 40px</c>, a table
    /// around a 30px block was 30px wide, and with <c>table-layout: fixed; width: 100px; max-width: 60px</c> 100px wide.
    /// </para>
    /// </remarks>
    private void HoldToWidthLimits()
    {
        // A table with no columns is held to them in GetTableWidth.
        if (_columnWidths.Length == 0)
            return;

        double width = GetWidthSum(), held = HoldToWidthLimits(width);

        if (held != width)
            ShareOutOverColumns(held - (width - _columnWidths.Sum()));
    }

    /// <summary>
    /// <paramref name="tableWidth"/>, from border edge to border edge, held to the table's <c>max-width</c> and to its
    /// <c>min-width</c>, which wins where the two conflict.
    /// </summary>
    private double HoldToWidthLimits(double tableWidth)
    {
        if (IsHeldByItsContainer)
            return tableWidth;

        if (TryGetWidthLimit(_tableBox.FrameMaxWidth, _tableBox.StretchesMaxWidth, out double most))
            tableWidth = Math.Min(tableWidth, most);

        if (TryGetWidthLimit(_tableBox.FrameMinWidth, _tableBox.StretchesMinWidth, out double least))
            tableWidth = Math.Max(tableWidth, least);

        return tableWidth;
    }

    /// <summary>
    /// Whether the table is laid out at a width that a flex row or a grid gives it, and has held to its limits: to a percentage
    /// of the grid area, and to one by the content as that is measured, without what the percentages of the columns add.
    /// </summary>
    private bool IsHeldByItsContainer => _tableBox.StatedSizes.Width is not null && !_tableBox.IsLaidOutOnItsSide
        && _tableBox.ParentBox is { } container && (container.IsRowFlexContainer() || container.Display is "grid" or "inline-grid");

    /// <summary>
    /// Makes the columns <paramref name="width"/> wide together, by the algorithm that the table is laid out by, or as wide
    /// as they are at the least where that is more.
    /// </summary>
    private void ShareOutOverColumns(double width)
    {
        if (IsFixedLayout)
        {
            DetermineFixedColumnWidths(width);
            return;
        }

        // From the columns' minimums: their widths may lie past their maximums already, shared
        // out evenly over a table's own width, and the share-out would add to that.
        double[] mins = GetColumnMinWidths();
        var widths = (double[])mins.Clone();
        ShareOut(width, 0, widths.Length - 1, mins, _columnMaxWidths, widths);
        _columnWidths = widths;
    }

    /// <summary>
    /// CSS Tables 3: a table is at least as wide as the widest of its captions' min-content
    /// contributions, whatever its <c>width</c> and <c>max-width</c>. The columns share that width
    /// out as they share any width the table is given (see <see cref="ShareOut"/>): from their
    /// minimums up to their maximums, then past them in proportion to them.
    /// </summary>
    /// <remarks>
    /// The columns were sized from the cells alone, and the captions laid out across them, so
    /// "Caption" over a cell holding an x made the table 8px wide and the word ran out of it, where
    /// browsers make the table 55.16px wide, as wide as the word. A table holding only a caption was
    /// 0px wide.
    /// </remarks>
    private void WidenToCaptions()
    {
        foreach (var caption in _captions)
            _captionMinWidth = Math.Max(_captionMinWidth, GetCaptionMinContribution(caption));

        // A table with no columns is widened in GetTableWidth.
        if (_columnWidths.Length == 0)
            return;

        double width = GetWidthSum();
        if (_captionMinWidth > width + 0.01)
            ShareOutOverColumns(_captionMinWidth - (width - _columnWidths.Sum()));
    }

    /// <summary>
    /// A caption's min-content contribution: its min-content width, or its own width where it has
    /// one, with its padding and border (see <see cref="CssBox.GetMinMaxWidth"/>), and its margins.
    /// </summary>
    private static double GetCaptionMinContribution(CssBox caption)
    {
        caption.GetMinMaxWidth(out double min, out _);
        return (double.IsNaN(min) ? 0 : min) + caption.ActualMarginLeft + caption.ActualMarginRight;
    }

    private void LayoutCells(ILayoutEnvironment g)
    {
        // CSS2.1 §17.4.1: lay out top-side captions above the cell grid. They
        // span the table's used width and push the first row (and every later
        // row) down by their combined height. Bottom-side captions are laid out
        // after the rows (see below).
        //
        // CSS 2.1 §17.4: a caption is as wide as the table's border box, the spacing and the borders
        // counted. The spacing was added again, so a caption ran past the table's right edge by it:
        // with `border-spacing: 4px` and one column, 8px.
        double captionWidth = GetTableWidth();
        double topCaptionHeight = LayoutTopCaptions(g, captionWidth);

        // CSS2.1 §17.6.1: border spacing lies between the cells, and between them and the
        // table's border, so a table with no cells has none. It was put on both sides of the
        // cells whether there were any or not: an empty table was 4x4px with the default
        // border-spacing: 2px, where browsers make it 0x0px.
        double horizontalSpacing = _columnCount > 0 ? GetHorizontalSpacing() : 0;
        double verticalSpacing = _columnCount > 0 ? GetVerticalSpacing() : 0;

        // Also where that is above the page or to the left of it. The cells began at its edge then: those of a table
        // that is moved out of sight, as with `left: -9999px`, were in sight there.
        double startx = _tableBox.ClientLeft + horizontalSpacing;
        double starty = _tableBox.ClientTop + topCaptionHeight + verticalSpacing;
        double cury = starty;
        double maxRight = startx;
        double maxBottom = starty;
        int currentrow = 0;

        // CSS2.1 §17.5.3: record each laid-out row as its cells need it, so that
        // the height that a cell spanning rows and the table itself need beyond
        // that can be shared out over the rows afterwards.
        var rows = new List<TableRow>();

        bool hasHeight = _tableBox.DeclaresTableHeight;

        for (int i = 0; i < _allRows.Count; i++)
        {
            var row = _allRows[i];
            double rowTop = cury;

            // CSS2.1 §17.5.5: Rows with visibility:collapse are hidden and do
            // not contribute height.  Column widths are still affected (handled
            // during column width calculation).
            if (row.Visibility == CssConstants.Collapse)
            {
                currentrow++;
                continue;
            }

            double curx = startx;
            double rowBottom = rowTop;
            int curCol = 0;
            bool breakPage = false;

            for (int j = 0; j < row.Boxes.Count; j++)
            {
                CssBox cell = row.Boxes[j];
                if (!TakesColumns(cell))
                    continue;

                if (curCol >= _columnWidths.Length)
                    break;

                int rowspan = GetRowSpan(cell);
                var columnIndex = GetCellRealColumnIndex(row, cell);
                double width = GetCellWidth(columnIndex, cell);

                cell.Location = new PointF((float)curx, (float)cury);
                cell.Size = new SizeF((float)width, 0f);

                // The room below a cell spanning rows has nothing in it to lay out. Doing it all the same
                // put it below the box before it in the table, and the next cell in the row beside that.
                if (cell is not CssSpacingBox)
                    cell.LayOutForItsRow(g, hasHeight); //That will automatically set the bottom of the cell

                //Alter max bottom only if row is cell's row + cell's rowspan - 1
                if (cell is CssSpacingBox sb)
                {
                    if (sb.EndRow == currentrow)
                        maxBottom = Math.Max(maxBottom, sb.ExtendedBox.PlacedBottom);
                }
                else if (rowspan == 1)
                {
                    rowBottom = Math.Max(rowBottom, cell.PlacedBottom);
                }

                // Where layout placed the cell, as for its bottom: a relative offset moves nothing around it.
                double right = cell.PlacedAt.X + cell.Size.Width;
                maxRight = Math.Max(maxRight, right);
                curCol++;
                curx = right + GetHorizontalSpacing();
            }

            // CSS2.1 §17.5.3: a row's specified `height` is a minimum. The loop
            // above only grows `rowBottom` from non-row-spanning cell bottoms, so
            // a row whose only cells span into later rows (e.g. rowspan cells with
            // a collapsed/empty following row) would leave the row — and the whole
            // table — at zero height, which `overflow:hidden` then clips away.
            // Floor the row bottom by its explicit height so such rows still take
            // space and overflowing cell content is clipped to the row box.
            rowBottom = Math.Max(rowBottom, rowTop + GetSpecifiedRowHeight(row));
            maxBottom = Math.Max(maxBottom, rowBottom);

            foreach (CssBox cell in row.Boxes)
            {
                if (!TakesColumns(cell))
                    continue;

                // CSS2.1 §17.5.3: a cell is as tall as its row, so that its background fills it.
                // One spanning rows gets its height when they all have theirs (GiveRowsTheirHeights).
                if (cell is not CssSpacingBox && GetRowSpan(cell) == 1)
                    SetBottomInRow(cell, maxBottom);

                // If one cell crosses page borders then don't need to check other cells in the row
                if (_tableBox.PageBreakInside == CssConstants.Avoid)
                {
                    breakPage = cell.BreakPage();
                    if (breakPage)
                    {
                        cury = cell.PlacedAt.Y;
                        break;
                    }
                }
            }

            if (breakPage) // go back to move the whole row to the next page
            {
                if (i == 1) // do not leave single row in previous page
                {
                    i = -1; // Start layout from the first row on new page
                    rows.Clear();
                }
                else
                    i--;

                maxBottom = starty;
                continue;
            }

            rows.Add(CreateRow(row, rowTop, maxBottom, rowBottom - rowTop));
            cury = maxBottom + verticalSpacing;

            currentrow++;
        }

        // A column gives the table the height of all of it. How tall the captions below it are is known once they are
        // laid out, wherever that is.
        double captions = _tableBox.HasFlexedHeight ? topCaptionHeight + LayoutBottomCaptions(g, captionWidth, 0) : 0;
        double leastHeight = _tableBox.LeastTableHeight(captions);

        maxBottom = GiveRowsTheirHeights(rows, maxBottom, starty, leastHeight, verticalSpacing, out double neededBottom);

        // Now that every cell is as tall as its row, or as the rows it spans, what depends on that follows.
        foreach (CssBox row in _allRows)
        {
            if (row.Visibility == CssConstants.Collapse)
                continue;

            foreach (CssBox cell in row.Boxes)
            {
                if (cell.Display == CssConstants.TableCell)
                    cell.FinishInItsRow(g);
            }
        }

        // The table ends where its last cell does, and no earlier than its columns, which may go on
        // past that and share out all of its width between them, or, where it has none, than its own
        // width and its captions have it.
        _tableBox.ActualRight = Math.Max(
            maxRight + horizontalSpacing + _tableBox.ActualPaddingRight + _tableBox.ActualBorderRightWidth,
            _tableBox.Location.X + captionWidth);

        _tableBox.ActualBottom = maxBottom + verticalSpacing + _tableBox.ActualPaddingBottom + _tableBox.ActualBorderBottomWidth;

        // CSS2.1 §17.4.1: lay out bottom-side captions below the table box and
        // extend the table's bottom to enclose them.
        double bottomCaptionBottom = LayoutBottomCaptions(g, captionWidth, _tableBox.ActualBottom);
        _tableBox.CaptionsHeight = topCaptionHeight + bottomCaptionBottom - _tableBox.ActualBottom;
        if (bottomCaptionBottom > _tableBox.ActualBottom)
            _tableBox.ActualBottom = bottomCaptionBottom;

        // CSS2.1 §17.5.2: Update the table box's Size to match the
        // computed layout dimensions so background painting, overflow
        // clipping, and child containing-block queries use the correct
        // table bounds.
        _tableBox.Size = new SizeF(
            (float)(_tableBox.ActualRight - _tableBox.Location.X),
            (float)(_tableBox.ActualBottom - _tableBox.Location.Y));

        _tableBox.LeastHeight = _tableBox.Size.Height - (maxBottom - neededBottom);

        PlaceRows(rows, startx, _tableBox.ClientRight - horizontalSpacing);
    }

    /// <summary>
    /// Records where the rows and the row groups are (see <see cref="CssBox.RowBounds"/>), once that does not
    /// change any more: all of them from <paramref name="left"/> to <paramref name="right"/>, and a group
    /// from its first row to its last.
    /// </summary>
    private void PlaceRows(List<TableRow> rows, double left, double right)
    {
        foreach (var row in _allRows)
            row.PlaceRows(null);

        foreach (TableRow row in rows)
            row.Box.PlaceRows(RectangleF.FromLTRB((float)left, (float)row.Top, (float)right, (float)row.Bottom));

        foreach (var group in _tableBox.Boxes)
        {
            if (!AnonymousTableBoxes.IsRowGroup(group.Display))
                continue;

            RectangleF? around = null;
            foreach (var row in group.Boxes)
            {
                if (row.RowBounds is { } bounds)
                    around = around is { } others ? RectangleF.Union(others, bounds) : bounds;
            }

            group.PlaceRows(around);
        }
    }

    /// <summary>
    /// CSS2.1 §17.4.1: A caption's <c>caption-side</c> places it on the block
    /// (top/bottom) side of the table. Broiler exposes it as a raw string
    /// property (default <c>top</c>); only <c>bottom</c> moves it below.
    /// </summary>
    private static bool IsBottomCaption(CssBox caption) =>
        string.Equals(caption.CaptionSide, CssConstants.Bottom, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Lay out a single caption as a block box of the table's used width and
    /// return its outer (margin-box) height. The caption is positioned at
    /// (<paramref name="x"/>, <paramref name="y"/>) at its content-box origin,
    /// inside its own margins.
    /// </summary>
    private static double LayoutCaption(ILayoutEnvironment g, CssBox caption, double x, double y, double width)
    {
        double contentWidth = Math.Max(0,
            width - caption.ActualMarginLeft - caption.ActualMarginRight
                  - caption.ActualBorderLeftWidth - caption.ActualBorderRightWidth
                  - caption.ActualPaddingLeft - caption.ActualPaddingRight);

        // The caption is laid out as a block box whose width is the table's used
        // width (CSS2.1 §17.4). PerformLayoutImp resolves a block's width from its
        // containing block (the table box), whose Size.Width is not finalised
        // until LayoutCells completes — so pin an explicit content-box width here
        // (only when the author left it auto) to avoid the caption shrinking to a
        // stale/zero container width and wrapping every word onto its own line.
        var stated = caption.StatedSizes;
        string specified = caption.SpecifiedWidth;

        if (string.IsNullOrEmpty(specified) || specified == CssConstants.Auto || caption.StretchesWidth)
            caption.StateWidth(caption.StatedWidth(contentWidth).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "px");

        double targetX = x + caption.ActualMarginLeft;
        double targetY = y + caption.ActualMarginTop;

        caption.Location = new PointF((float)targetX, (float)targetY);
        caption.Size = new SizeF((float)contentWidth, 0f);
        caption.PerformLayout(g);

        caption.StatedSizes = stated;

        // PerformLayoutImp positions a block's content relative to a flow origin
        // it recomputes, so the caption (and its line boxes) may not honour the
        // provisional Location set above — snap the whole subtree to the target
        // with OffsetLeft/OffsetTop, mirroring the grid item placement path.
        double dx = targetX - caption.Location.X;
        double dy = targetY - caption.Location.Y;

        if (Math.Abs(dx) > 0.01)
            caption.OffsetLeft(dx);

        if (Math.Abs(dy) > 0.01)
            caption.OffsetTop(dy);

        return (caption.ActualBottom - caption.Location.Y)
            + caption.ActualMarginTop + caption.ActualMarginBottom;
    }

    /// <summary>
    /// Where a caption begins: CSS 2.1 §17.4 lays it out across the table's border box, so at the
    /// table's left border edge. It began inside the left border, and so ran past the right one:
    /// with a 5px border, 5px to the right of where browsers put it.
    /// </summary>
    private double CaptionLeft => _tableBox.Location.X;

    /// <summary>
    /// CSS2.1 §17.4.1: lay out all top-side captions stacked from just inside
    /// the table's top border, returning their combined height so the cell grid
    /// can be offset below them.
    /// </summary>
    private double LayoutTopCaptions(ILayoutEnvironment g, double width)
    {
        double total = 0;
        double x = CaptionLeft;

        // Above the table's padding: the caption lies outside the box the padding surrounds.
        double top = _tableBox.Location.Y + _tableBox.ActualBorderTopWidth;

        foreach (var caption in _captions)
        {
            if (IsBottomCaption(caption))
                continue;

            total += LayoutCaption(g, caption, x, top + total, width);
        }

        return total;
    }

    /// <summary>
    /// CSS2.1 §17.4.1: lay out all bottom-side captions stacked below the table
    /// box, returning the bottom edge of the last caption (or the incoming
    /// <paramref name="tableBottom"/> when there are none).
    /// </summary>
    private double LayoutBottomCaptions(ILayoutEnvironment g, double width, double tableBottom)
    {
        double x = CaptionLeft;
        double y = tableBottom;

        foreach (var caption in _captions)
        {
            if (!IsBottomCaption(caption))
                continue;

            y += LayoutCaption(g, caption, x, y, width);
        }

        return y;
    }

    /// <summary>
    /// CSS2.1 §17.5.3: gives each row its height. The rows that a cell spans are together as tall as the cell needs, and
    /// all of them as the table is at the least (<see cref="CssBox.LeastTableHeight"/>): see <see cref="TableRowHeights"/>.
    /// Moves the rows and what is in them down by what those above have grown, and ends each cell where its row ends, or the
    /// last that it spans. Returns the bottom of the last row.
    /// </summary>
    /// <remarks>
    /// Only the cells were moved, and not what is in them: in a 60px table, the text of the second of two rows stayed where
    /// it was without that height, 14px above its cell.
    /// </remarks>
    /// <param name="bottom">The bottom of the last row as it is laid out.</param>
    /// <param name="leastHeight">How tall the table is at the least, without its captions.</param>
    /// <param name="neededBottom">Where the last row would end if that were nothing.</param>
    private double GiveRowsTheirHeights(
        List<TableRow> rows, double bottom, double rowAreaTop, double leastHeight, double verticalSpacing, out double neededBottom)
    {
        // What the height of the table has in it besides the rows. Its captions are not in it (§17.4), so it is measured
        // from the top of the rows, below them. That centres a `vertical-align: middle` cell whose table has a tall
        // `min-height` (WPT table-grid-item-dynamic-002).
        double around = 2 * verticalSpacing
            + _tableBox.ActualBorderTopWidth + _tableBox.ActualPaddingTop
            + _tableBox.ActualPaddingBottom + _tableBox.ActualBorderBottomWidth;
        double leastBottom = rowAreaTop + leastHeight - around;
        neededBottom = bottom;

        if (rows.Count == 0)
            return Math.Max(bottom, leastBottom);

        var spans = GetSpans(rows);

        foreach (var (cell, spanned, isWhole) in spans)
        {
            double extra = cell.ActualBottom - cell.Location.Y - TableRowHeights.Sum(spanned, verticalSpacing);

            if (isWhole && extra > 0.01)
                TableRowHeights.GrowForSpan(spanned, extra);
        }

        bottom += rows.Sum(static row => row.Height - (row.Bottom - row.Top));
        neededBottom = bottom;

        if (leastBottom > bottom + 0.01)
        {
            TableRowHeights.GrowForTable(rows, leastBottom - bottom, verticalSpacing);
            bottom = leastBottom;
        }

        double shift = 0;

        foreach (TableRow row in rows)
        {
            double laidOutBottom = row.Bottom;
            row.Top += shift;
            row.Bottom = row.Top + row.Height;

            foreach (CssBox cell in row.Box.Boxes)
            {
                if (cell.Display != CssConstants.TableCell)
                    continue;

                if (Math.Abs(shift) > 0.001)
                    cell.OffsetTopInFlow(shift);

                if (GetRowSpan(cell) == 1)
                    SetBottomInRow(cell, row.Bottom);
            }

            shift = row.Bottom - laidOutBottom;
        }

        foreach (var (cell, spanned, _) in spans)
            SetBottomInRow(cell, spanned[^1].Bottom);

        return bottom;
    }

    /// <summary>
    /// Makes <paramref name="cell"/> as tall as it takes to end at <paramref name="bottom"/> where its row has it: a relative
    /// offset moves a cell, but nothing around it (<see cref="CssBoxProperties.PlacedAt"/>). With <c>top: 5px</c>, one made
    /// its row 5px taller.
    /// </summary>
    private static void SetBottomInRow(CssBox cell, double bottom) =>
        cell.Size = new SizeF(cell.Size.Width, (float)(bottom - cell.PlacedAt.Y));

    /// <summary>
    /// The cells that span rows, those that span fewer first, each with the rows of those that are laid out, and whether the
    /// last of them is. Where that is collapsed (<c>visibility: collapse</c>), the cell ends with the one before it, and its
    /// content may run out of it, which an <c>unsafe</c> <c>align-content</c> moves up.
    /// </summary>
    private List<(CssBox Cell, List<TableRow> Rows, bool IsWhole)> GetSpans(List<TableRow> rows)
    {
        var spans = new List<(CssBox Cell, List<TableRow> Rows, bool IsWhole)>();
        if (_rowSpans.Count == 0)
            return spans;

        var laidOut = rows.ToDictionary(static row => row.Box);

        for (int i = 0; i < _allRows.Count; i++)
        {
            if (!laidOut.ContainsKey(_allRows[i]))
                continue;

            foreach (CssBox cell in _allRows[i].Boxes)
            {
                if (GetRowSpan(cell) is not (var count and > 1))
                    continue;

                var spanned = _allRows.GetRange(i, count).FindAll(laidOut.ContainsKey).ConvertAll(row => laidOut[row]);
                spans.Add((cell, spanned, spanned[^1].Box == _allRows[i + count - 1]));
            }
        }

        return [.. spans.OrderBy(static span => span.Rows.Count)];
    }

    /// <summary>
    /// A row whose cells are laid out from <paramref name="top"/> to <paramref name="bottom"/>, and which is
    /// <paramref name="height"/> tall for those that are in it alone.
    /// </summary>
    private TableRow CreateRow(CssBox row, double top, double bottom, double height)
    {
        bool hasLength = row.TryGetOwnHeight(out _);
        bool startsSpan = false;
        double? percentage = IsPercentage(row, row.Height, out double ofRow) ? ofRow : null;

        foreach (CssBox cell in row.Boxes)
        {
            if (cell.Display != CssConstants.TableCell)
                continue;

            if (GetRowSpan(cell) > 1)
            {
                startsSpan = true;
                continue;
            }

            hasLength |= cell.TryGetOwnHeight(out _);

            if (IsPercentage(cell, cell.Height, out double ofCell))
                percentage = Math.Max(percentage ?? 0, ofCell);
        }

        return new TableRow
        {
            Box = row,
            Top = top,
            Bottom = bottom,
            Height = height,
            HasLength = hasLength,
            Percentage = percentage,
            StartsSpan = startsSpan,
            IsInHeaderOrFooter = row.ParentBox == _headerBox || row.ParentBox == _footerBox,
        };
    }

    /// <summary>
    /// Whether <paramref name="size"/>, a width or a height of <paramref name="box"/>, is a percentage, which
    /// <paramref name="percentage"/> is as a fraction. It may come from a function, as <c>calc(100% / 3)</c>. One that mixes
    /// it with a length, as <c>calc(100% - 20px)</c>, is <c>auto</c> here, as browsers have it.
    /// </summary>
    private static bool IsPercentage(CssBox box, string? size, out double percentage)
    {
        percentage = 0;
        if (size?.Contains('%') != true)
            return false;

        percentage = box.ParseUsedWidth(size, 1);
        return percentage > 0
            && !(size.Contains('(') && Math.Abs(box.ParseUsedWidth(size, 1000) - 1000 * percentage) > 0.01);
    }

    // CSS2.1 §17.6.2.1 border-conflict-resolution priority of border styles
    // (most → least): hidden (handled separately) > double > solid > dashed >
    // dotted > ridge > outset > groove > inset > none.
    private static readonly Dictionary<string, int> BorderStyleRank = new(StringComparer.OrdinalIgnoreCase)
    {
        ["double"] = 8, ["solid"] = 7, ["dashed"] = 6, ["dotted"] = 5,
        ["ridge"] = 4, ["outset"] = 3, ["groove"] = 2, ["inset"] = 1, ["none"] = 0,
    };

    /// <summary>
    /// CSS2.1 §17.6.2.1: resolves the single border that the collapsing border model paints at an
    /// edge two borders meet at. <c>hidden</c> suppresses the edge entirely; otherwise the wider
    /// border wins, then the higher-priority style, then (for an exact tie) the first operand, the
    /// spec's earlier-in-tree-order cell. <c>none</c> and zero width always lose.
    /// </summary>
    private static CollapsedBorder ResolveCollapsedEdge(CollapsedBorder a, CollapsedBorder b)
    {
        bool aHidden = string.Equals(a.Style, CssConstants.Hidden, StringComparison.OrdinalIgnoreCase);
        bool bHidden = string.Equals(b.Style, CssConstants.Hidden, StringComparison.OrdinalIgnoreCase);
        if (aHidden || bHidden)
            return CollapsedBorder.None;

        bool aNone = a.Width <= 0.01 || string.IsNullOrEmpty(a.Style) || string.Equals(a.Style, CssConstants.None, StringComparison.OrdinalIgnoreCase);
        bool bNone = b.Width <= 0.01 || string.IsNullOrEmpty(b.Style) || string.Equals(b.Style, CssConstants.None, StringComparison.OrdinalIgnoreCase);
        if (aNone && bNone)
            return CollapsedBorder.None;

        if (aNone) return b;
        if (bNone) return a;

        if (Math.Abs(a.Width - b.Width) > 0.01)
            return a.Width > b.Width ? a : b;

        int ra = BorderStyleRank.GetValueOrDefault(a.Style, 0);
        int rb = BorderStyleRank.GetValueOrDefault(b.Style, 0);

        if (ra != rb)
            return ra > rb ? a : b;

        return a; // exact tie → the earlier (left/top) cell, per tree order.
    }

    private const int Top = 0, Right = 1, Bottom = 2, Left = 3;

    /// <summary>The border <paramref name="box"/> has of its own on the given side.</summary>
    private static CollapsedBorder AuthoredBorder(CssBox box, int side) => side switch
    {
        Top => new(box.AuthoredBorderTopStyle, box.AuthoredBorderTopWidth, box.BorderTopColor),
        Right => new(box.AuthoredBorderRightStyle, box.AuthoredBorderRightWidth, box.BorderRightColor),
        Bottom => new(box.AuthoredBorderBottomStyle, box.AuthoredBorderBottomWidth, box.BorderBottomColor),
        _ => new(box.AuthoredBorderLeftStyle, box.AuthoredBorderLeftWidth, box.BorderLeftColor),
    };

    /// <summary>
    /// CSS 2.1 §17.6.2: in the collapsing border model, the borders that meet at an edge between two
    /// cells, or between a cell and the table, resolve to one border (§17.6.2.1), centred on the grid
    /// line. Each cell takes half of each of its collapsed borders into its border box, and the table
    /// half of those on its perimeter: its left and right halves from the first row's first and last
    /// cells, its top and bottom from the widest on the first and the last row. There is no spacing
    /// between the cells.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The resolved border was written into the cells' own border properties, whole: the left or
    /// top cell of a shared edge got it and the other none, a cell on the perimeter got its border
    /// collapsed with the table's, and the table kept its own too, while the cells overlapped by a
    /// pixel of spacing. So a cell of a table with a 10px border started 9px in, inside the whole
    /// border, where browsers put it 5px in, and a table of cells with 1px borders was a pixel
    /// narrower than browsers make it for each column after the first.
    /// </para>
    /// <para>
    /// The borders are set in <see cref="CssBoxProperties.CollapsedBorders"/>, which the used border
    /// widths, styles and colours read, and resolved each time from the borders the table and its
    /// cells have of their own, so a second layout resolves the same ones. A cell spanning rows is
    /// resolved against the cells beside it in its first row only.
    /// </para>
    /// </remarks>
    private void ResolveCollapsedBorders()
    {
        if (!string.Equals(_tableBox.BorderCollapse, CssConstants.Collapse, StringComparison.OrdinalIgnoreCase))
        {
            ClearCollapsedBorders();
            return;
        }

        // CSS2.1 §17.6.2.1: an exact tie (same width and style) favours the cell
        // furthest to the top-left in a left-to-right table, but the top-RIGHT
        // cell in a right-to-left table. ResolveCollapsedEdge breaks ties toward
        // its first operand, so for a horizontal edge in an RTL table the right
        // cell must be passed first.
        bool rtl = string.Equals(_tableBox.Direction, "rtl", StringComparison.OrdinalIgnoreCase);

        // Build a column-indexed grid of real cells (a colspan cell occupies
        // every column it spans; row-span placeholders are left null).
        var grid = new List<Dictionary<int, CssBox>>(_allRows.Count);
        foreach (var row in _allRows)
        {
            var cols = new Dictionary<int, CssBox>();
            foreach (var cell in row.Boxes)
            {
                if (cell.Display != CssConstants.TableCell)
                    continue;

                int col = GetCellRealColumnIndex(row, cell);
                int span = GetColSpan(cell);

                for (int k = 0; k < span; k++)
                    cols[col + k] = cell;
            }

            if (cols.Count > 0)
                grid.Add(cols);
        }

        // With no cells there is nothing for the table to share its borders with, and in browsers it has none.
        if (grid.Count == 0)
        {
            _tableBox.CollapsedBorders = new CollapsedBorderSides(CollapsedBorder.None, CollapsedBorder.None, CollapsedBorder.None, CollapsedBorder.None);
            return;
        }

        // The border each cell has on each side once collapsed with what is across the edge; where
        // a side meets several, as a spanning cell's does, the widest.
        var met = new Dictionary<CssBox, CollapsedBorder?[]>();
        void Meet(CssBox cell, int side, CollapsedBorder border)
        {
            if (!met.TryGetValue(cell, out var sides))
                met[cell] = sides = new CollapsedBorder?[4];

            sides[side] = sides[side] is { } current && current.Width >= border.Width ? current : border;
        }

        // Edges between a cell and the one to its right.
        foreach (var cols in grid)
        {
            int maxCol = 0;
            foreach (var c in cols.Keys) if (c > maxCol) maxCol = c;

            for (int c = 0; c < maxCol; c++)
            {
                if (!cols.TryGetValue(c, out var left) || !cols.TryGetValue(c + 1, out var right) || ReferenceEquals(left, right))
                    continue;

                var winner = rtl
                    ? ResolveCollapsedEdge(AuthoredBorder(right, Left), AuthoredBorder(left, Right))
                    : ResolveCollapsedEdge(AuthoredBorder(left, Right), AuthoredBorder(right, Left));

                Meet(left, Right, winner);
                Meet(right, Left, winner);
            }
        }

        // Edges between a cell and the one below it.
        for (int r = 0; r + 1 < grid.Count; r++)
        {
            foreach (var (col, top) in grid[r])
            {
                if (!grid[r + 1].TryGetValue(col, out var bottom) || ReferenceEquals(top, bottom))
                    continue;

                var winner = ResolveCollapsedEdge(AuthoredBorder(top, Bottom), AuthoredBorder(bottom, Top));
                Meet(top, Bottom, winner);
                Meet(bottom, Top, winner);
            }
        }

        // The perimeter: a cell's border there collapses with the table's own. §17.6.2.1 origin
        // priority puts the cell above the table, so on an exact tie the cell wins.
        int lastRow = grid.Count - 1;
        int globalMaxCol = 0;
        foreach (var cols in grid)
            foreach (var c in cols.Keys)
                if (c > globalMaxCol) globalMaxCol = c;

        for (int r = 0; r < grid.Count; r++)
        {
            foreach (var (col, cell) in grid[r])
            {
                if (r == 0) Meet(cell, Top, ResolveCollapsedEdge(AuthoredBorder(cell, Top), AuthoredBorder(_tableBox, Top)));
                if (r == lastRow) Meet(cell, Bottom, ResolveCollapsedEdge(AuthoredBorder(cell, Bottom), AuthoredBorder(_tableBox, Bottom)));
                if (col == 0) Meet(cell, Left, ResolveCollapsedEdge(AuthoredBorder(cell, Left), AuthoredBorder(_tableBox, Left)));
                if (col == globalMaxCol) Meet(cell, Right, ResolveCollapsedEdge(AuthoredBorder(cell, Right), AuthoredBorder(_tableBox, Right)));
            }
        }

        // Each cell takes half of each of its borders; a side that met nothing keeps its own.
        var collapsed = new Dictionary<CssBox, CollapsedBorder[]>();
        foreach (var cols in grid)
        {
            foreach (var cell in cols.Values)
            {
                if (collapsed.ContainsKey(cell))
                    continue;

                met.TryGetValue(cell, out var sides);
                var whole = new CollapsedBorder[4];
                for (int side = 0; side < 4; side++)
                    whole[side] = sides?[side] ?? ResolveCollapsedEdge(AuthoredBorder(cell, side), CollapsedBorder.None);

                collapsed[cell] = whole;
                cell.CollapsedBorders = new CollapsedBorderSides(Half(whole[Top]), Half(whole[Right]), Half(whole[Bottom]), Half(whole[Left]));
            }
        }

        // The table: half of the first row's first and last cells' outer borders, and of the
        // widest on its first and last rows.
        var first = grid[0];
        var last = grid[lastRow];
        var tableTop = Widest(first.Values, Top);
        var tableBottom = Widest(last.Values, Bottom);
        var tableLeft = collapsed[first[MinKey(first)]][Left];
        var tableRight = collapsed[first[MaxKey(first)]][Right];

        _tableBox.CollapsedBorders = new CollapsedBorderSides(Half(tableTop), Half(tableRight), Half(tableBottom), Half(tableLeft));

        CollapsedBorder Widest(IEnumerable<CssBox> cells, int side)
        {
            var widest = CollapsedBorder.None;
            foreach (var cell in cells)
            {
                var border = collapsed[cell][side];
                if (border.Width > widest.Width)
                    widest = border;
            }

            return widest;
        }
    }

    private static CollapsedBorder Half(CollapsedBorder border) =>
        border.Width > 0.01 ? border with { Width = border.Width / 2 } : CollapsedBorder.None;

    private static int MinKey(Dictionary<int, CssBox> cols)
    {
        int min = int.MaxValue;
        foreach (var c in cols.Keys) if (c < min) min = c;
        return min;
    }

    private static int MaxKey(Dictionary<int, CssBox> cols)
    {
        int max = int.MinValue;
        foreach (var c in cols.Keys) if (c > max) max = c;
        return max;
    }

    /// <summary>
    /// Gives the table and its cells their own borders back, outside the collapsing border model.
    /// </summary>
    private void ClearCollapsedBorders()
    {
        _tableBox.CollapsedBorders = null;

        foreach (var row in _allRows)
        {
            foreach (var cell in row.Boxes)
                cell.CollapsedBorders = null;
        }
    }

    private static int GetCellRealColumnIndex(CssBox row, CssBox cell)
    {
        int i = 0;

        foreach (CssBox b in row.Boxes)
        {
            if (b.Equals(cell))
                break;

            if (TakesColumns(b))
                i += GetColSpan(b);
        }

        return i;
    }

    private double GetCellWidth(int column, CssBox b)
    {
        double colspan = Convert.ToSingle(GetColSpan(b));
        double sum = 0f;

        for (int i = column; i < column + colspan; i++)
        {
            if (column >= _columnWidths.Length)
                break;

            if (_columnWidths.Length <= i)
                break;

            sum += _columnWidths[i];
        }

        sum += (colspan - 1) * GetHorizontalSpacing();

        return sum; // -b.ActualBorderLeftWidth - b.ActualBorderRightWidth - b.ActualPaddingRight - b.ActualPaddingLeft;
    }

    private static int GetColSpan(CssBox b) => HtmlTableSpans.GetColSpan(b);

    private int GetRowSpan(CssBox b) => _rowSpans.GetValueOrDefault(b, 1);

    /// <summary>
    /// CSS2.1 §17.5.3: the explicit <c>height</c> of a table row is a minimum.
    /// Returns the resolved length for a definite (px/em) row height, or 0 when
    /// the height is <c>auto</c> or a percentage (percentages resolve against the
    /// table height, which is not yet known during the row-height pass).
    /// </summary>
    private static double GetSpecifiedRowHeight(CssBox row)
    {
        string h = row.Height;
        if (string.IsNullOrEmpty(h)
            || h == CssConstants.Auto
            || h.EndsWith('%'))
            return 0;

        double v = row.ParseUsedHeight(h, 0);
        return double.IsNaN(v) || v < 0 ? 0 : v;
    }

    private static void MeasureWords(CssBox box, ILayoutEnvironment g)
    {
        if (box == null)
            return;

        foreach (var childBox in box.Boxes)
        {
            childBox.MeasureWordsSize(g);
            MeasureWords(childBox, g);
        }
    }

    /// <summary>
    /// The room that a table with an <c>auto</c> width has: the width of the block it is in, and not of an inline box around
    /// it there, which has none. A positioned table still takes that of its parent (see <see cref="GetAutoWidth"/>).
    /// </summary>
    private double ContainerWidth => (CssBoxHelper.IsOutOfFlowPositioned(_tableBox) && _tableBox.ParentBox is { } parent
        ? parent
        : _tableBox.PositionedInlineAround() ?? _tableBox.ContainingBlock).AvailableWidth;

    /// <summary>
    /// How wide <paramref name="size"/>, the table's <c>width</c>, <c>min-width</c> or <c>max-width</c>, makes it from border
    /// edge to border edge, where it is a length, a percentage or a function, and not <c>auto</c>, <c>none</c> or a keyword
    /// for the content.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Sizing 3 §3.3: that is <paramref name="size"/> itself under <c>box-sizing: border-box</c>, which the style sheet of
    /// browsers gives a <c>&lt;table&gt;</c>, and with the table's borders and padding added under <c>content-box</c>, which
    /// any other box with <c>display: table</c> has. It was taken for the border box's in both, while everything around the
    /// table went by its <c>box-sizing</c>: with <c>width: 100px</c>, 3px borders and 4px of padding, a float around such a box
    /// was 114px wide, and the table in it 100px.
    /// </para>
    /// <para>
    /// Zero is a width like any other. The columns do not get narrower than their minimums, so <c>width: 0</c> makes a table
    /// as narrow as it gets, and so does <c>max-width: 0</c>. Both were passed over, and the table was as wide as its cells
    /// are on one line. (Not so the zero of <c>&lt;table width="0"&gt;</c>, which HTML ignores. The host does not hand that on.)
    /// </para>
    /// <para>
    /// A function was taken for <c>auto</c>: a table with <c>width: calc(100% - 40px)</c> and a 60px
    /// word was 60px wide in a 400px block, where browsers make it 360px wide.
    /// </para>
    /// </remarks>
    /// <param name="stretches">Whether the author gave it as <c>stretch</c>, which is all the room there is for the table: that
    /// of its grid area, or what floats beside the table leave, as browsers narrow one with an <c>auto</c> width, too.</param>
    private bool TryGetTableWidth(string size, bool stretches, out double width)
    {
        if (stretches && _areaWidth is not null)
        {
            width = RoomInArea;
            return true;
        }

        width = 0;
        bool isFunction = size?.Contains('(') == true;

        if (string.IsNullOrEmpty(size) || !isFunction && new CssLength(size) is not { HasError: false, Number: >= 0 })
            return false;

        // Of a table that is laid out on its side, a percentage is one of a height, which can be one that nothing says.
        if (!_tableBox.TryGetWidthLimitBasis(out double basis) && _tableBox.IsLaidOutOnItsSide && CssBox.IsPercentageWidth(size))
            return false;

        double length = _tableBox.ParseUsedWidth(size, _areaWidth ?? basis);

        // A calculation that comes to less than nothing is nothing, but a function of no length, as fit-content(), is no width.
        if (double.IsNaN(length) || isFunction && !(length > 0) && !CssBox.IsSizeConstraintLength(size))
            return false;

        width = _tableBox.ResolveSpecifiedWidthToBorderBox(length);

        if (stretches && _tableBox.WidthBesideFloats is { } room)
            width = Math.Min(width, room);

        return true;
    }

    /// <summary>
    /// The same for <paramref name="limit"/>, the table's <c>max-width</c> or <c>min-width</c>, also where that goes by the
    /// content, as <c>max-content</c> does.
    /// </summary>
    private bool TryGetWidthLimit(string limit, bool stretches, out double width)
    {
        if (!CssBox.IsSizeByContent(limit))
            return TryGetTableWidth(limit, stretches, out width);

        width = GetWidthByContent(limit);
        return true;
    }

    /// <summary>
    /// How wide <paramref name="size"/>, a keyword for the content, makes the table from border edge to border edge.
    /// </summary>
    /// <remarks>
    /// It goes by the columns: the least is what the table can be narrowed to, and the greatest what the columns take where
    /// nothing in them wraps, or the lengths they are given, and more where it takes that for their percentages, unless the
    /// table has <c>width: max-content</c>. Such a limit held nothing: with <c>width: 100%; max-width: max-content</c>, a
    /// table was as wide as its block.
    /// </remarks>
    private double GetWidthByContent(string size)
    {
        double around = _tableBox.ToBorderBoxWidth(GetSpacingAcross());
        double least = around + GetLeastWidthOfColumns();
        double greatest = around + (HasMaxContentWidth ? GetColumnMaxWidths().Sum() : GetAutoWidth(Most));

        return _tableBox.WidthByContent(size, _areaWidth ?? RoomBesideFloats, least, Math.Max(least, greatest)) ?? 0;
    }

    /// <summary>How wide the table is where it fills the grid area that it is asked for its width in.</summary>
    private double RoomInArea => (_areaWidth ?? 0) - _tableBox.ActualMarginLeft - _tableBox.ActualMarginRight;

    private double GetAvailableTableWidth()
    {
        if (TryGetTableWidth(_tableBox.Width, _tableBox.StretchesWidth, out double width))
        {
            _widthSpecified = true;
            return width;
        }

        if (CssBox.IsSizeByContent(_tableBox.Width))
        {
            _widthSpecified = true;
            return GetWidthByContent(_tableBox.Width);
        }

        return _areaWidth is not null ? RoomInArea : RoomBesideFloats;
    }

    /// <summary>
    /// CSS2.1 §9.5: a table placed beside floats has the space they leave it, as a block is narrowed to it.
    /// </summary>
    /// <remarks>
    /// The algorithm took its container's whole width: beside a 100px float in 1024px, a table with an auto width and a long
    /// line of text came out 1024px wide and ran 100px past the edge, where browsers make it 924px wide and wrap the text.
    /// </remarks>
    private double RoomBesideFloats => _tableBox.WidthBesideFloats is double space ? Math.Min(ContainerWidth, space) : ContainerWidth;

    private double GetAvailableCellWidth() => GetCellSpace(GetAvailableTableWidth());

    /// <summary>What <paramref name="tableWidth"/> leaves for the columns, without the table's borders and padding and the spacing.</summary>
    private double GetCellSpace(double tableWidth) => tableWidth - GetHorizontalSpacing() * (_columnCount + 1) - _tableBox.ActualBorderLeftWidth - _tableBox.ActualBorderRightWidth
        - _tableBox.ActualPaddingLeft - _tableBox.ActualPaddingRight;

    /// <summary>
    /// How wide the table is from border edge to border edge, once its columns have their widths.
    /// </summary>
    /// <remarks>
    /// A table with no columns is as wide as its border and padding, its own width, or its captions need, whichever is the
    /// widest. Its own is found as that of a table with columns: it may be a percentage, which made it 0px wide, and its
    /// <c>max-width</c> and <c>min-width</c> limit it. As in Chromium, such a table has no spacing in it, unless it has a
    /// <c>width</c> or a <c>min-width</c>, whatever that is.
    /// </remarks>
    private double GetTableWidth()
    {
        if (_columnCount > 0)
            return GetWidthSum();

        double least = _tableBox.ToBorderBoxWidth(_widthSpecified || _tableBox.IsMinWidthSpecified ? GetSpacingAcross() : 0);
        double own = HoldToWidthLimits(_widthSpecified ? GetAvailableTableWidth() : 0);
        return Math.Max(Math.Max(least, own), _captionMinWidth);
    }

    private double GetWidthSum()
    {
        double f = 0f;

        foreach (double t in _columnWidths)
        {
            if (double.IsNaN(t))
                throw new Exception("CssTable Algorithm error: There's a NaN in column widths");
            else
                f += t;
        }

        //Take cell-spacing
        f += GetHorizontalSpacing() * (_columnWidths.Length + 1);

        //Take table borders and padding
        f += _tableBox.ActualBorderLeftWidth + _tableBox.ActualBorderRightWidth + _tableBox.ActualPaddingLeft + _tableBox.ActualPaddingRight;

        return f;
    }

    private static int GetSpan(CssBox b)
    {
        double f = CssLengthParser.ParseNumber(b.GetAttribute("span"), 1);
        return Math.Max(1, Convert.ToInt32(f));
    }

    private double[] GetColumnMinWidths()
    {
        MeasureColumns();
        return _columnMinWidths!;
    }

    private double[] GetColumnMaxWidths()
    {
        MeasureColumns();
        return _columnMaxWidths;
    }

    /// <summary>
    /// How narrow the columns can be together: as the widest of their cells need, or, in the fixed algorithm, as the lengths
    /// say that they are given.
    /// </summary>
    private double GetLeastWidthOfColumns() => IsFixedLayout
        ? GetGivenColumnWidths(availCellSpace: double.NaN).Where(static width => !double.IsNaN(width)).Sum()
        : GetColumnMinWidths().Sum();

    /// <summary>The spacing between the columns and on both sides of them, which a table without cells has as well.</summary>
    private double GetSpacingAcross() => (Math.Max(_columnCount, 1) + 1) * GetHorizontalSpacing();

    /// <summary>
    /// Measures each column's minimum and maximum content widths from the cells in it, once a
    /// layout.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS 2.1 §17.5.2.2: a column is at least as wide as its cells' minimum content width, the
    /// width their content needs not to overflow them, and a cell spanning columns needs them, with
    /// the spacing between them, to be as wide as it together. The cells in one column are measured
    /// first. Then each cell spanning columns, those spanning fewer first, shares out over its
    /// columns what they lack of its widths (see <see cref="ShareOut"/>).
    /// </para>
    /// <para>
    /// A spanning cell's minimum went on its last column alone, less what the columns before it had
    /// so far, and was its longest word alone; its maximum was split evenly over its columns. In a
    /// table with <c>width: 100px</c>, a cell spanning two columns and holding a 40-letter word,
    /// over a row of two cells holding an x, made the columns 50px and 320px wide, where browsers
    /// make each 160px; with a 400px block in it the table stayed 100px wide, and the block ran out
    /// of it.
    /// </para>
    /// </remarks>
    private void MeasureColumns()
    {
        if (_columnMinWidths != null)
            return;

        int count = _columnWidths.Length;
        var mins = new double[count];
        var maxes = new double[count];
        var spanning = new List<(CssBox Cell, int First, int Last)>();

        foreach (CssBox row in SizingRows)
        {
            foreach (CssBox cell in row.Boxes)
            {
                if (!TakesColumns(cell))
                    continue;

                int first = GetCellRealColumnIndex(row, cell);
                int last = Math.Min(first + GetColSpan(cell), count) - 1;

                if (first > last)
                    continue;

                if (first < last)
                {
                    spanning.Add((cell, first, last));
                    continue;
                }

                Measure(cell, out double min, out double max);
                mins[first] = Math.Max(mins[first], min);
                maxes[first] = Math.Max(maxes[first], max);
            }
        }

        // A column given a length is that wide at most, unless its cells need more.
        for (int i = 0; i < count; i++)
            maxes[i] = Math.Max(mins[i], double.IsNaN(_columnLengths[i]) ? maxes[i] : _columnLengths[i]);

        foreach (var (cell, first, last) in spanning.OrderBy(static s => s.Last - s.First).ThenBy(static s => s.First))
        {
            Measure(cell, out double min, out double max);
            double spacing = (last - first) * GetHorizontalSpacing();
            var (length, percentage) = GetOwnWidth(cell);
            bool hasLength = !double.IsNaN(length);

            if (hasLength)
                max = Math.Max(min, length);

            if (!double.IsNaN(percentage))
                SharePercentageOut(percentage, first, last, maxes);

            ShareOut(min - spacing, first, last, mins, maxes, mins);

            for (int i = first; i <= last; i++)
                maxes[i] = Math.Max(maxes[i], mins[i]);

            ShareOut(max - spacing, first, last, mins, maxes, maxes, widensLengths: hasLength);
        }

        // The percentages together are 100% at most, and the later columns get what is left of it.
        double left = 1;
        for (int i = 0; i < count; i++)
        {
            if (!HasPercentage(i))
                continue;

            _columnPercentages[i] = Math.Min(_columnPercentages[i], left);
            left -= _columnPercentages[i];
        }

        _columnMinWidths = mins;
        _columnMaxWidths = maxes;

        // In the fixed algorithm, the content of a cell makes its column no wider at the least.
        void Measure(CssBox cell, out double min, out double max)
        {
            MeasureCell(cell, out min, out max);

            if (IsFixedLayout)
                min = 0;
        }
    }

    /// <summary>
    /// A cell's minimum content width, and its maximum, at least as wide, both within its <c>min-width</c> and
    /// <c>max-width</c> (see <see cref="CssBox.HoldCellWidth"/>).
    /// </summary>
    /// <remarks>
    /// The minimum is the min-content width, which <see cref="CssBox.GetMinMaxWidth"/> measures with
    /// the widths of the boxes in the cell. It was the width of the longest word, at first alone, and a
    /// block with a width of its own counted for nothing: a table with <c>width: 100px</c> stayed 100px
    /// wide around a 400px block in a cell, and the block ran out of it. Then it was that at the least,
    /// and a cell was as wide as an 80px word that runs out of a 30px block, where browsers make it as
    /// wide as the block. Beside a cell with a line that does not wrap, the table was too wide by that.
    /// </remarks>
    private static void MeasureCell(CssBox cell, out double min, out double max)
    {
        cell.GetMinMaxWidth(out double minContentWidth, out double maxContentWidth);
        min = double.IsNaN(minContentWidth) ? 0 : minContentWidth;
        max = Math.Max(min, double.IsNaN(maxContentWidth) ? 0 : maxContentWidth);

        min = cell.HoldCellWidth(min);
        max = cell.HoldCellWidth(max);
    }

    /// <summary>
    /// Shares the percentage of a cell spanning the columns <paramref name="first"/> to
    /// <paramref name="last"/> out over those of them without one: what the others leave of it, in
    /// proportion to their maximums, or evenly if none has any content.
    /// </summary>
    private void SharePercentageOut(double percentage, int first, int last, double[] maxes)
    {
        double sum = 0;
        int columns = 0;

        for (int i = first; i <= last; i++)
        {
            if (HasPercentage(i))
            {
                percentage -= _columnPercentages[i];
                continue;
            }

            if (Kind(i) == NoKind)
                continue;

            sum += maxes[i];
            columns++;
        }

        // Shares of one percentage may add up to a little less than it.
        if (percentage < 1e-9)
            return;

        for (int i = first; i <= last; i++)
        {
            if (Kind(i) is LengthKind or OtherKind)
                _columnPercentages[i] = percentage * (sum > 0 ? maxes[i] / sum : 1.0 / columns);
        }
    }

    /// <summary>
    /// Widens the columns <paramref name="first"/> to <paramref name="last"/> in
    /// <paramref name="widths"/> until together they are <paramref name="width"/> wide. The width
    /// is shared out as CSS Tables 3 shares a table's width out over its columns: from their
    /// minimums in <paramref name="mins"/>, first the columns given a percentage, up to that of
    /// <paramref name="width"/>, then those given a length, up to it, then the others, up to their
    /// maximums in <paramref name="maxes"/>, each in proportion to what it has yet to take. Past
    /// that, the others take the rest, in proportion to their maximums, or evenly if none has any
    /// content; with no such column, those given a length take it likewise, unless
    /// <paramref name="widensLengths"/> is false; and with none of those either, those given a
    /// percentage, in proportion to it.
    /// </summary>
    private void ShareOut(double width, int first, int last, double[] mins, double[] maxes, double[] widths, bool widensLengths = true)
    {
        // For each kind of column, in the order they are served: how many there are, what they have
        // yet to take, and what they take the rest in proportion to.
        Span<int> count = stackalloc int[4];
        Span<double> wanted = stackalloc double[4];
        Span<double> weight = stackalloc double[4];
        double room = width;

        for (int i = first; i <= last; i++)
        {
            int kind = Kind(i);
            room -= mins[i];
            count[kind]++;
            wanted[kind] += Goal(i) - mins[i];
            weight[kind] += Weight(i);
        }

        if (!(room > 0))
            return;

        // The part of it each kind gets: all of it, until the room runs out.
        Span<double> part = stackalloc double[4];

        for (int kind = 0; kind < 3; kind++)
        {
            part[kind] = wanted[kind] > 0 ? Math.Min(1, room / wanted[kind]) : 0;
            room = Math.Max(0, room - wanted[kind]);
        }

        int widened = count[OtherKind] > 0 ? OtherKind : widensLengths && count[LengthKind] > 0 ? LengthKind : PercentageKind;

        for (int i = first; i <= last; i++)
        {
            int kind = Kind(i);
            double share = mins[i] + (Goal(i) - mins[i]) * part[kind];

            if (kind == widened)
                share += room * (weight[kind] > 0 ? Weight(i) / weight[kind] : 1.0 / count[kind]);

            widths[i] = Math.Max(widths[i], share);
        }

        double Goal(int i) => HasPercentage(i) ? Math.Max(mins[i], _columnPercentages[i] * width) : maxes[i];
        double Weight(int i) => HasPercentage(i) ? _columnPercentages[i] : maxes[i];
    }

    private const int PercentageKind = 0, LengthKind = 1, OtherKind = 2, NoKind = 3;

    private int Kind(int column) =>
        HasPercentage(column) ? PercentageKind
        : !double.IsNaN(_columnLengths[column]) ? LengthKind
        : _cellStarts[column] ? OtherKind : NoKind;

    private bool HasPercentage(int column) => !double.IsNaN(_columnPercentages[column]);

    // CSS 2.1 §17.6.2: the collapsing border model has no spacing between the cells, which share
    // their borders instead (see ResolveCollapsedBorders). It had -1px, which overlapped cells with
    // 1px borders, and each column after the first took a pixel from the table's width.
    private double GetHorizontalSpacing() => _tableBox.BorderCollapse == CssConstants.Collapse ? 0 : _tableBox.ActualBorderSpacingHorizontal;
    private double GetVerticalSpacing() => _tableBox.BorderCollapse == CssConstants.Collapse ? 0 : _tableBox.ActualBorderSpacingVertical;
}
