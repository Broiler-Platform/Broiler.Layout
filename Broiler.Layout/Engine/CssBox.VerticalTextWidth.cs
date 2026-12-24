using System;
using System.Collections.Generic;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// How wide a box with vertical text is, for a box around it that has none and is measured by it.
/// </summary>
/// <remarks>
/// <para>
/// How wide any other box is by its content follows from its words, without a layout
/// (<see cref="CssBoxHelper.GetMinMaxSumWords"/>). Those of vertical text tell how long its lines are, which is the height of the
/// box. How wide the lines are side by side shows only once they are broken at that height (CSS Writing Modes 4 §7.3).
/// </para>
/// <para>
/// Measured as any other, such a box was as wide as its text is long: in a flex row, "Label" took 48px, where browsers give it the
/// 20px of its one line. A float around one with a <c>width</c> and a <c>height</c> was as wide as the box is high.
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>
    /// Whether this box is measured from outside, across its lines: whether they go down a box around it whose own lines do not
    /// (<see cref="HasLinesAcrossItsContainer"/>), and it is not on its side now, where it asks how long they are.
    /// </summary>
    /// <remarks>
    /// Not a cell, which only its table lays out, nor an inline box, whose text is on the lines around it here.
    /// </remarks>
    internal bool IsMeasuredAcrossItsLines =>
        !InVerticalFrameLayout && HasLinesAcrossItsContainer
        && (Float != CssConstants.None || Display is not (CssConstants.Inline or CssConstants.TableCell));

    /// <summary>
    /// How wide this box is on the page (<see cref="IsMeasuredAcrossItsLines"/>), from border edge to border edge, before its
    /// limits hold it: its <c>width</c>, unless that is a percentage, goes by the content or is left out by
    /// <paramref name="ignoresItsWidth"/>, and otherwise as its lines need.
    /// </summary>
    internal double WidthAcrossItsLines(bool ignoresItsWidth)
    {
        if (HasLengthForItsWidthOnThePage && (!ignoresItsWidth || IsRowFlexContainer() && FlexWrap is not ("wrap" or "wrap-reverse")))
        {
            return Math.Max(Math.Max(ToBorderBoxWidth(0), WidthForColumns()),
                ResolveSpecifiedWidthToBorderBox(ParseLengthWithLineHeight(WidthOnThePage, ContainingBlock.Size.Width)));
        }

        double? contentHeight = HeightInItsFlexRow();
        double room = RoomForVerticalLines();

        if (_widthAcrossItsLines is not { } known
            || known.LayoutPass != LayoutPass || known.ContentHeight != contentHeight || known.Room != room)
        {
            // Once the page is laid out, another layout would move what is in the box.
            if (_layoutRoot is null)
                return HeightOfContent;

            known = (LayoutPass, contentHeight, room, LayOutForItsWidth(LayoutEnvironment, contentHeight));
            _widthAcrossItsLines = known;
        }

        return known.Width;
    }

    /// <summary>Whether this box has a length for its <c>width</c>, which that comes to whatever is in the box and around it.</summary>
    private bool HasLengthForItsWidthOnThePage =>
        IsSizeConstraintLength(WidthOnThePage) && !IsPercentageWidth(WidthOnThePage);

    /// <summary>
    /// How high the content box of this item of a flex row will be, if that is known before the row has laid its items out: with a
    /// length for its <c>height</c>, or where a row with a height stretches it. Else null, as for any other box.
    /// </summary>
    private double? HeightInItsFlexRow()
    {
        if (!IsFlexItem() || !ParentBox!.IsRowFlexContainer())
            return null;

        double? height = ParentBox.HeightForPercentages(ParentBox.TryGetDefiniteContentHeight());

        // Another row can stretch this one.
        if (height is null && ParentBox.TryGetHeightInItsRow(out double stretched))
            height = stretched;

        return ParentBox.ResolveFlexItemDefiniteCrossContentHeight(this, height);
    }

    /// <summary>
    /// What <see cref="WidthAcrossItsLines"/> has found: in which layout of the page, for which height of the content box, if the
    /// flex row around the box gives it one, and in how much room for its lines.
    /// </summary>
    private (long LayoutPass, double? ContentHeight, double Room, double Width)? _widthAcrossItsLines;

    /// <summary>
    /// How high the rows are together that this item of a grid is in, for the lines of its vertical text, as far as the grid knows
    /// that before it sizes its columns (<see cref="FindRoomForVerticalLines"/>), and in which layout of the page.
    /// </summary>
    private (long LayoutPass, double Height)? _heightOfItsRows;

    /// <summary>
    /// The <see cref="_heightOfItsRows"/> of the layout in progress, or of the last one, or null where no grid has found it in that.
    /// </summary>
    private double? HeightOfItsRows => _heightOfItsRows is { } known && known.LayoutPass == LayoutPass ? known.Height : null;

    /// <summary>
    /// Finds how long the lines of the items with vertical text can be, before the columns of this grid are sized by how wide that
    /// makes the items (CSS Grid §12.1): as long as the rows are high that an item is in, if each has a length for that, and else
    /// as the grid is high, or of any length if that is not known.
    /// </summary>
    private void FindRoomForVerticalLines(
        List<GridPlacement> placements, List<GridTrackSpec> rowSpecs, GridTrackSpec implicitRow, int explicitRowStart)
    {
        foreach (var placement in placements)
        {
            if (!placement.Item.HasLinesAcrossItsContainer)
                continue;

            double? gridHeight = TryGetDefiniteBlockContentHeight(out double definite) ? definite : HeightInItsFlexRow();
            double basis = gridHeight ?? 0;
            double height = (placement.RowSpan - 1) * ResolveGridGap(RowGap, basis);

            for (int row = placement.PlacedRow; row < placement.PlacedRow + placement.RowSpan; row++)
            {
                int track = row - explicitRowStart;
                var most = track >= 0 && track < rowSpecs.Count ? rowSpecs[track].Max : implicitRow.Max;
                height += ResolveEffective(most, basis, gridHeight is not null) is (GridSizeKind.Fixed, var length)
                    ? length : double.PositiveInfinity;
            }

            placement.Item._heightOfItsRows = (LayoutPass, double.IsPositiveInfinity(height) ? gridHeight ?? height : height);
        }
    }

    // Whether the layout in progress of this box is the one that finds how wide its lines make it (LayOutForItsWidth).
    private bool _isLaidOutForItsWidth;

    /// <summary>
    /// Lays this box out as wide as its lines need, and <paramref name="contentHeight"/> high or else as high as they are long, and
    /// returns how wide they make it, from border edge to border edge.
    /// </summary>
    /// <remarks>
    /// This is a layout of its own, of this box (<see cref="_layoutRoot"/>), and the boxes around it lay it out again later. On a
    /// line it is laid out as a part of that, so it is a block here. With a length for its <c>width</c>, it is laid out in that, and
    /// what counts is how far its content reaches there, as browsers have it: the text of a block no further than without, but the
    /// one line of a flex container across all of it.
    /// </remarks>
    private double LayOutForItsWidth(ILayoutEnvironment g, double? contentHeight)
    {
        var (display, stated, layoutRoot, documentExtent) = (Display, StatedSizes, _layoutRoot, g.ActualSize);
        int measurementDepth = _contentMeasurementDepth;

        try
        {
            (_isLaidOutForItsWidth, _contentMeasurementDepth) = (true, 0);

            if (!HasLengthForItsWidthOnThePage && !IsSizeByContent(WidthOnThePage))
                StateWidth(CssConstants.Auto);

            if (contentHeight is { } height)
                StateBorderBoxHeight(ToBorderBoxHeight(height));

            Display = display switch
            {
                CssConstants.InlineBlock => CssConstants.Block,
                "inline-flex" => "flex",
                "inline-grid" => "grid",
                _ => display,
            };

            _layoutRoot = this;
            PerformLayout(g);

            // An aspect ratio makes a width of how long the lines are, if that is more, and beside a `width` in any case.
            if (!HasLengthForItsWidthOnThePage)
                return HeightBeforeItsLimits ?? HeightOfContent;

            using var frame = new VerticalFrameLayout();
            return TryGetHeightOfItsRatio(Size.Height, out double byRatio) ? byRatio : HeightOfContent;
        }
        finally
        {
            (_isLaidOutForItsWidth, _contentMeasurementDepth) = (false, measurementDepth);
            (Display, StatedSizes, _layoutRoot, g.ActualSize) = (display, stated, layoutRoot, documentExtent);

            // Its `auto` margins are nothing to who measures it.
            SetSolvedSideMargins(null, null);
        }
    }
}
