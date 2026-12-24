using Broiler.CSS;
using System;
using System.Collections.Generic;
using System.Drawing;


namespace Broiler.Layout.Engine;

internal partial class CssBox : CssBoxProperties, IDisposable
{
    /// <summary>
    /// PROTOTYPE (BROILER_VERTICAL_FLOW): see
    /// <see cref="CssBoxProperties.WillBeVerticalTransposed"/>.  Walk up the box
    /// tree: the first vertical-writing-mode ancestor (or this box) whose own
    /// parent is NOT vertical is a rotation root and transposes this box.  An
    /// out-of-flow ancestor establishes its own rotation context, so if one is
    /// reached before any vertical root, the rotation of a further vertical
    /// ancestor does not reach this box — matching the runtime, where an abspos
    /// item in a vertical container is left untransposed (its container's
    /// rotation skips it and it is not a root itself).
    /// </summary>
    protected override bool WillBeVerticalTransposed()
    {
        if (!VerticalFlowPrototype.Enabled)
            return false;
        for (CssBox? ctx = this; ctx != null; ctx = ctx.ParentBox)
        {
            bool ctxVertical = IsVerticalWritingMode(ctx.WritingMode);
            bool parentVertical = ctx.ParentBox != null
                && IsVerticalWritingMode(ctx.ParentBox.WritingMode);
            if (ctxVertical && !parentVertical)
                return true;
            if (ctx.Position == CssConstants.Absolute || ctx.Position == CssConstants.Fixed)
                return false;
        }
        return false;
    }

    /// <summary>Whether this box, if it is vertical and the one around it is not, makes the whole page vertical.</summary>
    private bool EstablishesPrincipalWritingMode => ParentBox == null
        || (HtmlTag is { } tag
            && (tag.Name.Equals("body", StringComparison.OrdinalIgnoreCase)
                || tag.Name.Equals("html", StringComparison.OrdinalIgnoreCase)));

    /// <summary>What a host gives as the height of a view that is as high as the page turns out to be.</summary>
    private const float UnlimitedHeight = 99999;

    /// <summary>
    /// How long the lines of a page may be that is vertical as a whole, with the margins of this box: as long as the view
    /// is high, less what the boxes around this one take of it (CSS Writing Modes 4 §7.3). Null for any other box, and in
    /// a view without a height of its own.
    /// </summary>
    /// <remarks>
    /// They were as long as the view is wide, and ran out of it at the bottom.
    /// </remarks>
    private double? PrincipalLineLength()
    {
        if (!HasVerticalLines() || !EstablishesPrincipalWritingMode || IsVerticalWritingMode(ParentBox?.WritingMode)
            || LayoutEnvironment is not { ViewportSize.Height: > 0 and < UnlimitedHeight })
        {
            return null;
        }

        double length = LayoutEnvironment.ViewportSize.Height;
        for (CssBox? outer = ParentBox; outer != null; outer = outer.ParentBox)
        {
            length -= outer.ActualMarginTop + outer.ActualBorderTopWidth + outer.ActualPaddingTop
                + outer.ActualPaddingBottom + outer.ActualBorderBottomWidth + outer.ActualMarginBottom;
        }

        return length;
    }

    /// <summary>
    /// Whether this box has vertical text and the box around it has not, so that its lines go across those of that box (an
    /// orthogonal flow, CSS Writing Modes 4 §7.3). Not one that makes the whole page vertical (<see cref="PrincipalLineLength"/>).
    /// </summary>
    internal bool HasLinesAcrossItsContainer =>
        IsLaidOutOnItsSide && HasTurnedLimits() && !EstablishesPrincipalWritingMode;

    /// <summary>
    /// How high the box around this one is if the lines of this one go down it (<see cref="HasLinesAcrossItsContainer"/>), which
    /// is what a percentage for their length refers to. The height of a cell is the length it has for its <c>height</c> while it
    /// is laid out for its row, and then that of the row. Where the height is not known, a percentage is one of the room that
    /// <see cref="TryGetLineLengthInAnAutoHeight"/> gives the lines, and in a grid of the height that the rows have by this item.
    /// Null for any other box, and where the height is neither known nor needed.
    /// </summary>
    /// <remarks>
    /// The lines were as long as the box around them is wide wherever that has a height, and ran out of it: centred in a flex row
    /// 300px wide and 100px high, a label of 48px was 300px high, and began 100px above the row.
    /// </remarks>
    internal double? LineLengthInItsContainer()
    {
        if (!HasLinesAcrossItsContainer)
            return null;

        if (IsPercentageWidth(Width) && HeightOfItsRows is { } rows)
        {
            if (rows < double.PositiveInfinity)
                return rows;

            EnsureDescendantWordsMeasured(LayoutEnvironment);
            GetContentMinMaxWidth(out _, out double longest);
            return longest;
        }

        return TryGetPercentageBlockSizeBasis(out double length)
            || IsPercentageWidth(Width) && TryGetLineLengthInAnAutoHeight(out length) ? length : null;
    }

    /// <summary>
    /// Whether the lines of this box's text are turned after they have been laid out. The box is laid out on its side until
    /// then, as wide as it is high on the page.
    /// </summary>
    private bool HasVerticalLines() => IsVerticalWritingMode(WritingMode) && WillBeVerticalTransposed();

    /// <inheritdoc/>
    /// <remarks>
    /// Not those of an image or a canvas in vertical text. Its natural size is not turned, and its limits hold that; an image
    /// is drawn as wide and as high as it is measured, too.
    /// </remarks>
    internal override bool HasTurnedLimits() => HasVerticalLines() && !IsImage && IntrinsicReplacedSize is null;

    private CssRect[]? _unturnedWords;

    /// <summary>Puts the pieces that are drawn in the place of the words, which the next layout needs again.</summary>
    private void ReplaceWordsByPieces()
    {
        if (_unturnedWords is not null)
            return;

        _unturnedWords = [.. Words];
        Words.Clear();
        foreach (CssRect word in _unturnedWords)
        {
            if (word is CssRectWord { VerticalPieces: { } pieces })
                Words.AddRange(pieces);
            else
                Words.Add(word);
        }
    }

    /// <summary>Puts the words back as they were before their lines were turned. Lines break between words, not between pieces.</summary>
    private void RestoreUnturnedWords()
    {
        if (_unturnedWords is null)
            return;

        Words.Clear();
        Words.AddRange(_unturnedWords);
        _unturnedWords = null;
    }

    /// <summary>
    /// PROTOTYPE (BROILER_VERTICAL_FLOW), Stage 1: rotate this vertical
    /// writing-mode root's subtree from the logical horizontal layout frame
    /// into physical space.  The inline axis (laid out left→right) becomes
    /// top→bottom; the block axis (laid out top→bottom) becomes left→right
    /// for <c>vertical-lr</c> or right→left for <c>vertical-rl</c>.
    ///
    /// Positions and box/line rectangle extents are swapped, and the pieces
    /// the words were cut into when they were measured (<see cref="VerticalText"/>)
    /// take the place of the words.
    /// </summary>
    internal void ApplyVerticalWritingModeFlow()
    {
        // Capture the root's logical origin and block extent (its logical
        // height) before any coordinate is rewritten.  For vertical-rl the
        // block extent is mirrored so the first line sits at the right edge.
        float rootX = Location.X;
        float rootY = Location.Y;
        double logicalBlockExtent = ActualBottom - Location.Y;
        bool mirror = WritingMode is "vertical-rl" or "sideways-rl";

        // sideways-lr is the one vertical mode whose inline axis runs
        // bottom→top (CSS Writing Modes 4 §3.1): its block flow is left→right
        // like vertical-lr (so it is NOT `mirror`), but the first inline
        // position sits at the *bottom* and later characters stack upward, and
        // its glyphs face the opposite way (rotated 90° counter-clockwise —
        // handled at paint in FragmentTreeBuilder). The logical frame laid the
        // inline axis out left→right as usual; flip it about the box's inline
        // extent (its physical height = the pre-rotation frame width) so the
        // run reads bottom→top. Every other vertical mode keeps inline top→bottom.
        bool sidewaysLr = string.Equals(WritingMode?.Trim(), "sideways-lr", StringComparison.OrdinalIgnoreCase);
        double logicalInlineExtent = Size.Width;

        // Where the rotated root's border-box sits horizontally depends on whether
        // its writing mode is the *principal* (viewport) writing mode or a local
        // orthogonal flow:
        //
        //  • Principal writing mode — a vertical-rl root/body whose value
        //    propagates to the viewport (CSS Writing Modes §3.1). The whole page's
        //    block flow runs right→left, so its content begins at the viewport's
        //    right edge. This logical frame shrink-wrapped the root to its content
        //    width and left-aligned it, so shift the rotated subtree right until
        //    the root's block-start (right) edge meets the containing block's
        //    content-right — putting the first block at the top-right corner.
        //
        //  • Local orthogonal flow — a vertical-rl block nested inside a
        //    horizontal-tb (or vertical-lr) containing block. Its border-box is
        //    placed by that containing block's own flow (inline-start / left for an
        //    LTR horizontal container), independent of the box's own writing mode;
        //    Chromium left-aligns such a box even with a definite width. Its
        //    block-start being on the right only governs where its *content* flows
        //    (right→left, handled by the `mirror` transform on descendants and
        //    words below), not where the box itself is positioned — so no shift,
        //    but for what its side margins come to by the width it has now.
        //
        // The rotation-root test (this box vertical, its parent not) already
        // guarantees a `<body>` reaches here only when its parent `<html>` is
        // horizontal-tb, i.e. exactly when the body's writing mode propagates to
        // the viewport — so "root element or body" is the principal-WM signal.
        // Out-of-flow and inline-level roots are positioned by their own machinery
        // (abspos self-alignment, the inline formatting context) and keep offset 0,
        // the auto margins of a box between its insets apart. So does a float, which
        // is placed again once it is turned (PlaceFloatAgain).
        bool establishesPrincipalWm = EstablishesPrincipalWritingMode;

        double blockOffset = 0;
        if (mirror && establishesPrincipalWm
            && Position != CssConstants.Absolute && Position != CssConstants.Fixed
            && Display != CssConstants.InlineBlock
            && Display != "inline-flex" && Display != "inline-grid"
            && ContainingBlock is { } cb)
        {
            double cbContentRight = cb.Location.X + cb.Size.Width
                - cb.ActualPaddingRight - cb.ActualBorderRightWidth;
            double desiredRootRight = cbContentRight - ActualMarginRight;
            double currentRootRight = PlacedAt.X + logicalBlockExtent;

            blockOffset = desiredRootRight - currentRootRight;
        }
        else if (!establishesPrincipalWm)
        {
            blockOffset = SolveSideMarginsOnceTurned(logicalInlineExtent, logicalBlockExtent);
        }

        TransformVerticalSubtree(this, rootX, rootY, logicalBlockExtent, mirror, blockOffset,
            sidewaysLr, logicalInlineExtent, isRoot: true);
    }

    /// <summary>
    /// Solves the side margins of this box of vertical text again for <paramref name="width"/>, the width it
    /// has once it is turned, and returns how far that moves it. On its side it was
    /// <paramref name="lineLength"/> wide, as wide as its lines are long, and placed by that.
    /// </summary>
    private double SolveSideMarginsOnceTurned(double lineLength, double width)
    {
        double marginLeft = ActualMarginLeft;

        if (Position is CssConstants.Absolute or CssConstants.Fixed)
        {
            SetSolvedSideMargins(null, null);

            // The width of a vertical box is the height it is laid out with. Where that is auto, browsers
            // fill the space between its insets with it, and leave its margins none.
            if (!string.IsNullOrEmpty(Height) && Height != CssConstants.Auto)
                SolveSideMarginsBetweenInsets(PositionedContainingBlockWidth(), width);

            return ActualMarginLeft - marginLeft;
        }

        if (Float != CssConstants.None || !(IsBlock || Display == CssConstants.ListItem) || IsFlexItem())
            return 0;

        double containingWidth = ContainingBlock.AvailableWidth;

        if (LeftBesideFloats is double spaceLeft && WidthBesideFloats is double room)
        {
            double placedLeft = spaceLeft + ShiftOfSideMargins(room - lineLength, containingWidth, out _);
            double left = spaceLeft + ShiftOfSideMargins(room - width, containingWidth, out _);

            if (left != placedLeft)
                SetSolvedSideMargins(left - ContainingBlock.ClientLeft, ContainingBlock.ClientLeft + containingWidth - left - width);

            return left - placedLeft;
        }

        SetSolvedSideMargins(null, null);
        SolveSideMargins(containingWidth, width);
        return ActualMarginLeft - marginLeft;
    }

    private static void TransformVerticalSubtree(
        CssBox box, float rootX, float rootY, double blockExtent, bool mirror, double blockOffset,
        bool sidewaysLr, double inlineExtent, bool isRoot)
    {
        // --- Box border-box: Location + Size ---
        // logical (x,y) measured from root origin → physical (y,x): the inline
        // offset becomes vertical, the block offset becomes horizontal.
        double logicalLeft = box.Location.X - rootX;
        double logicalTop = box.Location.Y - rootY;
        double logicalWidth = box.Size.Width;
        double logicalHeight = box.ActualBottom - box.Location.Y;

        // The root keeps its own physical origin (the parent placed it in the
        // horizontal frame), apart from the right-alignment shift; only its size
        // is rotated.  Descendants rotate their position relative to the root.
        if (!isRoot)
        {
            double physLeft = mirror
                ? blockExtent - logicalTop - logicalHeight
                : logicalTop;

            box.Location = new PointF(rootX + (float)(blockOffset + physLeft), (float)InlineTop(logicalLeft, logicalWidth));
        }
        else if (blockOffset != 0)
        {
            box.MoveAlone((float)blockOffset, 0);
        }

        box.Size = new SizeF((float)logicalHeight, (float)logicalWidth);
        box.ActualBottom = box.Location.Y + logicalWidth;

        // The box of a row is empty, and stays where it is.
        if (box.RowBounds is { } rows)
            box.PlaceRows(RotateRect(rows));

        // Per-line rectangles cached on the box itself (inline backgrounds).
        var boxRectKeys = new List<CssLineBox>(box.Rectangles.Keys);

        foreach (var k in boxRectKeys)
            box.Rectangles[k] = RotateRect(box.Rectangles[k]);

        // --- Line boxes owned by this box: words + per-box rectangles ---
        //
        // The pieces of a word (VerticalText) replace it in the LINE's word list, but a word lives
        // in two lists: CssLineBox.Words (what paint walks) and CssBox.Words (what
        // OffsetTop/OffsetLeft walk). Leaving the box's copy behind desynchronises them, and every
        // post-rotation pass that translates a subtree then moves the run nobody paints while the
        // glyphs that are painted stay put. RunScrollSimulation is exactly such a pass and runs
        // after this one (PerformLayout calls the rotation, then the scroll post-pass), so a
        // scrolled vertical-writing-mode page painted its backgrounds at the scrolled offset and
        // its text at the unscrolled one — visible on WPT massive-element-left-of-viewport-
        // partially-onscreen-ref, whose green/blue bands scrolled while the Ahem glyphs stayed at
        // the document origin. So the boxes get the pieces as well, until the next layout
        // (RestoreUnturnedWords).
        var cutBoxes = new HashSet<CssBox>();

        foreach (var line in box.LineBoxes)
        {
            List<CssRect> turned = Turn(line.Words);
            line.Words.Clear();
            line.Words.AddRange(turned);

            var keys = new List<CssBox>(line.Rectangles.Keys);

            foreach (var k in keys)
                line.Rectangles[k] = RotateRect(line.Rectangles[k]);
        }

        // The marker of a list item is laid out beside the box, not on one of its lines.
        if (box._listItemBox is { } marker)
            Turn(marker.Words);

        foreach (CssBox cut in cutBoxes)
            cut.ReplaceWordsByPieces();

        List<CssRect> Turn(List<CssRect> words)
        {
            var turned = new List<CssRect>(words.Count);

            foreach (var word in words)
            {
                // Column X = the line's block offset (lines advance left→right
                // for vertical-lr, right→left for vertical-rl).  Column Y top =
                // the word's inline offset (the inline axis runs top→bottom,
                // except sideways-lr which runs bottom→top — see InlineTop).
                double wLeft = word.Left - rootX;
                double wTop = word.Top - rootY;
                double colX = rootX + blockOffset + (mirror ? blockExtent - wTop - word.Height : wTop);

                if (word is CssRectWord { IsLineBreak: false } whole)
                {
                    // Text of a box with another writing mode, and the ellipsis of a clamped block,
                    // have been measured as horizontal text.
                    if (whole.VerticalPieces is null)
                        VerticalText.Cut(box.LayoutEnvironment, whole);

                    CssRectWord[] pieces = whole.VerticalPieces!;
                    foreach (CssRectWord piece in pieces)
                    {
                        piece.Left = colX;
                        piece.Top = InlineTop(wLeft, piece.Height);
                        wLeft += piece.Height;
                    }

                    turned.AddRange(pieces);
                    cutBoxes.Add(word.OwnerBox);
                    continue;
                }

                word.Left = colX;
                word.Top = InlineTop(wLeft, word.Width);
                turned.Add(word);
            }

            return turned;
        }

        RectangleF RotateRect(RectangleF r)
        {
            double logicalTop = r.Y - rootY;
            double physLeft = mirror ? blockExtent - logicalTop - r.Height : logicalTop;

            return new RectangleF(rootX + (float)(blockOffset + physLeft), (float)InlineTop(r.X - rootX, r.Width), r.Height, r.Width);
        }

        // Map an inline offset+size onto the physical Y of a cell's top.
        // Normal vertical modes: inline runs top→bottom (Y = origin +
        // offset). sideways-lr: inline runs bottom→top, so flip the cell
        // about the box's inline extent.
        double InlineTop(double inlineOffset, double inlineSize) => sidewaysLr
            ? rootY + inlineExtent - inlineOffset - inlineSize
            : rootY + inlineOffset;

        foreach (var child in box.Boxes)
        {
            if (child.Display == CssConstants.None)
                continue;

            // Out-of-flow descendants are excluded from the rotation: an
            // absolutely/fixed-positioned box is placed in *physical* space by
            // the abspos self-alignment (which is already writing-mode aware and,
            // per WillBeVerticalTransposed, treats abspos boxes as not
            // transposed). Rotating it here would apply the transform twice and
            // tear it away from its resolved position (WPT css-align/abspos
            // *-default-overflow-vrl-* regressed when an inline-block vertical
            // container began rotating its abspos children).
            if (child.Position is CssConstants.Absolute or CssConstants.Fixed)
                continue;

            TransformVerticalSubtree(child, rootX, rootY, blockExtent, mirror, blockOffset,
                sidewaysLr, inlineExtent, isRoot: false);
        }
    }
}
