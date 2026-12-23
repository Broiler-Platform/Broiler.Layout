using System;
using System.Collections.Generic;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// Native CSS anchor-positioning placement (Phase 5 item 3, P5.8c). A root
/// post-pass — modelled on <c>LayoutNestedBrowsingContexts</c>, run after the main
/// single-pass layout so every anchor already has final geometry — that builds an
/// <see cref="AnchorRegistry"/> from the box tree and re-places anchor-positioned
/// boxes using the geometry primitives promoted in P5.4–P5.7.
/// </summary>
/// <remarks>
/// <para>
/// Gated by <see cref="NativeAnchorPlacement.Enabled"/> (default off). What is here gives a box the <b>size</b> that it has
/// by its anchors: the one that fills its <c>position-area</c>, a length or a percentage of that, or an <c>anchor-size()</c>.
/// It does so for a box without content. Every other one keeps the size that it was laid out with, since what is in it
/// would have to be laid out again.
/// </para>
/// <para>
/// <b>Where it is</b> is for <see cref="AnchoredPlace"/> to say: by <c>position-area</c>, by the <c>anchor()</c> of its insets
/// and by <c>anchor-center</c>, with its own style or with one of its <c>position-try-fallbacks</c>. It says so for a page
/// that is scrolled as well, which a host does without another layout.
/// </para>
/// </remarks>
partial class CssBox
{
    /// <summary>The attribute by which a host marks each element of a shadow tree with which one that is.</summary>
    private const string ShadowScopeAttr = "data-broiler-shadow-scope";

    /// <summary>What the names begin with that a host gives the buttons of popovers. Each of them is there once on a page.</summary>
    internal const string ImplicitAnchorPrefix = "--broiler-implicit-anchor-";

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
        var registry = BuildAnchorRegistry(root);
        ApplyNativeAnchorPlacement(root, registry);
        if (registry.Count == 0)
            return;
        // position-visibility (P5.8d.2b): hide anchor-positioned targets whose anchor is not
        // visible. Runs after placement so the anchor's final (scroll-shifted) geometry is known.
        ResolvePositionVisibility(root, registry);
    }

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
            var b = box.OwnBorderBox() ?? box.Bounds;
            // The anchor box itself is the scope token: a query binds to the candidate in
            // its own containing block when several elements share a name (see
            // AnchoredPlace.Find). Registration order is tree/document order.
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
        box.Anchored = null;
        box._isPlacedByAnchors = false;
        box._ownAnchorInUse = null;
        if (box.Position is CssConstants.Absolute or CssConstants.Fixed && box.AsksForAnchors())
            box.PlaceByAnchors(registry);

        foreach (var child in box.Boxes)
            ApplyNativeAnchorPlacement(child, registry);
    }

    // Whether anchors have placed this box in this layout.
    private bool _isPlacedByAnchors;

    // The box that its position-anchor names, if it is placed by that.
    private CssBox? _ownAnchorInUse;

    /// <summary>
    /// Whether the style of this box has anything to do with anchors. If there are none on the page, what it says for that
    /// holds: the <c>8px</c> of an <c>anchor(--menu bottom, 8px)</c>.
    /// </summary>
    private bool AsksForAnchors() => PositionArea != "none"
        || InsetHasAnchor(Top) || InsetHasAnchor(Bottom) || InsetHasAnchor(Left) || InsetHasAnchor(Right)
        || HasAnchorSize(Width) || HasAnchorSize(Height)
        || AlignSelf == "anchor-center" || JustifySelf == "anchor-center"
        || PositionTryFallbackList() is not null;

    /// <summary>Puts this box where its anchors have it on a page that is not scrolled, when they have a say in that.</summary>
    private void PlaceByAnchors(AnchorRegistry registry)
    {
        var place = new AnchoredPlace(this, registry);
        SizeByAnchors(registry);
        if (place.HasSay)
        {
            var at = place.LaidOut;
            if (at.Size != Size)
                Size = at.Size;
            OffsetLeft(at.X - Location.X);
            OffsetTop(at.Y - Location.Y);
            _isPlacedByAnchors = true;
            _ownAnchorInUse = place.GoesByOwnAnchor ? place.Anchor : null;
            if (place.IsInWindow || (Position == CssConstants.Absolute && !IsInFrame()))
                Anchored = place;
        }

        bool IsInFrame()
        {
            var box = ParentBox;
            while (box is { IsNestedViewportRoot: false })
                box = box.ParentBox;
            return box is not null;
        }
    }

    /// <summary>What contains a box that anchors place.</summary>
    /// <param name="GoesOnAcross">Whether it can be scrolled on to the side, so that the box can stick out there.</param>
    /// <param name="GoesOnBelow">The same for further down.</param>
    /// <param name="Grid">The grid, when it is a part of one: a box that is too large for that is kept in the whole of it.</param>
    private readonly record struct AnchoredContainer(
        double Left, double Top, double Width, double Height, bool GoesOnAcross = false, bool GoesOnBelow = false,
        (double Left, double Top, double Width, double Height)? Grid = null);

    /// <summary>
    /// What this box is placed in by its anchors. It is the window for one that is fixed in that, and else the padding box of
    /// <paramref name="container"/>, which goes along with what is in it when that is scrolled. One with an anchor of its own
    /// has all of what the container scrolls over: a menu that goes with the page has room below a button at the end of the
    /// window.
    /// </summary>
    /// <remarks>
    /// As Chromium has it, measured. A page or a box goes to the end of what is in the flow or floats in it, with the margins.
    /// What sticks out from that does not count, nor does anything that is absolutely positioned.
    /// </remarks>
    /// <param name="hasAnchor">Whether there is a box that its <c>position-anchor</c> names.</param>
    private AnchoredContainer GetContainerByAnchor(CssBox container, bool hasAnchor)
    {
        bool isPage = IsInitialContainingBlock(container) || container.IsNestedViewportRoot;
        if (Position == CssConstants.Fixed && LayoutEnvironment is not null)
        {
            var window = FixedPositioningViewport();
            var (pageRight, pageBottom) = isPage ? container.FlowEnd(0, 0) : (0, 0);
            return new AnchoredContainer(
                window.X, window.Y, window.Width, window.Height, pageRight > window.Right + 0.5, pageBottom > window.Bottom + 0.5);
        }

        GetAbsoluteContainingBlockPaddingBox(container, out double left, out double top, out double width, out double height);
        (double, double, double, double)? grid = null;
        if (AbsposGridLines is not null && ReferenceEquals(container, ParentBox))
        {
            GetPaddingBoxAsContainingBlock(container, out double gridLeft, out double gridTop, out double gridWidth, out double gridHeight);
            grid = (gridLeft, gridTop, gridWidth, gridHeight);
        }

        if (!isPage && !container.Scrolls())
            return new AnchoredContainer(left, top, width, height, Grid: grid);

        left -= ParseScrollOffset(container.GetAttribute(ScrollLeftAttr));
        top -= ParseScrollOffset(container.GetAttribute(ScrollTopAttr));
        if (hasAnchor && grid is null)
        {
            var (right, bottom) = isPage ? container.FlowEnd(0, 0) : container.FlowEnd(container.ActualPaddingRight, container.ActualPaddingBottom);
            (width, height) = (System.Math.Max(width, right - left), System.Math.Max(height, bottom - top));
        }

        return new AnchoredContainer(left, top, width, height, GoesOnAcross: true, GoesOnBelow: true, grid);
    }

    /// <summary>Where the end is of what is in the flow of this box or floats in it, with its margins and the padding after it.</summary>
    private (double Right, double Bottom) FlowEnd(double paddingRight, double paddingBottom)
    {
        double right = double.NegativeInfinity, bottom = double.NegativeInfinity;
        foreach (var child in Boxes)
        {
            if (child.Display == CssConstants.None || child.Position is CssConstants.Absolute or CssConstants.Fixed || child.OwnBorderBox() is not { } box)
                continue;

            var (across, down) = child.RelativePositionOffset();
            right = System.Math.Max(right, box.Right - across + child.ActualMarginRight + paddingRight);
            bottom = System.Math.Max(bottom, box.Bottom - down + child.ActualMarginBottom + paddingBottom);
        }

        return (right, bottom);
    }

    /// <summary>
    /// Gives a childless box (no in-flow children or words) the used size that it has by its anchors (P5.8d.2b sizing
    /// slices). For such a box the grid-derived used size fills the cell / honours an explicit or percentage length exactly
    /// as the baked bridge path does; setting its border box repaints correctly with no children to re-flow. Every other box
    /// keeps its already-laid-out size.
    /// </summary>
    private void SizeByAnchors(AnchorRegistry registry)
    {
        if (!CanApplyNativeAnchorSize())
            return;

        if (PositionArea == "none")
        {
            TryApplyNativeAnchorSizing(registry);
            return;
        }

        if (!TryResolvePositionAreaTarget(registry, out var target, out var cell))
            return;

        // Percentage box props (margin/padding/inset resolved against the cell): the
        // box's margin box stretches to fill the inset-modified containing block, so
        // its geometry is derived differently.
        if (HasPercentBoxProps())
        {
            SizeByPercentBoxProps(target, cell);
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

        // A length is what it says, also in a cell that has no room for it (Chromium, measured).
        // Its anchor may well be below the window that the page is laid out in, and the cell under
        // it have no height before the page is scrolled there.
        double width = ParseSizeComponent(Width).explicitPx is > 0 and { } w ? w : target.Width;
        double height = ParseSizeComponent(Height).explicitPx is > 0 and { } h ? h : target.Height;

        // box-sizing: content-box (default) — this is the content size, so the border box
        // adds padding+border. box-sizing: border-box — it already IS the border box, so
        // use it directly, clamped to at least padding+border so the content box
        // stays non-negative (mirrors the bridge's BorderBoxToContentSize + re-add).
        bool borderBox = string.Equals(BoxSizing, "border-box", StringComparison.OrdinalIgnoreCase);
        double borderBoxW = borderBox
            ? System.Math.Max(width, padBorderW)
            : width + padBorderW;
        double borderBoxH = borderBox
            ? System.Math.Max(height, padBorderH)
            : height + padBorderH;
        Size = new System.Drawing.SizeF((float)borderBoxW, (float)borderBoxH);
    }

    /// <summary>
    /// Whether the native placement post-pass may set this box's used size directly
    /// (rather than only repositioning). True when doing so cannot mis-render: the box has
    /// no in-flow children or words to re-flow. Both <c>content-box</c> and
    /// <c>border-box</c> sizing and percentage margin/padding/inset box props are handled
    /// (the caller forms the border box / margin-box-fills-IMCB geometry accordingly).
    /// Matches the boxes for which the engine's grid-derived size equals the baked bridge
    /// result.
    /// </summary>
    private bool CanApplyNativeAnchorSize() => Boxes.Count == 0 && Words.Count == 0;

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
    /// border box is set from the content size + padding + border.
    /// </summary>
    private void SizeByPercentBoxProps(PositionAreaBox target, PositionAreaCell cell)
    {
        // CSS Writing Modes §7.4: percentage margins and padding resolve against the
        // INLINE size of the containing block. The containing block here is the
        // position-area cell in the containing block's writing mode, so the inline size is
        // the cell width for a horizontal CB and the cell HEIGHT for a vertical one.
        // (Insets keep resolving against their own physical axis — done in ResolveInset.)
        var cbBox = FindContainerByAnchor();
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

        var anchorName = PositionAnchor;
        if (string.IsNullOrEmpty(anchorName) || anchorName == "auto")
            return false; // MVP requires an explicit position-anchor.
        anchorName = ScopedAnchorName(anchorName);

        // Scope resolution: when several elements share this anchor-name, bind to the
        // candidate inside the query's own containing block (the anchor box a descendant of
        // `cb`), mirroring the bridge's ResolveAnchorForElement; unique names are unaffected.
        var cb = FindContainerByAnchor();
        Func<object?, bool> inScope = scope => scope is CssBox src && IsBoxDescendantOf(src, cb);
        var container = GetContainerByAnchor(cb, hasAnchor: registry.ResolveScope<CssBox>(anchorName, inScope) is not null);

        var parsed = PositionAreaValue.Parse(area);
        var resolved = registry.ResolvePositionAreaCell(
            anchorName, parsed, container.Left, container.Top, container.Width, container.Height, inScope);
        if (resolved is not { } c)
            return false; // Anchor not registered.
        cell = c;

        // Width/height inputs to the grid resolution. For a size-apply box (childless,
        // content-box, no percentage box props — see CanApplyNativeAnchorSize) feed the
        // box's authored CSS width/height so the used size fills the cell / honours an
        // explicit or percentage length exactly as the baked bridge path does. For every
        // other box keep the reposition-only MVP inputs (the already-laid-out border-box
        // size), so its alignment position is byte-identical to the shipped behaviour.
        double? explicitW, percentW, explicitH, percentH;
        if (CanApplyNativeAnchorSize())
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

        var cb = FindContainerByAnchor();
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

    /// <summary>
    /// The fallback-name list a position-try box carries — <c>position-try-fallbacks</c>
    /// when set, else the <c>position-try</c> shorthand (mirrors the bridge's
    /// <c>position-try-fallbacks ?? position-try</c>). <c>null</c> when neither is set
    /// (the projected defaults are <c>none</c>/<c>normal</c>).
    /// </summary>
    private string? PositionTryFallbackList()
    {
        if (!string.IsNullOrWhiteSpace(PositionTryFallbacks) && PositionTryFallbacks != "none")
            return PositionTryFallbacks;
        if (!string.IsNullOrWhiteSpace(PositionTry) && PositionTry != "normal")
            return PositionTry;
        return null;
    }
}
