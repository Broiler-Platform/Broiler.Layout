using System;
using System.Drawing;
using System.Collections.Generic;
using Broiler.CSS;
using Broiler.Layout.IR;

namespace Broiler.Layout.Engine;

/// <summary>
/// Native CSS anchor-positioning placement. A root post-pass — modelled on
/// <c>LayoutNestedBrowsingContexts</c>, run after the main single-pass layout so every
/// anchor already has final geometry — that builds an <see cref="AnchorRegistry"/> from
/// the box tree and re-places anchor-positioned boxes.
/// </summary>
/// <remarks>
/// Gated by <see cref="NativeAnchorPlacement.Enabled"/> (default off). This file has the anchors
/// and the sizes that boxes get from them: a childless box is given the one that its
/// <c>position-area</c>, its insets or an <c>anchor-size()</c> comes to. One with content keeps the
/// size that it has been laid out with, as that is not laid out again. Where a box goes, and which
/// places it falls back to, is in <c>CssBox.AnchoredPlaces.cs</c>.
/// </remarks>
partial class CssBox
{
    /// <summary>The attribute by which a host marks each element of a shadow tree with which one that is.</summary>
    private const string ShadowScopeAttr = "data-broiler-shadow-scope";

    /// <summary>
    /// What the names begin with that a host gives to the buttons of popovers. Each of them is there once on a page, and is
    /// found from everywhere.
    /// </summary>
    private const string ImplicitAnchorPrefix = "--broiler-implicit-anchor-";

    /// <summary>
    /// The name of an anchor as this box has or means it. In a shadow tree that is another one than the same outside of it, or
    /// in another such tree: each menu that is a component of its own goes to its own button.
    /// </summary>
    private string ScopedAnchorName(string name)
    {
        var element = this;
        while (element is { HtmlTag: null, ParentBox: { } parent })
            element = parent;

        return element.GetAttribute(ShadowScopeAttr) is { Length: > 0 } tree && !name.StartsWith(ImplicitAnchorPrefix, StringComparison.Ordinal)
            ? name + " " + tree
            : name;
    }

    /// <summary>
    /// Entry point for the anchor-placement post-pass, invoked from
    /// <c>PerformLayout</c> at the document root when the flag is on.
    /// </summary>
    internal static void RunNativeAnchorPlacement(CssBox root)
    {
        // On a page without any anchor there is still what a box has without one: the fallback of an anchor(), and the
        // middle of its room for anchor-center.
        var registry = BuildAnchorRegistry(root);
        if (registry.Count == 0 && !AsksForAnAnchor(root))
            return;
        ApplyNativeAnchorPlacement(root, registry);
        RecordAnchoredExtents(root);
        // position-visibility (P5.8d.2b): hide anchor-positioned targets whose anchor is not
        // visible. Runs after placement so the anchor's final (scroll-shifted) geometry is known.
        if (registry.Count != 0)
            ResolvePositionVisibility(root, registry);
    }

    private static bool AsksForAnAnchor(CssBox box)
    {
        if (box.GoesByAnchor)
            return true;

        foreach (var child in box.Boxes)
        {
            if (AsksForAnAnchor(child))
                return true;
        }

        return false;
    }

    /// <summary>Whether the style of the box has an anchor for its place or its size.</summary>
    private bool GoesByAnchor =>
        Position is CssConstants.Absolute or CssConstants.Fixed
        && (PositionArea != "none" || HasAnchoredInset || IsAnchorCenter(JustifySelf) || IsAnchorCenter(AlignSelf) || HasSizeByAnchor);

    /// <summary>
    /// Whether the box is laid out before its anchor has a place, so that nobody knows yet how far it goes right and down in
    /// the document. That is recorded once it is known (<see cref="RecordAnchoredExtents"/>).
    /// </summary>
    private bool AwaitsItsAnchor => ParentBox is not null && NativeAnchorPlacement.Enabled && GoesByAnchor;

    /// <summary>
    /// Records how far right and down in the document the boxes go that an anchor has placed, with what sticks out of them:
    /// so far the page can be scrolled (Chromium, measured).
    /// </summary>
    private static void RecordAnchoredExtents(CssBox box)
    {
        if (box.GoesByAnchor && !box.IsFixed && box.LayoutEnvironment is { } environment)
        {
            var (right, bottom) = (0f, 0f);
            Reach(box);
            environment.ActualSize = CommonUtils.Max(
                environment.ActualSize, new SizeF(right - environment.RootLocation.X, bottom - environment.RootLocation.Y));

            void Reach(CssBox part)
            {
                if (part.Display == CssConstants.None || part.Position == CssConstants.Fixed)
                    return;

                // An inline box is where its lines have it.
                if (part.Display != CssConstants.Inline)
                    (right, bottom) = (Math.Max(right, part.BorderBox.Right), Math.Max(bottom, part.BorderBox.Bottom));

                if (part.IsScrollContainer)
                    return;

                foreach (var child in part.Boxes)
                    Reach(child);
            }
        }

        foreach (var child in box.Boxes)
            RecordAnchoredExtents(child);
    }

    /// <summary>
    /// What contains a box that an anchor places: for one that is fixed the window, unless something around it holds that,
    /// as a transform does.
    /// </summary>
    private CssBox AnchoringBlock
    {
        get
        {
            if (Position != CssConstants.Fixed)
                return FindPositionedContainingBlock();

            var block = FindContainer();
            for (var box = this; block is null; box = box.ParentBox!)
            {
                if (box.ParentBox is null)
                    block = box;
            }

            return block;
        }
    }

    /// <summary>
    /// What <see cref="AnchoringBlock"/> has for room on each axis. A box with an anchor of its own has all that this scrolls
    /// over: a menu that goes with the page has room below a button at the end of the window.
    /// </summary>
    /// <remarks>
    /// As Chromium has it, measured. A page, or a box that scrolls, goes to the end of what is in its flow or floats in it,
    /// with the margins. What goes over the edge of that does not count, nor does anything that is absolutely positioned. What
    /// is fixed in the window can go over the end of that where the page goes on, and only there.
    /// </remarks>
    /// <param name="hasAnchor">Whether there is a box that its <c>position-anchor</c> names.</param>
    private (AnchoredBlock Across, AnchoredBlock Down) AnchoringBlockOnAxes(bool hasAnchor)
    {
        var block = AnchoringBlock;
        GetAbsoluteContainingBlockPaddingBox(block, out double left, out double top, out double width, out double height);
        var (across, down) = (new AnchoredBlock(left, left + width), new AnchoredBlock(top, top + height));

        bool isBetweenLines = GridLinesOnThePage is not null && ReferenceEquals(block, ParentBox);
        if (isBetweenLines)
        {
            GetPaddingBoxAsContainingBlock(block, out left, out top, out width, out height);
            (across, down) = (across with { Grid = (left, left + width) }, down with { Grid = (top, top + height) });
        }

        bool isPage = block.ParentBox is null || block.IsNestedViewportRoot;
        if (!isPage && !block.IsScrollContainer)
            return (across, down);

        var (right, bottom) = block.EndOfFlow(isPage ? 0 : block.ActualPaddingRight, isPage ? 0 : block.ActualPaddingBottom);
        if (Position == CssConstants.Fixed && isPage)
            return (across with { GoesOn = right > across.End + 0.5 }, down with { GoesOn = bottom > down.End + 0.5 });

        // What is in it has been moved by where it is scrolled to.
        double scrolledAcross = ParseScrollOffset(block.GetAttribute(ScrollLeftAttr)), scrolledDown = ParseScrollOffset(block.GetAttribute(ScrollTopAttr));
        across = across with { Start = across.Start - scrolledAcross, End = across.End - scrolledAcross, GoesOn = true };
        down = down with { Start = down.Start - scrolledDown, End = down.End - scrolledDown, GoesOn = true };
        return hasAnchor && !isBetweenLines
            ? (across with { End = Math.Max(across.End, right) }, down with { End = Math.Max(down.End, bottom) })
            : (across, down);
    }

    /// <summary>Where the end is of what is in the flow of this box or floats in it, with its margins and the padding after it.</summary>
    private (double Right, double Bottom) EndOfFlow(double paddingRight, double paddingBottom)
    {
        double right = double.NegativeInfinity, bottom = double.NegativeInfinity;
        foreach (var child in Boxes)
        {
            if (child.Display == CssConstants.None || child.Position is CssConstants.Absolute or CssConstants.Fixed)
                continue;

            var box = child.BorderBox;
            var (across, down) = child.RelativePositionOffset();
            right = Math.Max(right, box.Right - across - child._stuckBy.Width + child.ActualMarginRight + paddingRight);
            bottom = Math.Max(bottom, box.Bottom - down - child._stuckBy.Height + child.ActualMarginBottom + paddingBottom);
        }

        return (right, bottom);
    }

    /// <summary>The anchor with this name that the box can have, or its default anchor if there is no name.</summary>
    private CssBox? FindAnchor(AnchorRegistry registry, string? name)
    {
        if (string.IsNullOrEmpty(name))
            name = PositionAnchor;
        if (name?.StartsWith("--", StringComparison.Ordinal) != true)
            return null;

        var cb = AnchoringBlock;
        return registry.ResolveScope<CssBox>(ScopedAnchorName(name), scope => scope is CssBox src && IsBoxDescendantOf(src, cb));
    }

    /// <summary>Whether an inset refers to an anchor that takes the box along on its axis (<see cref="GoesAlongWith"/>).</summary>
    private bool RefersToAnchor(AnchorRegistry registry, string? inset) =>
        InsetHasAnchor(inset)
        && AnchorFunction.TryGetFirst(inset!, out var reference)
        && FindAnchor(registry, reference.Name) is { } anchor
        && GoesAlongWith(anchor, registry);

    /// <summary>
    /// Whether an anchor takes the box along when it is scrolled: the default anchor does, and one that the same thing
    /// scrolls. Any other counts where it is while nothing is scrolled that scrolls it and not the box (measured).
    /// </summary>
    private bool GoesAlongWith(CssBox anchor, AnchorRegistry registry) =>
        FindAnchor(registry, null) is { } byDefault
        && (ReferenceEquals(anchor, byDefault) || ReferenceEquals(anchor.FindScroller(), byDefault.FindScroller()));

    /// <summary>
    /// Walks the box tree collecting every element carrying an <c>anchor-name</c> into
    /// a name → document-absolute border-box registry (last in tree order wins).
    /// </summary>
    internal static AnchorRegistry BuildAnchorRegistry(CssBox root)
    {
        var registry = new AnchorRegistry();
        CollectAnchors(root, registry);
        return registry;
    }

    private static void CollectAnchors(CssBox box, AnchorRegistry registry)
    {
        var names = box.AnchorName;
        if (!string.IsNullOrEmpty(names) && names != "none")
        {
            var b = box.BorderBox;
            // The anchor box itself is the scope token: a query binds to the candidate in
            // its own containing block when several elements share a name (see
            // FindAnchor). Registration order is tree/document order.
            foreach (var name in names.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                registry.Register(box.ScopedAnchorName(name), new AnchorRect(b.X, b.Y, b.Width, b.Height), box);
        }

        foreach (var child in box.Boxes)
            CollectAnchors(child, registry);
    }

    /// <summary>
    /// Whether <paramref name="descendant"/> is a strict box-tree descendant of
    /// <paramref name="ancestor"/> (used as the anchor-name scope test: an anchor is in a
    /// query's scope when its box is inside the query's containing block).
    /// </summary>
    private static bool IsBoxDescendantOf(CssBox descendant, CssBox ancestor)
    {
        for (var p = descendant.ParentBox; p != null; p = p.ParentBox)
            if (p == ancestor)
                return true;
        return false;
    }

    private static void ApplyNativeAnchorPlacement(CssBox box, AnchorRegistry registry)
    {
        box.PlaceByAnchor(registry);

        foreach (var child in box.Boxes)
            ApplyNativeAnchorPlacement(child, registry);
    }

    /// <summary>
    /// Gives a <c>position-area</c> box without content the size that it has in its area. One with content keeps the size
    /// that it is laid out with.
    /// </summary>
    private void SizeInArea(PositionAreaBox target, PositionAreaCell cell)
    {
        if (HasContent)
            return;

        // Percentage box props (margin/padding/inset resolved against the cell): the box's margin box stretches to fill
        // the inset-modified containing block, so its size is derived differently. Its own path also writes the resolved
        // px margins and padding, so that the content-box background paints right.
        if (HasPercentBoxProps())
        {
            SizeWithPercentBoxProps(target, cell);
            return;
        }

        // The box's own padding + border, read font-free (px + the CSS
        // thin/medium/thick keyword map, style:none → 0 — matching the bridge's
        // ResolveBorderWidth and avoiding the layout font the Actual* getters
        // resolve; percentage padding is excluded by the gate).
        double padBorderW =
            NativeBorderPx(BorderLeftWidth, BorderLeftStyle)
            + NativePaddingPx(PaddingLeft) + NativePaddingPx(PaddingRight)
            + NativeBorderPx(BorderRightWidth, BorderRightStyle);
        double padBorderH =
            NativeBorderPx(BorderTopWidth, BorderTopStyle)
            + NativePaddingPx(PaddingTop) + NativePaddingPx(PaddingBottom)
            + NativeBorderPx(BorderBottomWidth, BorderBottomStyle);

        // box-sizing: content-box (default) — target.Width/Height are the content
        // size, so the border box adds padding+border. box-sizing: border-box —
        // target.Width/Height already ARE the (cell-clamped/filled) border box, so
        // use them directly, clamped to at least padding+border so the content box
        // stays non-negative (mirrors the bridge's BorderBoxToContentSize + re-add).
        bool borderBox = string.Equals(BoxSizing, "border-box", StringComparison.OrdinalIgnoreCase);
        double borderBoxW = borderBox
            ? System.Math.Max(target.Width, padBorderW)
            : target.Width + padBorderW;
        double borderBoxH = borderBox
            ? System.Math.Max(target.Height, padBorderH)
            : target.Height + padBorderH;
        Size = new System.Drawing.SizeF((float)borderBoxW, (float)borderBoxH);
    }

    /// <summary>
    /// Whether anything is laid out in this box. The placement pass sets the size only of one without: with content, another
    /// size would take another layout of that.
    /// </summary>
    private bool HasContent => Boxes.Count != 0 || Words.Count != 0;

    /// <summary>
    /// Whether the box carries a percentage margin, padding, or inset — the CSS that
    /// resolves against the position-area cell and drives the <c>place-self: stretch</c>
    /// margin-box-fills-IMCB path (mirrors the bridge's <c>hasPercentBoxProps</c>).
    /// </summary>
    private bool HasPercentBoxProps() =>
        HasPercent(MarginTop) || HasPercent(MarginRight) || HasPercent(MarginBottom) || HasPercent(MarginLeft)
        || HasPercent(PaddingTop) || HasPercent(PaddingRight) || HasPercent(PaddingBottom) || HasPercent(PaddingLeft)
        || HasPercent(Top) || HasPercent(Right) || HasPercent(Bottom) || HasPercent(Left);

    /// <summary>
    /// Sizes a childless <c>position-area</c> box whose margin/padding/inset carry
    /// percentages (<see cref="HasPercentBoxProps"/>). Mirrors the bridge's
    /// <c>hasPercentBoxProps</c> branch: percentage margins and padding resolve against the
    /// cell inline size, the element's margin box stretches to fill the inset-modified
    /// containing block (IMCB), and the content size is the IMCB minus margin+border+padding
    /// (<see cref="PositionAreaGrid.ContentSizeFillingImcb"/>). The resolved padding is
    /// written back as px so the content-box background paints at the right place; the
    /// border box is set from the content size + padding + border, positioned so the margin
    /// box's origin sits at the IMCB origin.
    /// </summary>
    private void SizeWithPercentBoxProps(PositionAreaBox target, PositionAreaCell cell)
    {
        // CSS Writing Modes §7.4: percentage margins and padding resolve against the
        // INLINE size of the containing block. The containing block here is the
        // position-area cell in the containing block's writing mode, so the inline size is
        // the cell width for a horizontal CB and the cell HEIGHT for a vertical one.
        // (Insets keep resolving against their own physical axis — done in ResolveInset.)
        var cbBox = AnchoringBlock;
        double inlineSize = cbBox != null && IsVerticalWritingMode(cbBox.WritingMode)
            ? cell.Height
            : cell.Width;

        // Margins and padding: percentage against the cell inline size, else px (matching
        // the bridge's ResolvePctOrPx — but the bridge always used the width, so this
        // diverges from the baked path only for a vertical containing block, which the
        // bridge gets wrong).
        double mT = ResolveEdgeAgainstCell(MarginTop, inlineSize), mR = ResolveEdgeAgainstCell(MarginRight, inlineSize);
        double mB = ResolveEdgeAgainstCell(MarginBottom, inlineSize), mL = ResolveEdgeAgainstCell(MarginLeft, inlineSize);
        double pT = ResolveEdgeAgainstCell(PaddingTop, inlineSize), pR = ResolveEdgeAgainstCell(PaddingRight, inlineSize);
        double pB = ResolveEdgeAgainstCell(PaddingBottom, inlineSize), pL = ResolveEdgeAgainstCell(PaddingLeft, inlineSize);
        double bT = NativeBorderPx(BorderTopWidth, BorderTopStyle), bR = NativeBorderPx(BorderRightWidth, BorderRightStyle);
        double bB = NativeBorderPx(BorderBottomWidth, BorderBottomStyle), bL = NativeBorderPx(BorderLeftWidth, BorderLeftStyle);

        var (contentW, contentH) = PositionAreaGrid.ContentSizeFillingImcb(
            target.ImcbWidth, target.ImcbHeight,
            new PositionAreaEdges(mT, mR, mB, mL),
            new PositionAreaEdges(bT, bR, bB, bL),
            new PositionAreaEdges(pT, pR, pB, pL));

        // Write the resolved margins/padding as px (the bridge writes these inline too) so
        // the box's own box-model reads the cell-resolved used values, not percentages
        // re-resolved against the box's own width. Padding is what the content-box
        // background/ClientRectangle depend on.
        var px = System.Globalization.CultureInfo.InvariantCulture;
        MarginTop = mT.ToString(px) + "px"; MarginRight = mR.ToString(px) + "px";
        MarginBottom = mB.ToString(px) + "px"; MarginLeft = mL.ToString(px) + "px";
        PaddingTop = pT.ToString(px) + "px"; PaddingRight = pR.ToString(px) + "px";
        PaddingBottom = pB.ToString(px) + "px"; PaddingLeft = pL.ToString(px) + "px";

        // Border box = content + padding + border.
        double borderBoxW = contentW + pL + pR + bL + bR;
        double borderBoxH = contentH + pT + pB + bT + bB;
        Size = new System.Drawing.SizeF((float)borderBoxW, (float)borderBoxH);
    }

    /// <summary>Resolves a margin/padding component against the cell inline size:
    /// a percentage → that fraction of <paramref name="cellW"/>, a px length (or bare
    /// number) → itself, anything else → 0. Mirrors the bridge's <c>ResolvePctOrPx</c>.</summary>
    private static double ResolveEdgeAgainstCell(string? value, double cellW)
    {
        if (!string.IsNullOrWhiteSpace(value) && value!.TrimEnd().EndsWith('%')
            && double.TryParse(value.Trim().TrimEnd('%'), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var pct))
            return cellW * pct / 100.0;
        return ParsePxOnly(value) ?? 0;
    }

    private static bool HasPercent(string? value) => value != null && value.Contains('%');

    /// <summary>
    /// Font-free used border width for one side: <c>0</c> when the border style is
    /// absent/<c>none</c>; otherwise the CSS <c>thin</c>/<c>medium</c>/<c>thick</c>
    /// keywords are resolved through the canonical
    /// <see cref="CssLengthParser.GetActualBorderWidth"/> (1/3/5 px, default <c>medium</c>)
    /// and a pixel length is taken as-is. The keyword widths are the single source of
    /// truth shared with the bridge anchor resolver so the native and baked paths agree.
    /// </summary>
    private double NativeBorderPx(string? width, string? style)
    {
        if (string.IsNullOrEmpty(style) || string.Equals(style, "none", StringComparison.OrdinalIgnoreCase))
            return 0;
        var w = width?.Trim();
        if (string.IsNullOrEmpty(w) ||
            string.Equals(w, "medium", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(w, "thin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(w, "thick", StringComparison.OrdinalIgnoreCase))
            return CssLengthParser.GetActualBorderWidth(
                string.IsNullOrEmpty(w) ? "medium" : w.ToLowerInvariant(), 0);
        return ParsePxOnly(w) ?? CssLengthParser.GetActualBorderWidth("medium", 0);
    }

    /// <summary>Font-free used padding for one side: a pixel length (or bare number),
    /// else <c>0</c>. Percentage padding is excluded upstream by the size gate.</summary>
    private double NativePaddingPx(string? value) => ParsePxOnly(value) ?? 0;

    private static double? ParsePxOnly(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value!.Trim();
        if (v.Contains('%')) return null;
        if (v.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            v = v[..^2];
        return double.TryParse(v, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var px)
            ? px
            : null;
    }

    /// <summary>
    /// Computes where this <c>position-area</c> box's border box should sit against its
    /// named anchor. Returns <c>false</c> (leave the box where it is) when the box is
    /// not an MVP anchor-positioned box or its anchor is not registered.
    /// </summary>
    internal bool TryResolvePositionAreaTarget(AnchorRegistry registry, out PositionAreaBox target, out PositionAreaCell cell)
    {
        target = default;
        cell = default;

        var area = PositionArea;
        if (string.IsNullOrEmpty(area) || area == "none")
            return false;

        // MVP requires an explicit position-anchor. When several elements share this anchor-name, it is the one inside the
        // query's own containing block, mirroring the bridge's ResolveAnchorForElement; unique names are unaffected.
        if (FindAnchor(registry, null)?.BorderBox is not { } anchor)
            return false;

        var (across, down) = AnchoringBlockOnAxes(hasAnchor: true);
        var parsed = PositionAreaValue.Parse(area);
        var c = PositionAreaGrid.ComputeCell(
            across.Start, down.Start, across.Length, down.Length, anchor.Left, anchor.Top, anchor.Right, anchor.Bottom, parsed);
        cell = c;

        // Width/height inputs to the grid resolution. For a size-apply box (childless,
        // content-box, no percentage box props — see HasContent) feed the
        // box's authored CSS width/height so the used size fills the cell / honours an
        // explicit or percentage length exactly as the baked bridge path does. For every
        // other box keep the reposition-only MVP inputs (the already-laid-out border-box
        // size), so its alignment position is byte-identical to the shipped behaviour.
        double? explicitW, percentW, explicitH, percentH;
        if (!HasContent)
        {
            (explicitW, percentW) = ParseSizeComponent(Width);
            (explicitH, percentH) = ParseSizeComponent(Height);
        }
        else
        {
            (explicitW, percentW) = (Size.Width, null);
            (explicitH, percentH) = (Size.Height, null);
        }

        // An auto size is the content's, as CSS Anchor Positioning's normal self-alignment has it, unless the
        // box asks to stretch: a childless box with no width of its own is no wider than its padding and border
        // (Chromium, measured). It filled the area.
        target = PositionAreaGrid.ResolveElementBox(
            c,
            ResolveInset(Top, c.Height), ResolveInset(Right, c.Width),
            ResolveInset(Bottom, c.Height), ResolveInset(Left, c.Width),
            explicitWidth: explicitW, percentWidth: percentW,
            explicitHeight: explicitH, percentHeight: percentH,
            parsed,
            autoWidthIsContent: !string.Equals(JustifySelf, "stretch", StringComparison.OrdinalIgnoreCase),
            autoHeightIsContent: !string.Equals(AlignSelf, "stretch", StringComparison.OrdinalIgnoreCase));

        // A length is that long, however little room there is (Chromium, measured): there may be more once the page is scrolled.
        if (explicitW is > 0)
            target = target with { Width = explicitW.Value };
        if (explicitH is > 0)
            target = target with { Height = explicitH.Value };
        return true;
    }

    /// <summary>
    /// Parses a CSS <c>width</c>/<c>height</c> component into the (explicit-px, percent)
    /// pair <see cref="PositionAreaGrid.ResolveElementBox"/> expects: a pixel length (or
    /// bare number) → <c>(px, null)</c>; a percentage like <c>50%</c> → <c>(null, 50)</c>;
    /// <c>auto</c>/unparseable/other units → <c>(null, null)</c> (fill the cell). Mirrors
    /// the bridge's <c>TryParsePx</c>/<c>TryParsePercent</c> exactly for parity.
    /// </summary>
    internal static (double? explicitPx, double? percent) ParseSizeComponent(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return (null, null);
        var v = value!.Trim();
        if (v.EndsWith('%'))
        {
            return double.TryParse(v[..^1], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var pct)
                ? (null, pct)
                : (null, null);
        }
        if (v.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            v = v[..^2];
        return double.TryParse(v, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var px)
            ? (px, null)
            : (null, null);
    }

    /// <summary>
    /// Resolves a single position-area inset value (<c>px</c> or <c>%</c> of
    /// <paramref name="basis"/>) to pixels; <c>auto</c>/unparseable/other units → 0
    /// (matching the bridge's inset handling for the MVP subset).
    /// </summary>
    internal static double ResolveInset(string value, double basis)
    {
        if (string.IsNullOrEmpty(value) || value == "auto")
            return 0;
        var len = new CssLength(value);
        if (len.HasError)
            return 0;
        // CssLength stores a percentage as a fraction (0.25 for "25%").
        if (len.IsPercentage)
            return basis * len.Number;
        return len.Unit == CssUnit.Px ? len.Number : 0;
    }

    /// <summary>Whether a raw CSS value carries an <c>anchor-size()</c> function.</summary>
    private static bool HasAnchorSize(string? value) =>
        value != null && value.Contains("anchor-size(", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Sizes a childless box whose <c>width</c>/<c>height</c> use <c>anchor-size()</c> to the
    /// named anchor's dimension (P5.8d.2b anchor-size() expansion) — the engine equivalent of
    /// the bridge's <c>ResolveAnchorSizeFunctions</c> pre-bake. The resolved value is the used
    /// content or border size per <c>box-sizing</c> (mirroring how the bridge writes the
    /// property and the renderer applies it); the box is grown in place from its current
    /// origin, so any following <c>anchor()</c>-inset placement repositions against the new
    /// size. Returns <c>false</c> (size unchanged) when it is not an MVP anchor-size box or the
    /// anchor is unregistered.
    /// </summary>
    internal bool TryApplyNativeAnchorSizing(AnchorRegistry registry)
    {
        if (Boxes.Count != 0 || Words.Count != 0)
            return false; // childless only (a re-flow would be needed otherwise)
        if (Position != CssConstants.Absolute && Position != CssConstants.Fixed)
            return false;
        bool wAnchor = HasAnchorSize(Width), hAnchor = HasAnchorSize(Height);
        if (!wAnchor && !hAnchor)
            return false;

        var cb = AnchoringBlock;
        Func<object?, bool> inScope = scope => scope is CssBox src && IsBoxDescendantOf(src, cb);

        double? contentW = wAnchor ? ResolveAnchorSizeComponent(Width, registry, inScope) : null;
        double? contentH = hAnchor ? ResolveAnchorSizeComponent(Height, registry, inScope) : null;
        if (wAnchor && contentW is null) return false;
        if (hAnchor && contentH is null) return false;

        // box-sizing: content-box (default) — the resolved value is the content size, so add
        // padding+border for the border box. border-box — it already is the border box (clamp
        // to at least padding+border so the content stays non-negative). Font-free px, matching
        // the bridge and the position-area sizing path.
        bool borderBox = string.Equals(BoxSizing, "border-box", StringComparison.OrdinalIgnoreCase);
        double padBorderW =
            NativeBorderPx(BorderLeftWidth, BorderLeftStyle) + NativePaddingPx(PaddingLeft)
            + NativePaddingPx(PaddingRight) + NativeBorderPx(BorderRightWidth, BorderRightStyle);
        double padBorderH =
            NativeBorderPx(BorderTopWidth, BorderTopStyle) + NativePaddingPx(PaddingTop)
            + NativePaddingPx(PaddingBottom) + NativeBorderPx(BorderBottomWidth, BorderBottomStyle);

        float newW = Size.Width, newH = Size.Height;
        if (contentW is double cw)
            newW = (float)(borderBox ? System.Math.Max(cw, padBorderW) : cw + padBorderW);
        if (contentH is double ch)
            newH = (float)(borderBox ? System.Math.Max(ch, padBorderH) : ch + padBorderH);
        Size = new System.Drawing.SizeF(newW, newH);
        return true;
    }

    /// <summary>
    /// Resolves a <c>width</c>/<c>height</c> value that uses <c>anchor-size()</c> to the
    /// anchor's dimension (px). The default anchor is the box's <c>position-anchor</c> when the
    /// function names none. Returns <c>null</c> for an unregistered anchor / non-numeric result.
    /// </summary>
    private double? ResolveAnchorSizeComponent(
        string? value, AnchorRegistry registry, Func<object?, bool> inScope)
    {
        if (string.IsNullOrEmpty(value))
            return null;
        string rewritten = AnchorFunction.RewriteSize(value, r =>
        {
            string name = string.IsNullOrEmpty(r.Name) ? (PositionAnchor ?? string.Empty) : r.Name!;
            if (string.IsNullOrEmpty(name) || name == "auto")
                return "0px";
            var size = registry.ResolveAnchorSize(ScopedAnchorName(name), r.Dimension, inScope);
            return size is double s ? s.ToString(System.Globalization.CultureInfo.InvariantCulture) + "px" : "0px";
        });
        var len = new CssLength(rewritten);
        if (len.HasError || len.IsPercentage)
            return null;
        return len.Unit == CssUnit.Px ? len.Number : null;
    }

    /// <summary>Whether a CSS <c>width</c>/<c>height</c> value is <c>auto</c> (or unset), so an
    /// opposing pair of insets determines the used size.</summary>
    private static bool IsAutoLength(string? value) =>
        string.IsNullOrEmpty(value) || value == CssConstants.Auto;

    /// <summary>Whether a raw CSS inset value carries an <c>anchor()</c> function.</summary>
    private static bool InsetHasAnchor(string? value) =>
        value != null && value.Contains("anchor(", System.StringComparison.OrdinalIgnoreCase)
        && !value.Contains("anchor-size(", System.StringComparison.OrdinalIgnoreCase);
}
