using System;
using System.Globalization;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// How large a box with something in it is where an anchor has a say in that: between two insets of which one is an
/// <c>anchor()</c>, in a <c>position-area</c>, or with an <c>anchor-size()</c>.
/// </summary>
/// <remarks>
/// <para>
/// The layout comes before the anchors have their places, so it knows none. An <c>anchor()</c> is an inset of nothing to it, an
/// <c>anchor-size()</c> a length of nothing, and what contains a box is all that its area is of. So a menu with
/// <c>left: anchor(left); right: anchor(right)</c> was as wide as the window, the text of one next to its button did not break
/// where the window ends, and with <c>width: anchor-size(width)</c> it did after each word.
/// </para>
/// <para>
/// Once the anchors are known, such a box is laid out again, with all that is in it, as one is that has these insets and
/// lengths in pixels. Most need no other layout: one that is as wide as what is in it, and has the room for that, has the
/// size already.
/// </para>
/// </remarks>
internal partial class CssBox
{
    /// <summary>Whether one of the sizes and their limits has an <c>anchor-size()</c>.</summary>
    private bool HasSizeByAnchor =>
        HasAnchorSize(SpecifiedWidth) || HasAnchorSize(SpecifiedHeight)
        || HasAnchorSize(SpecifiedMinWidth) || HasAnchorSize(SpecifiedMaxWidth)
        || HasAnchorSize(SpecifiedMinHeight) || HasAnchorSize(SpecifiedMaxHeight);

    private sealed partial class AnchoredPlacing
    {
        /// <summary>From where to where an area or insets let the box go on an axis, with its margins.</summary>
        /// <param name="IsFilled">Whether it goes all the way there when it has no size of its own.</param>
        /// <param name="IsByAnchor">Whether an anchor has a say in that.</param>
        /// <param name="Whole">What a percentage is of, if that is an area.</param>
        private readonly record struct Room(double From, double To, bool IsFilled, bool IsByAnchor, double? Whole);

        /// <summary>What the layout is told of a style: the insets, the sizes and their limits, in pixels where it does not know an anchor.</summary>
        private readonly record struct Told(
            (string Left, string Top, string Right, string Bottom) Insets, string? Width, string? Height,
            (string MinWidth, string MaxWidth, string MinHeight, string MaxHeight) Limits);

        // Of the last layout of the box: what it was told, how much room it had across the page, without the margins, and
        // whether it was made as tall as its room.
        private Told _told;
        private double _roomAcross;
        private bool _isFilledDown;

        private void KnowTheFirstLayout()
        {
            _told = new(_box.WrittenInsets, _box.Width, _box.Height, _box.WrittenLimits);
            _roomAcross = GoesByRoom(_box.Width) ? _box.RoomForPositionedBox() : _box.Size.Width;
            _isFilledDown = GoesByRoom(_box.Height) && !IsAutoLength(_box.Top) && !IsAutoLength(_box.Bottom)
                && AlignmentOf(HasLinesDown ? _box.JustifySelf : _box.AlignSelf) is null or "stretch";
        }

        /// <summary>
        /// Has a box with content laid out as <paramref name="style"/> has it, unless it is by now. False for one without any, or
        /// that is not displayed.
        /// </summary>
        public bool LayOut(AnchoredStyle style)
        {
            if (!_box.HasContent || _box.Display == CssConstants.None)
                return false;

            var (across, down) = (RoomOf(style, vertical: false), RoomOf(style, vertical: true));
            var (told, length) = (WhatToTell(style, across, down), LengthIn(across, style.Margins.Left, style.Margins.Right));
            if (told == _told || IsLaidOutIn())
                return true;

            if (_box.LayoutEnvironment is not { } environment)
                return false;

            var (insets, sizes, limits) = (_box.WrittenInsets, _box.StatedSizes, _box.WrittenLimits);
            try
            {
                _box.WrittenInsets = told.Insets;
                _box.WrittenLimits = told.Limits;
                _box.StateWidth(told.Width ?? CssConstants.Auto);
                _box.StateHeight(told.Height ?? CssConstants.Auto);
                _box.PerformLayout(environment);
            }
            finally
            {
                (_box.WrittenInsets, _box.StatedSizes, _box.WrittenLimits) = (insets, sizes, limits);
            }

            // What is in it has been scrolled, and stuck to its edges, before.
            RunScrollSimulation(_box);
            RunStickyPositioning(_box);

            _flow = _box.Location;
            _told = told;
            _roomAcross = GoesByRoom(told.Width) && length is { } room ? room : _box.Size.Width;
            _isFilledDown = down is { IsFilled: true } && GoesByRoom(told.Height);
            return true;

            bool IsLaidOutIn()
            {
                double width = _box.Size.Width;
                bool hasWidth = !GoesByRoom(told.Width) || length is not { } room ? told.Width == _told.Width
                    : across!.Value.IsFilled ? Math.Abs(width - room) < 0.5
                    : width < room + 0.5 && width < _roomAcross - 0.5;
                bool hasHeight = !GoesByRoom(told.Height) ? told.Height == _told.Height
                    : down is { IsFilled: true } ? Math.Abs(_box.Size.Height - LengthIn(down, style.Margins.Top, style.Margins.Bottom)!.Value) < 0.5
                    : GoesByRoom(_told.Height) && !_isFilledDown;
                return hasWidth && hasHeight && told.Limits == _told.Limits;
            }
        }

        /// <summary>Whether a box with this size is as large as what is in it, or as its room.</summary>
        private static bool GoesByRoom(string? size) => IsAutoLength(size) || size == "fit-content";

        private static double? LengthIn(Room? room, double? marginStart, double? marginEnd) =>
            room is { } given ? Math.Max(0, given.To - given.From - (marginStart ?? 0) - (marginEnd ?? 0)) : null;

        private Room? RoomOf(AnchoredStyle style, bool vertical)
        {
            var (insetStart, insetEnd) = vertical ? (style.Insets.Top, style.Insets.Bottom) : (style.Insets.Left, style.Insets.Right);
            string? alignment = vertical ? style.AlignedDown : style.AlignedAcross;
            double moved = vertical ? AnchorMoved.Height : AnchorMoved.Width;
            if (style.Area is { } area && _anchor is { } anchor)
            {
                var cell = CellOf(area, new AnchorRect(anchor.Left + AnchorMoved.Width, anchor.Top + AnchorMoved.Height, anchor.Width, anchor.Height));
                var (from, whole) = vertical ? (cell.Top, cell.Height) : (cell.Left, cell.Width);
                return new(from + InsetIn(insetStart), from + whole - InsetIn(insetEnd), IsFilled: alignment == "stretch", IsByAnchor: true, whole);

                double InsetIn(string? inset) => IsAutoLength(inset) ? 0 : _box.ParseUsedLength(inset, whole);
            }

            var start = InsetOf(insetStart, vertical ? AnchorInsetProperty.Top : AnchorInsetProperty.Left);
            var end = InsetOf(insetEnd, vertical ? AnchorInsetProperty.Bottom : AnchorInsetProperty.Right);
            if (start is null && end is null)
                return null;

            var block = vertical ? _down : _across;
            return new(
                block.Start + (start?.Length ?? 0) + (start?.IsAnchored == true ? moved : 0),
                block.End - (end?.Length ?? 0) + (end?.IsAnchored == true ? moved : 0),
                IsFilled: start is not null && end is not null && alignment is null or "stretch",
                IsByAnchor: InsetHasAnchor(insetStart) || InsetHasAnchor(insetEnd), null);
        }

        private Told WhatToTell(AnchoredStyle style, Room? across, Room? down)
        {
            _box.GetAbsoluteContainingBlockPaddingBox(_block, out double left, out double top, out double width, out double height);
            var insets = (Left: style.Insets.Left ?? CssConstants.Auto, Top: style.Insets.Top ?? CssConstants.Auto,
                Right: style.Insets.Right ?? CssConstants.Auto, Bottom: style.Insets.Bottom ?? CssConstants.Auto);

            // One inset that leaves the box its room is enough, if it does not fill that: where it is there is found out later.
            if (across is { IsByAnchor: true } between)
            {
                (insets.Left, insets.Right) = between.IsFilled
                    ? (Pixels(between.From - left), Pixels(left + width - between.To))
                    : (Pixels(width - (between.To - between.From)), CssConstants.Auto);
            }

            if (down is { IsByAnchor: true } below)
                (insets.Top, insets.Bottom) = (Pixels(below.From - top), below.IsFilled ? Pixels(top + height - below.To) : CssConstants.Auto);

            var limits = _box.WrittenLimits;
            limits.MinWidth = Length(_box.SpecifiedMinWidth, across, "0") ?? limits.MinWidth;
            limits.MaxWidth = Length(_box.SpecifiedMaxWidth, across, "none") ?? limits.MaxWidth;
            limits.MinHeight = Length(_box.SpecifiedMinHeight, down, "0", vertical: true) ?? limits.MinHeight;
            limits.MaxHeight = Length(_box.SpecifiedMaxHeight, down, "none", vertical: true) ?? limits.MaxHeight;

            return new(
                insets, Length(style.Width, across, CssConstants.Auto) ?? style.Width,
                Length(style.Height, down, CssConstants.Auto, vertical: true) ?? style.Height, limits);

            // Null for one that is to stay as it is written: neither by an anchor, nor a part of an area.
            string? Length(string? length, Room? room, string withoutAnchor, bool vertical = false)
            {
                bool isByAnchor = HasAnchorSize(length);
                if (isByAnchor && (length = WithSizesOfAnchors(length!, vertical)) is null)
                    return withoutAnchor;

                return room is { Whole: { } whole } && length!.Contains('%') && IsSizeConstraintLength(length) ? Pixels(_box.ParseUsedLength(length, whole))
                    : isByAnchor ? length
                    : null;
            }
        }

        /// <summary>
        /// A length with what each <c>anchor-size()</c> in it comes to, which is what is after its comma where it has no
        /// anchor. Null if there is nothing then: as no length at all (Chromium, measured).
        /// </summary>
        private string? WithSizesOfAnchors(string length, bool vertical)
        {
            const string Function = "anchor-size(";
            while (length.IndexOf(Function, StringComparison.OrdinalIgnoreCase) is >= 0 and var at)
            {
                int start = at + Function.Length, end = start, comma = -1;
                for (int depth = 1; end < length.Length; end++)
                {
                    depth += length[end] switch { '(' => 1, ')' => -1, _ => 0 };
                    if (depth == 0)
                        break;
                    if (length[end] == ',' && depth == 1 && comma < 0)
                        comma = end;
                }

                if (end == length.Length)
                    return null;

                // Broiler.CSS reads it with the name first, a side, and no comma. With a comma alone it is not valid.
                var words = length[start..(comma < 0 ? end : comma)].Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (words.Length == 0 && comma >= 0)
                    return null;

                string? name = Array.Find(words, static word => word.StartsWith("--", StringComparison.Ordinal));
                string side = Array.Find(words, static word => !word.StartsWith("--", StringComparison.Ordinal)) ?? (vertical ? "height" : "width");
                string? size = _box.FindAnchor(_registry, name)?.BorderBox is not { } anchor ? null
                    : AnchorFunction.RewriteSize($"anchor-size({side})", reference => Pixels(AnchorGeometry.ResolveSize(reference.Dimension, anchor.Width, anchor.Height)));

                size ??= comma < 0 ? null : length[(comma + 1)..end].Trim();
                if (size is null or "")
                    return null;

                length = length[..at] + size + length[(end + 1)..];
            }

            return length;
        }

        /// <summary>A length of the page as the style of the box has it, which a <c>zoom</c> makes larger.</summary>
        private string Pixels(double length) => (length / _box.EffectiveZoom).ToString("0.####", CultureInfo.InvariantCulture) + "px";
    }
}
