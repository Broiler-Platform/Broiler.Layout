using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Broiler.CSS;
using Broiler.Layout.IR;

namespace Broiler.Layout.Engine;

/// <summary>
/// Puts a box in one of the places that it can have by its anchor (CSS Anchor Positioning 1): the one that its own style
/// gives it, or that of one of its <c>position-try-fallbacks</c>. All of them are kept (<see cref="Anchored"/>), for a host
/// that scrolls the page without another layout.
/// </summary>
partial class CssBox
{
    /// <summary>
    /// The markup's word for the place that a box has had last: the number of one of its fallbacks, or 0 for its own style.
    /// It is how a host that has a page laid out anew has that remembered.
    /// </summary>
    internal const string AnchoredPlaceAttr = "data-broiler-position-try";

    /// <summary>
    /// The markup's word for the axes on which an anchor has placed a box that a host has placed itself, in pixels:
    /// <c>x</c>, <c>y</c> or both. Its <c>position-anchor</c> names the anchor.
    /// </summary>
    internal const string AnchoredAttr = "data-broiler-anchored";

    /// <summary>Where the box goes with <see cref="DefaultAnchor"/>, or null if it has none.</summary>
    internal AnchoredPosition? Anchored { get; private set; }

    /// <summary>
    /// The anchor that takes the box along when something is scrolled: the one that its <c>position-anchor</c> names.
    /// Chromium has no other one do that (measured): a box with a <c>top: anchor(--a bottom)</c> alone that is fixed in the
    /// window stays there, wherever <c>--a</c> is scrolled to.
    /// </summary>
    internal CssBox? DefaultAnchor { get; private set; }

    /// <summary>
    /// Which of its places the box has had last: it keeps one as long as it fits there. Who paints the page writes it down
    /// here, where the next layout finds it. Null for a box without an anchor.
    /// </summary>
    internal StrongBox<int?>? AnchoredPlace { get; private set; }

    private void PlaceByAnchor(AnchorRegistry registry)
    {
        (Anchored, DefaultAnchor) = (null, null);
        var flow = Location;

        bool isAnchored = false;
        if (PositionArea != "none")
        {
            isAnchored = TryResolvePositionAreaTarget(registry, out var target, out var cell);
            if (isAnchored)
                SizeInArea(target, cell);
        }
        else if (Position is CssConstants.Absolute or CssConstants.Fixed)
        {
            TryApplyNativeAnchorSizing(registry);
            isAnchored = HasAnchoredInset || IsAnchorCenter(JustifySelf) || IsAnchorCenter(AlignSelf);
        }

        var anchor = FindAnchor(registry, null);
        if (GetAttribute(AnchoredAttr) is { Length: > 0 } axes)
        {
            if (anchor is not null)
            {
                (Anchored, DefaultAnchor) = (GoingAlong(across: axes.Contains('x'), down: axes.Contains('y')), anchor);
                AnchoredPlace ??= new();
            }

            return;
        }

        var (fallbacks, order) = PositionTryOf(this);
        if (!isAnchored && fallbacks.Length == 0)
            return;

        // Those that the box cannot have are kept as null, so that a place is known by its number.
        var placing = new AnchoredPlacing(this, registry, flow);
        var own = placing.OwnStyle;
        var places = new List<(AnchoredPlace? Place, SizeF Size)> { placing.PlaceOf(own) };
        foreach (string fallback in fallbacks)
            places.Add(placing.WithFallback(own, fallback) is { } style ? placing.PlaceOf(style) : default);

        AnchoredPlace ??= new(int.TryParse(GetAttribute(AnchoredPlaceAttr), NumberStyles.None, CultureInfo.InvariantCulture, out int last) ? last : null);
        int at = AnchoredPosition.Choose([.. places.Select(static p => p.Place)], SizeF.Empty, AnchoredPlace.Value, order);
        if (at > 0 || isAnchored)
        {
            Size = places[at].Size;
            var start = places[at].Place!.With(SizeF.Empty);
            OffsetLeft(start.X - Location.X);
            OffsetTop(start.Y - Location.Y);
        }

        if (anchor is not null)
        {
            DefaultAnchor = anchor;
            Anchored = new AnchoredPosition([.. places.Select(p => p.Size == Size ? p.Place : null)], Location, order);
        }
    }

    private AnchoredPosition GoingAlong(bool across, bool down)
    {
        var end = new AnchoredEdge(double.PositiveInfinity);
        return new AnchoredPosition(
            [new AnchoredPlace(
                new AxisByInsets(Size.Width, 0, new AnchoredEdge(Location.X, across), end),
                new AxisByInsets(Size.Height, 0, new AnchoredEdge(Location.Y, down), end))],
            Location);
    }

    /// <summary>Whether the box has any of its insets from an anchor.</summary>
    private bool HasAnchoredInset => InsetHasAnchor(Left) || InsetHasAnchor(Right) || InsetHasAnchor(Top) || InsetHasAnchor(Bottom);

    private static bool IsAnchorCenter(string? alignment) =>
        string.Equals(alignment, "anchor-center", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The fallbacks of a box, in the order that they are tried in, and what is to come first. <c>position-try</c> is for
    /// both, in the other order.
    /// </summary>
    private static (string[] Fallbacks, AnchoredOrder Order) PositionTryOf(CssBox box)
    {
        if (box.Position is not (CssConstants.Absolute or CssConstants.Fixed))
            return ([], default);

        var order = OrderOf(box.PositionTryOrder) ?? AnchoredOrder.Normal;
        string? list = box.PositionTryFallbacks;
        if (string.IsNullOrWhiteSpace(list) || list == "none")
        {
            list = box.PositionTry?.Trim() ?? "";
            if (OrderOf(list.Split(' ')[0]) is { } first)
                (order, list) = (first, list.Contains(' ') ? list[list.IndexOf(' ')..] : "");
        }

        list = list.Trim();
        return (list is "" or "none" ? [] : PositionTryRule.ParseFallbackList(list), order);

        static AnchoredOrder? OrderOf(string? word) => word?.Trim() switch
        {
            "normal" => AnchoredOrder.Normal,
            "most-width" or "most-inline-size" => AnchoredOrder.MostWidth,
            "most-height" or "most-block-size" => AnchoredOrder.MostHeight,
            _ => null,
        };
    }

    /// <summary>One value for each side of a box.</summary>
    private readonly record struct Sides<T>(T Top, T Right, T Bottom, T Left)
    {
        public Sides<TOther> Select<TOther>(Func<T, TOther> of) => new(of(Top), of(Right), of(Bottom), of(Left));

        /// <summary>As a mirror has them that stands beside the box (<c>flip-inline</c>), which shows <paramref name="other"/> of each.</summary>
        public Sides<T> MirroredAcross(Func<T, T> other) => new(Top, other(Left), Bottom, other(Right));

        /// <summary>As a mirror has them that lies below it (<c>flip-block</c>).</summary>
        public Sides<T> MirroredDown(Func<T, T> other) => new(other(Bottom), Right, other(Top), Left);

        /// <summary>With across for down (<c>flip-start</c>).</summary>
        public Sides<T> Turned => new(Left, Bottom, Right, Top);
    }

    /// <summary>What places a box by its anchor: its own style, or that with one of its fallbacks.</summary>
    private sealed record AnchoredStyle
    {
        /// <summary>Whether it is that of the box, without a fallback.</summary>
        public bool IsOwn { get; init; }

        /// <summary>The <c>position-area</c>, or null for <c>none</c>.</summary>
        public PositionAreaValue? Area { get; init; }

        public Sides<string> Insets { get; init; }

        /// <summary>The margins in pixels, or null for <c>auto</c>.</summary>
        public Sides<double?> Margins { get; init; }

        public string? Width { get; init; }

        public string? Height { get; init; }

        /// <summary>Whether <c>justify-self: anchor-center</c> centres the box on its anchor, where no area does.</summary>
        public bool CentredAcross { get; init; }

        /// <summary>The same for <c>align-self</c>.</summary>
        public bool CentredDown { get; init; }

        /// <summary>The style as <paramref name="tactic"/> of <c>position-try-fallbacks</c> flips it.</summary>
        /// <param name="isVertical">Whether lines run down, so that the block axis is the one across.</param>
        public AnchoredStyle Flipped(string tactic, bool isVertical) => tactic.ToLowerInvariant() switch
        {
            "flip-block" => isVertical ? MirroredAcross : MirroredDown,
            "flip-inline" => isVertical ? MirroredDown : MirroredAcross,
            "flip-x" => MirroredAcross,
            "flip-y" => MirroredDown,
            "flip-start" => Turned,
            _ => this,
        };

        private AnchoredStyle MirroredAcross => this with
        {
            Area = Area is { } area ? area with { Inline = Opposite(area.Inline) } : null,
            Insets = Insets.MirroredAcross(static inset => WithSides(inset, Opposite)),
            Margins = Margins.MirroredAcross(static margin => margin),
        };

        private AnchoredStyle MirroredDown => this with
        {
            Area = Area is { } area ? area with { Block = Opposite(area.Block) } : null,
            Insets = Insets.MirroredDown(static inset => WithSides(inset, Opposite)),
            Margins = Margins.MirroredDown(static margin => margin),
        };

        private AnchoredStyle Turned => this with
        {
            Area = Area is { } area ? new PositionAreaValue(area.Inline, area.Block) : null,
            Insets = Insets.Turned.Select(static inset => WithSides(inset, AcrossForDown)),
            Margins = Margins.Turned,
            Width = Height,
            Height = Width,
            CentredAcross = CentredDown,
            CentredDown = CentredAcross,
        };

        private static PositionAreaSpan Opposite(PositionAreaSpan span) => span switch
        {
            PositionAreaSpan.Start => PositionAreaSpan.End,
            PositionAreaSpan.End => PositionAreaSpan.Start,
            PositionAreaSpan.SpanStart => PositionAreaSpan.SpanEnd,
            PositionAreaSpan.SpanEnd => PositionAreaSpan.SpanStart,
            _ => span,
        };

        private static AnchorSide Opposite(AnchorSide side) => side switch
        {
            AnchorSide.Top => AnchorSide.Bottom,
            AnchorSide.Bottom => AnchorSide.Top,
            AnchorSide.Left => AnchorSide.Right,
            AnchorSide.Right => AnchorSide.Left,
            AnchorSide.Start => AnchorSide.End,
            AnchorSide.End => AnchorSide.Start,
            _ => side,
        };

        private static AnchorSide AcrossForDown(AnchorSide side) => side switch
        {
            AnchorSide.Top => AnchorSide.Left,
            AnchorSide.Left => AnchorSide.Top,
            AnchorSide.Bottom => AnchorSide.Right,
            AnchorSide.Right => AnchorSide.Bottom,
            _ => side,
        };

        /// <summary>An inset with other sides in its <c>anchor()</c>.</summary>
        private static string WithSides(string inset, Func<AnchorSide, AnchorSide> other) =>
            AnchorFunction.Rewrite(inset, reference =>
            {
                string name = reference.Name is { Length: > 0 } given ? given + " " : "";
                string fallback = reference.Fallback is { } or ? ", " + or : "";
                return $"anchor({name}{other(reference.Side).ToString().ToLowerInvariant()}{fallback})";
            });
    }

    /// <summary>Works out where the styles of a box place it by its anchor.</summary>
    private sealed class AnchoredPlacing
    {
        private readonly CssBox _box;
        private readonly AnchorRegistry _registry;
        private readonly PointF _flow;
        private readonly CssBox _block;
        private readonly AnchorRect? _anchor;
        private readonly double _left, _top, _width, _height;

        // Whether what goes over the end of the block can be scrolled to, and where that ends: a box has to fit into it.
        private readonly bool _isScrolled;
        private double _right, _bottom;

        /// <param name="flow">Where the layout has had the box until now.</param>
        public AnchoredPlacing(CssBox box, AnchorRegistry registry, PointF flow)
        {
            (_box, _registry, _flow) = (box, registry, flow);
            _block = box.AnchoringBlock;
            _anchor = RectOf(null);
            box.GetAbsoluteContainingBlockPaddingBox(_block, out _left, out _top, out _width, out _height);
            (_right, _bottom) = (_left + _width, _top + _height);

            _isScrolled = _block.ParentBox is null || _block.IsNestedViewportRoot || _block.IsScrollContainer;
            if (_isScrolled && box.Position != CssConstants.Fixed)
            {
                foreach (var content in _block.Boxes)
                    AddContent(content);
            }
        }

        private void AddContent(CssBox content)
        {
            if (ReferenceEquals(content, _box) || content.Position == CssConstants.Fixed || content.Display == CssConstants.None)
                return;

            (_right, _bottom) = (Math.Max(_right, content.Bounds.Right), Math.Max(_bottom, content.Bounds.Bottom));
            if (content.HasOverflow("hidden", "scroll", "auto", "clip"))
                return;

            foreach (var child in content.Boxes)
                AddContent(child);
        }

        /// <summary>The style that the box has itself.</summary>
        public AnchoredStyle OwnStyle => new()
        {
            IsOwn = true,
            Area = _box.PositionArea != "none" ? PositionAreaValue.Parse(_box.PositionArea) : null,
            Insets = new(_box.Top, _box.Right, _box.Bottom, _box.Left),
            Margins = new(
                _box.IsSpecifiedMarginTopAuto ? null : _box.StretchMarginTop,
                _box.IsSpecifiedMarginRightAuto ? null : _box.StretchMarginRight,
                _box.IsSpecifiedMarginBottomAuto ? null : _box.StretchMarginBottom,
                _box.IsSpecifiedMarginLeftAuto ? null : _box.StretchMarginLeft),
            Width = _box.Width,
            Height = _box.Height,
            CentredAcross = IsAnchorCenter(_box.JustifySelf),
            CentredDown = IsAnchorCenter(_box.AlignSelf),
        };

        /// <summary>
        /// The style with one of the fallbacks: a <c>position-area</c>, or an <c>@position-try</c> rule and what flips the
        /// style. Null if there is no such rule.
        /// </summary>
        public AnchoredStyle? WithFallback(AnchoredStyle style, string fallback)
        {
            style = style with { IsOwn = false };
            var words = fallback.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var tactics = words.Where(static word => word.StartsWith("flip-", StringComparison.OrdinalIgnoreCase)).ToArray();
            string? name = words.FirstOrDefault(static word => word.StartsWith("--", StringComparison.Ordinal));
            if (name is null && tactics.Length == 0)
                return words.Length == 0 ? null : style with { Area = PositionAreaValue.Parse(fallback) };

            if (name is not null)
            {
                if (NativeAnchorPlacement.PositionTryRules?.TryGetValue(name, out var rule) != true || rule!.ContainsKey("position-anchor"))
                    return null;
                style = WithRule(style, rule);
            }

            foreach (string tactic in tactics)
                style = style.Flipped(tactic, IsVerticalWritingMode(_block.WritingMode));
            return style;
        }

        private AnchoredStyle WithRule(AnchoredStyle style, IReadOnlyDictionary<string, string> rule)
        {
            var insets = SidesIn(rule, "inset");
            var margins = SidesIn(rule, "margin").Select(margin =>
                margin is null ? null : (double?)(IsAutoLength(margin) ? double.NaN : _box.ParseUsedLength(margin, _width)));
            rule.TryGetValue("place-self", out string? both);
            string? alignment = rule.GetValueOrDefault("align-self") ?? both, justification = rule.GetValueOrDefault("justify-self") ?? both;
            return style with
            {
                Area = !rule.TryGetValue("position-area", out string? area) ? style.Area
                    : area == "none" ? null : PositionAreaValue.Parse(area),
                Insets = new(
                    insets.Top ?? style.Insets.Top, insets.Right ?? style.Insets.Right,
                    insets.Bottom ?? style.Insets.Bottom, insets.Left ?? style.Insets.Left),
                Margins = new(
                    Margin(margins.Top, style.Margins.Top), Margin(margins.Right, style.Margins.Right),
                    Margin(margins.Bottom, style.Margins.Bottom), Margin(margins.Left, style.Margins.Left)),
                Width = rule.GetValueOrDefault("width") ?? style.Width,
                Height = rule.GetValueOrDefault("height") ?? style.Height,
                CentredAcross = justification is null ? style.CentredAcross : IsAnchorCenter(justification),
                CentredDown = alignment is null ? style.CentredDown : IsAnchorCenter(alignment),
            };

            static double? Margin(double? inRule, double? own) => inRule is null ? own : double.IsNaN(inRule.Value) ? null : inRule;
        }

        /// <summary>What a rule says of the sides of <c>inset</c> or <c>margin</c>, by their longhands first, or null for nothing.</summary>
        private static Sides<string?> SidesIn(IReadOnlyDictionary<string, string> rule, string property)
        {
            var (blockStart, blockEnd) = Pair("block");
            var (inlineStart, inlineEnd) = Pair("inline");
            var all = rule.TryGetValue(property, out string? value) && CssUtils.SplitShorthandComponents(value) is { Count: > 0 } parts
                ? CssBoxShorthand.SelectTrbl(parts)
                : default;
            return new(
                Longhand("top", "block-start") ?? blockStart ?? all.Top,
                Longhand("right", "inline-end") ?? inlineEnd ?? all.Right,
                Longhand("bottom", "block-end") ?? blockEnd ?? all.Bottom,
                Longhand("left", "inline-start") ?? inlineStart ?? all.Left);

            string? Longhand(string side, string logical) =>
                rule.GetValueOrDefault(property == "inset" ? side : $"{property}-{side}") ?? rule.GetValueOrDefault($"{property}-{logical}");

            (string? Start, string? End) Pair(string axis) =>
                rule.TryGetValue($"{property}-{axis}", out string? pair) && CssUtils.SplitShorthandComponents(pair) is { Count: > 0 } two
                    ? (two[0], two[^1])
                    : default;
        }

        /// <summary>
        /// Where <paramref name="style"/> places the box, and how large it is there. The place is null if that is another size
        /// than a box with content is laid out with: that would have to be laid out once more.
        /// </summary>
        public (AnchoredPlace? Place, SizeF Size) PlaceOf(AnchoredStyle style)
        {
            var (width, height) = (LengthOf(style, vertical: false), LengthOf(style, vertical: true));
            if (_box.HasContent && (Math.Abs(width - _box.Size.Width) > 0.5 || Math.Abs(height - _box.Size.Height) > 0.5))
                return default;

            var across = AxisOf(style, vertical: false, ref width);
            var down = AxisOf(style, vertical: true, ref height);
            return (new AnchoredPlace(across, down), new SizeF((float)width, (float)height));
        }

        private double LengthOf(AnchoredStyle style, bool vertical)
        {
            string? length = vertical ? style.Height : style.Width;
            if (length == (vertical ? _box.Height : _box.Width) || ParseSizeComponent(length).explicitPx is null)
                return vertical ? _box.Size.Height : _box.Size.Width;

            return vertical
                ? _box.ResolveSpecifiedHeightToBorderBox(_box.ParseUsedLength(length, _height))
                : _box.ResolveSpecifiedWidthToBorderBox(_box.ParseUsedLength(length, _width));
        }

        private AnchoredAxis AxisOf(AnchoredStyle style, bool vertical, ref double length)
        {
            var (blockStart, blockEnd, scrolledEnd) = vertical ? (_top, _top + _height, _bottom) : (_left, _left + _width, _right);
            var (insetStart, insetEnd) = vertical ? (style.Insets.Top, style.Insets.Bottom) : (style.Insets.Left, style.Insets.Right);
            var (marginStart, marginEnd) = vertical ? (style.Margins.Top, style.Margins.Bottom) : (style.Margins.Left, style.Margins.Right);
            double margin = marginStart ?? 0, margins = margin + (marginEnd ?? 0);

            if (style.Area is { } area && _anchor is { } anchor)
            {
                var (anchorStart, anchorEnd) = vertical ? (anchor.Top, anchor.Bottom) : (anchor.Left, anchor.Right);
                var cell = PositionAreaGrid.ComputeCell(_left, _top, _width, _height, anchor.Left, anchor.Top, anchor.Right, anchor.Bottom, area);
                double size = vertical ? cell.Height : cell.Width;
                return new AxisInArea(
                    length + margins, margin, vertical ? area.Block : area.Inline, anchorStart, anchorEnd, blockStart, scrolledEnd,
                    IsAutoLength(insetStart) ? null : _box.ParseUsedLength(insetStart, size),
                    IsAutoLength(insetEnd) ? null : _box.ParseUsedLength(insetEnd, size), _isScrolled);
            }

            var start = InsetOf(insetStart, vertical ? AnchorInsetProperty.Top : AnchorInsetProperty.Left);
            var end = InsetOf(insetEnd, vertical ? AnchorInsetProperty.Bottom : AnchorInsetProperty.Right);
            var from = new AnchoredEdge(blockStart + (start?.Length ?? 0), start?.IsAnchored == true);
            var to = end is { } atEnd ? new AnchoredEdge(blockEnd - atEnd.Length, atEnd.IsAnchored) : new AnchoredEdge(scrolledEnd);

            if ((vertical ? style.CentredDown : style.CentredAcross) && _anchor is { } middle)
            {
                return new AxisByInsets(length + margins, margin, from, to, AnchoredAlignment.Anchor,
                    vertical ? (middle.Top + middle.Bottom) / 2 : (middle.Left + middle.Right) / 2);
            }

            // Between two insets a box without a size of its own is as long as there is room.
            if (start is not null && end is not null && !_box.HasContent && IsAutoLength(vertical ? style.Height : style.Width))
                length = Math.Max(0, to.At - from.At - margins);

            // With neither it is where the flow has it, and without any from an anchor it is where its own insets have it.
            // The layout has put it there, as far as that is the style that it has laid out.
            bool isLaidOut = style.IsOwn && !_box.HasAnchoredInset
                || start is null && end is null && IsAutoLength(vertical ? _box.Top : _box.Left) && IsAutoLength(vertical ? _box.Bottom : _box.Right);
            if (isLaidOut)
                from = new AnchoredEdge((vertical ? _flow.Y : _flow.X) - margin);

            var aligned = isLaidOut ? AnchoredAlignment.Start
                : start is null && end is not null ? AnchoredAlignment.End
                : start is not null && end is not null && marginStart is null && marginEnd is null ? AnchoredAlignment.Middle
                : AnchoredAlignment.Start;
            return new AxisByInsets(length + margins, margin, from, to, aligned);
        }

        /// <summary>How far an inset keeps the box from its side of the block, and whether that goes along with the anchor. Null for <c>auto</c>.</summary>
        private (double Length, bool IsAnchored)? InsetOf(string? inset, AnchorInsetProperty side)
        {
            if (IsAutoLength(inset))
                return null;

            bool across = side is AnchorInsetProperty.Left or AnchorInsetProperty.Right;
            string length = AnchorFunction.Rewrite(inset!, reference =>
            {
                if (RectOf(reference.Name) is not { } anchor)
                    return reference.Fallback ?? "0px";

                double at = AnchorGeometry.ResolveEdge(
                    anchor.Left - _left, anchor.Top - _top, anchor.Right - _left, anchor.Bottom - _top,
                    reference.Side, 0, 0, side, _width, _height);
                return (at / _box.EffectiveZoom).ToString(CultureInfo.InvariantCulture) + "px";
            });

            double used = _box.ParseUsedLength(length, across ? _width : _height);
            return double.IsNaN(used) ? null : (used, _box.RefersToAnchor(_registry, inset));
        }

        // Where it is by now: it can be in a menu that its own anchor has placed before.
        private AnchorRect? RectOf(string? name)
        {
            if (_box.FindAnchor(_registry, name) is not { } anchor)
                return null;

            var at = anchor.BorderBox;
            if (!_box.GoesAlongWith(anchor, _registry))
                at.Location += anchor.ScrolledWithout(_box);
            return new AnchorRect(at.X, at.Y, at.Width, at.Height);
        }
    }
}
