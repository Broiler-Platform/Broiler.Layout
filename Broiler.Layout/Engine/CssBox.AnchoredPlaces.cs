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
        if (!isAnchored && !(HasSizeByAnchor && HasContent) && fallbacks.Length == 0)
            return;

        // Those that the box cannot have are kept as null, so that a place is known by its number.
        var placing = new AnchoredPlacing(this, registry, flow);
        var own = placing.OwnStyle;
        AnchoredStyle?[] styles = [own, .. fallbacks.Select(fallback => placing.WithFallback(own, fallback))];
        var places = Array.ConvertAll(styles, style => style is null ? default : placing.PlaceOf(style));
        if (!isAnchored && fallbacks.Length == 0)
            return;

        AnchoredPlace ??= new(int.TryParse(GetAttribute(AnchoredPlaceAttr), NumberStyles.None, CultureInfo.InvariantCulture, out int last) ? last : null);
        int at = AnchoredPosition.Choose([.. places.Select(static p => p.Place)], placing.AnchorMoved, AnchoredPlace.Value, order);
        placing.LayOut(styles[at]!);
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
                new AxisByInsets(Size.Width, 0, default, default, new AnchoredEdge(Location.X, across), end),
                new AxisByInsets(Size.Height, 0, default, default, new AnchoredEdge(Location.Y, down), end))],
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

        /// <summary>
        /// How the box is aligned from left to right, or null for <c>normal</c>: its <c>justify-self</c>, or its <c>align-self</c>
        /// where lines run down.
        /// </summary>
        public string? AlignedAcross { get; init; }

        /// <summary>The same from top to bottom, by the other one of the two.</summary>
        public string? AlignedDown { get; init; }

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
            AlignedAcross = Opposite(AlignedAcross),
        };

        private AnchoredStyle MirroredDown => this with
        {
            Area = Area is { } area ? area with { Block = Opposite(area.Block) } : null,
            Insets = Insets.MirroredDown(static inset => WithSides(inset, Opposite)),
            Margins = Margins.MirroredDown(static margin => margin),
            AlignedDown = Opposite(AlignedDown),
        };

        private AnchoredStyle Turned => this with
        {
            Area = Area is { } area ? new PositionAreaValue(area.Inline, area.Block) : null,
            Insets = Insets.Turned.Select(static inset => WithSides(inset, AcrossForDown)),
            Margins = Margins.Turned,
            Width = Height,
            Height = Width,
            AlignedAcross = AlignedDown,
            AlignedDown = AlignedAcross,
        };

        /// <summary>An alignment to the other side: <c>safe self-end</c> for <c>safe self-start</c>.</summary>
        private static string? Opposite(string? alignment) => alignment switch
        {
            null => null,
            _ when alignment.Contains("start", StringComparison.Ordinal) => alignment.Replace("start", "end"),
            _ when alignment.Contains("end", StringComparison.Ordinal) => alignment.Replace("end", "start"),
            _ when alignment.Contains("left", StringComparison.Ordinal) => alignment.Replace("left", "right"),
            _ => alignment.Replace("right", "left"),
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
    private sealed partial class AnchoredPlacing
    {
        private readonly CssBox _box;
        private readonly AnchorRegistry _registry;
        private PointF _flow;
        private readonly CssBox _block;
        private readonly AnchorRect? _anchor;
        private readonly AnchoredBlock _across, _down;

        /// <summary>How far the anchor has gone, as seen from the box, on a page that is scrolled.</summary>
        public SizeF AnchorMoved { get; }

        /// <param name="flow">Where the layout has had the box until now.</param>
        public AnchoredPlacing(CssBox box, AnchorRegistry registry, PointF flow)
        {
            (_box, _registry, _flow) = (box, registry, flow);
            _block = box.AnchoringBlock;
            _anchor = RectOf(null);
            (_across, _down) = box.AnchoringBlockOnAxes(hasAnchor: _anchor is not null);
            if (box.FindAnchor(registry, null) is { } anchor)
                AnchorMoved = box.MovedByPage(anchor);
            if (box.HasContent)
                KnowTheFirstLayout();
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
            AlignedAcross = AlignmentOf(HasLinesDown ? _box.AlignSelf : _box.JustifySelf),
            AlignedDown = AlignmentOf(HasLinesDown ? _box.JustifySelf : _box.AlignSelf),
        };

        private bool HasLinesDown => IsVerticalWritingMode(_block.WritingMode);

        private static string? AlignmentOf(string? value) =>
            value?.Trim().ToLowerInvariant() is { } alignment and not ("" or "auto" or "normal") ? alignment : null;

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
                style = style.Flipped(tactic, HasLinesDown);
            return style;
        }

        private AnchoredStyle WithRule(AnchoredStyle style, IReadOnlyDictionary<string, string> declarations)
        {
            // With one of these words a rule takes back what the style says, and with revert-layer it says nothing.
            var rule = declarations.Where(static declaration => declaration.Value.Trim() != "revert-layer").ToDictionary(
                static declaration => declaration.Key,
                static declaration => declaration.Value.Trim() is not ("unset" or "initial" or "inherit" or "revert") ? declaration.Value
                    : declaration.Key == "position-area" ? "none"
                    : declaration.Key.StartsWith("margin", StringComparison.Ordinal) ? "0"
                    : CssConstants.Auto);
            var insets = SidesIn(rule, "inset");
            var margins = SidesIn(rule, "margin").Select(margin =>
                margin is null ? null : (double?)(IsAutoLength(margin) ? double.NaN : _box.ParseUsedLength(margin, _across.Length)));
            var (alignment, justification) = PlaceSelfIn(rule);
            alignment = rule.GetValueOrDefault("align-self") ?? alignment;
            justification = rule.GetValueOrDefault("justify-self") ?? justification;
            var (across, down) = HasLinesDown ? (alignment, justification) : (justification, alignment);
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
                AlignedAcross = across is null ? style.AlignedAcross : AlignmentOf(across),
                AlignedDown = down is null ? style.AlignedDown : AlignmentOf(down),
            };

            static double? Margin(double? inRule, double? own) => inRule is null ? own : double.IsNaN(inRule.Value) ? null : inRule;
        }

        /// <summary>The two values of a <c>place-self</c>, of which one alone is for both. Each can have two words: <c>safe end</c>.</summary>
        private static (string? Align, string? Justify) PlaceSelfIn(IReadOnlyDictionary<string, string> rule)
        {
            if (!rule.TryGetValue("place-self", out string? value) || value.Split(' ', StringSplitOptions.RemoveEmptyEntries) is not { Length: > 0 } words)
                return default;

            int first = words[0].ToLowerInvariant() is "safe" or "unsafe" or "first" or "last" ? 2 : 1;
            return words.Length <= first ? (value, value) : (string.Join(' ', words[..first]), string.Join(' ', words[first..]));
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
        /// Where <paramref name="style"/> places the box, and how large it is there, for which one with content is laid out so.
        /// The place is null if that cannot be.
        /// </summary>
        public (AnchoredPlace? Place, SizeF Size) PlaceOf(AnchoredStyle style)
        {
            bool isLaidOut = LayOut(style);
            double width = isLaidOut ? _box.Size.Width : LengthOf(style, vertical: false);
            double height = isLaidOut ? _box.Size.Height : LengthOf(style, vertical: true);
            if (!isLaidOut && _box.HasContent && (Math.Abs(width - _box.Size.Width) > 0.5 || Math.Abs(height - _box.Size.Height) > 0.5))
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
                ? _box.ResolveSpecifiedHeightToBorderBox(_box.ParseUsedLength(length, _down.Length))
                : _box.ResolveSpecifiedWidthToBorderBox(_box.ParseUsedLength(length, _across.Length));
        }

        private AnchoredAxis AxisOf(AnchoredStyle style, bool vertical, ref double length)
        {
            var block = vertical ? _down : _across;
            var self = new SelfAlignment(
                vertical ? style.AlignedDown : style.AlignedAcross,
                StartIsHigh: vertical == HasLinesDown ? _block.Direction == "rtl" : !vertical && _block.WritingMode is "vertical-rl" or "sideways-rl",
                OwnStartIsHigh: !vertical && _box.StartsAtRight);
            var (insetStart, insetEnd) = vertical ? (style.Insets.Top, style.Insets.Bottom) : (style.Insets.Left, style.Insets.Right);
            var (marginStart, marginEnd) = vertical ? (style.Margins.Top, style.Margins.Bottom) : (style.Margins.Left, style.Margins.Right);
            double margin = marginStart ?? 0, margins = margin + (marginEnd ?? 0);

            if (style.Area is { } area && _anchor is { } anchor)
            {
                var (anchorStart, anchorEnd) = vertical ? (anchor.Top, anchor.Bottom) : (anchor.Left, anchor.Right);
                var cell = CellOf(area, anchor);
                double size = vertical ? cell.Height : cell.Width;
                return new AxisInArea(
                    length + margins, margin, block, self, vertical ? area.Block : area.Inline, anchorStart, anchorEnd,
                    IsAutoLength(insetStart) ? null : _box.ParseUsedLength(insetStart, size),
                    IsAutoLength(insetEnd) ? null : _box.ParseUsedLength(insetEnd, size));
            }

            var start = InsetOf(insetStart, vertical ? AnchorInsetProperty.Top : AnchorInsetProperty.Left);
            var end = InsetOf(insetEnd, vertical ? AnchorInsetProperty.Bottom : AnchorInsetProperty.Right);
            var from = new AnchoredEdge(block.Start + (start?.Length ?? 0), start?.IsAnchored == true);
            var to = new AnchoredEdge(block.End - (end?.Length ?? 0), end?.IsAnchored == true);
            bool isBetween = start is not null && end is not null;

            // Without an anchor it is in the middle of its room.
            bool isCentred = self.Keyword == SelfAlignment.AnchorCenter;
            if (isCentred)
            {
                if (_anchor is { } middle)
                {
                    return new AxisByInsets(length + margins, margin, block, self, from, to, AnchoredAlignment.Self,
                        vertical ? (middle.Top + middle.Bottom) / 2 : (middle.Left + middle.Right) / 2);
                }

                self = self with { Keyword = "center" };
            }

            // Between two insets a box without a size of its own is as long as there is room, unless it is to be somewhere in that.
            if (isBetween && self.Keyword is null or "stretch" && !_box.HasContent && IsAutoLength(vertical ? style.Height : style.Width))
                length = LengthIn(RoomOf(style, vertical), marginStart, marginEnd)!.Value;

            // With neither it is where the flow has it, and without any from an anchor it is where its own insets have it.
            // The layout has put it there, as far as that is the style that it has laid out, and one that it knows. One that is
            // aligned between two insets need not fit there.
            bool isLaidOut = style.IsOwn && !_box.HasAnchoredInset && !isCentred && !(isBetween && !self.IsNormal)
                || start is null && end is null && IsAutoLength(vertical ? _box.Top : _box.Left) && IsAutoLength(vertical ? _box.Bottom : _box.Right);
            if (isLaidOut)
                from = new AnchoredEdge((vertical ? _flow.Y : _flow.X) - margin);

            // Margins that are auto take up what is left between two insets. After them the alignment counts.
            var at = isLaidOut || end is null ? AnchoredAlignment.Start
                : start is null ? AnchoredAlignment.End
                : (marginStart, marginEnd) switch
                {
                    (null, null) => AnchoredAlignment.Middle,
                    (null, _) => AnchoredAlignment.End,
                    (_, null) => AnchoredAlignment.Start,
                    _ => self.IsNormal ? AnchoredAlignment.Start : AnchoredAlignment.Self,
                };
            return new AxisByInsets(length + margins, margin, block, self, from, to, at,
                HasOneAutoMargin: !isLaidOut && isBetween && marginStart is null != marginEnd is null);
        }

        private PositionAreaCell CellOf(PositionAreaValue area, AnchorRect anchor) => PositionAreaGrid.ComputeCell(
            _across.Start, _down.Start, _across.Length, _down.Length, anchor.Left, anchor.Top, anchor.Right, anchor.Bottom, area);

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
                    anchor.Left - _across.Start, anchor.Top - _down.Start, anchor.Right - _across.Start, anchor.Bottom - _down.Start,
                    reference.Side, 0, 0, side, _across.Length, _down.Length);
                return (at / _box.EffectiveZoom).ToString(CultureInfo.InvariantCulture) + "px";
            });

            double used = _box.ParseUsedLength(length, across ? _across.Length : _down.Length);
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
