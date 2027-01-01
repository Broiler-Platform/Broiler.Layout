using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;


namespace Broiler.Layout.Engine;

internal partial class CssBox : CssBoxProperties, IDisposable
{
    /// <summary>
    /// CSS2.1 §9.7: a float has its computed <c>display</c> blockified, exactly as an out-of-flow box
    /// does. Only the out-of-flow half of that rule was implemented, and this is the part of the
    /// missing half that is a rendering defect rather than a refinement.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A floated <em>replaced</em> element — an <c>&lt;img&gt;</c>, a <c>&lt;canvas&gt;</c> — stayed
    /// inline-level and took <see cref="PerformLayoutImp"/>'s else-branch, which resolves no size of
    /// its own: an inline box is sized from its words, and a replaced box has none. It laid out 0×0
    /// at (0, 0) and painted nothing whatsoever — no image, no border, no background — and occupied
    /// no layout space either, so any floated image on a page simply vanished. Measured before the
    /// fix: an <c>&lt;img&gt;</c> that paints 4 096 pixels unfloated painted zero anywhere on the
    /// canvas with <c>float: left</c>. Found on WPT <c>css-images/object-fit-contain-svg-001i</c>,
    /// which floats every one of its images and so rendered a blank page.
    /// </para>
    /// <para>
    /// Narrowed to replaced boxes deliberately. A floated non-replaced inline is sized from its words
    /// today and does render, so blockifying <em>every</em> float is a wider behavioural change than
    /// this defect needs. §9.7 asks for that too and it is worth doing — on its own evidence and its
    /// own sweep, not smuggled in here.
    /// </para>
    /// </remarks>
    internal bool IsBlockifiedFloatedReplaced =>
        Float != CssConstants.None && (IsImage || IntrinsicReplacedSize is { Width: > 0, Height: > 0 });

    /// <summary>
    /// Whether a concrete <c>justify-self</c> alignment (one that actually shifts
    /// the box) is in effect, after resolving <c>auto</c> to the parent's
    /// <c>justify-items</c> and the legacy <c>text-align:-webkit-*</c> fallback.
    /// Mirrors the resolution in <see cref="PerformLayoutImp"/>'s block
    /// justify-self step; used to avoid double-applying alignment with the
    /// CSS2.1 §10.3.3 over-constrained-margin positioning.
    /// </summary>
    private bool HasConcreteJustifySelf()
    {
        string js = JustifySelf?.Trim().ToLowerInvariant() ?? "auto";
        if (js == "auto")
            js = ParentBox?.JustifyItems?.Trim().ToLowerInvariant() ?? "normal";
        if (js is "normal" or "stretch" or "auto" or "legacy")
        {
            js = (ParentBox?.TextAlign?.Trim().ToLowerInvariant()) switch
            {
                "-webkit-right" => "right",
                "-webkit-center" => "center",
                "-webkit-left" => "left",
                _ => js,
            };
        }
        return js is "center" or "end" or "flex-end" or "self-end" or "right"
            or "start" or "flex-start" or "self-start" or "left";
    }

    /// <summary>
    /// CSS Overflow 3 §3.3 (overflow viewport propagation): when the root element's <c>overflow</c>
    /// is <c>visible</c>, the <c>&lt;body&gt;</c>'s is applied to the <b>viewport</b> instead, and
    /// the body's own used value becomes <c>visible</c>. The root element's own non-<c>visible</c>
    /// value is propagated the same way and the body's is then left alone.
    /// </summary>
    /// <remarks>
    /// Broiler had no propagation at all, so <c>body { overflow: hidden }</c> — one of the most
    /// common declarations there is — clipped the body's own box instead of the viewport. WPT
    /// <c>css-overflow/overflow-body-propagation-009</c> is the sharp version: a 30×30 body clipped
    /// a 10 000px child down to 0.3 % of the canvas where the reference fills 82 %. Idempotent, so
    /// running it on every layout pass is safe: once the body reads <c>visible</c> there is nothing
    /// left to move.
    /// </remarks>
    internal void ApplyViewportOverflowPropagation()
    {
        // The value goes to the *viewport*, not to the root element's box: Broiler's canvas already
        // clips there, so the propagation is exactly the removal of the body's own clip. Putting it
        // on the root box instead would clip at the root's border box, which is not the same
        // rectangle once the body has margins.
        if (IsBody && HandsItsOverflowToTheViewport())
            Overflow = CssConstants.Visible;
    }

    /// <summary>
    /// Whether the <c>overflow</c> that this <c>&lt;body&gt;</c> has is the viewport's (see
    /// <see cref="ApplyViewportOverflowPropagation"/>).
    /// </summary>
    private bool HandsItsOverflowToTheViewport()
    {
        if (Overflow == CssConstants.Visible || ParentBox is not { IsRootElement: true } root)
            return false;

        // The root's own value wins and is what the viewport already uses; the body's is then not
        // propagated, and (per §3.3) it keeps it.
        if (root.Overflow != CssConstants.Visible)
            return false;

        // Only the *first* <body> propagates, and only if it generates a box. A document with two
        // of them (WPT css-overflow/overflow-body-propagation-016) must leave the second one's
        // `overflow: hidden` clipping its own contents — and if the first generates no box, nothing
        // propagates at all rather than the turn passing to the second.
        return root.Boxes.Find(static box => box.IsBody) == this && Display != CssConstants.None;
    }

    /// <summary>
    /// Whether this is a <c>&lt;body&gt;</c> that scrolls down in place of the viewport, for no more than its
    /// <c>overflow-x</c>, as with <c>html, body { height: 100%; overflow-x: hidden }</c>. The one of the root element is the
    /// viewport's there, so the body keeps its own, and it has a height that is not that of what is in it.
    /// </summary>
    /// <remarks>
    /// A browser scrolls such a body to the end of the page. Here, the page would end with the body, after one view of it. So
    /// the body is painted as if it cut off nothing, which looks the same in that view, unless the host has scrolled it
    /// (<see cref="ScrollTopAttr"/>) and there is something above the view to cut off.
    /// </remarks>
    internal bool ScrollsInPlaceOfTheViewport =>
        ScrollsDownForItsOverflowX && IsBody && IsScrollContainer
        && (!IsAutoSize(Height) && !HeightPercentageResolvesToAuto() || MaxHeight is not (null or "" or CssConstants.None))
        && string.IsNullOrEmpty(GetAttribute(ScrollTopAttr)) && string.IsNullOrEmpty(GetAttribute(ScrollLeftAttr));

    /// <summary>
    /// The height the host's DOM parser gives a <c>&lt;br&gt;</c> it takes to make an empty line
    /// (see <see cref="ResolveBrLineHeight"/>).
    /// </summary>
    private const string ParserEmptyLineHeight = ".95em";

    /// <summary>
    /// Gives a <c>&lt;br&gt;</c> the height of the empty line it makes, or none where it ends a
    /// line of content instead of making one.
    /// </summary>
    /// <param name="lineOwner">
    /// The box on whose lines it is flowed, or null where it is laid out as a block (see
    /// <see cref="CssLayoutEngine.BrEndsLine"/>).
    /// </param>
    /// <remarks>
    /// <para>
    /// The parser gives a height, too, but it goes by the boxes right before the <c>&lt;br&gt;</c>,
    /// and not by the line. It takes <c>&lt;a&gt;one&lt;/a&gt;</c> for no text, as that is in the
    /// element, and there was an empty line after it. In <c>one&lt;b&gt;&lt;br&gt;&lt;/b&gt;</c> it
    /// does not see that the line has ended, and a <c>&lt;br&gt;</c> after it made no empty line. So
    /// it is decided here for each <c>&lt;br&gt;</c>, whatever the parser says.
    /// </para>
    /// <para>
    /// The empty line is a line box holding nothing but the <c>&lt;br&gt;</c>, as tall as the strut of
    /// its block and that of the element the <c>&lt;br&gt;</c> is in make it together (CSS2.1 §10.8.1;
    /// see <see cref="CssLayoutEngine.EmptyLineExtent"/>). The parser's .95em is shorter than that:
    /// 15.2px against a 20px line height, where browsers make the line 20px, and against the 19px of a
    /// 16px font's own. The line height of the element alone was, too, in a <c>&lt;small&gt;</c>.
    /// </para>
    /// <para>
    /// A block lays a <c>&lt;br&gt;</c> out through <see cref="PerformLayoutImp"/>, which calls
    /// this; the lines a box lays out in one pass, an inline-block's or a flex or grid item's, flow
    /// it in <c>CssLayoutEngine.FlowBox</c>, which calls this too.
    /// </para>
    /// </remarks>
    internal void ResolveBrLineHeight(CssBox? lineOwner)
    {
        if (CssLayoutEngine.BrEndsLine(this, lineOwner))
        {
            Height = CssConstants.Auto;
        }
        else if ((string.IsNullOrEmpty(Height) || Height is CssConstants.Auto or ParserEmptyLineHeight) && ActualLineHeight > 0)
        {
            var (above, below) = CssLayoutEngine.EmptyLineExtent(lineOwner ?? CssLayoutEngine.BlockWithTheLinesOf(this), this);

            // Without the zoom the line height has: a height is zoomed when it is resolved.
            Height = ((above + below) / EffectiveZoom).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + "px";
        }
    }

    protected virtual void PerformLayoutImp(ILayoutEnvironment g)
    {
        LayoutWorkTrace.Count(LayoutWorkTrace.Counters.BoxesLaidOut);

        HasUnfinishedContent = false;
        _awaitsItsHeight = PlacesAbsposByItsHeight;

        ResetCollapsedMarginState();
        HeightBeforeItsLimits = HeightBeforeItsRowsFlexed = null;
        HeightGoesByMoreThanItsContent = false;
        WaitsForItsColumn = false;
        ForgetWaitingContent();
        LaidOutAtItsHeight = IsFlexContainer() ? !HeightPercentageResolvesToAuto() : !HeightOnThePage.Contains('%');
        NoteReferencesToItsHeight();

        ApplyViewportOverflowPropagation();

        // CSS Display 3 §2.5: a box that is not generated takes no room, nor does anything in it. One with a `height` or
        // out of the flow was laid out all the same, and the document counted as if it reached down to its end.
        if (Display == CssConstants.None)
        {
            Size = SizeF.Empty;
            PlaceBelowPreviousSibling();
            return;
        }

        RectanglesReset();
        MeasureWordsSize(g);

        if (IsBrElement)
            ResolveBrLineHeight(lineOwner: null);

        // CSS Box Model 4 §6.2: margin-trim zeroes the block-axis margins of
        // this container's first/last in-flow block-level children before they
        // are laid out, so the trimmed margins collapse to nothing.
        ApplyMarginTrim();

        // CSS2.1 §9.7: an out-of-flow (absolutely/fixed positioned) box has its
        // computed 'display' blockified — an inline-level abspos element (e.g. a
        // positioned <a> or <span>) is laid out as a block. Route it through the
        // block path so it resolves its own used width (shrink-to-fit per §10.3.7)
        // and its inset position (ComputeStaticAndFloatPosition), rather than the
        // inline else-branch which would leave its Size/Location uncomputed and let
        // it report the static line-box rectangle instead of its inset box.
        bool isOutOfFlow = Position == CssConstants.Absolute || Position == CssConstants.Fixed;

        if (IsBlock || isOutOfFlow || IsBlockifiedFloatedReplaced || IsBlockifiedByItsPlace || Display == CssConstants.ListItem || Display == CssConstants.Table || Display == CssConstants.InlineTable || Display == CssConstants.TableCell || Display == CssConstants.TableCaption)
        {
            // Because their width and height are set by CssTable.
            //
            // Except when the table is out of flow: CSS2.1 §10.3.5/§10.3.7 shrink-to-fit
            // a floated or absolutely positioned table just like any other such box, and
            // ComputeStaticAndFloatPosition below needs that width *before* it places the
            // box — a right float is positioned at (container right − width). Skipping the
            // resolution left Size.Width at zero there, so a `float: right` table was
            // placed hard against the right edge and then grew off the viewport: the
            // MediaWiki thumbnail (`figure[typeof~='mw:File/Thumb']`, which the skin makes
            // `display: table; float: right`) vanished entirely, taking its reserved space
            // with it so the article text reflowed across the full column. The table
            // algorithm still sizes the columns afterwards, exactly as it already does for
            // `display: inline-table`, which reaches this branch and has always been right.
            bool widthComesFromTableAlgorithm = Display == CssConstants.Table
                && Float == CssConstants.None
                && !isOutOfFlow;

            if (Display != CssConstants.TableCell && !widthComesFromTableAlgorithm)
            {
                ResolveBlockUsedWidth(g);
            }

            if (Display != CssConstants.TableCell)
            {
                ComputeStaticAndFloatPosition();
            }

            double widthAtPlacement = Size.Width;

            PreResolveDefiniteHeightForDescendants();
            LayoutBlockChildren(g);

            RealignRightFloatAfterContentSizing(widthAtPlacement);
            ResolveTableAutoMargins();
        }
        else
        {
            PlaceBelowPreviousSibling();
        }

        // CSS Overflow 4 §5: the clamp runs once the children are laid out (the
        // line count it cuts on exists only then) and before the height is
        // resolved, so the container is sized to the lines it kept.
        ApplyLineClamp(g);

        // HTML §15.5.13: a fieldset's rendered legend belongs to the block-start border, not to the
        // content. Before the column pass and the height, so both see the flow the legend leaves.
        ApplyFieldsetLegendPlacement();

        ApplyMultiColumnPostLayout();
        ResolveUsedBlockHeight();
        ApplyMinMaxHeightConstraints();
        ApplyFloatExplicitHeight();
        _awaitsItsHeight = false;
        LayOutAbsposAgainstResolvedHeight(g);
        AlignOutOfFlowGridChildren();
        PositionAbsoluteBox();
        ApplyBlockAlignContent();
        ApplyBlockJustifySelf();
        ApplyRelativePositionOffset();
        CreateListItemBox(g);

        if (!IsFixed)
        {
            var actualWidth = Math.Max(GetMinimumWidth(asMeasured: true) + CssBoxHelper.GetWidthMarginDeep(this), Size.Width < 90999 ? ActualRight - LayoutEnvironment.RootLocation.X : 0);
            LayoutEnvironment.ActualSize = CommonUtils.Max(LayoutEnvironment.ActualSize, new SizeF((float)actualWidth, (float)(ActualBottom - LayoutEnvironment.RootLocation.Y)));
        }
    }

    /// <summary>
    /// Puts a box that is not laid out as a block below what is before it, without a height: one that is not generated, or an
    /// inline-level box among blocks, as a &lt;br&gt; that the host took out of a &lt;span&gt;.
    /// </summary>
    /// <remarks>
    /// It kept a place it had, from the last layout or from being moved with its parent before it was laid out, and
    /// the text after it went further down with each layout. What is in it is not laid out either, and kept its place in the
    /// same way (see <see cref="CssLayoutEngine.FlowBox"/>).
    /// </remarks>
    private void PlaceBelowPreviousSibling()
    {
        if (LayoutBoxUtils.GetPreviousSibling(this) is { } before)
        {
            Location = new PointF(before.Location.X, (float)before.ActualBottom);
            ActualBottom = before.ActualBottom;
        }

        foreach (var child in Boxes)
            child.Location = Location;
    }

    /// <summary>
    /// Resolve the used inline size (width) of this block-level box: explicit /
    /// intrinsic-keyword/ shrink-to-fit (abspos, float, orthogonal) widths, the
    /// min/max-widthclamps, and auto-margin centering. Sets Size.Width.
    /// </summary>
    /// <summary>
    /// The width a content-sized box may take out of <paramref name="containingWidth"/>: for an
    /// absolutely or fixed positioned box, the containing block less the insets it specifies (CSS2.1
    /// §10.3.7 solves with an auto inset at 0; CSS Position 3 calls what is left the inset-modified
    /// containing block), or with neither, what its static position leaves; for any other box, the
    /// containing block. Margins, border and padding are the caller's to take off.
    /// </summary>
    private double OutOfFlowAvailableWidth(double containingWidth)
    {
        if (Position != CssConstants.Absolute && Position != CssConstants.Fixed)
            return containingWidth;

        if (Left is null or CssConstants.Auto && Right is null or CssConstants.Auto)
            return RoomAtStaticPosition();

        double insets = 0;
        if (Left != null && Left != CssConstants.Auto)
            insets += ParseUsedLength(Left, containingWidth);
        if (Right != null && Right != CssConstants.Auto)
            insets += ParseUsedLength(Right, containingWidth);

        return Math.Max(0, containingWidth - insets);
    }

    /// <summary>
    /// The room for the border box of this positioned box: what its insets and margins leave of its containing block.
    /// </summary>
    internal double RoomForPositionedBox() =>
        Math.Max(0, OutOfFlowAvailableWidth(PositionedContainingBlockWidth()) - ActualMarginLeft - ActualMarginRight);

    private protected void ResolveBlockUsedWidth(ILayoutEnvironment g)
    {
        // Each layout solves the side margins again, from the specified ones: at another width they
        // come to something else.
        SetSolvedSideMargins(null, null);

        // CSS2.1 §9.6.1: The containing block for a fixed-position
        // element is the viewport (initial containing block).
        // CSS2.1 §10.1: For absolutely positioned elements, the
        // containing block is the padding-box of the nearest
        // positioned ancestor.
        // Use the viewport width for percentage/auto resolution.
        double width;

        // Whether the width is the border box's, found from the insets (CSS2.1 §10.3.7), with the
        // margins already off it.
        bool widthFromInsets = false;

        if (Position == CssConstants.Fixed && LayoutEnvironment != null)
        {
            width = FixedPositioningViewport().Width;
        }
        else if (Position == CssConstants.Absolute)
        {
            var cb = FindPositionedContainingBlock();
            GetAbsoluteContainingBlockPaddingBox(cb, out _, out _, out width, out _);
        }
        else
        {
            width = ContainingBlock.Size.Width
                    - ContainingBlock.ActualPaddingLeft - ContainingBlock.ActualPaddingRight
                    - ContainingBlock.ActualBorderLeftWidth - ContainingBlock.ActualBorderRightWidth;
        }

        // The side margins are solved for this, also on a vertical page, whose lines are as long as the view is high.
        double containingContentWidth = width;

        double? principalLineLength = Position is CssConstants.Absolute or CssConstants.Fixed ? null : PrincipalLineLength();
        double? lineLengthInItsCell = Position is CssConstants.Absolute or CssConstants.Fixed ? null : LineLengthInItsCell();
        width = principalLineLength ?? lineLengthInItsCell ?? width;

        // The containing block's width stays the basis of a percentage max-/min-width (CSS2.1 §10.4)
        // whatever `width` below resolves to. It used to be that resolved width: `width: 500px;
        // max-width: 50%` was clamped to 250px of 500 rather than to 50% of the containing block.
        double basisWidth = width;

        // And what a content-sized box may take: the containing block less a positioned box's
        // specified insets (CSS2.1 §10.3.7 solves with an auto inset at 0). The box's own margins,
        // border and padding come off it where it is used.
        double contentSizedAvailable = OutOfFlowAvailableWidth(width);

        // CSS2.1 §10.3.4/§10.3.8: a block-level or out-of-flow *replaced* element resolves its width
        // with the inline rules (§10.3.2) — an auto width is its natural width, not the containing
        // block's, and for an absolutely positioned one it is not the inset constraint equation
        // either (one of the insets gives way, see LeftByInsets). The min/max pass inside settles
        // both axes together, and ResolveUsedBlockHeight reads the block one back.
        if (TryResolveReplacedBorderBoxSize(WidthBasis(), out double replacedWidth, out _))
        {
            width = replacedWidth;
        }
        else if (IsIntrinsicWidthKeyword(Width))
        {
            // CSS Sizing 3 §5: such a width (min-content / max-content / fit-content) is settled
            // below, from the content (IsIntrinsicSizingWidthKeyword). That goes for an
            // out-of-flow (absolutely/fixed positioned) box too: an intrinsic-keyword width
            // shrink-wraps to content rather than filling the inset-modified containing
            // block, so a `dialog:modal { inset:0; width:fit-content; margin:auto }` box
            // sizes to its content and the auto margins then centre it (§10.3.7). For such a
            // box, fit-content clamps to the space its insets leave (the inset-modified
            // containing block), not the full containing block.
        }
        else if (Width != CssConstants.Auto && !string.IsNullOrEmpty(Width))
        {
            // It is held to its limits below, as one that is auto.
            width = ResolveSpecifiedWidthToBorderBox(
                string.Equals(Width, "inherit", StringComparison.OrdinalIgnoreCase) && GetParent() is { } wParent
                    ? wParent.ActualWidth
                    : ParseLengthWithLineHeight(Width, width));
        }
        else if ((Position == CssConstants.Absolute || Position == CssConstants.Fixed)
            && Left != null && Left != CssConstants.Auto
            && Right != null && Right != CssConstants.Auto)
        {
            // CSS2.1 §10.3.7: For absolutely positioned, non-replaced
            // elements when width is auto and both left and right are
            // specified, compute width from the constraint equation:
            // left + margin-left + width + margin-right + right = CB width
            double cbContentWidth = width;

            if (Position == CssConstants.Fixed && LayoutEnvironment != null)
                cbContentWidth = FixedPositioningViewport().Width;

            double cssLeft = ParseUsedLength(Left, cbContentWidth);
            double cssRight = ParseUsedLength(Right, cbContentWidth);

            width = cbContentWidth - cssLeft - cssRight - ActualMarginLeft - ActualMarginRight;

            // That is the border box's width, the padding and the border being in the equation
            // too, and the content box is never narrower than nothing. It was taken for the content
            // box's, and under `box-sizing: content-box` the padding and the border were added to
            // it again; the margins were then taken off it again below, as for a box whose width is
            // its containing block's. In a 500px containing block, `left: 0; right: 0;
            // padding: 0 10px` made a box 520px wide, where browsers make it 500px wide, and 5px
            // margins took 10px more off it.
            width = Math.Max(width, ActualPaddingLeft + ActualPaddingRight + ActualBorderLeftWidth + ActualBorderRightWidth);
            widthFromInsets = true;
        }

        // CSS2.1 §10.4: max-width and min-width hold the tentative width, also where Width is auto. A replaced box
        // has already had both bounds applied to both axes together above, and re-clamping here would use a
        // different percentage basis. A limit that goes by the content holds the box further down, once it has a
        // width that its content can be measured in.
        bool replacedSizeSettled = TryGetNaturalReplacedSize(out _);

        if (!replacedSizeSettled && !HasLimitsByContent)
            width = HoldToWidthLimits(width, basisWidth);

        // CSS Sizing 4 §4: a box with a preferred aspect ratio and a definite block size takes
        // its auto inline size from the ratio instead of the containing block. The transfer
        // supersedes every auto-width rule below — the block-level stretch-fit, the §10.3.7
        // inset equation, and the float/abspos shrink-to-fit — because each of those answers
        // "how wide is a box with no width of its own?", and a ratio plus a definite height is
        // exactly such a width. Without it `height: 100px; aspect-ratio: 1/1` painted a
        // viewport-wide band where every engine paints a 100px square.
        bool inlineSizeFromAspectRatio = false;

        if (!replacedSizeSettled && TryResolveAspectRatioAutoInlineWidth(basisWidth, out double aspectRatioInlineWidth))
        {
            inlineSizeFromAspectRatio = true;
            width = aspectRatioInlineWidth;
        }

        Size = new SizeF((float)width, Size.Height);

        // CSS2.1 §10.3.3, §10.4: a block in normal flow has its side margins solved for its width,
        // unless it is just as wide as they leave it. That is done at the end: most kinds of width are
        // settled only below, in the space the specified margins leave.
        // A flex item is not in normal flow. Its margins stay as they are specified, and its
        // container gives its auto ones their share (CSS Flexbox §8.1). In a right-to-left container
        // a percentage margin-left was rewritten to the space left of the item, as a block's
        // is, and the container then placed the item with that for a margin. A table places its
        // captions itself, too.
        bool solvesSideMargins = Float == CssConstants.None
            && Position != CssConstants.Absolute && Position != CssConstants.Fixed
            && Display != CssConstants.TableCaption
            && !IsFlexItem();

        if (inlineSizeFromAspectRatio)
        {
            // The ratio already settled this box's inline size, and every branch of this chain
            // is an answer to the question it just answered — each would overwrite the derived
            // width with the containing block's or with the content's.
        }
        // CSS2.1 §10.3.7: Absolutely positioned non-replaced elements
        // with auto width use shrink-to-fit when at least one of
        // left/right is auto.  Shrink-to-fit =
        //   min(max(preferred_minimum, available), preferred)
        //
        // Non-replaced is the operative word, and it was not being honoured: a replaced box's auto
        // width is its natural width (§10.3.8), and shrink-to-fit measures *children*, of which an
        // <img> or <canvas> has none — so an `<img position:absolute; left:4em; top:4em>` came out
        // zero pixels wide and painted nothing at all. With `right` also set the branch was skipped
        // and the same image stretched across the inset box instead; both are now the natural size.
        else if (!replacedSizeSettled
            && (Width == CssConstants.Auto || string.IsNullOrEmpty(Width))
            && (Position == CssConstants.Absolute || Position == CssConstants.Fixed)
            && (Left == null || Left == CssConstants.Auto
             || Right == null || Right == CssConstants.Auto))
        {
            // Ensure descendant word sizes (and ActualWordSpacing) are
            // measured before computing intrinsic min/max widths.
            // Without this, word.FullWidth may be NaN because
            // ActualWordSpacing defaults to NaN until MeasureWordSpacing
            // runs, causing the entire shrink-to-fit result to be NaN.
            EnsureDescendantWordsMeasured(g);

            // The preferred width is the widest line of the content where nothing wraps.
            double preferred = ComputeShrinkToFitWidth();

            // §10.3.7's available width is what solving for `width` leaves with the auto inset at
            // 0: the containing block less the other inset, the margins, the border and the padding.
            // It was the containing block less the margins, so a positioned box of long text was as
            // wide as its containing block in content alone and overflowed it by its padding and
            // border. GetMinMaxWidth's minimum is a border-box width, preferred a content-box one.
            double ownPadBorder = ActualBorderLeftWidth + ActualBorderRightWidth
                                + ActualPaddingLeft + ActualPaddingRight;
            double available = Math.Max(0, contentSizedAvailable - ActualMarginLeft - ActualMarginRight - ownPadBorder);

            GetMinMaxWidth(out double prefMin, out _);

            // Guard against NaN from unmeasured descendants
            if (double.IsNaN(prefMin))
                prefMin = 0;

            if (double.IsNaN(preferred))
                preferred = 0;

            double stfWidth = Math.Min(Math.Max(Math.Max(0, prefMin - ownPadBorder), available), preferred);

            // CSS2.1 §10.3.7: Shrink-to-fit gives the content
            // width; add own borders and padding for the border-box
            // width that Size.Width represents.
            Size = new SizeF((float)HoldToWidthLimits(stfWidth + ownPadBorder, basisWidth), Size.Height);
        }
        else if (!replacedSizeSettled
            && (Width == CssConstants.Auto || string.IsNullOrEmpty(Width))
            && AlignsBetweenInlineInsets())
        {
            // CSS Box Alignment 3 §6.1: with both inline insets, a `justify-self` other than
            // `normal` or `stretch` sizes the box as fit-content in the space between them, and
            // PositionAbsoluteBox aligns it there. It was stretched across that space, and
            // PositionAbsoluteBox then shrank it to the right edge of its widest child, which says
            // nothing of the text in it: "x" with `left: 0; right: 0; justify-self: center` stayed
            // 500px wide at the left of a 500px containing block, where browsers make it 8px wide,
            // 246px in. Same framing as the legend branch below: ComputeShrinkToFitWidth is a
            // content-box width and GetMinMaxWidth a border-box one.
            EnsureDescendantWordsMeasured(g);

            double ownPadBorder = ActualBorderLeftWidth + ActualBorderRightWidth
                                + ActualPaddingLeft + ActualPaddingRight;
            double maxContent = ComputeShrinkToFitWidth();

            GetMinMaxWidth(out double minBorderBox, out _);

            if (double.IsNaN(minBorderBox))
                minBorderBox = 0;

            if (double.IsNaN(maxContent))
                maxContent = 0;

            double cbWidth = PositionedContainingBlockWidth();
            // AlignsBetweenInlineInsets has both insets set.
            double available = Math.Max(0, cbWidth - ParseUsedLength(Left!, cbWidth) - ParseUsedLength(Right!, cbWidth)
                - ActualMarginLeft - ActualMarginRight - ownPadBorder);
            double fitWidth = Math.Min(Math.Max(Math.Max(0, minBorderBox - ownPadBorder), available), maxContent);

            Size = new SizeF((float)HoldToWidthLimits(fitWidth + ownPadBorder, cbWidth), Size.Height);
        }
        else if (!replacedSizeSettled
            && (Width == CssConstants.Auto || string.IsNullOrEmpty(Width))
            && Float != CssConstants.None)
        {
            // CSS2.1 §10.3.5: Floating non-replaced elements with
            // 'width: auto' use shrink-to-fit width.
            //
            // Non-replaced is the operative word here as much as it is in the §10.3.7 branch above:
            // §10.3.6 gives a *floating replaced* box its natural width, and shrink-to-fit measures
            // children, of which an <img> or a <canvas> has none. Without the guard a
            // `float: left` image with no stated width settled at zero — its border box collapsed,
            // so it reserved no space for text to flow around and drew no border or background,
            // even though its word still carried the natural size. ResolveBlockUsedWidth had
            // already resolved the right answer a few lines up and this branch overwrote it.
            EnsureDescendantWordsMeasured(g);

            // §10.3.5 takes the same available width as §10.3.7: the containing block less the
            // float's margins, border and padding. See the positioned branch above.
            double ownPadBorder = ActualBorderLeftWidth + ActualBorderRightWidth
                                + ActualPaddingLeft + ActualPaddingRight;
            double preferred = ComputeShrinkToFitWidth();
            double available = Math.Max(0, (lineLengthInItsCell is null ? basisWidth : RoomForVerticalLines())
                - ActualMarginLeft - ActualMarginRight - ownPadBorder);

            GetMinMaxWidth(out double prefMin, out _);

            if (double.IsNaN(prefMin))
                prefMin = 0;

            if (double.IsNaN(preferred))
                preferred = 0;

            double stfWidth = Math.Min(Math.Max(Math.Max(0, prefMin - ownPadBorder), available), preferred);

            Size = new SizeF((float)HoldToWidthLimits(stfWidth + ownPadBorder, basisWidth), Size.Height);
        }
        else if (!replacedSizeSettled
            && (Width == CssConstants.Auto || string.IsNullOrEmpty(Width))
            && (IsRenderedLegend || IsFormControl))
        {
            // HTML §15.5.13: "If the computed value of 'inline-size' is 'auto', then the used
            // value is the fit-content inline size." A rendered legend is blockified, but unlike
            // an ordinary block child it does not stretch to the fieldset's content width — it
            // shrink-wraps, and the fieldset's block-start border is then painted around it.
            // Without this the legend filled the fieldset, so WPT's
            // `the-fieldset-and-legend-elements/legend-block-position-centering` drew a
            // fieldset-wide legend border where every engine draws a content-wide one.
            //
            // HTML's button layout says the same of a button, and the other form controls are
            // widgets with a size of their own: Chromium keeps a `display: block` button, input,
            // select or textarea at that size. reCAPTCHA's demo form draws a "Submit" button 57px
            // wide there, which stretched across the form here.
            EnsureDescendantWordsMeasured(g);

            double ownPadBorder = ActualBorderLeftWidth + ActualBorderRightWidth
                                + ActualPaddingLeft + ActualPaddingRight;

            // Same framing as the intrinsic-keyword branch below: ComputeShrinkToFitWidth is a
            // content-box width and GetMinMaxWidth a border-box one, so strip this box's own
            // padding and border off the min side before combining the two.
            double maxContent = ComputeShrinkToFitWidth();

            GetMinMaxWidth(out double legendMinBorderBox, out _);

            if (double.IsNaN(legendMinBorderBox))
                legendMinBorderBox = 0;

            if (double.IsNaN(maxContent))
                maxContent = 0;

            double legendMinContent = Math.Max(0, legendMinBorderBox - ownPadBorder);
            double legendAvailable = Math.Max(0, basisWidth - ActualMarginLeft - ActualMarginRight - ownPadBorder);

            double legendWidth = Math.Min(Math.Max(legendMinContent, legendAvailable), maxContent) + ownPadBorder;

            Size = new SizeF((float)HoldToWidthLimits(legendWidth, basisWidth), Size.Height);
        }
        else if ((Width == CssConstants.Auto || string.IsNullOrEmpty(Width))
            && Float == CssConstants.None
            && Position != CssConstants.Absolute && Position != CssConstants.Fixed
            && VerticalFlowPrototype.Enabled
            && IsVerticalWritingMode(WritingMode)
            && (ParentBox == null || !IsVerticalWritingMode(ParentBox.WritingMode))
            && principalLineLength is null
            && (lineLengthInItsCell is not null || ContainingBlock is { ParentBox: not null, HasAutoHeight: true }))
        {
            // CSS Writing Modes 4 §7.3 (auto-sizing in orthogonal flows):
            // a box establishing an orthogonal flow — here a vertical
            // writing-mode box inside a non-vertical containing block — with
            // an auto inline size is sized to fit-content, NOT stretched to
            // the containing block's (perpendicular) inline size. In the
            // vertical-flow prototype this box is laid out in a logical
            // horizontal frame where its logical width IS its inline size, so
            // compute that width as shrink-to-fit; the post-layout rotation
            // (ApplyVerticalWritingModeFlow) then maps it onto physical height.
            // Gated on an indefinite containing-block block size (an auto-height
            // in-flow ancestor) so a definite orthogonal size — a root box
            // filling the viewport, or an explicit-height container — keeps the
            // existing fill behaviour. Without this, an empty (or short)
            // vertical box fills the container width and rotates into a
            // viewport-tall strip instead of collapsing to its content
            // (WPT css-grid/grid-lanes row-subgrid-auto-fill-007).
            EnsureDescendantWordsMeasured(g);

            double preferred = ComputeShrinkToFitWidth();

            double edges = ActualBorderLeftWidth + ActualBorderRightWidth
                         + ActualPaddingLeft + ActualPaddingRight;

            // Indefinite orthogonal available inline size falls back to the
            // initial containing block (viewport) block size — here the
            // viewport height, the vertical inline axis's extent. A cell leaves
            // the lines its height, less the margins above and below.
            double available = lineLengthInItsCell is not null
                ? RoomForVerticalLines() - ActualMarginTop - ActualMarginBottom - edges
                : LayoutEnvironment?.ViewportSize.Height ?? width;

            GetMinMaxWidth(out double prefMin, out _);

            if (double.IsNaN(prefMin))
                prefMin = 0;

            if (double.IsNaN(preferred))
                preferred = 0;

            double stfWidth = Math.Min(Math.Max(prefMin - edges, available), preferred);

            // Border/padding added for the border-box width Size.Width holds
            // (shrink-to-fit yields a content width).
            stfWidth += edges;

            // This is its height on the page, which min-height and max-height hold. Its width there comes of its
            // lines, and its side margins are solved again for that once it is turned (see
            // SolveSideMarginsOnceTurned).
            Size = new SizeF((float)HoldToWidthLimits(stfWidth, basisWidth), Size.Height);
        }
        else if (IsIntrinsicSizingWidthKeyword(Width))
        {
            // CSS Sizing 3 §5.1: an intrinsic-sizing keyword width resolves
            // to the box's content-based size, not the containing block.
            //   min-content → the min-content (preferred-minimum) width,
            //   max-content → the max-content (preferred) width,
            //   fit-content → min(max(min-content, available), max-content).
            // Without this these keywords fell through to the stretched
            // container width (e.g. a shrink-to-fit grid stayed 1024 instead
            // of its min-width — WPT css-grid grid-auto-repeat-min-size-001).
            // Mirrors the float shrink-to-fit path (content widths + own
            // border/padding for the border-box Size.Width, then min/max-width).
            EnsureDescendantWordsMeasured(g);

            double ownPadBorder = ActualBorderLeftWidth + ActualBorderRightWidth
                                + ActualPaddingLeft + ActualPaddingRight;

            // Both contributions must be in the same frame: ComputeShrinkToFitWidth
            // returns a content-box width, but GetMinMaxWidth returns a border-box
            // one, so strip this box's own padding/border off the min side before
            // combining — otherwise fit-content double-counts it.

            double maxContent = ComputeShrinkToFitWidth();

            GetMinMaxWidth(out double minContentBorderBox, out _);

            if (double.IsNaN(minContentBorderBox))
                minContentBorderBox = 0;

            if (double.IsNaN(maxContent))
                maxContent = 0;

            double minContent = HasNaturalWidth ? maxContent : Math.Max(0, minContentBorderBox - ownPadBorder);

            // Not `width`, which still has a positioned box's insets in it, and which max-width and
            // min-width have been applied to: a popover of long text wraps at the viewport's edges,
            // with its padding and border inside them.
            double available = Math.Max(0, contentSizedAvailable - ActualMarginLeft - ActualMarginRight - ownPadBorder);

            double resolved = Width.StartsWith("min-content", StringComparison.OrdinalIgnoreCase)
                ? minContent
                : Width.StartsWith("max-content", StringComparison.OrdinalIgnoreCase)
                    ? maxContent
                    : Math.Min(Math.Max(minContent, available), maxContent); // fit-content

            Size = new SizeF((float)HoldToWidthLimits(resolved + ownPadBorder, basisWidth), Size.Height);
        }
        else if ((Width == CssConstants.Auto || string.IsNullOrEmpty(Width)) && !widthFromInsets && !replacedSizeSettled)
        {
            // Margins reduce the box width only for auto-width elements.
            // For explicit widths, margins affect position only (CSS1 box model), and so they do for a
            // replaced box, whose auto width is its natural one. On a vertical page, they are the ones at
            // the ends of its lines, at the top and the bottom.
            //
            // They come off the containing block's width before max-width and min-width hold the box
            // to theirs (CSS2.1 §10.3.3, §10.4). They came off the limit: in 400px, a box with
            // `max-width: 300px` and `margin: 0 20px` was 260px wide, where browsers make it 300px
            // wide, and with `max-width: stretch` 320px, where they make it 360px wide.
            double margins = principalLineLength is null ? ActualMarginLeft + ActualMarginRight : ActualMarginTop + ActualMarginBottom;
            double filled = basisWidth - margins;
            double held = HoldToWidthLimits(filled, basisWidth);

            Size = new SizeF((float)held, Size.Height);

            // On a vertical page this is the height, as where a vertical box is in a horizontal one.
            solvesSideMargins &= held != filled && principalLineLength is null;
        }
        else if (!replacedSizeSettled && HasLimitsByContent)
        {
            // A width of its own, or the one its insets leave.
            Size = new SizeF((float)HoldToWidthLimits(width, basisWidth), Size.Height);
        }

        Size = new SizeF((float)WidenToColumns(g, Size.Width), Size.Height);

        if (solvesSideMargins)
            SolveSideMargins(containingContentWidth, Size.Width);
    }

    /// <summary>
    /// <paramref name="borderBoxWidth"/> held to this box's <c>max-width</c> and <c>min-width</c>,
    /// percentages of <paramref name="containingWidth"/> (CSS2.1 §10.4); <c>min-width</c> wins where they
    /// conflict. Its initial 0 holds the content box to nothing at least, and so the box to its padding and
    /// border. Where its <c>width</c> is no length, its <c>max-height</c> and <c>min-height</c> hold it as well, through its
    /// <c>aspect-ratio</c> (<see cref="TransferredWidthBounds"/>).
    /// </summary>
    /// <remarks>
    /// They are limits of the box that <c>box-sizing</c> names. A box as wide as its content had its content
    /// box held to them, whichever it was: under <c>border-box</c>, a float with <c>min-width: 200px</c> and
    /// 10px of padding at its sides was 220px wide, where browsers make it 200px wide.
    /// </remarks>
    /// <param name="isOnALine">Whether the box is on a line, where its lengths are those of <see cref="CssBoxProperties.ParseUsedWidth"/>.</param>
    /// <param name="throughItsRatio">Whether the limits of its height hold it as well.</param>
    internal double HoldToWidthLimits(
        double borderBoxWidth, double containingWidth, bool isOnALine = false, bool throughItsRatio = true)
    {
        var (least, most) = BorderBoxWidthLimits(containingWidth, isOnALine);

        if (throughItsRatio && (IsAutoSize(Width) || IsIntrinsicSizingWidthKeyword(Width)))
        {
            var transferred = TransferredWidthBounds();
            least = Math.Max(least, Math.Min(transferred.Min, most));
            most = Math.Min(most, Math.Max(transferred.Min, transferred.Max));
        }

        return Math.Max(Math.Max(Math.Min(borderBoxWidth, most), least),
            ActualPaddingLeft + ActualPaddingRight + ActualBorderLeftWidth + ActualBorderRightWidth);
    }

    /// <summary>
    /// The least and the greatest width that this box's <c>min-width</c> and <c>max-width</c> let its border box be laid
    /// out with, percentages of <paramref name="containingWidth"/>.
    /// </summary>
    /// <remarks>
    /// Those of vertical text are its <c>min-height</c> and <c>max-height</c>: its lines are laid out across, and go down
    /// the page once they are turned (<see cref="CssBoxProperties.FrameMinWidth"/>). A percentage is one of the height of
    /// the containing block then, or of the view where that is <c>auto</c> (<see cref="TryGetWidthLimitBasis"/>), and
    /// <c>fit-content</c> has the room that there is for the lines (<see cref="RoomForVerticalLines"/>).
    /// </remarks>
    /// <param name="isOnALine">See <see cref="HoldToWidthLimits"/>.</param>
    private (double Least, double Most) BorderBoxWidthLimits(double containingWidth, bool isOnALine)
    {
        // A grid and a flex row have held a table to them where they state its width, a grid by its area.
        if (IsHorizontalTable && StatedSizes.Width is not (null or CssConstants.Auto)
            && ParentBox is { } container && (container.Display is "grid" or "inline-grid" || container.IsRowFlexContainer()))
        {
            return (0, double.PositiveInfinity);
        }

        string min = FrameMinWidth, max = FrameMaxWidth;

        if ((IsTurnedInItsContainingBlock() || IsGridItemWithVerticalText()) && !TryGetWidthLimitBasis(out containingWidth))
        {
            min = min.Contains('%') ? "0" : min;
            max = max.Contains('%') ? "none" : max;
            containingWidth = RoomForVerticalLines();
        }

        double least = 0, most = double.PositiveInfinity;

        if (min != "0" && !string.IsNullOrEmpty(min) && !TryGetWidthLimitByContent(min, containingWidth, isMinimum: true, out least))
        {
            least = ResolveSpecifiedWidthToBorderBox(
                isOnALine ? ParseUsedWidth(min, containingWidth) : ResolveMinWidthLength(containingWidth));
        }

        if (max != "none" && !string.IsNullOrEmpty(max) && !TryGetWidthLimitByContent(max, containingWidth, isMinimum: false, out most))
        {
            double length = isOnALine ? ParseUsedWidth(max, containingWidth) : ResolveMaxWidthLength(containingWidth);

            // Any other keyword is no maximum, as `auto`, which pages give all the same.
            most = !IsSizeConstraintLength(max) || IsNoLimitOfATable(max, length)
                ? double.PositiveInfinity : ResolveSpecifiedWidthToBorderBox(length);
        }

        // Broiler.HTML's default style gives an <input>, a <select> and a <textarea> a minimum that browsers do not have,
        // and on a line, a maximum still wins over that one. Otherwise, a text field with `max-width: 100px` would be 173px
        // wide. One by the content does not: what is in a field does not say how wide that is.
        if (isOnALine && CssBoxHelper.IsFormControlWithDefaultMinWidth(this) && !IsSizeByContent(max))
            least = Math.Min(least, most);

        return (least, most);
    }

    /// <summary>Whether one of those limits goes by the content, as <c>max-content</c> does.</summary>
    private bool HasLimitsByContent => IsSizeByContent(FrameMinWidth) || IsSizeByContent(FrameMaxWidth);

    /// <summary>
    /// Keeps a right float's <em>right</em> edge where placement put it when laying out its
    /// contents changed its width (CSS2.1 §9.5.1 rule 3: the right outer edge is what a right
    /// float aligns).
    /// </summary>
    /// <remarks>
    /// A right float is positioned as <c>container right − width</c>, so its left edge is derived
    /// and its width has to be known first. For a table that width is only provisional at
    /// placement time: the shrink-to-fit measurement estimates it from the box's content, and the
    /// table algorithm then sizes the columns and settles on the real one. The difference is pure
    /// displacement — the MediaWiki thumbnail measured 502px wide, was placed at
    /// <c>1001 − 502</c>, and then became the 328px it really is, leaving it 174px to the left of
    /// the margin it was supposed to sit against.
    /// <para>
    /// Shifting is the whole correction: the contents were laid out relative to this box, so
    /// moving box and subtree together by the same delta leaves them consistent, and nothing that
    /// has already consulted this float can be disturbed by it — a float's own placement only ever
    /// reads floats <em>earlier</em> in the formatting context.
    /// </para>
    /// </remarks>
    /// <summary>
    /// CSS 2.1 §10.3.3 for a block-level table in flow: its auto inline margins take the space its
    /// containing block has left, so the table moves once the table algorithm has sized it.
    /// </summary>
    /// <remarks>
    /// Block layout resolves auto margins in <see cref="ResolveBlockUsedWidth"/>, which such a table
    /// skips because its width comes from the table algorithm, and it was placed before it had one.
    /// So <c>margin: 0 auto</c>, the way a page centres a table, left it at the left edge, and so did
    /// HTML's <c>&lt;table align=center&gt;</c>, which is those margins. Both margins auto split the
    /// space; only the left one auto puts the table against the right edge less its right margin.
    /// </remarks>
    private void ResolveTableAutoMargins()
    {
        if (Display != CssConstants.Table
            || Float != CssConstants.None
            || Position == CssConstants.Absolute || Position == CssConstants.Fixed
            || ContainingBlock is not { } containing
            || !IsSpecifiedMarginLeftAuto)
            return;

        double contentLeft = containing.Location.X + containing.ActualBorderLeftWidth + containing.ActualPaddingLeft;
        double contentWidth = containing.Size.Width
            - containing.ActualBorderLeftWidth - containing.ActualBorderRightWidth
            - containing.ActualPaddingLeft - containing.ActualPaddingRight;
        double marginRight = ActualMarginRight;

        // Beside floats, the margins take what the floats leave of that space, whose edges
        // PlaceBesideFloats found with the margins that are not auto already inside them.
        if (LeftBesideFloats is double spaceLeft && WidthBesideFloats is double spaceWidth)
        {
            contentLeft = spaceLeft;
            contentWidth = spaceWidth;
            marginRight = 0;
        }

        double free = contentWidth - Size.Width;
        if (free <= 0)
            return;

        double marginLeft = IsSpecifiedMarginRightAuto ? free / 2 : Math.Max(0, free - marginRight);
        double shift = contentLeft + marginLeft - Location.X;
        if (Math.Abs(shift) > 0.01)
            OffsetLeft(shift);
    }

    /// <summary>
    /// CSS2.1 §10.3.3: solves the side margins of this block, whose border box is
    /// <paramref name="boxWidth"/> wide, for its containing block's content width,
    /// <paramref name="containingWidth"/>.
    /// </summary>
    /// <remarks>
    /// <c>auto</c> margins share the space the box leaves. Where it leaves none they are zero, and,
    /// as where neither is <c>auto</c>, the box is over-constrained: one margin gives way, the right
    /// one in left-to-right text, where that moves nothing, and the left one in right-to-left text,
    /// which puts the box against the right edge, and out past the left one if it is too wide.
    /// </remarks>
    private void SolveSideMargins(double containingWidth, double boxWidth)
    {
        double marginLeft = ActualMarginLeft;
        double free = containingWidth - boxWidth - marginLeft - ActualMarginRight;
        double shift = ShiftOfSideMargins(free, containingWidth, out bool sharesFree);

        if (sharesFree)
        {
            var (autoLeft, autoRight) = AutoSideMargins();
            SetSolvedSideMargins(autoLeft ? shift : null, autoRight ? free - shift : null);
        }
        else if (shift != 0)
        {
            SetSolvedSideMargins(marginLeft + shift, null);
        }
    }

    /// <summary>
    /// How far its side margins put this block from the left of a space that is <paramref name="free"/>
    /// wider than the block, inside the margins it is specified with: see <see cref="SolveSideMargins"/>.
    /// <paramref name="sharesFree"/> is whether <c>auto</c> margins take that space.
    /// </summary>
    private double ShiftOfSideMargins(double free, double containingWidth, out bool sharesFree)
    {
        sharesFree = false;

        // A page of no given width is laid out in unbounded space first, to find the width of its
        // content, and auto margins are no part of that.
        if (containingWidth > 90999)
            return 0;

        var (autoLeft, autoRight) = AutoSideMargins();
        sharesFree = (autoLeft || autoRight) && free > 0;

        if (sharesFree)
            return !autoLeft ? 0 : autoRight ? free / 2 : free;

        return LeftMarginGivesWay() ? free : 0;
    }

    /// <summary>
    /// Whether this block's margins along the lines are <c>auto</c>. Vertical text is laid out on its
    /// side, and they are its top and bottom ones: the left and right ones lie across its lines, where
    /// <c>auto</c> is zero.
    /// </summary>
    private (bool Left, bool Right) AutoSideMargins() =>
        VerticalFlowPrototype.Enabled && IsVerticalWritingMode(ContainingBlock.WritingMode)
            ? (IsSpecifiedMarginTopAuto, IsSpecifiedMarginBottomAuto)
            : (IsSpecifiedMarginLeftAuto, IsSpecifiedMarginRightAuto);

    /// <summary>
    /// Whether it is this block's left margin that gives way where the box is over-constrained, as it
    /// is in right-to-left text (CSS2.1 §10.3.3; WPT css-anchor-position/anchor-position-borders-002),
    /// and not the right one.
    /// </summary>
    /// <remarks>
    /// A concrete <c>justify-self</c> aligns the box after this, from its specified margins (see
    /// <see cref="ApplyBlockJustifySelf"/>).
    /// </remarks>
    private bool LeftMarginGivesWay() =>
        (IsBlock || Display == CssConstants.ListItem)
        && ContainingBlock.Direction == CssConstants.Rtl
        && !HasConcreteJustifySelf();

    private void RealignRightFloatAfterContentSizing(double widthAtPlacement)
    {
        if (Float != CssConstants.Right || ContainingBlock == null)
            return;

        double delta = widthAtPlacement - Size.Width;

        if (Math.Abs(delta) <= 0.1)
            return;

        // Only reclaim space the box gave back. A box that grew past its placement would have to
        // re-run collision resolution against the floats beside it, which is placement's job and
        // not a shift's.
        if (delta < 0)
            return;

        OffsetLeft(delta);
    }

    /// <summary>
    /// CSS2.1 §9.5.1 rules 3/5: when a float will not fit beside the floats already placed,
    /// it moves down until it does. Returns the border-box top it must move to, or
    /// <paramref name="top"/> when nothing overlaps it.
    /// </summary>
    /// <remarks>
    /// The rules are stated on <em>outer</em> (margin) edges, so the move is computed there and
    /// converted back: the moved float's outer top lands on the first outer bottom among the
    /// overlapping floats, which puts its border-box top a further <c>margin-top</c> down. Comparing
    /// border-box edges instead swallowed the moved float's own top margin — Acid1's second row
    /// of floats (<c>#baz</c>, the <c>blockquote</c> and the <c>h1</c>, each with
    /// <c>margin-top: 1em</c>) all sat 10px too high.
    /// </remarks>
    private double MoveBelowOverlappingFloats(IReadOnlyList<CssBox> precedingFloats, double top, double floatHeight)
    {
        double nextOuterBottom = double.MaxValue;

        foreach (var floatBox in precedingFloats)
        {
            if (MeetsFloat(floatBox, top, floatHeight))
                nextOuterBottom = Math.Min(nextOuterBottom, floatBox.OuterBottom);
        }

        // No overlap: report the unchanged border-box top so the caller's `<= top` guard
        // terminates the collision loop.
        return nextOuterBottom == double.MaxValue ? top : nextOuterBottom + ActualMarginTop;
    }

    /// <summary>
    /// Whether this float, its border box at <paramref name="top"/>, is beside
    /// <paramref name="floatBox"/>: whether their margin boxes share a height, and this one does not
    /// only touch the bottom of the other (<see cref="LineFloatBands.LeastOverlap"/>). One that
    /// negative margins leave no height is still beside the floats at its top, and one they leave no
    /// width takes no room from the floats after it.
    /// </summary>
    private bool MeetsFloat(CssBox floatBox, double top, double floatHeight)
    {
        double outerTop = top - ActualMarginTop;
        double otherTop = floatBox.OuterTop;

        return outerTop < floatBox.OuterBottom - LineFloatBands.LeastOverlap
            && (outerTop >= otherTop || top + floatHeight + ActualMarginBottom > otherTop)
            && floatBox.ActualMarginLeft + floatBox.Size.Width + floatBox.ActualMarginRight > 0;
    }

    /// <summary>
    /// Compute this box's in-flow static position, then apply float placement
    /// (CSS2.1§9.5 collision resolution), clearance, BFC float avoidance, and
    /// theabsolute/fixed offset overrides. Sets Location / ActualBottom.
    /// </summary>
    private void ComputeStaticAndFloatPosition()
    {
        // The document in a frame begins where the frame's content box does. It has no place in the
        // page's flow to work out: a float of the page that reaches into the frame does not move it,
        // nor does what the frame holds before it, as an <object> does its fallback content.
        if (IsNestedBrowsingContextRoot && ParentBox is { } frame)
        {
            Location = new PointF((float)frame.ClientLeft, (float)frame.ClientTop);
            ActualBottom = frame.ClientTop;
            return;
        }

        var prevSibling = LayoutBoxUtils.GetPreviousSibling(this);

        // Compute the static position for all elements (including
        // position:fixed).  Fixed elements need the static position
        // as fallback when offset properties are auto (CSS2.1 §10.6.4).
        {
            double left = ContainingBlock.Location.X + ContainingBlock.ActualPaddingLeft + ActualMarginLeft + ContainingBlock.ActualBorderLeftWidth;

            // CSS2.1 §9.5: floats are out of normal flow. Non-floated
            // blocks must be positioned as if preceding floats do not
            // exist.  For cleared elements this also prevents margin
            // collapsing with the float (CSS2.1 §8.3.1).

            var flowPrev = prevSibling;

            if (Float == CssConstants.None && flowPrev != null && flowPrev.Float != CssConstants.None)
            {
                flowPrev = LayoutBoxUtils.GetPreviousInFlowSibling(flowPrev);
            }

            // CSS2.1 §8.3.1: MarginTopCollapse may propagate margins
            // and update the parent's Location, so compute it before
            // reading ParentBox.ClientTop — or the preceding sibling's
            // bottom, which moves with the parent when this box's margin
            // collapses through an empty sibling into the parent's top.
            // Read before, a parent moved up left this box as far below
            // its content top as the parent had moved.
            double marginCollapse = MarginTopCollapse(flowPrev);

            // CSS2.1 §9.4.3: Relative positioning is visual-only.
            // Use the flow-position bottom (before relative offset)
            // when computing the next sibling's position.
            double flowPrevBottom = flowPrev?.PlacedBottom ?? 0;

            // The static top is the parent's content top plus the in-flow advance
            // past any preceding sibling. A block preceding sibling records an
            // absolute ActualBottom, so its advance is (flowPrevBottom - baseTop);
            // an inline/text preceding sibling records no block bottom
            // (flowPrevBottom == 0), which must NOT drag the box above the parent's
            // content top — so its advance is clamped to ≥ 0. That fixed an abspos box
            // that follows inline content in a nested block (e.g. `<div>text<div
            // style="position:absolute"></div></div>`), which previously resolved to
            // the containing block's top (y = 0) instead of its parent's content top.
            // A block's advance is not clamped: a negative margin can pull a block
            // above the content top, and the box after it goes right below it. The
            // clamp put the block after a 5px block with margin-top: -20px at the
            // content top, where browsers put it right below that block, 15px higher.
            double baseTop = ParentBox == null ? Location.Y : ParentBox.ClientTop;
            double advance = flowPrev != null ? flowPrevBottom - baseTop : 0;

            // The parent has its relative offset by now if this box has waited for that (LayOutAfterItsInline), and the
            // sibling is where it was without it.
            if (flowPrev != null && ParentBox != null)
                advance += ParentBox.RelativeShiftDown;

            if (flowPrev is { IsInline: true })
                advance = Math.Max(0, advance);

            double top = baseTop + marginCollapse + advance;

            // CSS2.1 §10.3.7 / §10.6.4: an out-of-flow box that was flowed
            // through an inline formatting context takes its *static* position
            // from its place on its line, not from the block stacking computed
            // above (which does not model inline placement).
            // An axis with auto insets keeps this static position; an explicit
            // inset overrides it below. Without this an abspos with auto insets
            // inside inline content would re-flow its own content from the top
            // of its containing block instead of its in-flow line position.
            if (Position is CssConstants.Absolute or CssConstants.Fixed)
            {
                left = StaticPositionLeft();
                _staticTopInBlock = top - ActualMarginTop - ContainingBlock.Location.Y;

                // Until its text is turned again.
                if (InVerticalFrameLayout)
                    _turnedStaticPosition = null;

                if (InlineStaticPosition is { } inlineStatic)
                    top = inlineStatic.Y + ActualMarginTop;
            }

            // CSS Flexbox §4.1: a flex container gives an out-of-flow child its static position.
            // Asked here, every layout of the child finds it there, and not only the container's own
            // (LayoutOutOfFlowFlexChildren): the line an inline-flex container is on lays the
            // container's out-of-flow children out again (LayoutOutOfFlowInlineDescendants), and put
            // them after the items before them, as it would in a block.
            if (Position is CssConstants.Absolute or CssConstants.Fixed
                && ParentBox is { } flexContainer && flexContainer.IsFlexContainer())
            {
                left = flexContainer.OutOfFlowFlexChildLeft(this);

                if (flexContainer.IsRowFlexContainer())
                    top = flexContainer.ClientTop + ActualMarginTop;
            }
            else if (Position is CssConstants.Absolute or CssConstants.Fixed
                && ParentBox is { Display: "grid" or "inline-grid" } grid)
            {
                // Its alignment moves it from there, once it is as tall as what it holds makes it. In a grid
                // with vertical text it stays, and it does not go after the items there, either.
                top = grid.AreaOfOnlyItem(this).Top + ActualMarginTop;
            }

            // --- Float positioning ---
            if (Float != CssConstants.None)
            {
                // Align Y with previous float sibling if consecutive
                if (prevSibling != null && prevSibling.Float != CssConstants.None)
                    top = prevSibling.OuterTop + ActualMarginTop;

                double containerLeft = ContainingBlock.Location.X + ContainingBlock.ActualPaddingLeft + ContainingBlock.ActualBorderLeftWidth;
                double containerRight = ContainingBlock.ClientLeft + ContainingBlock.AvailableWidth;

                double floatHeight = Math.Max(ActualHeight + ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth, 1);

                // Collect all preceding floats in the BFC, including
                // those nested inside non-BFC siblings (CSS2.1 §9.5.1).
                var precedingFloats = CssBoxHelper.CollectFloatsToPlaceBeside(this, out double lowestFloatTop);

                // CSS2.1 §9.5.2: a float with clear goes below the floats it clears, by outer
                // edges, and finds its place beside the others from there.
                double clearedBottom = Clear != CssConstants.None ? CssBoxHelper.GetMaxFloatBottom(this) : double.NegativeInfinity;

                // CSS2.1 §9.5.1 rule 7: among inline content, the float goes no higher than the
                // line the content before it reached, at that line's top when it fits beside what
                // is on the line and below the line when it does not (see InlineFloats). It went to
                // the top of its block, beside lines its content had not reached. The line is inside
                // the containing block, which keeps rule 4; and the float's parent, which may be an
                // inline box with no place of its own, is not asked.
                InlineFloatFloor = InlineFloats.FloorOf(this, precedingFloats, Math.Max(lowestFloatTop, clearedBottom));

                if (InlineFloatFloor is { } lineFloor)
                {
                    top = lineFloor.Top + ActualMarginTop;
                }

                // CSS2.1 §9.5.1 rule 4: A floating box's outer top
                // (margin edge) may not be higher than the top of its
                // containing block.  `top` already includes the margin
                // contribution (from MarginTopCollapse), so the outer
                // (margin-edge) top = top - ActualMarginTop.  The
                // constraint outer_top >= ClientTop translates to:
                //   top >= ClientTop + ActualMarginTop
                // This allows negative margins to pull the float above
                // the content-area edge while still honoring the rule.
                else if (ParentBox != null)
                {
                    top = Math.Max(top, ParentBox.ClientTop + ActualMarginTop);
                }

                // CSS2.1 §9.5.1 rule 6: The outer top of a floating
                // box may not be higher than the outer top of any
                // block or floated box generated by an element earlier
                // in the source document.
                top = Math.Max(top, lowestFloatTop + ActualMarginTop);

                top = Math.Max(top, clearedBottom + ActualMarginTop);

                if (Float == CssConstants.Left)
                {
                    // Iteratively resolve collisions with all prior floats (CSS1 §5.5.25)
                    for (int iter = 0; iter <= precedingFloats.Count; iter++)
                    {
                        left = containerLeft + ActualMarginLeft;

                        foreach (var floatBox in precedingFloats)
                        {
                            if (floatBox.Float == CssConstants.Left)
                            {
                                if (MeetsFloat(floatBox, top, floatHeight))
                                    left = Math.Max(left, floatBox.OuterRight + ActualMarginLeft);
                            }
                        }

                        // Also ensure left float doesn't overlap with right floats
                        double effectiveRight = containerRight;

                        foreach (var floatBox in precedingFloats)
                        {
                            if (floatBox.Float == CssConstants.Right)
                            {
                                if (MeetsFloat(floatBox, top, floatHeight))
                                    effectiveRight = Math.Min(effectiveRight, floatBox.OuterLeft);
                            }
                        }

                        if (left + Size.Width + ActualMarginRight <= effectiveRight)
                            break;

                        // Move below the overlapping float that ends first
                        double nextTop = MoveBelowOverlappingFloats(precedingFloats, top, floatHeight);

                        if (nextTop <= top)
                            break;

                        top = nextTop;
                    }
                }
                else if (Float == CssConstants.Right)
                {
                    // Iteratively resolve collisions with all prior floats (CSS1 §5.5.26)
                    for (int iter = 0; iter <= precedingFloats.Count; iter++)
                    {
                        left = containerRight - Size.Width - ActualMarginRight;

                        // Avoid overlapping with preceding right floats
                        foreach (var floatBox in precedingFloats)
                        {
                            if (floatBox.Float == CssConstants.Right)
                            {
                                if (MeetsFloat(floatBox, top, floatHeight))
                                    left = Math.Min(left, floatBox.OuterLeft - Size.Width - ActualMarginRight);
                            }
                        }

                        // Ensure right float doesn't overlap with left floats
                        double leftFloatEdge = containerLeft;

                        foreach (var floatBox in precedingFloats)
                        {
                            if (floatBox.Float == CssConstants.Left)
                            {
                                if (MeetsFloat(floatBox, top, floatHeight))
                                    leftFloatEdge = Math.Max(leftFloatEdge, floatBox.OuterRight);
                            }
                        }

                        if (left - ActualMarginLeft >= leftFloatEdge)
                            break;

                        // Move below the overlapping float that ends first
                        double nextTop = MoveBelowOverlappingFloats(precedingFloats, top, floatHeight);

                        if (nextTop <= top)
                            break;

                        top = nextTop;
                    }
                }
            }


            // CSS2.1 §8.3.1/§9.5.2: Handle clear property.  Clearance
            // inhibits margin collapsing and pushes the border edge of the
            // cleared element below the bottom outer edge of the relevant
            // floats.  Clearance can be negative when the uncollapsed
            // position is already past the float.
            if (Clear != CssConstants.None && Float == CssConstants.None)
            {
                double maxFloatBottom = CssBoxHelper.GetMaxFloatBottom(this);

                if (maxFloatBottom > double.NegativeInfinity)
                {
                    ClearsFloats = ParentBox == null || maxFloatBottom > ParentBox.ClientTop;
                    double hypotheticalTop = top;

                    // Compute uncollapsed position: margins are NOT
                    // collapsed when clearance is present (§8.3.1).
                    // Use the effective margin for empty collapsible
                    // boxes (§8.3.1 margin-through-collapse).
                    double uncollapsedTop;

                    if (flowPrev != null)
                    {
                        double prevMarginBottom = (flowPrev is CssBox fpb)
                            ? CssBoxHelper.GetEffectiveMarginBottom(fpb)
                            : flowPrev.ActualMarginBottom;

                        uncollapsedTop = flowPrevBottom
                            + prevMarginBottom
                            + ActualMarginTop;
                    }
                    else if (ParentBox != null)
                    {
                        uncollapsedTop = ParentBox.ClientTop + ActualMarginTop;
                    }
                    else
                    {
                        uncollapsedTop = hypotheticalTop;
                    }

                    // CSS2.2 §9.5.2: Only introduce clearance when the
                    // hypothetical position (where the top border edge
                    // would be if 'clear' were 'none') is NOT past the
                    // relevant floats.  When the margin alone already
                    // places the element past the float, no clearance is
                    // needed and margin collapsing is preserved.
                    if (hypotheticalTop < maxFloatBottom)
                    {
                        // clearance = max(amount to clear float, amount to
                        // reach hypothetical position).  This can be negative.
                        double clearance = Math.Max(
                            maxFloatBottom - uncollapsedTop,
                            hypotheticalTop - uncollapsedTop);

                        top = uncollapsedTop + clearance;
                    }
                }
            }

            // CSS2.1 §9.5: The border box of an element in normal
            // flow that establishes a new BFC must not overlap the
            // margin box of any floats in the same BFC.  Shift the
            // block right past left floats and narrow it to avoid
            // right floats.  If it cannot fit beside the floats,
            // clear below them.  Nor must that of a replaced element,
            // or a form control, which browsers lay out like one.
            WidthBesideFloats = null;
            LeftBesideFloats = null;

            if (Float == CssConstants.None && Position != CssConstants.Absolute && Position != CssConstants.Fixed)
            {
                bool isReplaced = TryGetNaturalReplacedSize(out _);

                if (isReplaced || IsFormControl || CssBoxHelper.EstablishesBfc(this))
                {
                    // An in-flow table is sized by the table algorithm only after it is placed, so it
                    // has no width here yet. It goes where the floats leave any room, and
                    // LayoutBlockChildren moves it on down if the algorithm makes it wider than that.
                    double boxWidth = Display == CssConstants.Table ? 0 : Size.Width;

                    // The height it is given, or a line's where its content will give it one. That it had in
                    // the last layout, at another width, put it elsewhere than a first layout at this one.
                    if (!TryGetDefiniteSpecifiedBorderBoxHeight(out double boxHeight))
                        boxHeight = GetEmHeight();

                    bool narrows = !isReplaced && (Width == CssConstants.Auto || string.IsNullOrEmpty(Width)) || StretchesAcross;

                    PlaceBesideFloats(boxWidth, boxHeight, narrows, ref left, ref top);
                }
            }

            // A grid lays an item out where it places it, and not after the item before it.
            if (_gridItemLayout is { IsInProgress: true, Place: var place })
                (left, top) = (place.X, place.Y);

            Location = new PointF((float)left, (float)top);
            ActualBottom = top;
            AbsposLocationFinalized = false;

            // CSS2.1 §10.3.7 / §10.6.4: For absolutely positioned
            // elements with explicit 'top'/'left', override the static
            // position with the CSS-specified offset from the containing
            // block's padding edge.
            if (Position == CssConstants.Absolute)
            {
                var cb = FindPositionedContainingBlock();

                GetAbsoluteContainingBlockPaddingBox(cb, out double cbPadLeft, out double cbPadTop, out double cbPadWidth, out double cbPadHeight);
                AbsposContainingBlockHeight = cb.IsOnItsSideForNow ? cbPadWidth : cbPadHeight;
                PlacedBetweenGridLines = GridLinesOnThePage;

                ResolveOverconstrainedAutoMargins(cbPadWidth, cbPadHeight);

                float newX = Location.X, newY = Location.Y;

                if (Left is not (null or CssConstants.Auto) || Right is not (null or CssConstants.Auto))
                    newX = (float)LeftByInsets(cbPadLeft, cbPadWidth, Size.Width);

                if (Top != null && Top != CssConstants.Auto)
                {
                    double cssTop = ParseUsedLength(Top, cbPadHeight);
                    newY = (float)(cbPadTop + cssTop + ActualMarginTop);
                }
                else if (Bottom != null && Bottom != CssConstants.Auto)
                {
                    // CSS2.1 §10.6.4: When top is auto and bottom is
                    // specified, position from the bottom padding edge.
                    double cssBottom = ParseUsedLength(Bottom, cbPadHeight);
                    double boxHeight = ActualBottom - Location.Y;

                    // boxHeight may be zero when the box position was
                    // just initialised and children have not yet been
                    // laid out.  Fall back to Size.Height which reflects
                    // any explicit CSS height already applied.
                    if (boxHeight <= 0)
                        boxHeight = Size.Height;

                    // Still nothing: the box is sized by content that has not been laid out yet, so
                    // any placement made now is wrong by the height it is about to get.
                    // `PositionAbsoluteBox` re-places it once that height is known, and until then
                    // the static position is the better guess — placing it at the containing
                    // block's bottom edge instead puts the whole subtree *below* that edge while
                    // the children lay out, and `LayoutEnvironment.ActualSize` is a running maximum
                    // that keeps the overshoot after the box is corrected. In a paged render that
                    // is a whole extra blank page: `fixedpos-009-print`'s reference is two pages of
                    // `height: 100vh` and came out three, its content ending 36px — one masked
                    // pencil — past the end.
                    if (boxHeight > 0)
                        newY = (float)(cbPadTop + cbPadHeight - cssBottom - ActualMarginBottom - boxHeight);
                }

                Location = new PointF(newX, newY);
                ActualBottom = newY;

                // Location now holds the final left/top offset; the content
                // flow below starts here, so AdjustAbsolutePosition must not
                // add the offset again (WPT css-anchor-position anchor-scroll).
                if (Left != null && Left != CssConstants.Auto || Top != null && Top != CssConstants.Auto)
                    AbsposLocationFinalized = true;
            }

            // CSS2.1 §10.6.4 / §9.6.1: For fixed-position elements,
            // the containing block is the viewport.  When top/left/
            // bottom/right are explicitly set, use those offsets from
            // the viewport edge.  When they are auto, the static
            // position (computed above) is kept.
            if (Position == CssConstants.Fixed && LayoutEnvironment != null)
            {
                bool hasLeft = Left != null && Left != CssConstants.Auto;
                bool hasRight = Right != null && Right != CssConstants.Auto;
                bool hasTop = Top != null && Top != CssConstants.Auto;
                bool hasBottom = Bottom != null && Bottom != CssConstants.Auto;

                if (hasLeft || hasRight || hasTop || hasBottom)
                {
                    // RF-BRIDGE-1b Track 3.2: a fixed box anchors to its viewport — the
                    // top-level viewport at the origin normally, or the enclosing nested
                    // browsing context's sub-viewport when inside an <iframe>. The
                    // sub-viewport rect carries both the origin (that of the frame's
                    // content box) and the size.
                    var vp = FixedPositioningViewport();

                    ResolveOverconstrainedAutoMargins(vp.Width, vp.Height);

                    float newX = Location.X, newY = Location.Y;

                    if (hasLeft || hasRight)
                        newX = (float)LeftByInsets(vp.X, vp.Width, Size.Width);

                    if (hasTop)
                    {
                        double cssTop = ParseUsedLength(Top, vp.Height);
                        newY = (float)(vp.Y + cssTop + ActualMarginTop);
                    }
                    else if (hasBottom)
                    {
                        double cssBottom = ParseUsedLength(Bottom, vp.Height);
                        double boxHeight = ActualBottom - Location.Y;

                        if (boxHeight <= 0)
                            boxHeight = Size.Height;

                        // CSS2.1 §10.6.4: a bottom-anchored fixed box is positioned by its
                        // bottom margin edge, so its used height must be subtracted. When
                        // the box is placed before its block size resolves (both the used
                        // height and Size.Height are still 0), derive the border-box height
                        // from an explicit, non-percentage CSS height — otherwise the box is
                        // anchored by its top edge to the viewport bottom (off by its own
                        // height). Mirrors the abspos IMCB definite-height fallback.
                        if (boxHeight <= 0
                            && Height != CssConstants.Auto && !string.IsNullOrEmpty(Height)
                            && !Height.Contains('%'))
                        {
                            double cssHeight = ParseUsedLength(Height, 0);
                            boxHeight = ResolveSpecifiedHeightToBorderBox(cssHeight);
                        }

                        newY = (float)(vp.Y + vp.Height - cssBottom - ActualMarginBottom - boxHeight);
                    }

                    Location = new PointF(newX, newY);
                    ActualBottom = newY;

                    if (hasLeft || hasTop)
                        AbsposLocationFinalized = true;
                }

                // When all offsets are auto, keep the static position
                // (Location is already set from normal-flow
                // calculation above).
            }
        }
    }

    /// <summary>
    /// The width the floats beside this box, which establishes a formatting context, left it
    /// where <see cref="PlaceBesideFloats"/> placed it, or <c>null</c> when no float is beside it.
    /// The table algorithm sizes a table with an auto width to it, as a block is narrowed to it.
    /// </summary>
    internal double? WidthBesideFloats { get; private set; }

    /// <summary>
    /// The left edge of the space <see cref="WidthBesideFloats"/> measures, or <c>null</c> when no
    /// float is beside this box.
    /// </summary>
    internal double? LeftBesideFloats { get; private set; }

    /// <summary>
    /// CSS2.1 §9.5: the border box of a box in normal flow that establishes a new block formatting
    /// context must not overlap the margin box of any floats in the same one, and if necessary it
    /// is placed below them. From <paramref name="top"/> down, places the border box,
    /// <paramref name="boxWidth"/> wide with no float beside it, where it fits beside the floats
    /// before it, or below them. With <paramref name="narrows"/>, it is no wider there than the room
    /// they leave it, down to <see cref="NarrowestBesideFloats"/>.
    /// </summary>
    /// <remarks>
    /// Only the border box may not overlap a float's margin box: the box's own margins may lie under the
    /// float. Counting the margin on top of the float's edge put a main column with <c>margin-left:
    /// 220px</c> beside a 200px float 420px in, where browsers put it 220px in, the classic sidebar layout
    /// 200px narrower than it is.
    /// <para>
    /// What the box leaves of the room goes to its <c>auto</c> margins, and where there are none, or no
    /// room for them, one margin gives way, as with no float beside it (CSS2.1 §10.3.3; see
    /// <see cref="SolveSideMargins"/>): after a 100px left float, a 300px wide box with <c>margin: 0
    /// auto</c> was centred in the page, 362px in, where browsers centre it in the 924px beside the float,
    /// 412px in. So the margin that gives way counts for nothing in whether the box fits: a 300px box
    /// after a 100px left float in 400px went below the float for a <c>margin-right</c> of 10px.
    /// </para>
    /// </remarks>
    private void PlaceBesideFloats(double boxWidth, double boxHeight, bool narrows, ref double left, ref double top)
    {
        WidthBesideFloats = null;
        LeftBesideFloats = null;

        var precedingFloats = CssBoxHelper.CollectPrecedingFloatsInBfc(this, below: top, sizedOnly: false, out bool anyFloat);

        if (!anyFloat)
            return;

        // A box with no height, as a table with nothing displayed in it has none, is beside the floats
        // that its top is beside.
        boxHeight = Math.Max(boxHeight, 1);

        double containerLeft = ContainingBlock.Location.X + ContainingBlock.ActualPaddingLeft + ContainingBlock.ActualBorderLeftWidth;
        double containerRight = ContainingBlock.ClientLeft + ContainingBlock.AvailableWidth;
        double containingWidth = containerRight - containerLeft;

        // A table has no width yet; ResolveTableAutoMargins places it once it has one.
        bool isTable = Display == CssConstants.Table;
        double narrowest = narrows && !isTable ? NarrowestBesideFloats(containingWidth) : boxWidth;

        // As they are specified: they were solved for the whole containing block.
        SetSolvedSideMargins(null, null);
        double marginLeft = ActualMarginLeft, marginRight = ActualMarginRight;

        // Try to fit beside floats; if not possible, clear
        // below them.  Each iteration advances past at least
        // one float's bottom edge.
        for (int bfcIter = 0; bfcIter <= precedingFloats.Count; bfcIter++)
        {
            // What the floats at this height leave of the line, and where the first of them ends.
            double spaceLeft = containerLeft, spaceRight = containerRight, nextTop = double.MaxValue;

            foreach (var fb in precedingFloats)
            {
                double fbBottom = fb.OuterBottom;

                if (top >= fbBottom || top + boxHeight <= fb.OuterTop)
                    continue;

                nextTop = Math.Min(nextTop, fbBottom);

                if (fb.Float == CssConstants.Left)
                    spaceLeft = Math.Max(spaceLeft, fb.OuterRight);
                else if (fb.Float == CssConstants.Right)
                    spaceRight = Math.Min(spaceRight, fb.OuterLeft);
            }

            bool floatAtLeft = spaceLeft > containerLeft, floatAtRight = spaceRight < containerRight;
            bool besideFloat = floatAtLeft || floatAtRight;

            // A negative margin reaches out of the container only where no float is beside the box.
            double leftEdge = containerLeft + marginLeft, rightEdge = containerRight - marginRight;

            if (besideFloat)
            {
                leftEdge = Math.Max(spaceLeft, leftEdge);
                rightEdge = Math.Min(spaceRight, rightEdge);
            }

            double room = Math.Max(0, rightEdge - leftEdge);
            double width = Math.Max(Math.Min(boxWidth, room), narrowest);
            bool sharesFree = false;
            double shift = isTable ? 0 : ShiftOfSideMargins(rightEdge - leftEdge - width, containingWidth, out sharesFree);
            left = leftEdge + shift;

            bool fits = !besideFloat
                || width <= spaceRight - spaceLeft + 0.01
                    && (!floatAtLeft || left >= spaceLeft - 0.01)
                    && (!floatAtRight || left + width <= spaceRight + 0.01);

            // Cannot fit beside floats — move down past the one that ends first
            // and try again, as the space beside the rest may be wide enough.
            // Going below all of them at once skipped that space: a 320px block
            // after a 20px-tall left float and a 40px-tall right one, in 500px,
            // went 40px down, where browsers put it 20px down, beside the second.
            if (!fits && nextTop > top)
            {
                top = nextTop;
                continue;
            }

            if (!isTable)
                Size = new SizeF((float)width, Size.Height);

            if (sharesFree || shift != 0)
                SetSolvedSideMargins(left - containerLeft, containerRight - left - width);

            if (nextTop != double.MaxValue)
            {
                WidthBesideFloats = room;
                LeftBesideFloats = leftEdge;
            }

            break;
        }
    }

    /// <summary>
    /// How narrow floats beside it can make this box, whose width is <c>auto</c> or stretches: down to its
    /// <c>min-width</c>, and, where it is a form control, as wide as its content, to its min-content width.
    /// </summary>
    private double NarrowestBesideFloats(double containingWidth)
    {
        double content = 0;

        if (IsFormControl && (Width == CssConstants.Auto || string.IsNullOrEmpty(Width)))
        {
            GetMinMaxWidth(out content, out _);

            if (double.IsNaN(content))
                content = 0;
        }

        // A min-width that stretches is the room there is, and fit-content is that, too, down to min-content.
        return StretchesMinWidth
            ? Math.Max(content, ActualPaddingLeft + ActualPaddingRight + ActualBorderLeftWidth + ActualBorderRightWidth)
            : HoldToWidthLimits(content, ContentSizeOf(FrameMinWidth) == ContentSize.Fit ? 0 : containingWidth);
    }

    /// <summary>
    /// Pre-resolve a percentage or aspect-ratio block size from the used width
    /// BEFOREchild layout, so a percentage-height descendant can resolve against
    /// thiscontainer's definite height (CSS2.1 §10.5 / Sizing 4 §4).
    /// </summary>
    private void PreResolveDefiniteHeightForDescendants()
    {
        if (DefiniteHeightBeforeContent() is double height)
            Size = new SizeF(Size.Width, (float)height);
    }

    /// <summary>
    /// The height of this box's border box where a percentage of a definite height or its aspect ratio
    /// gives it one, whatever is in it; null for any other box, one with a length for its height too.
    /// </summary>
    private double? DefiniteHeightBeforeContent()
    {
        // CSS2.1 §10.5: Pre-resolve percentage heights so that children
        // can use ContainingBlock.Size.Height for their own percentage
        // height resolution.  This must run AFTER position assignment
        // (which resets Size.Height to 0 via ActualBottom = top) but
        // BEFORE child layout so descendants see the correct height.
        if (Height != CssConstants.Auto && !string.IsNullOrEmpty(Height) && Height.Contains('%') && !HeightPercentageResolvesToAuto())
        {
            double cbHeight = PercentageHeightContainingBlockHeight();
            double length = ParseUsedLength(Height, cbHeight);

            return ResolveSpecifiedHeightToBorderBox(length);
        }

        // CSS Sizing 4 §4: likewise pre-resolve an aspect-ratio block size from
        // the used width so a percentage-height child (e.g. a filling
        // background element) can resolve against the container's definite
        // aspect-ratio height. The final ActualBottom is re-established after
        // child layout below; this only makes the height visible to
        // descendants beforehand, mirroring the §10.5 pre-resolution above.
        if (CanTransferAspectRatioToBlockHeight
            && TryResolveAspectRatioBlockHeight(out double aspectRatioPreHeight))
        {
            return aspectRatioPreHeight;
        }

        return null;
    }

    /// <summary>
    /// CSS2.1 §9.5: lays the lines of this box out again, which <c>CssLayoutEngine.CreateLineBoxes</c>
    /// has just laid out with the floats among its inline content, until each line and each float is
    /// where the flow had it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The flow places each float as it comes to it (<see cref="InlineFloats.Place"/>), and mostly that
    /// is where it stays, however many there are. But the flow goes by lines that are not aligned yet.
    /// Where vertical alignment makes one taller, the lines after it are further down than the flow had
    /// them, and so are the floats on them, beside other lines. The lines are laid out again then, each
    /// from where the one before it ended, and that can move content to another line, whose height the
    /// flow does not know yet. What comes first settles first, so it comes to an end, and
    /// <see cref="MaxInlineFloatPasses"/> bounds it.
    /// </para>
    /// <para>
    /// A page of no given width is laid out in unbounded space first, where a float has no side to go to,
    /// and its floats are placed here, once it has the width of its content.
    /// </para>
    /// </remarks>
    internal void LayOutFloatedChildren(ILayoutEnvironment g)
    {
        var floats = InlineFloats.Of(this);

        if (floats.Count == 0)
            return;

        if (InlineFloats.IsFlexOrGridContainer(this))
        {
            LayOutFloatedItems(g, floats);
            return;
        }

        SettledLineHeights? settledHeights = null;

        for (int pass = 0; pass < MaxInlineFloatPasses && InlineFloats.AnyMoved(this, floats); pass++)
        {
            (settledHeights ??= new SettledLineHeights()).Note(this);
            ActualBottom = Location.Y;
            CssLayoutEngine.CreateLineBoxes(g, this, settledHeights);
        }
    }

    /// <summary>
    /// Places this float, which has been laid out, again from where the content before it in its block's
    /// lines is now, and moves it there with what it holds.
    /// </summary>
    /// <remarks>
    /// What a float holds does not depend on where the float is, but for lines that a page ends in
    /// (<see cref="CssRect.BreakPage"/>), and is not laid out again otherwise: once for each time that the
    /// lines of its block are, floats nested in each other would be laid out twice as often at every level.
    /// </remarks>
    internal void PlaceFloatAgain(ILayoutEnvironment g)
    {
        var (placed, location, size) = (PlacedAt, Location, Size);

        ComputeStaticAndFloatPosition();
        double dx = Location.X - placed.X, dy = Location.Y - placed.Y;

        // Back to where it was, by its relative offset from where it had been placed, and on from there.
        Location = placed;
        MoveAlone(location.X - placed.X, location.Y - placed.Y, keepsPlace: true);
        Size = size;

        if (dx == 0 && dy == 0)
            return;

        if (dx != 0)
            OffsetLeftInFlow(dx);

        if (dy != 0)
            OffsetTopInFlow(dy);

        if (IsAcrossPages(placed.Y, size.Height) || IsAcrossPages(PlacedAt.Y, size.Height))
            PerformLayout(g);
        else
            RecordExtents([this]);
    }

    /// <summary>
    /// The most times a block lays its lines out again for the floats among them (see
    /// <see cref="LayOutFloatedChildren"/>).
    /// </summary>
    private const int MaxInlineFloatPasses = 8;

    /// <summary>
    /// Lays out <paramref name="floats"/>, the floated children of this flex or grid container, in
    /// document order, and then the lines that hold its items again, beside those that take room.
    /// </summary>
    private void LayOutFloatedItems(ILayoutEnvironment g, IReadOnlyList<CssBox> floats)
    {
        bool takesRoom = false;

        foreach (var childBox in floats)
        {
            childBox.PerformLayout(g);
            takesRoom |= childBox.Size is { Width: > 0, Height: > 0 };

            // CSS2.1 §13.3.1: When page-break-inside:avoid is
            // set on a float's containing block, move the float
            // to the next page if it would otherwise cross a
            // page boundary.
            if (PageBreakInside == CssConstants.Avoid)
                childBox.BreakPage();
        }

        if (!takesRoom)
            return;

        ActualBottom = Location.Y;
        CssLayoutEngine.CreateLineBoxes(g, this);
    }

    /// <summary>
    /// Lay out this block's contents: table, row-flex,
    /// inline-formatting-context,or block children (with multi-column
    /// pre-constraint),then run the flex/grid alignment passes.
    /// </summary>
    private void LayoutBlockChildren(ILayoutEnvironment g)
    {
        //If we're talking about a table here..
        if (Display == CssConstants.Table || Display == CssConstants.InlineTable)
        {
            CssLayoutEngineTable.PerformLayout(g, this, BaseUrl);

            // CSS2.1 §9.5: a table was placed where the floats leave any room, before it had a
            // width. Once the algorithm has given it one, a table wider than that room goes on
            // down to where it fits, and is laid out again there: after a 700px float in 1024px,
            // a table with width: 100% goes below the float, and so does one with width: 100px
            // whose cell holds a 359px word, wider than the 324px beside the float.
            if (Display == CssConstants.Table && WidthBesideFloats is double space && Size.Width > space + 0.01)
            {
                double left = Location.X, top = Location.Y;
                PlaceBesideFloats(Size.Width, Size.Height, narrows: false, ref left, ref top);

                Location = new PointF((float)left, (float)top);
                ActualBottom = top;
                CssLayoutEngineTable.PerformLayout(g, this, BaseUrl);
            }

            if (TryGetHeightStretchedBetweenInsets(out double stretched) && stretched > Size.Height + 0.1)
            {
                var stated = StatedSizes;

                StateBorderBoxHeight(stretched);
                ActualBottom = Location.Y;
                CssLayoutEngineTable.PerformLayout(g, this, BaseUrl);
                StatedSizes = stated;
            }
        }
        else
        {
            // CSS Flexbox §8.2/§8.4: Map flex alignment properties to
            // CSS2.1 text-align so that the inline formatting context
            // fallback (FlowInlineBlock) produces visually aligned items.
            // This only applies when the author has not set text-align
            // explicitly (i.e. it still has the default 'left' value).
            if (Display is "flex" or "inline-flex" or "grid" or "inline-grid")
            {
                if (JustifyContent is "center" && TextAlign is CssConstants.Left or "start" or "")
                {
                    TextAlign = CssConstants.Center;
                }
                else if (JustifyContent is "flex-end" or "end" && TextAlign is CssConstants.Left or "start" or "")
                {
                    TextAlign = CssConstants.Right;
                }

                ApplyOrderModifiedDocumentOrder();
            }

            if (LeavesItsContentToALaterLayout(isOnALine: false))
                return;

            if (IsRowFlexContainer())
            {
                PerformFlexRowLayout(g);
            }

            //If there's just inline boxes, create LineBoxes
            //
            // Inline content broken only by <br>s goes on lines too, as the inline-block path lays
            // it out (CssLayoutEngine.InlineContentWithBrsOnly). The parser computes a <br> to a
            // block-level box and puts the runs of text around it in anonymous blocks, but only in
            // the blocks it reaches, which are not a flex or grid container's items, nor anything
            // inside one or inside an inline-level box. There the block path below took each run of
            // text for a block and gave it no line box: `Hello<br>World` in a flex item was not
            // painted at all.
            else if (LayoutBoxUtils.LaysOutOnLines(this) || HoldsInlineContentBrokenByBrs())
            {
                ActualBottom = Location.Y;
                CssLayoutEngine.CreateLineBoxes(g, this); //This will automatically set the bottom of this block
                LayOutFloatedChildren(g);

                // CSS2.1 §9.4.3: a relatively positioned inline-level box is offset
                // visually once its line boxes exist. PerformLayout does that for every box
                // it lays out, but an inline-level box is laid out by CreateLineBoxes and
                // never goes through PerformLayout — so nothing moved an inline <span> or
                // <img> that asked to be moved, and `position: relative; left: 160px` on one
                // rendered at its static position.
                if (!CssWritingMode.IsVertical(WritingMode))
                    OffsetRelativeInlineDescendants();

                // CSS2.1 §10.6.7: Elements that establish a new block
                // formatting context (BFC) must include descendant floats
                // in their auto-height calculation.  The inline path above
                // does not call MarginBottomCollapse(), so BFC elements
                // with only floated children would otherwise have zero
                // content height.
                if (CssBoxHelper.EstablishesBfc(this))
                {
                    ActualBottom = MarginBottomCollapse();
                }

                // CSS Grid Level 1 §8.5: When all grid items share
                // the same grid-row and grid-column, reposition them
                // to the container's content-area origin so they
                // overlap visually.  (This duplicates the same logic
                // in the block path below; it is needed here because
                // ContainsInlinesOnly() forces grid containers into
                // the inline layout path for shrink-to-fit sizing.)
                if (Display is "grid" or "inline-grid")
                    ApplyGridLayoutAfterInline();

                // CSS Box Alignment §6.2: distribute flex/grid items along
                // the block (cross) axis per align-items / align-self.
                ApplyFlexGridCrossAxisAlignment();

                // In an item that a column stretches, its passes wait for that, as on a line (CssLayoutEngine.LayOutOnLines).
                if (IsColumnFlexContainer() && ItemLaidOutAgainByAStretch() is { } stretched)
                    stretched.HasUnfinishedContent = true;
                else
                    FinishFlexColumnLayout(g);
            }
            else if (Boxes.Count > 0)
            {
                // CSS Multi-column: Pre-constrain width so children
                // lay out at column width instead of full container width.
                float savedWidth = Size.Width;
                int preColCount = 0;

                bool hasExplicitColCount = ColumnCount != null && ColumnCount != "auto"
                    && int.TryParse(ColumnCount, out preColCount) && preColCount > 1;
                bool hasColWidth = ColumnWidth != null && ColumnWidth != "auto"
                    && !string.IsNullOrEmpty(ColumnWidth);

                bool isMultiColumn = hasExplicitColCount || hasColWidth;

                if (isMultiColumn && !hasExplicitColCount && hasColWidth)
                {
                    // Auto column-count from column-width: compute the
                    // number of columns so we can pre-constrain width.
                    double cwVal = ParseUsedLength(ColumnWidth, Size.Width);
                    double gap = ResolveColumnGap();
                    double available = Size.Width - ActualPaddingLeft - ActualPaddingRight
                        - ActualBorderLeftWidth - ActualBorderRightWidth;

                    if (cwVal > 0 && available > 0)
                        preColCount = Math.Max(1, (int)Math.Floor((available + gap) / (cwVal + gap)));

                    isMultiColumn = preColCount > 1;
                }

                if (isMultiColumn && preColCount > 1)
                {
                    double columnGap = ResolveColumnGap();
                    double cw = Size.Width - ActualPaddingLeft - ActualPaddingRight
                        - ActualBorderLeftWidth - ActualBorderRightWidth;

                    double colWidth = (cw - (preColCount - 1) * columnGap) / preColCount;

                    if (colWidth > 0)
                        Size = new SizeF((float)colWidth, Size.Height);
                }

                CssBox? previousInFlow = null;
                BeginLayoutOfChildren();
                for (int childIndex = 0; childIndex < Boxes.Count; childIndex++)
                {
                    var childBox = Boxes[childIndex];
                    childBox.PerformLayout(g);

                    // CSS Fragmentation 3 §3: a forced page break before this child (or after the
                    // one before it) moves it to the top of the next page. Applied here, between
                    // siblings, so the child that follows lays out from the moved bottom edge.
                    // CSS Paged Media 3 §3.4's page-name change is the same break, which is why it
                    // is decided here too — from the index, since the sibling it is measured
                    // against is not the same one a break-after is read from.
                    ApplyForcedPageBreakBefore(childBox, childIndex, previousInFlow);

                    // CSS Fragmentation 3 §4.1: and a page boundary falling inside an unbreakable
                    // child moves the whole child past it. Breakable content needs nothing — the
                    // surface is continuous, so it already resumes at the top of the next page.
                    ApplyMonolithicPageFit(childBox);

                    if (childBox.Display != CssConstants.None
                        && childBox.Position is not (CssConstants.Absolute or CssConstants.Fixed)
                        && childBox.Float == CssConstants.None)
                    {
                        previousInFlow = childBox;
                    }

                    // CSS2.1 §13.3.1: When page-break-inside:avoid is
                    // set, move floated children to the next page if they
                    // would cross a page boundary.
                    if (childBox.Float != CssConstants.None && PageBreakInside == CssConstants.Avoid)
                        childBox.BreakPage();
                }

                EndLayoutOfChildren(g);

                // Restore original width after children are laid out.
                if (isMultiColumn)
                    Size = new SizeF(savedWidth, Size.Height);

                ActualRight = CalculateActualRight();

                // A box with `height: 100%` has that height for what is in it, and is no shorter by its content. One that is held
                // to the height of its content has to find that.
                if (HasHeightLimitsByContent)
                    ActualBottom = Location.Y;

                ActualBottom = MarginBottomCollapse();

                if (Display is "grid" or "inline-grid")
                    ApplyGridLayoutAfterInline();

                // A column flex container's children stack through this block path, so the
                // resolve-flexible-lengths step over them has to run here, once they are laid
                // out and their content heights are known.
                ApplyFlexColumnMainAxisSizing(g);
            }
        }
    }

    /// <summary>
    /// Whether this box holds inline-level content, and nothing block-level but the &lt;br&gt;s
    /// that break it into lines.
    /// </summary>
    /// <remarks>
    /// A box holding <c>&lt;br&gt;</c>s and nothing else has no text to lay out on lines, so it
    /// keeps the block path, where each <c>&lt;br&gt;</c> stands as the block the parser made it.
    /// </remarks>
    private bool HoldsInlineContentBrokenByBrs() =>
        CssLayoutEngine.InlineContentWithBrsOnly(this) && Boxes.Exists(child => child.IsInline);

    /// <summary>
    /// CSS Multi-column §3: post-layout redistribution of in-flow children into
    /// multiplecolumns when column-count > 1 or column-width is specified.
    /// </summary>
    private void ApplyMultiColumnPostLayout()
    {
        // CSS Multi-column Layout §3: When column-count > 1 or column-width
        // is specified, redistribute in-flow children into multiple columns.
        // This is a post-layout transformation that moves children
        // horizontally and vertically to simulate multi-column flow.
        {
            int colCount = 0;

            bool hasExplicitCount = ColumnCount != null && ColumnCount != "auto"
                && int.TryParse(ColumnCount, out colCount) && colCount > 1;

            bool hasColumnWidth = ColumnWidth != null && ColumnWidth != "auto"
                && !string.IsNullOrEmpty(ColumnWidth);

            if (!hasExplicitCount && hasColumnWidth)
            {
                // Auto column-count from column-width: CSS Multi-column §3.4
                double cw = ParseUsedLength(ColumnWidth, Size.Width);
                double gap = GetEmHeight();
                double available = Size.Width - ActualPaddingLeft - ActualPaddingRight
                    - ActualBorderLeftWidth - ActualBorderRightWidth;

                if (cw > 0 && available > 0)
                    colCount = Math.Max(1, (int)Math.Floor((available + gap) / (cw + gap)));
            }

            if (colCount > 1 && Boxes.Count > 0)
            {
                ApplyMultiColumnLayout(colCount);
            }
        }
    }

    /// <summary>
    /// Resolve the used block size (height): explicit/percentage height, the
    /// abspostop+bottom constraint height, aspect-ratio transfer, and the
    /// quirks-modehtml/body viewport-fill floor.
    /// </summary>
    private void ResolveUsedBlockHeight()
    {
        // CSS Containment 2 §3.2: a size-contained box is sized as though it had no contents, so
        // the content height the child loop just accumulated into ActualBottom is not this box's
        // to report — `contain-intrinsic-height` stands in for it, or zero when nothing does.
        // Stated up front rather than in an auto-height branch of its own: everything below
        // (an explicit height, the inset-pair constraint, an aspect-ratio transfer, the
        // quirks-mode floor) is the box's own size talking and still wins over its contents,
        // exactly as it does without containment.
        if (AppliesSizeContainment)
        {
            double containedContentHeight = ContainedIntrinsicContentHeight;

            ActualBottom = Location.Y + containedContentHeight
                + ActualPaddingTop + ActualPaddingBottom
                + ActualBorderTopWidth + ActualBorderBottomWidth;
        }
        else if (TryGetHeightOfReplacedContent(out double heightOfReplacedContent))
        {
            // Nor is there anything in ActualBottom from what is in an <svg>, a frame or a video.
            ActualBottom = Location.Y + heightOfReplacedContent;
        }

        HeightOfContent = ActualBottom - Location.Y;

        // CSS content-box model: 'height' specifies the content height only;
        // padding and border are additive (CSS2.1 §10.6.3). An intrinsic-sizing
        // height keyword (min-/max-/fit-content) is not a length — the content
        // height already in ActualBottom is its used value, so leave it be.
        // Nor does a height make a cell as tall as itself: its table makes it
        // as tall as its row, and asks how tall its content is for that.
        if (Height != CssConstants.Auto && !string.IsNullOrEmpty(Height) && !IsIntrinsicSizingHeightKeyword(Height)
            && !IsLaidOutByItsTable)
        {
            // CSS2.1 §10.5: If height is a percentage and the containing
            // block's height is not explicitly specified (auto), the
            // percentage resolves to auto and this constraint is skipped.
            // CSS2.1 §17.5.3: A table is as tall as its rows, which are as
            // tall as its height by now, or more (CssLayoutEngineTable).
            if (!IsTable && !HeightPercentageResolvesToAuto())
            {
                // CSS2.1 §10.5: Percentage heights resolve against the
                // containing block's height, not the element's own size.
                // ActualHeight uses Size.Height (the element's own height
                // from child layout), which is wrong for percentage values.
                // Resolve against the containing block's height instead.
                double contentHeight;

                if (Height.Contains('%'))
                {
                    double cbHeight = PercentageHeightContainingBlockHeight();
                    contentHeight = ParseUsedLength(Height, cbHeight);
                }
                else
                {
                    contentHeight = string.Equals(Height, "inherit", StringComparison.OrdinalIgnoreCase) && GetParent() is { } hParent
                        ? hParent.ActualHeight
                        : ActualHeight;
                }

                double borderBoxHeight = ResolveSpecifiedHeightToBorderBox(contentHeight);

                // CSS2.1 §10.6.3: An explicit height sets the content box
                // height.  Content that exceeds this height overflows
                // (visible by default) but does not affect sibling
                // positioning.  Use direct assignment so that explicit
                // height (e.g. height:0) can override the height computed
                // by CreateLineBoxes (e.g. from line-height).
                ActualBottom = Location.Y + borderBoxHeight;
            }
            else if (OnlyTakesTheRoomInItsRow)
            {
                ActualBottom = Location.Y + ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth;
            }
        }
        else if (GetsItsHeightBetweenInsets && !IsTable)
        {
            // CSS2.1 §10.6.4: For absolutely positioned, non-replaced
            // elements when height is auto and both top and bottom are
            // specified, compute height from the constraint equation:
            // top + margin-top + height + margin-bottom + bottom = CB height
            //
            // Unless CSS Box Alignment 3 §6.1 aligns the box between them: an `align-self` other
            // than `normal` or `stretch` sizes it as fit-content, which in the block axis is its
            // content height, as its lines left it, and PositionAbsoluteBox aligns it. It was
            // stretched between the insets, and PositionAbsoluteBox measured it again from its
            // children's bottom edges, which says nothing of its lines: "x" with `top: 0;
            // bottom: 0; align-self: center` stayed 100px tall at the top of a 100px containing
            // block, where browsers make it 20px tall, 40px down.
            //
            // Nor does a table fill them in browsers. It is as tall as its rows, unless it says that it
            // stretches (TryGetHeightStretchedBetweenInsets).
            double cbHeight;

            if (Position == CssConstants.Fixed && LayoutEnvironment != null)
                cbHeight = FixedPositioningViewport().Height;
            else
            {
                var cb = FindPositionedContainingBlock();
                GetAbsoluteContainingBlockPaddingBox(cb, out _, out _, out _, out cbHeight);
            }

            double cssTop = ParseUsedLength(Top, cbHeight);
            double cssBottom = ParseUsedLength(Bottom, cbHeight);
            double resolvedHeight = cbHeight - cssTop - cssBottom - ActualMarginTop - ActualMarginBottom
                - ActualPaddingTop - ActualPaddingBottom - ActualBorderTopWidth - ActualBorderBottomWidth;

            if (resolvedHeight < 0) 
                resolvedHeight = 0;

            double borderBoxH = resolvedHeight + ActualPaddingTop + ActualPaddingBottom + ActualBorderTopWidth + ActualBorderBottomWidth;

            ActualBottom = Location.Y + borderBoxH;
        }

        // CSS2.1 §10.6.2/§10.6.5: a block-level or out-of-flow replaced box's block size comes from
        // its natural size and ratio, not from its (hidden) content and not from a top/bottom inset
        // pair — the same pass that settled its width in ResolveBlockUsedWidth, re-run now that
        // Size.Width is final. Without it a `display: block` <canvas> measured its content height as
        // zero and vanished, and an absolutely positioned <img> with four insets stretched to fill
        // them.
        //
        // A positioned one takes its percentages of what it is positioned against for this, too. Its
        // height came from its percentage of the block it is in: an image with `width: 50%` positioned
        // in 400px, in a float with nothing else in it, was 200px wide and 0px tall.
        if (TryResolveReplacedBorderBoxSize(WidthBasis(), out _, out double replacedHeight))
            ActualBottom = Location.Y + replacedHeight;

        // CSS Sizing 4 §4: a box with a preferred aspect-ratio and an auto block
        // (height) axis derives its used height from its used inline (width) size.
        // Runs after the explicit-height paths above (so an author height still
        // wins) and before the §10.7 min-/max-height clamp below (so e.g. a
        // min-height floors the transferred square). Scoped by
        // CanTransferAspectRatioToBlockHeight to boxes whose used width is already
        // resolved and does not itself depend on the aspect ratio; <img> and the
        // other intrinsically-sized replaced elements keep their own ratio sizing.
        // So does a table, whose rows share the height out (LeastTableHeight).
        if (CanTransferAspectRatioToBlockHeight && !IsTable
            && TryResolveAspectRatioBlockHeight(out double aspectRatioBorderBoxHeight))
        {
            // CSS Sizing 4 §5.1: the automatic minimum size of a box with a preferred aspect ratio
            // is its content-based minimum, so a ratio that would make the box shorter than its own
            // content does not — the ratio gives way. `min-height` says otherwise the moment it is
            // given a value, and a scroll container's content does not push its box out at all.
            double contentHeight = ActualBottom - Location.Y;
            double height = Math.Max(aspectRatioBorderBoxHeight, LeastHeightBesideItsRatio(contentHeight));

            ActualBottom = Location.Y + height;
            HeightGoesByMoreThanItsContent = true;

            // What is in a block stands at its top however tall that is, and percentages in it have it laid out again
            // by themselves (HoldsUnresolvedPercentages).
            if (IsFlexContainer() || Display is "grid" or "inline-grid")
                NoteHeightOfItsRatio(height, contentHeight);
        }

        // Quirks-mode "the body element fills the html element" / "the html
        // element fills the viewport" quirks (https://quirks.spec.whatwg.org/):
        // in quirks mode an auto-height root <html> fills the viewport (minus its
        // margins) and an auto-height <body> fills the html element's content box
        // (minus its margins), instead of shrink-wrapping to content. Acts as
        // a floor (content taller than the fill still overflows/scrolls).
        //
        // The body's margins are those that have collapsed with its content's. Its own were taken, and
        // a page with one paragraph was 16px longer than the viewport, by the margin of that.
        if ((Height == CssConstants.Auto || string.IsNullOrEmpty(Height))
            && DocumentQuirksMode
            && LayoutEnvironment != null
            && Position is not (CssConstants.Absolute or CssConstants.Fixed)
            && Float == CssConstants.None
            && HtmlTag != null)
        {
            double? fillBorderBoxHeight = null;

            if (HtmlTag.Name.Equals("html", StringComparison.OrdinalIgnoreCase))
            {
                fillBorderBoxHeight = LayoutEnvironment.ViewportSize.Height - ActualMarginTop - ActualMarginBottom;
            }
            else if (HtmlTag.Name.Equals("body", StringComparison.OrdinalIgnoreCase)
                && ParentBox is { HtmlTag: { } parentTag }
                && parentTag.Name.Equals("html", StringComparison.OrdinalIgnoreCase))
            {
                var html = ParentBox;
                double htmlContentHeight = LayoutEnvironment.ViewportSize.Height
                    - html.ActualMarginTop - html.ActualMarginBottom
                    - html.ActualBorderTopWidth - html.ActualBorderBottomWidth
                    - html.ActualPaddingTop - html.ActualPaddingBottom;

                fillBorderBoxHeight = html.ClientTop + htmlContentHeight - Location.Y - CssBoxHelper.GetPropagatedMarginBottom(this);
            }

            if (fillBorderBoxHeight is { } fillH && fillH > ActualBottom - Location.Y)
                ActualBottom = Location.Y + fillH;
        }
    }

    /// <summary>
    /// CSS2.1 §10.7: clamp the content height to min-height / max-height (min
    /// winswhen min > max).
    /// </summary>
    private void ApplyMinMaxHeightConstraints()
    {
        // CSS2.1 §10.7: Apply min-height / max-height constraints.
        // When min-height > max-height, min-height wins.
        //
        // ResolveBlockSizeBounds carries the §10.7 rules, including the one that turns a percentage
        // into the property's initial value when the containing block's block size is indefinite —
        // and it looks that basis up through TryGetPercentageBlockSizeBasis, which climbs past
        // *anonymous* boxes. Reading ContainingBlock.Height directly, as this used to, stopped at
        // the anonymous block a block-inside-inline split leaves around a `display: block` <img>
        // and so treated its `max-height: 100%` as `none` (WPT
        // css-sizing/block-image-percentage-max-height-inside-inline).
        double height = ActualBottom - Location.Y;
        HeightBeforeItsLimits = HeightBeforeItsRowsFlexed ?? height;

        // Under `box-sizing: border-box` the limits are the border box's, and the height was held to
        // them without its padding and borders: 20px tall with 10px of padding, a box with
        // `min-height: 15px` was made 15px tall.
        double held = HoldToHeightLimits(height, HeightOfContent);

        if (held != height)
            ActualBottom = Location.Y + held;

        HeightGoesByMoreThanItsContent |= Math.Abs(held - height) > 0.01;
    }

    /// <summary>
    /// Whether this box is not just as high as its content: <c>min-height</c> or <c>max-height</c> makes it higher or lower, or it
    /// has an aspect ratio. Then the bottom margin of its last child does not collapse with its own (see
    /// <see cref="CssBoxHelper.GetPropagatedMarginBottom"/>).
    /// </summary>
    internal bool HeightGoesByMoreThanItsContent { get; private set; }

    /// <summary>
    /// A float with an explicit (non-auto) height establishes a BFC and takes
    /// itsstated height rather than child-float overflow (CSS2.1 §10.6.1),
    /// re-clampedto min/max-height.
    /// </summary>
    private void ApplyFloatExplicitHeight()
    {
        // Floats with an explicit CSS height establish a new BFC.
        // Their ActualBottom should reflect the stated height, not
        // content overflow from child floats (CSS2.1 §10.6.1).
        // CSS2.1 §10.5: Percentage heights resolve to auto when
        // the containing block's height is not explicitly specified.
        // A table is as tall as its rows need, floated or not.
        if (Float != CssConstants.None && Height != CssConstants.Auto && !string.IsNullOrEmpty(Height)
            && !IsIntrinsicSizingHeightKeyword(Height) && !IsTable)
        {
            if (!HeightPercentageResolvesToAuto())
            {
                // For percentage heights, resolve against the containing
                // block's height directly.  ActualHeight resolves against
                // Size.Height which may have been cached before the
                // percentage height pre-resolution step set the correct
                // Size.Height (CSS2.1 §10.5).
                double contentHeight;

                if (Height.Contains('%'))
                {
                    double cbHeight = PercentageHeightContainingBlockHeight();
                    contentHeight = ParseUsedLength(Height, cbHeight);
                }
                else
                {
                    contentHeight = ActualHeight;
                }

                // CSS2.1 §10.7: min-height/max-height also constrain a float's
                // explicit height. This override runs after the §10.7 clamp above,
                // so without re-clamping here a float with height:100; min-height:200
                // kept 100 (e.g. a float:left grid whose auto-fill row count already
                // grew to min-height — WPT css-grid grid-auto-repeat-min-size-001).
                ActualBottom = Location.Y + HoldToHeightLimits(ResolveSpecifiedHeightToBorderBox(contentHeight), HeightOfContent);
            }
        }
    }

    /// <summary>
    /// Absolute-position completion: solve the remaining inset (right/bottom
    /// anchored)offsets, then apply CSS Box Alignment §6.1 justify-self /
    /// align-selfself-alignment within the inset-modified containing block.
    /// </summary>
    /// <summary>
    /// CSS2.1 §10.3.7 (inline axis) / §10.6.4 (block axis): the <c>auto</c> margins of an absolutely
    /// positioned or fixed box with both insets of an axis set take the space the box leaves between
    /// them, so that the normal positioning below, which adds the used margin to the inset, puts it
    /// there. Two share it, which centres the box, as <c>inset: 0; margin: auto</c> does a modal
    /// <c>&lt;dialog&gt;</c>. A box with one inset is left to the existing rules.
    /// </summary>
    /// <remarks>
    /// A box of <c>auto</c> width leaves space, too, where <c>max-width</c> holds it, or its width is a
    /// natural one, an image's: <c>left: 0; right: 0; max-width: 300px; margin: 0 auto</c> stood at the
    /// left inset. In the block axis only a definite height with two <c>auto</c> margins counts here;
    /// other heights are not known yet (see <see cref="CenterOutOfFlowBlockAxis"/>).
    /// </remarks>
    internal void ResolveOverconstrainedAutoMargins(double cbWidth, double cbHeight)
    {
        // A table has no width of its own yet, nor a height: see PositionAbsoluteBox.
        if (!IsTable)
            SolveSideMarginsBetweenInsets(cbWidth, Size.Width);

        bool hasTop = Top != null && Top != CssConstants.Auto;
        bool hasBottom = Bottom != null && Bottom != CssConstants.Auto;
        if (hasTop && hasBottom && IsSpecifiedMarginTopAuto && IsSpecifiedMarginBottomAuto
            && !IsTable && IsDefiniteBorderBoxHeight(out double boxHeight))
        {
            double t = ParseUsedLength(Top, cbHeight);
            double b = ParseUsedLength(Bottom, cbHeight);
            // The insets and the height are used (zoom-scaled) values, so this is the used centring
            // margin; ActualMargin* re-applies EffectiveZoom to the stored string, so store the pre-zoom
            // value (÷ EffectiveZoom, a no-op while NativeZoom is off since EffectiveZoom is then 1.0) so
            // the read-back restores the used margin rather than double-counting the zoom.
            var m = (Math.Max(0, cbHeight - t - b - boxHeight) / 2 / EffectiveZoom)
                .ToString("F4", CultureInfo.InvariantCulture) + "px";
            SetUsedAutoBlockMargins(m);
        }
    }

    /// <summary>
    /// CSS2.1 §10.3.7: solves the <c>auto</c> side margins of this positioned box, whose border box is
    /// <paramref name="boxWidth"/> wide, for what it leaves between its side insets, in a containing block
    /// <paramref name="cbWidth"/> wide.
    /// </summary>
    private void SolveSideMarginsBetweenInsets(double cbWidth, double boxWidth)
    {
        bool autoLeft = IsSpecifiedMarginLeftAuto, autoRight = IsSpecifiedMarginRightAuto;
        if (!(autoLeft || autoRight)
            || Left is null or CssConstants.Auto || Right is null or CssConstants.Auto)
            return;

        double space = Math.Max(0, cbWidth - ParseUsedLength(Left, cbWidth) - ParseUsedLength(Right, cbWidth));
        double free = space - boxWidth - ActualMarginLeft - ActualMarginRight;

        // Two share it and are never negative. One takes all of it, even where that is less than nothing.
        if (autoLeft && autoRight)
            free = Math.Max(0, free) / 2;

        SetSolvedSideMargins(autoLeft ? free : null, autoRight ? free : null);
    }

    /// <summary>
    /// CSS2.1 §10.3.7, §10.3.8: where the left border edge of this positioned box, whose border box is
    /// <paramref name="boxWidth"/> wide, is by its <c>left</c> and its <c>right</c>, one of which may be <c>auto</c>, in a
    /// containing block <paramref name="cbWidth"/> wide that begins at <paramref name="cbLeft"/>.
    /// </summary>
    /// <remarks>
    /// With both, a box that has another width than they leave it is over-constrained, as an image nearly always is, and one of
    /// them gives way: <c>right</c>, or <c>left</c> where the containing block starts at its right side. It was always
    /// <c>right</c>, so an image with <c>left: 10px; right: 10px</c> in right-to-left text was 10px from the left, where
    /// browsers have it 10px from the right.
    /// </remarks>
    private double LeftByInsets(double cbLeft, double cbWidth, double boxWidth)
    {
        bool hasLeft = Left is not (null or CssConstants.Auto), hasRight = Right is not (null or CssConstants.Auto);
        double byLeft = hasLeft ? cbLeft + ParseUsedLength(Left, cbWidth) + ActualMarginLeft : double.NaN;

        if (!hasRight || hasLeft && !ContainingBlockStartsAtRight(cbWidth))
            return byLeft;

        double byRight = cbLeft + cbWidth - ParseUsedLength(Right, cbWidth) - ActualMarginRight - boxWidth;

        // Where the box fills the space between them, both come to the same, but for rounding.
        return Math.Abs(byRight - byLeft) < 0.01 ? byLeft : byRight;
    }

    /// <summary>
    /// CSS2.1 §10.6.4: the top margin of this positioned box, whose border box is <paramref name="boxHeight"/> tall, between
    /// its insets in a containing block <paramref name="cbHeight"/> tall. What the box leaves there goes to its <c>auto</c>
    /// margins, and what it lacks, too: one that is too tall sticks out at both ends where both are.
    /// </summary>
    private double TopMarginBetweenInsets(double cbHeight, double boxHeight)
    {
        if (!IsSpecifiedMarginTopAuto)
            return ActualMarginTop;

        double free = RoomBetweenBlockInsets(cbHeight) - boxHeight;
        return IsSpecifiedMarginBottomAuto ? free / 2 : free - ActualMarginBottom;
    }

    /// <summary>
    /// What the <c>top</c> and the <c>bottom</c> of this positioned box leave between them of a containing block
    /// <paramref name="cbHeight"/> tall. For a table, that is no less than nothing, and in Chromium no more than the containing
    /// block has, also where one of the two is less than nothing.
    /// </summary>
    private double RoomBetweenBlockInsets(double cbHeight)
    {
        double room = cbHeight - ParseUsedLength(Top, cbHeight) - ParseUsedLength(Bottom, cbHeight);
        return IsTable ? Math.Max(0, Math.Min(room, cbHeight)) : room;
    }

    /// <summary>
    /// The height that this positioned table stretches to between its <c>top</c> and its <c>bottom</c>, from border edge to
    /// border edge and with its captions. Only an <c>align-self: stretch</c> of its own has it do so.
    /// </summary>
    /// <remarks>
    /// Any other table is as tall as its rows there, as browsers have it, and its <c>auto</c> margins take what that leaves.
    /// All were stretched, and their rows were not laid out for it.
    /// </remarks>
    private bool TryGetHeightStretchedBetweenInsets(out double borderBoxHeight)
    {
        borderBoxHeight = 0;

        if (!IsTable || Position is not (CssConstants.Absolute or CssConstants.Fixed) || !IsAutoSize(Height)
            || Top is null or CssConstants.Auto || Bottom is null or CssConstants.Auto
            || AlignSelf?.Trim().Equals("stretch", StringComparison.OrdinalIgnoreCase) != true
            || IsVerticalWritingMode(FindPositionedContainingBlock().WritingMode))
        {
            return false;
        }

        double room = RoomBetweenBlockInsets(PercentageHeightContainingBlockHeight());
        var (least, most) = BorderBoxHeightLimits(this);

        borderBoxHeight = Math.Max(least, Math.Min(room - ActualMarginTop - ActualMarginBottom, most));
        return true;
    }

    /// <summary>
    /// Whether this box is absolutely or fixed positioned with both inline insets in a horizontal
    /// containing block, and aligned between them by a <c>justify-self</c> other than
    /// <c>normal</c> or <c>stretch</c> (CSS Box Alignment 3 §6.1), which PositionAbsoluteBox does.
    /// <c>anchor-center</c> is left to anchor positioning.
    /// </summary>
    private bool AlignsBetweenInlineInsets()
    {
        if (Position is not (CssConstants.Absolute or CssConstants.Fixed)
            || Left == null || Left == CssConstants.Auto
            || Right == null || Right == CssConstants.Auto)
        {
            return false;
        }

        string js = JustifySelf?.Trim().ToLowerInvariant() ?? "auto";
        if (js is "auto" or "normal" or "stretch" or "anchor-center")
            return false;

        string cbWritingMode = FindPositionedContainingBlock().WritingMode;
        return cbWritingMode != "vertical-rl" && cbWritingMode != "vertical-lr";
    }

    /// <summary>
    /// Whether this box is absolutely or fixed positioned with both block insets in a horizontal
    /// containing block, and aligned between them by an <c>align-self</c> other than
    /// <c>normal</c> or <c>stretch</c> (CSS Box Alignment 3 §6.1), which PositionAbsoluteBox does.
    /// <c>anchor-center</c> is left to anchor positioning.
    /// </summary>
    private bool AlignsBetweenBlockInsets()
    {
        if (Position is not (CssConstants.Absolute or CssConstants.Fixed)
            || Top == null || Top == CssConstants.Auto
            || Bottom == null || Bottom == CssConstants.Auto)
        {
            return false;
        }

        string alignSelf = AlignSelf?.Trim().ToLowerInvariant() ?? "auto";
        if (alignSelf is "auto" or "normal" or "stretch" or "anchor-center")
            return false;

        string cbWritingMode = FindPositionedContainingBlock().WritingMode;
        return cbWritingMode != "vertical-rl" && cbWritingMode != "vertical-lr";
    }

    /// <summary>
    /// The width of the containing block an absolutely or fixed positioned box's insets resolve
    /// against: the viewport's, or the padding box's of its positioned containing block.
    /// </summary>
    internal double PositionedContainingBlockWidth()
    {
        if (Position == CssConstants.Fixed && LayoutEnvironment != null)
            return FixedPositioningViewport().Width;

        GetAbsoluteContainingBlockPaddingBox(FindPositionedContainingBlock(), out _, out _, out double width, out _);
        return width;
    }

    // The used border-box block size for §10.6.4 centring: Size.Height once resolved, else derived
    // from an explicit non-percentage height (mirrors the bottom-anchored fixed/abspos fallback).
    // False when the height is auto/percentage and not yet resolved — vertical centring is skipped.
    // Also false for an intrinsic-keyword (fit-content/min-/max-content) height: its content height is
    // not known until layout completes (the pre-layout Size.Height holds only the box chrome), so
    // block-axis centring for such a box is deferred to the CenterOutOfFlowBlockAxis root post-pass,
    // which sees the final height. Centring it here against the chrome-only size would mis-centre it.
    private bool IsDefiniteBorderBoxHeight(out double boxHeight)
    {
        boxHeight = 0;
        if (IsIntrinsicSizingHeightKeyword(Height))
            return false;
        boxHeight = Size.Height;
        if (boxHeight > 0)
            return true;
        if (Height != CssConstants.Auto && !string.IsNullOrEmpty(Height) && !Height.Contains('%'))
        {
            boxHeight = ResolveSpecifiedHeightToBorderBox(ParseUsedLength(Height, 0));
            return boxHeight > 0;
        }
        return false;
    }

    private void PositionAbsoluteBox()
    {
        // A fixed box is placed the same way and needs the same second look: its `right`/`bottom`
        // are resolved against its own used width and height, and both are still zero when it is
        // first positioned. The earlier pass recovers a height from an explicit, non-percentage
        // `height` and from nothing else, so a fixed box sized by its content and anchored with
        // `bottom` was left anchored by its *top* edge to the viewport's bottom — off by its own
        // height, which in a paged render puts it at the top of the next page. WPT's
        // `css-page/fixedpos-001-print` and its neighbours are written on `bottom: 0` with no
        // height at all. Only the containing block differs: the viewport, not an ancestor.
        if (Position is CssConstants.Absolute or CssConstants.Fixed)
        {
            bool hasLeft = Left != null && Left != CssConstants.Auto;
            bool hasRight = Right != null && Right != CssConstants.Auto;
            bool hasTop = Top != null && Top != CssConstants.Auto;
            bool hasBottom = Bottom != null && Bottom != CssConstants.Auto;

            // The box was put at its static position as wide as it was then, and a table, for one, has
            // another width now. A flex container puts its children in their places itself, by their
            // align-self in a column (OutOfFlowFlexChildLeft), and their justify-self says nothing (CSS
            // Flexbox §4.1).
            if (!hasLeft && !hasRight && ParentBox is { } parent && !parent.IsFlexContainer())
            {
                double dx = StaticPositionLeft() - Location.X;

                if (Math.Abs(dx) > 0.01)
                    OffsetLeft(dx);
            }

            AlignInItsGridAreaHeight();

            // The table algorithm has settled a table's width and its height since it was placed, and its auto
            // margins take what those leave.
            bool isTableBetweenInsets = hasLeft && hasRight && IsTable;
            bool isTableBetweenBlockInsets = hasTop && hasBottom && IsTable;

            if ((!hasLeft && hasRight) || (!hasTop && hasBottom) || isTableBetweenInsets || isTableBetweenBlockInsets)
            {
                double cbPadLeft, cbPadTop, cbPadWidth, cbPadHeight;
                if (Position == CssConstants.Fixed)
                {
                    var viewport = FixedPositioningViewport();
                    (cbPadLeft, cbPadTop) = (viewport.X, viewport.Y);
                    (cbPadWidth, cbPadHeight) = (viewport.Width, viewport.Height);
                }
                else
                {
                    var cb = FindPositionedContainingBlock();
                    GetAbsoluteContainingBlockPaddingBox(cb, out cbPadLeft, out cbPadTop, out cbPadWidth, out cbPadHeight);
                }

                float newX = Location.X;
                float newY = Location.Y;

                if (isTableBetweenInsets)
                    SolveSideMarginsBetweenInsets(cbPadWidth, Size.Width);

                if (isTableBetweenInsets || (!hasLeft && hasRight))
                    newX = (float)LeftByInsets(cbPadLeft, cbPadWidth, Size.Width);

                if (!hasTop && hasBottom)
                {
                    double boxHeight = ActualBottom - Location.Y;

                    if (boxHeight <= 0)
                        boxHeight = Size.Height;

                    double cssBottom = ParseUsedLength(Bottom, cbPadHeight);
                    newY = (float)(cbPadTop + cbPadHeight - cssBottom - ActualMarginBottom - boxHeight);
                }
                else if (isTableBetweenBlockInsets)
                {
                    // One with vertical text is still to be turned, and its width is its height until then.
                    double boxHeight = WillBeVerticalTransposed() ? Size.Width : Size.Height;
                    newY = (float)(cbPadTop + ParseUsedLength(Top, cbPadHeight) + TopMarginBetweenInsets(cbPadHeight, boxHeight));
                }

                float deltaX = newX - Location.X;
                float deltaY = newY - Location.Y;

                if (deltaX != 0)
                    OffsetLeft(deltaX);

                if (deltaY != 0)
                {
                    // OffsetTop already shifts Location.Y, and ActualBottom is a
                    // derived value (ActualBottom => Location.Y + Size.Height), so the
                    // box's bottom edge follows the move automatically.  A further
                    // "ActualBottom += deltaY" would double-apply the shift — its
                    // setter writes Size.Height = ActualBottom - Location.Y, growing
                    // (or, as here for a bottom-anchored full-height abspos box,
                    // collapsing) the height by deltaY.  Mirror the horizontal branch
                    // above, which offsets without touching ActualRight.
                    OffsetTop(deltaY);
                }
            }

            // CSS Box Alignment Level 3 §6.1: Post-layout self-alignment for
            // absolutely positioned elements.  After children are laid out,
            // shrink the box to fit-content size and align within the IMCB.
            // This must run after child layout so content dimensions are known.
            string jsPost = JustifySelf?.Trim().ToLowerInvariant() ?? "auto";
            bool jsPostNonDefault = jsPost != "auto" && jsPost != "normal" && jsPost != "stretch";
            string asPost = AlignSelf?.Trim().ToLowerInvariant() ?? "auto";

            // A table that says it stretches is that tall by now, or taller by its rows, and starts at the top then.
            if (isTableBetweenBlockInsets && asPost == "stretch")
                asPost = "start";

            bool asPostNonDefault = asPost != "auto" && asPost != "normal" && asPost != "stretch";

            if (jsPostNonDefault || asPostNonDefault)
            {
                var cb = FindPositionedContainingBlock();
                double cbPadLeft, cbPadTop, cbPadWidth, cbPadHeight;

                // A fixed box is aligned in the viewport, its containing block, as it is placed
                // above: it was aligned in its nearest positioned ancestor's padding box.
                if (Position == CssConstants.Fixed)
                {
                    var viewport = FixedPositioningViewport();
                    (cbPadLeft, cbPadTop) = (viewport.X, viewport.Y);
                    (cbPadWidth, cbPadHeight) = (viewport.Width, viewport.Height);
                }
                else
                {
                    GetAbsoluteContainingBlockPaddingBox(cb, out cbPadLeft, out cbPadTop, out cbPadWidth, out cbPadHeight);
                }

                // A box that is larger than what it is aligned in is kept in its containing block. One between
                // the lines of a grid is kept in the grid's padding box, which can be larger than its area.
                var (keepLeft, keepTop, keepWidth, keepHeight) = (cbPadLeft, cbPadTop, cbPadWidth, cbPadHeight);

                if (AbsposGridLines is not null)
                    GetPaddingBoxAsContainingBlock(cb, out keepLeft, out keepTop, out keepWidth, out keepHeight);

                bool hasL = Left != null && Left != CssConstants.Auto;
                bool hasR = Right != null && Right != CssConstants.Auto;
                bool hasT = Top != null && Top != CssConstants.Auto;
                bool hasB = Bottom != null && Bottom != CssConstants.Auto;

                // CSS Writing Modes Level 4: the containing block's writing mode
                // determines which physical axis corresponds to justify-self (inline)
                // and align-self (block).
                bool cbVertical = cb.WritingMode == "vertical-rl" || cb.WritingMode == "vertical-lr";

                float newX = Location.X, newY = Location.Y;

                // When align-self resolves the block axis to a non-stretch value,
                // the box uses its content (shrink-to-fit) block size rather than
                // the stretched inset size; record the resolved border-box height
                // so the apply step can shrink it (mirrors how the inline branch
                // sets Size.Width).  Null = leave the block size untouched.
                double? alignBlockBorderBoxHeight = null;

                // justify-self controls the inline axis:
                //   horizontal-tb → horizontal (L/R insets; with neither, the
                //     box is aligned at its static position already)
                //   vertical-rl/lr → vertical (T/B insets)
                if (jsPostNonDefault)
                {
                    if (!cbVertical && hasL && hasR)
                    {
                        double cssLeft = ParseUsedLength(Left, cbPadWidth);
                        double cssRight = ParseUsedLength(Right, cbPadWidth);
                        double imcbLeft = cbPadLeft + cssLeft;
                        double imcbWidth = cbPadWidth - cssLeft - cssRight;

                        // ResolveBlockUsedWidth sized a box with an auto width as fit-content between
                        // the insets already (AlignsBetweenInlineInsets); measuring it again from its
                        // children's right edges would miss its text, and count its positioned children.
                        double boxWidth = (Width == CssConstants.Auto || string.IsNullOrEmpty(Width)) && AlignsBetweenInlineInsets()
                            ? Size.Width
                            : GetShrinkToFitWidth();
                        Size = new SizeF((float)boxWidth, Size.Height);

                        // For a box the vertical-flow rotation will transpose, the
                        // alignment runs on the CB's inline (horizontal) axis but
                        // the item's PHYSICAL width is its logical HEIGHT (the
                        // rotation swaps them). Align with the physical extent so
                        // an overflowing vrl item (laid out with a small logical
                        // width) is centered/clamped by its true width.
                        //
                        // What is aligned is the margin box: with `margin-left: 40px`, a centred 8px
                        // box was 286px in, where browsers put it 266px in.
                        double alignWidth = (WillBeVerticalTransposed()
                            ? GetShrinkToFitHeight() : boxWidth) + ActualMarginLeft + ActualMarginRight;

                        // Inline-axis start edge follows the CB's direction (start/end);
                        // self-start/self-end follow the ITEM's start in this horizontal
                        // axis — its inline axis when horizontal-tb (right under rtl), or
                        // its block axis when vertical (vertical-rl starts on the right).
                        bool startIsLow = cb.Direction != "rtl";
                        bool itemStartIsHigh = StartsAtRight;

                        double dx = ResolveAbsposSelfAlignment(
                            jsPost, imcbLeft, imcbWidth, keepLeft, keepWidth,
                            alignWidth, isRtl: !startIsLow, startIsLow,
                            selfStartIsHigh: itemStartIsHigh);

                        newX = (float)(imcbLeft + dx + ActualMarginLeft);
                    }
                    else if (cbVertical && hasT && hasB)
                    {
                        double cssTop = ParseUsedLength(Top, cbPadHeight);
                        double cssBottom = ParseUsedLength(Bottom, cbPadHeight);
                        double imcbTop = cbPadTop + cssTop;
                        double imcbHeight = cbPadHeight - cssTop - cssBottom;

                        double boxHeight = GetShrinkToFitHeight();

                        // Non-stretch justify-self on the vertical inline axis →
                        // the box uses its content (shrink-to-fit) height, not the
                        // top-to-bottom inset-stretched height. Record it so the
                        // shared apply step restores the height after the offset
                        // (mirrors the width un-stretch in the !cbVertical inline
                        // branch and the height un-stretch in the align-self
                        // block-axis branch). Without this the box stays stretched
                        // to the IMCB height and renders as a tall bar.
                        alignBlockBorderBoxHeight = boxHeight;

                        // Inline axis is vertical here; its start runs top→bottom
                        // unless the CB's direction is rtl. start/end follow the CB's
                        // inline direction (so the flip is !startIsLow, mirroring the
                        // align-self block-axis branch); self-start/self-end follow the
                        // ITEM's inline direction — for a vertical-wm item the vertical
                        // axis is its inline axis (start at the bottom under rtl), while
                        // for a horizontal-tb item it is the block axis (start at top).
                        bool startIsLow = cb.Direction != "rtl";
                        bool itemStartIsHigh =
                            (WritingMode == "vertical-lr" || WritingMode == "vertical-rl")
                            && Direction == "rtl";

                        double dy = ResolveAbsposSelfAlignment(
                            jsPost, imcbTop, imcbHeight, cbPadTop, cbPadHeight,
                            boxHeight, isRtl: !startIsLow, startIsLow,
                            selfStartIsHigh: itemStartIsHigh);

                        newY = (float)(imcbTop + dy + ActualMarginTop);
                    }
                }
                else if (cbVertical && !hasT && !hasB && cb.Direction == "rtl")
                {
                    // vertical-rl/lr container: the inline axis is VERTICAL.
                    // justify-self:auto + auto block insets (top/bottom) → the box
                    // rests at its static position: the inline-START edge of the
                    // static-position rectangle. That start follows the inline
                    // direction — for ltr the top (Broiler's default), for rtl the
                    // inline axis is reversed so the start is the BOTTOM. Use the
                    // CB padding box (cbPadTop/cbPadHeight) for the vertical
                    // extent: block-axis sizes resolve bottom-up, so ParentBox's
                    // ActualBottom is not final here, whereas cbPad* carries the
                    // definite-height patch. Without this, abspos items in
                    // vertical-rl+rtl containers render flush-top
                    // (WPT css-align/abspos/*-vrl-rtl-*, issue #1131).
                    double marginBoxHeight = Size.Height + ActualMarginTop + ActualMarginBottom;
                    double dy = ResolveAbsposSelfAlignment(
                        "unsafe start", cbPadTop, cbPadHeight, cbPadTop, cbPadHeight,
                        marginBoxHeight, isRtl: true, startIsLow: false);

                    newY = (float)(cbPadTop + dy + ActualMarginTop);

                    // Preserve the box's own (shrink-to-fit) block size: the apply
                    // step shifts ActualBottom by the same delta as Location, so
                    // record the height to restore it (mirrors the align-self
                    // block-axis un-stretch).
                    alignBlockBorderBoxHeight = Size.Height;
                }

                // align-self controls the block axis:
                //   horizontal-tb → vertical (T/B insets)
                //   vertical-rl/lr → horizontal (L/R insets)
                // The auto margins of a table have taken all that there is to align it in.
                if (asPostNonDefault && !(isTableBetweenBlockInsets && (IsSpecifiedMarginTopAuto || IsSpecifiedMarginBottomAuto)))
                {
                    if (!cbVertical && hasT && hasB)
                    {
                        double imcbTop = cbPadTop + ParseUsedLength(Top, cbPadHeight);
                        double imcbHeight = RoomBetweenBlockInsets(cbPadHeight);

                        // ResolveUsedBlockHeight left a box with an auto height at its content
                        // height already (AlignsBetweenBlockInsets); measuring it again from its
                        // children's bottom edges would miss its lines, and count its positioned
                        // children. The rows of a table have no edges of their own.
                        double boxHeight = (Height == CssConstants.Auto || string.IsNullOrEmpty(Height)) && AlignsBetweenBlockInsets() || IsTable
                            ? ActualBottom - Location.Y
                            : GetShrinkToFitHeight();

                        // Non-stretch align-self → the box is its content height,
                        // not the stretched top-to-bottom inset height.
                        alignBlockBorderBoxHeight = boxHeight;

                        // For a box the vertical-flow rotation will transpose, the
                        // alignment runs on the CB's block (vertical) axis but the
                        // item's PHYSICAL height is its logical WIDTH (the rotation
                        // swaps them); align with the physical extent.
                        //
                        // What is aligned is the margin box: with `margin-top: 20px`, a centred
                        // 20px box was 60px down a 100px containing block, where browsers put it
                        // 50px down.
                        double alignHeight = (WillBeVerticalTransposed()
                            ? GetShrinkToFitWidth() : boxHeight) + ActualMarginTop + ActualMarginBottom;

                        // Block-axis start is the top edge for horizontal-tb. self-start/
                        // self-end use the ITEM's start in this vertical axis: its block
                        // axis when horizontal-tb (top), or its inline axis when vertical
                        // (bottom under direction:rtl).
                        bool itemStartIsHigh =
                            (WritingMode == "vertical-lr" || WritingMode == "vertical-rl")
                            && Direction == "rtl";

                        double dy = ResolveAbsposSelfAlignment(
                            asPost, imcbTop, imcbHeight, keepTop, keepHeight,
                            alignHeight, isRtl: false, startIsLow: true,
                            selfStartIsHigh: itemStartIsHigh);

                        newY = (float)(imcbTop + dy + ActualMarginTop);
                    }
                    else if (cbVertical && hasL && hasR)
                    {
                        double cssLeft = ParseUsedLength(Left, cbPadWidth);
                        double cssRight = ParseUsedLength(Right, cbPadWidth);
                        double imcbLeft = cbPadLeft + cssLeft;
                        double imcbWidth = cbPadWidth - cssLeft - cssRight;

                        double boxWidth = GetShrinkToFitWidth();

                        Size = new SizeF((float)boxWidth, Size.Height);

                        // Block-axis start runs L→R for vertical-lr, R→L for
                        // vertical-rl (so the low/left edge is the start only for lr).
                        // align-self acts on the containing block's BLOCK axis, whose
                        // flow is fixed by writing-mode; `direction` (rtl/ltr) is an
                        // inline-axis property and must NOT flip block-axis start/end
                        // (WPT css-align/abspos/align-self-{vlr,vrl}-*). So the start↔end
                        // flip is driven purely by the writing mode: start sits on the
                        // high edge exactly when the block start is not the low edge.
                        bool startIsLow = cb.WritingMode == "vertical-lr";

                        // self-start/self-end use the ITEM's start edge in this
                        // (horizontal) alignment axis: for a vertical-wm item the
                        // horizontal axis is its block axis (vertical-rl starts on the
                        // right/high edge, vertical-lr on the left/low edge); for a
                        // horizontal-tb item it is the inline axis, whose start is the
                        // right/high edge under direction:rtl.
                        bool itemStartIsHigh = StartsAtRight;
                        double dx = ResolveAbsposSelfAlignment(
                            asPost, imcbLeft, imcbWidth, cbPadLeft, cbPadWidth,
                            boxWidth, isRtl: !startIsLow, startIsLow,
                            selfStartIsHigh: itemStartIsHigh);

                        newX = (float)(imcbLeft + dx + ActualMarginLeft);
                    }
                    else if (!cbVertical && !hasT && !hasB && InlineStaticPosition is not { IsAligned: false }
                        && GridOfOutOfFlowChild is null)
                    {
                        // Block insets are auto → the box is at its static
                        // position; align-self aligns it within the
                        // static-position rectangle, which is as tall as the line
                        // the box is on, and otherwise has ZERO block size
                        // at the static position (free space = −margin-box
                        // height), so start keeps the box put while center/end
                        // pull it up by half / all of its height (CSS Position 3
                        // §abspos-alignment). The box keeps its own block size:
                        // record it so the shared apply step's ActualBottom
                        // bookkeeping restores the height after the offset
                        // (otherwise moving up shrinks the box by the delta).
                        alignBlockBorderBoxHeight = Size.Height;

                        double marginBoxStart = Location.Y - ActualMarginTop;
                        double marginBoxHeight = Size.Height + ActualMarginTop + ActualMarginBottom;
                        double rectHeight = InlineStaticPosition?.Height ?? 0;
                        double dy = ResolveAbsposSelfAlignment(
                            "unsafe " + StripSafeUnsafe(asPost),
                            marginBoxStart, rectHeight, marginBoxStart, rectHeight,
                            marginBoxHeight, false, startIsLow: true);

                        newY = (float)(marginBoxStart + dy + ActualMarginTop);
                    }
                }
                else if (cbVertical && !hasL && !hasR
                         && cb.WritingMode == "vertical-rl")
                {
                    // align-self:auto (default) + auto block insets (left/right):
                    // for a vertical-rl container the BLOCK axis is horizontal and
                    // flows right-to-left, so the block-START edge is the RIGHT.
                    // The box rests at that block static position, but Broiler's
                    // base layout placed it flush-left, so flush it right within
                    // the parent content box. (vertical-lr keeps the left edge —
                    // its block start — which is Broiler's default, so no branch
                    // is needed there.) The inline (vertical) axis is handled by
                    // the justify-self branch above. Mirrors the rtl inline-axis
                    // static-position fix (WPT css-align/abspos/justify-self-*-vrl-*,
                    // issue #1131). Widths resolve top-down, so the block's
                    // horizontal extent is reliable here (unlike its vertical one).
                    double rectStart = ContainingBlock.ClientLeft;
                    double rectWidth = ContainingBlock.ClientRight - ContainingBlock.ClientLeft;
                    double marginBoxWidth = Size.Width + ActualMarginLeft + ActualMarginRight;
                    double dx = ResolveAbsposSelfAlignment(
                        "unsafe start", rectStart, rectWidth, rectStart, rectWidth,
                        marginBoxWidth, isRtl: true, startIsLow: false);
                    newX = (float)(rectStart + dx + ActualMarginLeft);
                }

                if (newX != Location.X || newY != Location.Y)
                {
                    float deltaX = newX - Location.X;
                    float deltaY = newY - Location.Y;

                    if (deltaX != 0)
                        OffsetLeft(deltaX);

                    if (deltaY != 0)
                    {
                        OffsetTop(deltaY);
                        ActualBottom += deltaY;
                    }
                }

                // Un-stretch the block axis to the content height for non-stretch
                // align-self.  Runs even when the offset was zero (align-self:start
                // keeps the box at the start edge but still shrinks it), so it is
                // outside the offset guard above.
                if (alignBlockBorderBoxHeight is double abh)
                    ActualBottom = Location.Y + abh;
            }

            MoveToTurnedStaticPosition();
        }
    }

    /// <summary>
    /// CSS Box Alignment §5.4: shift in-flow content vertically for
    /// align-contenton a definite-height block container.
    /// </summary>
    private void ApplyBlockAlignContent()
    {
        // CSS Box Alignment Level 3 §5.4: align-content on block containers
        // shifts the in-flow content vertically when the container has a
        // definite height larger than the content.  Values:
        //   normal/start/baseline/flex-start → no shift (top-aligned)
        //   center                           → center vertically
        //   end/flex-end/last baseline       → bottom-aligned
        //   space-between/space-around/space-evenly → distribute space
        // The "unsafe" and "safe" prefixes are stripped; safe alignment
        // falls back to start when content overflows, but for blocks this
        // is handled implicitly (shift is clamped to ≥ 0).
        if (AlignContent != null && AlignContent != "normal"
            // The definite-track grid pass distributes align-content across its
            // row tracks itself; this block-level shift would double it.
            && !_gridTrackLayoutApplied
            // So does a flex container across its lines (CSS Flexbox §8.4), and a single-line one
            // has nothing for it to move: its line is as tall as the container.
            && Display != "flex"
            // And a table aligns what is in its cells, once they have their heights (AlignContentInItsRow).
            && (IsBlock || Display == CssConstants.ListItem || Display == CssConstants.InlineBlock)
            && Boxes.Count > 0
            && Height != CssConstants.Auto && !string.IsNullOrEmpty(Height))
        {
            double borderBoxHeight = ActualBottom - Location.Y;
            double containerContentHeight = borderBoxHeight
                - ActualPaddingTop - ActualPaddingBottom
                - ActualBorderTopWidth - ActualBorderBottomWidth;

            // Compute the extent of the in-flow content (excluding absolutely
            // positioned and fixed elements).  Per CSS Box Alignment §5.4 the
            // alignment subject is the content's *margin* box, so the leading
            // child's top margin and the trailing child's bottom margin count
            // toward the consumed space — measuring only border boxes would
            // overstate the free space and shift the content too far.
            double contentTop = double.MaxValue;
            double contentBottom = double.MinValue;
            foreach (var child in Boxes)
            {
                if (child.Position == CssConstants.Absolute || child.Position == CssConstants.Fixed)
                    continue;

                if (child.Display == CssConstants.None)
                    continue;

                double childTop = child.OuterTop;
                double childBottom = child.OuterBottom;

                if (childTop < contentTop)
                    contentTop = childTop;

                if (childBottom > contentBottom)
                    contentBottom = childBottom;
            }

            if (contentTop < double.MaxValue && contentBottom > double.MinValue)
            {
                double usedContentHeight = contentBottom - contentTop;
                double freeSpace = containerContentHeight - usedContentHeight;

                // Normalise the align-content value: strip safe/unsafe prefix.
                string ac = AlignContent.Trim();
                bool explicitUnsafe = ac.StartsWith("unsafe ", StringComparison.OrdinalIgnoreCase);
                bool explicitSafe = ac.StartsWith("safe ", StringComparison.OrdinalIgnoreCase);

                if (explicitSafe)
                    ac = ac[5..].Trim();

                else if (explicitUnsafe)
                    ac = ac[7..].Trim();

                // CSS Box Alignment §5.3: when no explicit safe/unsafe keyword
                // is present, the default overflow alignment is "safe".
                bool isSafe = !explicitUnsafe;

                // Only compute shift when there's free space, or when unsafe
                // mode allows shifting even into overflow.
                if (freeSpace > 0.5 || (!isSafe && freeSpace < -0.5))
                {
                    double shift = 0;

                    switch (ac.ToLowerInvariant())
                    {
                        case "center":
                            shift = freeSpace / 2;
                            break;

                        case "end":
                        case "flex-end":
                            shift = freeSpace;
                            break;

                        // baseline / last baseline: with no baseline-sharing group
                        // (each container is independent), both fall back to the
                        // start edge — matching the reference rendering.
                        case "space-between":
                            // Single content group → same as start (no shift).
                            break;

                        case "space-around":
                            shift = freeSpace / 2;
                            break;

                        case "space-evenly":
                            shift = freeSpace / 2;
                            break;

                            // start, flex-start, baseline, normal → no shift.
                    }

                    // Safe alignment: clamp shift to 0 to prevent overflow.
                    if (isSafe && shift < 0)
                        shift = 0;

                    if (Math.Abs(shift) > 0.5)
                    {
                        foreach (var child in Boxes)
                        {
                            if (child.Position == CssConstants.Absolute || child.Position == CssConstants.Fixed)
                                continue;

                            if (child.Display == CssConstants.None)
                                continue;

                            child.OffsetTop(shift);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// CSS Box Alignment §6.1: justify-self on a block-level box — the explicit
    /// safe/unsafepath (incl. vertical containers) and the legacy justify-items
    /// /text-align resolution.
    /// </summary>
    private void ApplyBlockJustifySelf()
    {
        // CSS Box Alignment Level 3 §6.1: justify-self on block-level boxes.
        // When a non-replaced block has an explicit width narrower than its
        // containing block, 'justify-self' shifts the box horizontally within
        // the containing block's content area.  Values:
        //   auto/normal/stretch → default behaviour (no shift)
        //   start/flex-start/self-start/left → left-aligned (no shift in LTR)
        //   end/flex-end/self-end/right → right-aligned
        //   center → centered
        // Floated and absolutely/fixed positioned boxes are unaffected.
        //
        // 'auto' and 'normal' are not literally no-ops — they resolve:
        //   • justify-self:auto → the containing block's 'justify-items'
        //     (CSS Box Alignment §justify-self).
        //   • a still-unresolved 'normal'/'stretch' on a definite-width block →
        //     the parent's legacy 'text-align:-webkit-{left,right,center}' block
        //     alignment, if any (non-standard but widely supported; WPT
        //     css-align/blocks/justify-self-text-align exercises it).
        // A grid aligns an item that it lays out itself in the item's area, and not in the whole grid.
        if (Float == CssConstants.None
            && Position != CssConstants.Absolute && Position != CssConstants.Fixed
            && (IsBlock || Display == CssConstants.ListItem)
            && ParentBox != null
            && !IsLaidOutInItsGridArea)
        {
            // CSS Box Alignment §5.3 + §6.1: an explicit overflow-alignment
            // keyword (safe/unsafe) on a block-level box. Unlike the legacy
            // path below, this handles the containing block's inline axis when
            // it is VERTICAL (writing-mode: vertical-*) — where justify-self
            // shifts the box along Y — and it honours overflow: `safe` clamps
            // to start when the box is larger than the alignment container,
            // while `unsafe` keeps the requested edge (allowing a negative
            // shift past the start edge). The keyword-less path is left
            // untouched below to avoid perturbing existing block layout.
            string rawJs = JustifySelf?.Trim().ToLowerInvariant() ?? "auto";

            if (rawJs.StartsWith("safe ", StringComparison.Ordinal)
                || rawJs.StartsWith("unsafe ", StringComparison.Ordinal))
            {
                bool explicitSafe = rawJs.StartsWith("safe ", StringComparison.Ordinal);
                string alignKw = StripSafeUnsafe(rawJs);

                if (alignKw is "center" or "end" or "flex-end" or "self-end" or "right"
                    or "start" or "flex-start" or "self-start" or "left")
                {
                    // When the box will be rotated by the vertical-flow transform
                    // (WillBeVerticalTransposed), layout is happening in the logical
                    // (horizontal) frame, so justify-self is applied along the
                    // logical inline axis (X) here and the transform rotates it onto
                    // the physical vertical axis. Only when the transform is NOT in
                    // play (prototype disabled) does a vertical container require a
                    // direct physical-Y shift.
                    bool containerVertical = IsVerticalWritingMode(ParentBox.WritingMode)
                        && !WillBeVerticalTransposed();

                    double boxSize = containerVertical
                        ? ActualBottom - Location.Y
                        : ActualRight - Location.X;

                    double marginStart = containerVertical ? ActualMarginTop : ActualMarginLeft;
                    double marginEnd = containerVertical ? ActualMarginBottom : ActualMarginRight;

                    // The vertical inline-axis extent must come from ActualHeight
                    // (the resolved content height), not ClientRectangle.Height:
                    // block-axis geometry resolves bottom-up, so the container's
                    // ActualBottom — and thus ClientRectangle.Height — is still 0
                    // when its in-flow child is being aligned.

                    double containerSize = containerVertical
                        ? ParentBox.ActualHeight
                        : ParentBox.ClientRectangle.Width;

                    double axisFree = containerSize - boxSize - marginStart - marginEnd;

                    // 'safe' falls back to 'start' when the box overflows.
                    if (explicitSafe && axisFree < 0)
                        alignKw = "start";

                    bool selfRtl = Direction == "rtl";
                    bool cbRtl = ParentBox?.Direction == "rtl";
                    double d = alignKw switch
                    {
                        "center" => axisFree / 2,
                        "end" or "flex-end" => cbRtl ? 0 : axisFree,
                        "self-end" => selfRtl ? 0 : axisFree,
                        "right" => axisFree,
                        "start" or "flex-start" => cbRtl ? axisFree : 0,
                        "self-start" => selfRtl ? axisFree : 0,
                        _ => 0, // left
                    };

                    if (Math.Abs(d) > 0.5)
                    {
                        if (containerVertical)
                            OffsetTop(d);
                        else
                            OffsetLeft(d);
                    }
                }

                // The keyword-less legacy path below is a no-op for an explicit
                // safe/unsafe value ("safe end" etc. is not a concrete keyword,
                // so it resolves to null there); fall through so any
                // position:relative offset later in this method still applies.
            }

            string js = JustifySelf?.Trim().ToLowerInvariant() ?? "auto";

            if (js == "auto")
                js = ParentBox!.JustifyItems?.Trim().ToLowerInvariant() ?? "normal";

            if (js is "normal" or "stretch" or "auto" or "legacy")
            {
                js = (ParentBox!.TextAlign?.Trim().ToLowerInvariant()) switch
                {
                    "-webkit-right" => "right",
                    "-webkit-center" => "center",
                    "-webkit-left" => "left",
                    _ => js,
                };
            }

            // Only a concrete edge/center alignment actually moves the box;
            // normal/stretch/baseline leave it at its in-flow position.
            if (js is not ("center" or "end" or "flex-end" or "self-end" or "right"
                or "start" or "flex-start" or "self-start" or "left"))
                js = null!;

            double boxWidth = ActualRight - Location.X;
            double containerWidth = ParentBox!.ClientRectangle.Width;

            // Free space is what remains AFTER the box's own margins. Auto margins
            // are resolved during block layout (e.g. margin:auto centres the box by
            // splitting the free space), so they leave nothing here — which makes
            // 'justify-self' a no-op, per CSS Box Alignment §justify-abspos ("auto
            // margins make justify-self have no effect"). Accounting for margins
            // also keeps explicit-margin boxes aligned to the correct edge.
            double freeSpace = containerWidth - boxWidth
                - ActualMarginLeft - ActualMarginRight;

            if (js != null && freeSpace > 0.5)
            {
                // CSS Box Alignment §6.1: 'start'/'end' use the containing
                // block's writing direction; 'self-start'/'self-end' use the
                // element's own writing direction.
                bool isElementRtl = Direction == "rtl";
                bool isContainerRtl = ParentBox?.Direction == "rtl";

                double dx = 0;

                switch (js)
                {
                    case "center":
                        dx = freeSpace / 2;
                        break;

                    case "end":
                    case "flex-end":
                        dx = isContainerRtl ? 0 : freeSpace;
                        break;

                    case "self-end":
                        dx = isElementRtl ? 0 : freeSpace;
                        break;

                    case "right":
                        dx = freeSpace;
                        break;

                    case "start":
                    case "flex-start":
                        dx = isContainerRtl ? freeSpace : 0;
                        break;

                    case "self-start":
                        dx = isElementRtl ? freeSpace : 0;
                        break;

                    case "left":
                        dx = 0;
                        break;
                }

                if (dx > 0.5)
                    OffsetLeft(dx);
            }
        }
    }

    /// <summary>
    /// CSS2.1 §9.4.3: apply the visual position:relative offset after layout
    /// (doesnot affect flow).
    /// </summary>
    /// <summary>
    /// Applies <c>position: relative</c> offsets to the inline-level boxes inside this container's
    /// line boxes — the ones <see cref="PerformLayout"/> never sees.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="OffsetLeft(double)"/> carries a shift into the box's own words, its line-box rectangles
    /// and its descendants, so a relative box nested inside another moves by both — which is what
    /// compounding offsets means, and it comes out the same whichever end of the chain is offset
    /// first, translations being additive. Each box's own offset is applied exactly once, because
    /// only the box that declares one is ever offset.
    /// </para>
    /// <para>
    /// Only <c>display: inline</c>, and the walk stops at everything else. A block-level box, a
    /// float, and an <c>inline-block</c> (or <c>inline-flex</c>/<c>inline-grid</c>) all get their
    /// own <see cref="PerformLayout"/> and apply their own offset there — an inline-block is
    /// inline-<em>level</em> but is laid out as a block, so including it applied the offset twice
    /// and moved it by double: <c>CSS2/margin-padding-clear/margin-collapse-001</c>'s reference
    /// stacks two <c>position: relative</c> inline-blocks and is what caught it. Such a box still
    /// moves with a relative <em>ancestor</em>, because <see cref="OffsetLeft(double)"/> carries the
    /// ancestor's shift into every descendant regardless of display.
    /// </para>
    /// <para>
    /// <b>Horizontal containers only.</b> <c>left</c> and <c>top</c> are physical, but a vertical
    /// container's words are positioned in the engine's rotated space, so the offset would arrive
    /// turned a quarter turn: measured on <c>vertical-rl</c>, a <c>left: 60px; top: 30px</c> came
    /// out as a visual <c>(-30, +60)</c>, and on <c>vertical-lr</c> as <c>(+30, +60)</c>. Applying
    /// it there needs that mapping per writing mode — including the two <c>sideways-*</c> modes,
    /// which this has not measured — so a vertical container is left alone rather than moved
    /// wrongly. It is what happened before this existed, and
    /// <c>css-writing-modes/vrl-inline-paint-invalidation</c> is the pair that says so.
    /// </para>
    /// </remarks>
    private void OffsetRelativeInlineDescendants()
    {
        foreach (CssBox child in Boxes)
        {
            if (child.Display != CssConstants.Inline || child.Float != CssConstants.None
                || child.Position is CssConstants.Absolute or CssConstants.Fixed)
            {
                continue;
            }

            child.OffsetRelativeInlineDescendants();
            child.ApplyRelativePositionOffset();
        }
    }

    private void ApplyRelativePositionOffset()
    {
        // Apply position:relative offset after layout (visual only, does not affect flow)
        var (dx, dy) = RelativePositionOffset();
        MoveByRelativeOffset(dx, dy);
    }

    /// <summary>
    /// How far <c>position: relative</c> shifts this box from where layout places it, across and
    /// down; nothing for a box not positioned relatively.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A percentage <c>left</c> or <c>right</c> refers to the width of the containing block, and a
    /// percentage <c>top</c> or <c>bottom</c> to its height (CSS2.1 §9.3.2), its content box's. They
    /// referred to this box's own size, so an image four times as wide as the box it is clipped to,
    /// shifted by <c>left: -100%</c> to show its second column, moved by its whole width and showed
    /// nothing: reCAPTCHA's image challenge draws each of its tiles that way, and only the first,
    /// which is not shifted, was drawn.
    /// </para>
    /// <para>
    /// A percentage <c>top</c> or <c>bottom</c> whose containing block's height depends on its content
    /// is <c>auto</c>, as Chromium resolves it (<see cref="RelativeInsetPercentageResolvesToAuto"/>).
    /// Measured in Chromium: <c>left: 50%</c> in a 200px-wide containing block moves the box 100px,
    /// <c>top: 50%</c> in a 100px-tall one 50px, and in one of <c>auto</c> height not at all.
    /// </para>
    /// </remarks>
    internal (double X, double Y) RelativePositionOffset()
    {
        // CSS2.1 §9.4.3: For relative positioning, 'left'/'right' and
        // 'top'/'bottom' form constraint pairs.  When 'top' is auto and
        // 'bottom' is not, dy = -bottom.  When both are non-auto, 'bottom'
        // is ignored (in LTR).  Same logic applies to left/right.
        if (Position != CssConstants.Relative)
            return (0, 0);

        double dx = 0, dy = 0;

        bool hasLeft = Left != null && Left != CssConstants.Auto;
        bool hasRight = Right != null && Right != CssConstants.Auto;
        bool hasTop = Top != null && Top != CssConstants.Auto;
        bool hasBottom = Bottom != null && Bottom != CssConstants.Auto;

        var horizontal = hasLeft ? Left : hasRight ? Right : null;
        if (horizontal is not null)
        {
            var offset = ParseUsedLength(horizontal, RelativeOffsetPercentageWidth());
            dx = hasLeft ? offset : -offset;
        }

        var vertical = hasTop ? Top : hasBottom ? Bottom : null;
        if (vertical is not null && !RelativeInsetPercentageResolvesToAuto(vertical))
        {
            var offset = ParseUsedLength(vertical, PercentageHeightContainingBlockHeight());
            dy = hasTop ? offset : -offset;
        }

        return (dx, dy);
    }

    /// <summary>
    /// The width a percentage <c>left</c> or <c>right</c> of this relatively positioned box refers to:
    /// its containing block's content width, as for a percentage margin
    /// (<see cref="TryGetPercentageBasisWidth"/>), or, for the root and the parts of a table, which
    /// that leaves to their own passes, the initial containing block's or the containing block's.
    /// </summary>
    private double RelativeOffsetPercentageWidth()
    {
        if (TryGetPercentageBasisWidth(out var width))
            return width;

        if (ParentBox == null)
            return LayoutEnvironment?.ViewportSize.Width ?? Size.Width;

        var cb = ContainingBlock;
        return Math.Max(0, cb.Size.Width
            - cb.ActualBorderLeftWidth - cb.ActualBorderRightWidth
            - cb.ActualPaddingLeft - cb.ActualPaddingRight);
    }

    /// <summary>
    /// Whether <paramref name="inset"/>, this relatively positioned box's <c>top</c> or <c>bottom</c>,
    /// is a percentage that is <c>auto</c> because its containing block's height depends on its
    /// content: Chromium's reading, after the rule CSS2.1 §10.5 gives a percentage height, and the
    /// same conditions <see cref="HeightPercentageResolvesToAuto"/> tests for one.
    /// </summary>
    private bool RelativeInsetPercentageResolvesToAuto(string inset)
    {
        if (!inset.Contains('%'))
            return false;

        var cb = PercentageHeightContainingBlock;
        if (cb?.ParentBox == null || cb.HasDefiniteAspectRatioBlockHeight() || cb.TryGetInsetDerivedContentHeight(out _))
            return false;

        return cb.HasIndefiniteHeight;
    }
}
