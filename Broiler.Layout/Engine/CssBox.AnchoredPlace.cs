using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

partial class CssBox
{
    /// <summary>
    /// The attribute by which a host says which way of placing a box is in use: 0 for its own style, 1 for the first of its
    /// fallbacks, and so on. It is kept as long as the box fits there.
    /// </summary>
    internal const string PositionOptionAttr = "data-broiler-position-option";

    /// <summary>
    /// Where its anchors have this box, on the page or in the window of that, when one of them has a say in it. It is null for
    /// a box that is where the window or another box has it, and for one in a frame.
    /// </summary>
    internal AnchoredPlace? Anchored { get; private set; }

    /// <summary>Whether this box is fixed in the window of the page, and not in a frame or in a transformed box around it.</summary>
    private bool IsFixedInWindow =>
        Position == CssConstants.Fixed && FindContainerByAnchor() is { ParentBox: null, IsNestedViewportRoot: false };

    /// <summary>
    /// The box that contains this one, which is absolutely positioned or fixed. A fixed one is contained by the page or the
    /// frame that it is in, whose window it is fixed in, or by a transformed box around it.
    /// </summary>
    private CssBox FindContainerByAnchor()
    {
        if (Position != CssConstants.Fixed || IsTopLayerBox)
            return FindPositionedContainingBlock();

        var box = this;
        while (box.ParentBox is { } parent)
        {
            box = parent;
            if (box.IsNestedViewportRoot || (!box.IsNonAtomicInline && box.EstablishesNonPositionAbsPosContainingBlock()))
                break;
        }

        return box;
    }

    /// <summary>
    /// Where anchors place a box: next to them, inside of what contains it (CSS Anchor Positioning 1). The layout asks for the
    /// place on a page that is not scrolled, and whoever draws the page for the one wherever the window is then.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The box is not just taken along with its anchor.</b> Chromium places it anew wherever the page is scrolled to, measured:
    /// a menu beside a button is kept inside of the window as that comes to its edge, and is in the middle of the button again
    /// further on. So all of it goes by where the window is.
    /// </para>
    /// <para>
    /// <b>One that is on the page goes with that</b>, and is taken along by its anchor when that goes another way: the menu of a
    /// button in a header that sticks. It is placed anew only when it changes sides, and has all of the page for room
    /// (<see cref="GetContainerByAnchor"/>). An anchor that is fixed in the window does not take it along (all measured).
    /// </para>
    /// <para>
    /// <b>One of the <c>position-try-fallbacks</c> is used until the box does not fit there any more.</b> Then the first one that
    /// it does fit in is, with its own style before all of them, and if there is none it stays as it is.
    /// </para>
    /// <para>
    /// <b>One that fits nowhere is moved back into what contains it</b>, as far as its start is still in there. Only where that
    /// can be scrolled on does it stick out at the end: next to a button at the bottom of the window, on a page that goes on.
    /// </para>
    /// <para>
    /// <b>It is as large as it was laid out</b>, for all of its content would have to be laid out again otherwise. So a menu that
    /// a fallback gives another size, or that reaches down to the end of the window, gets that with the next layout only.
    /// </para>
    /// </remarks>
    internal sealed class AnchoredPlace
    {
        /// <summary>Lengths in Chromium are multiples of 1/64 of a pixel. What sticks out by less than that does not.</summary>
        private const double Least = 1.0 / 64;

        /// <summary>How far something goes on that has no end: as far as a length in Chromium can.</summary>
        private const double Endless = 1 << 25;

        private const string AnchorCenter = "anchor-center";

        private readonly CssBox _box;
        private readonly AnchorRegistry _anchors;
        private readonly CssBox _container;
        private readonly Frame _laidOutIn;
        private readonly PointF _laidOutAt;
        private readonly List<PositionOption> _options = [default];
        private (double Left, double Top, double Width, double Height)? _laidOut;

        // For a box on the page, how far its anchor had gone when it changed sides last.
        private SizeF? _anchorWas;

        /// <summary>What contains the box, and how far its anchor has gone in that from where it was laid out.</summary>
        private readonly record struct Frame(AnchoredContainer Container, SizeF Moved = default)
        {
            /// <summary>Where the container is on an axis.</summary>
            public Stretch On(bool vertical) => vertical
                ? new Stretch(Container.Top, Container.Top + Container.Height)
                : new Stretch(Container.Left, Container.Left + Container.Width);

            /// <summary>What a box that does not fit is moved back into: the container with the anchor, or the grid that the container is a part of.</summary>
            public Stretch LimitsOn(bool vertical, Stretch grid) => Container.Grid is not { } around ? grid : vertical
                ? new Stretch(Math.Min(grid.Start, around.Top), Math.Max(grid.End, around.Top + around.Height))
                : new Stretch(Math.Min(grid.Start, around.Left), Math.Max(grid.End, around.Left + around.Width));
        }

        /// <summary>A stretch of an axis, from the left or from the top.</summary>
        private readonly record struct Stretch(double Start, double End)
        {
            public double Length => End - Start;
        }

        public AnchoredPlace(CssBox box, AnchorRegistry anchors)
        {
            _box = box;
            _anchors = anchors;
            _container = box.FindContainerByAnchor();
            _laidOutAt = box.Location;
            IsInWindow = box.IsFixedInWindow;
            Anchor = Find(box.PositionAnchor);
            _laidOutIn = new Frame(box.GetContainerByAnchor(_container, Anchor is not null));
            foreach (string fallback in PositionTryRule.ParseFallbackList(box.PositionTryFallbackList() ?? string.Empty))
            {
                if (PositionOption.Parse(fallback, NativeAnchorPlacement.PositionTryRules) is { } option)
                    _options.Add(option);
            }

            if (int.TryParse(box.GetAttribute(PositionOptionAttr), NumberStyles.None, CultureInfo.InvariantCulture, out int inUse) && inUse < _options.Count)
                OptionInUse = inUse;
        }

        /// <summary>Whether the box is fixed in the window. If not it is on the page, and goes with that.</summary>
        public bool IsInWindow { get; }

        /// <summary>The box that this one goes with, which its <c>position-anchor</c> names, if there is one.</summary>
        public CssBox? Anchor { get; }

        /// <summary>
        /// Whether an anchor has any say in where the box is, or one of several ways is to be chosen. If not, it is where its
        /// insets have it.
        /// </summary>
        public bool HasSay => HasOptions || HasArea(default) || GoesByAnchor(default, vertical: false) || GoesByAnchor(default, vertical: true);

        /// <summary>
        /// Whether the box is not to be shown while its anchor is out of sight, in a box that scrolls that and not the box itself
        /// (<see cref="ResolvePositionVisibility"/>).
        /// </summary>
        public bool HidesWithAnchor => _box.PositionVisibility is "normal" or "anchors-visible" && GoesByOwnAnchor;

        /// <summary>Whether that is its own, <see cref="Anchor"/>: another one can be meant by an <c>anchor()</c> with a name.</summary>
        public bool GoesByOwnAnchor
        {
            get
            {
                if (Anchor is null)
                    return false;

                var option = _options[OptionInUse];
                bool isUsed = HasArea(option) || AlignmentOf(option, vertical: false) == AnchorCenter || AlignmentOf(option, vertical: true) == AnchorCenter;
                for (int side = PositionOption.Top; side <= PositionOption.Left && !isUsed; side++)
                {
                    if (DeclaredInset(option, side) is { } value && InsetHasAnchor(value))
                        AnchorFunction.Rewrite(value, reference => { isUsed |= Find(reference.Name ?? _box.PositionAnchor) == Anchor; return "0px"; });
                }

                return isUsed;
            }
        }

        /// <summary>Whether there are several ways to place the box.</summary>
        public bool HasOptions => _options.Count > 1;

        /// <summary>The one in use: 0 for its own style, 1 for the first of its fallbacks, and so on.</summary>
        public int OptionInUse { get; private set; }

        /// <summary>What the rule declares for a property that the one in use names, or null.</summary>
        public string? Declared(string property) => _options[OptionInUse].Of(property, null);

        /// <summary>Where the box is laid out, on a page that is not scrolled, and how large.</summary>
        public RectangleF LaidOut
        {
            get
            {
                var (left, top, width, height) = _laidOut ??= PlaceIn(_laidOutIn, OptionIn(_laidOutIn));
                return new RectangleF((float)left, (float)top, (float)width, (float)height);
            }
        }

        /// <summary>
        /// Has the page scrolled, and the box placed another way if it does not fit any more. Chromium does this for each
        /// place that the page is drawn at (measured): a menu that has come out below its button, as there was no room above
        /// it, stays there when the page is scrolled back, for as long as there is room.
        /// </summary>
        /// <inheritdoc cref="MoveIn"/>
        public void ScrollTo(PointF window, SizeF anchorMoved)
        {
            // One that was on another side already is laid out there, but may only fit where the page is now.
            int option = OptionIn(FrameAt(window, anchorMoved));
            if (option != OptionInUse || (_anchorWas is null && HasOptions && !Fits(_laidOutIn, option)))
                _anchorWas = anchorMoved;
            OptionInUse = option;
        }

        /// <summary>How far the box goes from where it has been laid out, besides what takes along all that is around it.</summary>
        /// <param name="window">Where the corner of the window is on the page. This is for what is fixed in that.</param>
        /// <param name="anchorMoved">
        /// How far its anchor has gone from where that has been laid out: on the page, or, for a box that is on the page itself,
        /// besides what takes both of them along.
        /// </param>
        public SizeF MoveIn(PointF window, SizeF anchorMoved)
        {
            if (!IsInWindow && Anchor is null)
                return SizeF.Empty;

            // A box on the page has gone along with its anchor since it was placed.
            var frame = FrameAt(window, anchorMoved);
            int option = OptionIn(frame);
            var along = IsInWindow || option != OptionInUse ? default : anchorMoved - (_anchorWas ?? default);
            var (then, now) = (_laidOut ??= PlaceIn(_laidOutIn, OptionIn(_laidOutIn)), PlaceIn(frame with { Moved = anchorMoved - along }, option));
            return new SizeF(
                (float)(now.Left - then.Left) + (GoesByAnchor(_options[option], vertical: false) ? along.Width : 0),
                (float)(now.Top - then.Top) + (GoesByAnchor(_options[option], vertical: true) ? along.Height : 0));
        }

        private Frame FrameAt(PointF window, SizeF anchorMoved) => new(
            IsInWindow ? _laidOutIn.Container with { Left = window.X, Top = window.Y } : _laidOutIn.Container, anchorMoved);

        private int OptionIn(in Frame frame)
        {
            if (!HasOptions || Fits(frame, OptionInUse))
                return OptionInUse;

            for (int i = 0; i < _options.Count; i++)
            {
                if (Fits(frame, i))
                    return i;
            }

            return OptionInUse;
        }

        private bool Fits(in Frame frame, int option) =>
            OnAxis(frame, _options[option], vertical: false).Fits && OnAxis(frame, _options[option], vertical: true).Fits;

        private (double Left, double Top, double Width, double Height) PlaceIn(in Frame frame, int option)
        {
            var (across, down) = (OnAxis(frame, _options[option], vertical: false), OnAxis(frame, _options[option], vertical: true));
            return (across.Start, down.Start, across.Size, down.Size);
        }

        /// <summary>Where the border box starts on an axis, how large it is there, and whether it fits with its margins.</summary>
        private (double Start, double Size, bool Fits) OnAxis(in Frame frame, in PositionOption option, bool vertical)
        {
            var around = frame.On(vertical);
            var (first, last) = vertical ? (PositionOption.Top, PositionOption.Bottom) : (PositionOption.Left, PositionOption.Right);
            var anchor = Anchor is null ? null : StretchOf(Anchor, frame, vertical);

            // The grid of an area takes in both the anchor and what contains the box.
            PositionAreaSpan? span = null;
            var grid = around;
            if (anchor is { } middle && HasArea(option))
            {
                var area = PositionAreaValue.Parse(AreaOf(option)!);
                span = option.SpanFor(vertical ? area.Block : area.Inline, vertical);
                grid = new Stretch(Math.Min(around.Start, middle.Start), Math.Max(around.End, middle.End));
                around = span switch
                {
                    PositionAreaSpan.Start => new Stretch(grid.Start, middle.Start),
                    PositionAreaSpan.Center => middle,
                    PositionAreaSpan.End => new Stretch(middle.End, grid.End),
                    PositionAreaSpan.SpanStart => new Stretch(grid.Start, middle.End),
                    PositionAreaSpan.SpanEnd => new Stretch(middle.Start, grid.End),
                    _ => grid,
                };
            }

            double? fromFirst = InsetOf(frame, option, first, around), fromLast = InsetOf(frame, option, last, around);
            bool isBetweenInsets = fromFirst is not null && fromLast is not null;
            var room = new Stretch(around.Start + (fromFirst ?? 0), around.End - (fromLast ?? 0));
            string alignment = AlignmentOf(option, vertical);
            double before = MarginOf(option, first, frame.Container.Width), after = MarginOf(option, last, frame.Container.Width);
            double size = SizeOf(option, vertical, room.Length - before - after, isStretched: span is null && isBetweenInsets && alignment is "normal" or "stretch");
            double outer = before + size + after, free = room.Length - outer;
            bool fits = free > -Least;

            // In an area it is next to the anchor, or in the middle of it, unless its style says something else. One inset alone
            // has it at that side.
            bool isInArea = span is not null && (alignment != "normal" || fromFirst is null == fromLast is null);
            if (alignment == "normal" && isInArea)
            {
                alignment = span switch
                {
                    PositionAreaSpan.Start or PositionAreaSpan.SpanStart => "right",
                    PositionAreaSpan.Center => "center",
                    PositionAreaSpan.SpanAll => AnchorCenter,
                    _ => "left",
                };
            }

            // Where it goes when it does not fit.
            bool startIsLow = StartIsLow(vertical);
            var limits = frame.LimitsOn(vertical, grid);
            if (vertical ? frame.Container.GoesOnBelow : frame.Container.GoesOnAcross)
                limits = startIsLow ? limits with { End = limits.End + Endless } : limits with { Start = limits.Start - Endless };

            double start;
            if (alignment == AnchorCenter && (isInArea || anchor is not null || isBetweenInsets))
            {
                // Without an anchor it is in the middle of its insets.
                var center = anchor ?? room;
                double centered = (center.Start + center.End - outer) / 2;
                start = fits
                    ? Math.Clamp(centered, room.Start, Math.Max(room.Start, room.End - outer))
                    : Math.Max(limits.Start, Math.Min(centered, limits.End - outer));
            }
            else if (isInArea)
            {
                start = Aligned();
            }
            else if (isBetweenInsets && (IsAutoMargin(option, first) != IsAutoMargin(option, last) || (fits && IsAutoMargin(option, first))))
            {
                // Auto margins take up what is left between two insets. A single one can be less than nothing, and so it always fits.
                start = room.Start + (!IsAutoMargin(option, first) ? 0 : IsAutoMargin(option, last) ? free / 2 : free);
                fits = true;
            }
            else if (isBetweenInsets && alignment is not ("normal" or AnchorCenter))
            {
                start = Aligned();
            }
            else if (fromFirst is not null)
            {
                start = room.Start;
            }
            else if (fromLast is not null)
            {
                start = room.End - outer;
            }
            else
            {
                // With no inset it stays where it would be without this.
                double inContainer = (vertical ? _laidOutAt.Y : _laidOutAt.X) - _laidOutIn.On(vertical).Start;
                return (around.Start + inContainer, size, fits);
            }

            return (start + before, size, fits);

            double Aligned() => room.Start + ResolveAbsposSelfAlignment(
                alignment, room.Start, room.Length, limits.Start, limits.Length, outer,
                isRtl: !startIsLow, startIsLow, selfStartIsHigh: !vertical && _box.StartsAtRight);
        }

        /// <summary>
        /// By what the box is aligned on an axis, <c>normal</c> when its style does not say: <c>justify-self</c> along the lines
        /// of what contains it, and <c>align-self</c> across them.
        /// </summary>
        private string AlignmentOf(in PositionOption option, bool vertical)
        {
            bool isAlongLines = vertical == IsVerticalWritingMode(_container.WritingMode);
            string? value = option.Of(isAlongLines ? "justify-self" : "align-self", isAlongLines ? _box.JustifySelf : _box.AlignSelf);
            value = value?.Trim().ToLowerInvariant() is { Length: > 0 } and not "auto" ? value.Trim().ToLowerInvariant() : "normal";
            return !(vertical ? option.FlipsDown : option.FlipsAcross) ? value
                : value.Contains("start", StringComparison.Ordinal) ? value.Replace("start", "end")
                : value.Contains("end", StringComparison.Ordinal) ? value.Replace("end", "start")
                : value.Contains("left", StringComparison.Ordinal) ? value.Replace("left", "right")
                : value.Replace("right", "left");
        }

        /// <summary>Whether what contains the box starts on the left, or at the top.</summary>
        private bool StartIsLow(bool vertical) => vertical == IsVerticalWritingMode(_container.WritingMode)
            ? _container.Direction != "rtl"
            : vertical || _container.WritingMode is not ("vertical-rl" or "sideways-rl");

        /// <summary>An inset, counted from <paramref name="around"/>, or null for <c>auto</c>.</summary>
        private double? InsetOf(in Frame frame, in PositionOption option, int side, Stretch around)
        {
            if (DeclaredInset(option, side) is not { } value)
                return null;

            if (InsetHasAnchor(value))
            {
                // What an anchor() comes to is in the pixels of the layout already.
                double zoom = NativeZoom.Enabled ? _box.EffectiveZoom : 1;
                var (at, chosen, vertical) = (frame, option, side % 2 == 0);
                value = AnchorFunction.Rewrite(value, reference =>
                {
                    if (Find(reference.Name ?? _box.PositionAnchor) is not { } anchor || StretchOf(anchor, at, vertical: false) is not { } across || StretchOf(anchor, at, vertical: true) is not { } down)
                        return reference.Fallback ?? "0px";

                    var along = vertical ? down : across;
                    double edge = chosen.SideFor(reference.Side, vertical) switch
                    {
                        AnchorSide.Top => down.Start,
                        AnchorSide.Bottom => down.End,
                        AnchorSide.Left => across.Start,
                        AnchorSide.Right => across.End,
                        AnchorSide.Start => along.Start,
                        AnchorSide.End => along.End,
                        _ => (along.Start + along.End) / 2,
                    };
                    return ((side is PositionOption.Top or PositionOption.Left ? edge - around.Start : around.End - edge) / zoom).ToString(CultureInfo.InvariantCulture) + "px";
                });
            }

            return _box.ParseUsedLength(value, around.Length);
        }

        private string? DeclaredInset(in PositionOption option, int side)
        {
            int own = option.SideFor(side);
            string? value = option.OfSide("inset", own, own switch
            {
                PositionOption.Top => _box.Top,
                PositionOption.Right => _box.Right,
                PositionOption.Bottom => _box.Bottom,
                _ => _box.Left,
            })?.Trim();
            return string.IsNullOrEmpty(value) || value.Equals(CssConstants.Auto, StringComparison.OrdinalIgnoreCase) ? null : value;
        }

        /// <summary>A margin of the box, which is 0 for an <c>auto</c> one.</summary>
        private double MarginOf(in PositionOption option, int side, double width)
        {
            if (IsAutoMargin(option, side))
                return 0;

            int own = option.SideFor(side);
            return option.OfSide("margin", own, null) is { } declared ? _box.ParseUsedLength(declared, width) : own switch
            {
                PositionOption.Top => _box.ActualMarginTop,
                PositionOption.Right => _box.ActualMarginRight,
                PositionOption.Bottom => _box.ActualMarginBottom,
                _ => _box.ActualMarginLeft,
            };
        }

        private bool IsAutoMargin(in PositionOption option, int side)
        {
            int own = option.SideFor(side);
            return option.OfSide("margin", own, null) is { } declared
                ? declared.Trim().Equals(CssConstants.Auto, StringComparison.OrdinalIgnoreCase)
                : own switch
                {
                    PositionOption.Top => _box.IsSpecifiedMarginTopAuto,
                    PositionOption.Right => _box.IsSpecifiedMarginRightAuto,
                    PositionOption.Bottom => _box.IsSpecifiedMarginBottomAuto,
                    _ => _box.IsSpecifiedMarginLeftAuto,
                };
        }

        /// <summary>
        /// How large the box is. That is as it was laid out when it has content, which would have to be laid out again. Without
        /// any it is as large as a fallback says, or as the insets leave room for.
        /// </summary>
        private double SizeOf(in PositionOption option, bool vertical, double room, bool isStretched)
        {
            double laidOut = vertical ? _box.Size.Height : _box.Size.Width;
            if (!_box.CanApplyNativeAnchorSize())
                return laidOut;

            if (option.Of(vertical ? "height" : "width", null) is { } declared && ParsePxOnly(declared) is { } size)
                return size;

            return isStretched && IsAutoLength(vertical ? _box.Height : _box.Width) ? Math.Max(0, room) : laidOut;
        }

        private string? AreaOf(in PositionOption option) => option.Area ?? option.Of("position-area", _box.PositionArea);

        private bool HasArea(in PositionOption option) => Anchor is not null && AreaOf(option) is { Length: > 0 } and not "none";

        /// <summary>Whether an anchor has a say in where the box is on an axis.</summary>
        private bool GoesByAnchor(in PositionOption option, bool vertical) => HasArea(option) || AlignmentOf(option, vertical) == AnchorCenter
            || InsetHasAnchor(DeclaredInset(option, vertical ? PositionOption.Top : PositionOption.Left))
            || InsetHasAnchor(DeclaredInset(option, vertical ? PositionOption.Bottom : PositionOption.Right));

        private bool ScrollsAsAnchor(CssBox other) => other == Anchor || (Anchor is not null && other.IsFixed == Anchor.IsFixed);

        /// <summary>
        /// Where an anchor is on an axis. One that does not go with the <c>position-anchor</c> counts for where it is on a page
        /// that is not scrolled, by what contains the box (measured).
        /// </summary>
        private Stretch? StretchOf(CssBox anchor, in Frame frame, bool vertical)
        {
            if (anchor.OwnBorderBox() is not { } box)
                return null;

            var moved = ScrollsAsAnchor(anchor) ? frame.Moved
                : new SizeF((float)(frame.Container.Left - _laidOutIn.Container.Left), (float)(frame.Container.Top - _laidOutIn.Container.Top));
            return vertical ? new Stretch(box.Top + moved.Height, box.Bottom + moved.Height) : new Stretch(box.Left + moved.Width, box.Right + moved.Width);
        }

        private CssBox? Find(string? name) => string.IsNullOrEmpty(name) || name is "auto" or "none" or "normal"
            ? null
            : _anchors.ResolveScope<CssBox>(_box.ScopedAnchorName(name), scope => scope is CssBox anchor && IsBoxDescendantOf(anchor, _container));
    }
}
