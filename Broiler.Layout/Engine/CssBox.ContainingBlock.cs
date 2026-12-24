using Broiler.CSS;
using System;
using System.Collections.Generic;
using System.Drawing;


namespace Broiler.Layout.Engine;

internal partial class CssBox : CssBoxProperties, IDisposable
{
    public CssBox ContainingBlock
    {
        get
        {
            if (ParentBox == null)
                return this; //This is the initial containing block.

            var box = ParentBox;

            // CSS2.1 §10.1: The containing block for a box is the nearest
            // ancestor that is a block container.  Block containers include:
            //   - block-level boxes (display:block, flex, grid)
            //   - atomic inline-level boxes (inline-block, inline-table,
            //     inline-flex, inline-grid)
            //   - list-item boxes
            //   - table cells (display:table-cell)
            //   - table boxes (display:table)
            //   - table captions (display:table-caption)
            // An atomic inline-level box establishes an independent formatting
            // context for its contents (§9.4.1 for inline-block; CSS Display 3
            // §2.5 for the inline-* flex/grid/table forms), so its in-flow
            // descendants resolve their sizes and positions against it and not
            // against a further-up ancestor.  Listing only `inline-block` here
            // left the other three transparent, and a percentage height inside
            // one then resolved against whatever block ancestor lay beyond it:
            // an `inline-grid` of a stated height holding a `height: 100%` item
            // saw `<body>`'s auto height, so the percentage computed to auto —
            // which an `aspect-ratio` on the item then turned into the *body's*
            // width transferred through the ratio, escaping the grid entirely
            // (WPT css-grid/alignment/grid-item-aspect-ratio-justify-self-001,
            // where a 16×32 item rendered 24×2016).  A table caption is a
            // block container that establishes an independent BFC (CSS2.1
            // §17.4), so its in-flow children resolve their width and position
            // against the caption's content box — critical when the caption is
            // sized/rotated by its own writing mode (its children must inherit
            // its inline size, not the viewport's). A positioned box is a
            // block (CSS2.1 §9.7) that keeps `display: inline` here.
            while (!box.IsBlock
                   && !CssBoxHelper.IsAtomicInlineLevel(box.Display)
                   && box.Display != CssConstants.ListItem
                   && box.Display != CssConstants.Table
                   && box.Display != CssConstants.TableCell
                   && box.Display != CssConstants.TableCaption
                   && !CssBoxHelper.IsOutOfFlowPositioned(box)
                   && box.ParentBox != null)
            {
                box = box.ParentBox;
            }

            //Comment this following line to treat always superior box as block
            if (box == null)
                throw new Exception("There's no containing block on the chain");

            return box;
        }
    }

    /// <summary>
    /// How wide the content box of this box's containing block is, where the box is in the flow.
    /// </summary>
    internal double ContainingBlockWidth
    {
        get
        {
            var block = ContainingBlock;
            return block.WidthForWhatIsInIt - block.ToBorderBoxWidth(0);
        }
    }

    /// <summary>
    /// How wide this box is for what is in it, from border edge to border edge: as wide as it is, but for two cases.
    /// </summary>
    /// <remarks>
    /// Where the host leaves a block in an inline box, as it does in an inline-block, the lines of the block around go through it
    /// (<see cref="CssLayoutEngine.LinesGoThrough"/>), and it has no width. It counts with the one that it would have there, but
    /// for one that goes by its content. A table has its width once its cells are laid out (<see cref="WidthOfTable"/>).
    /// </remarks>
    internal double WidthForWhatIsInIt
    {
        get
        {
            if (AvailableWidth > 0 || !CssLayoutEngine.LinesGoThrough(this))
                return WidthOfTable ?? Size.Width;

            double room = CssBoxHelper.IsOutOfFlowPositioned(this) ? PositionedContainingBlockWidth() : ContainingBlockWidth;
            double width = IsSizeConstraintLength(Width) ? ResolveSpecifiedWidthToBorderBox(ParseUsedWidth(Width, room)) : RoomIn(room);

            return HasLimitsByContent ? width : HoldToWidthLimits(width, room);
        }
    }

    /// <summary>
    /// The width of the containing block a percentage margin or padding of this box refers to
    /// (CSS2.1 §8.3, §8.4): the viewport's for a fixed box, the padding box's of its positioned
    /// ancestor for an absolutely positioned one, and otherwise the content box's of
    /// <see cref="ContainingBlock"/>, the same widths <see cref="ResolveBlockUsedWidth"/> resolves
    /// the box's own width against (§10.1). Zero while the content of a box around this one is
    /// measured for its intrinsic width (see <see cref="IsInsideContentMeasurement"/>).
    /// </summary>
    /// <remarks>
    /// The root, whose containing block is the initial one it takes its own width from, keeps its
    /// own width. So do the parts of a table, which the table sizes in passes of its own. A grid
    /// item's containing block is the grid area its grid's track sizing gives it, not the grid
    /// container's content box: see <see cref="TryGetGridItemPercentageBasisWidth"/>. A block-level
    /// image has the containing block of the anonymous block around it: that is as wide as the image
    /// with its padding where it is an item, or where the image fills it, and not what the padding is a
    /// percentage of.
    /// </remarks>
    protected override bool TryGetPercentageBasisWidth(out double width)
    {
        if (BlockAroundThisImage is { } block && Position is not (CssConstants.Absolute or CssConstants.Fixed))
            return block.TryGetPercentageBasisWidth(out width);

        width = 0;
        if (ParentBox == null
            || Display.StartsWith("table-", StringComparison.Ordinal))
            return false;

        if (ParentBox.Display is "grid" or "inline-grid")
            return TryGetGridItemPercentageBasisWidth(out width);

        if (IsInsideContentMeasurement())
            return true;

        if (Position == CssConstants.Fixed && LayoutEnvironment != null)
        {
            width = FixedPositioningViewport().Width;
            return true;
        }

        if (Position == CssConstants.Absolute)
        {
            GetAbsoluteContainingBlockPaddingBox(FindPositionedContainingBlock(), out _, out _, out width, out _);
            return true;
        }

        var cb = ContainingBlock;
        width = Math.Max(0, cb.Size.Width
            - cb.ActualBorderLeftWidth - cb.ActualBorderRightWidth
            - cb.ActualPaddingLeft - cb.ActualPaddingRight);
        return true;
    }

    /// <summary>
    /// <see cref="TryGetPercentageBasisWidth"/> for a child of a grid container: the width of an
    /// in-flow item's grid area (CSS Grid §6.2), once the grid's track sizing has recorded it in
    /// <see cref="CssBoxProperties.GridAreaWidth"/>, and zero while the item's content is measured.
    /// Otherwise, before the grid has sized its tracks, the item's own width stands in, as it did for
    /// every child of a grid; an absolutely positioned child keeps its own width.
    /// </summary>
    /// <remarks>
    /// The grid sizes its tracks from the widths its items measure, and the area a percentage
    /// refers to comes from those tracks, so while an item is measured the percentage is cyclic and
    /// resolves against zero (CSS Sizing 3 §5.2.1), as it does for a box inside the measurement of
    /// another. Resolved against the item's own width instead, it carried each layout's result into
    /// the next: an item with <c>padding-left: 50%</c> and an 8px word, in a column as wide as its
    /// content, made that column 62.5px wide, then 27.6px and 18.9px on each layout after, where
    /// browsers make it as wide as the word.
    /// </remarks>
    private bool TryGetGridItemPercentageBasisWidth(out double width)
    {
        width = 0;

        if (Position is CssConstants.Absolute or CssConstants.Fixed)
            return false;

        if (_contentMeasurementDepth > 0 || IsInsideContentMeasurement())
            return true;

        if (GridAreaWidth is not { } area)
            return false;

        width = area;
        return true;
    }

    /// <summary>
    /// CSS2.1 §10.1: For absolutely positioned elements, the containing
    /// block is the padding-box of the nearest positioned ancestor
    /// (<see cref="IsPositioned"/>).
    /// Falls back to <see cref="ContainingBlock"/> if none is found.
    /// Also checks <see cref="SplitPositionedAncestor"/> which links back
    /// to positioned inlines that were restructured by the block-inside-
    /// inline correction (CSS2.1 §9.2.1.1).
    /// </summary>
    private CssBox FindPositionedContainingBlock()
    {
        // CSS Position 4 §top-layer: a top-layer box (open modal <dialog>, open popover, or a
        // ::backdrop) is laid out as though it were a child of the viewport, so its containing
        // block is the initial containing block no matter what its DOM ancestors do — an
        // ancestor's position/transform/containment never captures it. Without this an
        // absolutely-positioned ::backdrop inside a zero-sized `overflow: clip` parent resolved
        // `inset: 0` against that parent and landed at its origin instead of covering the
        // viewport (WPT the-dialog-element/top-layer-parent-overflow-clip).
        if (IsTopLayerBox)
            return TopLayerContainingBlock();

        var box = ParentBox;
        while (box != null)
        {
            if (box.IsPositioned || box.ParentBox == null)
                return box;

            // Native anchor mode (P5.8d.2b transform/contain CB expansion): a box that
            // establishes a containing block for absolutely-positioned descendants through a
            // non-position property — a non-none transform (CSS Transforms 1 §4) or
            // contain: layout/paint/strict/content (CSS Containment §2) — is that containing
            // block. On the baked path the bridge's EnsureContainingBlockPositioning pre-bakes
            // position:relative onto the same boxes, so the position check above already
            // returns them; recognising them here lets native mode drop that pre-bake. Gated
            // by the native-anchor lever so default-off layout is byte-identical.
            if (NativeAnchorPlacement.Enabled && box.EstablishesNonPositionAbsPosContainingBlock())
                return box;

            // RF-BRIDGE-1b Track 3.2: a nested browsing context's sub-viewport
            // (#subdoc-root) is the initial containing block for its subtree, so an
            // absolutely-positioned descendant with no positioned ancestor resolves
            // against it rather than climbing out into the top-level document.
            if (box.IsNestedViewportRoot)
                return box;

            // If the block-inside-inline correction split a positioned inline
            // and hoisted this branch out, SplitPositionedAncestor links back
            // to the original positioned inline ancestor.
            if (box.SplitPositionedAncestor is { IsPositioned: true } spa)
                return spa;

            box = box.ParentBox;
        }

        return ContainingBlock;
    }

    /// <summary>
    /// Whether this box is positioned, and so what the absolutely positioned boxes in it are placed by. That
    /// includes one with <c>position: sticky</c> (CSS Positioned Layout 3 §2.1), which was left out: a menu
    /// with <c>top: 100%</c> in a sticky header was placed at the end of the window.
    /// </summary>
    internal bool IsPositioned =>
        Position is CssConstants.Relative or CssConstants.Absolute or CssConstants.Fixed || IsSticky;

    private bool IsInitialContainingBlock(CssBox cb) => cb.ParentBox == null && LayoutEnvironment != null;

    /// <summary>
    /// Whether this is an absolutely positioned box that its own <c>top</c> or <c>bottom</c> places
    /// against a containing block outside <paramref name="moved"/>: one that box moving in the flow
    /// does not move (see <see cref="OffsetTopInFlow"/>). A box at its static position, with both
    /// <c>auto</c>, is where the flow puts it, and goes with it.
    /// </summary>
    internal bool IsPlacedVerticallyOutside(CssBox moved) => IsPlacedOutside(moved, Top, Bottom);

    /// <summary>
    /// Whether this is an absolutely positioned box that its own <c>left</c> or <c>right</c> places
    /// against a containing block outside <paramref name="moved"/> (see
    /// <see cref="OffsetLeftInFlow"/>), as <see cref="IsPlacedVerticallyOutside"/> asks of
    /// <c>top</c> and <c>bottom</c>.
    /// </summary>
    internal bool IsPlacedHorizontallyOutside(CssBox moved) => IsPlacedOutside(moved, Left, Right);

    private bool IsPlacedOutside(CssBox moved, string? startInset, string? endInset)
    {
        if (Position != CssConstants.Absolute
            || (startInset == null || startInset == CssConstants.Auto) && (endInset == null || endInset == CssConstants.Auto))
        {
            return false;
        }

        for (var box = FindPositionedContainingBlock(); box != null; box = box.ParentBox)
        {
            if (ReferenceEquals(box, moved))
                return false;
        }

        return true;
    }

    // The bridge marks a top-layer element with its top-layer order; a renderer-generated
    // top-layer box (a native ::backdrop, which has no element to carry the attribute) carries
    // the order in the box field instead. Mirrors FragmentTreeBuilder.GetTopLayerOrder, which
    // reads the same two sources when projecting the order onto the fragment.
    private const string TopLayerOrderAttr = "data-broiler-top-layer";

    internal bool IsTopLayerBox =>
        TopLayerOrder is not null || !string.IsNullOrEmpty(GetAttribute(TopLayerOrderAttr));

    /// <summary>
    /// The initial containing block a top-layer box resolves against: the nearest nested
    /// browsing context's sub-viewport (<see cref="IsNestedViewportRoot"/>) when the box lives
    /// inside an <c>&lt;iframe&gt;</c> — a frame has its own top layer — otherwise the root box,
    /// which <see cref="GetAbsoluteContainingBlockPaddingBox"/> reads as the viewport rectangle.
    /// </summary>
    private CssBox TopLayerContainingBlock()
    {
        var root = this;
        for (var box = ParentBox; box != null; box = box.ParentBox)
        {
            root = box;
            if (box.IsNestedViewportRoot)
                return box;
        }

        return root;
    }

    /// <summary>
    /// Whether this box establishes a containing block for absolutely-positioned
    /// descendants through a property other than <c>position</c> — a non-<c>none</c>
    /// <c>transform</c> (CSS Transforms 1 §4), a <c>contain</c> value of
    /// <c>layout</c>/<c>paint</c>/<c>strict</c>/<c>content</c> (CSS Containment §2), or
    /// <c>will-change: transform</c> (CSS Will Change 1 §3 — a will-change hint for a
    /// property that would itself create one). Mirrors the bridge's
    /// <c>EstablishesContainingBlock</c> exactly (minus the <c>position</c> branch handled
    /// by the caller), so the two paths agree. Consulted by
    /// <see cref="FindPositionedContainingBlock"/> only under the native-anchor lever.
    /// </summary>
    internal bool EstablishesNonPositionAbsPosContainingBlock() =>
        CssContainingBlock.CreatedByTransformContainOrWillChange(Transform, Contain, WillChange);

    /// <summary>
    /// A non-atomic inline box — <c>display: inline</c>, not one of the atomic inline-level
    /// displays (<c>inline-block</c>, <c>inline-flex</c>, …). Neither layout/paint containment
    /// (CSS Containment §2) nor a <c>transform</c> (CSS Transforms 1 §3, "transformable element")
    /// applies to one, so it never becomes a containing block for out-of-flow descendants through
    /// those properties. WPT css-contain/contain-paint-012 is exactly this case: <c>contain:
    /// paint</c> sits on a <c>&lt;span&gt;</c> wrapping a fixed-position child, and the child has
    /// to resolve against the transformed <em>block</em> above the span instead.
    /// <para>Deliberately checked at the call site rather than folded into
    /// <see cref="EstablishesNonPositionAbsPosContainingBlock"/>: that predicate is the engine
    /// mirror of the bridge's property-only <c>EstablishesContainingBlock</c>, and
    /// <c>NativeAnchorPlacementTests.EstablishesNonPositionAbsPosContainingBlock_MirrorsBridgePredicate</c>
    /// pins the two to the same answer for a given transform/contain/will-change triple.</para>
    /// </summary>
    private bool IsNonAtomicInline =>
        string.Equals(Display, CssConstants.Inline, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// RF-BRIDGE-1b Track 3.2: the viewport a <c>position:fixed</c> descendant of this
    /// box resolves against — its used size (for inset percentages and viewport-basis
    /// sizing) and its origin (for placement). When the box is inside a nested browsing
    /// context (an <c>&lt;iframe&gt;</c> whose <c>#subdoc-root</c> is marked
    /// <see cref="IsNestedViewportRoot"/>), this is that frame's content box (the
    /// sub-viewport); otherwise it is the top-level viewport at the origin
    /// (<c>0,0</c> + <see cref="ILayoutEnvironment.ViewportSize"/>) — byte-identical to
    /// the previous behaviour for every box in the top-level document. The sub-viewport
    /// origin is the root's content origin, which is the frame's, so the fixed box lands at
    /// <c>frameContentOrigin + inset</c>.
    /// </summary>
    private RectangleF FixedPositioningViewport()
    {
        for (var box = ParentBox; box != null; box = box.ParentBox)
        {
            // CSS Transforms 1 §4 / CSS Containment §2: a transform, a layout/paint containment,
            // or will-change:transform makes an ancestor the containing block for *all* its
            // descendants — fixed-position ones included, not just absolutely-positioned ones.
            // Only when no such ancestor exists does the viewport take over. Without this a fixed
            // box always sized and placed against the viewport, so WPT css-contain/contain-paint-012
            // (a `width/height: 100%` fixed child under a `transform: translateX(0)` 100x100 block)
            // painted green over the whole page instead of a 100px square.
            // Reuse the abspos padding-box resolution rather than recomputing it: heights resolve
            // bottom-up, so a containing block's ActualBottom is often still unsettled while its
            // out-of-flow children are being placed, and that method already recovers the height
            // from a definite specified one (and handles grid areas and the vertical-flow frame).
            //
            // Not for a box in the top layer, which no ancestor captures (see
            // FindPositionedContainingBlock): a modal dialog in a transformed container of definite size
            // was laid out in that container, and its ::backdrop was the container's size -- Chromium
            // (measured) centres the dialog in the viewport and covers the
            // viewport with the backdrop. A frame's sub-viewport below still holds it: a frame has a top
            // layer of its own.
            if (!IsTopLayerBox && !box.IsNonAtomicInline && box.EstablishesNonPositionAbsPosContainingBlock())
            {
                GetAbsoluteContainingBlockPaddingBox(box, out var cbLeft, out var cbTop, out var cbWidth, out var cbHeight);
                if (cbWidth > 0 && cbHeight > 0)
                    return new RectangleF((float)cbLeft, (float)cbTop, (float)cbWidth, (float)cbHeight);
            }

            if (!box.IsNestedViewportRoot)
                continue;

            // Origin is the live Location, at the frame's content origin; size comes from the
            // pinned NestedViewportSize because the box's used Size is transiently 0 while its
            // own subtree lays out.
            double left = box.Location.X + box.ActualBorderLeftWidth + box.ActualPaddingLeft;
            double top = box.Location.Y + box.ActualBorderTopWidth + box.ActualPaddingTop;
            return new RectangleF((float)left, (float)top,
                box.NestedViewportSize.Width, box.NestedViewportSize.Height);
        }

        var vp = LayoutEnvironment?.ViewportSize ?? SizeF.Empty;
        return new RectangleF(0, 0, vp.Width, vp.Height);
    }

    /// <summary>
    /// What scrolls this box: the nearest scroll container on its chain of containing blocks, or else the root of the page
    /// or of the frame that it is in, for the viewport of that. Null for a box that is fixed in the window, or in one that
    /// is: nothing scrolls it.
    /// </summary>
    internal CssBox? FindScroller()
    {
        for (var box = FindContainer(); box is not null; box = box.FindContainer())
        {
            if (box.ParentBox is null || box.IsNestedViewportRoot || box.IsScrollContainer)
                return box;
        }

        return null;
    }

    /// <summary>
    /// What this box is laid out in, and is moved and clipped with. Null for the root, and for a box that is fixed in the
    /// window (<see cref="FixedPositioningViewport"/>).
    /// </summary>
    private CssBox? FindContainer()
    {
        if (Position == CssConstants.Absolute)
            return FindPositionedContainingBlock();

        if (Position != CssConstants.Fixed)
            return ParentBox;

        for (var box = ParentBox; box is not null; box = box.ParentBox)
        {
            if (box.IsNestedViewportRoot
                || (!IsTopLayerBox && !box.IsNonAtomicInline && box.EstablishesNonPositionAbsPosContainingBlock()))
            {
                return box;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether what is in this box can be scrolled, if only by a script (CSS Overflow 3 §3.1): with any <c>overflow</c> but
    /// <c>visible</c> and <c>clip</c>, on either axis. The one of the root element is that of the window, and so is the one
    /// of the body, unless the root element has one, too (§3.3).
    /// </summary>
    internal bool IsScrollContainer =>
        HasOverflowThatScrolls
        && Display is not (CssConstants.Inline or CssConstants.TableRow) && !AnonymousTableBoxes.IsRowGroup(Display)
        && (Display is not (CssConstants.Table or CssConstants.InlineTable) || OverflowX != CssConstants.Visible)
        && !IsRootElement && !(IsBody && HandsItsOverflowToTheViewport());

    /// <summary>
    /// How wide this table is, from border edge to border edge, while its cells are laid out, and otherwise null. It has its size
    /// after that, but what is in the cells can be positioned against it.
    /// </summary>
    internal double? WidthOfTable { get; set; }

    private void GetAbsoluteContainingBlockPaddingBox(CssBox cb,
        out double cbPadLeft,
        out double cbPadTop,
        out double cbPadWidth,
        out double cbPadHeight)
    {
        GetPaddingBoxAsContainingBlock(cb, out cbPadLeft, out cbPadTop, out cbPadWidth, out cbPadHeight);

        // CSS Grid §9: the containing block of an absolutely positioned child of a grid is its grid
        // area, which goes to the grid's padding edge where the child names no line. All abspos
        // size/offset resolution routes through here, so percentages and the static position use it, too.
        if (GridLinesOnThePage is not { } lines || !ReferenceEquals(cb, ParentBox))
            return;

        double right = lines.Right is { } toRight ? cb.Location.X + toRight : cbPadLeft + cbPadWidth;
        double bottom = lines.Bottom is { } toBottom ? cb.Location.Y + toBottom : cbPadTop + cbPadHeight;

        if (lines.Left is { } toLeft)
            cbPadLeft = cb.Location.X + toLeft;
        if (lines.Top is { } toTop)
            cbPadTop = cb.Location.Y + toTop;

        cbPadWidth = Math.Max(0, right - cbPadLeft);
        cbPadHeight = Math.Max(0, bottom - cbPadTop);
    }

    /// <summary>
    /// The lines this absolutely positioned child of a grid is placed between (<see cref="CssBoxProperties.AbsposGridLines"/>),
    /// as they are on the page. A grid with vertical text finds them while it is laid out on its side: its columns run
    /// down the page and its rows across it, as <see cref="TransformVerticalSubtree"/> turns them.
    /// </summary>
    private GridAreaLines? GridLinesOnThePage
    {
        get
        {
            if (AbsposGridLines is not { } lines || ParentBox is not { IsOnItsSideForNow: true } grid)
                return AbsposGridLines;

            double width = grid.ActualBottom - grid.Location.Y, height = grid.Size.Width;
            var (left, right) = grid.IsMirroredVerticalWritingMode()
                ? (width - lines.Bottom, width - lines.Top)
                : (lines.Top, lines.Bottom);
            var (top, bottom) = string.Equals(grid.WritingMode?.Trim(), "sideways-lr", StringComparison.OrdinalIgnoreCase)
                ? (height - lines.Right, height - lines.Left)
                : (lines.Left, lines.Right);

            return new GridAreaLines(left, top, right, bottom);
        }
    }

    private void GetPaddingBoxAsContainingBlock(CssBox cb,
        out double cbPadLeft,
        out double cbPadTop,
        out double cbPadWidth,
        out double cbPadHeight)
    {
        if (IsInlineContainingBlock(cb))
        {
            var bbox = GetInlineBoundingBox(cb);
            if (bbox != RectangleF.Empty)
            {
                cbPadLeft = bbox.Left;
                cbPadTop = bbox.Top;
                cbPadWidth = bbox.Width;
                cbPadHeight = bbox.Height;
                return;
            }

            // One with no rectangle is where the flow opened it, which is the left of its content, at
            // the top of its line (CssLayoutEngine.FlowBox). Of one that the host broke around a block,
            // that is the first piece.
            var opened = cb.SplitFragments is [var first, ..] ? first : cb;
            cbPadLeft = opened.Location.X - opened.ActualPaddingLeft;
            cbPadTop = opened.Location.Y + opened.ActualBorderTopWidth;
            cbPadWidth = cb.ActualPaddingLeft + cb.ActualPaddingRight;
            cbPadHeight = 0;

            // Of an element around another inline one, which the block was in, an older host leaves no piece. It is where the
            // block is.
            if (cb.SplitFragments == null && BlockTakenOutOf(cb) is { } block)
                (cbPadLeft, cbPadTop) = (block.ContainingBlock.ClientLeft, block.Location.Y);

            // Its text is still to come on that line where the block is only around something positioned.
            if (opened.LastHostingLineBox is { } hosting && CssLayoutEngine.IsBrokenAroundNothing(opened, hosting.OwnerBox))
            {
                cbPadTop = opened.Location.Y + CssLayoutEngine.HalfLeading(opened) - opened.ActualPaddingTop;
                cbPadHeight = opened.ActualPaddingTop + opened.ActualFont.Height + opened.ActualPaddingBottom;
            }

            return;
        }

        if (IsInitialContainingBlock(cb))
        {
            cbPadLeft = 0;
            cbPadTop = 0;
            cbPadWidth = LayoutEnvironment.ViewportSize.Width;
            cbPadHeight = LayoutEnvironment.ViewportSize.Height;
            return;
        }

        // RF-BRIDGE-1b Track 3.2: a nested browsing context's sub-viewport acts as the
        // initial containing block for its subtree — an abspos descendant with no
        // positioned ancestor resolves against the frame content box, where the box stands.
        if (cb.IsNestedViewportRoot)
        {
            cbPadLeft = cb.Location.X + cb.ActualBorderLeftWidth + cb.ActualPaddingLeft;
            cbPadTop = cb.Location.Y + cb.ActualBorderTopWidth + cb.ActualPaddingTop;
            cbPadWidth = cb.NestedViewportSize.Width;
            cbPadHeight = cb.NestedViewportSize.Height;
            return;
        }

        cbPadLeft = cb.Location.X + cb.ActualBorderLeftWidth;
        cbPadTop = cb.Location.Y + cb.ActualBorderTopWidth;

        // The containing block is a vertical writing-mode box the BROILER_VERTICAL_FLOW prototype is
        // currently laying out in a *logical* horizontal frame (InVerticalFrameLayout), transposing to
        // physical only in a later post-pass (see CssBox.WritingMode ApplyVerticalWritingModeFlow). The
        // guard is the frame-layout flag, not just WillBeVerticalTransposed(): a vertical box whose
        // physical Size is already set (e.g. the native anchor-placement pass) must NOT be un-swapped.
        if (cb.IsOnItsSideForNow)
        {
            // In the logical frame cb.Size.Width is the logical inline extent (physically its height),
            // and — because the prototype reuses the horizontal layout code by swapping the box's
            // width/height — its `Width`/`Height` CSS strings are swapped too (physical width is
            // `Height`). Absolutely positioned insets/sizes resolve in *physical* coordinates and the
            // abspos box is left untransposed, so use the physical extents — otherwise left/right and
            // top/bottom resolve against the swapped axis (WPT css-writing-modes
            // abs-pos-non-replaced-v{lr,rl}-*). The origin above is already physical (a rotation root
            // keeps its own physical Location).

            // Physical height = the logical inline extent (Size.Width), which resolves top-down.
            cbPadHeight = cb.Size.Width - cb.ActualBorderTopWidth - cb.ActualBorderBottomWidth;

            // Physical width = the logical block extent (ActualBottom − Location.Y). Abspos children
            // are placed before the CB's block size resolves, so that is usually still 0 here, or in a
            // grid what is in it so far; fall back to the CB's definite specified physical width — which
            // the prototype's swap stores in `Height`.
            cbPadWidth = (cb.ActualBottom - cb.Location.Y) - cb.ActualBorderLeftWidth - cb.ActualBorderRightWidth;
            if ((cbPadWidth <= 0 || cb._awaitsItsHeight)
                && cb.Height != CssConstants.Auto && !string.IsNullOrEmpty(cb.Height) && !cb.Height.Contains('%'))
            {
                // The box's height in this frame, and so the one that its padding across the page goes with.
                double cssPhysicalWidth = cb.ParseUsedHeight(cb.Height, 0);
                double candidate = cb.ResolveSpecifiedHeightToBorderBox(cssPhysicalWidth)
                    - cb.ActualBorderLeftWidth - cb.ActualBorderRightWidth;
                if (candidate > cbPadWidth)
                    cbPadWidth = candidate;
            }
            return;
        }

        cbPadWidth = CssLayoutEngineTable.GetPaddingBoxWidth(cb);
        cbPadHeight = (cb.ActualBottom - cb.Location.Y) - cb.ActualBorderTopWidth - cb.ActualBorderBottomWidth;

        // Block-axis self-alignment of an absolutely positioned descendant can
        // run before the containing block has resolved its own block size:
        // heights resolve bottom-up, yet abspos children are positioned during
        // the CB's layout, so cb.ActualBottom may still equal cb.Location.Y and
        // cbPadHeight collapses to ~0 — leaving align-self with no IMCB to work
        // within (the box stays at its static position).  Widths resolve
        // top-down, so cbPadWidth is already correct; this only patches the
        // height.  When the CB carries a definite (non-percentage) specified
        // height, derive the padding-box height from it directly.
        if (cbPadHeight <= 0
            && cb.Height != CssConstants.Auto && !string.IsNullOrEmpty(cb.Height)
            && !cb.Height.Contains('%'))
        {
            double cssHeight = cb.ParseUsedHeight(cb.Height, 0);
            double borderBoxHeight = cb.ResolveSpecifiedHeightToBorderBox(cssHeight);
            double candidate = borderBoxHeight - cb.ActualBorderTopWidth - cb.ActualBorderBottomWidth;

            if (candidate > cbPadHeight)
                cbPadHeight = candidate;
        }

        // Same collapse, but the CB is itself an absolutely-positioned box with an *auto* height
        // sized by its own insets (both top and bottom set) — so the definite-height branch above
        // does not apply. Its used block size is CB-of-CB height − its top/bottom insets, and that is
        // determinate even though ActualBottom has not settled: derive the padding-box height from it.
        // Recurses up the abspos chain until a definite- or viewport-sized ancestor is reached (each
        // step drops to the definite/ICB branch), fixing nested `position:absolute; inset:0` boxes,
        // which otherwise collapse to zero height (WPT css-view-transitions nested tests).
        if (cbPadHeight <= 0
            && (cb.Position == CssConstants.Absolute || cb.Position == CssConstants.Fixed)
            && (string.IsNullOrEmpty(cb.Height) || cb.Height == CssConstants.Auto) && !cb.IsTable
            && cb.Top is not (null or CssConstants.Auto)
            && cb.Bottom is not (null or CssConstants.Auto))
        {
            var cbCb = cb.FindPositionedContainingBlock();
            if (!ReferenceEquals(cbCb, cb))
            {
                cb.GetAbsoluteContainingBlockPaddingBox(cbCb, out _, out _, out _, out double cbCbPadHeight);
                if (cbCbPadHeight > 0)
                {
                    double cbTop = cb.ParseUsedLength(cb.Top, cbCbPadHeight);
                    double cbBottom = cb.ParseUsedLength(cb.Bottom, cbCbPadHeight);
                    double candidate = cbCbPadHeight - cbTop - cbBottom
                        - cb.ActualMarginTop - cb.ActualMarginBottom
                        - cb.ActualBorderTopWidth - cb.ActualBorderBottomWidth;

                    if (candidate > cbPadHeight)
                        cbPadHeight = candidate;
                }
            }
        }
    }

    /// <summary>
    /// The block that this box is in, and that the host took out of <paramref name="inline"/>
    /// (<see cref="SplitPositionedAncestor"/>). Null where it did not break that.
    /// </summary>
    private CssBox? BlockTakenOutOf(CssBox inline)
    {
        CssBox? block = null;

        for (var box = ParentBox; box != null; box = box.ParentBox)
        {
            if (box.SplitPositionedAncestor == inline)
                block = box;
        }

        return block;
    }

    /// <summary>
    /// CSS2.1 §10.1: When the containing block for an absolutely positioned
    /// element is formed by an inline-level element, the containing block is
    /// the bounding box around the padding boxes of the first and last inline
    /// boxes generated for that element.  Returns the bounding rectangle in
    /// absolute coordinates, or <see cref="RectangleF.Empty"/> if the inline
    /// has no line-box rectangles and no laid-out children.
    /// </summary>
    private static RectangleF GetInlineBoundingBox(CssBox cb)
    {
        float minX = float.MaxValue, minY = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue;

        // Accumulate extents from one box (the original or a fragment).
        void AccumulateBox(CssBox box)
        {
            // Try the inline's own Rectangles (populated when the
            // inline element has direct text words).
            foreach (var (line, rect) in box.Rectangles)
            {
                // The rectangle has the border in it, at the left of the line the inline starts on and
                // at the right of the one it ends on, or from right to left the other way round, and the
                // padding box does not.
                var (hasLeft, hasRight) = line.SidesOnLine(box);
                double left = rect.Left + (hasLeft ? box.ActualBorderLeftWidth : 0);
                double right = rect.Right - (hasRight ? box.ActualBorderRightWidth : 0);
                double top = rect.Top + box.ActualBorderTopWidth;
                double bottom = rect.Bottom - box.ActualBorderBottomWidth;

                // CSS2.1 §10.6.1: the inline is as tall as its own font whatever it holds, where
                // its rectangle is fitted around that: around an 8px image, a link was 8px tall.
                if (CssLayoutEngine.InlinePaddingBoxOn(line, box) is var (fontTop, fontBottom))
                {
                    top = Math.Min(top, fontTop);
                    bottom = Math.Max(bottom, fontBottom);
                }

                minX = Math.Min(minX, (float)left);
                minY = Math.Min(minY, (float)top);
                maxX = Math.Max(maxX, (float)right);
                maxY = Math.Max(maxY, (float)bottom);
            }

            // Also scan child boxes (inline-blocks etc.) for their
            // laid-out positions and sizes.
            foreach (var child in box.Boxes)
            {
                // CSS2.1 §10.1: the inline containing block's extent is the box
                // around the inline's own (in-flow) line boxes. An out-of-flow
                // (absolutely/fixed positioned) descendant is not part of that
                // extent — and while it is being positioned its transient static
                // Location would otherwise pollute the bounds it is measured
                // against (e.g. drag the CB top to 0), corrupting its own inset.
                if (child.Position == CssConstants.Absolute || child.Position == CssConstants.Fixed)
                    continue;

                if (child.Size.Width <= 0 && child.Size.Height <= 0)
                    continue;

                float left = child.Location.X;
                float top = child.Location.Y;
                float right = left + child.Size.Width;
                float bottom = (float)child.ActualBottom;

                if (bottom <= top) bottom = top + child.Size.Height;

                if (left < minX) minX = left;
                if (top < minY) minY = top;
                if (right > maxX) maxX = right;
                if (bottom > maxY) maxY = bottom;
            }
        }

        // Scan the original box.
        AccumulateBox(cb);

        // If the positioned inline was split by the block-inside-inline
        // correction, also scan inline fragment copies that received its
        // children so the bounding box covers the full inline extent.
        // Only include fragments that are still inline — block-level
        // anonymous wrappers created during the split are structural
        // containers, not inline fragments.
        if (cb.SplitFragments != null)
        {
            foreach (var frag in cb.SplitFragments)
            {
                if (frag.Display == CssConstants.Inline)
                    AccumulateBox(frag);
            }
        }

        if (minX > maxX || minY > maxY)
            return RectangleF.Empty;

        return new RectangleF(minX, minY, maxX - minX, maxY - minY);
    }

    /// <summary>
    /// Returns <c>true</c> when the given box is a pure inline element
    /// (not inline-block/inline-table etc.) whose containing-block extent
    /// must be computed from its line-box rectangles per CSS2.1 §10.1.
    /// </summary>
    /// <remarks>
    /// A positioned one keeps its <c>display</c> here, but is a block (§9.7) with a size of its own.
    /// </remarks>
    private static bool IsInlineContainingBlock(CssBox cb) =>
        cb.Display == CssConstants.Inline && !CssBoxHelper.IsOutOfFlowPositioned(cb);

    /// <summary>
    /// Whether <paramref name="cb"/> is an inline box with a part on a line that is not laid out yet, so that nothing says how wide
    /// it is. The host breaks an inline box around a block, also around one that is positioned against it, and what comes after the
    /// block is laid out after it.
    /// </summary>
    private static bool IsStillToBeLaidOut(CssBox cb)
    {
        if (!IsInlineContainingBlock(cb))
            return false;

        foreach (var part in cb.SplitFragments ?? [cb])
        {
            if (part.Rectangles.Count == 0 && HasContentForALine(part))
                return true;
        }

        return false;
    }

    /// <summary>Whether <paramref name="box"/> has a word in it, or a box that a line holds whole, and that is in the flow.</summary>
    private static bool HasContentForALine(CssBox box)
    {
        if (box.Words.Count > 0)
            return true;

        foreach (var child in box.Boxes)
        {
            if (child.Display != CssConstants.None && child.Float == CssConstants.None && !CssBoxHelper.IsOutOfFlowPositioned(child)
                && (CssBoxHelper.IsAtomicInlineLevel(child.Display) || HasContentForALine(child)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns true when <see cref="Height"/> is a percentage that resolves
    /// to auto because the containing block's height is not explicitly
    /// specified (CSS 2.1 §10.5).  Callers must still verify that Height is
    /// not auto/empty before using this — the check only tests whether a
    /// non-auto percentage value should be treated as auto.
    /// </summary>
    internal bool HeightPercentageResolvesToAuto()
    {
        if (!Height.Contains('%'))
            return false;

        var containingBlock = PercentageHeightContainingBlock;

        // CSS 2.1 §10.5: "A percentage height on the root element is
        // relative to the initial containing block."  The initial
        // containing block always has a definite height (the viewport),
        // so percentage heights on the root element never resolve to auto.
        if (containingBlock?.ParentBox == null)
            return false;

        // CSS 2.1 §10.5: the "resolves to auto when the containing block's
        // height is indefinite" rule applies only when "this element is not
        // absolutely positioned".  An absolutely (or fixed) positioned box's
        // containing block is the padding box of its positioned ancestor (or
        // the viewport for the initial containing block), whose height is
        // always definite — so a percentage height never resolves to auto.
        if (Position == CssConstants.Absolute || Position == CssConstants.Fixed)
            return false;

        // A containing block whose own percentage resolves has that height, and none from an aspect ratio. Whether it
        // does goes up the page, and is asked once for all that follows. Asked again for each of that, it took twice as
        // long with every box: 38ms for 13 blocks with `height: 100%` and an aspect ratio in each other.
        bool? containingPercentageIsAuto = containingBlock.Height.Contains('%') && !containingBlock.HasAutoHeight
            ? containingBlock.HeightPercentageResolvesToAuto()
            : null;

        if (containingPercentageIsAuto is false)
            return false;

        // CSS Sizing 4 §4: a containing block whose height is auto but that has a
        // preferred aspect-ratio and a definite used width has a definite used
        // block size (its transferred aspect-ratio height), so a percentage height
        // resolves against it rather than to auto — matching the reference browser,
        // which sizes a filling child to the aspect-ratio square.
        if (containingBlock.HasDefiniteAspectRatioBlockHeight())
            return false;

        // CSS2.1 §10.6.4: a containing block that is out of flow with an `auto` height but both
        // `top` and `bottom` specified takes its used block size from the constraint equation, so
        // that size is definite even though nothing declared it. The `Height == auto` test below
        // cannot see that and would send every percentage inside such a box to `auto`.
        if (containingBlock.TryGetInsetDerivedContentHeight(out _))
            return false;

        // CSS Flexbox §9.8: so does an item that a row with a height stretches.
        if (containingBlock.TryGetHeightInItsRow(out _))
            return false;

        return (containingPercentageIsAuto ?? containingBlock.HasIndefiniteHeight) && !TryGetOwnHeightOfCell(containingBlock, out _);
    }

    /// <summary>
    /// The containing block that a percentage height of this box in the flow, or of a float, refers to.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §9.2.1.1: anonymous blocks are ignored when a percentage is resolved that would refer to one. A
    /// float in text is in the anonymous block of that text where there is a <c>&lt;br&gt;</c> or a block beside
    /// it (see <see cref="AnonymousBlockBoxes"/>), and half as tall as the element around both with
    /// <c>height: 50%</c>, as it is without them.
    /// </remarks>
    private CssBox PercentageHeightContainingBlock
    {
        get
        {
            var containingBlock = ContainingBlock;

            while (Float != CssConstants.None
                && containingBlock is { HtmlTag: null, ParentBox: not null, Display: CssConstants.Block, IsNestedViewportRoot: false })
            {
                containingBlock = containingBlock.ContainingBlock;
            }

            return containingBlock;
        }
    }

    /// <summary>
    /// Whether this box's height is its content's, so that a percentage of it is <c>auto</c>.
    /// </summary>
    /// <remarks>
    /// One with <c>height: max-content</c> is as tall as its content too, and one whose own percentage
    /// comes to auto has an auto height. A box with a percentage height was 0px tall in both: in a block
    /// with an auto height, one with <c>height: 100%</c> around another left the inner one without a
    /// height, where browsers make both as tall as what is in them.
    /// </remarks>
    private bool HasIndefiniteHeight =>
        HasAutoHeight || IsIntrinsicSizingHeightKeyword(Height) || HeightPercentageResolvesToAuto();

    /// <summary>
    /// Whether this box's height is <c>auto</c>, so that a percentage of it has nothing to refer to
    /// (CSS 2.1 §10.5). It counts as that, too, while a column lays the box out at a height it has flexed
    /// it to, where that is not definite (<see cref="_flexedHeightIsDefinite"/>).
    /// </summary>
    internal bool HasAutoHeight =>
        string.IsNullOrEmpty(Height) || Height == CssConstants.Auto || _flexedHeightIsDefinite is false;

    /// <summary>
    /// CSS2.1 §10.6.4: the used <em>content</em>-box height of an out-of-flow box whose
    /// <c>height</c> is <c>auto</c> but whose <c>top</c> and <c>bottom</c> are both specified —
    /// the constraint equation
    /// <c>top + margin-top + border + padding + height + padding + border + margin-bottom + bottom</c>
    /// <c> = containing-block height</c> leaves exactly one unknown, so the block size is
    /// <b>definite</b> even though no <c>height</c> declaration names it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The definiteness is what callers are after, not just the number. Percentage heights inside
    /// such a box resolve against it rather than falling back to <c>auto</c> (§10.5), and a flex or
    /// grid container sized this way has a definite main/block size to hand out to its items
    /// (CSS Flexbox §9.2). Both were reading the <c>height</c> declaration alone and so treated
    /// <c>position: absolute; inset: 0</c> — the shape a full-viewport app shell is written in — as
    /// content-sized: WPT <c>css-flexbox/percentage-heights-002</c> is a
    /// <c>position: absolute; top/right/bottom/left: 0</c> column flex container over a red
    /// backdrop, and every percentage in it collapsed to the text's own height, leaving the page
    /// red where the test says "you should see no red".
    /// </para>
    /// <para>
    /// Read at measurement time, before block sizes resolve bottom-up, so the containing block's
    /// extent comes from <see cref="GetAbsoluteContainingBlockPaddingBox"/> — which already walks
    /// up a chain of inset-sized ancestors — rather than from a <see cref="CssBoxProperties.Size"/>
    /// that has not settled. A box whose own used height is over-constrained to nothing returns
    /// <see langword="false"/>: a zero block size is indistinguishable here from one that has not
    /// been computed, and every caller treats it as indefinite anyway.
    /// </para>
    /// <para>
    /// Auto margins are not the §10.6.4 centring case: that applies only when none of the three of
    /// <c>top</c>, <c>height</c> and <c>bottom</c> is <c>auto</c>. With <c>height: auto</c> the
    /// spec sets an auto margin to zero and solves for the height, which is what
    /// <see cref="CssBoxProperties.ActualMarginTop"/> already holds.
    /// </para>
    /// </remarks>
    internal bool TryGetInsetDerivedContentHeight(out double contentHeight)
    {
        contentHeight = 0;

        // A table is as tall as its rows between the two.
        if (!GetsItsHeightBetweenInsets || IsTable)
            return false;

        double cbHeight;

        if (Position == CssConstants.Fixed && LayoutEnvironment != null)
        {
            cbHeight = FixedPositioningViewport().Height;
        }
        else
        {
            var cb = FindPositionedContainingBlock();

            // A box that is its own positioned containing block has no outer extent to solve
            // against; the recursion in GetAbsoluteContainingBlockPaddingBox makes the same guard.
            if (ReferenceEquals(cb, this))
                return false;

            GetAbsoluteContainingBlockPaddingBox(cb, out _, out _, out _, out cbHeight);
        }

        if (cbHeight <= 0)
            return false;

        double resolved = cbHeight
            - ParseUsedLength(Top, cbHeight) - ParseUsedLength(Bottom, cbHeight)
            - ActualMarginTop - ActualMarginBottom
            - ActualPaddingTop - ActualPaddingBottom
            - ActualBorderTopWidth - ActualBorderBottomWidth;

        if (double.IsNaN(resolved) || double.IsInfinity(resolved))
            return false;

        // §10.7: the used height is then clamped, and the clamped value is the definite one.
        resolved = ClampInsetDerivedContentHeight(resolved, cbHeight);

        contentHeight = resolved;
        return contentHeight > 0;
    }

    /// <summary>
    /// Whether this is an out-of-flow box that has its height from its <c>top</c> and <c>bottom</c> (CSS2.1 §10.6.4).
    /// </summary>
    /// <remarks>
    /// Aligned in the space between the two, it is as tall as its content. And an aspect ratio gives it another height where
    /// it has a width without that, one of its own or the one between its <c>left</c> and <c>right</c>, but not where
    /// <c>align-self: stretch</c> has it fill that space.
    /// </remarks>
    private bool GetsItsHeightBetweenInsets
    {
        get
        {
            if (Position is not (CssConstants.Absolute or CssConstants.Fixed)
                || !string.IsNullOrEmpty(Height) && Height != CssConstants.Auto
                || Top is null or CssConstants.Auto || Bottom is null or CssConstants.Auto || AlignsBetweenBlockInsets())
            {
                return false;
            }

            if (!TryParseAspectRatio(AspectRatio, out double ratio) || !(ratio > 0) || HasStretchKeyword(AlignSelf)
                || HasItsHeightBeforeItsWidth)
            {
                return true;
            }

            bool hasWidth = string.IsNullOrEmpty(Width) || Width == CssConstants.Auto
                ? IsBetweenInlineInsets && !AlignsBetweenInlineInsets()
                : !IsIntrinsicSizingWidthKeyword(Width);

            return !hasWidth;
        }
    }

    private bool IsBetweenInlineInsets =>
        Left is not (null or CssConstants.Auto) && Right is not (null or CssConstants.Auto);

    private static bool HasStretchKeyword(string? alignment) =>
        string.Equals(alignment?.Trim(), "stretch", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Lays out again, once this box's height is known, the absolutely positioned boxes it is the
    /// containing block of whose height or place depends on that height and that were placed against
    /// another (CSS2.1 §10.6.4, §10.5, §9.3.2).
    /// </summary>
    /// <remarks>
    /// <para>
    /// An absolutely positioned box is laid out where it stands among its containing block's
    /// descendants, while the containing block is still laying them out. When the containing block's
    /// height comes from its content, it has none yet: a box with <c>top: 0; bottom: 0</c> and an auto
    /// height was as tall as nothing, one with <c>bottom: 0</c> stood above its containing block, and
    /// <c>top: 50%</c> or <c>height: 50%</c> came to nothing. reCAPTCHA marks a selected image tile with
    /// a tick drawn by a box with all four insets 0 over the tile, and no tick was drawn.
    /// <see cref="GetAbsoluteContainingBlockPaddingBox"/> finds the height early where a containing
    /// block's specified height or its own insets give it; this covers the rest.
    /// </para>
    /// <para>
    /// The boxes are found by a walk that stops at every positioned box, the containing block of the
    /// absolutely positioned boxes inside it, so a layout walks each box once. Only a box whose
    /// <c>bottom</c> is set, or whose <c>top</c>, <c>height</c>, <c>min-height</c> or <c>max-height</c>
    /// is a percentage, depends on the height, and only one placed against another height, or one whose
    /// first layout left a grid in it unfinished, is laid out again. So is a child of a grid that was not
    /// placed between the grid lines it names, which the grid only has once its tracks are sized.
    /// </para>
    /// <para>
    /// A box with vertical text is laid out on its side, and the height it has there is its width on the page,
    /// which is what the boxes in it are placed against. So those with a <c>right</c>, or with a percentage for
    /// their <c>left</c> or their width, are laid out again for that.
    /// </para>
    /// </remarks>
    internal void LayOutAbsposAgainstResolvedHeight(ILayoutEnvironment g)
    {
        // What waits in a column is laid out later, in its height.
        if (!PlacesAbsposByItsHeight || HasWaitingContent)
            return;

        List<CssBox>? stale = null;
        CollectAbsposPlacedAgainstAnotherHeight(this, ref stale);
        if (stale is null)
            return;

        foreach (var box in stale)
        {
            box._laidOutForTheHeightOf = this;
            box.PerformLayout(g);
            box._laidOutForTheHeightOf = null;
        }
    }

    /// <summary>
    /// Whether this box is the containing block of the absolutely positioned boxes in it, and has no height
    /// before its content is laid out. The initial containing block's is the viewport's, known from the start.
    /// </summary>
    private bool PlacesAbsposByItsHeight =>
        ParentBox is not null
        && (IsPositioned
            || IsNestedViewportRoot
            || NativeAnchorPlacement.Enabled && EstablishesNonPositionAbsPosContainingBlock());

    /// <summary>
    /// While this absolutely positioned box is laid out again for the height of its containing block, that
    /// block. The boxes between the two have been laid out by then, and are not again after it.
    /// </summary>
    private CssBox? _laidOutForTheHeightOf;

    private void CollectAbsposPlacedAgainstAnotherHeight(CssBox parent, ref List<CssBox>? stale)
    {
        foreach (var child in parent.Boxes)
        {
            if (child.Position == CssConstants.Absolute)
            {
                bool isStale = child.HasUnfinishedContent || child.GridLinesOnThePage != child.PlacedBetweenGridLines;

                if (child.AbsposContainingBlockHeight is { } placedAgainst
                    && (isStale || child.DependsOnContainingBlockHeight())
                    && ReferenceEquals(child.FindPositionedContainingBlock(), this))
                {
                    child.GetAbsoluteContainingBlockPaddingBox(this, out _, out _, out double width, out double height);
                    if (isStale || Math.Abs((IsOnItsSideForNow ? width : height) - placedAgainst) > 0.01)
                        (stale ??= []).Add(child);
                }

                continue;
            }

            if (child.IsPositioned || child.HasWaitingContent)
                continue;

            CollectAbsposPlacedAgainstAnotherHeight(child, ref stale);
        }
    }

    /// <summary>
    /// Whether this absolutely positioned box's height or place depends on its containing block's
    /// height: its <c>bottom</c> is set, or its <c>top</c>, <c>height</c>, <c>min-height</c> or
    /// <c>max-height</c> is a percentage. Or the same of its width, where that containing block is laid out
    /// on its side.
    /// </summary>
    private bool DependsOnContainingBlockHeight()
    {
        if (InVerticalFrameLayout && FindPositionedContainingBlock().IsOnItsSideForNow)
        {
            return Right is not (null or CssConstants.Auto)
                || IsPercentage(Left) || IsPercentage(WidthOnThePage) || IsPercentage(MinWidth) || IsPercentage(MaxWidth);
        }

        return Bottom is not (null or CssConstants.Auto)
            || Top is not null && Top.Contains('%')
            || Height is not null && Height.Contains('%')
            || MinHeight is not null && MinHeight.Contains('%')
            || MaxHeight is not null && MaxHeight.Contains('%');
    }

    /// <summary>
    /// Whether this box is laid out on its side in the layout in progress, and not turned yet: its height there
    /// is the width it will have on the page.
    /// </summary>
    private bool IsOnItsSideForNow => InVerticalFrameLayout && WillBeVerticalTransposed();

    /// <summary>
    /// CSS2.1 §10.7 over the §10.6.4 result: <c>min-height</c> and <c>max-height</c> clamp the
    /// height the inset pair solved for, in the content-box frame that solution is stated in.
    /// </summary>
    private double ClampInsetDerivedContentHeight(double contentHeight, double cbHeight)
    {
        double? ToContentHeight(string declaration)
        {
            // One by the content is not known before that is laid out (HoldToHeightLimits).
            if (string.IsNullOrEmpty(declaration) || declaration == CssConstants.Auto || IsSizeByContent(declaration)
                || declaration.Equals("none", StringComparison.OrdinalIgnoreCase))
                return null;

            double length = ParseUsedHeight(declaration, cbHeight);
            return double.IsNaN(length) || double.IsInfinity(length)
                ? null
                : ResolveSpecifiedHeightToContentBox(length);
        }

        if (ToContentHeight(MaxHeight) is { } max && max < contentHeight)
            contentHeight = max;

        if (ToContentHeight(MinHeight) is { } min && min > contentHeight)
            contentHeight = min;

        return Math.Max(0, contentHeight);
    }

    /// <summary>CSS Sizing 4 §4: <c>true</c> when this box's block (height) axis is
    /// <c>auto</c> but resolvable from its used width and preferred
    /// <c>aspect-ratio</c>, so its used height is definite for percentage-height
    /// descendants. Scoped by <see cref="CanTransferAspectRatioToBlockHeight"/>,
    /// matching <see cref="TryResolveAspectRatioBlockHeight"/>'s applicability.</summary>
    /// <remarks>
    /// Not where a column flexes the box from that height, and percentages in it refer to the one it is flexed to
    /// (<see cref="HoldsUnresolvedPercentages"/>). It measures the box without that first
    /// (<see cref="IsMeasuredWithoutItsRatio"/>).
    /// </remarks>
    internal bool HasDefiniteAspectRatioBlockHeight() => TryGetDefiniteAspectRatioBlockHeight(out _);

    /// <inheritdoc cref="HasDefiniteAspectRatioBlockHeight"/>
    private bool TryGetDefiniteAspectRatioBlockHeight(out double borderBoxHeight)
    {
        borderBoxHeight = 0;
        return !HoldsUnresolvedPercentages && !IsMeasuredWithoutItsRatio && TryGetAspectRatioBlockHeight(out borderBoxHeight);
    }

    /// <summary>CSS Sizing 4 §4: the used border-box height this box's auto block
    /// axis takes from its used width and preferred aspect ratio, for the layout
    /// paths that live outside <see cref="CssBox"/> — an atomic inline-level box
    /// computes its own height in
    /// <see cref="CssLayoutEngine"/>'s inline flow rather than in
    /// <see cref="ResolveUsedBlockHeight"/>.</summary>
    internal bool TryGetAspectRatioBlockHeight(out double borderBoxHeight)
    {
        borderBoxHeight = 0;

        // Whether there is a ratio comes first. A percentage height is asked what it comes to after that,
        // which goes up the chain of its containing blocks, and asked here, too, in a box without one, it
        // went up it twice from each: 3 seconds for nine rows and columns with `height: 100%` in each other.
        //
        // Nor is there a height while the width is still looked for, in the content of the box or of one around it.
        // An image with `height: 100%` in a float with a ratio of 2 was half as wide as the space there is for the
        // float, the width that has until then, and made the float as wide. In browsers it has its own width. Only an
        // item of a column that is finding its lines has its width already, and they break by the height that gives it.
        return TryGetPreferredRatioForBlockTransfer(out _)
            && _contentMeasurementDepth == 0 && (ParentBox is { IsFindingItsLines: true } || !IsInsideContentMeasurement())
            && CanTransferAspectRatioToBlockHeight
            && TryResolveAspectRatioBlockHeight(out borderBoxHeight);
    }

    /// <summary>
    /// CSS2.1 §10.5: the containing-block height a percentage <c>height</c>
    /// (or percentage <c>min-/max-height</c>) resolves against.  For
    /// fixed-position boxes this is the viewport; for other absolutely
    /// positioned boxes it is the height of the <em>positioned</em> containing
    /// block's padding box (the viewport when that is the initial containing
    /// block) — an abspos box's containing block always has a definite height,
    /// unlike the flow containing block, whose height may be auto/indefinite.
    /// Otherwise the flow containing block's used <em>content</em> height is
    /// returned: §10.5 resolves a percentage against the containing block's
    /// content box, so the containing block's own padding and border are not part
    /// of the basis in either branch below.
    /// </summary>
    private double PercentageHeightContainingBlockHeight()
    {
        if (Position == CssConstants.Fixed && LayoutEnvironment != null)
            return FixedPositioningViewport().Height;

        if (Position == CssConstants.Absolute)
        {
            var cb = FindPositionedContainingBlock();
            GetAbsoluteContainingBlockPaddingBox(cb, out _, out _, out _, out double cbHeight);
            return cbHeight;
        }

        var flowCb = PercentageHeightContainingBlock;

        if (flowCb?.ParentBox == null && LayoutEnvironment != null)
            return LayoutEnvironment.ViewportSize.Height;

        // An image in a cell refers to the height that the cell declares, and not to the one it gets from its row.
        if (flowCb is not null && TryGetOwnHeightOfCell(flowCb, out double cellHeight))
            return cellHeight;

        // A flow containing block with a definite (non-auto, non-percentage)
        // specified height exposes that height to its percentage-height
        // children even before its own block size is applied. Block heights
        // resolve bottom-up — children lay out (and resolve their percentages)
        // before the containing block sets its used height — and a fixed-height
        // box, unlike a percentage-height one, is not pre-resolved into
        // Size.Height (see the §10.5 pre-resolution in the layout pass). Reading
        // Size.Height here would then yield 0 and collapse every percentage-height
        // child. Derive the basis straight from the specification instead, the
        // same way the abspos IMCB fallback does for a definite containing block.
        if (flowCb != null && flowCb.Height != CssConstants.Auto && !string.IsNullOrEmpty(flowCb.Height)
            && !flowCb.Height.Contains('%'))
        {
            double cssHeight = flowCb.ParseUsedHeight(flowCb.Height, 0);

            // §10.5 resolves the percentage against the containing block's *content* box.
            // Normalising the specified height to a border box instead added the containing
            // block's own padding and border to every percentage inside it: a `height: 100%`
            // child of a `height: 32px` box with a 2px border came out 36px, and 42px with
            // 5px of padding. It went unnoticed because the two coincide whenever the
            // containing block has neither, and because `box-sizing: border-box` — where the
            // specified height already *is* the border box — takes the no-op path through
            // both conversions.
            //
            // And of the height it ends up with, by its min-height or max-height (§10.7): half of a
            // block with `height: 150px; min-height: 200px` is 100px, and was 75.
            //
            // No height is one, too, and not what is in the block, which overflows it: `top: 50%` in a block
            // with `height: 0` is nothing.
            if (cssHeight > 0 || IsSizeConstraintLength(flowCb.Height))
                return flowCb.ClampToContentHeightBounds(flowCb.ResolveSpecifiedHeightToContentBox(cssHeight));
        }

        // §10.6.4 again: the containing block is out of flow with an auto height that its own
        // top/bottom pair makes definite. Its Size.Height is still 0 at this point for the same
        // bottom-up reason the definite-declaration branch above exists.
        if (flowCb != null && flowCb.TryGetInsetDerivedContentHeight(out double insetHeight))
            return insetHeight;

        // And §9.8 of CSS Flexbox: it is an item that its row gives a height.
        if (flowCb != null && flowCb.TryGetHeightInItsRow(out double heightInItsRow))
            return heightInItsRow;

        // CSS Sizing 4 §4: or its aspect ratio gives it one, which its min-height and max-height hold.
        if (flowCb?.HeightForPercentages(null) is { } heightOfItsRatio)
            return heightOfItsRatio;

        return flowCb?.ContentHeightForPercentages() ?? 0;
    }

    /// <summary>
    /// The height of this box's content box, which has a definite height that is not a length, for a
    /// percentage height in it to resolve against: its used height, as far as layout has settled it.
    /// </summary>
    /// <remarks>
    /// While the box lays its lines out it has no height, though what is on them and the floats among them
    /// are laid out then: with <c>height: 50%</c> in a 400px block, an inline-block and a float with
    /// <c>height: 50%</c> among its text are 100px tall in browsers. It is found as it was before the lines
    /// were begun (<see cref="DefiniteHeightBeforeContent"/>).
    /// </remarks>
    private double ContentHeightForPercentages()
    {
        double height = Size.Height > 0 ? Size.Height : DefiniteHeightBeforeContent() ?? 0;

        // Size.Height is a border box, so the padding and border come off it to leave the
        // content height percentages resolve against.
        return Math.Max(0, height
            - ActualPaddingTop - ActualPaddingBottom
            - ActualBorderTopWidth - ActualBorderBottomWidth);
    }

    /// <summary>
    /// The first box to ask for the height that a percentage of this one's height, or a limit of it, refers to: its
    /// containing block, or the column with a height that a block-level image is an item of.
    /// </summary>
    /// <remarks>
    /// The host puts such an image in an anonymous block (<see cref="CssLayoutEngine.WrappedImageOf"/>), and the column flexes
    /// that. It is as tall as the image then, and a percentage of its height is one of what the percentage came to: with
    /// <c>height: 50%</c>, an image in a column of 200px was 50px tall. A column that gets its height from its row, though, has
    /// placed what is below the image by then, and the image stays within the block.
    /// </remarks>
    internal CssBox? FirstBlockForPercentageHeights =>
        BlockAroundThisImage is { _holdsImageOfItsColumn: true } block ? block.ParentBox : ContainingBlock;

    /// <summary>
    /// The height of the grid area that this block-level image is in, if it is an item of a grid: that is its containing block
    /// (CSS Grid §6.2), and not the grid. <see cref="double.NaN"/> while the rows are sized, and null for any other box.
    /// </summary>
    internal double? HeightOfAreaAroundThisImage => BlockAroundThisImage?.GridAreaHeight;

    /// <summary>
    /// CSS2.1 §10.7: the block size a percentage <c>min-height</c>/<c>max-height</c> on this box
    /// resolves against, or <see langword="false"/> when the containing block's block size is
    /// indefinite — the percentage then takes its initial value (<c>0</c> for <c>min-height</c>,
    /// <c>none</c> for <c>max-height</c>).
    /// </summary>
    /// <remarks>
    /// <para>Unlike <see cref="PercentageHeightContainingBlockHeight"/> this walks <b>past anonymous
    /// boxes</b>. An anonymous block is not an element: it has no author height, so its block size
    /// is always content-derived, and stopping at one would make every percentage inside it resolve
    /// to the initial value. Browsers skip them and resolve against the nearest real element, which
    /// is exactly what WPT <c>css-sizing/image-percentage-max-height-in-anonymous-block</c> and
    /// <c>css-sizing/block-image-percentage-max-height-inside-inline</c> are built to check: in both
    /// the <c>&lt;img&gt;</c> lands in an anonymous block, and its <c>max-height: 100%</c> must still
    /// see the <c>height: 100px</c> <c>&lt;div&gt;</c> two boxes up.</para>
    /// <para>Read at measurement time, before block heights are resolved bottom-up, so a definite
    /// basis is derived from the <em>specified</em> height rather than from
    /// <see cref="CssBoxProperties.Size"/> — which is still 0 for an ancestor that has not been laid
    /// out yet.</para>
    /// </remarks>
    internal bool TryGetPercentageBlockSizeBasis(out double basis)
    {
        basis = 0;

        // An out-of-flow box's containing block is a padding box with a definite height (the
        // viewport for the initial containing block), so a percentage never resolves to the
        // initial value there.
        if (Position is CssConstants.Absolute or CssConstants.Fixed)
        {
            basis = PercentageHeightContainingBlockHeight();
            return basis > 0;
        }

        if (HeightOfAreaAroundThisImage is { } areaHeight)
        {
            basis = areaHeight > 0 ? areaHeight : 0;
            return basis > 0;
        }

        for (var cb = FirstBlockForPercentageHeights; cb != null; cb = cb.ContainingBlock)
        {
            // The initial containing block is the viewport, which is always definite (§10.5).
            if (cb.ParentBox == null)
            {
                if (LayoutEnvironment == null)
                    return false;

                basis = LayoutEnvironment.ViewportSize.Height;
                return basis > 0;
            }

            if (TryGetOwnHeightOfCell(cb, out basis))
                return true;

            bool heightIsAuto = cb.HasIndefiniteHeight;

            if (!heightIsAuto && !cb.Height.Contains('%'))
            {
                double cssHeight = cb.ParseUsedHeight(cb.Height, 0);
                if (cssHeight > 0 || IsSizeConstraintLength(cb.Height))
                {
                    basis = cb.ClampToContentHeightBounds(cb.ResolveSpecifiedHeightToContentBox(cssHeight));
                    return true;
                }

                return false;
            }

            // CSS Sizing 4 §4: an auto block axis that the box's aspect ratio makes definite is a
            // definite basis, the same exception HeightPercentageResolvesToAuto makes. Within the
            // box's own min-height and max-height, as above.
            if (heightIsAuto && cb.TryGetDefiniteAspectRatioBlockHeight(out basis))
            {
                basis = Math.Max(0, basis - cb.ToBorderBoxHeight(0));
                basis = cb.HoldToContentHeightLimits(basis, basis);
                return true;
            }

            // CSS2.1 §10.6.4: so is an auto block axis an out-of-flow box's own top/bottom pair
            // solves for — the same exception, and made in the same two places. And so is that of an
            // item that a row with a height stretches (CSS Flexbox §9.8).
            if (heightIsAuto && (cb.TryGetInsetDerivedContentHeight(out basis) || cb.TryGetHeightInItsRow(out basis)))
                return true;

            // A real element with an auto (or already-resolved percentage) height: its used block
            // size, when layout has settled it, and otherwise indefinite. A table cell is one here in
            // any case. In a table that its row or its grid makes 300px tall, `min-height: 50%` was
            // 150px in a cell that no element made, where browsers have it as in any other cell.
            if (cb.HtmlTag != null && !cb.IsBlockifiedInlineSplit || cb.Display == CssConstants.TableCell)
            {
                basis = heightIsAuto ? 0 : cb.ContentHeightForPercentages();
                return basis > 0;
            }

            // Anonymous, or an inline blockified by a block-inside-inline split: keep climbing.
        }

        return false;
    }

}
