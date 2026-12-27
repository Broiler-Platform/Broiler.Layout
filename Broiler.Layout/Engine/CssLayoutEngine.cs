using Broiler.CSS;
using Broiler.Graphics.Text;
using Broiler.Layout.Diagnostics;
using System;
using System.Collections.Generic;
using System.Drawing;


namespace Broiler.Layout.Engine;

internal static class CssLayoutEngine
{
    /// <summary>
    /// Returns true when <paramref name="box"/> or any of its ancestors
    /// (up to but not including <paramref name="stop"/>) has
    /// <c>position:absolute</c> or <c>position:fixed</c>.
    /// </summary>
    internal static bool IsInAbsposSubtree(CssBox? box, CssBox? stop)
    {
        for (var b = box; b != null && b != stop; b = b.ParentBox)
        {
            if (b.Position == CssConstants.Absolute || b.Position == CssConstants.Fixed)
                return true;
        }

        return false;
    }

    /// <summary>How far below the baseline the glyph area of a font reaches.</summary>
    private static double DescentOf(ILayoutFont font) => font.Height - font.Ascent;

    /// <summary>
    /// How far past the end of a line content may reach and still be taken to fit, in pixels. A box
    /// sized to its content keeps its width as a float, which can come out a millionth of a pixel
    /// short of the sum of what it was sized around, and the last word then broke onto a line of its
    /// own: "Submit now" in a 13.33px button, float or inline-block was two lines. A thousandth of a
    /// pixel is far below anything that shows.
    /// </summary>
    internal const double FitTolerance = 1e-3;

    /// <summary>
    /// Resolves a replaced element's specified width/height to a definite pixel
    /// length when it is neither <c>auto</c>, a percentage, nor an intrinsic-size
    /// keyword. Unlike a raw <see cref="CssLength"/> pixel check this resolves
    /// font- and viewport-relative units (em/rem, vw/vh, …) through the length
    /// parser, so e.g. <c>block-size: 55vw</c> sizes an image. Percentages are
    /// excluded here because they resolve against the containing block, which the
    /// caller handles separately.
    /// </summary>
    internal static bool TryResolveDefiniteImageLength(CssBox box, string value, out double px)
    {
        px = 0;

        if (string.IsNullOrWhiteSpace(value))
            return false;

        string t = value.Trim();

        // Only a numeric length or a math function is a definite tag size. Reject
        // every keyword size — auto, none, min/max/fit-content, stretch,
        // fill-available, … — which resolves against layout, not to a fixed px
        // value here (and a percentage, which the caller resolves against the
        // containing block). A numeric length always begins with a digit, sign,
        // or decimal point.
        char c0 = t[0];
        bool looksNumeric = char.IsDigit(c0) || c0 == '+' || c0 == '-' || c0 == '.';
        bool isFunction = t.EndsWith(')') && CssLengthParser.IsValidLength(t);

        if (!(looksNumeric || isFunction) || t.Contains('%'))
            return false;

        double v = box.ParseUsedWidth(t, 0);

        // A calculation that comes out below 0 counts as 0 (CSS Values 4 §10.12).
        if (isFunction)
            v = Math.Max(0, v);

        if (double.IsNaN(v) || double.IsInfinity(v) || v < 0)
            return false;

        px = v;

        return true;
    }

    /// <summary>
    /// Whether the block-size basis a percentage on <paramref name="box"/> would resolve against
    /// lies beyond a grid area — in which case there is no basis to use here.
    /// </summary>
    /// <remarks>
    /// A grid item's block size comes from the track that holds it, and its descendants' percentage
    /// heights resolve against that grid area. Broiler does not model a grid area as a containing
    /// block, so the basis walk goes straight past the grid to the next ancestor that states a
    /// height — which is a different, usually larger, number. An `img { height: 100% }` in a `1fr`
    /// row of a 200px grid would resolve to 200 rather than to the row's 100
    /// (css-grid/replaced-element-percentage-height-in-grid-nested-in-flex-001). Declining leaves
    /// the image at its natural size, which is what it had before any of this resolved at all.
    /// </remarks>
    private static bool PercentageBlockBasisCrossesAGridArea(CssBox box)
    {
        // An image that is an item itself knows its area.
        if (box.HeightOfAreaAroundThisImage is not null)
            return false;

        for (var cb = box.FirstBlockForPercentageHeights; cb?.ParentBox != null; cb = cb.ContainingBlock)
        {
            bool heightIsAuto = cb.HasAutoHeight;

            // A stated, non-percentage height is the basis the walk would stop at, so nothing
            // beyond it matters. So is one that an aspect ratio gives the box.
            if (!heightIsAuto && !cb.Height.Contains('%') || cb.HasDefiniteAspectRatioBlockHeight())
                return false;

            if (cb.ParentBox.Display is "grid" or "inline-grid")
                return true;
        }

        return false;
    }

    /// <summary>
    /// Measures an image as it is laid out. A percentage of its width refers to its containing block's, also where that
    /// is 0.
    /// </summary>
    public static void MeasureImageSize(ILayoutEnvironment g, CssRectImage imageWord)
    {
        ArgumentNullException.ThrowIfNull(imageWord);
        ArgumentNullException.ThrowIfNull(imageWord.OwnerBox);

        var box = imageWord.OwnerBox;
        var (width, height) = ImageContentSize(g, imageWord, box.WidthBasis(), box.LimitBasisWidth());

        imageWord.Width = width;
        imageWord.Height = height + box.ActualBorderBottomWidth + box.ActualBorderTopWidth + box.ActualPaddingTop + box.ActualPaddingBottom;
    }

    /// <summary>The size of the content box of an image (CSS 2.1 §10.3.2, §10.4, §10.6.2).</summary>
    /// <param name="widthBasis">What a percentage in its <c>width</c> refers to, or <see cref="double.NaN"/> while that is
    /// measured by its content: then the width is <c>auto</c> (CSS Sizing 3 §5.2.1).</param>
    /// <param name="limitBasis">What one in its <c>min-width</c> or <c>max-width</c> refers to, or
    /// <see cref="double.NaN"/>, and then they are not there. Null is for <see cref="CssBox.ResolveInlineSizeBounds"/> to
    /// find out.</param>
    internal static (double Width, double Height) ImageContentSize(
        ILayoutEnvironment g, CssRectImage imageWord, double widthBasis, double? limitBasis)
    {
        var box = imageWord.OwnerBox;
        double width, height;

        // Phase 2b: replaced-element intrinsics come from the layout environment
        // rather than reading RImage members directly (see roadmap §4).
        ImageIntrinsics? image = imageWord.Image is { } handle ? g.GetImageIntrinsics(handle) : null;

        // HTML §4.8.4.3: a `srcset` candidate states the density it is meant to be shown at, and the
        // element's natural size is the decoded bitmap divided by it — a `2x` candidate is laid out
        // at half the pixels it decodes to, and a `100w` candidate in a `sizes="400px"` slot at four
        // times them. `PixelDensity` is 1 for every image that did not come from a candidate list,
        // which leaves this arithmetic an identity for them. An infinite density (a candidate
        // selected against a zero-width slot) gives the zero-sized image the spec asks for.
        //
        // The zoom counts against the density: browsers zoom a natural size as they do a length.
        double zoom = box.EffectiveZoom;
        double density = imageWord.PixelDensity / zoom;
        image = ApplyPixelDensity(image, density);

        // CSS Containment 2 §3.2: a size-contained replaced element "must be treated as having no
        // natural dimensions and no natural aspect ratio". Dropping the decoded bitmap here is the
        // whole of that: the auto branches below fall to the contained stand-ins, and `usedRatio`
        // has nothing left to derive one axis from the other with. An author's own `width`,
        // `height` or `aspect-ratio` still applies — containment hides the contents, not the box's
        // own declarations.
        bool sizeContained = box.AppliesSizeContainment;

        if (sizeContained)
            image = null;

        // A specified, non-percentage size counts as a "tag" size — but resolve it
        // through the length parser rather than only accepting raw pixels, so
        // font- and viewport-relative units (em/rem, vw/vh, …) that map onto an
        // image's width/height (including the logical block-size/inline-size, e.g.
        // `block-size: 55vw`) size the image instead of silently falling through to
        // its intrinsic size. (WPT css-grid/nested-grid-item-block-size-001.)
        bool hasImageTagWidth = TryResolveDefiniteImageLength(box, box.Width, out double tagWidthPx);
        bool hasImageTagHeight = TryResolveDefiniteImageLength(box, box.Height, out double tagHeightPx);

        // The size measured here is the content box's, and a length is the border box's under
        // `box-sizing: border-box`, as a percentage is (see TryResolveSpecifiedReplacedContentWidth). It was
        // taken for the content box's: with `width: 100px; height: 50px; padding: 10px`, an image was 120px by
        // 70px, where browsers make it 100px by 50px.
        tagWidthPx = box.ResolveSpecifiedWidthToContentBox(tagWidthPx);
        tagHeightPx = box.ResolveSpecifiedHeightToContentBox(tagHeightPx);

        // A percentage width is a stated width too — resolved against the containing block rather
        // than read off the declaration, which is the only reason it is not a "tag" width here.
        // The aspect-ratio pass below must not treat it as `auto` and derive it back from the
        // height, or `<img width="100%" height="50">` comes out 50px wide.
        bool hasStatedWidth = hasImageTagWidth;

        if (hasImageTagWidth)
        {
            width = tagWidthPx;
        }
        else
        {
            // A percentage, a function of one, as `calc(100% - 20px)`, or a `stretch` width, which
            // the definite-length resolver above deliberately rejects.
            if (CssBox.IsPercentageWidth(box.Width)
                && box.TryResolveSpecifiedReplacedContentWidth(widthBasis, out double percentageWidthPx))
            {
                width = percentageWidthPx;

                // CSS 2.1 §10.4 uses the intrinsic ratio to fill in a dimension that is `auto`, not
                // to overrule one the author stated — and a percentage width is no different from a
                // length one in that. Treating it as auto made `<img width="100%" height="50">`
                // come out as tall as it was wide. That is the shape CSS2's own reference files use,
                // so the cost landed on the reference side of 85 reftests in css/CSS2/backgrounds
                // alone.
                hasStatedWidth = true;
            }
            else if (image != null)
            {
                width = imageWord.ImageRectangle == RectangleF.Empty
                    ? image.Value.Width
                    : imageWord.ImageRectangle.Width / density;

                // CSS2.1 §10.3.2: when width is auto the used value is the
                // intrinsic width.  Do NOT clamp to the containing block —
                // inline replaced elements are allowed to overflow their
                // container.  Authors use max-width:100% to opt into clamping.
            }
            else if (sizeContained)
            {
                width = box.ContainedIntrinsicContentWidth;
            }
            else
            {
                width = hasImageTagHeight ? tagHeightPx / 1.14f : 20 * zoom;
            }
        }

        // A percentage height is a stated height too, on exactly the footing the percentage *width*
        // branch above puts one: it resolves against the nearest ancestor that states a definite
        // block size, and the ratio then carries it to the inline axis. Nothing resolved it — the
        // definite-length resolver rejects percentages by design — so `img { height: 100% }` kept
        // its bitmap's height, and with it its bitmap's width. Every box sized from that image's
        // intrinsic contribution then came out the bitmap's width: a `float` around a 200x200 image
        // asked to be 100px tall is 100px wide, not 200 (css-sizing/intrinsic-percent-replaced-*,
        // 40 of its 45 tests, and the shrink-to-fit half of the same rule in css-flexbox).
        double percentHeightPx = 0;
        bool hasPercentageHeight =
            !hasImageTagHeight
            && box.Height is { Length: > 0 } blockSize
            && blockSize.Contains('%')
            && !PercentageBlockBasisCrossesAGridArea(box)
            && box.TryResolveSpecifiedReplacedContentHeight(out percentHeightPx);

        bool hasStatedHeight = hasImageTagHeight || hasPercentageHeight;

        if (hasImageTagHeight)
        {
            height = tagHeightPx;
        }
        else if (hasPercentageHeight)
        {
            height = percentHeightPx;
        }
        else if (image != null)
        {
            height = imageWord.ImageRectangle == RectangleF.Empty
                ? image.Value.Height
                : imageWord.ImageRectangle.Height / density;
        }
        else if (sizeContained)
        {
            height = box.ContainedIntrinsicContentHeight;
        }
        else
        {
            height = width > 0 ? width * 1.14f : 22.8f * zoom;
        }

        // CSS Sizing 4 §4: an explicit `aspect-ratio` on a replaced element with a
        // natural aspect ratio overrides that natural ratio for computing the
        // dimension left `auto`. Derive the missing side from the specified one
        // through the CSS ratio (width/height); fall back to the intrinsic image
        // ratio when no `aspect-ratio` is declared. (WPT css-grid/
        // nested-grid-item-block-size-001: `aspect-ratio: 2/1` + `block-size: 55vw`.)
        bool hasCssAspectRatio =
            CssBox.TryParseAspectRatio(box.AspectRatio, out double cssAspectRatio)
            && cssAspectRatio > 0;

        // The ratio the box is sized by: the author's preferred one when declared, otherwise the
        // image's natural one. Zero when the box has neither, which leaves the two axes independent.
        // HTML §14.4: a size-contained replaced element has no natural ratio left, but the UA
        // stylesheet's `aspect-ratio: attr(width) / attr(height)` is a declaration and survives —
        // so `<img width=60 height=60 style="width: 100px; height: auto; contain: size">` is still
        // square (WPT css-contain/contain-size-replaced-007, whose assert says exactly that).
        double usedRatio = hasCssAspectRatio
            ? cssAspectRatio
            : image is { HasIntrinsicRatio: true, Height: > 0 } natural ? natural.Width / natural.Height
            : sizeContained && box.TryGetContainedPresentationalRatio(out double attributeRatio)
                ? attributeRatio
                : 0;

        // If only the width was stated, the ratio fills in the height, and vice versa. Then, CSS2.1
        // §10.4/§10.7: apply the min/max constraints to the tentative size settled above.
        // The two axes are coupled through the ratio, so this cannot be four independent clamps —
        // see ReplacedBoxSizing for the table §10.4 resolves a double violation with.
        // They are the border box's under `box-sizing: border-box`, and the size is the content box's.
        var (naturalWidth, naturalHeight) = sizeContained ? (box.ContainedIntrinsicContentWidth, box.ContainedIntrinsicContentHeight)
            : image is not { } bitmap ? (width, height)
            : imageWord.ImageRectangle == RectangleF.Empty ? (bitmap.Width, bitmap.Height)
            : (imageWord.ImageRectangle.Width / density, imageWord.ImageRectangle.Height / density);
        var edgesInRatio = hasCssAspectRatio ? box.EdgesInDeclaredRatio() : default;
        var widthBounds = box.ResolveReplacedWidthBounds(
            widthIsAuto: !hasStatedWidth, naturalWidth, usedRatio, edgesInRatio, limitBasis);

        ReplacedBoxSizing.Resolve(
            ref width, ref height,
            widthIsAuto: !hasStatedWidth, heightIsAuto: !hasStatedHeight, usedRatio, edgesInRatio,
            widthBounds, box.ResolveReplacedHeightBounds(width, naturalHeight, usedRatio, edgesInRatio, widthBounds));

        return (width, height);
    }

    /// <summary>
    /// The decoded bitmap's dimensions divided by the density its <c>srcset</c> candidate was
    /// selected at — HTML §4.8.4.3's <b>density-corrected natural width and height</b>. The aspect
    /// ratio is a quotient of the two and so is untouched by a uniform scale, which is what keeps
    /// this from disturbing the replaced-sizing path for the overwhelming majority of images, whose
    /// density is exactly 1.
    /// </summary>
    private static ImageIntrinsics? ApplyPixelDensity(ImageIntrinsics? image, double density)
    {
        if (image is not { } intrinsics || density == 1.0 || double.IsNaN(density) || density <= 0)
            return image;

        return intrinsics with
        {
            Width = intrinsics.Width / density,
            Height = intrinsics.Height / density,
        };
    }

    /// <summary>Lays out the lines of <paramref name="blockBox"/>, and the floats among its inline content.</summary>
    /// <param name="g">The environment to lay them out in.</param>
    /// <param name="blockBox">The block.</param>
    /// <param name="settledHeights">
    /// How tall the lines came out before, where they are laid out again (<see cref="CssBox.LayOutFloatedChildren"/>).
    /// </param>
    public static void CreateLineBoxes(ILayoutEnvironment g, CssBox blockBox, SettledLineHeights? settledHeights = null)
    {
        ArgumentNullException.ThrowIfNull(g);
        ArgumentNullException.ThrowIfNull(blockBox);

        using var trace = LayoutWorkTrace.Measure(LayoutWorkTrace.Ops.LineBreak);

        blockBox.SettledLineHeights = settledHeights;

        double limitRight = blockBox.ActualRight - blockBox.ActualPaddingRight - blockBox.ActualBorderRightWidth;

        //Get the start x and y of the blockBox
        double startx = blockBox.Location.X + blockBox.ActualPaddingLeft - 0 + blockBox.ActualBorderLeftWidth;
        double starty = blockBox.Location.Y + blockBox.ActualPaddingTop - 0 + blockBox.ActualBorderTopWidth;

        // CSS2.1 §9.5: the floats this block's lines have to share their width with. Those before the
        // block are collected once per pass, because every line consults them and their geometry does
        // not change while the block flows; the floats in it join them as the flow comes to them.
        // (See Flow, below.)
        double firstLineHeight = blockBox.ActualLineHeight > 0
            ? blockBox.ActualLineHeight
            : blockBox.ActualFont.Height;

        //Reminds the maximum bottom reached
        double maxRight = startx;
        double maxBottom = starty;

        // Words that a positioned box holds itself, as an image does, are on none of its lines, nor on
        // those of the block around it (FlowBox).
        if (CssBoxHelper.IsOutOfFlowPositioned(blockBox))
            PlaceOwnWords(blockBox);

        // CSS Writing Modes 4 §2.4.1: under unicode-bidi:plaintext each paragraph, up to a
        // forced break, has the direction of its first strong character; one
        // with no strong character inherits the previous paragraph's base direction,
        // or the containing block's direction when there is none.  Otherwise every
        // line shares the block's own direction.  Because a <br> splits content into
        // sibling anonymous blocks, the "previous paragraph" may live in an earlier
        // sibling — seed the running base direction from the most recent strong
        // character preceding this block in document order.
        bool plaintext = string.Equals(blockBox.UnicodeBidi, "plaintext", StringComparison.OrdinalIgnoreCase);
        bool baseRtl = plaintext
            ? SeedPlaintextBaseRtl(blockBox)
            : blockBox.Direction == CssConstants.Rtl;

        // A flex column's lines hold its items, one to a line, and neither `text-align` nor the
        // direction of the text moves an item along its line: the column's own passes put it where
        // align-items has it (CssBox.FinishFlexColumnLayout). Aligning the line moved an item's
        // rectangle on it, which the item is painted at, and not the item: with
        // `text-align: center`, or in right-to-left text, an item with a width was painted in the
        // middle of its column or at its right, away from its own content.
        bool alignsLines = !blockBox.IsColumnFlexContainer();

        BalancedLines.LayOut(blockBox, limitRight - startx, Flow);

        void Flow()
        {
            blockBox.LineBoxes.Clear();
            blockBox.HoldsRuby = false;
            blockBox.LineFloatBands = LineFloatBands.For(blockBox);

            double firstLineLeft = BandLeftAt(blockBox, starty, firstLineHeight, startx);
            double curx = firstLineLeft + FirstLineIndent(blockBox);
            double cury = starty;
            (maxRight, maxBottom) = (startx, starty);

            //First line box
            CssLineBox line = new(blockBox)
            {
                FlowTop = cury,
                FlowLeft = firstLineLeft,
                IsRightToLeft = alignsLines && (plaintext ? FirstStrongRtl(blockBox) ?? baseRtl : baseRtl),
            };

            //Flow words and boxes
            FlowBox(g, blockBox, blockBox, limitRight, 0, startx, ref line, ref curx, ref cury, ref maxRight, ref maxBottom);

            DropTrailingForcedBreakLine(blockBox);
        }

        foreach (var linebox in blockBox.LineBoxes)
            MoveBesideFloats(linebox);

        var paragraphs = alignsLines ? BidiParagraphs.Of(blockBox, baseRtl, plaintext) : null;

        // if width is not restricted we need to lower it to the actual width
        if (blockBox.ActualRight >= 90999)
        {
            double right = maxRight + blockBox.ActualPaddingRight + blockBox.ActualBorderRightWidth;

            // The items of a grid are not on its lines, but in the areas that it lays them out in after this.
            blockBox.ActualRight = Math.Max(right, blockBox.Location.X + blockBox.WidthOfGridInUnlimitedSpace());
        }

        // CSS2.1 §10.8: After vertical alignment adjusts inline-block
        // positions (e.g. vertical-align: 2em raises boxes), recalculate
        // maxBottom from the actual post-alignment positions.
        //
        // CSS2.1 §10.8.1: The line box height is the distance between
        // the uppermost box top and the lowermost box bottom.  When
        // positive vertical-align raises inline-blocks above the flow
        // start, the line box extends upward.  The full line box height
        // must be reflected in the block's content height so that
        // subsequent siblings are positioned correctly.
        //
        // Example: Acid3's .buckets div has font: 0/0 (baseline at
        // content edge) and bucket6 extends 162px above the baseline.
        // The line box height is 162px, so the div's auto height = 162px
        // (plus padding/border).
        maxBottom = starty;

        // A flex container's lines are how this engine places its items, one per line in a column,
        // not line boxes: every item is blockified (CSS Display 3 §2.7) and lies in no inline
        // formatting context, so there is no strut whose line-height could make a line taller than
        // the item on it (CSS Flexbox §4). Holding each line to that height left a column one
        // line-height below a last item shorter than a line: three 10px items made a 39px column
        // where browsers make it 30, and one made it 19.
        bool linesHoldFlexItems = blockBox.Display is "flex" or "inline-flex";

        // A column's lines stack its items, one to a line, along its main axis (CSS Flexbox §9.2),
        // where each item takes up its margin box: they are not line boxes, and they do not stack
        // as line boxes do (see the restack below).
        bool linesStackColumnItems = linesHoldFlexItems && blockBox.IsColumnFlexContainer();

        // Where each line ends, which the line after it starts below (see the restack below).
        var lineBottoms = new Dictionary<CssLineBox, double>();

        // How far down the lines have moved so far, and where the last of them ends, the lowest of them and
        // the last item of a column.
        double restack = 0;
        double lineAboveBottom = double.MinValue;
        double settledBottom = starty;
        var rubySpace = blockBox.HoldsRuby ? RubySpace.Above(blockBox) : default;
        double columnEnd = starty;

        // Each line is aligned, measured and moved to its place before the next one is: which floats a
        // line is beside, and so where it is aligned, depends on where the lines above it end.
        foreach (var linebox in blockBox.LineBoxes)
        {
            bool lineRtl = baseRtl;
            if (plaintext)
            {
                lineRtl = paragraphs?.IsRightToLeft(linebox) ?? baseRtl;
                baseRtl = lineRtl;
            }

            // The line starts where the one above it ends (see the restack below), which can be further
            // down than the flow put it, beside other floats or below them.
            double flowTopBelow = (linebox.FlowTop ?? starty) + restack;
            if (lineAboveBottom > flowTopBelow + 0.01)
                restack += lineAboveBottom - flowTopBelow;

            linebox.RestackTop = restack;
            linebox.IsRightToLeft = alignsLines && lineRtl;
            SettleEmptyInlineBoxes(linebox);
            InlineStaticPositions.Settle(linebox);

            if (alignsLines)
            {
                ApplyHorizontalAlignment(linebox, lineRtl);
                PutInVisualOrder(g, linebox, paragraphs);
            }

            if (blockBox.HoldsRuby)
                RubyLine.SpreadBases(linebox);

            BubbleRectangles(linebox);
            ApplyVerticalAlignment(linebox);
            FitWordlessInlineBoxes(linebox);
            PlaceEmptyInlineBoxes(blockBox, linebox);

            linebox.AssignRectanglesToBoxes();
            linebox.Ruby = blockBox.HoldsRuby ? RubyLine.Place(linebox) : null;

            double blockBottom = maxBottom;
            maxBottom = double.MinValue;

            foreach (var rect in linebox.Rectangles)
            {
                // CSS2.1 §9.6.1: Absolutely/fixed positioned elements are
                // out of normal flow and must not affect the line box height.
                if (IsInAbsposSubtree(rect.Key, blockBox))
                    continue;

                // CSS2.1 §10.6.1: an inline, non-replaced box's vertical padding and border are
                // not part of its line. Its rectangle reaches above and below its words by them,
                // so a link with 10px of padding on a block's first line moved every line of the
                // block 10px down and made the block 10px taller. Its words, measured below, and
                // the atomic boxes inside it, which have rectangles of their own, are what it puts
                // on the line.
                if (rect.Key.IsInlineNonReplaced)
                    continue;

                // A box placed on the line whole ends where its margin box does (CSS2.1 §10.8.1),
                // below its border box by a bottom margin and above it by a negative one, and so does
                // a column's item (CSS Flexbox §9.2). The border box stood for it: a 24px inline-block
                // of text with `margin: 10px` made a 34px line, where browsers make it 44px, and a last
                // 10px item with `margin-bottom: -20px` after a 30px one ended its column 40px down,
                // where browsers end it 20px down.
                maxBottom = Math.Max(maxBottom, MarginBoxBottom(rect.Key, rect.Value));
                // CSS2.1 §10.8: an atomic inline-block contributes its *margin*
                // box plus the line's strut descent below the baseline to the
                // line-box height, so for
                // an *anonymous* block — which has no visual box of its own and
                // exists purely to position the next block-level sibling (e.g.
                // the anonymous wrappers a <br> splits inline content into) —
                // extend its content height to the true line-box bottom.  This
                // mirrors what the inline-block *wrap* path (FlowInlineBlock)
                // already does in-scope, so a <br>-separated row lands where a
                // wrapped one does.  Restricted to anonymous blocks to avoid
                // changing the rendered height of author boxes.
                //
                // An inline-block with a line of text in it is left out: it stands on that line's
                // baseline (see LastLineBaseline), not on its bottom, and its own lines reach below
                // the baseline as the strut's do. Every block here is of the anonymous kind, the
                // ones the page's elements make too, so a line holding an inline-block of text was
                // a strut's descent taller than browsers make it.
                //
                // So is a box not aligned to the baseline, as an image is below: the strut's descent
                // lies below the baseline, and a box aligned `middle`, `top`, by a length or any
                // other way does not stand on it. An empty 30px inline-block aligned middle made a
                // 34px line of 20px text, where browsers make it 30px.
                //
                // An inline flex or grid container with an item stands on the item's baseline
                // (FlexOrGridBaseline), and the strut's descent lies below that, not below its
                // bottom: a 32px inline-flex button whose icon ends 6px above its bottom made a line
                // of 14px text 35.4px tall, where browsers make it 32px.
                if (blockBox.Kind == BoxKind.Anonymous
                    && IsBaselineAligned(rect.Key)
                    && ((rect.Key.Display == CssConstants.InlineBlock && !rect.Key.IsBlockifiedByItsPlace && LastLineBaseline(rect.Key) == null)
                        || rect.Key.Display is "inline-flex" or "inline-grid" or CssConstants.InlineTable))
                {
                    double boxBaseline = AtomicInlineFirstBaseline(rect.Key)
                        ?? rect.Value.Bottom + rect.Key.ActualMarginBottom;

                    maxBottom = Math.Max(maxBottom, boxBaseline + StrutDescent(blockBox));
                }
            }

            foreach (var word in linebox.Words)
            {
                if (IsInAbsposSubtree(word.OwnerBox, blockBox))
                    continue;

                // A word of text reaches as low as the inline box it stands in, the leading below
                // its glyphs lower (CSS 2.1 §10.8.1), as it reaches as high as the leading above
                // them (WordLayoutTop). The glyphs alone were measured: text that vertical-align
                // lowered left the line short by that leading, and a line of 16px/20px text with a
                // word aligned `sub` in it was 22.76px tall, where browsers make it 24.19px.
                maxBottom = Math.Max(maxBottom,
                    word.IsImage ? InlineWordLineBoxBottom(word) : WordLayoutBottom(word));

                // CSS2.1 §10.8: a baseline-aligned inline replaced element (image)
                // sits with its bottom on the baseline, so the line box still
                // extends below it by the strut's below-baseline descent.
                // InlineWordLineBoxBottom returns only the image bottom (the
                // baseline), so add that descent here — mirroring the inline-block
                // path above. Without it, a line whose height is set by a tall
                // image drops the text descent and every following line creeps up
                // (CSS2 visudet/replaced-elements-*).
                if (word.IsImage
                    && (word.OwnerBox == null
                        || string.IsNullOrEmpty(word.OwnerBox.VerticalAlign)
                        || word.OwnerBox.VerticalAlign == CssConstants.Baseline))
                {
                    maxBottom = Math.Max(maxBottom,
                        word.Bottom + ImageWordMarginBottom(word) + StrutDescent(blockBox));
                }

            }

            double lineTop = double.MaxValue;
            double inlineBoxTop = double.MaxValue;
            bool hasLineContent = false;

            foreach (var rect in linebox.Rectangles)
            {
                if (IsInAbsposSubtree(rect.Key, blockBox))
                    continue;

                // An inline, non-replaced box starts where its words do, as above. Its
                // rectangle is the line's top only when no word is on the line: that of an
                // inline box given a width, which the flow records from the line's top.
                if (rect.Key.IsInlineNonReplaced)
                    inlineBoxTop = Math.Min(inlineBoxTop, rect.Value.Top);
                else
                    lineTop = Math.Min(lineTop, MarginBoxTop(rect.Key, rect.Value));

                hasLineContent = true;
            }

            foreach (var word in linebox.Words)
            {
                if (IsInAbsposSubtree(word.OwnerBox, blockBox))
                    continue;

                lineTop = Math.Min(lineTop, WordLayoutTop(word));
                hasLineContent = true;
            }

            if (lineTop == double.MaxValue)
                lineTop = inlineBoxTop;

            double contentTop = lineTop;

            // The line starts where the flow put it, whatever alignment moved down from there: an
            // inline-block alone on a line stands on the strut's baseline, below the line's top,
            // and a line measured from the box was as much taller than its line height: at
            // 16px/20px, a 10px inline-block made a 24.85px line, where browsers make it 20px.
            // Nor does content raised above that top start a line after the first: such a line
            // is moved down below, with its strut, until the content starts at its top. The first
            // line is measured from what is highest on it, as it always was.
            if (hasLineContent && linebox.FlowTop is double flowTop)
                lineTop = ReferenceEquals(linebox, blockBox.LineBoxes[0]) ? Math.Min(lineTop, flowTop) : flowTop;

            if (hasLineContent && blockBox.ActualLineHeight > 0 && !linesHoldFlexItems)
                maxBottom = Math.Max(maxBottom, lineTop + blockBox.ActualLineHeight);

            // The strut stands on the line's baseline, as the text on it does, and reaches the
            // strut's descent below it (StrutDescent). Measured a line height down from the line's
            // top, it was too high by as much as content above the strut raised that top: a span
            // aligned `text-bottom` in a 10px font, alone on a line of 16px/20px text, reaches
            // above the strut, and the line ended where the span does, 1.44px above the strut.
            //
            // A block with no line height has a strut too, one of no height (ZeroLineHeightStrutBottom),
            // and the line reaches down to it however high the content on it is raised. Left out, a
            // line of inline-blocks raised above the baseline ended at the bottom of the lowest of
            // them: Acid3's buckets, in `font: 0/0` and raised 2em, made a 122px line where its
            // stylesheet works out 162px, and its score stood 40px too high.
            if (hasLineContent && !linesHoldFlexItems && linebox.Baseline is double lineBaseline)
            {
                maxBottom = Math.Max(maxBottom, blockBox.ActualLineHeight > 0
                    ? lineBaseline + StrutDescent(blockBox)
                    : lineBaseline + ZeroLineHeightStrutBottom(blockBox));
            }

            // So does the strut of an inline box holding no text on the line (StrutOnlyInlineBoxes),
            // which its words would otherwise measure: a span with `line-height: 40px` around an
            // image or an inline-block made a line of 16px/20px text shorter than 40px.
            if (hasLineContent && !linesHoldFlexItems && linebox.Baseline is double ownBaseline)
            {
                foreach (var box in StrutOnlyInlineBoxes(linebox))
                {
                    if (LineBoxAlignedRoot(box, blockBox) == null)
                        maxBottom = Math.Max(maxBottom, StrutOnlyExtent(box, ownBaseline).Bottom);
                }
            }

            // The inline boxes together reach down from the top of the highest of them, and on a line
            // after the first that is above the line's top when content on the line is raised above
            // it. Such a line moves down below, and the block grows by as much. Measured from the
            // line's top, the line was as much taller besides: a span with `line-height: 40px`
            // raised 10px on the second line of 16px/20px text made a 70px block, where browsers make
            // it 60px.
            if (hasLineContent && !linesHoldFlexItems)
                maxBottom = Math.Max(maxBottom, TallInlineBoxLineBottom(blockBox, linebox, Math.Min(lineTop, contentTop)));

            // Annotations under a line are in the room of the next one (RubySpace), if there is one.
            if (linebox.Ruby is { } annotations && linebox == blockBox.LineBoxes[^1] && annotations.Bottom > maxBottom)
                maxBottom = Math.Max(maxBottom, annotations.Bottom - RubySpace.After(blockBox));

            lineBottoms[linebox] = maxBottom;
            maxBottom = Math.Max(blockBottom, maxBottom);

            // CSS2.1 §10.8.1: a line box reaches from the top of the highest box on it to the bottom of
            // the lowest, and line boxes stack (§9.4.2). Content that vertical-align raises above the
            // top of the line the flow put it on moves that line down until it starts at the line's
            // top, and the lines after it down to where it then ends, and the block is as much taller.
            //
            // They moved down as far as that line did, whether the flow had left the room for it or not:
            // below a 24px inline-block aligned `bottom`, beside 16px text, the next line started 32px down,
            // where browsers start it 24px down.
            //
            // Only content above the block's own top was moved, by moving every line down together,
            // which only content on the first line can reach: content raised above a later line's top
            // reached into the line above it. An image raised 10px on a second line of 16px/20px text
            // started 14.85px down its block, over the first line, where browsers start it 20px down
            // and make the block 5px taller.
            //
            // A box aligned `bottom` ends at the bottom of the rest of its line, and one taller than the
            // rest reaches above the line's top: the line moves down to hold it too. It moved no line
            // after the first, and a 40px box aligned `bottom` on the second line of 16px/20px text
            // started at the block's top, over the first line, where browsers start it 20px down and
            // make the second line 40px tall. A box aligned `top` starts where the rest of its line
            // does, and moves nothing that the rest does not.
            //
            // A line starts where the line above it ends, too, however much taller than the flow left
            // room for vertical alignment made that one: the flow starts each line below the one before
            // as it placed it, before the alignment. Text in a larger font, or a box lowered from the
            // baseline, reached into the next line: in 16px/20px text, a 32px "B" made its line 26px
            // tall in browsers, and the next line started 20px down, where browsers start it 26px down.
            //
            // A column flex container's lines are not line boxes, and do not stack so: the flow has
            // stacked its items along the column (CSS Flexbox §9.2), where a negative margin lets an
            // item overlap the one before it. The restack moved a line down below the one above it,
            // and down again to hold an item such a margin put above the line, and the column ended
            // where its lines had moved, not where its items stand: a 30px item, then a 10px item with
            // `margin-top: -25px` 5px down, made a 40px column, where browsers make it 15px. The column
            // ends where its last item's margin box does, as what its items' outer sizes add up to
            // (§9.9.1), and not above its top.
            if (linesStackColumnItems)
            {
                if (lineBottoms[linebox] > double.MinValue)
                    columnEnd = lineBottoms[linebox];

                continue;
            }

            if (restack > 0)
                ShiftLineBox(linebox, restack);

            double stackedTop = (linebox.FlowTop ?? starty) + restack;
            double stackedContentTop = LineContentTop(linebox, blockBox);
            double raised = 0;

            if (stackedContentTop < stackedTop - 0.01)
            {
                raised = stackedTop - stackedContentTop;
                ShiftLineBox(linebox, raised);
            }

            if (blockBox.HoldsRuby && rubySpace.ShiftOf(linebox, stackedTop) is > 0 and var forAnnotations)
            {
                raised += forAnnotations;
                ShiftLineBox(linebox, forAnnotations);
            }

            // Where the line is now, for the floats placed from it (InlineFloats): its top has
            // moved with the lines above it, and its bottom with its own content too.
            linebox.RestackBottom = restack + raised;

            if (lineBottoms[linebox] > double.MinValue)
            {
                lineAboveBottom = lineBottoms[linebox] + linebox.RestackBottom;
                linebox.SettledBottom = lineAboveBottom;
                linebox.BelowBaseline = lineAboveBottom - linebox.Baseline;
                if (blockBox.HoldsRuby)
                    rubySpace.Pass(linebox, lineAboveBottom);
                settledBottom = Math.Max(settledBottom, lineAboveBottom);
                PlaceEmptyInlineBoxesAlignedToLine(linebox, stackedTop, lineAboveBottom);
            }
            else if (linebox.FlowBottom is double flowBottom && flowBottom > linebox.FlowTop)
            {
                // An empty line has nothing on it to tell by, and is as tall as the flow made it. Only where the next line
                // begins told of it, and at the end of the block it was lost: "aa<br><br>" was one line tall in a flex item.
                // The line that is left over after a <br> has no height, and is none.
                settledBottom = Math.Max(settledBottom, flowBottom + restack);

                if (linebox.EmptyLineBreak is { } lineBreak)
                {
                    linebox.Baseline = stackedTop + EmptyLineExtent(lineBreak == blockBox ? BlockWithTheLinesOf(blockBox) : blockBox, lineBreak).Above;
                    linebox.BelowBaseline = flowBottom + restack - linebox.Baseline;
                }
            }
        }

        // The block reaches the bottom of its lowest line where the lines now are. Each line moved by
        // its own shift, not the last one's, so the lowest line before the restack moved by the
        // whole of it only where it is the last.
        maxBottom = linesStackColumnItems ? Math.Max(starty, columnEnd) : settledBottom;

        // CSS2.1 §9.4.3: the lines are settled, so the boxes the flow placed on them whole take
        // their relative offsets now.
        foreach (var linebox in blockBox.LineBoxes)
            ApplyRelativeOffsets(linebox);

        // CSS2.1 §10.8: The "strut" — each line box starts with an
        // imaginary zero-width inline box with the block container's font
        // and line-height properties.  This establishes the minimum line
        // box height for inline formatting contexts.
        // The strut only affects content height when height is 'auto';
        // an explicit height (CSS2.1 §10.6.3) overrides the content height.
        // CSS2.1 §9.4.2: The strut only contributes to height when the
        // inline formatting context has actual inline content (words or
        // inline-level boxes).  An empty block should have zero content
        // height from the IFC.
        // An intrinsic-sizing keyword (min-/max-/fit-content) is not an explicit height: the content height
        // is its used value. Taken for one, it dropped the strut and -- in a scroll container, which the
        // clamp below holds to its explicit height -- the content too: a popover (overflow: auto;
        // height: fit-content) was as tall as its padding and border.
        // Nor does the height of a cell say how tall its content is, which its table asks for.
        bool hasExplicitHeight = blockBox.Height != null && blockBox.Height != CssConstants.Auto
            && !CssBox.IsIntrinsicSizingHeightKeyword(blockBox.Height) && !blockBox.IsLaidOutByItsTable;
        bool hasInlineContent = false;
        foreach (var lb in blockBox.LineBoxes)
        {
            // CSS2.1 §9.6.1: Words and rectangles from absolutely/fixed
            // positioned elements are not in-flow inline content.
            foreach (var w in lb.Words)
            {
                if (!IsInAbsposSubtree(w.OwnerBox, blockBox))
                {
                    hasInlineContent = true;
                    break;
                }
            }

            if (hasInlineContent) break;

            foreach (var r in lb.Rectangles)
            {
                if (!IsInAbsposSubtree(r.Key, blockBox))
                {
                    hasInlineContent = true;
                    break;
                }
            }

            if (hasInlineContent) break;
        }

        if (blockBox.ActualLineHeight > 0 && !hasExplicitHeight && hasInlineContent && !linesHoldFlexItems)
            maxBottom = Math.Max(maxBottom, starty + blockBox.ActualLineHeight);

        // The anonymous block a block-level image is wrapped in has no line box of its own to hold a
        // strut: the image sits at its top, and it ends where the image's margin box does.
        if (BlockLevelImageOf(blockBox) is { } blockLevelImage)
            maxBottom = PlaceBlockLevelImage(blockBox, blockLevelImage, starty, maxBottom);

        blockBox.ActualBottom = maxBottom + blockBox.ActualPaddingBottom + blockBox.ActualBorderBottomWidth;

        // CSS2.1 §10.6.3: When height is not 'auto', the used value is the
        // specified value.  Content may overflow (controlled by 'overflow').
        // For overflow:hidden, overflow:auto, and overflow:scroll the box's
        // layout height is clamped to the specified height so that subsequent
        // siblings are not pushed down by overflowing content.
        //
        // Not where the height is a percentage that comes to auto (§10.5): the box had no height
        // then, and `overflow: hidden` with `height: 100%` hid the text in a block with an auto
        // height, where browsers make the box as tall as its lines.
        //
        // Nor where the box is held to the height of its content, all of its lines.
        if (hasExplicitHeight
            && CssBoxProperties.IsScrolled(blockBox.OverflowY)
            && blockBox.ActualBottom - blockBox.Location.Y > blockBox.ActualHeight
            && !blockBox.HeightPercentageResolvesToAuto() && !blockBox.HasHeightLimitsByContent)
            blockBox.ActualBottom = blockBox.Location.Y + blockBox.ActualHeight;

        // The inline boxes an inline-block sits in wrap it only now that the lines are settled,
        // and before the out-of-flow descendants below are laid out: one of them can be their
        // containing block.
        foreach (var linebox in blockBox.LineBoxes)
        {
            double lineBottom = lineBottoms[linebox] + linebox.RestackBottom;

            BubbleAtomicInlineRectangles(linebox);
            FindFontBoxes(linebox, linesHoldFlexItems);
            InlineStaticPositions.Place(linebox, lineBottom);
            MeasureFloatsBeside(linebox, lineBottom);
        }

        // CSS2.1 §9.6.1 / §10.3.7: An out-of-flow (absolutely/fixed positioned)
        // descendant of this inline formatting context was flowed by FlowBox only
        // to establish its static line-box rectangle; it never received its own
        // PerformLayout, so its used size and inset-based position are unresolved.
        // Now that the context's line rectangles are assigned (so an inline
        // containing block such as a position:relative <span> has real geometry),
        // lay those boxes out. Without this an abspos inside an inline CB reports
        // its static line position instead of its top/left inset box.
        LayoutOutOfFlowInlineDescendants(g, blockBox);
    }

    /// <summary>
    /// How far in the first line of <paramref name="blockBox"/> starts: its <c>text-indent</c>, or 0 where it is an
    /// anonymous block that goes on with the content of the block it is in, after a <c>&lt;br&gt;</c> or a block there.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Text 3 §8.1: <c>text-indent</c> indents the first formatted line of an element, and that of an
    /// anonymous block only where it is the first child of its parent. Each was indented: in a paragraph
    /// with an indent of 20px, the text after a <c>&lt;br&gt;</c> started 20px in, where browsers start it
    /// at the paragraph's edge. What is loose in a flex or grid container is an item of its own, and
    /// generated content a box like an element's.
    /// </para>
    /// <para>
    /// The parts of an inline element that is broken around a block can be in an anonymous block together, and
    /// the text in the first of them goes on after what is before that one. In <c>aa&lt;div&gt;bb&lt;/div&gt;
    /// &lt;b&gt;cc&lt;div&gt;dd&lt;/div&gt;&lt;/b&gt;</c>, "cc" was indented.
    /// </para>
    /// </remarks>
    internal static double FirstLineIndent(CssBox blockBox) =>
        IndentsFirstLine(blockBox, isMeasured: false) ? blockBox.ActualTextIndent : 0;

    /// <summary>
    /// The same where <paramref name="blockBox"/> is measured by its content, and has no width yet that a percentage in its
    /// <c>text-indent</c> could be one of (<see cref="CssBoxProperties.ContributedTextIndent"/>).
    /// </summary>
    internal static double ContributedFirstLineIndent(CssBox blockBox)
    {
        double indent = blockBox.ContributedTextIndent;
        return indent != 0 && IndentsFirstLine(blockBox, isMeasured: true) ? indent : 0;
    }

    /// <summary>Whether the first line of <paramref name="blockBox"/> is that of an element as well, which its <c>text-indent</c> is for.</summary>
    /// <param name="blockBox">The block.</param>
    /// <param name="isMeasured">See <see cref="EndsFirstLine"/>.</param>
    private static bool IndentsFirstLine(CssBox blockBox, bool isMeasured)
    {
        for (var box = blockBox;
            box.ParentBox is { } parent && IsAnonymousOrSplitBlock(box) && !InlineFloats.IsFlexOrGridContainer(parent);
            box = parent)
        {
            for (int i = box.SiblingIndex - 1; i >= 0; i--)
            {
                if (EndsFirstLine(parent.Boxes[i], isMeasured))
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether what comes after <paramref name="box"/> in its block is not on the first line there any more: the box
    /// has something on a line, or is a <c>&lt;br&gt;</c> or a block, even an empty one.
    /// </summary>
    /// <remarks>
    /// Browsers have the content of a fieldset or a <c>&lt;details&gt;</c> in a box of its own, after the legend or the
    /// summary. And in an inline element, an empty block that collapses away (CSS 2.1 §8.3.1) and a positioned
    /// image, which is out of the flow, leave the first line to what comes next, though the element is broken
    /// around both.
    /// </remarks>
    /// <param name="box">The box.</param>
    /// <param name="isMeasured">
    /// Whether the content is being measured, and not laid out. An empty block in an inline element ends the first line then, too:
    /// in browsers, the indent of what comes after it does not count, though that is laid out with it. Nor could one tell which
    /// blocks are empty. None has a height or a line before it is laid out.
    /// </param>
    private static bool EndsFirstLine(CssBox box, bool isMeasured)
    {
        if (EndsOnFilledLine(box, isFlowed: false) == null || box.IsOutsideContentOfParent)
            return false;

        return !box.IsBlockifiedInlineSplit || box.Boxes.Exists(child => EndsFirstLine(child, isMeasured)
            && (isMeasured || IsAnonymousOrSplitBlock(child) || !CssBoxHelper.IsEmptyCollapsible(child)));
    }

    /// <summary>
    /// CSS Text 3 §4.1: a forced line break at the <em>end</em> of a block
    /// generates no line box of its own. Removes the trailing line if the flow
    /// left one holding nothing but preserved newlines.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A preserved <c>\n</c> is flowed as a zero-width word that opens the next
    /// line and is then reported onto it, so text ending in one leaves a final
    /// line box whose only content is that break — and the block was sized a
    /// whole line taller than every browser renders it. The engine already got
    /// this right for a trailing <c>&lt;br&gt;</c>, which is the same rule; only
    /// the <c>white-space: pre</c> spelling of it was wrong.
    /// </para>
    /// <para>
    /// The newline belongs on the line it ends. Where nothing else is on that
    /// line, the newline goes there and holds it, with its inline's line-height
    /// (<c>quirks/line-height-preserved-segment-break</c> makes a
    /// 100px-line-height span holding nothing but a newline fill a 100px box).
    /// So a block of nothing but a newline is one line tall. It kept both lines,
    /// the empty one and the one after it.
    /// </para>
    /// <para>
    /// An empty inline box after the newline can make the line after it one
    /// (<see cref="IsMadeByEmptyInlineBoxes"/>), and that stays.
    /// </para>
    /// </remarks>
    private static void DropTrailingForcedBreakLine(CssBox blockBox)
    {
        if (blockBox.LineBoxes is not [.., var ended, var last]
            || last.Words.Count == 0
            || last.Rectangles.Count > 0
            || last.Words.Exists(static word => !word.IsLineBreak)
            || IsMadeByEmptyInlineBoxes(last))
        {
            return;
        }

        if (ended.Words.Count == 0 && ended.Rectangles.Count == 0)
        {
            foreach (var word in last.Words)
            {
                word.Top -= (last.FlowTop - ended.FlowTop) ?? 0;
                ended.ReportExistanceOf(word);
            }
        }

        // A box out of the flow keeps its place on that line, by itself, and a float stays below the
        // line before.
        ended.OutOfFlowBoxes.AddRange(last.OutOfFlowBoxes);
        blockBox.LineBoxes.RemoveAt(blockBox.LineBoxes.Count - 1);

        foreach (var floatOnLine in last.Floats)
        {
            if (floatOnLine.Box.InlineFloatPlacement is { } placement)
            {
                floatOnLine.Box.InlineFloatPlacement = new InlineFloatPlacement(
                    ended, ended.FlowTop ?? placement.LineTop, placement.LineTop, double.PositiveInfinity);
            }
        }
    }

    /// <summary>
    /// Lays out the absolutely/fixed positioned boxes that hang off an inline
    /// formatting context established by <paramref name="ifcRoot"/>. FlowBox
    /// descends the inline subtree to establish each out-of-flow box's static
    /// position but does not run its block layout (size + inset position); this
    /// walk does, mirroring how the block path lays out its out-of-flow children
    /// via <see cref="CssBox.PerformLayout"/>. It descends only through in-flow,
    /// non-atomic inline boxes — the boxes FlowBox itself entered — because
    /// floats, atomic inlines (inline-block/-flex/-grid/-table), and block-level
    /// boxes run their own layout, which already resolves their out-of-flow
    /// descendants.
    /// </summary>
    private static void LayoutOutOfFlowInlineDescendants(ILayoutEnvironment g, CssBox ifcRoot)
    {
        foreach (var child in ifcRoot.Boxes)
            LayoutOutOfFlowInlineDescendantsCore(g, ifcRoot, child, inPositionedInline: false);
    }

    /// <param name="inPositionedInline">
    /// Whether the nearest positioned box around <paramref name="box"/> on the lines is an inline one.
    /// </param>
    private static void LayoutOutOfFlowInlineDescendantsCore(
        ILayoutEnvironment g, CssBox ifcRoot, CssBox box, bool inPositionedInline)
    {
        if (box.Display == CssConstants.None)
            return;

        if (box.Position == CssConstants.Absolute || box.Position == CssConstants.Fixed)
        {
            // PerformLayout resolves the box's own size + inset position and
            // recurses into its subtree, so do not descend past it here.
            box.LayOutIn(g, block: ifcRoot);
            return;
        }

        // Only plain inline (and anonymous inline) boxes are part of this inline
        // formatting context. Floats and atomic/block boxes establish their own
        // layout and must not be re-entered here. Anonymous *block* wrappers (from
        // a block-in-inline split) run their own CreateLineBoxes, so excluding
        // IsBlock avoids laying their out-of-flow descendants out twice.
        //
        // But a positioned inline box around them is the containing block of what is out of the flow
        // in them (CSS2.1 §10.1), and has its place only now that its line is aligned. An icon at the
        // top of a link, in a block in an inline-block there, went down to the line's baseline with
        // the inline-block.
        if (box.IsPositioned)
            inPositionedInline = box.Display == CssConstants.Inline;

        if (!inPositionedInline && (box.Float != CssConstants.None || box.IsBlock))
            return;

        if (inPositionedInline || box.Display == CssConstants.Inline || box.Kind == BoxKind.Anonymous)
        {
            foreach (var child in box.Boxes)
                LayoutOutOfFlowInlineDescendantsCore(g, ifcRoot, child, inPositionedInline);
        }
    }

    /// <summary>
    /// The left edge available to a line of <paramref name="blockbox"/> at <paramref name="top"/>,
    /// which is <paramref name="contentLeft"/> unless a left float in the block formatting context
    /// reaches that line (CSS2.1 §9.5).
    /// </summary>
    internal static double BandLeftAt(CssBox blockbox, double top, double lineHeight, double contentLeft) =>
        blockbox.LineFloatBands is { IsEmpty: false } bands
            ? bands.LeftAt(top, lineHeight, contentLeft)
            : contentLeft;

    /// <summary>
    /// The right edge available to a line of <paramref name="blockbox"/> at <paramref name="top"/>.
    /// </summary>
    /// <remarks>
    /// A block still being measured at an unrestricted width (the shrink-to-fit sentinel that
    /// <see cref="CreateLineBoxes"/> narrows afterwards) has no meaningful right edge to subtract a
    /// float from, so it keeps the sentinel and wraps only where its content says.
    /// </remarks>
    internal static double BandRightAt(CssBox blockbox, double top, double lineHeight, double contentRight)
    {
        contentRight -= blockbox.BalancedLines?.Inset ?? 0;

        return contentRight < 90999 && blockbox.LineFloatBands is { IsEmpty: false } bands
            ? bands.RightAt(top, lineHeight, contentRight)
            : contentRight;
    }

    /// <summary>
    /// Notes how far the floats beside <paramref name="line"/>, which has its place now and ends at
    /// <paramref name="bottom"/>, reach into its block (<see cref="CssLineBox.FloatsAtLeft"/>).
    /// </summary>
    private static void MeasureFloatsBeside(CssLineBox line, double bottom)
    {
        var block = line.OwnerBox;

        if (block.LineFloatBands is not { IsEmpty: false })
            return;

        double top = (line.FlowTop ?? block.ClientTop) + line.RestackTop;

        line.FloatsAtLeft = BandLeftAt(block, top, bottom - top, block.ClientLeft) - block.ClientLeft;
        line.FloatsAtRight = block.ClientRight - BandRightAt(block, top, bottom - top, block.ClientRight);
    }

    /// <summary>
    /// CSS2.1 §9.5: moves a line down past the floats beside it when <paramref name="needed"/>
    /// does not fit in the band there, and returns the y it settles at. Each step drops to the
    /// bottom of the shallowest float still in the way, so the walk is bounded by the float count.
    /// </summary>
    /// <remarks>
    /// The line is shifted down "until either some content fits or there are no more floats
    /// present", so what is wider than the block itself goes below the floats beside it, and
    /// overflows there as it would with no float at all. It stayed beside them, running on across
    /// the floats' side, where browsers put it below them.
    /// <para>
    /// A block that does not wrap keeps its line beside the floats, whatever room they leave, and
    /// lets it overflow, as browsers do: with a floated icon first in a one-line
    /// <c>overflow: hidden</c> row, a title too long for the rest went below the icon, out of the row.
    /// Only where the floats overlap does the line go on, to where they do not. Chromium counts a
    /// float wider than the block as that only if another float begins further down.
    /// </para>
    /// </remarks>
    private static double DropLineBelowNarrowBands(
        CssBox blockbox,
        double top,
        double lineHeight,
        double contentLeft,
        double contentRight,
        double needed)
    {
        bool wraps = blockbox.WhiteSpace is not (CssConstants.NoWrap or CssConstants.Pre);

        if ((wraps && needed <= 0) || contentRight >= 90999 || blockbox.LineFloatBands is not { IsEmpty: false } bands)
            return top;

        for (int step = 0; step < 64; step++)
        {
            double left = bands.LeftAt(top, lineHeight, contentLeft);
            double right = bands.RightAt(top, lineHeight, contentRight);

            if (right - left >= (wraps ? needed : 0) || (left <= contentLeft && right >= contentRight)
                || (!wraps && !bands.AnyBeginsBelow(top)))
            {
                return top;
            }

            double next = bands.NextBandBottom(top, lineHeight);

            if (double.IsNaN(next) || next <= top)
                return top;

            top = next;
        }

        return top;
    }

    /// <summary>
    /// The top of what is on <paramref name="linebox"/>: its words, and the boxes placed on it
    /// whole, with their margins, but not the padding and borders of the inline boxes around its words, which are not
    /// part of it (CSS2.1 §10.6.1), nor what is out of the flow.
    /// <see cref="double.MaxValue"/> for a line with nothing on it.
    /// </summary>
    private static double LineContentTop(CssLineBox linebox, CssBox blockBox)
    {
        double top = double.MaxValue;

        foreach (var rect in linebox.Rectangles)
        {
            if (IsInAbsposSubtree(rect.Key, blockBox) || rect.Key.IsInlineNonReplaced)
                continue;

            top = Math.Min(top, MarginBoxTop(rect.Key, rect.Value));
        }

        foreach (var word in linebox.Words)
        {
            if (IsInAbsposSubtree(word.OwnerBox, blockBox))
                continue;

            top = Math.Min(top, WordLayoutTop(word));
        }

        // The strut of an inline box holding no text on the line, which its words would otherwise
        // measure.
        if (linebox.Baseline is double baseline)
        {
            foreach (var box in StrutOnlyInlineBoxes(linebox))
            {
                if (LineBoxAlignedRoot(box, blockBox) == null)
                    top = Math.Min(top, StrutOnlyExtent(box, baseline).Top);
            }
        }

        return top;
    }

    /// <summary>
    /// Moves everything on <paramref name="linebox"/> down by <paramref name="shift"/>: its words,
    /// its rectangles, and the boxes placed on it whole with what is in them.
    /// </summary>
    private static void ShiftLineBox(CssLineBox linebox, double shift)
    {
        var keys = new List<CssBox>(linebox.Rectangles.Keys);
        foreach (var box in keys)
            ShiftOnLine(linebox, box, shift);

        foreach (var word in linebox.Words)
            word.Top += shift;

        if (linebox.Baseline is double baseline)
            linebox.Baseline = baseline + shift;

        linebox.Ruby?.Shift(shift);
    }

    /// <summary>
    /// Moves <paramref name="box"/>'s rectangle on <paramref name="linebox"/> down by
    /// <paramref name="shift"/>, and the box with what is in it when the flow placed it on the line
    /// whole; its words on the line are the caller's to move.
    /// </summary>
    private static void ShiftOnLine(CssLineBox linebox, CssBox box, double shift)
    {
        var r = linebox.Rectangles[box];
        linebox.Rectangles[box] = new RectangleF(r.X, (float)(r.Y + shift), r.Width, r.Height);

        // An inline-block, or an inline flex or grid container, that the flow placed on
        // this line whole moves with everything in it, as SetBaseLine moves one: what it
        // holds is positioned absolutely, on lines and in blocks of its own. Moving its
        // Location alone left that content behind, and adding the shift to ActualBottom
        // as well, which is the Location plus the height, made the box taller by the
        // shift. An inline flex or grid container was not moved at all, only its
        // rectangle on this line.
        //
        // An inline-block holding words of its own, as a ::before with
        // `display: inline-block` does, and an image, which SetBaseLine places with its
        // word, move their own box alone: their words are on these lines, and are moved
        // with the line's. The image's box was left where it was, and it was drawn and measured
        // above its word; the inline-block's was moved and made taller by the shift too, its
        // ActualBottom being its Location plus its height.
        if (box.Words.Count == 0
            && box.Display is CssConstants.InlineBlock or "inline-flex" or "inline-grid")
        {
            box.OffsetTopInFlow(shift);
        }
        else if (box.Display == CssConstants.InlineBlock || box.IsImage)
        {
            box.Location = new PointF(box.Location.X, (float)(box.Location.Y + shift));
        }

        // Update the box's own Rectangles copy (assigned
        // earlier by AssignRectanglesToBoxes).
        if (box.Rectangles.ContainsKey(linebox))
            box.Rectangles[linebox] = linebox.Rectangles[box];
    }

    /// <summary>
    /// Whether the flow has put anything on <paramref name="line"/> yet: a word, a space that its
    /// <c>white-space</c> keeps, or a box placed on it whole, as an inline-block is. The line feed
    /// that starts a line is not on it.
    /// </summary>
    /// <remarks>
    /// The line feed is among the words of the line, and counted. What came first after it went to the
    /// line after that where the block has no room for it, and left an empty line: in an 80px
    /// <c>pre-wrap</c> block, "ccccc", a line feed and a word of 88px were on three lines, where
    /// browsers have them on two (CSS Text 3 §5.1).
    /// </remarks>
    private static bool LineHoldsContent(CssLineBox line) => line.ContentCount > 0;

    /// <summary>
    /// How wide the words of <paramref name="box"/>, a box that does not wrap, are up to the first
    /// line break it keeps, without the space after the last of them, and whether it keeps one.
    /// </summary>
    private static double WidthToLineBreak(CssBox box, out bool lineBreak)
    {
        double width = 0;
        double space = 0;

        foreach (var word in box.Words)
        {
            if (word.IsLineBreak)
            {
                lineBreak = true;
                return width;
            }

            width += space + word.Width;
            space = word.ActualWordSpacing;
        }

        lineBreak = false;
        return width;
    }

    /// <summary>
    /// Whether the spaces in <paramref name="box"/>'s text collapse (CSS Text 3 §4.1.1): unless its
    /// <c>white-space</c> preserves them.
    /// </summary>
    internal static bool CollapsesSpaces(CssBox box) =>
        box.WhiteSpace != CssConstants.Pre && box.WhiteSpace != CssConstants.PreWrap
        && box.WhiteSpace != "break-spaces";

    /// <summary>
    /// The flow is through with <paramref name="line"/>, and has come down to <paramref name="bottom"/>:
    /// places the floats that go below the line, before the next one begins. Where the same content was
    /// on a line before, <paramref name="bottom"/> goes down as far as that line went, once it was aligned.
    /// It is the line's <see cref="CssLineBox.FlowBottom"/> then.
    /// </summary>
    /// <param name="g">The environment to lay the floats out in.</param>
    /// <param name="line">The line.</param>
    /// <param name="next">
    /// What comes next, or the block. The line goes on after a positioned box that does not fit on it.
    /// </param>
    /// <param name="bottom">How far down the flow has come.</param>
    private static void EndLine(ILayoutEnvironment g, CssLineBox line, CssBox next, ref double bottom)
    {
        if (IsInAbsposSubtree(next, line.OwnerBox))
            return;

        double? settledBottom = line.OwnerBox.SettledLineHeights?.BottomOf(line);

        InlineFloats.PlaceBelow(g, line, settledBottom ?? bottom);
        bottom = Math.Max(bottom, settledBottom ?? bottom);
        line.FlowBottom = bottom;
    }

    /// <summary>
    /// Ends <paramref name="line"/> before or after <paramref name="block"/>, a block-level box in it, which
    /// is a <c>&lt;br&gt;</c> mostly, and begins the next one, beside the floats that reach it.
    /// </summary>
    /// <remarks>
    /// It began at the side of the block, whatever float was there: in an inline-block, "w" after "v" and
    /// a <c>&lt;br&gt;</c> was drawn over an 80px left float beside both, where browsers put it 80px in.
    /// </remarks>
    private static void BeginLineAfterBlock(
        ILayoutEnvironment g, CssBox block, double startx, ref CssLineBox line, ref double curx, ref double cury, ref double maxbottom)
    {
        var blockbox = line.OwnerBox;
        double lineHeight = blockbox.ActualLineHeight > 0 ? blockbox.ActualLineHeight : blockbox.ActualFont.Height;

        EndLine(g, line, block, ref maxbottom);
        cury = maxbottom;
        curx = BandLeftAt(blockbox, cury, lineHeight, startx);
        line = new CssLineBox(blockbox) { FlowTop = cury, FlowLeft = curx, IsRightToLeft = line.IsRightToLeft };
    }

    /// <summary>
    /// Ends <paramref name="line"/> before <paramref name="content"/>, which the line has no room for or a
    /// forced break puts on the next, and begins the next one, with the inline boxes that open with that
    /// content and what they hold.
    /// </summary>
    /// <param name="g">The environment to lay the floats on the lines out in.</param>
    /// <param name="content">The box that goes on with the next line.</param>
    /// <param name="isForced">Whether a forced break ends the line.</param>
    /// <param name="linespacing">The space between the lines.</param>
    /// <param name="lineHeight">How tall the next line is at least.</param>
    /// <param name="startx">The left edge of the block's lines.</param>
    /// <param name="limitRight">The right edge of the block's lines.</param>
    /// <param name="lineRight">The right edge that the floats leave the line.</param>
    /// <param name="needed">How much room the content needs on the next line.</param>
    /// <param name="edges">The left edges before the content there, where no inline box goes along.</param>
    /// <param name="line">The line, and the next one after it.</param>
    /// <param name="curx">Where the flow is along the line.</param>
    /// <param name="cury">The top of the line.</param>
    /// <param name="maxbottom">How far down the flow has come.</param>
    private static void BreakLine(
        ILayoutEnvironment g, CssBox content, bool isForced, double linespacing, double lineHeight, double startx,
        double limitRight, double lineRight, double needed, double edges,
        ref CssLineBox line, ref double curx, ref double cury, ref double maxbottom)
    {
        var blockbox = line.OwnerBox;
        var previous = line;

        // The floats in the inline boxes that go along to the next line go with them. A float at the
        // start of a link that wrapped stayed on the line before, and took room from it, where browsers
        // put it at the start of the next line, beside the link.
        bool wraps = !isForced && !IsInAbsposSubtree(content, blockbox);
        var start = wraps ? previous.StartOfNextLine(content, lineRight) : null;
        var floats = start is { } first ? InlineFloats.TakeBack(previous, first.FirstOpening, first.FirstOutOfFlow) : [];

        previous.IsWrapped = wraps;
        blockbox.BalancedLines?.BeginLine(isForced);
        EndLine(g, previous, content, ref maxbottom);
        cury = maxbottom + linespacing;

        // CSS2.1 §9.5: the new line sits between the floats that reach it, and is
        // pushed below them when what has to go on it does not fit even in the
        // empty band. Both edges move, so the left one is read after the drop. A float that begins the
        // line is placed where the line would begin, and the line then goes below it if it has to.
        if (floats.Count == 0 || floats[0].X - start!.Value.X > 0.01)
            cury = DropLineBelowNarrowBands(blockbox, cury, lineHeight, startx, limitRight, needed);

        double left = BandLeftAt(blockbox, cury, lineHeight, startx);
        line = new CssLineBox(blockbox) { FlowTop = cury, FlowLeft = left, IsRightToLeft = previous.IsRightToLeft };

        if (start is not { } along)
        {
            curx = left + edges;
            return;
        }

        double shift = left - along.X;
        double shiftAfterSpace = shift - along.Space;
        curx += shiftAfterSpace;

        // An annotation that reached over the text before it does not reach out of the line.
        for (int i = along.FirstOpening; i < previous.Openings.Count; i++)
        {
            if (previous.Openings[i] is { ContentBefore: > 0, Box.RubyColumn: { } column })
            {
                curx += column.OverhangBefore(previous.IsRightToLeft);
                break;
            }
        }

        CarryOpenedInlineBoxes(previous, line, along.FirstOpening, shift, shiftAfterSpace, cury);
        InlineStaticPositions.Carry(previous, line, along.FirstOutOfFlow, shift, shiftAfterSpace);

        foreach (var floatOnLine in floats)
        {
            double x = floatOnLine.X + (floatOnLine.SpaceBefore == null ? shift : shiftAfterSpace);
            InlineFloats.Place(g, floatOnLine.Box, line, x, maxbottom, isLaidOut: true);
        }
    }

    /// <summary>
    /// Moves <paramref name="line"/>, which holds nothing yet, and the flow with it, down past the floats
    /// beside it that leave no room for what comes next, <paramref name="width"/> wide from
    /// <paramref name="curx"/> (CSS 2.1 §9.5).
    /// </summary>
    /// <remarks>
    /// A float that begins the line stays where the line would have begun. One after the left edge of an
    /// inline box is on the line, and goes along with it. It was placed before the line moved: below a float
    /// as wide as the block, a right float in a span with left padding did not fit beside that one, and
    /// ended below the line of its text, where browsers put it beside the text.
    /// </remarks>
    /// <param name="g">The environment to lay the floats out in.</param>
    /// <param name="line">The line.</param>
    /// <param name="lineHeight">How tall it is at least.</param>
    /// <param name="startx">The left edge of the block's lines.</param>
    /// <param name="limitRight">The right edge of the block's lines.</param>
    /// <param name="width">How much room what comes next needs, with all that the line may not break off from it.</param>
    /// <param name="widthBesideOwnFloats">
    /// How much it needs beside the floats that go along: a text or a box takes the line below them only where it has no room
    /// itself, and an image never does.
    /// </param>
    /// <param name="curx">Where the flow is along the line.</param>
    /// <param name="cury">The top of the line.</param>
    private static void DropLine(
        ILayoutEnvironment g, CssLineBox line, double lineHeight, double startx, double limitRight, double width,
        double widthBesideOwnFloats, ref double curx, ref double cury)
    {
        var blockbox = line.OwnerBox;

        if (curx + line.FloatShift + width <= BandRightAt(blockbox, cury, lineHeight, limitRight) + FitTolerance)
            return;

        var floats = InlineFloats.TakeBackAfterEdge(line);

        if (floats.Count > 0)
        {
            double before = curx;
            MoveToRoom(line, lineHeight, startx, limitRight, width, ref curx, ref cury);

            foreach (var floatOnLine in floats)
                InlineFloats.Place(g, floatOnLine.Box, line, floatOnLine.X + curx - before, cury, isLaidOut: true, floatOnLine);
        }

        // Past those that went along, too, if they leave no room there.
        MoveToRoom(line, lineHeight, startx, limitRight, floats.Count > 0 ? widthBesideOwnFloats : width, ref curx, ref cury);
    }

    /// <summary>
    /// Moves <paramref name="line"/> and the flow down to where the floats beside it leave room for what is
    /// <paramref name="width"/> wide from <paramref name="curx"/>, if they do not where it is. The floats on
    /// the line stay, and the positioned boxes on it go along or stay with them
    /// (<see cref="InlineStaticPositions.GoAlong"/>).
    /// </summary>
    private static void MoveToRoom(
        CssLineBox line, double lineHeight, double startx, double limitRight, double width, ref double curx, ref double cury)
    {
        var blockbox = line.OwnerBox;
        double right = curx + line.FloatShift + width;

        if (right <= BandRightAt(blockbox, cury, lineHeight, limitRight) + FitTolerance)
            return;

        double left = BandLeftAt(blockbox, cury, lineHeight, startx);
        double dropped = DropLineBelowNarrowBands(blockbox, cury, lineHeight, startx, limitRight, right - left);

        if (dropped <= cury)
            return;

        double moved = BandLeftAt(blockbox, dropped, lineHeight, startx) - left;
        curx += moved;
        cury = dropped;
        line.FlowTop = cury;
        line.FlowLeft += moved;
        InlineStaticPositions.GoAlong(line, moved);
    }

    /// <summary>
    /// Moves what the flow has put on <paramref name="line"/> right by what the floats at its left take
    /// that came on the line after it began (<see cref="CssLineBox.FloatShift"/>).
    /// </summary>
    private static void MoveBesideFloats(CssLineBox line)
    {
        double dx = line.FloatShift;

        if (dx == 0)
            return;

        foreach (var word in line.Words)
            word.Left += dx;

        foreach (var box in ToList(line.Rectangles.Keys))
        {
            var r = line.Rectangles[box];
            line.Rectangles[box] = new RectangleF((float)(r.X + dx), r.Y, r.Width, r.Height);
            ShiftInlineBlockBox(box, dx);
        }

        // An inline box is where the flow opened it, until it has a rectangle.
        foreach (var opening in line.Openings)
        {
            if (opening.Box.FirstHostingLineBox == line && InlineBoxHasInFlowContent(opening.Box))
                opening.Box.MoveAlone(dx, 0);
        }

        for (int i = 0; i < line.EmptyInlineBoxes.Count; i++)
            line.EmptyInlineBoxes[i] = line.EmptyInlineBoxes[i] with { X = line.EmptyInlineBoxes[i].X + dx };

        foreach (var box in line.OutOfFlowBoxes)
            box.FlowX += dx;

        ShiftEmptyInlineBoxes(line, dx);
        line.Justification?.Shift(dx);
    }

    /// <summary>
    /// The flow has just begun <paramref name="next"/> after <paramref name="line"/>: moves the inline boxes that
    /// go along to it (<see cref="CssLineBox.StartOfNextLine"/>) there, those opened from <paramref name="first"/> on,
    /// <paramref name="shift"/> along, or <paramref name="shiftAfterSpace"/> after the white space at the end of the line, with
    /// the empty ones among them. The boxes out of the flow are moved by <see cref="InlineStaticPositions.Carry"/>, and the
    /// floats placed again (<see cref="BreakLine"/>).
    /// </summary>
    /// <remarks>
    /// The flow opened them at the end of the line before, which was harmless while they held nothing there,
    /// but an empty inline box that one starts with stayed there, and the box took that in: a link holding
    /// an empty span and "link", wrapped after "aaaa bbbb", reached back to the end of the first
    /// line, where a padded link painted a sliver of its padding and border, script found it across
    /// both lines and clicks on the first line's words landed on it, and a right-aligned first line
    /// was aligned with the span as its end. Browsers put the link on the next line whole. The padding of one
    /// with its text in another element, as <c>&lt;a&gt;&lt;b&gt;link&lt;/b&gt;&lt;/a&gt;</c>, was not on
    /// either line, and "link" at the very start of the second.
    /// </remarks>
    private static void CarryOpenedInlineBoxes(
        CssLineBox line, CssLineBox next, int first, double shift, double shiftAfterSpace, double nextTop)
    {
        int firstEmpty = first < line.Openings.Count ? line.Openings[first].EmptyBefore : line.EmptyInlineBoxes.Count;

        for (int i = firstEmpty; i < line.EmptyInlineBoxes.Count; i++)
        {
            var empty = line.EmptyInlineBoxes[i];
            double x = empty.Box.Location.X + (empty.SpaceBefore == null ? shift : shiftAfterSpace);
            empty.Box.Location = new PointF((float)x, (float)nextTop);
            next.EmptyInlineBoxes.Add(new EmptyInlineBox(empty.Box, SpaceBefore: null, ContentBefore: 0, x));
        }

        line.EmptyInlineBoxes.RemoveRange(firstEmpty, line.EmptyInlineBoxes.Count - firstEmpty);

        for (int i = first; i < line.Openings.Count; i++)
        {
            var box = line.Openings[i].Box;

            if (box.FirstHostingLineBox == line)
                box.FirstHostingLineBox = next;

            if (box.LastHostingLineBox == line)
                box.LastHostingLineBox = next;
        }
    }

    private static void FlowBox(ILayoutEnvironment g, CssBox blockbox, CssBox box, double limitRight, double linespacing, double startx, ref CssLineBox line, ref double curx, ref double cury, ref double maxRight, ref double maxbottom)
    {
        var startX = curx;
        var startY = cury;
        var startSpace = line.TrailingSpace;
        int startOpportunities = line.Justification?.Opportunities ?? 0;
        box.FirstHostingLineBox = line;

        if (box != blockbox && box.IsInline)
        {
            line.Open(new InlineBoxOpening(
                box, startX - line.EdgesBefore(box),
                line.ContentCount, startSpace, line.EmptyInlineBoxes.Count));

            // An inline box is where its rectangles on the lines are. One that gets none, as with only a
            // <br> in it, can still be a containing block, and is where the flow opens it. Nothing gave it
            // a place, and what moved the boxes around it moved it on from where the last layout had left
            // it: a box with `top: 17px` in one went further down with each layout.
            if (box.IsInlineNonReplaced)
                box.Location = new PointF((float)startX, (float)startY);
        }

        var localCurx = curx;
        var localMaxRight = maxRight;
        var localmaxbottom = maxbottom;
        bool isGrid = box.Display is "grid" or "inline-grid";

        foreach (CssBox b in box.Boxes)
        {
            // CSS2.1 §9.2.4: display:none elements generate no boxes and
            // must not participate in layout — skip them entirely.
            if (b.Display == CssConstants.None)
                continue;

            if (b.IsRubyAnnotation)
                continue;

            if (b.RubyColumn is { } ruby)
                BeginRuby(g, blockbox, ruby, curx, cury);

            // The grid lays it out once it knows its area (CssBox.GridItems.cs).
            if (isGrid && b.IsLaidOutInItsGridArea)
                continue;

            // CSS2.1 §9.5: Floated elements are out of normal flow and
            // must not participate in the inline formatting context.
            // They are placed on the line the content before them has reached, or below it
            // (§9.5.1), and take room from the lines from here on.
            if (b.Float != CssConstants.None)
            {
                InlineFloats.Place(g, b, line, curx, maxbottom);
                continue;
            }

            // CSS2.1 §9.6.1: Absolutely and fixed positioned elements are
            // out of normal flow.  Save the current flow state so we can
            // restore it after laying out the child — its words must not
            // shift subsequent siblings or inflate the parent's content
            // height.
            bool isAbsposChild = b.Position == CssConstants.Absolute
                || b.Position == CssConstants.Fixed;

            // CSS2.1 §10.3.7 / §10.6.4: record the out-of-flow child's static
            // position — the inline cursor it would occupy in this formatting
            // context — so its own block layout can honour it for auto-inset
            // axes (see CssBoxProperties.InlineStaticPosition).
            if (isAbsposChild)
                InlineStaticPositions.Note(b, blockbox, line, curx, cury);

            // CSS2.1 §9.6.1: nor is anything in it laid out on this block's lines. A positioned box
            // holding boxes lays them out itself, in its own lines, once these are placed
            // (LayoutOutOfFlowInlineDescendants), and so it needs no more from this flow than its
            // static position. Flowed here too, its words were on the line of the block as well as
            // on its own, the same words, so they were drawn twice and the line measured them where
            // the box put them: in a paragraph of 16px/20px text, a span with `position: absolute;
            // top: 30px` holding "X" moved the paragraph's text 33px down and made it 51px tall, and
            // text in it longer than the line broke onto lines of the paragraph that stayed there.
            if (isAbsposChild && b.Words.Count == 0 && LaysOutOutOfFlowBoxAfterLines(box, blockbox))
                continue;

            // A positioned box that holds words itself, as an image does, needs no more either. The words
            // go where the box goes (InlineStaticPositions.SetPlace). They were put on the line, where
            // they counted for its baseline and its alignment, made the inline box around them content of
            // it, and began another line where they did not fit: in a 36.5px block of 8px characters and
            // 16px lines, "aaaa " and a link holding a positioned image, 8x5px, and "bbbb" were 55.8px
            // tall, "bbbb" 39.8px down, where browsers make two lines of them, 32px tall.
            if (isAbsposChild && b.Words.Count > 0)
            {
                b.RectanglesReset();
                b.MeasureWordsSize(g);
                continue;
            }

            // A <br> on lines laid out in one pass, an inline-block's or a flex or grid item's, is not
            // laid out but flowed here, so this is where it gets the height of the empty line it makes.
            if (b.IsBrElement)
                b.ResolveBrLineHeight(lineOwner: blockbox);

            // Text and a <br> have no place of their own: their words and lines say where they are. But they are moved
            // with what is around them, and kept what all the layouts before had moved them by. Whoever looks for the
            // end of some content by the boxes in it found it there: a table cell with a <br> got taller with each
            // layout and its text went up, a clamped block showed the lines after its last one, and columns got longer.
            // So they are put where the content of the block starts, which is below none of its lines.
            if (b.IsBrElement || b.Words.Count > 0 && b.IsInlineNonReplaced)
                b.Location = new PointF((float)blockbox.ClientLeft, (float)blockbox.ClientTop);

            bool isBreak = !isAbsposChild && SoftWrapOpportunities.IsBreakWithoutContent(b, SoftWrapTracker.Wraps(box));

            if (isBreak)
                line.PassBreak();

            double childSaveCurx = curx;
            double childSaveCury = cury;
            double childSaveMaxRight = maxRight;
            double childSaveMaxBottom = maxbottom;
            CssLineBox childSaveLine = line;
            var childSaveFlow = line.SaveFlowState();

            // What is left and right of the content here is so on the page as well, but on a line that runs
            // from right to left, which is laid out as its mirror image: there it is the other way round
            // (CssLineBox.IsRightToLeft).
            double leftspacing = !isAbsposChild ? line.EdgesBefore(b) : 0;
            double rightspacing = !isAbsposChild ? line.EdgesAfter(b) : 0;

            b.RectanglesReset();
            b.RestoreUnwrappedWords();
            b.MeasureWordsSize(g);

            curx += leftspacing;

            if (b.Words.Count > 0)
            {
                // The line height of the box the words are in, or its font's height,
                // which ILayoutFont gives in CSS pixels, where that is 0.
                double boxLineHeight = box.ActualLineHeight > 0
                    ? box.ActualLineHeight
                    : box.ActualFont.Height;

                // CSS2.1 §10.8.1: every line is at least as tall as the block's line height (the
                // "strut"), however small that of the text on it is. A line was as tall as the smaller
                // of the two here, and only spread to the strut's height once the lines were broken
                // (CreateLineBoxes), so text went on beside a float that its lines were below: in a
                // block of 24px lines, a span with `line-height: 12px` had six lines beside a float
                // 72px tall, where browsers have three. The strut of a block with `line-height: 0` has
                // no height (ZeroLineHeightStrutBottom), and leaves the line to the text on it.
                double strutLineHeight = blockbox.ActualLineHeight > 0
                    ? blockbox.ActualLineHeight
                    : Math.Min(boxLineHeight, blockbox.ActualFont.Height);

                // CSS2.1 §10.8: the line the words land on is as tall as the line height of
                // the box they are in, and of the box holding them where that is taller: a span
                // holding its own text, with a taller line height than its parent's. A
                // replaced box's line height does not apply to it. A float that reaches any of
                // that height is beside the line (§9.5).
                double lineHeight = Math.Max(strutLineHeight,
                    b.IsImage ? boxLineHeight : Math.Max(boxLineHeight, b.ActualLineHeight));

                // The space before the text, which takes room only where it does not collapse.
                double spaceBefore = 0;
                if (LayoutBoxUtils.IsBoxHasWhitespace(b))
                {
                    if (CollapsesSpaces(b))
                    {
                        spaceBefore = line.AddCollapsibleSpace(b, box.ActualWordSpacing, curx);
                    }
                    else
                    {
                        spaceBefore = box.ActualWordSpacing;
                        line.Justification?.AddSpace();
                    }
                }

                // A text that does not wrap goes to the next line whole when it does not fit, and so
                // does an image, where the line may break before them (MayBreakBefore): not after what
                // comes before them in a box that does not wrap either, as text and images in a
                // `white-space: nowrap` block do.
                //
                // Nor do they where the line holds nothing yet: what comes first on a line stays on it,
                // and overflows it, or moves it down below the floats (below). The box went to the next
                // line wherever a float, a text-indent or left padding had put it past the line's start,
                // and left an empty one: a link with a floated icon and a title too long for its block
                // was a line lower than browsers have it.
                //
                // What is at the line's start or left of it is on the line all the same: an empty
                // inline-block, or text that a negative text-indent or margin takes back there. A box
                // after it was taken for the first on the line, and overflowed it: in an 80px block with
                // a text-indent of -50px, a nowrap span holding "bbbb cccc dddd" after "aaa " stayed on
                // the first line, where browsers put it on the second.
                //
                // CSS Text 3 §5.1: nor where nothing in the text lets it break, at the edge of an
                // element inside a word (SoftWrapOpportunities). "aaa" then a nowrap span holding "bbb"
                // went on two lines of a 30px block, where browsers keep "aaabbb" on one.
                //
                // A `white-space: pre` box does not wrap either, up to the first line break it
                // keeps, and goes to the next line whole in the same way. It stayed where it
                // started: "x " then a pre span holding "aaa" and a span holding "bbb" kept
                // "aaabbb" beside "x", past the side of a 50px block, where browsers break at the
                // space.
                bool isPlacedWhole = SoftWrapOpportunities.IsPlacedWhole(b);
                bool staysWhole = isPlacedWhole || !SoftWrapTracker.Wraps(b);
                bool wrapsWhole = false;

                // CSS 2.1 §9.5: what has to fit is all that the line may not break off from the box
                // (UnbrokenRun), and it has to fit beside the floats, too. Where it does not, the box
                // goes to the next line, or the line moves below them, as with a word (below): the
                // box's first word takes the width of all that to the float checks, also at the start
                // of a line. The box alone was measured, and only against the block's side, and the
                // text joined to it, which may not wrap by itself, ran on over the floats: in a 100px
                // block, a nowrap span holding "aaa" then a span holding "bbbbbbb" were drawn over a
                // 50px right float, where browsers put them below.
                double wholeWidth = 0, wholeRunWidth = 0;

                if (staysWhole && (LineHoldsContent(line)
                    ? MayBreakBefore(line, b) || MayBreakWordBefore(line, b)
                    : InlineFloats.AreBeside(line)))
                {
                    // The space before the first word, which curx is not past yet, has to fit as well
                    // where the line may break before it: " bar" after "foo" and a <wbr> went past the
                    // edge of a 50px block. After text it may not (§5.1), and browsers let the box
                    // overflow the line there. It is broken here all the same, and what fits is held to
                    // the words and the space at their end, as before.
                    bool breaksBefore = !LineHoldsContent(line) || line.MayBreakBefore(isPlacedWhole ? null : b.Words[0]);
                    double left = breaksBefore ? curx + spaceBefore : curx;
                    double right = BandRightAt(blockbox, cury, lineHeight, limitRight) - line.FloatShift;

                    wholeRunWidth = wholeWidth = WidthToLineBreak(b, out bool lineBreak);

                    if (!lineBreak)
                    {
                        wholeWidth += rightspacing;
                        wholeRunWidth = wholeWidth + (breaksBefore
                            ? UnbrokenRun.After(g, line, b, right - left - wholeWidth)
                            : b.Words[^1].ActualWordSpacing);
                    }

                    wrapsWhole = LineHoldsContent(line) && left + wholeRunWidth > right + FitTolerance;
                }

                curx += spaceBefore;

                // CSS Text 3 §5.5: `overflow-wrap` lets a word break anywhere if it does not fit on a line. It is broken where its
                // line ends, so it can begin and go on in other elements, and needs no room for all of it beside a float. It was
                // broken before that was known, for the width of the block and each text by itself: in a 40px block, in a font
                // whose characters are 8px wide, "abcd<b>efgh</b>" ran out of it. A block with no width breaks none, as before.
                bool breaksWords = b.BreaksWordsAnywhere && limitRight > startx;

                for (int wordIndex = 0; wordIndex < b.Words.Count; wordIndex++)
                {
                    var word = b.Words[wordIndex];

                    // The word may yet wrap, so the line it would start on is only certain to be
                    // as tall as the block's line height, which every line has; the rest goes to
                    // the line the word lands on, below. All of it here left the line before a
                    // wrapped word that tall too: a link with a taller line height whose first
                    // word went to the next line made the line above it as tall.
                    if (maxbottom - cury < strutLineHeight)
                        maxbottom += strutLineHeight - (maxbottom - cury);

                    // CSS2.1 §10.8: The "strut" — each line box has a minimum
                    // height from the block container's font and line-height.
                    // For replaced inline elements (images), apply the block
                    // container's strut so that baseline alignment pushes the
                    // image down when the font is larger than the image.
                    double strutHeight = 0;

                    // CSS2.1 §10.8.1: it is the *margin* box of an inline replaced element that
                    // sits on the baseline, so its vertical margins take part in the line the
                    // same way its horizontal ones take part in the advance. They were dropped —
                    // the image was placed at the line's top and the line closed at the image's
                    // own bottom — so a thumbnail with `margin: 3px` (MediaWiki puts that on
                    // every one) sat 3px too high in a wrapper 6px too short.
                    double imageMarginTop = word.IsImage ? ImageWordMarginTop(word) : 0;
                    double imageMarginBottom = word.IsImage ? ImageWordMarginBottom(word) : 0;
                    double imageMarginBoxHeight = word.Height + imageMarginTop + imageMarginBottom;

                    if (word.IsImage)
                    {
                        strutHeight = blockbox.ActualLineHeight;

                        if (strutHeight <= 0)
                            strutHeight = blockbox.ActualFont.Height;

                        if (maxbottom - cury < strutHeight)
                            maxbottom += strutHeight - (maxbottom - cury);
                    }

                    // CSS Text §5.1: a line box may not be broken before its
                    // first inline content. An unbreakable word wider than the
                    // line stays on the (otherwise empty) line and overflows;
                    // it must not be pushed to a phantom second line, which
                    // would double the block's height (WPT max-height-109: a
                    // 3000px Ahem word in a 200px line was wrapping to a second
                    // line, so #red-parent grew to ~400px and red showed above
                    // the green). With no word on the current line, and no box
                    // placed on it whole, as an inline-block is, this word is
                    // the first on it (LineHoldsContent). Such a box
                    // did not count, so a word after an inline-block that it
                    // did not fit beside never wrapped and ran on past the
                    // block's edge: in a 100px block, "abcdefgh" after a 90px
                    // inline-block stayed 90px in, where browsers put it on
                    // the next line.
                    bool lineHasContent = LineHoldsContent(line);
                    double lineRight = BandRightAt(blockbox, cury, lineHeight, limitRight) - line.FloatShift;

                    // An image counts as spaces (IsSpaces), but it is content like a word, and wraps like one.
                    bool isSpaces = word.IsSpaces && !word.IsImage;

                    // CSS Text 3 §5.1, §5.2: a line breaks only where the text lets it, and the edge
                    // of an element inside a word is no such place (SoftWrapOpportunities). What has
                    // to fit where the line may break is the word up to where it may next break, so
                    // a box's last word is measured on into the boxes after it; and a word the line
                    // may not break before stays on its line, and overflows it. The flow broke the
                    // line before any word that did not fit: in a 30px block, "aaa<b>bbb</b>" went
                    // on two lines, and in a 50px one "x aaa<b>bbb</b>" kept "aaa" beside "x" and
                    // put "bbb" on the next line, where browsers keep "aaabbb" together, on the
                    // first line and on the second. So is one that ends in a hyphen: the line may
                    // break after it, but not before the edge of the element that ends there, nor
                    // where white space that does not wrap comes next.
                    //
                    // The word is measured on only where the line may break before it, or it starts
                    // the line, and where that can matter: where it fits by itself, or floats may
                    // move its line down for it (below). Measured from every box it crosses, a word
                    // thousands of elements long would take time that grows with the square of their
                    // number.
                    //
                    // Spaces that `pre-wrap` keeps stay on their line, and hang at its end (§4.1.3). So did
                    // an image in a `pre-wrap` or `pre-line` block, whatever room it had: in 80px, one of
                    // 48px after "aaaaaa " ran out at the right, where browsers put it on the second line.
                    //
                    // Where the word itself can break, what ends after it is on the line with its last character.
                    double closing = !breaksWords ? rightspacing
                        : wordIndex == b.Words.Count - 1 && !word.HasSpaceAfter ? rightspacing + InlineFloats.SidesEndingAfter(b, line)
                        : 0;
                    bool isWhole = wordIndex == 0 && wholeWidth > 0;
                    double ownWidth = isWhole ? wholeWidth : word.Width + closing;
                    double runWidth = isWhole ? wholeRunWidth : ownWidth;
                    bool wrapWord = false;

                    if (SoftWrapTracker.Wraps(b) && (wordIndex > 0 || !isPlacedWhole)
                        && (b.WhiteSpace != CssConstants.PreWrap || !isSpaces)
                        && (b.WhiteSpace != CssConstants.PreLine || !isSpaces))
                    {
                        bool runGoesOn = wordIndex == b.Words.Count - 1 && !word.HasSpaceAfter && !word.IsLineBreak;
                        bool floats = InlineFloats.AreBeside(line);
                        double toEnd = word.Width + rightspacing;

                        if (!lineHasContent)
                        {
                            if (runGoesOn && floats)
                                runWidth = toEnd + UnbrokenRun.After(g, line, b, lineRight - curx - toEnd);
                        }
                        else if ((runGoesOn || curx + runWidth > lineRight + FitTolerance)
                            && (wordIndex > 0 || MayBreakBefore(line, b) || !breaksWords && MayBreakWordBefore(line, b)))
                        {
                            if (runGoesOn && (curx + runWidth <= lineRight + FitTolerance || floats))
                                runWidth = toEnd + UnbrokenRun.After(g, line, b, lineRight - curx - toEnd);

                            wrapWord = curx + runWidth > lineRight + FitTolerance;
                        }
                        else if (breaksWords && curx + runWidth > lineRight + FitTolerance && MayBreakWordBefore(line, b))
                        {
                            wrapWord = curx + b.LeastWidth(g, word, closing) > lineRight + FitTolerance;
                        }
                    }

                    if (wrapWord || word.IsLineBreak || wrapsWhole)
                    {
                        wrapsWhole = false;

                        // An inline box whose first word this is starts on the new line, its left
                        // margin, border and padding before the word. The block's own are in startx
                        // already, and an inline box's later lines start without them (CSS Fragmentation
                        // 3 §5.4, box-decoration-break: slice). Every wrapped line in a block's first
                        // child took them again, so a padded or bordered block, or a blockquote, set
                        // its second and later lines in by its own edge a second time.
                        double edges = word.IsImage || word.Equals(b.FirstWord) ? leftspacing : 0;

                        if (box != blockbox && b == box.Boxes[0] && !word.IsLineBreak && word == b.Words[0])
                            edges += line.EdgesBefore(box);

                        BreakLine(
                            g, b, word.IsLineBreak, linespacing, lineHeight, startx, limitRight, lineRight, breaksWords ? 0 : runWidth, edges,
                            ref line, ref curx, ref cury, ref maxbottom);
                        lineHasContent = false;
                    }

                    // CSS2.1 §9.5: a line box beside floats too narrow for its first content is
                    // shifted down until the content fits or no float is beside it. Only a line
                    // that wrapped was: the first word on the block's first line, or after a
                    // <br>, stayed beside a float it did not fit beside and ran on across the
                    // float's side, where browsers put it below the float. The first content is the
                    // word up to where the line may break in it, as above. On a line that wrapped, it
                    // goes after the left edges of the inline boxes and beside the floats that came
                    // along with it. An image also needs room, even though its word has no text.
                    if ((isWhole || !word.IsLineBreak && !isSpaces) && !lineHasContent)
                    {
                        if (breaksWords && curx + runWidth > BandRightAt(blockbox, cury, lineHeight, limitRight) - line.FloatShift)
                            runWidth = ownWidth = b.LeastWidth(g, word, closing);

                        DropLine(
                            g, line, lineHeight, startx, limitRight, runWidth, ownWidth,
                            ref curx, ref cury);
                    }

                    if (breaksWords && !word.IsLineBreak && !isSpaces)
                    {
                        double room = BandRightAt(blockbox, cury, lineHeight, limitRight) - line.FloatShift - curx + FitTolerance;

                        if (word.Width + closing > room)
                        {
                            b.BreakWord(g, wordIndex, room);
                            word = b.Words[wordIndex];
                        }
                    }

                    if (maxbottom - cury < lineHeight)
                        maxbottom += lineHeight - (maxbottom - cury);

                    line.ReportExistanceOf(word);

                    word.Left = curx;

                    // CSS2.1 §10.8.1: Replaced inline elements (images) are
                    // baseline-aligned by default — the bottom of the replaced
                    // element sits on the baseline.  The baseline position
                    // within the strut is at the font's ascent from the top.
                    if (word.IsImage && strutHeight > imageMarginBoxHeight)
                    {
                        double baseline = blockbox.ActualFont.Ascent;
                        word.Top = Math.Max(cury, cury + baseline - imageMarginBoxHeight) + imageMarginTop;
                    }
                    else
                    {
                        word.Top = cury + imageMarginTop;
                    }

                    if (!box.IsFixed)
                    {
                        word.BreakPage();
                    }

                    curx = word.Left + word.FullWidth;

                    // A forced break starts the line it is put on, which holds nothing yet.
                    if (!word.IsLineBreak)
                        line.ReportContent(word);

                    maxRight = Math.Max(maxRight, word.Right);
                    maxbottom = Math.Max(maxbottom, InlineWordLineBoxBottom(word));

                    // CSS2.1 §10.8: a baseline-aligned inline replaced element
                    // (image) sits with its bottom on the baseline, so the line
                    // box still extends below it by the strut's below-baseline
                    // descent. InlineWordLineBoxBottom returns only the image
                    // bottom (the baseline); without adding that descent the next
                    // wrapped line starts too high and the error accumulates down
                    // the block (CSS2 visudet/replaced-elements-*).
                    if (word.IsImage
                        && (word.OwnerBox == null
                            || string.IsNullOrEmpty(word.OwnerBox.VerticalAlign)
                            || word.OwnerBox.VerticalAlign == CssConstants.Baseline))
                    {
                        maxbottom = Math.Max(maxbottom,
                            word.Bottom + imageMarginBottom + StrutDescent(blockbox));
                    }
                }
            }
            else
            {
                // Determine if this child should use inline-block sizing:
                // 1. Explicit display:inline-block
                // 2. display:inline-flex / inline-grid (inline-level flex/grid)
                // 3. Direct child of a flex/grid container (all children
                //    become flex/grid items with shrink-to-fit sizing per
                //    CSS Flexbox §4 / CSS Grid §6; since Broiler lacks a
                //    true flex/grid engine, use FlowInlineBlock as a
                //    reasonable approximation)
                bool useInlineBlockFlow = FlowsAsInlineBlock(b, box);

                if (useInlineBlockFlow)
                {
                    // CSS 2.1 §10.3.9/§10.6.6: Inline-block boxes are laid
                    // out as blocks internally, then placed atomically in
                    // the inline flow (like replaced inline elements).
                    FlowInlineBlock(g, blockbox, b, limitRight, linespacing, startx,
                        leftspacing, rightspacing,
                        ref line, ref curx, ref cury, ref maxRight, ref maxbottom);

                    // CSS Flexbox §9.4: flex-direction:column stacks items
                    // vertically — force a line break after each flex item so
                    // the next item starts on a new row.
                    if (box.Display is "flex" or "inline-flex" or "grid" or "inline-grid"
                        && box.FlexDirection is "column" or "column-reverse")
                    {
                        cury = maxbottom;
                        curx = startx;
                        line = new CssLineBox(blockbox) { FlowTop = cury, FlowLeft = curx, IsRightToLeft = line.IsRightToLeft };

                        // The item's right margin, border and padding end the line the item was
                        // on. The next line starts at the content edge, so they are not carried
                        // onto it. Adding them after the break put every item after a padded one
                        // that far to the right; a stretched item then overflowed the container by
                        // as much, and one as wide as the container no longer fit its line and
                        // wrapped a line's descent further down.
                        rightspacing = 0;
                    }
                }
                else
                {
                    // Block-level child inside inline flow: force a line break
                    // before and after the block (CSS2.1 §9.2.1.1 anonymous
                    // block boxes).  This ensures elements like <p> inside an
                    // inline <form> start on their own line.
                    //
                    // CSS2.1 §10.3.7/§10.6.4: An out-of-flow positioned child
                    // is laid out here only to establish its *static position*
                    // — the place a hypothetical inline box would occupy had
                    // the element been in flow.  It must therefore be placed at
                    // the current inline cursor, NOT forced onto its own line.
                    // (The surrounding flow state is restored after the child,
                    // so this break would be discarded anyway, but skipping it
                    // keeps the static position on the current line.)
                    if (b.IsBlock && !isAbsposChild)
                    {
                        if (curx > line.FlowLeft || maxbottom > cury)
                            BeginLineAfterBlock(g, b, startx, ref line, ref curx, ref cury, ref maxbottom);
                    }

                    FlowBox(g, blockbox, b, limitRight, linespacing, startx, ref line, ref curx, ref cury, ref maxRight, ref maxbottom);

                    if (b.IsBlock && !isAbsposChild)
                        BeginLineAfterBlock(g, b, startx, ref line, ref curx, ref cury, ref maxbottom);
                }
            }

            curx += rightspacing;

            if (isBreak)
                line.PassBreak();

            // CSS2.1 §9.6.1: Restore flow state after an absolutely/fixed
            // positioned child so it does not affect siblings or parent
            // content height.  This includes the current line (`line`) and
            // block-axis cursor (`cury`): a block-level out-of-flow child
            // triggers the block line-break logic above to establish its
            // static position, but that break must not push subsequent
            // in-flow inline siblings onto a new line.
            if (isAbsposChild)
            {
                curx = childSaveCurx;
                cury = childSaveCury;
                maxRight = childSaveMaxRight;
                maxbottom = childSaveMaxBottom;
                line = childSaveLine;

                // Nor do its words and white space count as the line's (see CssLineBox.TrailingSpace):
                // text in a visually hidden span that ends in a space moved an icon after the span
                // back over the word before it.
                line.RestoreFlowState(childSaveFlow);
            }
        }

        // CSS 2.1 §10.3.1, §10.6.1: `width` and `height` do not apply to an inline, non-replaced
        // box, which is as wide as what it holds and as tall as its line height; only a replaced
        // one, an <svg> or a <canvas> laid out inline, takes them. Every inline box took them here:
        // the empty <source width="84" height="29"> of a <picture> took 84px of its line, a span
        // holding "xy" with `width: 84px` was 84px wide, and a line wrapping after a span with
        // `height: 50px` started 50px down, where browsers give the first nothing, the second the
        // width of "xy", and start the line 20px down.
        bool takesSize = !box.IsInlineNonReplaced || box.IsReplaced;

        // An empty line is as tall as the <br> that makes it, also where that is laid out as a block of its own.
        if (box.IsBrElement && maxbottom - startY < box.ActualHeight)
        {
            maxbottom = startY + box.ActualHeight;
            line.EmptyLineBreak = box;
        }

        // The block's last line ends where its content does, not where a height takes the block's bottom:
        // the floats that go below the line begin there, and it is aligned beside those that reach it above
        // that (EdgesBesideFloats). In a 100px high block a single 20px line would go by the floats below it.
        if (box == blockbox)
            EndLine(g, line, blockbox, ref maxbottom);

        // handle height setting
        // The block whose lines these are gets its height once they are laid out, and none of them goes by it.
        if (takesSize && box != blockbox && maxbottom - startY < box.ActualHeight)
            maxbottom += box.ActualHeight - (maxbottom - startY);

        // handle width setting
        // CSS 2.1 §10.3.9: inline-block boxes handle their own sizing in
        // FlowInlineBlock — do not register them here when processing
        // their own internal content (box == blockbox).
        if (takesSize && box.IsInline && box != blockbox && 0 <= curx - startX && curx - startX < box.ActualWidth)
        {
            // hack for actual width handling
            curx += box.ActualWidth - (curx - startX);
            line.Rectangles.Add(box, new RectangleF((float)startX, (float)startY, (float)box.ActualWidth, (float)box.ActualHeight));
            line.ReportContent(box);
        }
        else if (box.IsInline && box != blockbox && !line.Rectangles.ContainsKey(box)
            && !InlineBoxHasInFlowContent(box))
        {
            // CSS Inline Layout §3 (invisible line boxes): an inline box whose only content
            // is out of flow — or which is empty — advances the inline cursor by nothing, so
            // the branch above (which pads a partially-filled inline out to its ActualWidth)
            // never records it and its position defaults to the document origin. Record its
            // line position on Location rather than as a line rectangle: a rectangle would make
            // the (otherwise empty, invisible) line box count as content and gain strut height,
            // shifting following blocks. Location leaves the line invisible while still giving
            // the box a real origin for getBoundingClientRect and, crucially, for an absolutely
            // positioned descendant that uses this inline as its containing block (which reads
            // Location when the inline has no line rectangles). WPT
            // css/css-inline/empty-span-scroll: an empty relative <span> holds the
            // scrollIntoView target, which must land on the line, not at the origin.
            //
            // Its `vertical-align` raises or lowers it there, too, and what is placed in it: at
            // `top: 0` in a <sup> alone on its line, a box stood 6px too low.
            box.Location = new PointF((float)startX, (float)(startY + ParentBaselineShift(box) + BaselineShift(box)));

            // Its rectangle comes once the line is placed, if the line holds anything else
            // (PlaceEmptyInlineBoxes). A run of white space the flow collapsed is text, not an
            // inline box of its own: it has nothing to paint, and nothing to add to the boxes
            // around it.
            if (!IsInAbsposSubtree(box, blockbox) && !(box.HtmlTag == null && box.Text.Length > 0))
                line.EmptyInlineBoxes.Add(new EmptyInlineBox(box, startSpace, line.ContentCount, startX, startOpportunities));
        }

        // handle box that is only a whitespace, which takes room only where it does not collapse
        if (box.Text.Length > 0 && box.Text.Span.IsWhiteSpace() && !box.IsImage && box.IsInline && box.Boxes.Count == 0 && box.Words.Count == 0)
        {
            double space = CssBoxHelper.LoneSpaceWidth(box);

            if (CollapsesSpaces(box))
            {
                curx += line.AddCollapsibleSpace(box, space, curx);
            }
            else
            {
                // Only collapsible white space goes at the end of a line, or with the space before it
                // (CSS Text 3 §4.1). A space that break-spaces keeps stays before an empty box after
                // it, and between two spaces that collapse.
                curx += space;
                line.ReportKeptSpace(box);
            }
        }

        // hack to support specific absolute position elements
        if (box.Position == CssConstants.Absolute)
        {
            curx = localCurx;
            maxRight = localMaxRight;
            maxbottom = localmaxbottom;

            // AdjustAbsolutePosition shifts the box's words by its own left/top so
            // an abspos child laid out at the *parent's* inline cursor (its static
            // position) lands at its CSS offset. But when the box flows its OWN
            // content (box == blockbox) AND PerformLayoutImp already advanced its
            // Location to the final left/top offset (AbsposLocationFinalized), the
            // words were flowed from startx = box.Location.X = the final origin, so
            // re-adding left/top would double the inset — painting content at ~2× the
            // offset while the border/background paint at the correct origin (auto-
            // sized abspos with inline content, e.g. css-anchor-position anchored
            // labels, issue #1163). Boxes that keep their static Location (e.g.
            // native form controls) still rely on the adjustment.
            //
            // Nor is a box that flows its own content moved when its `top` and `left` are both
            // auto: PerformLayoutImp put it at its static position with its margins, and its
            // words were flowed from there, so AdjustAbsolutePosition, which has no offset to
            // add, added its margins a second time. A box with `margin-top: 10px` drew its text
            // 10px below its content top; one with a negative margin drew it above, which the
            // lines, measured from where the flow put them, took for content raised above them.
            if (!(box == blockbox && (box.AbsposLocationFinalized || HasAutoTopAndLeft(box))))
                AdjustAbsolutePosition(box, 0, 0);
        }

        box.LastHostingLineBox = line;

        if (box != blockbox && box.IsInline)
            line.Close(box);
    }

    /// <summary>
    /// The flow comes to the base of <paramref name="column"/>: lays its annotation out, on one line, from where
    /// <see cref="RubyLine"/> moves it to its place.
    /// </summary>
    private static void BeginRuby(ILayoutEnvironment g, CssBox blockbox, RubyColumn column, double x, double y)
    {
        blockbox.HoldsRuby = true;
        column.BeginLayout();
        column.Base.MeasureWordsSize(g);

        // The line is none of the block's.
        var line = new CssLineBox(blockbox);
        blockbox.LineBoxes.RemoveAt(blockbox.LineBoxes.Count - 1);

        CssBox annotation = column.Annotation;
        annotation.RectanglesReset();
        double left = line.EdgesBefore(annotation), right = line.EdgesAfter(annotation), maxRight = 0, maxBottom = 0;
        x += left;
        FlowInlineBlock(g, blockbox, annotation, limitRight: 1e6, linespacing: 0, blockbox.ClientLeft, left, right,
            ref line, ref x, ref y, ref maxRight, ref maxBottom, staysHere: true);
    }

    /// <summary>
    /// Whether an absolutely or fixed positioned box in <paramref name="parent"/> is laid out by
    /// <see cref="LayoutOutOfFlowInlineDescendants"/> once <paramref name="blockbox"/>'s lines are
    /// placed: whether every box from <paramref name="parent"/> up to the block is one that walk
    /// descends through, an inline box, in the flow, or an anonymous one.
    /// </summary>
    private static bool LaysOutOutOfFlowBoxAfterLines(CssBox parent, CssBox blockbox)
    {
        for (var box = parent; box != blockbox; box = box.ParentBox)
        {
            if (box == null || box.Display == CssConstants.None || box.Float != CssConstants.None || box.IsBlock
                || box.Position is CssConstants.Absolute or CssConstants.Fixed
                || (box.Display != CssConstants.Inline && box.Kind != BoxKind.Anonymous))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Puts <paramref name="box"/>, a positioned one that holds words itself, as an image does, at its
    /// static position (CSS2.1 §10.3.7, §10.6.4), as large as they are.
    /// </summary>
    /// <remarks>
    /// <see cref="LayoutOutOfFlowInlineDescendants"/> lays the box out from there, with its insets, but
    /// not in a block that is on the lines itself, as one in an inline box of an inline-block. There the
    /// box stays at this place.
    /// </remarks>
    internal static void PlaceAtStaticPosition(CssBox box, InlineStaticPosition place)
    {
        double width = box.ActualBorderLeftWidth + box.ActualPaddingLeft + box.ActualPaddingRight + box.ActualBorderRightWidth;
        double height = 0;

        foreach (var word in box.Words)
        {
            width += word == box.Words[^1] ? word.Width : word.FullWidth;
            height = Math.Max(height, word.Height);
        }

        double left = place.IsRightToLeft ? place.X - RightMargin(box) - width : place.X + LeftMargin(box);

        box.Location = new PointF((float)left, (float)(place.Y + box.ActualMarginTop));
        box.Size = new SizeF((float)width, (float)height);
        PlaceOwnWords(box);
    }

    /// <summary>
    /// Puts the words that <paramref name="box"/>, a positioned one, holds itself in a row at the start of
    /// its content. The height of an image's word has the padding and border above and below it in it
    /// (<see cref="MeasureImageSize"/>), so that one starts where the box does.
    /// </summary>
    private static void PlaceOwnWords(CssBox box)
    {
        double left = box.Location.X + box.ActualBorderLeftWidth + box.ActualPaddingLeft;
        double top = box.Location.Y
            + (box.IsImage ? 0 : box.ActualBorderTopWidth + box.ActualPaddingTop + HalfLeading(box));

        foreach (var word in box.Words)
        {
            word.Left = left;
            word.Top = top;
            left += word.FullWidth;
        }
    }

    /// <summary>
    /// True when an inline box contributes in-flow content to its line — its own words,
    /// or an in-flow child box (a nested inline, an inline-block, or a block-in-inline).
    /// Children that are out of flow (<c>display:none</c>, floated, or absolutely/fixed
    /// positioned) do not count: an inline whose only content is such a child is an empty
    /// (invisible) line box that still occupies a zero-width position on its line.
    /// </summary>
    internal static bool InlineBoxHasInFlowContent(CssBox box)
    {
        if (box.Words.Count > 0)
            return true;

        foreach (var child in box.Boxes)
        {
            if (child.Display == CssConstants.None
                || child.Float != CssConstants.None
                || CssBoxHelper.IsOffTheLines(child))
                continue;

            // An anonymous inline text run that collapsed to nothing — whitespace-only or
            // empty, with no words and no children of its own — contributes no rectangle to
            // the line, so it must not mask an otherwise-invisible inline box. Without this,
            // the whitespace an author leaves around an out-of-flow child (e.g. the newlines
            // between a relative <span> and its abspos target) counts as content, and the
            // empty-inline branch in FlowBox never records the span's flow position — it
            // defaults to the document origin, so the target (and scrollIntoView to it) lands
            // at 0 instead of on its line. WPT css/css-inline/empty-span-scroll.
            if (child.HtmlTag == null
                && child.Words.Count == 0
                && child.Boxes.Count == 0
                && (child.Text.IsEmpty || child.Text.Span.IsWhiteSpace()))
                continue;

            return true;
        }
        return false;
    }

    /// <summary>
    /// True when a grid container has at least one in-flow grid item that is an
    /// inline-level replaced element (an <c>&lt;img&gt;</c>). Such an item's word
    /// is positioned by the container's line-box flow, not by the item's own
    /// <see cref="CssBox.PerformLayout"/>, so the per-item block layout path in
    /// <see cref="FlowInlineBlock"/> would leave it orphaned and unpainted. When
    /// this is true the grid is instead laid out through the inline formatting
    /// context (<see cref="CreateLineBoxes"/>), matching the block-level grid path.
    /// </summary>
    private static bool GridHasInlineReplacedItem(CssBox grid)
    {
        foreach (var child in grid.Boxes)
        {
            if (child.Display == CssConstants.None
                || child.Position is CssConstants.Absolute or CssConstants.Fixed)
                continue;

            if (child.IsImage && child.IsInline)
                return true;
        }
        return false;
    }

    /// <summary>
    /// CSS 2.1 §10.3.9 / §10.6.6: Lay out an inline-block box as a
    /// block internally, then place it atomically in the inline flow.
    /// The inline-block establishes a new block formatting context for
    /// its children while participating in the parent's inline
    /// formatting context as a single opaque box. Where <paramref name="staysHere"/>, a box with
    /// vertical text stays where it is laid out, whether the line has room for it or not.
    /// </summary>
    private static void FlowInlineBlock(ILayoutEnvironment g, CssBox blockbox, CssBox b,
        double limitRight, double linespacing, double startx,
        double leftspacing, double rightspacing,
        ref CssLineBox line, ref double curx, ref double cury,
        ref double maxRight, ref double maxbottom, bool staysHere = false)
    {
        b.IsFlowedWithItsContainer = b.ParentBox != blockbox;

        // An item with vertical text in a column without is sized and laid out by the column.
        if (b.ParentBox!.LayOutVerticalColumnItem(
            g, b, left: curx - b.ActualBorderLeftWidth - b.ActualPaddingLeft, top: cury + b.ActualMarginTop))
        {
            b.IsFlowedWithItsContainer = false;

            line.Rectangles[b] = new RectangleF(b.Location.X, b.Location.Y,
                b.Size.Width, (float)(b.ActualBottom - b.Location.Y));
            line.ReportContent(b);

            curx = b.Location.X + b.Size.Width - b.ActualBorderRightWidth - b.ActualPaddingRight;
            maxRight = Math.Max(maxRight, b.Location.X + b.Size.Width);
            maxbottom = Math.Max(maxbottom, b.ActualBottom + b.ActualMarginBottom);
            return;
        }

        // A box with vertical text is laid out on its side from here until it is turned below, and has its padding and
        // borders there, as a block has (CssBox.PerformLayout). On this line it has those of the page, and on one that
        // runs from right to left the right ones first (CssLineBox.EdgesBefore).
        double edgesBefore = b.ActualBorderLeftWidth + b.ActualPaddingLeft;
        double edgesAfter = b.ActualBorderRightWidth + b.ActualPaddingRight;

        if (line.IsRightToLeft)
            (edgesBefore, edgesAfter) = (edgesAfter, edgesBefore);

        using var frame = b.IsLaidOutOnItsSide ? new CssBoxProperties.VerticalFrameLayout() : null;

        double containerWidth = ContainerWidthOnLine(blockbox, b);
        double ibBoxWidth = MeasureWidthOnLine(g, b, containerWidth, roomOnLine: limitRight - startx - leftspacing - rightspacing,
            roomLeft: limitRight - curx - rightspacing, out double? replacedContentHeight);

        // --- Line wrap check ---
        // How wide vertical text is, only its layout tells: it is put on its line once it is turned, below.
        if (frame is null)
        {
            FindLineWithRoom(g, blockbox, b, ibBoxWidth, limitRight, linespacing, startx, leftspacing,
                ref line, ref curx, ref cury, ref maxbottom);
        }

        double ibBorderLeft = curx - edgesBefore;
        double lineHeight = blockbox.ActualLineHeight > 0 ? blockbox.ActualLineHeight : blockbox.ActualFont.Height;

        // --- Position and size the inline-block ---
        b.Location = new PointF((float)ibBorderLeft, (float)(cury + b.ActualMarginTop));
        b.Size = new SizeF((float)ibBoxWidth, 0);
        b.ActualBottom = b.Location.Y;
        b.WaitsForItsColumn = !b.IsFlowedWithItsContainer && blockbox.FlexesBeforeLayout(b);
        b.ForgetWaitingContent();
        b.LaidOutAtItsHeight = b.Display is "flex" or "inline-flex" && !b.HeightPercentageResolvesToAuto();
        b.NoteReferencesToItsHeight();

        if (replacedContentHeight is null)
            PreResolvePercentageHeight(b, containerWidth);

        b.HasUnfinishedContent = false;
        b.HeightBeforeItsRowsFlexed = null;

        // --- Lay out children inside the inline-block ---
        // CSS Flexbox §5.4: a flex container lays its items out, and paints them, in order-modified
        // document order, and a grid container places its items in it. LayoutBlockChildren sorts a
        // block-level container's children into it before laying them out; a container laid out
        // here was left in document order, so `order` did nothing in an inline-flex or inline-grid
        // container, or in a flex or grid container that is itself an item laid out this way.
        if (b.Display is "flex" or "inline-flex" or "grid" or "inline-grid")
            b.ApplyOrderModifiedDocumentOrder();

        if (b.WaitsForItsColumn)
        {
            // Its column lays it out once it has flexed it, and takes no more than its width from here.
        }
        else if (TryResolveAtomicInlineSpecifiedHeight(b, containerWidth, out _)
            && b.LeavesItsContentToALaterLayout(isOnALine: true))
        {
            // It is as tall as it says, whatever is in it.
        }

        // `inline-flex` is a flex container in every way that matters here — only its outer display
        // differs, and this method is precisely the path an inline-level box arrives on. Testing
        // for `flex` alone meant an inline-flex container never ran the flex algorithm at all: its
        // items were flowed as ordinary inline-block content, so nothing sized them from the
        // container's cross size and nothing distributed its free space. Every
        // css-flexbox/aspect-ratio-intrinsic-size test builds its case on an `inline-flex` box.
        else if (b.Display is "flex" or "inline-flex" && b.IsRowFlexContainer() && HasBlockLevelFlexItems(b))
        {
            b.PerformFlexRowLayout(g);
        }
        else if (b.Display is "grid" or "inline-grid")
        {
            // CSS Grid Level 1: Grid items should be laid out as blocks
            // (not inline-blocks) so that width:auto stretches to the
            // column width.  Use the block layout path, then apply grid
            // stacking or auto-placement to fix positioning.
            //
            // Exception: an inline replaced grid item (an <img>) is neither sized
            // nor painted by its own PerformLayout — a replaced inline element's
            // word is positioned by the *container's* line-box flow, which the
            // block path never runs, leaving the word orphaned (no container line
            // box owns it) so the image renders blank. Route such a grid through
            // the inline formatting context instead — the same CreateLineBoxes
            // path the block-level `display:grid` case in CssBox.PerformLayoutImp
            // uses — so the image's word lands in a container line box and is
            // painted; ApplyGridLayoutAfterInline then re-flows the items into
            // their tracks and re-stretches auto-width items. (WPT
            // css-grid/grid-items/grid-minimum-size-grid-items-021 and the other
            // inline-grid + <img> tests rendered blank before this.) Narrowed to
            // grids that actually contain such an item so every other grid keeps
            // its existing block-layout path.
            if (GridHasInlineReplacedItem(b))
            {
                CreateLineBoxes(g, b);
            }
            else
            {
                double childMaxBottom = b.Location.Y;

                foreach (var child in b.Boxes)
                {
                    // The grid lays it out once it knows its area (CssBox.GridItems.cs).
                    if (child.IsLaidOutInItsGridArea)
                        continue;

                    child.PerformLayout(g);
                    childMaxBottom = Math.Max(childMaxBottom, child.ActualBottom);
                }

                b.ActualBottom = childMaxBottom;
            }

            b.ApplyGridLayoutAfterInline();
        }
        else if (b.Display == CssConstants.Table || b.Display == CssConstants.InlineTable)
        {
            // A table laid out through this atomic-inline path (an `inline-table`,
            // or a `display:table` blockified into a flex/grid item, which
            // ContainsInlinesOnly routes here) must run the table formatting
            // algorithm — its row/row-group/cell/caption boxes have no standalone
            // block layout. Without this the table's children were laid out
            // individually as blocks, so the rows and cells (and their text) were
            // never positioned and a `<table>` grid item rendered empty. (WPT
            // css-grid/table-grid-item-dynamic-002.)
            CssLayoutEngineTable.PerformLayout(g, b, b.BaseUrl);
        }
        else if (LayoutBoxUtils.LaysOutOnLines(b) || InlineContentWithBrsOnly(b))
        {
            LayOutOnLines(g, b);
        }
        else if (b.Boxes.Count > 0)
        {
            b.BeginLayoutOfChildren();

            foreach (var child in b.Boxes)
                child.PerformLayout(g);

            b.EndLayoutOfChildren(g);

            // An inline-block, and a flex or grid item, establishes a block formatting context
            // (CSS2.1 §9.4.1, CSS Flexbox §3), so its content box ends at the bottom margin edge of
            // its last in-flow child: that margin cannot collapse through it (§8.3.1), including a
            // margin that has collapsed through the child from the child's own last child. Its own
            // padding and border follow (§10.6.7). This branch ended at the child's border box: a
            // `display: inline-block; padding: 40px` box holding a 20px block was 60px tall where
            // browsers make it 100, and DuckDuckGo's hero section (`padding: 40px 24px`, an h1 and
            // a p) was 56px short in any column that did not stretch it. It is the last child, as a
            // block's height ends at its last (CssBox.MarginBottomCollapse), not the lowest: after a
            // 30px block, one with margin-top: -25px and height: 10px ended an inline-block 30px
            // down, where browsers end it 15px down.
            double childMaxBottom = b.Location.Y + b.ActualBorderTopWidth + b.ActualPaddingTop;
            CssBox? lastInFlowChild = null;

            foreach (var child in b.Boxes)
            {
                // CSS 2.1 §10.6.7: absolutely positioned children are ignored in this box's auto
                // height, and a fixed one is just as out of flow (§9.6). The loop above has laid
                // them out, and an absolute one has entered the document's scrollable size there;
                // counting them here as well made the box as tall as its out-of-flow contents, and
                // its line with it, so everything below moved down by the difference. A column flex
                // container flows its items through here too, so there it moved every item after
                // this one: DuckDuckGo's viewport-tall off-canvas menu, fixed inside its relative
                // header, pushed the whole first screen one viewport down.
                if (child.Position is CssConstants.Absolute or CssConstants.Fixed)
                    continue;

                if (child.Display == CssConstants.None)
                    continue;

                // A float's margins never collapse, and the box contains the float (§10.6.7), if it does not clamp
                // its lines (see CssBox.MarginBottomCollapse).
                if (child.Float != CssConstants.None)
                {
                    if (b.ResolveLineClamp() is null)
                        childMaxBottom = Math.Max(childMaxBottom, child.OuterBottom);

                    continue;
                }

                // An inline box has no bottom of its own; see CssBox.MarginBottomCollapse.
                if (child.Display == CssConstants.Inline)
                    continue;

                lastInFlowChild = child;
            }

            if (lastInFlowChild != null)
                childMaxBottom = Math.Max(childMaxBottom, CssBox.LastInFlowChildEdge(lastInFlowChild, collapsesThrough: false));

            b.ActualBottom = childMaxBottom + b.ActualPaddingBottom + b.ActualBorderBottomWidth;

            // Nor do those of a float further in, as an image with `float: left; display: block` is, in the anonymous
            // block the host wraps it in: an inline-block around one had no height.
            b.ContainDescendantFloats();
        }

        // As for a block (CssBox.PerformLayoutImp): once the lines are there, and before the height is settled. An
        // inline-block, and an item of a flex column with a width of its own or aligned `flex-start`, showed all of its
        // lines, whatever its clamp.
        b.ApplyLineClamp(g);

        // --- Compute height ---
        double ibHeight;
        bool heightIsPercent = !string.IsNullOrEmpty(b.Height) && b.Height.Contains('%');

        // A grid item's percentage block size resolves against its grid *area*
        // (the track), which is not known here — the track pass / PlaceItemInArea
        // sizes percentage/auto grid items to their area later. So measure an
        // in-flow grid item at its content height for now instead of resolving
        // the percentage against the container *width* (the wrong basis in the
        // branch below): that basis made an auto-height grid item with
        // height:100% balloon to ~100% of the grid width and, clipped to the
        // viewport, paint a full-viewport box (WPT
        // css-grid/grid-items/whitespace-in-grid-item-001); it also handed the
        // §11 track pass an inflated block size that tripped its "did a narrowed
        // column reflow this?" guard into declining to the stacking
        // approximation. Restricted to in-flow grid items — every other box
        // (inline-block, flex item, replaced inline SVG/img, out-of-flow static
        // positions) keeps its existing sizing untouched.
        bool isInFlowGridItem =
            b.Position is not (CssConstants.Absolute or CssConstants.Fixed)
            && b.ParentBox != null
            && b.ParentBox.Display is "grid" or "inline-grid";

        // CSS Containment 2 §3.2: an atomic inline computes its height here rather than in
        // CssBox.ResolveUsedBlockHeight, so size containment has to be honoured on this path too —
        // otherwise the contents this box just laid out are measured straight back into it.
        double contentHeight = b.AppliesSizeContainment
            ? b.ContainedIntrinsicContentHeight
                + b.ActualBorderTopWidth + b.ActualBorderBottomWidth
                + b.ActualPaddingTop + b.ActualPaddingBottom
            : b.TryGetHeightOfReplacedContent(out double heightOfReplacedContent) ? heightOfReplacedContent
            : Math.Max(0, b.ActualBottom - b.Location.Y);

        if (replacedContentHeight is double settledHeight)
        {
            // Already settled with the width, constraints and all.
            ibHeight = settledHeight
                + b.ActualBorderTopWidth + b.ActualBorderBottomWidth
                + b.ActualPaddingTop + b.ActualPaddingBottom;
        }
        else if (heightIsPercent && isInFlowGridItem || b.IsTable)
        {
            // A table is as tall as its rows, which are as tall as its height by now, or more (CSS2.1 §17.5.3).
            ibHeight = contentHeight;
        }
        else if (TryResolveAtomicInlineSpecifiedHeight(b, containerWidth, out double cssHeight))
        {
            ibHeight = b.ResolveSpecifiedHeightToBorderBox(cssHeight);
        }
        // CSS Sizing 4 §4: an auto block axis takes its used size from the used
        // inline size through the box's preferred aspect ratio. An atomic
        // inline-level box computes its height here rather than in
        // CssBox.ResolveUsedBlockHeight, so the transfer has to be repeated on this
        // path — without it an outer <svg>, whose SVG children are not CSS boxes,
        // measured its content height as zero and vanished. b.Size.Width is the
        // used border-box width settled above (min-/max-width already applied), so
        // the transfer reads the same width the box is painted at.
        // As a block with a ratio, the box is no shorter than its content, unless it has a `min-height` or
        // scrolls (CSS Sizing 4 §5.1): 50px wide with a ratio of 5, and 40px of content, it was 10px tall.
        // With `fit-content`, `min-content` or `max-content` it is as tall as its ratio has it without a `width`, too.
        else if (CssBox.IsIntrinsicSizingHeightKeyword(b.Height) || b.TryGetAspectRatioBlockHeight(out _))
        {
            ibHeight = Math.Max(b.HeightByContent(contentHeight), b.LeastHeightBesideItsRatio(contentHeight));
            b.NoteHeightOfItsRatio(ibHeight, contentHeight);
        }
        else
        {
            ibHeight = contentHeight;
        }

        b.IsFlowedWithItsContainer = false;
        b.HeightBeforeItsLimits = b.HeightBeforeItsRowsFlexed ?? ibHeight;

        // CSS 2.1 §10.7: clamp the block axis to min-height / max-height. ibHeight is a border-box
        // height, so the bounds are taken to the border box as a height is.
        // max-height had no arm here at all until now, which is why a `display: inline-block` box
        // with `height: 1000px; max-height: 60px` stayed 1000px tall while the same declarations on
        // a `display: block` box clamped correctly (WPT issue #1562 problem 30 recorded it as the
        // second of the three gaps behind css-sizing/replaced-max-size-saturation).
        if (replacedContentHeight is null)
            ibHeight = b.HoldToHeightLimits(ibHeight, contentHeight);

        b.ActualBottom = b.Location.Y + ibHeight;
        b.Size = new SizeF(b.Size.Width, (float)ibHeight);

        // As for a block (CssBox.PerformLayoutImp), once the box has its height: what is positioned
        // against it, and was laid out with its content before, may depend on that. A box with
        // `bottom: 0` in a child of an inline-block stood above the inline-block's top.
        if (!b.WaitsForItsColumn)
            b.FinishOutOfFlowChildren(g);

        // --- Rotate a vertical writing-mode inline-block into physical space ---
        // An inline-block that is a vertical writing-mode root lays its content
        // out in the logical (horizontal) frame here (its Width/Height already
        // report the swapped logical extents via WillBeVerticalTransposed).
        // Unlike a block-level root, it never passes through CssBox.PerformLayout,
        // so the post-layout rotation was skipped and its content stayed in the
        // logical frame (e.g. a vertical-rl block child left-aligned instead of
        // block-start/right aligned). Rotate it in place now — its inline
        // position on the line is already correct — then advance the line by the
        // box's *physical* border-box width (Size.Width after the swap), which
        // differs from the logical ibBoxWidth for non-square boxes.
        double physicalBoxWidth = ibBoxWidth;

        // A table sizes itself (CssLayoutEngineTable), whatever width was measured for it above.
        if (b.IsTable)
            physicalBoxWidth = b.Size.Width;

        if (frame is not null)
        {
            frame.Dispose();
            b.ApplyVerticalWritingModeFlow();
            physicalBoxWidth = b.Size.Width;

            var (x, y) = (curx, cury);

            if (!staysHere)
            {
                FindLineWithRoom(g, blockbox, b, physicalBoxWidth, limitRight, linespacing, startx, leftspacing,
                    ref line, ref curx, ref cury, ref maxbottom);
            }

            if (curx != x || cury != y)
            {
                ibBorderLeft = curx - edgesBefore;
                b.OffsetLeftInFlow(ibBorderLeft - b.Location.X);
                b.OffsetTopInFlow(cury + b.ActualMarginTop - b.Location.Y);
            }
        }

        // --- Register the inline-block as a rectangle in the line box ---
        line.Rectangles[b] = new RectangleF(b.Location.X, b.Location.Y,
            (float)physicalBoxWidth, (float)(b.ActualBottom - b.Location.Y));
        line.ReportContent(b);

        // --- Advance flow position ---
        // curx has leftspacing (margin+border+padding) already added.
        // After the inline-block, set curx so that after rightspacing
        // (margin+border+padding right) is added, we end up at the
        // right margin edge of the box.
        curx = ibBorderLeft + physicalBoxWidth - edgesAfter;

        // CSS2.1 §10.8: a box that stands on the baseline with its bottom margin edge has the
        // strut's descent below it, as a baseline-aligned image does (see FlowBox), and the next
        // line starts below that. It started at the box's bottom, and the text beside the box,
        // which stands on that bottom (ApplyVerticalAlignment), reached into it.
        // An inline flex or grid container with an item has the descent below the item's baseline
        // (FlexOrGridBaseline).
        if (IsBaselineAligned(b)
            && ((b.Display == CssConstants.InlineBlock && !b.IsBlockifiedByItsPlace && LastLineBaseline(b) == null)
                || b.Display is "inline-flex" or "inline-grid" or CssConstants.InlineTable))
        {
            double boxBaseline = AtomicInlineFirstBaseline(b) ?? b.ActualBottom + b.ActualMarginBottom;
            maxbottom = Math.Max(maxbottom, boxBaseline + StrutDescent(blockbox));
        }

        maxRight = Math.Max(maxRight, ibBorderLeft + physicalBoxWidth);
        maxbottom = Math.Max(maxbottom, b.ActualBottom + b.ActualMarginBottom);

        // CSS2.1 §10.8: the line the box stands on has the strut, as tall as the block's line
        // height, and the next line starts below that, as it does below a line of words. It
        // started below the box and the strut's descent: an 84px and a 20px inline-block, each 10px
        // tall, in a 25px block of 16px/20px text, put the second box's line 15.15px down, where
        // browsers start it 20px down. A flex container's lines hold its items and have no strut
        // (CreateLineBoxes).
        //
        // An inline box around the box is as tall as its own line height (CSS 2.1 §10.8.1), as an
        // image's is in FlowBox: a span with `line-height: 40px` around an inline-block started the
        // next line 20px down a block of 16px/20px text, where browsers start it 40px down.
        if (blockbox.Display is not ("flex" or "inline-flex"))
            maxbottom = Math.Max(maxbottom, cury + Math.Max(lineHeight, InlineBoxesLineHeight(b, blockbox)));

        // A relative offset waits for the line to be settled: see ApplyRelativeOffsets.
    }

    /// <summary>
    /// The width that percentages in the sizes of <paramref name="b"/>, a box on a line of <paramref name="blockbox"/>, are of.
    /// Vertical text goes down the cell that it is in.
    /// </summary>
    private static double ContainerWidthOnLine(CssBox blockbox, CssBox b) => b.LineLengthInItsCell() ?? blockbox.Size.Width
        - blockbox.ActualPaddingLeft - blockbox.ActualPaddingRight
        - blockbox.ActualBorderLeftWidth - blockbox.ActualBorderRightWidth;

    /// <summary>
    /// How wide <see cref="FlowInlineBlock"/> lays <paramref name="b"/> out, from border edge to border edge. One with vertical
    /// text is laid out on its side, as wide as its lines are long, and measured so.
    /// </summary>
    /// <param name="g">The environment to measure in.</param>
    /// <param name="b">The box.</param>
    /// <param name="containerWidth">What its percentages are of (<see cref="ContainerWidthOnLine"/>).</param>
    /// <param name="roomOnLine">How wide its content can be on a line of its own.</param>
    /// <param name="roomLeft">How wide it can be on the line that the flow has come to.</param>
    /// <param name="replacedContentHeight">How high the content of a replaced box is, whose width settles that, and null for others.</param>
    private static double MeasureWidthOnLine(ILayoutEnvironment g, CssBox b,
        double containerWidth, double roomOnLine, double roomLeft, out double? replacedContentHeight)
    {
        double contentWidth;
        double edges = b.ActualBorderLeftWidth + b.ActualBorderRightWidth + b.ActualPaddingLeft + b.ActualPaddingRight;

        // CSS Images 3 §4 / CSS2.1 §10.4: a replaced atomic inline — a <canvas>, whose natural size
        // is its width/height content attributes — takes an auto axis from its natural size rather
        // than shrinking to fit its (absent) content, and keeps the two axes tied by the natural
        // ratio while min-*/max-* clamp them. It settles both axes at once, constraints and all, so
        // the per-axis clamps that follow are skipped for it, and the height is read back.
        // CSS Containment 2 §3.2: size containment leaves a replaced element with no natural
        // dimensions and no natural ratio, so a contained <canvas>/<svg> is sized like any other
        // contained box rather than from its bitmap.
        if (!b.AppliesSizeContainment && b.IntrinsicReplacedSize is { Width: > 0, Height: > 0 } natural)
        {
            b.ResolveReplacedContentSize(b.ZoomNaturalSize(natural.Width, natural.Height),
                b.WidthBasis(), out contentWidth, out double contentHeight, limitBasis: b.LimitBasisWidth());
            replacedContentHeight = contentHeight;
            return b.WidenToColumns(g, contentWidth + edges);
        }

        replacedContentHeight = null;

        if (b.Width != CssConstants.Auto && !string.IsNullOrEmpty(b.Width))
        {
            double room = b.IsLaidOutOnItsSide ? b.RoomForVerticalLines() : containerWidth;
            contentWidth = Math.Max(0, (b.TryGetWidthByContentOnALine(room, out double byContent)
                ? byContent
                : b.ResolveSpecifiedWidthToBorderBox(b.ParseUsedWidth(b.Width, containerWidth))) - edges);
        }
        else if (b.ParentBox!.IsColumnFlexContainer() && WrappedImageOf(b) is { FillsItsBlock: false } image)
        {
            contentWidth = image.MeasureAsItem(g, Math.Max(0, roomLeft));
        }
        else
        {
            // CSS 2.1 §10.3.9: auto-width inline-block uses shrink-to-fit.
            // Measure descendant words for intrinsic width computation.
            MeasureDescendantWords(g, b);
            b.GetMinMaxWidthOnALine(out double prefMin, out double prefMax);
            if (double.IsNaN(prefMin)) prefMin = 0;
            if (double.IsNaN(prefMax)) prefMax = 0;
            // GetMinMaxWidth returns border-box widths (content + padding +
            // border).  Convert to content-only widths so the shrink-to-fit
            // calculation matches the content-only `available` value and the
            // padding/border added back below.
            prefMin = Math.Max(0, prefMin - edges);
            prefMax = Math.Max(0, prefMax - edges);
            // Its room is the whole width of the block, less its own margins, borders and padding, wherever on the line it
            // comes. It goes to the next line if it does not fit then (FindLineWithRoom). It had what was left of the line,
            // and its text wrapped in that, or an image that can be narrower was squeezed into it.
            //
            // The lines of vertical text do not go along this one, but down the page.
            double available = b.IsLaidOutOnItsSide
                ? Math.Max(0, b.RoomForVerticalLines() - b.ActualMarginTop - b.ActualMarginBottom - edges)
                : Math.Max(0, roomOnLine);
            contentWidth = Math.Min(Math.Max(prefMin, available), prefMax);
        }

        // CSS 2.1 §10.4: max-width limits any of these widths from above, and min-width from below, which wins where it
        // exceeds max-width, as min-height does for the height. The maximum came last here, and won: an inline-block, or an
        // item of a flex column aligned `flex-start`, was 60px wide with `min-width: 120px; max-width: 60px`, where browsers
        // make it 120px wide. How long the lines of vertical text are, which is the width here, is held to the limits of its
        // height, and a percentage in those is not one of the width of this line.
        return b.WidenToColumns(g, b.HoldToWidthLimits(contentWidth + edges, containerWidth, isOnALine: true));
    }

    /// <summary>
    /// How much of its line <paramref name="b"/> takes, with its margins: a box placed whole that the flow of
    /// <paramref name="blockbox"/> has not come to yet (<see cref="UnbrokenRun"/>).
    /// </summary>
    internal static double MeasureBeforeItsLine(ILayoutEnvironment g, CssBox blockbox, CssBox b)
    {
        double left = b.ActualMarginLeft + b.ActualBorderLeftWidth + b.ActualPaddingLeft;
        double right = b.ActualMarginRight + b.ActualBorderRightWidth + b.ActualPaddingRight;

        // An image has a word as wide as it is, and a ::before can hold its text itself.
        if (b.Words.Count > 0)
        {
            b.MeasureWordsSize(g);
            return left + WidthToLineBreak(b, out _) + right;
        }

        // FlowBox gives any other replaced inline box its width.
        if (b.Display == CssConstants.Inline)
            return left + b.ActualWidth + right;

        if (b.IsLaidOutOnItsSide)
            return LayOutToMeasure(g, blockbox, b, left, right);

        double room = blockbox.ClientRight - blockbox.ClientLeft - left - right;
        double width = MeasureWidthOnLine(g, b, ContainerWidthOnLine(blockbox, b), room, room, out _);
        return b.ActualMarginLeft + width + b.ActualMarginRight;
    }

    // Whether a box is being laid out for LayOutToMeasure.
    [ThreadStatic] private static bool _isLaidOutToMeasure;

    /// <summary>
    /// The same for a box with vertical text. How wide that is, only its layout tells, so it is laid out on a line of its own,
    /// which is none of the block's, and again once the flow comes to it. One in it is taken for empty then: laid out twice each
    /// time as well, a nest of them would take time that doubles with every level.
    /// </summary>
    private static double LayOutToMeasure(ILayoutEnvironment g, CssBox blockbox, CssBox b, double left, double right)
    {
        if (_isLaidOutToMeasure)
            return left + right;

        _isLaidOutToMeasure = true;

        try
        {
            var line = new CssLineBox(blockbox);
            blockbox.LineBoxes.RemoveAt(blockbox.LineBoxes.Count - 1);

            double x = blockbox.ClientLeft + left, y = blockbox.ClientTop, maxRight = 0, maxBottom = 0;
            FlowInlineBlock(g, blockbox, b, blockbox.ClientRight, linespacing: 0, blockbox.ClientLeft, left, right,
                ref line, ref x, ref y, ref maxRight, ref maxBottom, staysHere: true);

            return b.ActualMarginLeft + b.Size.Width + b.ActualMarginRight;
        }
        finally
        {
            _isLaidOutToMeasure = false;
        }
    }

    /// <summary>
    /// Lays out what is in <paramref name="b"/> on lines, where that is inline content or the items of a
    /// column: a part of <see cref="FlowInlineBlock"/>.
    /// </summary>
    internal static void LayOutOnLines(ILayoutEnvironment g, CssBox b)
    {
        // Inline-block content that is inline runs interrupted only by <br>
        // line breaks is an inline formatting context: lay it out with line
        // boxes so the breaks split it into lines. A <br> computes to a
        // block-level box in Broiler, which would otherwise route this to the
        // block-children branch below — that branch lays each anonymous inline
        // child out via its own PerformLayout (which sets no block height for
        // an inline box), collapsing the inline-block to zero height. This is
        // the shape of a multi-line grid item (e.g. `X<br>X`), which the
        // css-grid check-layout reference tests use throughout.
        CreateLineBoxes(g, b);

        // CSS2.1 §9.5: the floats among its children are laid out as a block container lays
        // out its own, and the lines flowed again beside them; and, as it establishes a
        // formatting context of its own, the box contains them (§10.6.7). Neither happened
        // here: a float in an inline-block, or in a flex item laid out as one, stayed 0×0 at
        // the page's origin, painted nowhere, and the box ended at its lines.
        b.LayOutFloatedChildren(g);
        b.ContainDescendantFloats();

        // An inline-flex column container lands here too, and line layout only stacks its
        // items. A block-level column container gets the column passes after that; this
        // route stopped short of them, so the items kept their content width: not
        // stretched, not aligned, not reversed under column-reverse and not flexed.
        //
        // A flex item that is itself a column container comes this way as well. When its
        // container stretches it, it lays it out again, through block layout and so with the
        // passes, and running them here too would lay out each level of nested column
        // containers twice, a twelve-level nest 6,145 times instead of 26. Every other one
        // runs them here, as nothing else will: one its container aligns `flex-start` or
        // `center`, and one with a width or an `auto` margin of its own. Those had no row
        // gaps, no flexing, no alignment of their items and no `column-reverse`. One in a grid
        // is laid out in its grid area, through block layout, and does not come this way.
        //
        // A column that wraps does not lay an item again that is as wide as its line already,
        // unless it knows that the item is not finished: aligned `flex-start` on such a line,
        // a nested column never had them.
        if (b.IsColumnFlexContainer())
        {
            if (b.Display != "inline-flex" && b.ItemLaidOutAgainByAStretch() is { } stretched)
                stretched.HasUnfinishedContent = true;
            else
                b.FinishFlexColumnLayout(g);
        }
    }

    /// <summary>
    /// Goes on to the next line where the one that <paramref name="b"/>, an atomic inline-level box
    /// <paramref name="boxWidth"/> wide, comes to has no room for it, or below the floats beside that line where the box
    /// is the first on it.
    /// </summary>
    private static void FindLineWithRoom(ILayoutEnvironment g, CssBox blockbox, CssBox b, double boxWidth,
        double limitRight, double linespacing, double startx, double leftspacing,
        ref CssLineBox line, ref double curx, ref double cury, ref double maxbottom)
    {
        // Total inline extent: margin-left + box-width + margin-right.
        // curx already includes leftspacing (margin+border+padding), so the
        // border-box left edge is at curx - border - padding.
        double edgeBeforeBox = curx - line.EdgesBefore(b);
        double boxExtent = b.ActualMarginLeft + boxWidth + b.ActualMarginRight;
        double totalExtent = boxExtent;

        // CSS2.1 §9.5: the line is as wide as the band the floats beside it leave, and a line too
        // narrow for its first content is shifted down until the content fits or no float is
        // beside it. The box was checked against the block's whole width and, first on its line,
        // was never moved: an inline-block too wide for the room beside a left float went to the
        // block's left edge, over the float, where browsers put it below the float.
        double lineHeight = blockbox.ActualLineHeight > 0 ? blockbox.ActualLineHeight : blockbox.ActualFont.Height;
        double lineRight = BandRightAt(blockbox, cury, lineHeight, limitRight) - line.FloatShift;

        // First is what has no word and no other box before it. A box at the line's left edge was taken for it whatever
        // was there: after an empty inline-block, as one that centres the next box vertically is, or after text that a
        // negative margin or text-indent takes back to the edge, a box without room stayed on the line, where browsers
        // put it on the next one.
        bool isFirst = line.ContentCount == 0;

        // Where the line may not break before the box, it overflows the line: an 84px and a 20px inline-block in a 25px
        // `white-space: nowrap` block went on two lines, where browsers keep them on one. So does a box that comes first
        // on the line, after a text-indent or left padding, where no float is beside it.
        if (isFirst ? !InlineFloats.AreBeside(line) : !line.MayBreakBefore(null) && !MayBreakWordBefore(line, b))
            return;

        // What the line may not break off from the box has to fit with it: what is with it in an element that does not wrap, and
        // the right sides of the inline boxes that end after it. The items of a flex or grid container are each by itself.
        if (!InlineFloats.IsFlexOrGridContainer(b.ParentBox!))
            totalExtent += UnbrokenRun.After(g, line, b, lineRight - edgeBeforeBox - totalExtent);

        if (edgeBeforeBox + totalExtent <= lineRight + FitTolerance)
            return;

        // The strut's descent below a box on the line it leaves is already in maxbottom (see
        // FlowInlineBlock). It was added here too, below any line an inline-block wrapped from,
        // which put a row of inline-blocks holding text a descent lower than browsers put it.
        if (!isFirst)
        {
            BreakLine(
                g, b, isForced: false, linespacing, lineHeight, startx, limitRight, lineRight, totalExtent, leftspacing,
                ref line, ref curx, ref cury, ref maxbottom);
        }

        DropLine(
            g, line, lineHeight, startx, limitRight, totalExtent - leftspacing, boxExtent - leftspacing, ref curx, ref cury);
    }

    /// <summary>
    /// Whether <paramref name="line"/> may break before <paramref name="box"/> in the middle of a word that does not fit on it:
    /// <c>overflow-wrap</c> lets the last text on it break after any character, and the text around the two wraps. A box placed
    /// whole is no part of a word, but white space that does not wrap can tie it to one, and then the line may break right after
    /// that text.
    /// </summary>
    private static bool MayBreakWordBefore(CssLineBox line, CssBox box)
    {
        if (line.Words is not [.., var last])
            return false;

        return SoftWrapOpportunities.IsPlacedWhole(box)
            ? line.Breaks.FollowsText && last.OwnerBox.BreaksWordsAnywhere
            : last.OwnerBox.OverflowWrap is "break-word" or "anywhere" && WrapsAfterContentBefore(box, line.OwnerBox);
    }

    /// <summary>
    /// Whether <paramref name="line"/> may break before <paramref name="box"/>, a text or a box with a word that stands for it,
    /// as an image is, that the flow has come to. Between two texts, <see cref="MayBreakBetweenTexts"/> is enough, too.
    /// </summary>
    private static bool MayBreakBefore(CssLineBox line, CssBox box)
    {
        if (SoftWrapOpportunities.IsPlacedWhole(box))
            return line.MayBreakBefore(null);

        return line.MayBreakBefore(box.Words[0]) || line.Breaks.FollowsText && MayBreakBetweenTexts(box, line.OwnerBox);
    }

    /// <summary>
    /// Whether a line of <paramref name="blockbox"/> may break before <paramref name="box"/>, a text, where other text comes
    /// before it on the line.
    /// </summary>
    /// <remarks>
    /// CSS Text 3 §5.1: whether there is a soft wrap opportunity between two pieces of content is
    /// for the <c>white-space</c> of their nearest common ancestor, and one that does not wrap,
    /// <c>nowrap</c> or <c>pre</c>, gives none. That ancestor is the parent of the box, or of the
    /// inline box around it, that has in-flow content before it; a box with none before it in the
    /// block is first on its line. A text that wraps itself is only held to what it starts with and what is before it.
    /// </remarks>
    internal static bool MayBreakBetweenTexts(CssBox box, CssBox blockbox) =>
        (SoftWrapTracker.Wraps(box) || WrapsAfterContentBefore(box, blockbox)) && SoftWrapOpportunities.BeforeFirstWord(box);

    private static bool WrapsAfterContentBefore(CssBox box, CssBox blockbox)
    {
        for (var node = box; node.ParentBox is { } parent; node = parent)
        {
            if (HasInFlowContentBefore(node, parent))
                return SoftWrapTracker.Wraps(parent);

            if (parent == blockbox || parent.Display != CssConstants.Inline)
                break;
        }

        return true;
    }

    /// <summary>Whether a child of <paramref name="parent"/> in the flow comes before <paramref name="child"/>.</summary>
    private static bool HasInFlowContentBefore(CssBox child, CssBox parent)
    {
        foreach (var sibling in parent.Boxes)
        {
            if (sibling == child)
                return false;

            if (sibling.Display != CssConstants.None
                && sibling.Float == CssConstants.None
                && sibling.Position is not (CssConstants.Absolute or CssConstants.Fixed))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether <see cref="FlowBox"/> places <paramref name="box"/>, a child of
    /// <paramref name="parent"/> with no words of its own, on a line whole, through
    /// <see cref="FlowInlineBlock"/>: an inline-block, an inline flex, grid or table container, or an
    /// item of a flex or grid container, which this engine lays out as one.
    /// </summary>
    private static bool FlowsAsInlineBlock(CssBox box, CssBox parent) =>
        box.Display == CssConstants.InlineBlock
        || box.Display is "inline-flex" or "inline-grid" or CssConstants.InlineTable
        || parent.Display is "flex" or "inline-flex" or "grid" or "inline-grid";

    /// <summary>
    /// Whether <paramref name="box"/> is a block that <see cref="FlowBox"/> goes through, as it is in an inline box or in another
    /// such block. What is in it is on the lines of the block around then, and it has no width of its own.
    /// </summary>
    internal static bool LinesGoThrough(CssBox box)
    {
        if (box.ParentBox is not { } parent || box.Float != CssConstants.None || FlowsAsInlineBlock(box, parent))
            return false;

        if (!CssBoxHelper.IsOutOfFlowPositioned(box))
        {
            if (box.Display == CssConstants.Inline)
                return false;

            if (parent.Display == CssConstants.Inline)
                return true;
        }

        // What is positioned in inline boxes alone is laid out by itself after the lines (LaysOutOutOfFlowBoxAfterLines).
        while (parent is { Display: CssConstants.Inline, ParentBox: not null } && !CssBoxHelper.IsOutOfFlowPositioned(parent))
            parent = parent.ParentBox;

        return parent.AvailableWidth <= 0 && LinesGoThrough(parent);
    }

    /// <summary>
    /// Moves each box <see cref="FlowInlineBlock"/> placed on <paramref name="line"/> by its
    /// relative offset, with its rectangle on the line.
    /// </summary>
    /// <remarks>
    /// CSS2.1 §9.4.3: a relative offset moves a box and its content, and nothing around it; the line
    /// is laid out as if the box were where the flow put it. The flow places such a box from its
    /// position on the line, overwriting any offset the box's own layout applied, so the offset is
    /// applied again. It was applied as the flow placed the box, and the line then measured and
    /// aligned the box where the offset had put it: <c>top: 5px</c> made the line 5px taller and
    /// stood an inline-block beside it 5px lower, and <c>top: -5px</c> moved the block's lines 5px
    /// down. Vertical alignment, which places an inline-block afresh, and a right-to-left line,
    /// which places everything on it again, dropped the offset. Applied once the lines are settled,
    /// it moves only the box. Block-level boxes get their offset from
    /// <c>CssBox.ApplyRelativePositionOffset</c>, which these boxes never run.
    /// <para>
    /// The flow places only boxes inside the line's block. The lines an inline-block lays its own
    /// content out on can carry a rectangle for the inline-block too, bubbled out of its words, and
    /// it takes its offset on the line it sits on, not on those.
    /// </para>
    /// </remarks>
    private static void ApplyRelativeOffsets(CssLineBox line)
    {
        foreach (var box in new List<CssBox>(line.Rectangles.Keys))
        {
            if (box.Position != CssConstants.Relative
                || box.Words.Count > 0
                || box.ParentBox is not { } parent
                || !FlowsAsInlineBlock(box, parent)
                || !IsInside(box, line.OwnerBox))
            {
                continue;
            }

            double dx = CssBoxHelper.GetRelativeOffsetX(box);
            double dy = CssBoxHelper.GetRelativeOffsetY(box);
            if (dx == 0 && dy == 0)
                continue;

            box.MoveByRelativeOffset(dx, dy);

            var rect = line.Rectangles[box];
            line.Rectangles[box] = new RectangleF((float)(rect.X + dx), (float)(rect.Y + dy), rect.Width, rect.Height);
            if (box.Rectangles.ContainsKey(line))
                box.Rectangles[line] = line.Rectangles[box];
        }
    }

    /// <summary>Whether <paramref name="box"/> is a descendant of <paramref name="ancestor"/>.</summary>
    internal static bool IsInside(CssBox box, CssBox ancestor)
    {
        for (var parent = box.ParentBox; parent != null; parent = parent.ParentBox)
        {
            if (parent == ancestor)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The specified block size an atomic inline-level box takes from its own <c>height</c>, or
    /// <see langword="false"/> when it has none the caller can use — an <c>auto</c> height, one that
    /// goes by the content, or a percentage the containing block cannot give a basis for.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A percentage used to be measured against <paramref name="containerWidth"/>: the wrong axis
    /// outright, and the reason an outer <c>&lt;svg width="100%" height="100%"&gt;</c> — the shape
    /// every <c>conformance-checkers/html-svg</c> page has — came out as tall as the page is wide
    /// and then let "xMidYMid meet" centre its drawing a couple of hundred pixels down the box.
    /// The in-flow grid-item branch above already sidesteps this basis for its own case and names it
    /// as wrong.
    /// </para>
    /// <para>
    /// CSS 2.1 §10.5: with no definite basis the percentage computes to <c>auto</c>, so this
    /// declines and the caller falls through to the aspect-ratio transfer — which is what gives that
    /// <c>&lt;svg&gt;</c> the height its <c>viewBox</c> ratio implies, the same height the reference
    /// browser uses.
    /// </para>
    /// <para>
    /// CSS Sizing 3 §5.1: a height of <c>max-content</c>, <c>min-content</c> or <c>fit-content</c> is that
    /// of the content, which the caller lays out, as it is for a block (CssBox.ResolveUsedBlockHeight).
    /// It was read as a length, and came to 0. Vertical text is on its side here, so that this is its
    /// <c>width</c> on the page: with one of the three, an inline-block around it was 0px wide.
    /// </para>
    /// </remarks>
    private static bool TryResolveAtomicInlineSpecifiedHeight(
        CssBox b, double containerWidth, out double cssHeight)
    {
        cssHeight = 0;
        if (b.Height == CssConstants.Auto || string.IsNullOrEmpty(b.Height) || CssBox.IsIntrinsicSizingHeightKeyword(b.Height))
            return false;

        if (!b.Height.Contains('%'))
        {
            cssHeight = b.ParseUsedHeight(b.Height, containerWidth);
            return true;
        }

        if (!b.TryGetPercentageBlockSizeBasis(out double basis))
            return false;

        cssHeight = b.ParseUsedHeight(b.Height, basis);
        return true;
    }

    /// <summary>
    /// Gives an inline-block, or a flex container laid out as one, whose height is a percentage of a
    /// definite height that height before its content is laid out, as a block is given its own
    /// (CssBox.PreResolveDefiniteHeightForDescendants), so that a percentage height in the content
    /// resolves against it.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.5: a percentage height resolves against the height of the containing block.
    /// <see cref="FlowInlineBlock"/> settles the inline-block's height after its content, which it
    /// lays out at 0px tall, and a percentage of that was 0px. reCAPTCHA centres its checkbox and its
    /// label each in a <c>display: table; height: 100%</c> inside a
    /// <c>display: inline-block; height: 100%</c>: the tables came out 0px tall, so
    /// <c>vertical-align: middle</c> had nothing to centre in, and the checkbox stood at the top of
    /// its frame. A height in pixels needs none of this, as a percentage inside it reads the
    /// declaration (CssBox.PercentageHeightContainingBlockHeight).
    /// </remarks>
    private static void PreResolvePercentageHeight(CssBox b, double containerWidth)
    {
        if (b.Display is not (CssConstants.InlineBlock or "flex" or "inline-flex")
            || string.IsNullOrEmpty(b.Height)
            || !b.Height.Contains('%')
            || !TryResolveAtomicInlineSpecifiedHeight(b, containerWidth, out double cssHeight))
        {
            return;
        }

        b.Size = new SizeF(b.Size.Width, (float)b.ResolveSpecifiedHeightToBorderBox(cssHeight));
    }

    /// <summary>
    /// True when <paramref name="box"/>'s in-flow content is inline-level except
    /// for <c>&lt;br&gt;</c> elements — which compute to block-level boxes in
    /// Broiler but merely force a line break within an inline formatting context.
    /// Such a box should be laid out with <see cref="CreateLineBoxes"/> (the
    /// breaks split the inline content into lines) rather than the block-children
    /// path, which never establishes line boxes for the anonymous inline runs and
    /// so leaves the box zero-height. Requires at least one <c>&lt;br&gt;</c> so a
    /// genuinely block-only box is unaffected (it is not inline content).
    /// </summary>
    internal static bool InlineContentWithBrsOnly(CssBox box)
    {
        bool sawBr = false;
        foreach (var child in box.Boxes)
        {
            if (child.Display == CssConstants.None)
                continue;

            if (child.Position is CssConstants.Absolute or CssConstants.Fixed)
                continue;

            if (child.IsBrElement)
            {
                sawBr = true;
                continue;
            }

            if (!child.IsInline && child.Float == CssConstants.None)
                return false;
        }

        return sawBr;
    }

    private static bool HasBlockLevelFlexItems(CssBox box)
    {
        foreach (var child in box.Boxes)
        {
            if (child.Display == CssConstants.None)
                continue;

            if (child.Position is CssConstants.Absolute or CssConstants.Fixed)
                continue;

            if (!child.IsInline)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Recursively measures word sizes on all descendant boxes so that
    /// intrinsic width calculations are reliable.
    /// </summary>
    internal static void MeasureDescendantWords(ILayoutEnvironment g, CssBox box)
    {
        box.MeasureWordsSize(g);

        foreach (var child in box.Boxes)
            MeasureDescendantWords(g, child);
    }

    /// <summary>
    /// Whether the box's <c>top</c> and <c>left</c> are both <c>auto</c>, so that neither of them
    /// places it.
    /// </summary>
    private static bool HasAutoTopAndLeft(CssBox box) =>
        (string.IsNullOrEmpty(box.Top) || box.Top == CssConstants.Auto)
        && (string.IsNullOrEmpty(box.Left) || box.Left == CssConstants.Auto);

    private static void AdjustAbsolutePosition(CssBox box, double left, double top)
    {
        left += box.ActualMarginLeft;
        top += box.ActualMarginTop;

        // CSS 2.1 §9.3.2: Apply 'top' and 'left' offsets for absolutely
        // positioned elements.
        if (box.Top != CssConstants.Auto && !string.IsNullOrEmpty(box.Top))
        {
            double topOffset = box.ParseLength(box.Top, box.Size.Height);

            if (!double.IsNaN(topOffset))
                top += topOffset;
        }

        if (box.Left != CssConstants.Auto && !string.IsNullOrEmpty(box.Left))
        {
            double leftOffset = box.ParseLength(box.Left, box.Size.Width);

            if (!double.IsNaN(leftOffset))
                left += leftOffset;
        }

        if (box.Words.Count > 0)
        {
            foreach (var word in box.Words)
            {
                word.Left += left;
                word.Top += top;
            }
        }
        else
        {
            foreach (var b in box.Boxes)
                AdjustAbsolutePosition(b, left, top);
        }
    }

    /// <summary>
    /// Gives each box with words on <paramref name="line"/> its rectangle there, and the inline boxes
    /// around it theirs. One pass over the line's words: it walked every box in the block for every
    /// line, and every word on the line for each, which grew with the square of the paragraph.
    /// </summary>
    private static void BubbleRectangles(CssLineBox line)
    {
        var words = line.Words;

        for (int i = 0; i < words.Count;)
        {
            var box = words[i].OwnerBox;
            double x = float.MaxValue, y = float.MaxValue, r = float.MinValue, b = float.MinValue;

            for (; i < words.Count && words[i].OwnerBox == box; i++)
            {
                var word = words[i];

                // handle if line is wrapped for the first text element where parent has left margin\padding
                // (unless the parent starts on this line, where UpdateRectangle gives it that room),
                // or right ones, where the line runs from right to left
                double left = word.Left, right = word.Right;

                if (i == 0 && word == box.Words[0] && box.ParentBox is { } boxParent && box == boxParent.Boxes[0] && line != line.OwnerBox.LineBoxes[0] && !word.IsLineBreak
                    && boxParent.FirstHostingLineBox != line)
                {
                    if (line.IsRightToLeft)
                        right += line.EdgesBefore(boxParent);
                    else
                        left -= line.EdgesBefore(boxParent);
                }

                x = Math.Min(x, left);
                r = Math.Max(r, right);
                y = Math.Min(y, word.Top);
                b = Math.Max(b, word.Bottom);
            }

            line.UpdateRectangle(box, x, y, r, b);
        }
    }

    /// <summary>
    /// Gives the inline boxes an atomic inline-level box sits in a rectangle around it on
    /// <paramref name="line"/>, as <see cref="BubbleRectangles"/> gives them one around their words.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The flow puts an inline-block, or an inline flex or grid container, on the line as a single
    /// border box, and lays its content out on lines of its own, so bubbling the line's words finds
    /// nothing of it. An inline box around one, an <c>&lt;a&gt;</c> wrapping an inline-block button,
    /// used to get its rectangle from the atomic box's own lines instead, by
    /// <see cref="CssLineBox.UpdateRectangle"/> bubbling out of them. That no longer happens, because
    /// it made the atomic box part of its own line; the rectangle it gave was also where the box's
    /// content was before this line was aligned, x=16 on a centred line that had moved the box to 154.
    /// </para>
    /// <para>
    /// This runs once the lines are settled, so the inline box's own padding and border around the
    /// atomic box do not move them: CSS 2.1 §10.6.1 leaves them out of the line box's height.
    /// </para>
    /// </remarks>
    private static void BubbleAtomicInlineRectangles(CssLineBox line)
    {
        bool bubbled = false;

        foreach (var box in new List<CssBox>(line.Rectangles.Keys))
        {
            if (!CssBoxHelper.IsAtomicInlineLevel(box.Display)
                || box.ParentBox is not { IsInline: true } parent
                || parent == line.OwnerBox
                || IsInAbsposSubtree(box, line.OwnerBox))
                continue;

            // CSS 2.1 §9.4.3: a relative offset moves the box and nothing around it, so the inline
            // box wraps where the flow put it, with its margins (§9.4.2, CssLineBox.UpdateRectangleAlongLine).
            RectangleF rect = line.Rectangles[box];
            if (box.Position == CssConstants.Relative)
                rect.Offset(-(float)CssBoxHelper.GetRelativeOffsetX(box), -(float)CssBoxHelper.GetRelativeOffsetY(box));

            line.UpdateRectangle(parent, rect.Left - LeftMargin(box), rect.Top, rect.Right + RightMargin(box), rect.Bottom);
            bubbled = true;
        }

        if (bubbled)
            line.AssignRectanglesToBoxes();
    }

    /// <summary>
    /// How a line of <paramref name="box"/> is aligned: <c>left</c>, <c>right</c>, <c>center</c> or
    /// <c>justify</c>, whatever logical or legacy keyword says so.
    /// </summary>
    /// <param name="box">The block the line belongs to.</param>
    /// <param name="lineRtl">Whether the line runs from right to left.</param>
    /// <param name="isWrapped">Whether the text wraps from the line (<see cref="CssLineBox.IsWrapped"/>).</param>
    /// <remarks>
    /// Only the last line of the block went by <c>text-align-last</c>. In justified text a line before a
    /// newline that <c>pre-line</c> keeps, or before a <c>&lt;br&gt;</c> in an inline-block or a flex item,
    /// was stretched: on a 151px line of 8px characters the second word of "aa bb" was 135px along, where
    /// browsers have it 24px along.
    /// </remarks>
    internal static string LineAlignment(CssBox box, bool lineRtl, bool isWrapped)
    {
        // CSS Text 4 §text-align / §text-align-last: text-align governs every line;
        // the *last* line of the block, and any other that ends in a forced break, is
        // instead governed by text-align-last.  The shorthand value 'justify-all'
        // additionally sets those lines to justify (a plain 'justify' leaves them
        // 'start'-aligned).  Resolve the per-line alignment keyword first, then map
        // the logical values below.
        bool justifyAll = string.Equals(box.TextAlign, "justify-all", StringComparison.OrdinalIgnoreCase);
        string effectiveAlign = isWrapped
            ? (justifyAll ? CssConstants.Justify : box.TextAlign)
            : ResolveTextAlignLast(box, justifyAll);

        // Resolve the logical 'start'/'end' keywords (and the initial value, which
        // is 'start') against the line's base direction.  In a left-to-right base,
        // start=left and end=right; in a right-to-left base they swap.  Physical
        // 'left'/'right'/'center'/'justify' values pass through unchanged.  Under
        // unicode-bidi:plaintext the base is the per-line resolved direction; this
        // is what keeps right-to-left lines aligned to the right edge and, without
        // it, an RTL box left its 'start'-aligned text on the left (CSS Text
        // §text-align).
        return effectiveAlign switch
        {
            null or "" or "start" => lineRtl ? CssConstants.Right : CssConstants.Left,
            "end" => lineRtl ? CssConstants.Left : CssConstants.Right,
            // Legacy -webkit-{left,right,center} align inline content like their
            // standard counterparts (they additionally drive block alignment,
            // handled in CssBox justify-self resolution).
            "-webkit-left" => CssConstants.Left,
            "-webkit-right" => CssConstants.Right,
            "-webkit-center" => CssConstants.Center,
            _ => effectiveAlign
        };
    }

    private static void ApplyHorizontalAlignment(CssLineBox lineBox, bool lineRtl)
    {
        // A right-to-left line is still as the flow laid it out, from the left, and is mirrored once it is
        // aligned (ApplyRightToLeftOnLine). To be at the right it stays where it starts, unless it is too long
        // for a float there (AlignInRoom), and to be at the left it goes to the end of the room it has.
        switch (LineAlignment(lineBox.OwnerBox, lineRtl, lineBox.IsWrapped))
        {
            case CssConstants.Right:
                AlignInRoom(lineBox, lineRtl, share: lineRtl ? 0 : 1);
                break;

            case CssConstants.Center:
                AlignInRoom(lineBox, lineRtl, share: 0.5);
                break;

            case CssConstants.Justify:
                // The last line, or another that ends in a forced break, only gets here
                // when text-align-last resolved to justify (justify-all or
                // text-align-last:justify), so justify it too — no skip needed at this point.
                //
                // A line that cannot be stretched, as one holding a single word, is aligned to its
                // start, as in browsers, where the flow has put it.
                if (!ApplyJustifyAlignment(lineBox) && lineRtl)
                    AlignInRoom(lineBox, lineRtl, share: 0);
                break;

            default:
                // The flow has put a line that runs from left to right there.
                if (lineRtl)
                    AlignInRoom(lineBox, lineRtl, share: 1);
                break;
        }
    }

    /// <summary>
    /// Resolves the effective alignment keyword for a block's <b>last</b> line, and for
    /// any other that ends in a forced break, per CSS Text 4 §text-align-last.  An
    /// explicit <c>text-align-last</c> value wins; the initial <c>auto</c> follows
    /// <c>text-align</c>, except that a plain <c>justify</c> text-align leaves such a
    /// line <c>start</c>-aligned (ragged) unless the shorthand value was
    /// <c>justify-all</c>, which justifies it too.
    /// </summary>
    private static string ResolveTextAlignLast(CssBox box, bool justifyAll)
    {
        string last = box.TextAlignLast;
        if (!string.IsNullOrEmpty(last)
            && !string.Equals(last, "auto", StringComparison.OrdinalIgnoreCase))
        {
            return last;
        }

        // auto:
        if (justifyAll)
            return CssConstants.Justify;

        if (string.Equals(box.TextAlign, CssConstants.Justify, StringComparison.OrdinalIgnoreCase))
            return "start"; // a justified block's last line stays ragged (start-aligned)

        return box.TextAlign; // every other value applies to the last line as well
    }

    /// <summary>
    /// The direction of the first strong character among the inline content of <paramref name="box"/>: what is in a
    /// box placed on the line whole, or out of the flow, does not count.
    /// </summary>
    private static bool? FirstStrongRtl(CssBox box)
    {
        if (FirstStrongRtl(box.Words) is { } strong)
            return strong;

        foreach (var child in box.Boxes)
        {
            if (child.Display == CssConstants.Inline && child.Float == CssConstants.None
                && child.Position is not (CssConstants.Absolute or CssConstants.Fixed)
                && FirstStrongRtl(child) is { } childStrong)
            {
                return childStrong;
            }
        }

        return null;
    }

    private static bool? FirstStrongRtl(List<CssRect> words)
    {
        foreach (CssRect word in words)
        {
            if (word.Text is { } text && BidiAlgorithm.IsRightToLeft(text) is { } strong)
                return strong;
        }

        return null; // no strong character → inherit base direction
    }

    /// <summary>
    /// Seeds the running base direction for a <c>unicode-bidi: plaintext</c> block
    /// whose first paragraph has no strong character of its own.  Such a paragraph
    /// inherits the previous paragraph's direction; because neutral paragraphs
    /// propagate that direction forward, the result equals the direction of the most
    /// recent strong character that appears before this block in document order.
    /// Falls back to the block's own direction when no preceding strong character
    /// exists (i.e. the containing block's direction).
    /// </summary>
    private static bool SeedPlaintextBaseRtl(CssBox blockBox)
    {
        var parent = blockBox.ParentBox;

        if (parent != null)
        {
            int index = blockBox.SiblingIndex;

            for (int i = index - 1; i >= 0; i--)
            {
                bool? strong = LastStrongRtl(parent.Boxes[i]);
                if (strong.HasValue)
                    return strong.Value;
            }
        }

        return blockBox.Direction == CssConstants.Rtl;
    }

    /// <summary>
    /// Returns the direction of the last strong character within <paramref name="box"/>'s
    /// subtree in document order (<c>true</c> RTL, <c>false</c> LTR), or <c>null</c>
    /// when the subtree has no strong character.
    /// </summary>
    private static bool? LastStrongRtl(CssBox box)
    {
        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            bool? strong = LastStrongRtl(box.Boxes[i]);
            if (strong.HasValue)
                return strong;
        }

        for (int i = box.Words.Count - 1; i >= 0; i--)
        {
            if (box.Words[i].Text is { } text && BidiAlgorithm.EndsRightToLeft(text) is { } strong)
                return strong;
        }

        return null;
    }

    /// <summary>
    /// Puts what is on <paramref name="line"/> in the order that it is seen in. The flow has laid it out in the order of its
    /// text, from the left.
    /// </summary>
    private static void PutInVisualOrder(ILayoutEnvironment g, CssLineBox line, BidiParagraphs? paragraphs)
    {
        if (paragraphs?.Reorder(g, line, SumOfEdges(line)) != true && line.IsRightToLeft)
            ApplyRightToLeftOnLine(line);
    }

    /// <summary>What the positions of the two edges of <paramref name="line"/> add up to, between which it is mirrored.</summary>
    private static double SumOfEdges(CssLineBox line) => line.FlowLeft + line.FloatShift + EdgesBesideFloats(line).Right;

    /// <summary>Moves <paramref name="box"/>, one placed on <paramref name="line"/> whole, to <paramref name="x"/> with what is in it.</summary>
    internal static void MoveAlongLine(CssLineBox line, CssBox box, double x)
    {
        RectangleF r = line.Rectangles[box];
        line.Rectangles[box] = new RectangleF((float)x, r.Y, r.Width, r.Height);
        ShiftInlineBlockBox(box, x - r.X);
    }

    /// <summary>
    /// Mirrors <paramref name="line"/>, which the flow has laid out from its left and alignment has moved
    /// along, between its edges: it starts at the right, and what overflows it does so at the left.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The words were mirrored between the left of the first and the right of the last of them, wherever those
    /// were. The boxes placed on the line whole stayed: after "אא " on a 151px line of 8px characters, with
    /// " בב גג" after it, a 20px inline-block stood 83px along, on "בב", where browsers have it 107px along.
    /// An indent stayed at the left of the line, and a word too long for the line overflowed it at the right.
    /// </para>
    /// <para>
    /// Everything on the line is mirrored between the same two edges, so that all of it keeps its distances. The
    /// margins, borders and padding of the boxes do, too: the flow has put those on the right of each box
    /// first (CssLineBox.EdgesBefore).
    /// </para>
    /// </remarks>
    private static void ApplyRightToLeftOnLine(CssLineBox line)
    {
        double edges = SumOfEdges(line);

        foreach (CssRect word in line.Words)
            word.Left = edges - word.Left - word.Width;

        foreach (CssBox box in ToList(line.Rectangles.Keys))
        {
            RectangleF r = line.Rectangles[box];
            MoveAlongLine(line, box, edges - r.X - r.Width);
        }

        // An inline box is where the flow opened it, until it has a rectangle.
        var opened = EmptyInlineBoxesAndThoseAround(line);

        foreach (var opening in line.Openings)
        {
            if (opening.Box.FirstHostingLineBox == line)
                opened.Add(opening.Box);
        }

        foreach (var box in opened)
            box.Location = new PointF((float)(edges - box.Location.X), box.Location.Y);

        InlineStaticPositions.Mirror(line, edges);
    }

    /// <summary>
    /// CSS 2.1 §10.8: A text run contributes its inline box's <em>line-height</em>
    /// to the line box (and hence the block's content height), not its taller
    /// font content area.  When <c>line-height</c> is smaller than the content
    /// area the glyphs overflow the line box, but they must not increase it —
    /// otherwise an explicit small <c>line-height</c> (e.g. <c>line-height:1</c>
    /// on a font whose natural box is ~1.16em) produces a too-tall block.
    /// The glyph rectangle itself is left untouched, so glyph positions (and
    /// calibrated layouts) are unchanged; only the height contribution is
    /// clamped.  Replaced inline content (images) and runs with no positive
    /// line-height keep contributing their full box.
    /// </summary>
    private static double InlineWordLineBoxBottom(CssRect word)
    {
        double ownerLineHeight = word.OwnerBox?.ActualLineHeight ?? 0;
        if (word.IsImage)
            return word.Bottom + ImageWordMarginBottom(word);

        if (ownerLineHeight <= 0)
            return word.Bottom;

        return Math.Min(word.Bottom, word.Top + ownerLineHeight);
    }

    /// <summary>
    /// The bottom of a line holding a word whose box's <c>line-height</c> is taller than the word
    /// and than the block's line height, from <paramref name="lineTop"/>; for any other line
    /// <see cref="double.MinValue"/>, which leaves it to its words and the block's line height.
    /// </summary>
    /// <remarks>
    /// CSS2.1 §10.8.1 makes each inline box on a line as tall as its <c>line-height</c>, half the
    /// leading above its glyphs and half below, and the line box as tall as all of them together,
    /// the block's own (the strut) among them. A line counted a word's line height only where it was
    /// shorter than the word, so <c>&lt;a style="line-height: 60px"&gt;</c> in a block of normal line
    /// height left the block one word tall, where browsers make it 60px. The glyphs stand where
    /// vertical alignment put them, half their box's leading below its top, and the line is as tall
    /// as the inline boxes together from <paramref name="lineTop"/>, the top of the highest of them.
    /// Other lines are measured by the block's line height and their words.
    /// </remarks>
    internal static double TallInlineBoxLineBottom(CssBox blockBox, CssLineBox line, double lineTop)
    {
        double blockLineHeight = blockBox.ActualLineHeight;
        bool holdsTallerBox = false;

        foreach (var word in line.Words)
        {
            double lineHeight = WordLineHeight(word);
            if (lineHeight > word.Height && lineHeight > blockLineHeight
                && !IsInAbsposSubtree(word.OwnerBox, blockBox))
            {
                holdsTallerBox = true;
                break;
            }
        }

        if (!holdsTallerBox)
            return double.MinValue;

        // The strut: the block's line height around its font's glyphs, which stand on the line's
        // baseline.
        double fontHeight = blockBox.ActualFont.Height;
        double strutGlyphTop = line.Baseline is double lineBaseline
            ? lineBaseline - blockBox.ActualFont.Ascent
            : lineTop;
        double top = strutGlyphTop - HalfLeading(blockBox);
        double bottom = strutGlyphTop + fontHeight + LeadingBelow(blockBox);

        foreach (var word in line.Words)
        {
            if (IsInAbsposSubtree(word.OwnerBox, blockBox))
                continue;

            if (word.IsImage)
            {
                top = Math.Min(top, word.Top - ImageWordMarginTop(word));
                bottom = Math.Max(bottom, word.Bottom + ImageWordMarginBottom(word));
                continue;
            }

            double lineHeight = WordLineHeight(word);
            double leading = lineHeight > 0 ? lineHeight - word.Height : 0;
            double above = Math.Floor(leading / 2);
            top = Math.Min(top, word.Top - above);
            bottom = Math.Max(bottom, word.Bottom + leading - above);
        }

        foreach (var (box, rect) in line.Rectangles)
        {
            if (box.IsInlineNonReplaced || IsInAbsposSubtree(box, blockBox))
                continue;

            top = Math.Min(top, MarginBoxTop(box, rect));
            bottom = Math.Max(bottom, MarginBoxBottom(box, rect));
        }

        return lineTop + (bottom - top);
    }

    /// <summary>The <c>line-height</c> of the box a word is in, or 0 for an image or a normal one.</summary>
    private static double WordLineHeight(CssRect word) =>
        word.IsImage ? 0 : word.OwnerBox?.ActualLineHeight ?? 0;

    /// <summary>
    /// The block-start margin of an inline replaced element, which CSS2.1 §10.8.1 makes part of
    /// the margin box the line aligns. A percentage resolves against the containing block's
    /// <em>width</em> (CSS2.1 §8.3), which <c>ActualMarginTop</c> already does.
    /// </summary>
    private static double ImageWordMarginTop(CssRect word)
    {
        double margin = word.OwnerBox?.ActualMarginTop ?? 0;
        return double.IsNaN(margin) ? 0 : margin;
    }

    /// <summary>The block-end margin counterpart of <see cref="ImageWordMarginTop"/>.</summary>
    private static double ImageWordMarginBottom(CssRect word)
    {
        double margin = word.OwnerBox?.ActualMarginBottom ?? 0;
        return double.IsNaN(margin) ? 0 : margin;
    }

    /// <summary>
    /// The block-level image <paramref name="blockBox"/> exists to position, when it is the
    /// anonymous block the box fix-up wraps one in; otherwise null.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Block flow here cannot position a block-level replaced box, so the box fix-up
    /// (<c>DomParser.CorrectImgBoxes</c>, in Broiler.HTML) wraps each <c>display: block</c> image
    /// that is not a row flex item in an anonymous block and makes the image inline inside it. That
    /// is an image declared <c>display: block</c>, as most CSS resets declare every image, and every
    /// image that is a column flex item or a grid item, which blockification makes block-level.
    /// Inline, the image was laid out on a line of its own, and a line has a strut (CSS2.1 §10.8):
    /// the image stood on the strut's baseline, so the wrapper ended the strut's descent below it,
    /// 3.8px at a 16px font, and an image shorter than the strut's ascent was pushed down as well.
    /// A block-level box is on no line. Browsers put the next box directly below the image, and a
    /// 10px image takes 10px.
    /// </para>
    /// <para>
    /// An inline image alone in an anonymous block looks the same from here: the block-inside-inline
    /// correction wraps the image of <c>&lt;div&gt;&lt;img&gt;&lt;div&gt;</c> that way, and there the
    /// strut is right, as browsers leave the descent below an inline image. So the image carries
    /// whether it was block-level (<see cref="CssBoxImage.IsBlockLevel"/>), recorded before the
    /// fix-up rewrote its <c>display</c>. A floated or absolutely positioned image is on no line of
    /// the wrapper's, and is left alone.
    /// </para>
    /// </remarks>
    internal static CssBoxImage? BlockLevelImageOf(CssBox blockBox) =>
        WrappedImageOf(blockBox) is { } image
        && image.Float == CssConstants.None
        && image.Position is not (CssConstants.Absolute or CssConstants.Fixed)
            ? image
            : null;

    /// <summary>
    /// The block-level image the box fix-up wrapped in the anonymous block <paramref name="blockBox"/>, a floated or
    /// positioned one too; null for any other box.
    /// </summary>
    internal static CssBoxImage? WrappedImageOf(CssBox blockBox) =>
        blockBox.HtmlTag == null
        && blockBox.Display == CssConstants.Block
        && blockBox.Boxes.Count == 1
        && blockBox.Boxes[0] is CssBoxImage { IsBlockLevel: true } image
            ? image
            : null;

    /// <summary>
    /// Places a block-level image at the top of the anonymous block that wraps it, below its own top
    /// margin, and returns the bottom of its margin box, which is where the wrapper's content ends.
    /// Returns <paramref name="bottom"/> and moves nothing if no line of the wrapper holds the image.
    /// </summary>
    private static double PlaceBlockLevelImage(CssBox blockBox, CssBoxImage image, double top, double bottom)
    {
        foreach (var line in blockBox.LineBoxes)
        {
            if (!line.Rectangles.TryGetValue(image, out RectangleF rect))
                continue;

            var word = image.Words[0];
            double flowedTop = word.Top;
            word.Top = top + ImageWordMarginTop(word);

            // As the flow does for every word: in paged media, an image that would straddle a page
            // break starts the next page instead.
            if (!blockBox.IsFixed)
                word.BreakPage();

            // Across the wrapper too, the image is placed as a block-level box and not as the content
            // of a line: its line put it where `text-align` put the line's content, and gave an
            // `auto` margin nothing, as an inline box's is.
            double shiftX = BlockLevelImageLeft(blockBox, image, rect.Width) - rect.X;
            word.Left += shiftX;

            double shift = word.Top - flowedTop;
            var placed = new RectangleF((float)(rect.X + shiftX), (float)(rect.Y + shift), rect.Width, rect.Height);
            line.Rectangles[image] = placed;
            image.Rectangles[line] = placed;

            // Baseline alignment gives an image it moves a position of its own
            // (CssLineBox.SetBaseLine), and the geometry handed to script takes that in preference
            // to the image's line rectangle. It is stale now the image is back at the top, so it
            // goes: the image is placed by its line rectangle alone, as every image that alignment
            // leaves where it is already is.
            if (image.Size.Height != 0)
            {
                image.Location = new PointF(image.Location.X, placed.Y);
                image.Size = SizeF.Empty;
            }

            return word.Bottom + ImageWordMarginBottom(word);
        }

        return bottom;
    }

    /// <summary>
    /// Where the border box of a block-level image <paramref name="width"/> wide starts across the
    /// anonymous block that wraps it.
    /// </summary>
    /// <remarks>
    /// CSS2.1 §10.3.4 places a block-level replaced element by the margin rules of §10.3.3. Both
    /// margins <c>auto</c> centre it, which is how <c>img { display: block; margin: 0 auto }</c>
    /// centres an image; one <c>auto</c> margin takes all the room there is. When the image does not
    /// fit, an <c>auto</c> margin counts as zero, and when no margin is <c>auto</c> the one on the
    /// end side of the containing block's direction gives way: the image starts at the left in a
    /// left-to-right block and ends at the right in a right-to-left one. <c>text-align</c> does not
    /// come into it, since the image is not inline content.
    /// </remarks>
    private static double BlockLevelImageLeft(CssBox blockBox, CssBoxImage image, double width)
    {
        double left = blockBox.ClientLeft;
        double right = blockBox.ClientRight;
        bool autoLeft = image.IsSpecifiedMarginLeftAuto;
        bool autoRight = image.IsSpecifiedMarginRightAuto;
        double marginLeft = autoLeft || double.IsNaN(image.ActualMarginLeft) ? 0 : image.ActualMarginLeft;
        double marginRight = autoRight || double.IsNaN(image.ActualMarginRight) ? 0 : image.ActualMarginRight;
        double free = right - left - marginLeft - width - marginRight;

        if (free < 0)
            autoLeft = autoRight = false;

        if (autoLeft && autoRight)
            return left + marginLeft + free / 2;

        if (autoLeft)
            return left + marginLeft + free;

        if (autoRight)
            return left + marginLeft;

        return blockBox.Direction == CssConstants.Rtl
            ? right - marginRight - width
            : left + marginLeft;
    }

    /// <summary>
    /// Whether a <c>&lt;br&gt;</c> after <paramref name="previous"/> ends the line
    /// <paramref name="previous"/> ends on instead of making an empty line of its own. Broiler.HTML
    /// asks this too, of a line it has put in an anonymous block (<c>InlineBreaker</c>).
    /// </summary>
    internal static bool BrEndsLineOf(CssBox previous) => EndsOnFilledLine(previous, isFlowed: false) == true;

    /// <summary>
    /// Whether <paramref name="br"/>, a <c>&lt;br&gt;</c>, ends the line before it instead of making
    /// an empty one. The nearest thing before it that is on a line, or that ends one, tells, also
    /// outside the inline element the <c>&lt;br&gt;</c> is in. At the start of a block there is none,
    /// and the line is empty.
    /// </summary>
    /// <param name="br">The <c>&lt;br&gt;</c>.</param>
    /// <param name="lineOwner">
    /// The box on whose lines the <c>&lt;br&gt;</c> is flowed, or null where it is laid out as a block,
    /// between those that hold the lines.
    /// </param>
    internal static bool BrEndsLine(CssBox br, CssBox? lineOwner)
    {
        bool isFlowed = lineOwner != null;

        for (var box = br; box.ParentBox is { } parent; box = parent)
        {
            for (int i = box.SiblingIndex - 1; i >= 0; i--)
            {
                if (EndsOnFilledLine(parent.Boxes[i], isFlowed) is { } filled)
                    return filled;
            }

            // What is loose in a flex or grid container is an item with lines of its own.
            if (IsOutOfLines(parent) || (parent.Display != CssConstants.Inline && !IsAnonymousOrSplitBlock(parent))
                || (parent.ParentBox is { } container && InlineFloats.IsFlexOrGridContainer(container)))
            {
                break;
            }

            isFlowed &= parent != lineOwner;
        }

        return false;
    }

    /// <summary>
    /// Whether the line that <paramref name="box"/> ends on has something on it: text, an image, a box
    /// that stands on the line whole or, once it is laid out, an empty inline box that makes it a line
    /// (<see cref="MakesLine"/>). Null when nothing in the box is on a line, nor ends one, so that it
    /// depends on what is before the box.
    /// </summary>
    /// <param name="box">The box.</param>
    /// <param name="isFlowed">
    /// Whether the lines are being flowed, and not laid out already in a block of their own. A line feed
    /// that <c>white-space</c> keeps begins a line there. At the end of a block it begins none
    /// (<see cref="DropTrailingForcedBreakLine"/>), nor does it at the end of the anonymous one that the
    /// text before a <c>&lt;br&gt;</c> is in: the <c>&lt;br&gt;</c> makes that line.
    /// </param>
    /// <remarks>
    /// The last thing in the box counts, and not any: after <c>&lt;b&gt;one&lt;br&gt;&lt;/b&gt;</c>
    /// comes an empty line, as the <c>&lt;br&gt;</c> in it has ended the line of the text.
    /// </remarks>
    private static bool? EndsOnFilledLine(CssBox box, bool isFlowed)
    {
        if (IsOutOfLines(box))
            return null;

        // A <br> ends its line, and so does a block. The parser makes an image that is a block inline.
        if ((!box.IsInline && !IsAnonymousOrSplitBlock(box)) || box is CssBoxImage { IsBlockLevel: true })
            return false;

        if (box.IsInline && (box.Display != CssConstants.Inline || box.IsReplaced))
            return true;

        // White space that collapses is no word.
        if (box.Words is [.., var word])
            return !word.IsLineBreak || isFlowed;

        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            if (EndsOnFilledLine(box.Boxes[i], isFlowed) is { } filled)
                return filled;
        }

        // White space that has collapsed is no empty inline box, either (see FlowBox).
        bool isEmptyBox = box.IsInline && (box.HtmlTag != null || box.Text.IsEmpty);
        return isEmptyBox && box.LastHostingLineBox is { } line && MakesLine(box, line) ? true : null;
    }

    /// <summary>Whether <paramref name="box"/> is hidden or out of the flow, and so on none of the lines around it.</summary>
    private static bool IsOutOfLines(CssBox box) =>
        box.Display == CssConstants.None || box.Float != CssConstants.None || CssBoxHelper.IsOutOfFlowPositioned(box);

    /// <summary>
    /// Whether <paramref name="box"/> is a block only because lines and blocks do not go together
    /// (CSS 2.1 §9.2.1.1): the anonymous block around a run of inline content, or a part of an inline
    /// element that is broken around a block or a <c>&lt;br&gt;</c>.
    /// </summary>
    private static bool IsAnonymousOrSplitBlock(CssBox box) =>
        CssBoxHelper.IsAnonymousBlock(box) || (box.IsBlockifiedInlineSplit && box.Display == CssConstants.Block);

    /// <summary>
    /// How far the box's line height reaches above its glyphs (CSS 2.1 §10.8.1): half its leading,
    /// the line height less the font's height, negative for a line height less than the font's.
    /// As browsers do, the half is floored to a whole pixel, and what that leaves goes below the
    /// glyphs (<see cref="LeadingBelow"/>). 0 for a box with no line height.
    /// </summary>
    internal static double HalfLeading(CssBox box)
    {
        double lineHeight = box.ActualLineHeight;
        return lineHeight > 0 ? Math.Floor((lineHeight - box.ActualFont.Height) / 2) : 0;
    }

    /// <summary>
    /// How far an empty line in <paramref name="block"/> reaches above its baseline and below it (CSS 2.1 §10.8.1): as far as
    /// the block's strut and that of the element that <paramref name="lineBreak"/>, the <c>&lt;br&gt;</c> that makes it, is in.
    /// </summary>
    internal static (double Above, double Below) EmptyLineExtent(CssBox block, CssBox lineBreak)
    {
        // In quirks mode, the strut of the block has no height on a line without text of the block's own
        // (https://quirks.spec.whatwg.org/#the-line-height-calculation-quirk).
        if (lineBreak.DocumentQuirksMode)
            block = lineBreak;

        return (
            Math.Max(
                HalfLeading(block) + block.ActualFont.Ascent,
                HalfLeading(lineBreak) + lineBreak.ActualFont.Ascent),
            Math.Max(StrutDescent(block), StrutDescent(lineBreak)));
    }

    /// <summary>
    /// The block on whose lines <paramref name="lineBreak"/> would be, a <c>&lt;br&gt;</c> that is laid out as a block between
    /// those that hold the lines.
    /// </summary>
    internal static CssBox BlockWithTheLinesOf(CssBox lineBreak)
    {
        var block = lineBreak.ParentBox ?? lineBreak;

        while (block.ParentBox is { } parent && (block.Display == CssConstants.Inline || IsAnonymousOrSplitBlock(block)))
            block = parent;

        return block;
    }

    /// <summary>
    /// How far the box's line height reaches below its glyphs: the rest of its leading, the half
    /// that <see cref="HalfLeading"/> puts above them less what the floor took off it.
    /// </summary>
    internal static double LeadingBelow(CssBox box)
    {
        double lineHeight = box.ActualLineHeight;
        return lineHeight > 0 ? lineHeight - box.ActualFont.Height - HalfLeading(box) : 0;
    }

    /// <summary>
    /// How far below the baseline the strut of <paramref name="blockBox"/>'s lines reaches: its
    /// font's descent and the leading below it. It was taken as a fifth of the line height, which
    /// is the font's descent only where the line height is the font's height: a 100px image on the
    /// baseline of a 60px line had 12px below it, where browsers leave the strut's 25px.
    /// </summary>
    internal static double StrutDescent(CssBox blockBox) =>
        DescentOf(blockBox.ActualFont) + LeadingBelow(blockBox);

    /// <summary>
    /// How far below the baseline the strut of a block with a line height of 0 stands, which is
    /// less than nothing: CSS 2.1 §10.8.1 puts half its leading, here negative, above its font's
    /// glyphs and half below, so the strut has no height and stands halfway down the glyphs, above
    /// the baseline by half the ascent less the descent. In <c>font: 0/0</c> it stands on the
    /// baseline.
    /// </summary>
    internal static double ZeroLineHeightStrutBottom(CssBox blockBox) =>
        blockBox.ActualFont.Height / 2 - blockBox.ActualFont.Ascent;

    /// <summary>
    /// The top of the inline box a word of text stands in on its line: the leading above its glyphs
    /// higher, which a line height less than the font's height puts below them. An image's is
    /// the top of its margin box.
    /// </summary>
    internal static double WordLayoutTop(CssRect word) =>
        word.IsImage || word.OwnerBox == null ? word.Top - ImageWordMarginTop(word) : word.Top - HalfLeading(word.OwnerBox);

    /// <summary>
    /// The bottom of the inline box a word of text stands in on its line: the leading below its
    /// glyphs lower (<see cref="LeadingBelow"/>), which a line height less than the font's height
    /// puts above their bottom. An image's is the bottom of its margin box.
    /// </summary>
    internal static double WordLayoutBottom(CssRect word) =>
        word.IsImage || word.OwnerBox == null ? word.Bottom + ImageWordMarginBottom(word) : word.Bottom + LeadingBelow(word.OwnerBox);

    /// <summary>
    /// The top of the margin box of <paramref name="box"/>, a box placed on a line whole whose border
    /// box there is <paramref name="rect"/>.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.8.1: a line holds, and <c>vertical-align</c> aligns, the margin box of an
    /// inline-block or a replaced element, where an inline box has its line height. The border box stood
    /// for it: a 24px inline-block with <c>margin: 10px</c> aligned <c>top</c> or <c>middle</c> made a 24px
    /// line and stood at its top, where browsers make the line 44px tall and put the box 10px down it.
    /// </remarks>
    private static double MarginBoxTop(CssBox box, RectangleF rect) => rect.Top - VerticalMargin(box.ActualMarginTop);

    /// <summary>The bottom of the same margin box: see <see cref="MarginBoxTop"/>.</summary>
    private static double MarginBoxBottom(CssBox box, RectangleF rect) => rect.Bottom + VerticalMargin(box.ActualMarginBottom);

    private static double VerticalMargin(double margin) => double.IsNaN(margin) ? 0 : margin;

    /// <summary>
    /// How far below a box's top edge its baseline sits, for the purpose of aligning it on the line.
    /// </summary>
    /// <remarks>
    /// CSS2.1 §10.8 gives two answers. An ordinary inline box sits on the baseline of its own text,
    /// which is its font's ascent below its top. An <b>atomic</b> inline — an <c>inline-block</c>
    /// with no in-flow line boxes, and every inline <b>replaced</b> element — has its baseline at its
    /// bottom margin edge instead, so its whole height and that margin are ascent and it hangs above the line's
    /// baseline rather than straddling it.
    /// <para>
    /// Only the <c>inline-block</c> half of that was implemented, so an <c>&lt;img&gt;</c> was aligned
    /// by the ascent of a font it does not draw: every image on a line was placed the same ~13px
    /// below the line top regardless of its height, which reads as top-aligned and is what a page
    /// with images of two different heights on one line showed. The line-box <em>height</em> code has
    /// always assumed the other rule — <see cref="CreateLineBoxes"/> extends a line below a tall
    /// image by the strut's descent precisely because the image's bottom is the baseline — so the
    /// two halves disagreed with each other, not merely with the spec.
    /// </para>
    /// </remarks>
    private static double BaselineAscentOf(CssBox box, CssLineBox lineBox)
    {
        if (!IsAtomicInline(box) || !lineBox.Rectangles.TryGetValue(box, out RectangleF rect))
            return box.ActualFont.Ascent;

        // An inline-block with a line of text in it and nothing clipped has that line's baseline.
        if (box.Display == CssConstants.InlineBlock && LastLineBaseline(box) is double baseline)
            return baseline - rect.Top;

        // An inline flex or grid container has its first item's, an inline table its first row's.
        if (AtomicInlineFirstBaseline(box) is double itemBaseline)
            return itemBaseline - rect.Top;

        return rect.Height + VerticalMargin(box.ActualMarginBottom);
    }

    /// <summary>
    /// The first in-flow item of a flex or grid container, in the order its items are laid out in,
    /// or null when it has none.
    /// </summary>
    /// <remarks>
    /// An inline box holding no words and no boxes is not an item: the white space between a
    /// container's elements generates none (CSS Flexbox §4).
    /// </remarks>
    internal static CssBox? FirstFlexOrGridItem(CssBox container)
    {
        foreach (var child in container.Boxes)
        {
            if (child.Display == CssConstants.None
                || child.Position is CssConstants.Absolute or CssConstants.Fixed)
            {
                continue;
            }

            if (child.Display == CssConstants.Inline && child.Words.Count == 0 && child.Boxes.Count == 0)
                continue;

            return child;
        }

        return null;
    }

    /// <summary>
    /// Where the baseline of an inline flex or grid container lies: its first item's first
    /// baseline, or that of the item its reversed order puts first
    /// (<see cref="CssBox.FlexBaselineItem"/>), or its rows do
    /// (<see cref="CssBox.GridBaselineItem"/>). For a table, that is the one of its first row
    /// (<see cref="TableBaseline"/>); and where the item has no line of text in it, the item's
    /// bottom border edge. Null for any other box, and for a container with no item, whose
    /// baseline is its bottom margin edge (<see cref="CssBox.UsesBottomMarginEdgeBaseline"/>).
    /// A <c>&lt;button&gt;</c> that is one only to centre its content has the baseline of its last line.
    /// </summary>
    /// <remarks>
    /// CSS Flexbox §8.5: a flex container's first baseline is that of its first item, or, where
    /// the item has none, one synthesized from its border box, which for the alphabetic baseline is
    /// its bottom edge (CSS Box Alignment). CSS Grid gives a grid container its first item's in the
    /// same way. An inline flex or grid container stood on the baseline with its
    /// bottom edge instead, a strut's descent below it, and the text in it stood as far below the
    /// text beside it as the item was below the container's top: a 32px inline-flex button, its
    /// 20px icon centred in it, made a 35.4px line of 14px text, where browsers make it 32px, the
    /// icon's bottom on the baseline and the rest of the button in the descent.
    /// </remarks>
    internal static double? FlexOrGridBaseline(CssBox box)
    {
        if (box.Display is not ("inline-flex" or "inline-grid"))
            return null;

        // A grid at the end of an inline-block goes by its rows in browsers, too, but LastLine looks for lines alone, and finds
        // none in a table.
        if (((box.Display == "inline-grid" ? box.GridBaselineItem : null) ?? BaselineItem(box)) is not { } item)
            return null;

        if (box.CentredButtonContent is { } content)
            return LastLineBaselineIn(content) ?? content.ActualBottom;

        return TableBaseline(item) ?? FirstLineBaseline(item) ?? item.ActualBottom;
    }

    /// <summary>
    /// The item whose first line a flex or grid container has its baseline from: the first one, or the one that its reversed
    /// order puts first (<see cref="CssBox.FlexBaselineItem"/>). Null for a container with no item.
    /// </summary>
    private static CssBox? BaselineItem(CssBox container) => container.FlexBaselineItem ?? FirstFlexOrGridItem(container);

    /// <summary>
    /// Where the baseline of an inline flex, grid or table container lies: its first item's (see
    /// <see cref="FlexOrGridBaseline"/>) or its first row's (see <see cref="TableBaseline"/>).
    /// Null for any other box, and for one with no item or row.
    /// </summary>
    internal static double? AtomicInlineFirstBaseline(CssBox box) =>
        FlexOrGridBaseline(box) ?? (box.Display == CssConstants.InlineTable ? TableBaseline(box) : null);

    /// <summary>
    /// Where the baseline of a table lies: its first row's. Null for any other box, and for a table
    /// with no row.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.8.1: the baseline of an <c>inline-table</c> is the baseline of its first row,
    /// which is that of its cells aligned <c>baseline</c>, each at its first line's, or at the bottom
    /// of its content where it has none (§17.5.3), however tall the row is. A row with no such cell,
    /// or only empty ones, has the lowest bottom content edge of its cells for one, as browsers give
    /// it: a <c>&lt;td&gt;</c> is aligned <c>middle</c> unless told otherwise, so text beside an inline
    /// table stands on its first row's bottom, above the padding there. The padding was not counted:
    /// with 3px of it around the text in the cell, the line was 25.2px tall, and is 22px in browsers.
    /// The first row is the header group's first, wherever the header group is, and the footer
    /// group's last of all.
    /// </remarks>
    internal static double? TableBaseline(CssBox box)
    {
        if (box.Display is not (CssConstants.Table or CssConstants.InlineTable) || FirstTableRow(box) is not { } row)
            return null;

        double? baseline = null;
        double? bottom = null;
        double leastEdges = double.MaxValue;

        foreach (var cell in row.Boxes)
        {
            if (cell.Display != CssConstants.TableCell)
                continue;

            double edges = cell.ActualPaddingBottom + cell.ActualBorderBottomWidth;
            leastEdges = Math.Min(leastEdges, edges);

            // A cell spanning rows reaches below this one, and counts as if it ended with it.
            if (HtmlTableSpans.GetRowSpan(cell) <= 1)
                bottom = Math.Max(bottom ?? double.MinValue, cell.ActualBottom);

            if ((string.IsNullOrEmpty(cell.VerticalAlign) || cell.VerticalAlign == CssConstants.Baseline)
                && !cell.Boxes.TrueForAll(IsCollapsedText))
            {
                double cellBaseline = FirstLineBaseline(cell) ?? cell.Location.Y + cell.HeightForItsContent - edges;
                baseline = Math.Max(baseline ?? double.MinValue, cellBaseline);
            }
        }

        return baseline ?? bottom - leastEdges;
    }

    /// <summary>Whether <paramref name="box"/> is a run of white space that has collapsed.</summary>
    private static bool IsCollapsedText(CssBox box) =>
        box.HtmlTag == null && box.Text.Length > 0 && box.Words.Count == 0 && box.Boxes.Count == 0;

    /// <summary>The first row a table lays out, or null when it has none.</summary>
    private static CssBox? FirstTableRow(CssBox table)
    {
        CssBox? footerRow = null;

        foreach (var child in table.Boxes)
        {
            if (child.Display == "table-header-group" && FirstRowIn(child) is { } headerRow)
                return headerRow;
        }

        foreach (var child in table.Boxes)
        {
            if (child.Display == CssConstants.TableRow)
                return child;

            if (child.Display == "table-footer-group")
                footerRow ??= FirstRowIn(child);
            else if (child.Display == CssConstants.TableRowGroup && FirstRowIn(child) is { } row)
                return row;
        }

        return footerRow;
    }

    private static CssBox? FirstRowIn(CssBox group) =>
        group.Boxes.Find(child => child.Display == CssConstants.TableRow);

    /// <summary>
    /// Where the baseline of the first in-flow line box in <paramref name="box"/> lies, where its
    /// words aligned to the baseline stand, or null when it has no line with a word on it.
    /// </summary>
    internal static double? FirstLineBaseline(CssBox box)
    {
        // Words of its own are laid out on its container's lines, as an anonymous item's text is.
        if (box.Words.Count > 0 && !box.IsImage)
            return WordsBaseline(box.Words, box);

        return FirstLine(box) is { } first ? WordsBaseline(first.Words, box) ?? first.Baseline : null;
    }

    /// <summary>The first in-flow line box in <paramref name="box"/> with a word on it, or that a <c>&lt;br&gt;</c> makes.</summary>
    private static CssLineBox? FirstLine(CssBox box)
    {
        CssLineBox? first = null;
        double firstTop = double.MaxValue;
        FindFirstLine(box, box, ref first, ref firstTop);
        return first;
    }

    private static void FindFirstLine(CssBox box, CssBox root, ref CssLineBox? first, ref double firstTop)
    {
        foreach (var line in box.LineBoxes)
        {
            double top = double.MaxValue;

            foreach (var word in line.Words)
            {
                if (word.OwnerBox != null && !IsInAbsposSubtree(word.OwnerBox, root))
                    top = Math.Min(top, word.Top);
            }

            // An empty line is one as well: a word would begin here.
            if (line.EmptyLineBreak is { } lineBreak && line.Baseline is double baseline)
                top = baseline - lineBreak.ActualFont.Ascent;

            if (top < firstTop)
            {
                first = line;
                firstTop = top;
            }
        }

        foreach (var child in box.Boxes)
        {
            if (child.Display == CssConstants.None
                || child.Position is CssConstants.Absolute or CssConstants.Fixed
                || child.Float != CssConstants.None
                || child.Display is CssConstants.InlineBlock or "inline-flex" or "inline-grid" or "inline-table")
            {
                continue;
            }

            FindFirstLine(child, root, ref first, ref firstTop);
        }
    }

    /// <summary>
    /// Where the baseline of an inline-block's last in-flow line box lies, or null when the
    /// inline-block's baseline is its bottom margin edge instead.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.8.1: the baseline of an <c>inline-block</c> is the baseline of its last line box
    /// in the normal flow, unless it has none or its <c>overflow</c> is not <c>visible</c> (see
    /// <see cref="CssBox.UsesBottomMarginEdgeBaseline"/>). The line is the lowest of the in-flow
    /// line boxes in it and in its in-flow blocks, not in the atomic inlines it holds, whose lines
    /// are their own; its baseline is where its words aligned to the baseline stand on it, a word
    /// of text its font's ascent below its top and an image at its bottom. A last line with an
    /// atomic inline on it has the baseline that the line has been aligned to, the text's and that
    /// box's: a <c>&lt;label&gt;</c> with a field in it stands with its text on that of the line.
    /// <para>
    /// The lines in a table are not looked at: browsers take an inline-block's baseline from the
    /// lines around a table, and one holding nothing but a table stands on its bottom margin edge,
    /// whatever the table holds. Taken from the table, the baseline of reCAPTCHA's label, the text
    /// in a cell in an inline-block, was that text's, while the inline-block beside it, whose cell
    /// holds nothing but the checkbox, stood on its bottom edge: the label's inline-block came out
    /// 61px lower, below the frame's bottom, where browsers put the two level.
    /// </para>
    /// </remarks>
    internal static double? LastLineBaseline(CssBox box)
    {
        if (box.Display != CssConstants.InlineBlock || box.UsesBottomMarginEdgeBaseline)
            return null;

        // An inline-block holding words of its own, as a ::before with display: inline-block does,
        // lays them out on its parent's line, and their baseline is its baseline.
        if (box.Words.Count > 0)
            return WordsBaseline(box.Words, box);

        return LastLineBaselineIn(box);
    }

    /// <summary>
    /// Where the baseline of the last in-flow line box in <paramref name="box"/> lies, whatever is on it, or null when there is
    /// none.
    /// </summary>
    private static double? LastLineBaselineIn(CssBox box)
    {
        if (LastLine(box) is not { } last)
            return LastEmptyLineBaseline(box);

        // An offset has moved the line, and what is in the box with it, but nothing beside the box (CSS 2.1 §9.4.3).
        double moved = last.OwnerBox.Location.Y - last.OwnerBox.PlacedAt.Y;

        foreach (var key in last.Rectangles.Keys)
        {
            // The words on the line may all be raised, or belong to such a box.
            if (last.Baseline is { } aligned && IsNestedAtomicInline(key, box))
                return aligned - moved;
        }

        return (WordsBaseline(last.Words, box) ?? last.Baseline) - moved;
    }

    /// <summary>
    /// Where the words aligned to the baseline among <paramref name="words"/> stand, a word of text
    /// its font's ascent below its top and an image at its bottom; where any of them does when none
    /// is aligned to it; or null when there are no words in the flow of <paramref name="root"/>.
    /// </summary>
    private static double? WordsBaseline(IEnumerable<CssRect> words, CssBox root)
    {
        double aligned = double.MinValue;
        double any = double.MinValue;

        foreach (var word in words)
        {
            if (word.OwnerBox == null || IsInAbsposSubtree(word.OwnerBox, root))
                continue;

            double wordBaseline = word.Top + (word.IsImage
                ? word.Height
                : word.OwnerBox.ActualFont.Ascent);

            any = Math.Max(any, wordBaseline);

            if (string.IsNullOrEmpty(word.OwnerBox.VerticalAlign) || word.OwnerBox.VerticalAlign == CssConstants.Baseline)
                aligned = Math.Max(aligned, wordBaseline);
        }

        double found = aligned > double.MinValue ? aligned : any;
        return found > double.MinValue ? found : null;
    }

    /// <summary>
    /// Where the baseline of the last line in <paramref name="box"/>, an inline-block, lies when nothing
    /// is on its lines but their struts: when it holds <c>&lt;br&gt;</c>s and empty inline boxes that make
    /// lines (see <see cref="IsMadeByEmptyInlineBoxes"/>), in inline boxes and blocks or not. Null when it
    /// holds anything else, or no line.
    /// </summary>
    /// <remarks>
    /// A <c>&lt;br&gt;</c> makes a line as tall as the line height. An inline-block holding one, and no
    /// word, stood on its bottom margin edge, as one without a line does. In a block that is a scroll
    /// container it still does: browsers go by the block's bottom there, not by its lines.
    /// </remarks>
    internal static double? LastEmptyLineBaseline(CssBox box)
    {
        double lineTop = 0;
        double? baseline = null;

        bool HoldsOnlyEmptyLines(CssBox parent)
        {
            if (!parent.IsInlineNonReplaced)
                lineTop = parent.Location.Y + parent.ActualBorderTopWidth + parent.ActualPaddingTop;

            foreach (var child in parent.Boxes)
            {
                if (child.Display == CssConstants.None
                    || child.Float != CssConstants.None
                    || child.Position is CssConstants.Absolute or CssConstants.Fixed)
                {
                    continue;
                }

                if (child.IsBrElement)
                {
                    baseline = lineTop + HalfLeading(child) + child.ActualFont.Ascent;
                    lineTop += child.ActualLineHeight;
                    continue;
                }

                bool countsLines = child.IsBlock
                    ? !CssBoxProperties.IsScrolled(child.OverflowY)
                    : child.IsInlineNonReplaced;

                if (!countsLines || child.Words.Count > 0 || !HoldsOnlyEmptyLines(child))
                    return false;

                // An inline box with nothing on its lines has a rectangle only on one that it makes.
                if (child.IsInlineNonReplaced && child.Rectangles.Count > 0)
                    baseline = child.LastHostingLineBox?.Baseline ?? baseline;
            }

            if (parent.IsBlock)
                lineTop = parent.ActualBottom + parent.ActualMarginBottom;

            return true;
        }

        return HoldsOnlyEmptyLines(box) ? baseline : null;
    }

    /// <summary>
    /// The last in-flow line box in <paramref name="box"/> and its in-flow blocks, in the order of the content, or null when
    /// there is none. A flex or grid container counts with the first one of its first item, as in browsers.
    /// </summary>
    private static CssLineBox? LastLine(CssBox box)
    {
        if (InlineFloats.IsFlexOrGridContainer(box))
            return BaselineItem(box) is { } item ? FirstLine(item) : null;

        if (box.LineBoxes.FindLast(static line => line.BelowBaseline != null) is { } last)
            return last;

        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            var child = box.Boxes[i];

            if (child.Display == CssConstants.None
                || child.Position is CssConstants.Absolute or CssConstants.Fixed
                || child.Float != CssConstants.None
                || child.Display is CssConstants.InlineBlock or "inline-flex" or "inline-grid" or "inline-table"
                || child.Display == CssConstants.Table)
            {
                continue;
            }

            if (LastLine(child) is { } line)
                return line;
        }

        return null;
    }

    /// <summary>
    /// Whether the box is an atomic inline-level box in the normal flow inside
    /// <paramref name="root"/>, other than an image, whose line it is a word of.
    /// </summary>
    private static bool IsNestedAtomicInline(CssBox box, CssBox root) =>
        box != root
        && box.Display is CssConstants.InlineBlock or "inline-flex" or "inline-grid" or "inline-table"
        && !IsInAbsposSubtree(box, root);

    /// <summary>
    /// Fits the rectangle of each inline box on <paramref name="line"/> that holds no words of its
    /// own around what the boxes in it hold, where vertical alignment has put it.
    /// </summary>
    /// <remarks>
    /// Such a box's rectangle is what the flow found around its contents before the line's baseline
    /// moved them, and CssLineBox.SetBaseLine cannot place it from words it does not hold: it
    /// measured its offset from its first word, which the pass had already moved. A span around
    /// "a" beside an empty 30px inline-block stayed at the top of the line, and getBoundingClientRect,
    /// which unions these rectangles, reported the line's top, where the "a" was drawn 15.15px down
    /// and browsers report 15.
    /// </remarks>
    private static void FitWordlessInlineBoxes(CssLineBox line)
    {
        foreach (var box in new List<CssBox>(line.Rectangles.Keys))
            FitToContent(box, line);
    }

    /// <summary>
    /// Gives each empty inline box the flow put on <paramref name="line"/> its rectangle there, now
    /// that the line's baseline is placed: its font's content area on its own baseline, 0 wide at the
    /// left of its content, with its padding and border around that.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS 2.1 §9.4.2 and §10.8, CSS Inline 3: an empty inline element still generates an inline box,
    /// with its margins, padding, borders and line height, whose content area is as tall as its font
    /// and 0 wide. The flow gives it no rectangle, only a location at the top of its line (FlowBox),
    /// and nothing else gave it one: script read it 0 × 0 there, and its background and border were
    /// not painted. In 16px/20px text an empty span with <c>padding: 0 2px</c> was 0 × 0 at the top of
    /// its line, 2px right of where it starts, where browsers make it 4 × 17 around the baseline.
    /// </para>
    /// <para>
    /// It gets one only now, once the line's alignment has moved it with what else is on the line,
    /// and before the line is measured, which leaves out the rectangles of inline boxes (their words
    /// measure the line); and only on a line holding something in the flow besides, or one that such
    /// boxes make (<see cref="IsMadeByEmptyInlineBoxes"/>). Any other stays no line, as the flow
    /// leaves it, and a rectangle would make it count as one and take the strut's height. The inline
    /// boxes around the box take it in along the line, and keep their own height
    /// (CssLineBox.UpdateRectangleAlongLine). A box in a subtree aligned <c>top</c> or
    /// <c>bottom</c>, which is aligned to the line box with its subtree, waits until the line is settled
    /// (<see cref="PlaceEmptyInlineBoxesAlignedToLine"/>), unless nothing else is on the line: that is as
    /// tall as the box then.
    /// </para>
    /// </remarks>
    private static void PlaceEmptyInlineBoxes(CssBox blockBox, CssLineBox line)
    {
        if (line.EmptyInlineBoxes.Count == 0 || line.Baseline is not double lineBaseline)
            return;

        bool holdsContent = HoldsInFlowContent(line, blockBox);

        if (!holdsContent && !IsMadeByEmptyInlineBoxes(line))
            return;

        foreach (var empty in line.EmptyInlineBoxes)
        {
            if (holdsContent && LineBoxAlignedRoot(empty.Box, blockBox) != null)
                continue;

            double left = empty.Box.Location.X;
            line.UpdateRectangleAlongLine(empty.Box, left, left, box => ContentAreaOn(lineBaseline, box));
        }
    }

    /// <summary>
    /// Gives each empty inline box on <paramref name="line"/> that is aligned to the top or bottom of the line,
    /// now that it is settled between <paramref name="lineTop"/> and <paramref name="lineBottom"/>, its
    /// rectangle there (see <see cref="PlaceEmptyInlineBoxes"/>). One in a box so aligned that holds anything
    /// else on the line is left where the flow put it.
    /// </summary>
    private static void PlaceEmptyInlineBoxesAlignedToLine(CssLineBox line, double lineTop, double lineBottom)
    {
        var placed = new HashSet<CssBox>();

        foreach (var empty in line.EmptyInlineBoxes)
        {
            if (LineBoxAlignedRoot(empty.Box, line.OwnerBox) is not { } root
                || (line.Rectangles.ContainsKey(root) && !placed.Contains(root)))
            {
                continue;
            }

            double left = empty.Box.Location.X;
            line.UpdateRectangleAlongLine(empty.Box, left, left, box =>
            {
                double top = root.VerticalAlign == CssConstants.Top
                    ? lineTop + HalfLeading(box)
                    : lineBottom - LeadingBelow(box) - box.ActualFont.Height;
                return (top, top + box.ActualFont.Height);
            });
            placed.Add(root);
        }

        if (placed.Count > 0)
            line.AssignRectanglesToBoxes();
    }

    /// <summary>
    /// Where the content area of <paramref name="box"/>, an inline box, starts and ends on a line whose
    /// baseline is at <paramref name="lineBaseline"/>: on the box's own baseline, as tall as its own font
    /// (CSS 2.1 §10.6.1).
    /// </summary>
    private static (double Top, double Bottom) ContentAreaOn(double lineBaseline, CssBox box)
    {
        double baseline = lineBaseline + ParentBaselineShift(box) + BaselineShift(box);
        double top = baseline - box.ActualFont.Ascent;
        return (top, top + box.ActualFont.Height);
    }

    /// <summary>
    /// Notes how the inline boxes on <paramref name="line"/> differ from their rectangles there, which are around what they
    /// hold (<see cref="FontBoxEdges"/>). One with text of its own does not: that is as tall as its font.
    /// </summary>
    /// <param name="holdsFlexItems">Whether what is on the line are the items of a flex container, which are no inline boxes.</param>
    private static void FindFontBoxes(CssLineBox line, bool holdsFlexItems)
    {
        line.FontBoxes.Clear();

        foreach (var (box, rectangle) in line.Rectangles)
        {
            if (!box.IsInlineNonReplaced || (holdsFlexItems && box.ParentBox == line.OwnerBox) || IsInAbsposSubtree(box, line.OwnerBox)
                || line.WordsOf(box).Count > 0 || (BaselineOfNestedBoxes(line, box) ?? BaselineAround(line, box)) is not double baseline)
            {
                continue;
            }

            var (top, bottom) = ContentAreaOn(baseline, box);
            var edges = new FontBoxEdges(0, (float)(top - box.ActualPaddingTop - box.ActualBorderTopWidth - rectangle.Top),
                0, (float)(bottom + box.ActualPaddingBottom + box.ActualBorderBottomWidth - rectangle.Bottom));

            if (Math.Abs(edges.Top) > 0.01 || Math.Abs(edges.Bottom) > 0.01)
                line.FontBoxes[box] = edges;
        }
    }

    /// <summary>
    /// The baseline of <paramref name="line"/> by an inline-block in <paramref name="box"/> that has nothing but other boxes
    /// placed whole on its last line, where the box has no text. Null where there is none.
    /// </summary>
    /// <remarks>
    /// Such an inline-block stands on its bottom margin edge here (<see cref="CssBox.UsesBottomMarginEdgeBaseline"/>), and in
    /// browsers with its last line, which is higher. The line's baseline is too low for the box around it by that.
    /// </remarks>
    private static double? BaselineOfNestedBoxes(CssLineBox line, CssBox box)
    {
        foreach (var word in line.Words)
        {
            if (!word.IsImage && IsIn(word.OwnerBox))
                return null;
        }

        foreach (var held in line.Rectangles.Keys)
        {
            if (held is { Display: CssConstants.InlineBlock, UsesBottomMarginEdgeBaseline: true } && IsBaselineAligned(held)
                && !CssBoxProperties.IsScrolled(held.OverflowY) && IsIn(held)
                && LastLine(held) is { } last && HoldsAtomicBox(last, last.OwnerBox) && LastLineBaselineIn(held) is double baseline)
            {
                return baseline - ParentBaselineShift(held);
            }
        }

        return null;

        bool IsIn(CssBox inner)
        {
            for (var around = inner.ParentBox; around != null && around != line.OwnerBox; around = around.ParentBox)
            {
                if (around == box)
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// The baseline of <paramref name="line"/> as it is for <paramref name="box"/>, an inline box on it. What is in a box aligned
    /// to the top or bottom of the line does not stand on the line's own baseline, but on one that goes by what else is in there.
    /// Null where nothing tells of it.
    /// </summary>
    private static double? BaselineAround(CssLineBox line, CssBox box)
    {
        if (LineBoxAlignedRoot(box, line.OwnerBox) is not { } root)
            return line.Baseline;

        foreach (var (other, rectangle) in line.Rectangles)
        {
            if (LineBoxAlignedRoot(other, line.OwnerBox) != root)
                continue;

            double baseline;

            if (line.WordsOf(other) is [{ IsImage: false } word, ..])
                baseline = word.Top + other.ActualFont.Ascent;
            else if (IsAtomicInline(other) && IsBaselineAligned(other))
                baseline = rectangle.Top + BaselineAscentOf(other, line) - (other.Position == CssConstants.Relative ? CssBoxHelper.GetRelativeOffsetY(other) : 0);
            else
                continue;

            return baseline - ParentBaselineShift(other) - BaselineShift(other);
        }

        return null;
    }

    /// <summary>
    /// Readies the empty inline boxes the flow put on <paramref name="line"/> for its alignment: moves
    /// each one that ends the line back over the collapsible white space before it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Text 3 §4.1.3: collapsible white space at the end of a line is removed, and white space
    /// with nothing but empty inline boxes after it is at the end. The flow keeps it, and puts what
    /// comes next after it; the word before it ends the line without it (CssRect.Right). Placed
    /// where the flow put it, an empty span with <c>padding: 0 2px</c> after "abc " stood a space
    /// after "abc", 30.24px in, where browsers put it right after "abc", 25.8px in; it moved a
    /// right-aligned "abc" left by the space; and after a word that wrapped it stood past the end
    /// of its line.
    /// </para>
    /// </remarks>
    private static void SettleEmptyInlineBoxes(CssLineBox line)
    {
        for (int i = 0; i < line.EmptyInlineBoxes.Count; i++)
        {
            var empty = line.EmptyInlineBoxes[i];
            if (empty.SpaceBefore is double space && empty.ContentBefore == line.ContentCount)
            {
                var box = empty.Box;
                box.Location = new PointF((float)(box.Location.X - space), box.Location.Y);

                // The space is gone; a pass over the line again (see CssLineBox.AssignRectanglesToBoxes)
                // does not take it away twice.
                line.EmptyInlineBoxes[i] = empty with { SpaceBefore = null, X = box.Location.X };
            }
        }
    }

    /// <summary>
    /// Whether an empty inline box on <paramref name="line"/> makes it a line, whatever else is on it: one
    /// with a margin, padding or a border at its left or right, or in an inline box that starts or ends there
    /// with one (CSS 2.1 §9.4.2). As in browsers, those above and below do not count.
    /// </summary>
    /// <remarks>
    /// Such a line was empty. Under a link with <c>padding-left: 20px</c> that holds only a positioned icon,
    /// the page went on where the link is, 16px too high.
    /// </remarks>
    private static bool IsMadeByEmptyInlineBoxes(CssLineBox line)
    {
        foreach (var empty in line.EmptyInlineBoxes)
        {
            if (MakesLine(empty.Box, line))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="empty"/>, an empty inline box on <paramref name="line"/>, is one that makes it
    /// a line (see <see cref="IsMadeByEmptyInlineBoxes"/>).
    /// </summary>
    private static bool MakesLine(CssBox empty, CssLineBox line)
    {
        // Where line-height is 0, such a line has no height, either.
        if (line.OwnerBox.ActualLineHeight <= 0)
            return false;

        for (var box = empty; box != null && box != line.OwnerBox; box = box.ParentBox)
        {
            var (hasLeft, hasRight) = line.SidesOnLine(box);
            hasLeft &= LeftMargin(box) != 0 || box.ActualBorderLeftWidth != 0 || box.ActualPaddingLeft != 0;
            hasRight &= RightMargin(box) != 0 || box.ActualBorderRightWidth != 0 || box.ActualPaddingRight != 0;

            if ((hasLeft || hasRight) && !IsBrokenAroundNothing(box, line.OwnerBox))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="box"/>, an inline box in <paramref name="block"/>, is only a piece of its element,
    /// which goes on past a block that holds nothing in the flow.
    /// </summary>
    /// <remarks>
    /// The host breaks an inline element around the blocks in it (CSS 2.1 §9.2.1.1), and takes a positioned image
    /// with <c>display: block</c> for one of them. A link with padding is then an empty piece with the padding, the
    /// image, and a piece with the text, which browsers have on one line.
    /// </remarks>
    internal static bool IsBrokenAroundNothing(CssBox box, CssBox block)
    {
        if (block.HtmlTag != null || box.HtmlTag == null)
            return false;

        foreach (var sibling in block.ParentBox?.Boxes ?? [])
        {
            if (sibling.IsBlockifiedInlineSplit && sibling.HtmlTag == box.HtmlTag && !HoldsAnythingInFlow(sibling))
                return true;
        }

        return false;

        static bool HoldsAnythingInFlow(CssBox box) => box.Words.Count > 0 || box.Boxes.Exists(child =>
            child.Display != CssConstants.None
            && child.Float == CssConstants.None
            && child.Position is not (CssConstants.Absolute or CssConstants.Fixed)
            && ((child.HtmlTag != null && !child.IsBlockifiedInlineSplit) || HoldsAnythingInFlow(child)));
    }

    /// <summary>
    /// Whether <paramref name="line"/> holds a word or a box in the flow of
    /// <paramref name="blockBox"/>, not in an absolutely or fixed positioned subtree.
    /// </summary>
    internal static bool HoldsInFlowContent(CssLineBox line, CssBox blockBox)
    {
        foreach (var word in line.Words)
        {
            if (!IsInAbsposSubtree(word.OwnerBox, blockBox))
                return true;
        }

        foreach (var box in line.Rectangles.Keys)
        {
            if (!IsInAbsposSubtree(box, blockBox))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The top and bottom of what <paramref name="box"/> holds on <paramref name="line"/>, fitting
    /// its rectangle around them first where it holds no words of its own; null when it has no
    /// rectangle on the line.
    /// </summary>
    private static (double Top, double Bottom)? FitToContent(CssBox box, CssLineBox line)
    {
        if (!line.Rectangles.TryGetValue(box, out RectangleF r))
            return null;

        // What a box's vertical padding and border enclose is its own; the box around it reaches
        // only as far as its content (see CssLineBox.UpdateRectangle). An atomic box counts whole.
        if (box.IsImage || box.Display != CssConstants.Inline)
            return (r.Top, r.Bottom);

        double topSpacing = box.ActualBorderTopWidth + box.ActualPaddingTop;
        double bottomSpacing = box.ActualBorderBottomWidth + box.ActualPaddingBottom;

        if (box.Words.Count > 0)
            return (r.Top + topSpacing, r.Bottom - bottomSpacing);

        double top = double.MaxValue, bottom = double.MinValue;

        foreach (var child in box.Boxes)
        {
            if (FitToContent(child, line) is not var (childTop, childBottom))
                continue;

            top = Math.Min(top, childTop);
            bottom = Math.Max(bottom, childBottom);
        }

        if (top > bottom)
            return (r.Top + topSpacing, r.Bottom - bottomSpacing);

        line.Rectangles[box] = RectangleF.FromLTRB(r.Left, (float)(top - topSpacing), r.Right, (float)(bottom + bottomSpacing));
        return (top, bottom);
    }

    /// <summary>
    /// Whether the box is an atomic inline-level box whose baseline is its bottom margin edge: an
    /// <c>inline-block</c>, or an inline replaced element (an image — the only replaced content that
    /// reaches a line box as a word of its own).
    /// </summary>
    private static bool IsAtomicInline(CssBox box) =>
        box.Display is CssConstants.InlineBlock or "inline-flex" or "inline-grid" or CssConstants.InlineTable || box.IsImage;

    /// <summary>
    /// Whether a <c>vertical-align</c> value positions the box against the <em>parent's font
    /// metrics</em> rather than against the line's baseline — <c>middle</c>, <c>text-top</c> and
    /// <c>text-bottom</c> (CSS2.1 §10.8.1). <c>top</c>/<c>bottom</c> align against the line box
    /// itself and are handled by their own second pass; every other value, including
    /// <c>sub</c>/<c>super</c> and a length, is an offset <em>from</em> the baseline and so does
    /// help establish it.
    /// </summary>
    private static bool IsAlignedToParentFontMetrics(string verticalAlign) =>
        verticalAlign == CssConstants.Middle
        || verticalAlign == CssConstants.TextTop
        || verticalAlign == CssConstants.TextBottom;

    /// <summary>
    /// Whether the box stands on the line's baseline: <c>vertical-align: baseline</c>, the initial
    /// value (CSS2.1 §10.8.1).
    /// </summary>
    private static bool IsBaselineAligned(CssBox box) =>
        string.IsNullOrEmpty(box.VerticalAlign) || box.VerticalAlign == CssConstants.Baseline;

    /// <summary>
    /// How far <c>vertical-align: sub</c> lowers the box's baseline below its parent's: a fifth of
    /// the parent's font size, and a pixel, as Chromium has it. CSS 2.1 §10.8.1 leaves "the proper
    /// position for subscripts of the parent's box" to the user agent, but it is the parent's font
    /// that sets it, not the box's own height: half the height of the box lowered a 60px
    /// inline-block by 30px, where browsers lower it by about 4px.
    /// </summary>
    private static double SubscriptShift(CssBox box) => ParentEmHeight(box) / 5 + 1;

    /// <summary>
    /// How far <c>vertical-align: super</c> raises the box's baseline above its parent's: a third
    /// of the parent's font size, and a pixel, as Chromium has it. A fifth of the box's own height
    /// raised a 10px inline-block by 2px, where browsers raise it by about 6px.
    /// </summary>
    private static double SuperscriptShift(CssBox box) => ParentEmHeight(box) / 3 + 1;

    /// <summary>The font size, in CSS pixels, of the box's parent, or of the box if it has none.</summary>
    private static double ParentEmHeight(CssBox box) => (box.ParentBox ?? box).GetEmHeight();

    /// <summary>
    /// How far a <c>&lt;length&gt;</c> or <c>&lt;percentage&gt;</c> value of
    /// <c>vertical-align</c> raises the box, a percentage being of the box's own line height
    /// (CSS 2.1 §10.8.1); 0 for any other value.
    /// </summary>
    private static double LengthRaise(CssBox box)
    {
        if (string.IsNullOrEmpty(box.VerticalAlign) || box.VerticalAlign == CssConstants.Baseline)
            return 0;

        double lineHeight = box.ActualLineHeight > 0 ? box.ActualLineHeight : box.ActualFont.Height;
        double offset = box.ParseLength(box.VerticalAlign, lineHeight);
        return double.IsNaN(offset) ? 0 : offset;
    }

    /// <summary>
    /// How far below the line's baseline the baseline of the box's parent lies: each inline box
    /// around the box, up to the block, that <c>sub</c>, <c>super</c> or a length lowers or raises
    /// from its own parent's baseline moves it by as much, and so does one that <c>middle</c>,
    /// <c>text-top</c> or <c>text-bottom</c> aligns to its parent's font (ParentFontShift). One
    /// aligned <c>top</c> or <c>bottom</c> moves it by nothing here: it is aligned to the line box
    /// with what is in it once the rest of the line is (<see cref="LineBoxAlignedRoot"/>).
    /// </summary>
    private static double ParentBaselineShift(CssBox box)
    {
        double shift = 0;
        for (var parent = box.ParentBox; parent is { Display: CssConstants.Inline }; parent = parent.ParentBox)
            shift += BaselineShift(parent);

        return shift;
    }

    /// <summary>
    /// How far below its parent's baseline the box's own <c>vertical-align</c> puts its baseline:
    /// <c>sub</c> lowers it and <c>super</c> raises it, a length raises it by as much, and an inline
    /// box aligned to its parent's font moves it as <see cref="ParentFontShift"/> does. 0 for a box
    /// on the baseline, or aligned <c>top</c> or <c>bottom</c>.
    /// </summary>
    private static double BaselineShift(CssBox box) => box.VerticalAlign switch
    {
        CssConstants.Sub => SubscriptShift(box),
        CssConstants.Super => -SuperscriptShift(box),
        CssConstants.Middle or CssConstants.TextTop or CssConstants.TextBottom => ParentFontShift(box),
        _ => -LengthRaise(box),
    };

    /// <summary>
    /// How far below its parent's baseline an inline, non-replaced box that <c>middle</c>,
    /// <c>text-top</c> or <c>text-bottom</c> aligns to its parent's font puts its own baseline; 0
    /// for any other box.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.8.1 aligns an inline, non-replaced box by its line height: its glyphs with half
    /// its leading above them and the rest below (<see cref="HalfLeading"/>,
    /// <see cref="LeadingBelow"/>). <c>text-top</c> puts the top of that at the top of the parent's
    /// content area, its font's ascent above its baseline; <c>text-bottom</c> puts the bottom at the
    /// bottom of it, its font's descent below; <c>middle</c> puts its middle half the parent's
    /// x-height above the parent's baseline, taken as a quarter of the parent's font height as for
    /// an atomic box.
    /// </remarks>
    private static double ParentFontShift(CssBox box)
    {
        if (!box.IsInlineNonReplaced || !IsAlignedToParentFontMetrics(box.VerticalAlign))
            return 0;

        var parentFont = (box.ParentBox ?? box).ActualFont;
        double above = box.ActualFont.Ascent + HalfLeading(box);
        double below = DescentOf(box.ActualFont) + LeadingBelow(box);

        return box.VerticalAlign switch
        {
            CssConstants.TextTop => above - parentFont.Ascent,
            CssConstants.TextBottom => DescentOf(parentFont) - below,
            _ => (above - below) / 2 - parentFont.Height / 4,
        };
    }

    /// <summary>
    /// The font of the box's parent, whose content area <c>text-top</c> and
    /// <c>text-bottom</c> align the box to: an inline box around it, or the block the line is in.
    /// </summary>
    private static ILayoutFont? ParentFontOf(CssBox box, CssLineBox lineBox) => (box.ParentBox ?? lineBox.OwnerBox)?.ActualFont;

    /// <summary>
    /// The inline boxes on <paramref name="lineBox"/> that hold no text on it, only images or boxes
    /// placed on it whole: the inline boxes around those, up to the block, that no word of text on
    /// the line is in. On a line that empty inline boxes make by themselves
    /// (<see cref="IsMadeByEmptyInlineBoxes"/>), those and the ones around them.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.8.1 makes every inline box as tall as its line height around its own font,
    /// whatever it holds, and the line box holds them all. One holding text reaches as far as its
    /// words do, the leading around them with them (<see cref="WordLayoutTop"/>,
    /// <see cref="WordLayoutBottom"/>); one of these reaches as far as its own strut does
    /// (<see cref="StrutOnlyExtent"/>).
    /// </remarks>
    private static List<CssBox> StrutOnlyInlineBoxes(CssLineBox lineBox)
    {
        var block = lineBox.OwnerBox;

        if (!HoldsAtomicBox(lineBox, block))
        {
            if (lineBox.Words.Count > 0 || !IsMadeByEmptyInlineBoxes(lineBox))
                return NoBoxes;

            var empties = new List<CssBox>();
            foreach (var empty in lineBox.EmptyInlineBoxes)
            {
                for (var box = empty.Box; box != null && box != block && !empties.Contains(box); box = box.ParentBox)
                    empties.Add(box);
            }

            return empties;
        }

        var holdingText = new HashSet<CssBox>();

        foreach (var word in lineBox.Words)
        {
            if (word.IsImage)
                continue;

            for (var box = word.OwnerBox; box != null && box != block && box.IsInlineNonReplaced; box = box.ParentBox)
                holdingText.Add(box);
        }

        var boxes = new List<CssBox>();
        foreach (var atomic in lineBox.Rectangles.Keys)
        {
            if (atomic.IsInlineNonReplaced || atomic.IsBrElement || IsInAbsposSubtree(atomic, block))
                continue;

            for (var box = atomic.ParentBox; box != null && box != block && box.IsInlineNonReplaced; box = box.ParentBox)
            {
                if (!holdingText.Contains(box) && !boxes.Contains(box))
                    boxes.Add(box);
            }
        }

        return boxes;
    }

    private static readonly List<CssBox> NoBoxes = [];

    private static bool HoldsAtomicBox(CssLineBox lineBox, CssBox block)
    {
        foreach (var box in lineBox.Rectangles.Keys)
        {
            if (!box.IsInlineNonReplaced && !box.IsBrElement && !IsInAbsposSubtree(box, block))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Where the inline box of <paramref name="box"/>, an inline box holding no text on its line
    /// (<see cref="StrutOnlyInlineBoxes"/>), starts and ends: its line height around its own font's
    /// glyphs, half its leading above them and the rest below, on its own baseline, which the inline
    /// boxes around it and its own alignment move off the line's.
    /// </summary>
    private static (double Top, double Bottom) StrutOnlyExtent(CssBox box, double lineBaseline)
    {
        double baseline = lineBaseline + ParentBaselineShift(box) + BaselineShift(box);

        return (baseline - box.ActualFont.Ascent - HalfLeading(box),
            baseline + DescentOf(box.ActualFont) + LeadingBelow(box));
    }

    /// <summary>
    /// The tallest line height among the inline boxes around <paramref name="box"/>, up to
    /// <paramref name="blockbox"/>; 0 where there are none.
    /// </summary>
    private static double InlineBoxesLineHeight(CssBox box, CssBox blockbox)
    {
        double lineHeight = 0;
        for (var parent = box.ParentBox; parent != null && parent != blockbox && parent.IsInlineNonReplaced; parent = parent.ParentBox)
            lineHeight = Math.Max(lineHeight, parent.ActualLineHeight > 0 ? parent.ActualLineHeight : parent.ActualFont.Height);

        return lineHeight;
    }

    /// <summary>
    /// The box aligned <c>top</c> or <c>bottom</c> whose aligned subtree the box is in on a line of
    /// <paramref name="block"/>: the box itself, or the nearest inline box around it, up to the
    /// block, that is aligned so; null for a box in none.
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §10.8.1: the aligned subtree of an inline element is the element and the aligned
    /// subtrees of its inline children not aligned <c>top</c> or <c>bottom</c> themselves, which
    /// are aligned subtrees of their own.
    /// </remarks>
    private static CssBox? LineBoxAlignedRoot(CssBox? box, CssBox? block)
    {
        for (var b = box; b != null && b != block; b = b.ParentBox)
        {
            if (b.VerticalAlign is CssConstants.Top or CssConstants.Bottom)
                return b;

            if (b.ParentBox is not { Display: CssConstants.Inline })
                break;
        }

        return null;
    }

    /// <summary>
    /// Where the aligned subtree of <paramref name="root"/>, a box aligned <c>top</c> or
    /// <c>bottom</c>, starts and ends on <paramref name="lineBox"/>: a box placed on the line whole
    /// is its margin box, and an inline box reaches as far as the words and whole boxes in its
    /// subtree, each word with the leading around it (<see cref="WordLayoutTop"/>,
    /// <see cref="WordLayoutBottom"/>). <see cref="double.MaxValue"/> and
    /// <see cref="double.MinValue"/> for an inline box with nothing in its subtree on the line.
    /// </summary>
    private static (double Top, double Bottom) AlignedSubtreeExtent(CssLineBox lineBox, CssBox root)
    {
        if (!root.IsInlineNonReplaced)
        {
            var rect = lineBox.Rectangles[root];
            return (MarginBoxTop(root, rect), MarginBoxBottom(root, rect));
        }

        double top = double.MaxValue;
        double bottom = double.MinValue;

        foreach (var (box, rect) in lineBox.Rectangles)
        {
            if (!box.IsInlineNonReplaced && LineBoxAlignedRoot(box, lineBox.OwnerBox) == root)
            {
                top = Math.Min(top, MarginBoxTop(box, rect));
                bottom = Math.Max(bottom, MarginBoxBottom(box, rect));
            }
        }

        foreach (var word in lineBox.Words)
        {
            if (LineBoxAlignedRoot(word.OwnerBox, lineBox.OwnerBox) == root)
            {
                top = Math.Min(top, WordLayoutTop(word));
                bottom = Math.Max(bottom, WordLayoutBottom(word));
            }
        }

        return (top, bottom);
    }

    /// <summary>
    /// Moves the aligned subtree of <paramref name="root"/>, an inline box aligned <c>top</c> or
    /// <c>bottom</c>, down <paramref name="lineBox"/> by <paramref name="shift"/>: the boxes placed
    /// on the line whole with what is in them, and the words of the inline boxes in it.
    /// </summary>
    /// <remarks>
    /// An inline box's words are moved as vertical alignment moves them everywhere else, through
    /// <see cref="CssLineBox.SetBaseLine"/>, which takes the box's rectangle with them as far as it
    /// takes any inline box's.
    /// </remarks>
    private static void ShiftAlignedSubtree(CssLineBox lineBox, CssBox root, double shift)
    {
        foreach (var box in new List<CssBox>(lineBox.Rectangles.Keys))
        {
            if (LineBoxAlignedRoot(box, lineBox.OwnerBox) != root)
                continue;

            var words = lineBox.WordsOf(box);

            if (box.IsInlineNonReplaced)
            {
                if (words.Count > 0)
                    lineBox.SetBaseLine(box, words[0].Top + shift);

                continue;
            }

            ShiftOnLine(lineBox, box, shift);

            foreach (var word in words)
                word.Top += shift;
        }
    }

    /// <summary>
    /// Whether an inline box around the box, up to the block, is aligned to its parent's font
    /// (<see cref="IsAlignedToParentFontMetrics"/>).
    /// </summary>
    private static bool IsInsideBoxAlignedToParentFont(CssBox box)
    {
        for (var parent = box.ParentBox; parent is { Display: CssConstants.Inline }; parent = parent.ParentBox)
        {
            if (IsAlignedToParentFontMetrics(parent.VerticalAlign))
                return true;
        }

        return false;
    }

    private static void ApplyVerticalAlignment(CssLineBox lineBox)
    {
        // CSS2.1 §10.8.1: Boxes with vertical-align:top or bottom do not
        // contribute to the initial line box height calculation.  Collect
        // them for a second positioning pass.
        var topBottomBoxes = new HashSet<CssBox>();
        foreach (var box in lineBox.Rectangles.Keys)
        {
            if (box.VerticalAlign == CssConstants.Top || box.VerticalAlign == CssConstants.Bottom)
                topBottomBoxes.Add(box);
        }

        // CSS2.1 §10.8: The "strut" — an imaginary zero-width inline box
        // with the block container's font and line-height — establishes
        // the initial baseline of the line box.  This is critical when the
        // parent has font-size: 0 (e.g. .buckets { font: 0/0 }): the strut
        // baseline is at the top of the content area and must not be
        // overridden by child inline-block font metrics.
        double lineTop = double.MaxValue;
        double inlineBoxTop = double.MaxValue;
        foreach (var kvp in lineBox.Rectangles)
        {
            if (topBottomBoxes.Contains(kvp.Key))
                continue;

            // An inline box's padding and border are not part of the line (CSS2.1 §10.6.1), and
            // its rectangle reaches above the line by them: the strut stood that much higher.
            if (kvp.Key.IsInlineNonReplaced)
                inlineBoxTop = Math.Min(inlineBoxTop, kvp.Value.Top);
            else
                lineTop = Math.Min(lineTop, MarginBoxTop(kvp.Key, kvp.Value));
        }

        // The strut stands at the top of the line, where the flow put the line. An image stands
        // on the strut's baseline from the flow, below the line's top, and alone on its line it
        // put the baseline as far below again: at 16px/20px, a 10px image was 9.7px down its line
        // and the line 29.7px tall, where browsers put it 5px down a 20px line.
        //
        // A line holding only boxes aligned `top` or `bottom` has its strut as well, and they are
        // aligned to the line box it makes. It had none, and a 10px box aligned `bottom` alone in
        // 16px/20px text stood at the top of its line, where browsers put it 10px down.
        //
        // So has one with nothing on it but an empty inline box that makes it a line.
        bool holdsLineBoxAligned = IsMadeByEmptyInlineBoxes(lineBox);
        foreach (var box in topBottomBoxes)
            holdsLineBoxAligned |= !IsInAbsposSubtree(box, lineBox.OwnerBox);

        if ((lineTop < double.MaxValue || inlineBoxTop < double.MaxValue || holdsLineBoxAligned)
            && lineBox.FlowTop is double flowTop)
        {
            lineTop = Math.Min(lineTop, flowTop);
        }

        if (lineTop == double.MaxValue)
            lineTop = inlineBoxTop;

        // Start with the strut baseline: the block's font ascent below the line's top, and half
        // its leading above that. CSS 2.1 §10.8.1 gives the strut, as every inline box, its line
        // height with half the leading above its glyphs and half below; the glyphs stood at the
        // line's top, and a 16px letter in a 60px line was drawn at its top, where browsers draw
        // it 21px down.
        double strutAscent = lineBox.OwnerBox?.ActualFont.Ascent ?? 0;
        double baseline = (lineTop < double.MaxValue)
            ? lineTop + (lineBox.OwnerBox is { } owner ? HalfLeading(owner) : 0) + strutAscent
            : float.MinValue;

        // Non-inline-block boxes also contribute to the baseline — but only the ones that are
        // aligned *to* it. CSS2.1 §10.8.1: a box aligned `middle`, `text-top` or `text-bottom` is
        // positioned from the parent's font metrics, not from the line's baseline, so where its
        // own baseline would fall says nothing about where the line's is. Letting it push the
        // baseline down is self-defeating: the box is then placed relative to the baseline it just
        // moved, so it drives itself away from where it belongs. An `<img>` is the visible case,
        // because its baseline is its bottom edge — a `vertical-align: middle` image in a short
        // line put the baseline a whole image-height down and then centred the image on *that*,
        // leaving half an image of blank space above it. That is the band above the MediaWiki
        // thumbnail: the skin sets `line-height: 0` on the figure and `vertical-align: middle` on
        // the image, so the strut contributed nothing and the image's own bottom became the
        // baseline.
        //
        // An inline-block aligned to the baseline counts as well. One with a line of text in it
        // counts as the text does: its last line's baseline is its baseline. One whose baseline is
        // its bottom margin edge (CssBox.UsesBottomMarginEdgeBaseline) counts as an image does,
        // with that edge. Where either stands in the flow, at the line's top, its baseline can only
        // be at or below the strut's, so it can only move the line's baseline down, and the text
        // beside it with it, never raise the box above the line. One raised or lowered from the
        // baseline is left out, as every inline-block was, and placed from the baseline the rest of
        // the line sets.
        //
        // What is inside an inline box aligned to its parent's font stands where that box puts it,
        // and says no more about where the line's baseline is than the box does. Nor does what is
        // inside one aligned `top` or `bottom`, which is aligned to the line box with it: the text
        // of a span with `line-height: 40px` aligned `top` in 16px/20px text set the baseline half
        // its leading down, and the rest of the line stood beside it, 10px down, where browsers
        // leave it at the line's top.
        //
        // An inline box holding no text on the line counts below, by its own strut: its rectangle
        // here is the image's in it, if any, which the flow stands below the line's top.
        var strutOnly = StrutOnlyInlineBoxes(lineBox);

        foreach (var box in lineBox.Rectangles.Keys)
        {
            if (topBottomBoxes.Contains(box)
                || IsAlignedToParentFontMetrics(box.VerticalAlign)
                || IsInsideBoxAlignedToParentFont(box)
                || (topBottomBoxes.Count > 0 && LineBoxAlignedRoot(box, lineBox.OwnerBox) != null)
                || strutOnly.Contains(box))
            {
                continue;
            }

            bool bottomEdge = box.UsesBottomMarginEdgeBaseline;
            if (box.Display == CssConstants.InlineBlock
                && (!IsBaselineAligned(box) || (!bottomEdge && LastLineBaseline(box) == null)))
            {
                continue;
            }

            // An inline flex or grid container counts as an inline-block does, with its first
            // item's baseline (FlexOrGridBaseline) or its bottom margin edge.
            if (box.Display is "inline-flex" or "inline-grid" or CssConstants.InlineTable && !IsBaselineAligned(box))
                continue;

            // An inline box's text stands half its own leading below the line's top too, where
            // the flow put its words.
            double boxBaseline = lineBox.Rectangles[box].Top + BaselineAscentOf(box, lineBox)
                + (box.IsInlineNonReplaced ? HalfLeading(box) : 0);

            // A box lowered from the baseline, by its own alignment or by an inline box around it,
            // stands as much below where the flow put it, and starts at the line's top with the
            // baseline as much higher. Put where it would stand unlowered, the baseline was as
            // much too low: a span with `line-height: 40px` lowered 10px in 16px/20px text made a
            // 50px line, where browsers make it 40px. A box raised stands above the line's top,
            // and moves the line down after (CreateLineBoxes).
            boxBaseline -= Math.Max(0, ParentBaselineShift(box) + BaselineShift(box));
            baseline = Math.Max(baseline, boxBaseline);
        }

        // CSS 2.1 §10.8.1: an inline box is as tall as its line height around its own font whatever
        // it holds, and its strut stands at the line's top as the text of one holding text does. One
        // holding only an image or an inline-block counted for nothing, or as though its text started
        // where the image does: a span with `line-height: 40px` around an inline-block made a 20px
        // line of 16px/20px text, where browsers make it 40px.
        if (lineTop < double.MaxValue)
        {
            foreach (var box in strutOnly)
            {
                if (IsAlignedToParentFontMetrics(box.VerticalAlign)
                    || IsInsideBoxAlignedToParentFont(box)
                    || LineBoxAlignedRoot(box, lineBox.OwnerBox) != null)
                {
                    continue;
                }

                double boxBaseline = lineTop + HalfLeading(box) + box.ActualFont.Ascent
                    - Math.Max(0, ParentBaselineShift(box) + BaselineShift(box));
                baseline = Math.Max(baseline, boxBaseline);
            }
        }

        // CSS2.1 §10.8.1: an atomic inline-block's baseline is its bottom margin edge, so one aligned
        // to the baseline stands on the line's baseline with that edge, as an image does, and the
        // text beside it stands level with it: two of different heights have their bottoms flush,
        // and the words beside them stand on the same line as their bottoms. They were once left
        // where the flow put them, at the top of the line; then stood on the lowest bottom among
        // them, with the text left at the top, because the strut's baseline, measured with a font
        // height a third too large, sat well below the text and would have pushed them down past
        // it. With the font's height taken as it is, the line's baseline is where the text stands.
        //
        // It is the *margin* box that stands on the baseline, and the rectangle here is the border
        // box, so the bottom margin is added on both sides.

        lineBox.Baseline = baseline > float.MinValue ? baseline : null;

        // --- Phase 1: Position all non-top/bottom boxes ---
        var boxes = new List<CssBox>(lineBox.Rectangles.Keys);
        foreach (CssBox box in boxes)
        {
            if (topBottomBoxes.Contains(box))
                continue;

            // CSS 2.1 §10.8.1: a box is aligned against its parent's baseline, and an inline box
            // raised or lowered from its own parent's carries that baseline, and what stands on it,
            // with it. The text of an element is in an inline box of its own, aligned to the
            // baseline, so aligning the element's box alone moved nothing: the text of every <sup>
            // and <sub> stayed on the line's baseline.
            double parentBaseline = baseline + ParentBaselineShift(box);

            if (IsBaselineAligned(box)
                && box.UsesBottomMarginEdgeBaseline
                && baseline > float.MinValue)
            {
                lineBox.SetBaseLine(box,
                    parentBaseline - box.ActualMarginBottom - lineBox.Rectangles[box].Height);
                continue;
            }

            // For inline text boxes, SetBaseLine receives the desired
            // word-top position, so baseline-relative values must be
            // converted from baseline Y to word-top Y by subtracting
            // the box's ascent.
            //
            // For inline-block and inline replaced boxes, CSS 2.1 §10.8.1: the
            // baseline of an inline-block with no in-flow line boxes, and of an
            // inline replaced element, is the bottom margin edge.  SetBaseLine
            // positions the box by its top, so we must subtract the box height to
            // convert from the desired bottom-edge position to the top-edge position.
            double boxAscent = BaselineAscentOf(box, lineBox);

            // An inline, non-replaced box aligned to its parent's font is aligned by its line
            // height, not by its glyphs or its padding box (ParentFontShift), and its text, in an
            // inline box of its own, stands on the baseline that puts it on. The switch below
            // aligned the box alone, which holds no words, so its text stayed on the line's
            // baseline: the text of a span aligned `text-bottom` stood where one on the baseline
            // does.
            if (box.IsInlineNonReplaced && IsAlignedToParentFontMetrics(box.VerticalAlign))
            {
                if (baseline > float.MinValue)
                    lineBox.SetBaseLine(box, parentBaseline + ParentFontShift(box) - boxAscent);

                continue;
            }

            //Important notes on http://www.w3.org/TR/CSS21/tables.html#height-layout
            switch (box.VerticalAlign)
            {
                case CssConstants.Sub:
                    lineBox.SetBaseLine(box, parentBaseline - boxAscent + SubscriptShift(box));
                    break;

                case CssConstants.Super:
                    lineBox.SetBaseLine(box, parentBaseline - boxAscent - SuperscriptShift(box));
                    break;

                case CssConstants.TextTop:
                    // CSS 2.1 §10.8.1: Align the top of the box with the
                    // top of the parent element's content area (font top).
                    //
                    // The parent's font, not the block's: in a 32px span in 16px text, an image
                    // aligned `text-top` stood at the top of a 16px letter, 12.8px below the
                    // span's, where browsers put it level with the span's letters.
                    if (baseline > float.MinValue)
                    {
                        double parentContentTop = parentBaseline - (ParentFontOf(box, lineBox)?.Ascent ?? 0);
                        lineBox.SetBaseLine(box, parentContentTop + VerticalMargin(box.ActualMarginTop));
                    }
                    break;

                case CssConstants.TextBottom:
                    // CSS 2.1 §10.8.1: Align the bottom of the box with the
                    // bottom of the parent element's content area (font bottom),
                    // the parent's font's, as for `text-top`.
                    if (baseline > float.MinValue && lineBox.Rectangles.TryGetValue(box, out RectangleF value))
                    {
                        double boxHeight = MarginBoxBottom(box, value) - value.Top;
                        double parentContentBottom = parentBaseline + (ParentFontOf(box, lineBox) is { } parentFont ? DescentOf(parentFont) : 0);
                        lineBox.SetBaseLine(box, parentContentBottom - boxHeight);
                    }
                    break;

                case CssConstants.Middle:
                    // CSS 2.1 §10.8.1: Align the vertical midpoint of the box
                    // with the baseline plus half the x-height of the parent.
                    // The box is its margin box, as everywhere here (MarginBoxTop).
                    // x-height ≈ 0.5 × font height for Latin fonts; half of
                    // that is 0.25 × font height.
                    //
                    // "Plus" raises, as it does for a length: the midpoint is half an x-height above
                    // the baseline, where y is smaller. The half x-height was added to y, which put
                    // the midpoint as far below the baseline instead, so an icon aligned middle beside
                    // text hung below the text rather than centring on its lowercase letters.
                    if (lineBox.Rectangles.TryGetValue(box, out RectangleF value1) && baseline > float.MinValue)
                    {
                        double midpoint = (MarginBoxTop(box, value1) + MarginBoxBottom(box, value1)) / 2;
                        double parentFontHeight = box.ParentBox?.ActualFont.Height ?? 0;
                        double halfXHeight = parentFontHeight * 0.25;
                        lineBox.SetBaseLine(box, parentBaseline - halfXHeight - (midpoint - value1.Top));
                    }
                    break;

                default:
                    // CSS 2.1 §10.8.1: A <length> or <percentage> value
                    // raises (positive) or lowers (negative) the box by
                    // the given distance relative to the baseline.
                    // A percentage is calculated against the line-height
                    // of the element itself.
                    double offset = LengthRaise(box);
                    if (offset != 0)
                    {
                        // Positive values move the box UP (raise).
                        lineBox.SetBaseLine(box, parentBaseline - boxAscent - offset);
                        break;
                    }

                    //case: baseline
                    lineBox.SetBaseLine(box, parentBaseline - boxAscent);
                    break;
            }
        }

        // --- Phase 2: Position top/bottom-aligned boxes ---
        // CSS 2.1 §10.8.1: After all other boxes are positioned, compute
        // the final line box extent and align top/bottom boxes within it.
        if (topBottomBoxes.Count > 0)
        {
            double finalTop = double.MaxValue;
            double finalBottom = double.MinValue;

            // An inline, non-replaced box reaches as far as its words, which the next loop
            // measures: its vertical padding and border are not part of the line (CSS2.1 §10.6.1).
            foreach (var kvp in lineBox.Rectangles)
            {
                if (!kvp.Key.IsInlineNonReplaced && LineBoxAlignedRoot(kvp.Key, lineBox.OwnerBox) == null)
                {
                    finalTop = Math.Min(finalTop, MarginBoxTop(kvp.Key, kvp.Value));
                    finalBottom = Math.Max(finalBottom, MarginBoxBottom(kvp.Key, kvp.Value));
                }
            }

            // A word of text reaches as far as the inline box it stands in, the leading above and
            // below its glyphs (WordLayoutTop, WordLayoutBottom), and the strut stands on the
            // baseline as far above and below it as its line height (CSS 2.1 §10.8.1). The glyphs
            // alone were measured: a 30px box aligned `bottom` beside 16px/20px text ended where
            // the glyphs do, 1.44px above the bottom of the strut, which the line then reached
            // below the box.
            foreach (var word in lineBox.Words)
            {
                if (LineBoxAlignedRoot(word.OwnerBox, lineBox.OwnerBox) == null)
                {
                    finalTop = Math.Min(finalTop, WordLayoutTop(word));
                    finalBottom = Math.Max(finalBottom, WordLayoutBottom(word));
                }
            }

            if (baseline > float.MinValue && lineBox.OwnerBox is { ActualLineHeight: > 0 } strutBox)
            {
                finalTop = Math.Min(finalTop, baseline - strutAscent - HalfLeading(strutBox));
                finalBottom = Math.Max(finalBottom, baseline + StrutDescent(strutBox));
            }

            // An inline box holding no text on the line reaches as far as its own strut.
            if (baseline > float.MinValue)
            {
                foreach (var box in strutOnly)
                {
                    if (LineBoxAlignedRoot(box, lineBox.OwnerBox) != null)
                        continue;

                    var (strutTop, strutBottom) = StrutOnlyExtent(box, baseline);
                    finalTop = Math.Min(finalTop, strutTop);
                    finalBottom = Math.Max(finalBottom, strutBottom);
                }
            }

            if (finalTop < double.MaxValue)
            {
                // A box aligned `top` or `bottom` is aligned with its aligned subtree, what is in it
                // but for what is aligned so itself, to the top or bottom of the line box
                // (CSS 2.1 §10.8.1); the box alone was moved, and an inline box holds no words, its
                // text being in an inline box of its own: the text of a span aligned `top` beside a
                // 40px inline-block stood on the baseline, 25.15px down the line, where browsers
                // put it at the top. The line box is as tall as the tallest subtree, where that is
                // taller than the rest of the line: a subtree aligned `top` makes it reach lower,
                // and one aligned `bottom` higher. Each was aligned to the line as the rest of it
                // reached, and a box aligned `bottom` beside a taller one aligned `top` ended at the
                // bottom of the text, not of the line.
                var subtrees = new List<(CssBox Root, double Top, double Bottom)>();

                foreach (CssBox box in boxes)
                {
                    if (!topBottomBoxes.Contains(box))
                        continue;

                    var (top, bottom) = AlignedSubtreeExtent(lineBox, box);
                    if (top == double.MaxValue)
                        continue;

                    subtrees.Add((box, top, bottom));

                    double grow = bottom - top - (finalBottom - finalTop);
                    if (grow > 0)
                    {
                        if (box.VerticalAlign == CssConstants.Top)
                            finalBottom += grow;
                        else
                            finalTop -= grow;
                    }
                }

                foreach (var (root, top, bottom) in subtrees)
                {
                    double shift = root.VerticalAlign == CssConstants.Top ? finalTop - top : finalBottom - bottom;

                    if (root.IsInlineNonReplaced)
                        ShiftAlignedSubtree(lineBox, root, shift);
                    else
                        lineBox.SetBaseLine(root, lineBox.Rectangles[root].Top + shift);
                }
            }
        }
    }

    /// <summary>
    /// Stretches <paramref name="line"/> to the end of the room it has: every justification opportunity
    /// on it takes the same share of what is left (<see cref="LineJustification"/>), and what the flow
    /// put on it moves along by the shares before it. Whether the block's last line is stretched is the
    /// caller's to decide (<see cref="ApplyHorizontalAlignment"/>).
    /// </summary>
    /// <returns>
    /// Whether the line was stretched. One that overflows, or with no opportunity on it, is not (CSS Text
    /// 3 §7.1, §7.3).
    /// </returns>
    /// <remarks>
    /// The room was divided by the number of words, one more than there are gaps between them, the words
    /// set out anew from the left of the block with that much after each, and the last one moved to the
    /// right: the last gap took what the others left. With "aa bb cc dd eeeeee" on a 151px line of 8px
    /// characters, "bb", "cc" and "dd" were 23.8px, 47.6px and 71.4px along, where browsers have them at
    /// 25.7px, 51.5px and 77.2px. So set out, words with no space between them were moved apart; spaces
    /// lost what <c>word-spacing</c> and their font made them wide; and words were drawn over the padding
    /// of the elements around them, and over the inline-blocks and the floats beside them.
    /// </remarks>
    private static bool ApplyJustifyAlignment(CssLineBox line)
    {
        if (line.Justification is not { } justification)
            return false;

        // The spaces at the end of the line are not stretched. Where it wraps they hang past it, and what
        // they take up is room for the rest (LastWordForAlignment); anywhere else they stay on it.
        var items = justification.Items;
        int last = items.Count - 1;
        double hanging = 0;

        for (; last >= 0 && LineJustification.IsPreservedSpace(items[last].Word); last--)
        {
            if (line.IsWrapped)
                hanging += items[last].Word!.Width;
        }

        if (last < 0 || items[last].Opportunities == 0)
            return false;

        CssRect? lastWord = null;

        for (int i = items.Count - 1; i >= 0 && lastWord == null; i--)
            lastWord = items[i].Word;

        double room = justification.Room ??= EndOfRoom(line) - AlignedContentRight(line, lastWord) + hanging;

        if (room <= 0)
            return false;

        int opportunities = items[last].Opportunities;
        double share = room / opportunities;

        // What hangs past the end of the line, or is empty and ends it, stays against what ends it.
        double Stretched(double x, int before) => x + Math.Min(before, opportunities) * share;

        foreach (var (word, box, flowX, before) in items)
        {
            double x = Stretched(flowX, before);

            if (word != null)
            {
                word.Left = x;
            }
            else if (box != null)
            {
                var r = line.Rectangles[box];
                line.Rectangles[box] = new RectangleF((float)x, r.Y, r.Width, r.Height);
                ShiftInlineBlockBox(box, x - box.Location.X);
            }
        }

        foreach (var empty in line.EmptyInlineBoxes)
            empty.Box.Location = new PointF((float)Stretched(empty.X, empty.Opportunities), empty.Box.Location.Y);

        foreach (var box in line.OutOfFlowBoxes)
        {
            if (!box.IsAlone)
                box.X = Stretched(box.FlowX, box.Opportunities);
        }

        return true;
    }

    /// <summary>The edges <paramref name="line"/> has: its block's, or those of the floats beside it.</summary>
    /// <param name="line">The line.</param>
    /// <param name="inFlow">
    /// Whether to give those that the flow went by, which did not know yet how tall the line gets, nor where the
    /// lines above it end.
    /// </param>
    /// <remarks>
    /// Those are the floats beside any of the line (CSS 2.1 §9.5): from where the lines above it leave its top
    /// (<see cref="CssLineBox.RestackTop"/>) and down as far as the flow reached on it. An inline-block or large
    /// text can reach floats further down than the block's line height does.
    /// </remarks>
    private static (double Left, double Right) EdgesBesideFloats(CssLineBox line, bool inFlow = false)
    {
        var block = line.OwnerBox;
        double height = block.ActualLineHeight > 0 ? block.ActualLineHeight : block.ActualFont.Height;
        double top = line.FlowTop ?? block.ClientTop;

        if (!inFlow)
        {
            height = Math.Max(height, (line.FlowBottom ?? top) - top);
            top += line.RestackTop;
        }

        return (BandLeftAt(block, top, height, block.ClientLeft), BandRightAt(block, top, height, block.ClientRight));
    }

    /// <summary>
    /// Where the room that <paramref name="line"/> has ends, as the flow has laid it out: at its right edge
    /// (<see cref="EdgesBesideFloats"/>). One that runs from right to left is not mirrored yet, and ends as far from
    /// where it starts as its left edge is from its right one.
    /// </summary>
    private static double EndOfRoom(CssLineBox line)
    {
        var (left, right) = EdgesBesideFloats(line);
        return line.IsRightToLeft ? line.FlowLeft + line.FloatShift + right - left : right;
    }

    /// <summary>
    /// Aligns <paramref name="line"/> in its room beside the floats: moves what is on it along by
    /// <paramref name="share"/> of what is left between its end and that of the room
    /// (<see cref="EndOfRoom"/>), all of it to put the line at the right and half to centre it. A right-to-left
    /// line is not mirrored yet, and all of it puts that at the left.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The right edge was that of the block, and a line beside a float at the right ran over the float: in a
    /// 151px block with a 60px one, "aa bb" in 8px characters was put 111px in, where browsers put it 51px in,
    /// against the float, and centred it was 55.5px in, where they have it 25.5px in.
    /// </para>
    /// <para>
    /// A line too long for its room stays where it starts, whatever <c>text-align</c> says (CSS Text 3 §7.1),
    /// where the flow has put it. But a right-to-left line that wraps, and that the flow took to have more room
    /// than a float further down leaves it, is over that float and not out of its block at the left.
    /// </para>
    /// </remarks>
    private static void AlignInRoom(CssLineBox line, bool lineRtl, double share)
    {
        // Lines may contain only inline-block elements (e.g. form controls inside
        // <center>) with no direct text words.
        if (line.Words.Count == 0 && line.Rectangles.Count == 0 && line.EmptyInlineBoxes.Count == 0)
            return;

        double room = EndOfRoom(line) - AlignedContentRight(line);
        double dx = room * share;

        if (room < 0)
        {
            dx = lineRtl && SoftWrapTracker.Wraps(line.OwnerBox)
                ? Math.Max(room, Math.Min(0, EdgesBesideFloats(line).Right - EdgesBesideFloats(line, inFlow: true).Right))
                : 0;
        }

        if (dx == 0)
            return;

        foreach (CssRect word in line.Words)
            word.Left += dx;

        foreach (CssBox b in ToList(line.Rectangles.Keys))
        {
            RectangleF r = line.Rectangles[b];
            line.Rectangles[b] = new RectangleF((float)(r.X + dx), r.Y, r.Width, r.Height);
            ShiftInlineBlockBox(b, dx);
        }

        ShiftEmptyInlineBoxes(line, dx);
    }

    /// <summary>
    /// Moves the empty inline boxes on <paramref name="line"/> along it by <paramref name="dx"/>, as
    /// aligning the line moves what else is on it. They are placed from where they stand on it
    /// (<see cref="PlaceEmptyInlineBoxes"/>), which stayed where the flow put them: an empty span
    /// with <c>padding: 0 2px</c> between "a" and "b" on a centred line of a 300px block stood
    /// 10.9px in, where browsers put it 148px in, between them.
    /// </summary>
    private static void ShiftEmptyInlineBoxes(CssLineBox line, double dx)
    {
        foreach (var box in EmptyInlineBoxesAndThoseAround(line))
            box.Location = new PointF((float)(box.Location.X + dx), box.Location.Y);

        InlineStaticPositions.Shift(line, dx);
    }

    /// <summary>
    /// The empty inline boxes on <paramref name="line"/>, and the inline boxes around them that open on it. Where
    /// nothing else is on the line, those have no rectangle there, either, and what is positioned in one goes by
    /// where it is.
    /// </summary>
    private static HashSet<CssBox> EmptyInlineBoxesAndThoseAround(CssLineBox line)
    {
        var boxes = new HashSet<CssBox>();

        foreach (var empty in line.EmptyInlineBoxes)
        {
            for (var box = empty.Box; box != null && box != line.OwnerBox && box.FirstHostingLineBox == line && boxes.Add(box);)
                box = box.ParentBox;
        }

        return boxes;
    }

    /// <summary>
    /// The room that the inline boxes take that <paramref name="box"/>, an empty inline box or one placed on
    /// <paramref name="line"/> whole, is the last thing in: their right padding, border and margin, as the
    /// flow closed them after it.
    /// </summary>
    private static double EdgesClosedAfter(CssLineBox line, CssBox box)
    {
        double edges = 0;

        for (var child = box; child.ParentBox is { Display: CssConstants.Inline } parent && parent != line.OwnerBox;
             child = parent)
        {
            if (parent.LastHostingLineBox != line || LastInFlowChild(parent) != child)
                break;

            edges += ClosingEdges(line, parent);
        }

        return edges;
    }

    /// <summary>
    /// The padding, border and margin that close <paramref name="box"/> on <paramref name="line"/>, not yet
    /// mirrored: the right ones, or the left ones where the line runs from right to left
    /// (CssLineBox.EdgesAfter).
    /// </summary>
    private static double ClosingEdges(CssLineBox line, CssBox box) => line.IsRightToLeft
        ? box.ActualPaddingLeft + box.ActualBorderLeftWidth + LeftMargin(box)
        : box.ActualPaddingRight + box.ActualBorderRightWidth + RightMargin(box);

    /// <summary>
    /// The last of <paramref name="box"/>'s children in the flow: not hidden, floated or positioned
    /// out of it, nor a run of white space the flow collapsed.
    /// </summary>
    private static CssBox? LastInFlowChild(CssBox box)
    {
        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            var child = box.Boxes[i];

            if (child.Display == CssConstants.None
                || child.Float != CssConstants.None
                || child.Position is CssConstants.Absolute or CssConstants.Fixed
                || IsCollapsedText(child))
            {
                continue;
            }

            return child;
        }

        return null;
    }

    /// <summary>
    /// Where what is on <paramref name="line"/> ends, for aligning it: the rightmost of its last word
    /// (<see cref="LastWordForAlignment"/>) and the right margin edge of each box placed on the line
    /// whole, each with the right padding, border and margin of the boxes it ends. A right-to-left line
    /// is not mirrored yet, and ends with the left ones there. Where a box placed whole comes last, only that
    /// counts (<see cref="RightAfterLastBox"/>).
    /// </summary>
    /// <remarks>
    /// CSS 2.1 §16.2 aligns the line's inline-level boxes within the line box, each with its margins,
    /// as the flow placed them; a line they overflow is not aligned (CSS Text 3 §7.1). The right
    /// margin of what ends the line was left out, so a centred line stood half that margin too far to
    /// the right and a right-aligned one the whole of it: an image with <c>margin-right: 20px</c>
    /// ended at the right of a right-aligned line, where browsers end it 20px from it, and an image
    /// whose margin box is 2px wider than its centred line was moved 0.5px along it, where browsers
    /// start it at the line's start.
    /// </remarks>
    private static double AlignedContentRight(CssLineBox line) => AlignedContentRight(line, LastWordForAlignment(line));

    /// <summary>
    /// The last word on <paramref name="line"/> that counts for where the line ends, if any does.
    /// </summary>
    /// <remarks>
    /// Where the line wraps, the spaces at its end that <c>pre-wrap</c> keeps hang past it (CSS Text 3 §4.1.3).
    /// They do not on the last line, nor before a forced break. With them, a centred "aa bb  " on a 60px line
    /// of 8px characters started 2px along, where browsers have it 10px along.
    /// </remarks>
    private static CssRect? LastWordForAlignment(CssLineBox line)
    {
        for (int i = line.Words.Count - 1; i >= 0; i--)
        {
            var word = line.Words[i];

            if (!(line.IsWrapped && LineJustification.IsPreservedSpace(word)))
                return word;
        }

        return null;
    }

    private static double AlignedContentRight(CssLineBox line, CssRect? lastWord)
    {
        // A flex or grid container's lines are not lines of text, but how its items are laid out.
        if (line.LastBox is { } lastBox && !InlineFloats.IsFlexOrGridContainer(line.OwnerBox))
            return RightAfterLastBox(line, lastBox);

        double contentRight = 0;
        if (lastWord != null)
        {
            contentRight = lastWord.Right;

            // The box the word is in, an image's own box or the text's, and each inline box around
            // it that ends with it, close after it as the flow closed them.
            for (var box = lastWord.OwnerBox; box != null && box != line.OwnerBox; box = box.ParentBox)
            {
                bool endsHere = box.Words.Count > 0
                    ? ReferenceEquals(box.Words[^1], lastWord)
                    : ReferenceEquals(box.LastHostingLineBox, line);

                if (!endsHere || !(box.IsImage || box.Display == CssConstants.Inline))
                    break;

                contentRight += ClosingEdges(line, box);
            }
        }

        foreach (var (box, rect) in line.Rectangles)
        {
            double margin = line.IsRightToLeft ? LeftMargin(box) : RightMargin(box);

            if (box.IsInlineNonReplaced && box.LastHostingLineBox != line)
                margin = 0;

            contentRight = Math.Max(contentRight, rect.Right + margin + EdgesClosedAfter(line, box));
        }

        // An empty inline box that ends the line ends it with its right padding, border and margin,
        // and those of the inline boxes it closes (EdgesClosedAfter), as the flow placed them,
        // without the white space before it that the end of the line removes
        // (SettleEmptyInlineBoxes). They were left out, and the box, which has a rectangle of its own
        // once the line is placed (PlaceEmptyInlineBoxes), was drawn past the end of a right-aligned
        // line: after "abc" in a right-aligned 300px block, an empty span with `padding: 0 2px` was
        // drawn from 300px, where browsers draw it from 296px and start "abc" 4px further left, and
        // a link with `padding-right: 10px` holding only an empty span was drawn from 300px to 310px.
        // Those of a box that holds words end the line after the empty box too, not after its last
        // word, as the loop above takes them: a right-aligned 200px line ending with a link with
        // `padding-right: 10px` holding "def" and then an empty span with `padding: 0 8px` put "def"
        // 160px in and drew the link to 210px, past the line's end, where browsers put "def" 150px
        // in and end the link at 200px.
        foreach (var empty in line.EmptyInlineBoxes)
            contentRight = Math.Max(contentRight, empty.Box.Location.X + ClosingEdges(line, empty.Box) + EdgesClosedAfter(line, empty.Box));

        return contentRight;
    }

    /// <summary>
    /// Where <paramref name="line"/> ends, on which nothing but white space and empty inline boxes comes after
    /// <paramref name="box"/>, one placed on it whole: after its margin, and after the inline boxes that end with it
    /// (<see cref="EdgesClosedAfter"/>).
    /// </summary>
    /// <remarks>
    /// What comes before the box can go further along the line, where a negative margin takes the end of that back, and
    /// sticks out of the block then in browsers. The line was put by what goes furthest: in a right-aligned 201px block,
    /// 64px of text and an inline-block 32px wide in an element with <c>margin-right: -40px</c> were 137 and 201px in,
    /// where browsers have them 145 and 209px in.
    /// </remarks>
    private static double RightAfterLastBox(CssLineBox line, CssBox box)
    {
        // An empty inline box after it ends the line instead, with the inline boxes that end there.
        if (line.EmptyInlineBoxes is [.., var empty] && empty.ContentBefore == line.ContentCount)
            return empty.Box.Location.X + ClosingEdges(line, empty.Box) + EdgesClosedAfter(line, empty.Box);

        double margin = line.IsRightToLeft ? LeftMargin(box) : RightMargin(box);
        return line.Rectangles[box].Right + margin + EdgesClosedAfter(line, box);
    }

    /// <summary>The box's left margin, 0 where it has none to speak of.</summary>
    private static double LeftMargin(CssBox box) =>
        double.IsNaN(box.ActualMarginLeft) ? 0 : box.ActualMarginLeft;

    /// <summary>The box's right margin, 0 where it has none to speak of.</summary>
    private static double RightMargin(CssBox box) =>
        double.IsNaN(box.ActualMarginRight) ? 0 : box.ActualMarginRight;

    /// <summary>
    /// Shifts an atomic inline-level box — inline-block, inline-flex, inline-grid or inline-table —
    /// and all its descendant boxes horizontally.
    /// Called by <see cref="AlignInRoom"/>, <see cref="ApplyJustifyAlignment"/> and <see cref="ApplyRightToLeftOnLine"/>
    /// to ensure the box's actual <see cref="CssBox.Location"/> matches the shifted
    /// line-box rectangle, so background, border, and child content paint at the
    /// correct position.  CSS 2.1 §9.4.2.
    /// </summary>
    /// <remarks>
    /// It moved only an inline-block. Every atomic inline-level box is laid out inside at its own
    /// <see cref="CssBox.Location"/>, and its text and its rounded clip paint from there, while its
    /// background and border paint from the line rectangle the alignment had moved. A centred
    /// <c>inline-flex</c> button therefore had its fill moved and its text left behind: Google's
    /// consent buttons, white text on a blue pill, showed a sliver of blue and white text on white.
    /// </remarks>
    private static void ShiftInlineBlockBox(CssBox b, double dx)
    {
        if (!CssBoxHelper.IsAtomicInlineLevel(b.Display))
            return;

        b.Location = new PointF((float)(b.Location.X + dx), b.Location.Y);

        // Shift all descendant boxes so child content (text, nested boxes)
        // renders at the correct position.
        ShiftDescendantBoxes(b, dx);

        // Shift rectangles already assigned to the inline-block from its own
        // line boxes (via BubbleRectangles + AssignRectanglesToBoxes that ran
        // before centering).  Without this, the FragmentTreeBuilder captures
        // stale InlineRects at the original position, causing double borders.
        ShiftAssignedRectangles(b, dx);
    }

    private static void ShiftDescendantBoxes(CssBox parent, double dx)
    {
        // Each word is shifted through the box that owns it, which holds it whether or not a line
        // box of this subtree does. A grid item's words are in no line box of the grid's, so an
        // inline-grid moved and left its text behind when words were shifted through line boxes.
        // Every word has one owner and every box is visited once, so none moves twice.
        foreach (var word in parent.Words)
            word.Left += dx;

        foreach (var child in parent.Boxes)
        {
            child.MoveAlone(dx, 0);

            // Shift rectangles already assigned to this child.
            ShiftAssignedRectangles(child, dx);

            ShiftDescendantBoxes(child, dx);
        }

        // Shift the rectangles within this box's own line boxes.
        foreach (var lineBox in parent.LineBoxes)
        {
            foreach (var key in ToList(lineBox.Rectangles.Keys))
            {
                var r = lineBox.Rectangles[key];
                lineBox.Rectangles[key] = new RectangleF((float)(r.X + dx), r.Y, r.Width, r.Height);
            }
        }
    }

    /// <summary>
    /// Shifts all per-line-box rectangles that have been assigned to a box
    /// (via <see cref="CssLineBox.AssignRectanglesToBoxes"/>) by <paramref name="dx"/>
    /// pixels horizontally.
    /// </summary>
    private static void ShiftAssignedRectangles(CssBox box, double dx)
    {
        if (box.Rectangles.Count == 0)
            return;

        foreach (var key in ToList(box.Rectangles.Keys))
        {
            var r = box.Rectangles[key];
            box.Rectangles[key] = new RectangleF((float)(r.X + dx), r.Y, r.Width, r.Height);
        }
    }

    /// <summary>
    /// todo: optimizate, not creating a list each time
    /// </summary>
    private static List<T> ToList<T>(IEnumerable<T> collection)
    {
        List<T> result = [.. collection];
        return result;
    }
}
