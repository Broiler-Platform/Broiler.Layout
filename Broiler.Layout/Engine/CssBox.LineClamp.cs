using Broiler.CSS;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Broiler.Layout.Engine;

/// <summary>
/// CSS Overflow 4 §5 <c>line-clamp</c> / <c>max-lines</c> / <c>block-ellipsis</c>,
/// and the legacy <c>-webkit-line-clamp</c> of CSS Overflow 3 §6.
/// </summary>
/// <remarks>
/// <para>
/// A clamp is applied <em>after</em> the container's children are laid out, in
/// <see cref="CssBox.PerformLayoutImp"/>: the line count it cuts on is not known
/// until the lines exist. Running it there — rather than while flowing — also
/// keeps the reduced height visible to the container's later siblings, which
/// <see cref="CssBox.LayoutBlockChildren"/> positions from the previous
/// sibling's <see cref="CssBoxProperties.ActualBottom"/>.
/// </para>
/// <para>
/// The lines being counted are not necessarily one box's. A <c>&lt;br&gt;</c>
/// splits inline content into anonymous block siblings, so a clamped container
/// often holds its lines across several descendants; the count walks the subtree
/// in layout order and cuts wherever the limit falls, which may be in the middle
/// of one of them.
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>U+2026 HORIZONTAL ELLIPSIS — what <c>block-ellipsis: auto</c> places.</summary>
    private const string AutoBlockEllipsis = "…";

    /// <summary>
    /// The clamp in force on this box: how many line boxes it keeps, and the
    /// string to place at the end of the last one (empty for none). <c>null</c>
    /// when the box is not clamped.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The two spellings differ in what they require. <c>line-clamp</c> (and its
    /// <c>max-lines</c> longhand) applies to any block container. The legacy
    /// <c>-webkit-line-clamp</c> applies only inside a <c>-webkit-box</c> /
    /// <c>-webkit-inline-box</c> whose <c>-webkit-box-orient</c> is vertical —
    /// css-overflow/line-clamp asserts exactly that, with tests that set it on a
    /// plain block (webkit-line-clamp-001) or on a horizontal legacy box and
    /// expect <em>no</em> clamping.
    /// </para>
    /// <para>
    /// So when both are declared, the legacy one decides — including deciding
    /// <em>not</em> to clamp. In CSS Overflow 4 terms the two are shorthands that
    /// disagree about <c>continue</c>: <c>line-clamp</c> sets <c>discard</c>,
    /// <c>-webkit-line-clamp</c> sets <c>-webkit-discard</c>, which only becomes
    /// <c>discard</c> inside a legacy box and is otherwise <c>auto</c>.
    /// line-clamp-034 declares <c>line-clamp: 4</c> and <c>-webkit-line-clamp: 4</c>
    /// on a plain block and expects no clamping at all; line-clamp-019 declares
    /// <c>line-clamp: 2</c> then <c>-webkit-line-clamp: 4</c> on a legacy box and
    /// expects four lines.
    /// </para>
    /// <para>
    /// Deciding it by presence rather than by cascade order is deliberate: the
    /// cascade hands this layer a property-keyed map of winning declarations, not
    /// an ordered list, so "whichever was written last" is not knowable here. It
    /// also makes the engine's blanket <c>-webkit-*</c>-to-unprefixed aliasing
    /// harmless for this pair — that alias makes a lone <c>-webkit-line-clamp</c>
    /// arrive as <c>line-clamp</c> too, and letting the legacy spelling win means
    /// the echo cannot switch on the unprefixed behaviour. The one case it gets
    /// wrong is an author writing <c>-webkit-line-clamp</c> first and
    /// <c>line-clamp</c> second on a legacy box with different counts, which
    /// inverts the compatibility order everything is written in.
    /// </para>
    /// </remarks>
    internal (int MaxLines, string Ellipsis)? ResolveLineClamp()
    {
        // CSS Overflow 4 §5: max-lines applies to block containers. A flex or grid
        // container has no inline formatting context of its own to count lines in —
        // its children are items, not inline content — so a clamp declared on one
        // does nothing. line-clamp-029 sets `line-clamp: 4` on a horizontally
        // oriented `-webkit-box` (a legacy *flex* container) and expects all five
        // of its lines, unclamped and with no ellipsis.
        if (!IsBlockContainer)
            return null;

        if (TryParseLineCount(WebkitLineClamp, out int webkitLines))
        {
            return IsLegacyWebkitBox && CssUtils.IsVerticalWebkitBoxOrient(WebkitBoxOrient)
                ? (webkitLines, ResolveBlockEllipsis(auto: true))
                : null;
        }

        // `line-clamp: <integer>` is the shorthand: max-lines: <integer>,
        // block-ellipsis: auto, continue: discard.
        if (TryParseLineCount(LineClamp, out int lineClampLines))
            return (lineClampLines, ResolveBlockEllipsis(auto: true));

        // `max-lines` on its own clamps without implying an ellipsis, so
        // block-ellipsis keeps whatever it inherited (initially `none`).
        if (TryParseLineCount(MaxLines, out int maxLinesLines))
            return (maxLinesLines, ResolveBlockEllipsis(auto: false));

        return null;
    }

    /// <summary>
    /// Whether this box is a block container — a box that lays its in-flow
    /// content out as block boxes or as lines, which is what a clamp counts.
    /// Excludes the flex, grid and table wrappers, whose children are items or
    /// internal table boxes rather than inline content, and the form controls that
    /// show their value, which is no content of the page: a <c>&lt;button&gt;</c> is
    /// clamped, and an <c>&lt;input&gt;</c> is not (line-clamp-form-input-001).
    /// </summary>
    private bool IsBlockContainer =>
        Display is CssConstants.Block or CssConstants.InlineBlock or "flow-root"
            or CssConstants.ListItem or CssConstants.TableCell or CssConstants.TableCaption
        && (!IsFormControl || HtmlTag!.Name.Equals("button", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Whether this box is a legacy WebKit flexible box — the opt-in
    /// <c>-webkit-line-clamp</c> requires.
    /// </summary>
    /// <remarks>
    /// The direct evidence is <see cref="CssBoxProperties.LegacyWebkitBoxDisplay"/>,
    /// recorded when the <c>display</c> declaration is applied. It is only
    /// available when the CSS engine accepts the keyword, and the pinned
    /// <c>Broiler.CSS</c> rejects <c>display: -webkit-box</c> at validation, so the
    /// declaration is dropped before layout ever sees it (fixed by
    /// <c>patches/0136-css-accept-legacy-webkit-box-display.patch</c>). Until that
    /// patch is applied, fall back to <c>-webkit-box-orient</c>: it is a property
    /// of the legacy box and of nothing else, so a box carrying it alongside
    /// <c>-webkit-line-clamp</c> is one. The fallback retires itself — it is only
    /// consulted while the engine in the build is one that drops the keyword.
    /// </remarks>
    private bool IsLegacyWebkitBox =>
        LegacyWebkitBoxDisplay != null
        || (!LegacyWebkitBoxDisplayReachesLayout && CssUtils.IsVerticalWebkitBoxOrient(WebkitBoxOrient));

    /// <summary>
    /// Whether the CSS engine this build links against keeps a
    /// <c>display: -webkit-box</c> declaration rather than dropping it as an
    /// invalid value. Probed once against the shared declaration validator — the
    /// same check the cascade and the inline-style parser run — so the answer
    /// tracks the submodule actually pinned instead of being assumed.
    /// </summary>
    private static readonly bool LegacyWebkitBoxDisplayReachesLayout =
        Broiler.CSS.Dom.CssDeclarationValidator.IsAcceptableDeclarationValue("display", "-webkit-box");

    /// <summary>
    /// The string <c>block-ellipsis</c> asks for: nothing for <c>none</c>, U+2026
    /// for <c>auto</c>, or the given <c>&lt;string&gt;</c> with its quotes and
    /// escapes resolved. <paramref name="auto"/> is the value to use when the
    /// property is still at its initial <c>none</c> — the <c>line-clamp</c>
    /// shorthand sets it to <c>auto</c>, a bare <c>max-lines</c> does not.
    /// </summary>
    private string ResolveBlockEllipsis(bool auto)
    {
        string? v = BlockEllipsis?.Trim();

        if (string.IsNullOrEmpty(v) || v.Equals(CssConstants.None, StringComparison.OrdinalIgnoreCase))
            return auto ? AutoBlockEllipsis : string.Empty;

        if (v.Equals(CssConstants.Auto, StringComparison.OrdinalIgnoreCase))
            return AutoBlockEllipsis;

        return UnquoteCssString(v);
    }

    /// <summary>
    /// Strips the quotes from a CSS <c>&lt;string&gt;</c> and resolves the
    /// escapes that can appear in one (<c>\"</c>, <c>\\</c> and the
    /// <c>\{1,6 hex}</c> code-point form). Returns the input unchanged when it is
    /// not quoted, so a malformed value degrades to something visible rather than
    /// to nothing.
    /// </summary>
    private static string UnquoteCssString(string value)
    {
        if (value.Length < 2)
            return value;

        char quote = value[0];
        if ((quote != '"' && quote != '\'') || value[^1] != quote)
            return value;

        string inner = value[1..^1];
        if (!inner.Contains('\\', StringComparison.Ordinal))
            return inner;

        var sb = new System.Text.StringBuilder(inner.Length);
        for (int i = 0; i < inner.Length; i++)
        {
            if (inner[i] != '\\' || i + 1 >= inner.Length)
            {
                sb.Append(inner[i]);
                continue;
            }

            i++;
            int hexStart = i;
            while (i < inner.Length && i - hexStart < 6 && Uri.IsHexDigit(inner[i]))
                i++;

            if (i > hexStart)
            {
                if (int.TryParse(inner[hexStart..i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp)
                    && cp > 0 && cp <= 0x10FFFF)
                {
                    sb.Append(char.ConvertFromUtf32(cp));
                }

                // A single whitespace character terminates a hex escape and is consumed.
                if (i < inner.Length && (inner[i] == ' ' || inner[i] == '\t' || inner[i] == '\n'))
                    i++;

                i--;
                continue;
            }

            sb.Append(inner[i]);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Parses a clamp line count. Only a positive integer clamps; <c>none</c>,
    /// zero, negatives and anything unparseable leave the box unclamped.
    /// </summary>
    private static bool TryParseLineCount(string value, out int lines)
    {
        lines = 0;
        string? v = value?.Trim();

        if (string.IsNullOrEmpty(v) || v.Equals(CssConstants.None, StringComparison.OrdinalIgnoreCase))
            return false;

        return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out lines) && lines > 0;
    }

    /// <summary>
    /// Applies this box's clamp, if it has one: discards everything that comes after
    /// the last line it keeps, places the block ellipsis on that line, and shrinks
    /// the auto heights that were sized to the discarded content.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A clamp has one point in the content, after its last line. What is before it
    /// stays, whether it has lines or not, and what is after it is gone, as if it were
    /// not there (CSS Overflow 4 §5, <c>continue</c>). Only a line or a block after the
    /// point makes it one: as many lines as the clamp allows, and nothing else, are not
    /// clamped.
    /// </para>
    /// <para>
    /// The clamp used to count line boxes instead, also the empty one of a <c>&lt;br&gt;</c>
    /// that ends a line, or of a block without any text, and to hide the blocks that had no
    /// line left. Text with a <c>&lt;br&gt;</c> after each line was cut off after half of the
    /// lines, and a 10px bar before the text took the only one of a clamp to one line.
    /// </para>
    /// </remarks>
    internal void ApplyLineClamp(ILayoutEnvironment g)
    {
        if (ResolveLineClamp() is not { } clamp)
            return;

        // In another width, other lines are left.
        ShowDiscarded(this);

        List<ClampedPiece> pieces = [];
        CollectClampedPieces(this, pieces);

        int last = -1;
        for (int lines = 0; lines < clamp.MaxLines; lines++)
        {
            last = pieces.FindIndex(last + 1, static piece => piece.IsLine);
            if (last < 0)
                return;
        }

        if (!pieces.Skip(last + 1).Any(static piece => piece.IsLine || piece.IsBlock))
            return;

        foreach (var piece in pieces.Skip(last + 1))
        {
            if (piece.Line != null)
                DiscardLineBox(piece.Box, piece.Line);
            else
                piece.Box.ClampedAway = true;
        }

        if (clamp.Ellipsis.Length > 0)
            PlaceBlockEllipsis(g, pieces[last].Box, pieces[last].Line!, clamp.Ellipsis);

        TrimClampedHeight(this);
    }

    /// <summary>
    /// What a clamp keeps or discards as a whole: a line box of <paramref name="Box"/>, or without a
    /// <paramref name="Line"/> the box itself, which begins there.
    /// </summary>
    /// <param name="IsLine">
    /// Whether the clamp counts it as a line. The line box of a <c>&lt;br&gt;</c> that ends the line before it, or of
    /// a block with nothing on a line, is none (CSS 2.1 §9.4.2).
    /// </param>
    /// <param name="IsBlock">Whether it is a block in the flow, which is content even without a line.</param>
    private readonly record struct ClampedPiece(CssBox Box, CssLineBox? Line, bool IsLine, bool IsBlock);

    /// <summary>
    /// Collects what a clamp on <paramref name="root"/> can cut between, in layout order.
    /// </summary>
    /// <remarks>
    /// The lines are those of the container's own block flow: not those in a box that keeps its lines
    /// (<see cref="KeepsItsLines"/>), which is one piece, nor in what is positioned or floats. An atomic
    /// inline — an inline-block, inline-flex, inline-grid or inline-table — occupies a single line of its parent
    /// no matter how many lines it holds inside, so its own lines are not counted and never discarded. Non-atomic
    /// inline boxes carry no line boxes at all; their words live on the line boxes of the block container that
    /// flowed them, which is the box being visited. So do the <c>&lt;br&gt;</c>s and the floats among them.
    /// </remarks>
    private static void CollectClampedPieces(CssBox root, List<ClampedPiece> pieces)
    {
        foreach (var line in root.LineBoxes)
            pieces.Add(new ClampedPiece(root, line, IsLine: IsClampedLine(root, line), IsBlock: false));

        if (root.LineBoxes.Count > 0)
            return;

        foreach (var child in root.Boxes)
        {
            if (child.Display == CssConstants.None
                || child.Position is CssConstants.Absolute or CssConstants.Fixed
                || child.IsInline)
            {
                continue;
            }

            pieces.Add(new ClampedPiece(child, null, IsLine: false,
                IsBlock: child.Float == CssConstants.None && !child.IsBrElement && !CssBoxHelper.IsAnonymousTextBlock(child)));

            if (!KeepsItsLines(child))
                CollectClampedPieces(child, pieces);
        }
    }

    /// <summary>
    /// Whether <paramref name="line"/> holds anything, or is an empty line that a forced break makes, and is as tall as
    /// one.
    /// </summary>
    private static bool IsClampedLine(CssBox owner, CssLineBox line) =>
        line.Words.Count > 0 || EmptyLineHeight(owner, line) > 0.01
        || line.Rectangles.Keys.Any(static box => !box.IsInlineNonReplaced);

    /// <summary>
    /// How tall <paramref name="line"/> is, which has nothing on it to tell by: as tall as the flow made it, or as the
    /// <c>&lt;br&gt;</c> among blocks that has it.
    /// </summary>
    private static double EmptyLineHeight(CssBox owner, CssLineBox line) =>
        owner.IsBrElement ? owner.Size.Height : line.FlowBottom - line.FlowTop ?? 0;

    /// <summary>
    /// Whether the lines in <paramref name="box"/>, a block in the flow of a clamped one, are its own and not the clamp's:
    /// those of an independent formatting context, as in a table, a flex container or a block with
    /// <c>overflow: hidden</c>, and those of a block with a clamp of its own. A block-level image is on a line in the
    /// anonymous block around it, but on none of the page's.
    /// </summary>
    private static bool KeepsItsLines(CssBox box) =>
        CssBoxHelper.EstablishesBfc(box) || box.IsFieldset
        || box.ColumnCount is not (null or "" or CssConstants.Auto) || box.ColumnWidth is not (null or "" or CssConstants.Auto)
        || box.ResolveLineClamp() is not null
        || CssLayoutEngine.BlockLevelImageOf(box) is not null;

    /// <summary>
    /// Shows what the clamp on <paramref name="box"/> has discarded in the layout before, but not what another clamp in it
    /// has, which has been applied already.
    /// </summary>
    private static void ShowDiscarded(CssBox box)
    {
        foreach (var child in box.Boxes)
        {
            child.ClampedAway = false;

            if (child.ResolveLineClamp() is null)
                ShowDiscarded(child);
        }
    }

    /// <summary>
    /// Detaches one line box from its owner, and from the per-box rectangle maps
    /// <see cref="CssLineBox.AssignRectanglesToBoxes"/> populated, so no part of
    /// the fragment tree can still reach it. The images, the atomic inlines and the
    /// floats on it are boxes that paint themselves, and are flagged for the fragment
    /// tree to skip.
    /// </summary>
    private static void DiscardLineBox(CssBox owner, CssLineBox line)
    {
        owner.LineBoxes.Remove(line);

        foreach (var box in line.Rectangles.Keys)
        {
            box.Rectangles.Remove(line);

            if (!box.IsInlineNonReplaced || box.IsReplaced)
                box.ClampedAway = true;
        }

        foreach (var floatOnLine in line.Floats)
            floatOnLine.Box.ClampedAway = true;
    }

    /// <summary>
    /// Shrinks the auto heights along the clamped subtree to the content that
    /// survived. Returns the bottom edge <paramref name="box"/> now has where layout placed it
    /// (<see cref="CssBoxProperties.PlacedAt"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only auto heights move, and only downwards: an explicit height is the used
    /// height whether or not the content was clamped (CSS2.1 §10.6.3), and
    /// growing a box here could only ever undo something another layout step
    /// decided.
    /// </para>
    /// <para>
    /// The lines that are left say how far down the inline content goes, and the floats and what is
    /// positioned have no part in it. Every box in the block was asked where it ends, also a link, an image
    /// or an inline-block on a line that was gone: a clamp to one line was as tall as three where the third
    /// began with a link.
    /// </para>
    /// </remarks>
    private static double TrimClampedHeight(CssBox box)
    {
        double contentBottom = box.Location.Y + box.ActualPaddingTop + box.ActualBorderTopWidth;

        foreach (var lineBox in box.LineBoxes)
            contentBottom = Math.Max(contentBottom, ClampedLineBottom(box, lineBox, contentBottom));

        foreach (var child in box.Boxes)
        {
            if (child.Display == CssConstants.None || child.ClampedAway || child.IsInline
                || child.Position is CssConstants.Absolute or CssConstants.Fixed
                || child.Float != CssConstants.None)
            {
                continue;
            }

            contentBottom = Math.Max(contentBottom, KeepsItsLines(child) ? child.PlacedBottom : TrimClampedHeight(child));
        }

        bool autoHeight = string.IsNullOrEmpty(box.Height) || box.Height == CssConstants.Auto;
        double clampedBottom = contentBottom + box.ActualPaddingBottom + box.ActualBorderBottomWidth;

        if (autoHeight && clampedBottom < box.ActualBottom)
        {
            box.ActualBottom = clampedBottom;
            box.ApplyMinMaxHeightConstraints();
        }

        return box.PlacedBottom;
    }

    /// <summary>The bottom of <paramref name="line"/>, which begins at <paramref name="top"/> if it has nothing on it.</summary>
    private static double ClampedLineBottom(CssBox owner, CssLineBox line, double top) =>
        line.Words.Count > 0 || line.Rectangles.Count > 0 ? LineBoxBottom(owner, line) : top + EmptyLineHeight(owner, line);

    /// <summary>
    /// Places the block ellipsis at the end of the last line a clamp kept.
    /// </summary>
    /// <remarks>
    /// CSS Overflow 4 §4 makes the ellipsis an anonymous inline child of the
    /// clamped container's root inline box, so it is owned by that container and
    /// takes its font and colour — block-ellipsis-002 clamps a teal bold italic
    /// container and expects the ellipsis in teal bold italic. It must also fit:
    /// §4 places it after the last break opportunity on the line that still
    /// leaves room, so trailing words are given back to the discarded content
    /// until it does (block-ellipsis-001). The room is the line's own, beside the
    /// floats it was laid out beside, and a line that runs from right to left has
    /// its last words and the ellipsis at its left. Both were measured at the right
    /// edge of the block: beside a float at the right the ellipsis was drawn over
    /// the float, and a right-to-left line gave back all of its words but the first
    /// and had the ellipsis past that edge.
    /// </remarks>
    private void PlaceBlockEllipsis(ILayoutEnvironment g, CssBox lineOwner, CssLineBox line, string ellipsis)
    {
        double ellipsisWidth = g.MeasureText(ActualFont, ellipsis).Width;
        double lineLeft = lineOwner.ClientLeft + line.FloatsAtLeft;
        double lineRight = lineOwner.ClientRight - line.FloatsAtRight;
        bool endsAtLeft = line.IsRightToLeft;

        // After the last word, or where the line starts if it has none.
        double EllipsisLeft() => endsAtLeft
            ? (LineContentLeft(line) ?? lineRight) - ellipsisWidth
            : LineContentRight(line) ?? lineLeft;

        bool Fits() => endsAtLeft
            ? EllipsisLeft() >= lineLeft - CssLayoutEngine.FitTolerance
            : EllipsisLeft() + ellipsisWidth <= lineRight + CssLayoutEngine.FitTolerance;

        // Trailing collapsible spaces do not hold the ellipsis off the line; drop
        // them first so it lands against the last glyph rather than after a gap.
        // The line break on an empty line stays: it is where the line is aligned.
        while (line.Words.Count > 1 && line.Words[^1].IsSpaces)
            line.Words.RemoveAt(line.Words.Count - 1);

        // Give words back until the ellipsis fits. The last word is always kept:
        // a line with room for nothing but the ellipsis still shows the ellipsis
        // (and dropping everything would leave an empty line box behind).
        while (line.Words.Count > 1 && !Fits())
        {
            line.Words.RemoveAt(line.Words.Count - 1);

            while (line.Words.Count > 1 && line.Words[^1].IsSpaces)
                line.Words.RemoveAt(line.Words.Count - 1);
        }

        // The ellipsis is an inline box of the container's, and stands on the line's baseline in
        // the container's font. It stood at the top of the line's last word, which is the same
        // place only for a word in that font on the baseline: after one aligned `text-bottom` in
        // a 10px font it stood 1px low, and made the line it ends 1px taller.
        double top = line.Baseline is double baseline
            ? baseline - ActualFont.Height * CssLayoutEngine.TypicalAscentRatio
            : line.Words.Count > 0 ? line.Words[^1].Top : EmptyLineTextTop(lineOwner, line);

        var word = new CssRectWord(this, ellipsis, hasSpaceBefore: false, hasSpaceAfter: false)
        {
            Left = EllipsisLeft(),
            Top = top,
            Width = ellipsisWidth,
            Height = ActualFont.Height,
        };

        line.Words.Add(word);
    }

    /// <summary>
    /// Where text in this box's font is on <paramref name="line"/>, the last of <paramref name="lineOwner"/>'s that is left,
    /// if it has nothing on it: below the lines above it, by half of the leading.
    /// </summary>
    private double EmptyLineTextTop(CssBox lineOwner, CssLineBox line)
    {
        double top = lineOwner.ClientTop;

        foreach (var above in lineOwner.LineBoxes.TakeWhile(above => above != line))
            top = Math.Max(top, ClampedLineBottom(lineOwner, above, top));

        double lineHeight = lineOwner.ActualLineHeight > 0 ? lineOwner.ActualLineHeight : lineOwner.ActualFont.Height;
        return top + (lineHeight - ActualFont.Height) / 2;
    }

    /// <summary>
    /// The bottom edge of one line box, measured the way
    /// <see cref="CssLayoutEngine.CreateLineBoxes"/> measures it when it sizes a
    /// block to its lines: the lowest inline content, but never less than the
    /// line's own top plus the block's line height (CSS2.1 §10.8 — the strut
    /// keeps a line box as tall as <c>line-height</c> even when its glyphs are
    /// shorter). Measuring only the content is what leaves a clamped block a
    /// half-leading too short.
    /// </summary>
    private static double LineBoxBottom(CssBox owner, CssLineBox line)
    {
        double bottom = 0;
        double top = double.MaxValue;
        double inlineBoxBottom = 0;
        double inlineBoxTop = double.MaxValue;

        foreach (var (box, rect) in line.Rectangles)
        {
            // An inline, non-replaced box reaches as far as its words, measured below: its
            // vertical padding and border are not part of the line (CSS2.1 §10.6.1). As in
            // CreateLineBoxes, its rectangle measures the line only when no word is on it.
            if (box.IsInlineNonReplaced)
            {
                inlineBoxBottom = Math.Max(inlineBoxBottom, rect.Bottom);
                inlineBoxTop = Math.Min(inlineBoxTop, rect.Top);
                continue;
            }

            double moved = OffsetOnLine(owner, box);
            bottom = Math.Max(bottom, rect.Bottom - moved);
            top = Math.Min(top, rect.Top - moved);
        }

        // A word of text starts and ends where its inline box does, half the box's leading above
        // its glyphs and the rest below.
        foreach (var word in line.Words)
        {
            double moved = OffsetOnLine(owner, word.OwnerBox);
            bottom = Math.Max(bottom, CssLayoutEngine.WordLayoutBottom(word) - moved);
            top = Math.Min(top, CssLayoutEngine.WordLayoutTop(word) - moved);
        }

        if (top == double.MaxValue)
        {
            bottom = Math.Max(bottom, inlineBoxBottom);
            top = inlineBoxTop;
        }

        if (owner.ActualLineHeight > 0 && top < double.MaxValue)
            bottom = Math.Max(bottom, top + owner.ActualLineHeight);

        // The strut ends its descent below the line's baseline, as CreateLineBoxes measures it.
        if (owner.ActualLineHeight > 0 && top < double.MaxValue && line.Baseline is double baseline)
            bottom = Math.Max(bottom, baseline + CssLayoutEngine.StrutDescent(owner));

        // A line holding an inline box with a taller line height is as tall as its inline boxes
        // together, as CreateLineBoxes measures it.
        if (top < double.MaxValue)
            bottom = Math.Max(bottom, CssLayoutEngine.TallInlineBoxLineBottom(owner, line, top));

        return bottom;
    }

    /// <summary>
    /// How far down relative offsets have moved <paramref name="box"/> on a line of <paramref name="owner"/>, which leaves
    /// the line as tall as it is (CSS 2.1 §9.4.3).
    /// </summary>
    private static double OffsetOnLine(CssBox owner, CssBox box)
    {
        double moved = 0;

        for (CssBox? inline = box; inline != null; inline = inline.ParentBox)
        {
            if (inline == owner)
                return moved;

            if (inline.Position == CssConstants.Relative)
                moved += CssBoxHelper.GetRelativeOffsetY(inline);
        }

        // The ellipsis is the clamped block's, whose line may be that of a block in it.
        return 0;
    }

    /// <summary>The left edge of the words currently on <paramref name="line"/>, null if there are none.</summary>
    private static double? LineContentLeft(CssLineBox line) => line.Words.Count > 0 ? line.Words.Min(word => word.Left) : null;

    /// <summary>The right edge of the words currently on <paramref name="line"/>, null if there are none.</summary>
    private static double? LineContentRight(CssLineBox line) => line.Words.Count > 0 ? line.Words.Max(word => word.Right) : null;
}
