using Broiler.CSS;
using System;
using System.Drawing;


namespace Broiler.Layout.Engine;

/// <summary>
/// The heights of a table and of its cells. The <c>height</c> of either is the least it is tall (CSS 2.1 §17.5.3): a row is
/// as tall as the content of its cells needs, and a table as its rows do.
/// </summary>
/// <remarks>
/// <para>
/// Both were laid out as blocks are, which are as tall as their <c>height</c> or <c>max-height</c> says, whatever is in
/// them. Around a 60px block, a cell with <c>height: 20px</c> made its row and the table 20px tall, and what came after the
/// table was drawn over the block, where browsers make the table 60px tall.
/// </para>
/// <para>
/// So a table lays a cell out as tall as its content first (<see cref="LayOutForItsRow"/>), which its rows get their
/// heights from, and finishes it once it has the height of its row (<see cref="FinishInItsRow"/>). Percentages of its
/// height are <c>auto</c> until then, as nothing says how tall the row will be.
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>Whether this box is a table.</summary>
    internal bool IsTable => Display is CssConstants.Table or CssConstants.InlineTable;

    /// <summary>Whether this is the box of a <c>&lt;table&gt;</c>, whatever its <c>display</c>.</summary>
    internal bool IsTableElement => string.Equals(HtmlTag?.Name, "table", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether this table has a height that is known: a length, or a percentage of one that is. Percentages of the heights
    /// of its cells refer to those then, once its rows have theirs. They do not for a <c>min-height</c>, as in browsers.
    /// </summary>
    /// <remarks>
    /// A column and a grid measure the table without its height, and like a row, they lay it out at the one that they give it
    /// (<see cref="HasHeightFromItsContainer"/>). What counts in browsers is whether the table has a <c>height</c> of its own,
    /// and not what that comes to.
    /// </remarks>
    internal bool HasKnownTableHeight =>
        HasHeightFromItsContainer || _isMeasuredForItsColumn || _gridItemLayout is { IsInProgress: true }
            ? !IsAutoSize(OwnHeight)
            : !HasAutoHeight && !IsIntrinsicSizingHeightKeyword(Height)
                && (!Height.Contains('%') || TryGetHeightLimitBasis(out _));

    /// <summary>
    /// How tall this table is at the least, from border edge to border edge, as its last layout found: as its rows are by
    /// what is in them, and its captions, whatever its own <c>height</c>. <see cref="CssLayoutEngineTable.GetLeastWidth"/>
    /// is that for its width.
    /// </summary>
    internal double LeastHeight { get; set; }

    /// <summary>
    /// Whether the container of this table gives it its height in the layout in progress: a flex container that stretches or
    /// flexes it, or a grid that has it fill its area.
    /// </summary>
    /// <remarks>
    /// That is the height of all of the table, where its captions are not in its own <c>height</c>. A table that its row
    /// stretched to 120px was that tall, and its rows were not laid out for it: the cells ended where their content did.
    /// </remarks>
    internal bool HasHeightFromItsContainer => !IsAutoSize(StatedSizes.Height ?? CssConstants.Auto);

    /// <summary>
    /// How tall the captions of this table were together in its last layout. They are in its box, but its <c>height</c> is that
    /// of the table without them (CSS 2.1 §17.4). A table with vertical text is turned with its captions, and has none here.
    /// </summary>
    internal double CaptionsHeight
    {
        get => IsLaidOutOnItsSide ? 0 : _captionsHeight;
        set => _captionsHeight = value;
    }

    private double _captionsHeight;

    /// <summary>
    /// The least height of this table's border box, without its captions: its <c>height</c>, or without one what its
    /// <c>aspect-ratio</c> makes of its width, held to its <c>min-height</c> and <c>max-height</c>; or what its container
    /// gives it. The table is taller if its rows are, whatever its <c>max-height</c>.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.5: a percentage refers to the content height of the containing block where that is known, and is
    /// <c>auto</c> otherwise, which leaves the rows as they are. It was read from the containing block's
    /// <see cref="CssBoxProperties.ActualHeight"/>, which resolves the containing block's own declaration against the
    /// containing block's own size so far and keeps the result: for a <c>display: inline-block; height: 100%</c> still being
    /// laid out that is 0px, and the rows of a <c>height: 100%</c> table in it stayed as short as their content; for a
    /// <c>height: 50%</c> one 50px tall it is 25px, and they came to 25px.
    /// </remarks>
    /// <param name="width">How wide the border box of the table is.</param>
    /// <param name="captions">How tall the captions are together that the <c>height</c> has in it: that of its container does
    /// (<see cref="HasHeightFromItsContainer"/>).</param>
    internal double LeastTableHeight(double width, double captions)
    {
        double height = 0, basis = 0;

        if (!string.IsNullOrEmpty(Height) && Height != CssConstants.Auto && !IsIntrinsicSizingHeightKeyword(Height)
            && (!Height.Contains('%') || TryGetHeightLimitBasis(out basis)))
        {
            height = ParseUsedHeight(Height, basis) - captions;
        }
        else if (!IsLaidOutOnItsSide && TryParseAspectRatio(AspectRatio, out double ratio) && ratio > 0)
        {
            // In Chromium, it is the ratio of the width without the borders and the padding to the height with them, whatever
            // the `box-sizing`.
            height = (width - ToBorderBoxWidth(0)) / ratio - (UsesBorderBoxSizing ? 0 : ToBorderBoxHeight(0));
        }

        if (double.IsNaN(height))
            height = 0;

        return ResolveSpecifiedHeightToBorderBox(HasHeightFromItsContainer ? height : ClampSpecifiedHeightToMinMax(height));
    }

    /// <summary>How tall this cell's border box was in its last layout, as tall as its content.</summary>
    internal double HeightForItsContent { get; private set; }

    /// <summary>
    /// Whether this cell has yet to be laid out at the height of its row, because something in it refers to that.
    /// </summary>
    private bool _awaitsItsRow;

    /// <summary>
    /// Whether this cell is being laid out for its row, and percentages of its height will be known: of the height of the
    /// row where the cell or the table has a <c>height</c>, and of nothing else that makes the row taller, as in browsers.
    /// </summary>
    private bool _measuresForAKnownHeight;

    /// <summary>Whether a table is laying this cell out, so that its own <c>height</c> does not say how tall it is.</summary>
    internal bool IsLaidOutByItsTable => HeightFromItsRow is not null;

    /// <summary>
    /// Lays this cell out for its row: as tall as its content, or as its <c>height</c> if that is a length and more.
    /// </summary>
    /// <param name="tableHasHeight">Whether the table has a height that is known.</param>
    internal void LayOutForItsRow(ILayoutEnvironment g, bool tableHasHeight)
    {
        bool hasOwnHeight = TryGetOwnHeight(out double ownHeight);
        _awaitsItsRow = false;

        // The lines of vertical text are as long as the cell is tall, and block layout finds that out by itself.
        if (IsLaidOutOnItsSide)
        {
            PerformLayout(g);
        }
        else
        {
            _measuresForAKnownHeight = hasOwnHeight || tableHasHeight;
            _awaitsItsRow = _measuresForAKnownHeight && RefersToItsHeight(this, hasOwnHeight);

            HeightFromItsRow = CssConstants.Auto;
            PerformLayout(g);
            HeightFromItsRow = null;

            _measuresForAKnownHeight = false;
        }

        HeightForItsContent = ActualBottom - Location.Y;

        if (hasOwnHeight)
            ActualBottom = Math.Max(ActualBottom, Location.Y + ownHeight);
    }

    /// <summary>
    /// Finishes this cell, which its table has made as tall as its row: gives the percentages in it their size, aligns its
    /// content, and places what is positioned against it.
    /// </summary>
    internal void FinishInItsRow(ILayoutEnvironment g)
    {
        double height = ActualBottom - Location.Y;

        if (_awaitsItsRow)
        {
            _awaitsItsRow = false;

            // Where the table alone has a height, browsers do so only for a cell that its row has made taller. Percentages
            // stay `auto` in the cell that the row has its height from, however far down the page it has lost some
            // hundredths of a pixel.
            bool isKnown = height > 0 && (TryGetOwnHeight(out _) || height > HeightForItsContent + 0.1);

            if ((isKnown || HasUnfinishedContent || NeedsLayoutAtItsHeight) && !LeavesItsRowToALaterLayout())
                LayOutInItsRow(g, isKnown ? height : null);
        }

        AlignContentInItsRow(height - HeightForItsContent);
        LayOutAbsposAgainstResolvedHeight(g);
    }

    /// <summary>
    /// Whether this cell leaves its layout at the height of its row to the next layout of a box around its table: a cell, or an
    /// item of a flex container or a grid. That box gets one then.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The cell is as tall either way. Laid out for good in a layout that is followed by another, it would double the work for
    /// each table of a nest with <c>height: 100%</c>.
    /// </para>
    /// <para>
    /// But the line that an inline table is on goes by where the text in its cells is, and so does the height of the box around,
    /// unless that is an item that its column stretches. Such a cell is laid out for good in the first layout of that box. In
    /// one that is part of the first layout of another box, it is not, as that would double the work as well.
    /// </para>
    /// </remarks>
    private bool LeavesItsRowToALaterLayout()
    {
        CssBox? item = FindItemLaidOutAgain(), stretched = ItemLaidOutAgainByAStretch(), inner = null;
        bool setsABaseline = false;

        for (CssBox? box = LaidOutIn; box is not null; box = box.LaidOutIn)
        {
            // What has waited in a column is laid out for the item that it has waited for.
            box = box._hasWaitedFor ?? box;
            setsABaseline |= box.Display is CssConstants.InlineTable or "inline-flex" or "inline-grid";

            if (box != item && !box.IsLaidOutProvisionally)
                continue;

            if (setsABaseline && box != stretched && inner is null)
            {
                inner = box;
                continue;
            }

            inner ??= box;
            inner.NeedsLayoutAtItsHeight = inner.HasUnfinishedContent = true;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Lays this cell out again where it is, with a <c>height</c> that makes it <paramref name="height"/> tall for the
    /// percentages in it, or with none for those to refer to. It keeps the size it has.
    /// </summary>
    private void LayOutInItsRow(ILayoutEnvironment g, double? height)
    {
        SizeF size = Size;
        double edges = ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth;

        // From where the row has it. The layout moves it from there again if it is positioned relatively.
        Location = PlacedAt;
        Size = new SizeF(size.Width, 0);

        HeightFromItsRow = height is { } known
            ? FormatCssPx(StatedHeight(UsesBorderBoxSizing ? known : Math.Max(0, known - edges))) : CssConstants.Auto;
        _measuresForAKnownHeight = height is null;
        PerformLayout(g);
        (HeightFromItsRow, _measuresForAKnownHeight) = (null, false);

        HeightForItsContent = ActualBottom - Location.Y;
        Size = size;
    }

    /// <summary>
    /// Moves the content of this cell to where its <c>align-content</c> has it in its row, or without one its
    /// <c>vertical-align</c> (CSS Box Alignment 3 §5.3, §6.2).
    /// </summary>
    /// <param name="room">How much taller the cell is than its content, or shorter if less than nothing.</param>
    /// <remarks>
    /// The room was what is below the lowest box or word in the cell, and not below its content. That box could be one that
    /// runs out of the block it is in, and the last line of a text may be taller than its words: in a table with
    /// <c>line-height: 30px</c>, a cell aligned <c>middle</c> had its text 3.5px too low, without a taller cell beside it.
    /// </remarks>
    private void AlignContentInItsRow(double room)
    {
        string alignment = AlignContent?.Trim().ToLowerInvariant() ?? string.Empty;
        string position = StripSafeUnsafe(alignment);

        double part = position is "" or CssConstants.Normal
            ? VerticalAlign switch
            {
                CssConstants.Middle => 0.5,
                CssConstants.Bottom => 1,
                _ => 0,
            }
            : position switch
            {
                "center" or "space-around" or "space-evenly" => 0.5,
                "end" or "flex-end" => 1,
                _ => 0,
            };

        // Content that is taller than the cell starts at its top, unless it says that it may go above that.
        if (part == 0 || Math.Abs(room) < 0.01 || room < 0 && !alignment.StartsWith("unsafe ", StringComparison.Ordinal))
            return;

        foreach (CssBox child in Boxes)
        {
            // What its own `top` or `bottom` places does not go with the content.
            bool placesItself = child.Position is CssConstants.Absolute or CssConstants.Fixed
                && !(child.Top is null or CssConstants.Auto && child.Bottom is null or CssConstants.Auto);

            if (!placesItself)
                child.OffsetTopInFlow(room * part);
        }
    }

    /// <summary>
    /// The height that a length for its <c>height</c> gives the border box of this cell, or of a row, as its
    /// <c>box-sizing</c> has it. A percentage is one of the table's height, and gives it none before the rows have theirs.
    /// </summary>
    /// <param name="holdsToLimits">Whether it is to be held to the <c>min-height</c> and <c>max-height</c>, which do not hold
    /// the cell itself.</param>
    internal bool TryGetOwnHeight(out double borderBoxHeight, bool holdsToLimits = false)
    {
        borderBoxHeight = 0;

        // What the box declares, also while its table has a cell read another height.
        string height = SpecifiedHeightOnThePage;
        if (!IsSizeConstraintLength(height) || height.Contains('%'))
            return false;

        double length = ParseLengthWithLineHeight(height, 0);
        if (holdsToLimits)
            length = ResolveDeclaredBlockSizeBounds(percentBasis: double.NaN).Clamp(length);

        borderBoxHeight = ResolveSpecifiedHeightToBorderBox(length);
        return double.IsFinite(borderBoxHeight);
    }

    /// <summary>
    /// Whether a percentage in <paramref name="box"/>, which is this cell or a box in it without a height of its own to
    /// refer to, is one of the height of this cell. What is positioned against the cell is placed by it in the end
    /// (<see cref="LayOutAbsposAgainstResolvedHeight"/>), and is none.
    /// </summary>
    private bool RefersToItsHeight(CssBox box, bool hasOwnHeight)
    {
        foreach (CssBox child in box.Boxes)
        {
            if (child.Display == CssConstants.None || child.Position is CssConstants.Absolute or CssConstants.Fixed)
                continue;

            bool isSizedByIt = IsPercentage(child.HeightOnThePage)
                || IsPercentage(child.MinHeightOnThePage) || IsPercentage(child.MaxHeightOnThePage)
                || hasOwnHeight && child.IsLaidOutOnItsSide && IsAutoSize(child.HeightOnThePage);
            bool isMovedByIt = child.Position == CssConstants.Relative && (IsPercentage(child.Top) || IsPercentage(child.Bottom));

            if (isMovedByIt || isSizedByIt && !(hasOwnHeight && child.IsSizedByTheOwnHeightOfItsCell))
                return true;

            bool hasNoHeight = child.HtmlTag == null || child.IsInlineNonReplaced || child.IsBlockifiedInlineSplit;
            if (hasNoHeight && RefersToItsHeight(child, hasOwnHeight))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether percentages of the height of a cell are those of the length it has for its <c>height</c>, where it has one,
    /// and not of the height of its row: those that size an image, or another replaced element.
    /// </summary>
    /// <remarks>
    /// So browsers have it, and an image has one size in both layouts of the cell. As <c>auto</c> in the first, an image
    /// with <c>height: 100%</c> would make a cell with <c>height: 20px</c> as tall as the image is by nature.
    /// </remarks>
    private bool IsSizedByTheOwnHeightOfItsCell => IsReplaced && !IsFormControl;

    /// <summary>
    /// The content height of <paramref name="containingBlock"/> that percentages for the height of this box refer to
    /// already while the block is a cell laid out for its row: what the length that the cell has for its <c>height</c>,
    /// within its limits, leaves of it. They do for an image, then and after (<see cref="IsSizedByTheOwnHeightOfItsCell"/>),
    /// and for a box with vertical text only then (<see cref="LineLengthInItsCell"/>).
    /// </summary>
    private bool TryGetOwnHeightOfCell(CssBox containingBlock, out double contentHeight)
    {
        contentHeight = 0;

        if (containingBlock.Display != CssConstants.TableCell || containingBlock.IsLaidOutOnItsSide
            || !(IsSizedByTheOwnHeightOfItsCell || IsLaidOutOnItsSide && containingBlock.HasAutoHeight)
            || !containingBlock.TryGetOwnHeight(out double height, holdsToLimits: true))
        {
            return false;
        }

        contentHeight = Math.Max(0, height
            - containingBlock.ActualPaddingTop - containingBlock.ActualPaddingBottom
            - containingBlock.ActualBorderTopWidth - containingBlock.ActualBorderBottomWidth);
        return true;
    }

    /// <summary>
    /// How long the lines of this box may be if it has vertical text and is in a cell: as long as the length that the cell
    /// has for its <c>height</c> while it is laid out for its row, and as the row is tall when the cell is laid out at the
    /// height of that. In a cell without one, as long as in any block (<see cref="TryGetLineLengthInAnAutoHeight"/>). Null for
    /// any other box.
    /// </summary>
    /// <remarks>
    /// The lines were as long as the cell is wide, and ran out of it at the bottom.
    /// </remarks>
    internal double? LineLengthInItsCell()
    {
        if (!IsLaidOutOnItsSide || !HasTurnedLimits())
            return null;

        CssBox cell = ContainingBlock;
        while (cell is { HtmlTag: null, ParentBox: not null } && cell.Display != CssConstants.TableCell)
            cell = cell.ContainingBlock;

        return cell.IsLaidOutByItsTable
            && (TryGetPercentageBlockSizeBasis(out double length) || TryGetLineLengthInAnAutoHeight(out length)) ? length : null;
    }

    /// <summary>
    /// Whether this box makes the row it is in no taller than its padding, borders and <c>min-height</c> are: a block with
    /// a percentage for its height that scrolls, in a cell whose height will be known (CSS Tables 3). It is to take the room
    /// that the row leaves it. With what is in it counted, the row would grow until nothing scrolls.
    /// </summary>
    private bool OnlyTakesTheRoomInItsRow =>
        ScrollsDown && !IsTable
        && Float == CssConstants.None && !StretchesHeight
        && ContainingBlock is { _measuresForAKnownHeight: true };
}
