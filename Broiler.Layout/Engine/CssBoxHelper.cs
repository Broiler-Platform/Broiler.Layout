using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;


namespace Broiler.Layout.Engine;

internal static class CssBoxHelper
{
    public static CssBox CreateBox(HtmlTag tag, Uri baseUrl, CssBox? parent = null)
    {
        ArgumentNullException.ThrowIfNull(tag);
        // A canvas that a script draws on. It keeps its tag, so selectors and its natural-size rules still apply.
        if (TryGetCanvasSurface(tag, out _))
            return new CssBoxImage(parent, tag, baseUrl);
        if (tag.Name == HtmlConstants.Img)
        {
            return new CssBoxImage(parent, tag, baseUrl);
        }
        else if (tag.Name.Equals("object", StringComparison.OrdinalIgnoreCase) && IsImageObject(tag))
        {
            // <object data="data:image/..."> — treat as a replaced image element.
            // Any nested fallback content will be removed by CorrectObjectBoxes.
            return new CssBoxImage(parent, tag, baseUrl);
        }
        else if (tag.Name == HtmlConstants.Iframe)
        {
            return new CssBox(parent, tag, baseUrl);
        }
        else if (tag.Name == HtmlConstants.Hr)
        {
            return new CssBoxHr(parent, tag, baseUrl);
        }
        else
        {
            return new CssBox(parent, tag, baseUrl);
        }
    }

    /// <summary>
    /// The attribute with which a host names what is drawn on a <c>&lt;canvas&gt;</c> (<see cref="ILayoutImageLoader.LoadSurface"/>).
    /// Broiler.HtmlBridge writes it on its render projection.
    /// </summary>
    internal const string CanvasSurfaceAttribute = "data-broiler-surface";

    /// <summary>The number of what is drawn on this element, if it is a canvas that has one.</summary>
    internal static bool TryGetCanvasSurface(HtmlTag? tag, out ulong id)
    {
        id = 0;
        return tag is not null
            && tag.Name.Equals("canvas", StringComparison.OrdinalIgnoreCase)
            && ulong.TryParse(tag.TryGetAttribute(CanvasSurfaceAttribute), NumberStyles.None, CultureInfo.InvariantCulture, out id);
    }

    /// <summary>
    /// The attribute a host that loaded an <c>&lt;object&gt;</c>'s data stamps on it: the MIME type
    /// of what the data turned out to be. Broiler.HtmlBridge writes it on its render projection.
    /// </summary>
    internal const string LoadedObjectTypeAttribute = "data-broiler-object-type";

    /// <summary>
    /// Whether an <c>&lt;object&gt;</c> renders its data as an image (HTML §4.8.7): data the host
    /// loaded and found to be a raster image, or, when no host says, a <c>data:image</c> URL.
    /// </summary>
    /// <remarks>
    /// Neither the URL nor the <c>type</c> attribute needs to name an image: Acid3's
    /// <c>support-c.png</c> is one only because its response says <c>image/png</c>, and markup alone
    /// left such an object a plain box that drew its fallback. The host's stamp is not the
    /// <c>type</c> attribute because author selectors (Acid2's <c>object[type]</c>) match that. An
    /// SVG image is not one of these: it is drawn from its markup (<c>TryLoadSvgContent</c>).
    /// </remarks>
    internal static bool IsImageObject(HtmlTag tag)
    {
        if (tag.TryGetAttribute(LoadedObjectTypeAttribute) is { } loadedType)
        {
            return loadedType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                && !loadedType.StartsWith("image/svg", StringComparison.OrdinalIgnoreCase);
        }

        return tag.TryGetAttribute("data") is { } data
            && data.StartsWith("data:image", StringComparison.OrdinalIgnoreCase);
    }

    public static CssBox CreateBox(CssBox parent, Uri baseUrl, HtmlTag? tag = null, CssBox? before = null)
    {
        ArgumentNullException.ThrowIfNull(parent);

        var newBox = new CssBox(parent, tag, baseUrl);
        newBox.InheritStyle();

        // Anonymous boxes (tag == null) are fragments of their parent's inline
        // formatting context — e.g. the wrappers created when content is split
        // around a <br> or a block-level child.  'unicode-bidi' is not inherited,
        // so InheritStyle() does not carry it; without this an anonymous block
        // wrapping a 'unicode-bidi: plaintext' element's content would fall back
        // to 'normal' and mis-resolve per-line bidi direction.  Explicit CSS on
        // pseudo-elements is applied later and still overrides this default.
        if (tag == null)
            newBox.UnicodeBidi = parent.UnicodeBidi;

        if (before != null)
            newBox.SetBeforeBox(before);

        return newBox;
    }

    public static CssBox CreateBlock(Uri baseUrl) => new(null, null, baseUrl) { Display = CssConstants.Block };

    public static CssBox CreateBlock(CssBox parent, Uri baseUrl, HtmlTag? tag = null, CssBox? before = null)
    {
        ArgumentNullException.ThrowIfNull(parent);

        var newBox = CreateBox(parent, baseUrl, tag, before);
        newBox.Display = CssConstants.Block;

        return newBox;
    }

    internal static CssRect? FirstWordOccourence(CssBox b, CssLineBox line)
    {
        if (b.Words.Count == 0 && b.Boxes.Count == 0)
            return null;

        if (b.Words.Count > 0)
        {
            foreach (CssRect word in b.Words)
            {
                if (line.Words.Contains(word))
                    return word;
            }

            return null;
        }
        else
        {
            foreach (CssBox bb in b.Boxes)
            {
                CssRect? w = FirstWordOccourence(bb, line);

                if (w != null)
                    return w;
            }

            return null;
        }
    }

    /// <summary>
    /// A text box that held nothing but collapsible whitespace: its words were collapsed away, so
    /// it looks empty to the intrinsic passes even though it still separates its siblings on the
    /// line. Preserved whitespace (<c>pre</c>, <c>pre-wrap</c>, <c>break-spaces</c>) keeps its
    /// words and is measured normally, so it is deliberately not matched here, and so does a line
    /// break that <c>pre-line</c> keeps, whose spaces collapse.
    /// </summary>
    private static bool IsCollapsedWhitespaceSeparator(CssBox box)
    {
        if (box.Words.Count > 0 || box.Boxes.Count > 0 || box.HtmlTag != null)
            return false;

        if (box.WhiteSpace == CssConstants.Pre || box.WhiteSpace == CssConstants.PreWrap)
            return false;

        var text = box.Text.Span;
        if (text.Length == 0)
            return false;

        foreach (char c in text)
        {
            if (!char.IsWhiteSpace(c))
                return false;
        }

        return true;
    }

    /// <summary>
    /// How wide the space in <paramref name="box"/> is, a text box that holds nothing else, as between
    /// two inline-blocks: not less than nothing, whatever its <c>word-spacing</c>.
    /// </summary>
    /// <remarks>
    /// CSS Text 4 §8.1 leaves the limits of negative values to the implementation, and browsers let no
    /// run of text get narrower than nothing. Pages rely on that: they close the gaps between the
    /// items of a menu with <c>word-spacing: -1em</c>, which is more than a space is wide, and the
    /// items would overlap.
    /// </remarks>
    internal static double LoneSpaceWidth(CssBox box) => Math.Max(0, box.ActualWordSpacing);

    /// <param name="asMeasured">See <see cref="CssBox.GetMinimumWidth"/>.</param>
    public static void GetMinimumWidth_LongestWord(CssBox box, bool asMeasured, ref double maxWidth, ref CssRect? maxWidthWord)
    {
        LayoutWorkTrace.Count(LayoutWorkTrace.Counters.IntrinsicVisits);

        // A display:none box generates no boxes at all (CSS 2.1 §9.2.4), so it contributes nothing
        // to an intrinsic size. Without this the UA-hidden elements that carry *text* — <style>,
        // <script>, <title> — were measured, and their source text set the min/max-content width of
        // any shrink-to-fit ancestor. A <div style="display:inline-block"> holding one <li> and a
        // stylesheet measured 861px wide instead of 65px.
        if (box.Display == CssConstants.None)
            return;

        if (box.Words.Count > 0)
        {
            foreach (CssRect cssRect in box.Words)
            {
                double width = !asMeasured && box is CssBoxImage image ? image.ContributedWidth : cssRect.Width;

                if (width > maxWidth)
                {
                    maxWidth = width;
                    maxWidthWord = cssRect;
                }
            }
        }
        else
        {
            bool isFlexRow = box.IsRowFlexContainer();

            foreach (CssBox childBox in box.Boxes)
            {
                // See GetMinMaxSumWords: a positioned child's words are out of flow with it.
                if (IsOffTheLines(childBox))
                    continue;

                // An item of a row can be narrower than its longest word, or an image in it, by its flex-basis or by a
                // percentage, and GetMinMaxSumWords measures it so. A table cell would be as wide as those. Once laid out,
                // they reach as far as they do all the same.
                if (!asMeasured && isFlexRow && (childBox.HasLengthForItsFlexBasis() || childBox.CanBeAsNarrowAsItsRow()))
                    continue;

                GetMinimumWidth_LongestWord(childBox, asMeasured, ref maxWidth, ref maxWidthWord);
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="box"/> is absolutely or fixed positioned, and so out of flow: it
    /// takes no room in its parent's content (CSS 2.1 §9.6).
    /// </summary>
    internal static bool IsOutOfFlowPositioned(CssBox box) =>
        box.Position == CssConstants.Absolute || box.Position == CssConstants.Fixed;

    /// <summary>
    /// Whether <paramref name="box"/> takes no room among the inline content that it is in: it is positioned, or an annotation in
    /// a ruby.
    /// </summary>
    internal static bool IsOffTheLines(CssBox box) => box.IsRubyAnnotation || IsOutOfFlowPositioned(box);

    public static double GetWidthMarginDeep(CssBox box)
    {
        double sum = 0f;

        if (box.Size.Width > 90999 || (box.ParentBox != null && box.ParentBox.Size.Width > 90999))
        {
            CssBox? current = box;
            while (current != null)
            {
                sum += current.ActualMarginLeft + current.ActualMarginRight;
                current = current.ParentBox;
            }
        }

        return sum;
    }

    /// <summary>An atomic inline-level box (inline-block / inline-table /
    /// inline-flex / inline-grid): inline-level, so it shares a line with siblings
    /// for max-content sizing rather than starting a new one.</summary>
    internal static bool IsAtomicInlineLevel(string display) =>
        display is "inline-block" or "inline-table" or "inline-flex" or "inline-grid";

    /// <summary>
    /// Walks <paramref name="box"/> for its min- and max-content widths, from border edge to border
    /// edge: <paramref name="min"/> is the widest thing that cannot be broken, <paramref name="max"/>
    /// the widest line.
    /// </summary>
    internal static void GetMinMaxSumWords(CssBox box, out double min, out double max, CssBox? suppressExplicitWidthFor = null) =>
        (min, max) = MeasureOnOwnLines(box, box.FrameMinWidth, suppressExplicitWidthFor);

    /// <summary>
    /// Measures <paramref name="box"/>, which lays out lines of its own, as <see cref="MeasureOnLines"/>
    /// does, and returns how wide the widest thing in it that cannot be broken and the widest of its lines
    /// make it, from border edge to border edge.
    /// </summary>
    /// <param name="minWidth">The minimum of the width that is measured (<see cref="AtomicInlineMinWidth"/>).</param>
    private static (double Min, double Max) MeasureOnOwnLines(CssBox box, string minWidth, CssBox? suppressExplicitWidthFor = null)
    {
        var lines = new ContentLines();
        MeasureOnLines(box, lines, suppressExplicitWidthFor, hasOwnLines: true);

        var (min, max) = lines.End();
        double least = AtomicInlineMinWidth(box, minWidth);
        return (Math.Max(min, least), Math.Max(max, least));
    }

    /// <summary>
    /// Measures <paramref name="box"/> as <see cref="MeasureOnOwnLines"/> does, for the box around it: both
    /// widths are held to its <c>min-width</c> and <c>max-width</c> (CSS Sizing 3 §5.2, see
    /// <see cref="CssBox.HoldContributions"/>).
    /// </summary>
    internal static (double Min, double Max) MeasureContribution(CssBox box)
    {
        var (min, max) = MeasureOnOwnLines(box, box.MinWidthOnThePage);
        box.HoldContributions(ref min, ref max);
        return (min, max);
    }

    /// <summary>
    /// Puts <paramref name="box"/>, from border edge to border edge, on <paramref name="lines"/>, or its content,
    /// where <paramref name="hasOwnLines"/> says that they are its own.
    /// </summary>
    /// <remarks>
    /// The margins, the border and the padding of a box are around what is in it, and count where they are (CSS
    /// Sizing 3 §5.2): those of a block on each of its lines, and those of an inline box on the one it begins and the one it
    /// ends on. As running totals that nothing took off, they made boxes stacked one above another as wide as if they sat
    /// side by side: html5test.com's results column, a padded table cell per feature, came out 12,060px wide in a 900px
    /// page. And the lines of a block in an inline-block or in a table cell are not those around that box: "aa", an
    /// inline-block holding a block of "ddd", and "cc" came to 48px, where browsers make them 72px wide.
    /// </remarks>
    private static void MeasureOnLines(CssBox box, ContentLines lines, CssBox? suppressExplicitWidthFor = null, bool hasOwnLines = false)
    {
        LayoutWorkTrace.Count(LayoutWorkTrace.Counters.IntrinsicVisits);

        // See GetMinimumWidth_LongestWord: a display:none box generates no boxes, so it adds
        // nothing to the running max-content line. This is the max-content half of the same fix.
        if (box.Display == CssConstants.None || box.IsUnknownBesideARatio)
            return;

        // When measuring a grid item's content contribution, its own explicit
        // width is ignored (a percentage width resolves against the track being
        // sized, so it is treated as auto/content — CSS Grid §11.5); descendants'
        // explicit widths still count.
        //
        // CSS2.1 §10.3.5, §10.3.7, §17.5.2: any other box with a width is that wide, whatever it
        // holds. An inline box, which has no width, is as wide as its content, and what the width of a
        // table cell makes of its column is for the table (see CssLayoutEngineTable.MeasureWidths).
        if (box != suppressExplicitWidthFor
            && (box.Float != CssConstants.None || box.Display is not (CssConstants.Inline or CssConstants.TableCell))
            && box.TryGetWidthForContentMeasurement(out double borderBoxWidth))
        {
            lines.AddBox(box.LeastBorderBoxWidth(borderBoxWidth), borderBoxWidth, box);
            return;
        }

        // This box's own border and padding are around everything inside it: each of its lines is
        // that much wider.
        //
        // A table in the collapsing border model and its cells take halves of the borders they
        // share, resolved when the table is laid out; one measured before that is resolved here.
        if (box.Display is CssConstants.Table or CssConstants.InlineTable)
            CssLayoutEngineTable.EnsureCollapsedBorders(box);

        double edges = box.ActualBorderLeftWidth + box.ActualBorderRightWidth + box.ActualPaddingRight + box.ActualPaddingLeft;

        // An inline box is on the lines of the box around it, and has its left border and padding on
        // the line it begins on and its right ones on the line it ends on (CSS 2.1 §8.6). One that is
        // positioned keeps its display here, but has lines of its own.
        bool isOnLines = box.Display == CssConstants.Inline && !hasOwnLines;
        if (isOnLines)
            lines.Begin(box);
        else
            lines.Indent(edges);

        // The lines in a form field count in its greatest width alone.
        var around = lines;
        bool isField = TryGetLeastWidthOfField(box, out double fieldMin);

        if (isField)
            lines = new ContentLines();

        if ((box != suppressExplicitWidthFor || box.AppliesInlineSizeContainment)
            && box.TryGetContentIndependentWidths(out double ownMin, out double ownMax))
        {
            lines.AddBox(ownMin, ownMax, box);
        }
        // CSS Sizing 3 §5.2.1: a replaced box's intrinsic inline size is its own — it has no
        // contents to walk for one. An <img> carries a word to be measured, but a <canvas>, a
        // <video> or an <svg> carries none: this walk found nothing in it and contributed zero, so
        // a shrink-to-fit box around one came out as wide as its other content and no wider. The
        // canvas of css-sizing/intrinsic-percent-replaced-001 sizes itself correctly from its
        // `height: 100%` and its ratio; it was the float around it that collapsed to nothing.
        //
        // Nor is the word of an <img> as wide as what it asks for: it has been measured for a line.
        else if (box.TryGetReplacedContentWidths(out double replacedMin, out double replacedMax))
        {
            if (box.Words is [var picture])
                lines.AddWord(picture, replacedMin, replacedMax);
            else
                lines.AddBox(replacedMin, replacedMax, box);
        }
        else if (box.Words.Count > 0)
        {
            foreach (CssRect word in box.Words)
            {
                double width = box is CssBoxImage image ? image.ContributedWidth : word.Width;
                lines.AddWord(word, width, width);
            }
        }
        else if (box.TryGetFlexIntrinsicContentWidths(out double flexMin, out double flexMax))
        {
            // CSS Flexbox §9.9.1: a row flex container's items sit side by side on this box's line,
            // so their widths add up, and so do the lines of a column that wraps. Walked as children
            // below, each blockified item would start a line of its own and the container would
            // measure as its widest item.
            lines.AddBox(flexMin, flexMax, box);
        }
        else if (box.TryGetGridIntrinsicContentWidths(out double gridMin, out double gridMax))
        {
            // CSS Grid §5.2: nor do the items of a grid each start a line of their own, but those in
            // one column share its width, and the columns add up.
            lines.AddBox(gridMin, gridMax, box);
        }
        else
        {
            bool wraps = SoftWrapTracker.Wraps(box);

            // The rows of a table share its columns, so it is as wide as those, and only its captions have lines beside them.
            bool isTable = box.Display is CssConstants.Table or CssConstants.InlineTable;

            if (isTable)
            {
                CssLayoutEngineTable.MeasureWidths(box, out double leastColumns, out double greatestColumns);
                lines.AddColumns(leastColumns, greatestColumns);
            }
            // Nor does a flex or grid container have lines, but its items do. And a block-level image is on none.
            else if (!isOnLines && !InlineFloats.IsFlexOrGridContainer(box) && CssLayoutEngine.BlockLevelImageOf(box) == null)
            {
                lines.IndentFirstLine(CssLayoutEngine.ContributedFirstLineIndent(box));
            }

            // recursively on all the child boxes
            foreach (CssBox childBox in box.Boxes)
            {
                // CSS Sizing 3 §5: a box's intrinsic sizes come from its in-flow content, and an
                // absolutely or fixed positioned child is out of flow: it takes no room on any line
                // or in any word's path. This walk measured it like any other child, so a dropdown
                // menu 300px wide, positioned in an inline-block, a float or a table cell, made the
                // box around it 300px wide, where browsers size that box to the rest of its content.
                if (IsOffTheLines(childBox) || isTable && childBox.Display != CssConstants.TableCaption)
                    continue;

                bool isBreak = SoftWrapOpportunities.IsBreakWithoutContent(childBox, wraps);

                if (isBreak)
                    lines.AddBreak();

                if (childBox.Display == CssConstants.None)
                    continue;

                // A <br> forces a line break, so max-content is the widest line.
                if (childBox.IsBrElement)
                {
                    lines.AddLineBreak();
                    continue;
                }

                // A collapsible space *between* two atomic inline-level siblings is a real advance
                // on the line: `<span>A</span> <span>B</span>` is one space wider than the same
                // markup with no space. But that space is a text box of its own, and collapsing
                // clears its words (a space is normally carried as a HasSpaceBefore/After flag on
                // an adjacent word, and here the neighbours are in *other* boxes), so the recursion
                // measured it as zero. The shrink-to-fit container then came out exactly one space
                // too narrow and the last item wrapped — two 10px inline-blocks measured 20px and
                // stacked, where they need 24px to sit side by side. Layout itself lays the space
                // out; only the intrinsic measurement was missing it.
                if (IsCollapsedWhitespaceSeparator(childBox))
                {
                    double space = LoneSpaceWidth(childBox);
                    lines.AddSpace(childBox, double.IsNaN(space) ? LoneSpaceWidth(box) : space, isAlone: true);
                    continue;
                }

                double marginLeft = childBox.ActualMarginLeft, marginRight = childBox.ActualMarginRight;

                if (childBox.Float != CssConstants.None)
                {
                    var (min, max) = MeasureContribution(childBox);
                    lines.AddFloat(min + marginLeft + marginRight, max + marginLeft + marginRight, childBox.Float, childBox.Clear, wraps);
                }
                else if (IsAtomicInlineLevel(childBox.Display))
                {
                    var (min, max) = MeasureContribution(childBox);
                    lines.AddBox(min + marginLeft + marginRight, max + marginLeft + marginRight, box);
                }
                else if (childBox.Display == CssConstants.Inline)
                {
                    MeasureOnLines(childBox, lines);

                    if (isBreak)
                        lines.AddBreak();
                }
                else if (lines.HoldsOnlyFloats && childBox.Clear == CssConstants.None
                    && (EstablishesBfc(childBox) || IsBlockLevelImage(childBox)))
                {
                    var (min, max) = MeasureContribution(childBox);
                    lines.AddBlockBesideFloats(min, max, marginLeft, marginRight);
                }
                else if (IsAnonymousTextBlock(childBox))
                {
                    lines.StartAnonymousBlock();
                    MeasureOnLines(childBox, lines);
                }
                else
                {
                    // CSS 2.1 §17.4: a caption stands outside the table's border, and is as wide as the table
                    // with it. Measured inside, one wider than its table made the box around them wider by the
                    // border, the padding and the spacing of the table.
                    double outside = childBox.Display == CssConstants.TableCaption ? edges : 0;
                    double outerStart = lines.StartBlock(marginLeft + marginRight - outside);

                    if (childBox.Display == CssConstants.TableCaption)
                    {
                        // A table is no narrower than its captions can be, and what is in them wraps in that (CSS 2.1 §17.5.2). So
                        // a caption that could be wider makes neither the table nor the box around it any wider: a float around a
                        // table 48px wide was as wide as the whole text of its caption, 221px.
                        double least = MeasureContribution(childBox).Min;
                        lines.AddBox(least, least, childBox);
                    }
                    else if (childBox.HasWidthLimits)
                    {
                        var (min, max) = MeasureContribution(childBox);
                        lines.AddBox(min, max, childBox);
                    }
                    else
                    {
                        MeasureOnLines(childBox, lines);
                    }

                    lines.EndBlock(outerStart);
                }
            }
        }

        if (isField)
        {
            around.AddBox(fieldMin, lines.End().Greatest, box);
            lines = around;
        }

        if (isOnLines)
            lines.End(box);
    }

    /// <summary>
    /// Whether <paramref name="box"/> is a form field with text in it that does not make it any wider at least by the length of its
    /// lines, and how wide the text is at least then: as its longest word, or not at all where the width of the field is a
    /// percentage.
    /// </summary>
    /// <remarks>
    /// The text in an <c>&lt;input&gt;</c> or a <c>&lt;textarea&gt;</c> scrolls in it. Browsers go by its <c>size</c> or
    /// <c>cols</c>, for which the longest word stands here. With a percentage for its width, such a field and a
    /// <c>&lt;select&gt;</c> can be as narrow as the box around them leaves them (CSS Sizing 3 §5.2.2). A field inherits
    /// <c>white-space: nowrap</c> from a toolbar or a table cell, and then all of its text counted: in 300px, a value of 48
    /// characters in an <c>&lt;input&gt;</c> with <c>width: 100%</c> made the item of a flex row around it 390px wide, where
    /// browsers make it 268px wide, beside one of 32px. A button is as wide as its text in browsers, too. A field with blocks
    /// in it is as wide as those: Broiler.HTML gives it one for its <c>size</c> or <c>cols</c>, and the text no width.
    /// </remarks>
    private static bool TryGetLeastWidthOfField(CssBox box, out double least)
    {
        least = 0;

        string? name = box.HtmlTag?.Name;
        bool isSelect = string.Equals(name, "select", StringComparison.OrdinalIgnoreCase);
        bool scrollsText = string.Equals(name, "textarea", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "input", StringComparison.OrdinalIgnoreCase)
                && box.GetAttribute("type")?.Trim().ToLowerInvariant() is not ("submit" or "reset" or "button");

        bool givesWay = CssBox.IsPercentageWidth(box.Width);

        if (!scrollsText && !(isSelect && givesWay))
            return false;

        if (!givesWay && box.Boxes.Exists(static child => child.Display is not (CssConstants.Inline or CssConstants.None)))
            return false;

        CssRect? longest = null;
        GetMinimumWidth_LongestWord(box, asMeasured: false, ref least, ref longest);

        if (givesWay)
            least = 0;

        return longest != null;
    }

    /// <summary>
    /// Whether <paramref name="box"/> is an anonymous block around a run of the inline-level content between two
    /// blocks (CSS 2.1 §9.2.1.1), and not around a block-level image.
    /// </summary>
    internal static bool IsAnonymousTextBlock(CssBox box) => IsAnonymousBlock(box) && !IsBlockLevelImage(box);

    /// <summary>
    /// Whether <paramref name="box"/> is an anonymous block. A block-level <c>::before</c> or <c>::after</c> has no tag
    /// either, and is a block of its own.
    /// </summary>
    internal static bool IsAnonymousBlock(CssBox box) =>
        box.HtmlTag == null && box.Display == CssConstants.Block && box.Content == CssConstants.Normal;

    /// <summary>
    /// Whether <paramref name="box"/> is the anonymous block that Broiler.HTML puts around a block-level image, which
    /// is inline in it.
    /// </summary>
    private static bool IsBlockLevelImage(CssBox box) =>
        box.HtmlTag == null && box.Boxes is [{ IsImage: true, Float: CssConstants.None }];

    /// <summary>
    /// The width from border edge to border edge that <paramref name="minWidth"/>, the <c>min-width</c> of
    /// <paramref name="box"/>, an atomic inline-level box, holds it to, or 0 where it holds nothing:
    /// for any other box, and for a percentage.
    /// </summary>
    /// <remarks>
    /// CSS Sizing 3 §5.2: a box's min- and max-content contributions are held to its min and max
    /// sizes. The layout of an inline-block holds it to its <c>min-width</c>, but this walk did not,
    /// so a box around one was measured too narrow for it. The icon-only buttons of Wikipedia's
    /// header are inline-flex labels with <c>min-width: 44px</c> around a 20px icon: measured
    /// around the icon alone, each dropdown holding one came out 22px narrower than browsers make
    /// it, and its icon was drawn over the link after it. A percentage resolves against the width
    /// being measured, so it holds nothing here (§5.2.1).
    /// <para>
    /// Form controls are measured as before. Broiler.HTML's default style gives an
    /// <c>&lt;input&gt;</c>, a <c>&lt;select&gt;</c> and a <c>&lt;textarea&gt;</c> placeholder
    /// minimums (173px, 60px and 170px) where browsers size them from their content and
    /// attributes; held to those, the boxes around an <c>&lt;input size=2&gt;</c> or a short
    /// <c>&lt;select&gt;</c> came out 50-150px wider than browsers make them.
    /// </para>
    /// </remarks>
    private static double AtomicInlineMinWidth(CssBox box, string minWidth)
    {
        if (!IsAtomicInlineLevel(box.Display) || string.IsNullOrEmpty(minWidth) || minWidth == "0"
            || minWidth == CssConstants.Auto || minWidth.Contains('%') || IsFormControlWithDefaultMinWidth(box))
            return 0;

        double length = box.ParseUsedWidth(minWidth, box.ContainingBlock?.Size.Width ?? 0);
        if (!(length > 0))
            return 0;

        double edges = box.ActualBorderLeftWidth + box.ActualBorderRightWidth
                     + box.ActualPaddingLeft + box.ActualPaddingRight;
        return box.BoxSizing.Equals("border-box", StringComparison.OrdinalIgnoreCase)
            ? Math.Max(length, edges)
            : length + edges;
    }

    /// <summary>
    /// Whether <paramref name="box"/> is an <c>&lt;input&gt;</c>, a <c>&lt;select&gt;</c> or a
    /// <c>&lt;textarea&gt;</c>, the form controls that the default style gives a placeholder
    /// minimum width (see <see cref="AtomicInlineMinWidth"/>).
    /// </summary>
    internal static bool IsFormControlWithDefaultMinWidth(CssBox box)
    {
        string? name = box.HtmlTag?.Name;
        return name != null
            && (name.Equals("input", StringComparison.OrdinalIgnoreCase)
                || name.Equals("select", StringComparison.OrdinalIgnoreCase)
                || name.Equals("textarea", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// CSS2.1 §9.5.2: Returns the maximum bottom outer edge of preceding
    /// floats that the given box needs to clear, considering the box's
    /// <c>clear</c> direction (<c>left</c>, <c>right</c>, or <c>both</c>),
    /// or negative infinity where there is no such float.
    /// </summary>
    public static double GetMaxFloatBottom(CssBox box)
    {
        double maxBottom = double.NegativeInfinity;

        if (box.ParentBox == null)
            return maxBottom;

        string clearDir = box.Clear;

        // Walk up the ancestor chain to find floats in the same block
        // formatting context (BFC).  Floats from ancestor-level siblings
        // are relevant for clearance even when the cleared element is
        // nested deeper (CSS2.1 §9.5.2).
        CssBox current = box;
        while (current.ParentBox != null)
        {
            foreach (var sibling in current.ParentBox.Boxes)
            {
                if (sibling == current) break;
                CollectMaxFloatBottom(sibling, clearDir, ref maxBottom);
            }

            // Stop at BFC boundaries — floats in an outer BFC don't
            // participate in clearance for elements in an inner BFC.
            if (EstablishesBfc(current.ParentBox))
                break;

            current = current.ParentBox;
        }

        return maxBottom;
    }

    /// <summary>
    /// Collects the maximum bottom coordinate of floats in the same
    /// block formatting context (BFC) that match the <paramref name="clearDir"/>
    /// direction.  Floated elements establish a new BFC, so their descendant
    /// floats are excluded from clearance calculations outside.
    /// </summary>
    private static void CollectMaxFloatBottom(CssBox box, string clearDir, ref double maxBottom)
    {
        if (IsFloatFree(box) || box.Display == CssConstants.None)
            return;

        if (box.Float != CssConstants.None)
        {
            // CSS2.1 §9.5.2: Only consider floats in the matching direction.
            // clear:left → only left floats, clear:right → only right floats,
            // clear:both → all floats.
            bool matchesDirection = clearDir == "both"
                || string.Equals(box.Float, clearDir, StringComparison.OrdinalIgnoreCase);

            if (!matchesDirection)
                return;

            // The float's margin-box bottom ("bottom outer edge" per CSS2.1 §9.5.2), where its layout put it, so that
            // clearance positions the cleared element below all of the float.
            double bottom = box.OuterBottom;

            // One without a place is not there to clear, though the page's origin, where it stands,
            // is below a box above the page's top.
            if (bottom > 0 || HasPlace(box))
                maxBottom = Math.Max(maxBottom, bottom);

            // Float establishes a new BFC – don't recurse into descendants.
            return;
        }

        // The floats in a formatting context of its own are not in this one.
        if (EstablishesBfc(box))
            return;

        foreach (var child in box.Boxes)
            CollectMaxFloatBottom(child, clearDir, ref maxBottom);
    }

    /// <summary>
    /// Whether <paramref name="floatBox"/> has been given a place. One that has not, as one left
    /// inline-level where CSS2.1 §9.7 makes it a block, is at the page's origin without a size.
    /// </summary>
    private static bool HasPlace(CssBox floatBox) => !floatBox.Location.IsEmpty || !floatBox.Size.IsEmpty;

    /// <summary>
    /// Whether <paramref name="box"/> is the document's root element box — the
    /// <c>&lt;html&gt;</c> box the anonymous document box wraps.
    /// </summary>
    /// <remarks>
    /// CSS2.1 §8.3.1 exempts the root element from margin collapsing, which is what keeps
    /// the body's bottom margin inside the document's height: the canvas is the root's
    /// margin box (§11.1.1), so a collapsed-through body margin shortens the whole page.
    /// Acid1's <c>--full-page</c> capture came out 405px tall instead of 420 for exactly
    /// that reason — the black body border ended up flush with the bottom edge of the image
    /// with none of the blue canvas below it.
    /// </remarks>
    internal static bool IsRootElement(CssBox box) => box.IsRootElement;

    /// <summary>
    /// Whether <paramref name="box"/> has top padding or a top border, which separates its top
    /// margin from its first in-flow child's (CSS2.1 §8.3.1).
    /// </summary>
    /// <remarks>
    /// Margins are adjoining only where "no line boxes, no clearance, no padding and no border
    /// separate them", and any padding or border does, however thin. Padding and borders under
    /// 0.1px were taken for none: www.mediawiki.org's <c>.mw-page-container</c> has
    /// <c>padding-top: 0.05px</c> to keep its site notice's 24px top margin inside it, and began
    /// 24px below the header, where browsers begin it right below.
    /// </remarks>
    internal static bool HasTopPaddingOrBorder(CssBox box) =>
        box.ActualPaddingTop > 0 || box.ActualBorderTopWidth > 0;

    /// <summary>
    /// Whether <paramref name="box"/> has bottom padding or a bottom border, which separates its
    /// bottom margin from its last in-flow child's (CSS2.1 §8.3.1), however thin, as <see
    /// cref="HasTopPaddingOrBorder"/> has it at the top.
    /// </summary>
    internal static bool HasBottomPaddingOrBorder(CssBox box) =>
        box.ActualPaddingBottom > 0 || box.ActualBorderBottomWidth > 0;

    /// <summary>
    /// Returns the effective bottom margin for a box, accounting for
    /// parent-child bottom-margin collapse (CSS 2.1 §8.3.1).
    /// When a box has no bottom border, no bottom padding, and auto height,
    /// the last in-flow block-level child's bottom margin collapses with
    /// the box's own bottom margin.  This is applied recursively.
    /// </summary>
    internal static double GetPropagatedMarginBottom(CssBox box)
    {
        double mb = box.ActualMarginBottom;

        if (HasBottomPaddingOrBorder(box))
            return mb;

        // CSS2.1 §8.3.1: "Margins of the root element's box do not collapse." The root
        // keeps its own margin and its last child's margin stays inside its height, so
        // nothing propagates out. See IsRootElement.
        if (IsRootElement(box))
            return mb;

        // Nor do those of a box that establishes a new block formatting context with its
        // children's: its last child's margin stays inside it (see MarginBottomCollapse).
        if (EstablishesBfc(box))
            return mb;

        if (box.Height != CssConstants.Auto && !string.IsNullOrEmpty(box.Height))
        {
            bool resolvedToAuto = box.Height.Contains('%') && box.ContainingBlock.HasAutoHeight;
            if (!resolvedToAuto)
                return mb;
        }

        // Find last in-flow block-level child (CSS 2.1 §8.3.1).
        CssBox? lastInFlow = null;
        foreach (var child in box.Boxes)
        {
            if (child.Float != CssConstants.None
                || child.Position == CssConstants.Absolute
                || child.Position == CssConstants.Fixed)
                continue;

            // A box placed on a line whole is no block, however it lays out what is in it. The margin
            // below it is on its line, and that of an inline-flex box was below this box as well.
            if (child.Display is CssConstants.Inline or CssConstants.InlineBlock or "inline-flex" or "inline-grid" or CssConstants.InlineTable)
                continue;

            // CSS2.1 §9.2.4 again: a box that is not generated cannot be the last in-flow child
            // whose bottom margin propagates out of its parent.
            if (child.Display == CssConstants.None)
                continue;

            lastInFlow = child;
        }

        if (lastInFlow == null)
            return mb;

        // An empty last child's margins collapse through it (§8.3.1), and with the margins before
        // it, so this box's margin joins the whole set: the margins the child stands below, its own
        // and its children's. Only its own were taken: after a 30px block, an empty last child with
        // margin-top: 20px handed on nothing, where browsers put the 20px below this box.
        // CssBox.MarginBottomCollapse ends the box where the set begins. The set of a first child
        // begins above this box, which is then empty itself and hands the set on as one, and one
        // that collapses with a top margin that has clearance stays inside this box (§8.3.1; see
        // CssBox.ClearsFloats).
        if (IsEmptyCollapsible(lastInFlow) && !lastInFlow.MarginTopCollapsesWithParent)
        {
            if (lastInFlow.ClearsFloats)
                return mb;

            double setPositive = Math.Max(Math.Max(mb, 0), lastInFlow.CollapsedMarginTop);
            double setNegative = Math.Min(Math.Min(mb, 0), lastInFlow.NegativeMarginTopAbove);
            CollectEmptyBoxMargins(lastInFlow, ref setPositive, ref setNegative);
            return setPositive + setNegative;
        }

        double childMb = GetPropagatedMarginBottom(lastInFlow);

        // Collapse: max(positives,0) + min(negatives,0)
        double maxPos = Math.Max(Math.Max(mb, 0), Math.Max(childMb, 0));
        double minNeg = Math.Min(Math.Min(mb, 0), Math.Min(childMb, 0));
        return maxPos + minNeg;
    }

    /// <summary>
    /// Computes the vertical offset applied by <c>position: relative</c>.
    /// CSS2.1 §9.4.3: <c>top</c> takes precedence over <c>bottom</c>.
    /// Returns 0 if the element is not relatively positioned or has no offset.
    /// </summary>
    /// <remarks>
    /// The offset the box was given (<see cref="CssBox.RelativePositionOffset"/>), which the callers
    /// take back off to find where the flow put it. It was worked out here a second time, with
    /// percentages of the box's own size and no zoom, so what was taken off was not what had been
    /// added whenever the two readings differed.
    /// </remarks>
    internal static double GetRelativeOffsetY(CssBox box) => box.RelativePositionOffset().Y;

    /// <summary>
    /// Computes the horizontal offset applied by <c>position: relative</c>.
    /// CSS2.1 §9.4.3: <c>left</c> takes precedence over <c>right</c> (in LTR).
    /// Returns 0 if the element is not relatively positioned or has no offset.
    /// </summary>
    /// <remarks>See <see cref="GetRelativeOffsetY"/>.</remarks>
    internal static double GetRelativeOffsetX(CssBox box) => box.RelativePositionOffset().X;

    /// <summary>
    /// Collects the float boxes in the same block formatting context that
    /// precede <paramref name="box"/> in the DOM tree and end below
    /// <paramref name="below"/>. This includes floats
    /// nested inside non-BFC siblings (e.g., floated <c>li</c> elements
    /// inside a non-floated <c>ul</c>) and floats that are siblings of
    /// ancestor elements when those ancestors do not establish a new BFC
    /// (CSS2.1 §9.4.1).
    /// </summary>
    /// <param name="box">The box the floats come before.</param>
    /// <param name="below">How far down a float has to reach, with its margin, to be collected: one
    /// that ends above a box is not beside it.</param>
    /// <param name="sizedOnly">Whether to leave out the floats without a size.</param>
    /// <param name="any">Whether there is such a float at all, wherever it ends.</param>
    /// <returns>The floats in document order. An empty list is shared, and not to be added to.</returns>
    internal static List<CssBox> CollectPrecedingFloatsInBfc(CssBox box, double below, bool sizedOnly, out bool any)
    {
        var floats = new FloatCollector(below, dropPassed: false, sizedOnly);
        CollectPrecedingFloats(box, ref floats);
        any = floats.Any;

        return floats.Result ?? NoFloats;
    }

    /// <summary>
    /// The floats before the float <paramref name="box"/> that it can meet, which may not start
    /// above any of them (CSS2.1 §9.5.1 rule 6): those that end below the lowest of their outer tops,
    /// <paramref name="lowestTop"/>.
    /// </summary>
    internal static List<CssBox> CollectFloatsToPlaceBeside(CssBox box, out double lowestTop)
    {
        var floats = new FloatCollector(double.NegativeInfinity, dropPassed: true, sizedOnly: false);
        CollectPrecedingFloats(box, ref floats);
        lowestTop = floats.LowestTop;
        return floats.Result ?? NoFloats;
    }

    /// <summary>
    /// Takes floats in document order and keeps those that end below <paramref name="below"/>, or,
    /// with <paramref name="dropPassed"/>, below the lowest outer top of those it was given. Of the
    /// latter it may still hold some that only a later float has passed.
    /// </summary>
    private struct FloatCollector(double below, bool dropPassed, bool sizedOnly)
    {
        public List<CssBox>? Result;
        public bool Any;
        public double LowestTop = double.NegativeInfinity;

        public void Add(CssBox floatBox)
        {
            if (sizedOnly && (floatBox.Size.Width <= 0 || floatBox.Size.Height <= 0))
                return;

            Any = true;
            LowestTop = Math.Max(LowestTop, floatBox.OuterTop);
            double limit = dropPassed ? LowestTop : below;

            if (Bottom(floatBox) <= limit)
                return;

            Result ??= [];

            // Before the list grows, drop what later floats have left behind.
            if (dropPassed && Result.Count == Result.Capacity)
                DropEndingAbove(Result, limit);

            Result.Add(floatBox);
        }

        private static void DropEndingAbove(List<CssBox> floats, double limit) => floats.RemoveAll(f => Bottom(f) <= limit);

        private static double Bottom(CssBox f) => f.PlacedBottom + Math.Max(0, f.ActualMarginBottom);
    }

    private static void CollectPrecedingFloats(CssBox box, ref FloatCollector result)
    {
        // Out from the box to its formatting context's root, taking the siblings before the box, and
        // before each ancestor on the way. A parent whose whole subtree is float-free has none.
        for (var current = box; current.ParentBox is { } parent; current = parent)
        {
            if (!IsFloatFree(parent))
            {
                foreach (var sibling in parent.Boxes)
                {
                    if (sibling == current) break;
                    CollectFloatsInSubtree(sibling, ref result);
                }
            }

            if (EstablishesBfc(parent))
                break;
        }
    }

    private static readonly List<CssBox> NoFloats = [];

    /// <summary>Marks every subtree under <paramref name="box"/> that holds no float.</summary>
    internal static bool MarkFloatFreeSubtrees(CssBox box)
    {
        bool floatFree = box.Float == CssConstants.None;
        foreach (var child in box.Boxes)
            floatFree &= MarkFloatFreeSubtrees(child);
        return box.SubtreeIsFloatFree = floatFree;
    }

    private static bool IsFloatFree(CssBox box)
    {
        Debug.Assert(!box.SubtreeIsFloatFree || !HoldsFloat(box), "A box became a float after the marks were made.");
        return box.SubtreeIsFloatFree;
    }

    private static bool HoldsFloat(CssBox box) => box.Float != CssConstants.None || box.Boxes.Exists(HoldsFloat);

    /// <summary>
    /// Returns <c>true</c> if <paramref name="box"/> establishes a new
    /// block formatting context (CSS2.1 §9.4.1, CSS Box Alignment §5.4).
    /// <para>
    /// The single source of truth for the question. Four near-copies of this
    /// list had drifted apart across the engine (one had never gained the
    /// flex/grid displays), so a display that establishes a BFC was recognised
    /// in some float calculations and not others — which is how
    /// <c>display: flow-root</c>, whose <em>only</em> job is to establish one,
    /// came to establish none. The callers that guard on <c>float</c>/
    /// <c>position</c> themselves before asking still do; those conditions are
    /// simply redundant there, not wrong.
    /// </para>
    /// </summary>
    internal static bool EstablishesBfc(CssBox box)
    {
        return box.Float != CssConstants.None
            || box.Display == CssConstants.InlineBlock
            || box.Display == CssConstants.TableCell
            // CSS2.1 §9.4.1 names table captions with table cells. A caption's first child's
            // top margin collapsed through the caption's top, and the table put the caption
            // back where it belongs and the child with it: <caption><p style="margin-top:
            // 16px"> lost the 16px, where browsers keep it inside the caption.
            || box.Display == CssConstants.TableCaption
            // CSS2.1 §17.4: the table wrapper box, which the table's box stands for here,
            // establishes a block formatting context of its own.
            || box.Display == CssConstants.Table
            || box.Display == CssConstants.InlineTable
            // CSS Display 3 §2.5: `flow-root` is exactly "block box that
            // establishes a new block formatting context".
            || box.Display == "flow-root"
            || box.Display is "flex" or "inline-flex" or "grid" or "inline-grid"
            || box.Position == CssConstants.Absolute
            || box.Position == CssConstants.Fixed
            || box.IsScrollContainer
            // CSS Display 3 §2.8: the root element does in any case. Its overflow is the viewport's,
            // so a page is laid out in the same way with one and without. It held its floats only
            // with one.
            || IsRootElement(box)
            || (box.AlignContent != null && box.AlignContent != "normal")
            // The document in a frame is laid out on its own: no margin and no float gets out
            // of it into the page, nor any float of the page into it.
            || box.IsNestedBrowsingContextRoot
            || IsFlexOrGridItem(box);
    }

    /// <summary>
    /// Whether <paramref name="box"/> is an item of a flex or grid container, which establishes an
    /// independent formatting context for its contents (CSS Flexbox §4, CSS Grid §6.2) whatever its
    /// own <c>display</c>, so its children's margins do not collapse through its edges.
    /// </summary>
    /// <remarks>
    /// Without it, a block item's first child's top margin collapsed through the item's top: in a
    /// column, an unpadded item holding a paragraph with 16px margins sat 16px low with the margin
    /// outside it, and in a row or a grid, where the item is placed at the top of its line or area
    /// whatever its margins, the paragraph's margin was lost.
    /// </remarks>
    private static bool IsFlexOrGridItem(CssBox box) =>
        box.ParentBox is { Display: "flex" or "inline-flex" or "grid" or "inline-grid" }
        && box.Display != CssConstants.None
        && box.Position is not (CssConstants.Absolute or CssConstants.Fixed);

    private static void CollectFloatsInSubtree(CssBox root, ref FloatCollector result)
    {
        if (IsFloatFree(root))
            return;

        if (root.Float != CssConstants.None && root.Display != CssConstants.None)
        {
            if (HasPlace(root))
                result.Add(root);

            // Float establishes a new BFC – don't recurse into descendants.
            return;
        }

        // CSS2.1 §9.5: Don't recurse into elements that establish a new
        // block formatting context — their inner floats don't participate
        // in the parent BFC's float list.
        if (EstablishesBfc(root))
            return;

        foreach (var child in root.Boxes)
            CollectFloatsInSubtree(child, ref result);
    }

    /// <summary>
    /// CSS2.1 §8.3.1: Returns <c>true</c> if a box is "empty" — its own
    /// top and bottom margins are adjoining and collapse through.
    /// Conditions: min-height is zero, no top/bottom borders or padding,
    /// height is 0 or auto (or percentage that resolves to auto), no line
    /// boxes, and all in-flow children's margins also collapse.
    /// </summary>
    internal static bool IsEmptyCollapsible(CssBox box)
    {
        // CSS2.1 §8.3.1: a box that establishes a new block formatting context
        // (float, inline-block, grid/flex, overflow≠visible, abspos, table-cell)
        // does not collapse its top and bottom margins through itself — even with
        // no content — so an empty such box still separates its neighbours by both
        // its margins. Chromium keeps an empty overflow:hidden / grid container's
        // top and bottom margins distinct; only a plain in-flow block collapses
        // through. (Floats/abspos are already excluded from flow collapsing, but
        // covering them here keeps the predicate self-consistent.)
        if (EstablishesBfc(box))
            return false;

        if (HasTopPaddingOrBorder(box) || HasBottomPaddingOrBorder(box))
            return false;

        // Check if height resolves to zero/auto
        if (box.Height != CssConstants.Auto && !string.IsNullOrEmpty(box.Height))
        {
            bool resolvedToAuto = box.Height.Contains('%') && box.ContainingBlock.HasAutoHeight;

            if (!resolvedToAuto)
            {
                double h = box.ParseLength(box.Height, box.Size.Height);
                if (h > 0.1)
                    return false;
            }
        }

        // Zero content height — ActualBottom should equal Location.Y
        // (tolerance 0.5 accounts for sub-pixel rounding in layout)
        if (Math.Abs(box.ActualBottom - box.Location.Y) > 0.5)
            return false;

        // Must not contain any line boxes with actual content.
        // CreateLineBoxes always creates at least one CssLineBox for any
        // element that enters the inline-formatting path, even if the
        // element is empty.  An empty line box (no words) does not
        // constitute "content" for margin-through-collapse purposes.
        //
        // CSS2.1 §8.3.1: When height is explicitly 0, line boxes contain
        // overflowing content that doesn't prevent margin collapse.  Only
        // check for line-box content when height is auto.
        bool hasExplicitZeroHeight = box.Height != CssConstants.Auto
            && !string.IsNullOrEmpty(box.Height);

        if (!hasExplicitZeroHeight)
        {
            foreach (var lb in box.LineBoxes)
            {
                if (lb.Words.Count > 0)
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Collects the maximum positive and minimum negative margins from an
    /// empty collapsible box and all its in-flow children (recursively for
    /// children that are also empty and collapsible).
    /// </summary>
    internal static void CollectEmptyBoxMargins(CssBox box, ref double maxPos, ref double maxNeg)
    {
        maxPos = Math.Max(maxPos, Math.Max(box.ActualMarginTop, 0));
        maxPos = Math.Max(maxPos, Math.Max(box.ActualMarginBottom, 0));
        maxNeg = Math.Min(maxNeg, Math.Min(box.ActualMarginTop, 0));
        maxNeg = Math.Min(maxNeg, Math.Min(box.ActualMarginBottom, 0));

        foreach (var child in box.Boxes)
        {
            if (child.Float != CssConstants.None
                || child.Position == CssConstants.Absolute
                || child.Position == CssConstants.Fixed)
                continue;

            // The margins above and below an inline box have no effect (CSS2.1 §8.3), here either.
            if (child.Display == CssConstants.Inline)
                continue;

            // CSS2.1 §9.2.4: a display:none element generates no box, so it has no margins to
            // collapse through. Collecting them anyway hands a hidden element's margin to the
            // next visible sibling: www.mediawiki.org's empty .vector-column-start holds two
            // display:none pinned containers with `margin-bottom: 32px`, and that 32px was
            // separating the site notice from the article.
            if (child.Display == CssConstants.None)
                continue;

            maxPos = Math.Max(maxPos, Math.Max(child.ActualMarginTop, 0));
            maxPos = Math.Max(maxPos, Math.Max(child.ActualMarginBottom, 0));
            maxNeg = Math.Min(maxNeg, Math.Min(child.ActualMarginTop, 0));
            maxNeg = Math.Min(maxNeg, Math.Min(child.ActualMarginBottom, 0));

            if (IsEmptyCollapsible(child))
                CollectEmptyBoxMargins(child, ref maxPos, ref maxNeg);
        }
    }

    /// <summary>
    /// Returns the effective bottom margin for a box, accounting for margins
    /// that collapse through the box when it is "empty" per CSS2.1 §8.3.1.
    /// For non-empty boxes returns <see cref="CssBoxProperties.ActualMarginBottom"/>.
    /// </summary>
    internal static double GetEffectiveMarginBottom(CssBox box)
    {
        if (!IsEmptyCollapsible(box))
            return box.ActualMarginBottom;

        // The empty box's own margins join the set collapsed above it, as CssBox.MarginTopCollapse
        // takes it for the box after the empty one.
        double maxPos = box.CollapsedMarginTop, maxNeg = box.NegativeMarginTopAbove;
        CollectEmptyBoxMargins(box, ref maxPos, ref maxNeg);

        double collapsed = maxPos + maxNeg;
        return collapsed - box.MarginSpentAboveTop;
    }
}
