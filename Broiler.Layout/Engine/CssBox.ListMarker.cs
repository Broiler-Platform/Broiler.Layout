using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.Dom;

namespace Broiler.Layout.Engine;

// The marker of a list item (CSS Lists 3 §3): a bullet, a number or a string. One outside of the item is laid out beside it.
// One inside is a box in it like any other.
internal partial class CssBox
{
    /// <summary>The space between a bullet outside of an item and the item.</summary>
    private const double BulletGap = 5;

    private CssBox? _listItemBox;
    private CssBox? _insideMarker;

    /// <summary>
    /// The generated list-item marker box (bullet / number glyph) for a
    /// <c>display:list-item</c> element, laid out by <see cref="CreateListItemBox"/>.
    /// Exposed so the fragment builder can emit it into the paint tree — the marker
    /// is not a member of <see cref="Boxes"/>, so it is otherwise never painted.
    /// <see langword="null"/> when the element is not a list item, its
    /// <c>list-style-type</c> is <c>none</c>, or its marker is inside and thus in <see cref="Boxes"/>.
    /// </summary>
    internal CssBox? ListItemMarkerBox => _listItemBox;

    /// <summary>
    /// The list item this box is the marker of, or null for any other box. The <see cref="ListItemMarkerBox"/> has no
    /// <see cref="ParentBox"/>, and this is its way to the root element. A marker inside of the item is among the boxes of the
    /// page, and this tells it from them: its text is not in the page, which matters to a host that writes the page down.
    /// </summary>
    public CssBox? MarkerOf { get; private init; }

    private bool HasMarker => Display == CssConstants.ListItem && !IsListStyle(CssConstants.None);

    private bool HasMarkerInside => string.Equals(ListStylePosition?.Trim(), "inside", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the marker is a bullet, which has other space around it than text.</summary>
    private bool HasBullet => IsListStyle(CssConstants.Disc) || IsListStyle(CssConstants.Circle) || IsListStyle(CssConstants.Square);

    private bool IsListStyle(string style) => ListStyleType.Equals(style, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Puts the marker of a list item with <c>list-style-position: inside</c> before the content of the item, once. There
    /// it is the first text on the first line (CSS Lists 3 §3.5): it is indented and aligned with the line, and the item
    /// is wider for it. Before a block, it is on a line of its own.
    /// </summary>
    internal void CreateInsideMarker()
    {
        if (_insideMarker != null || !HasMarker || !HasMarkerInside)
            return;

        string text = MarkerText();
        if (text.Length == 0)
            return;

        // The text that the item starts with may be in an anonymous block already.
        var first = Boxes.Find(static box => box.Display != CssConstants.None && box.Float == CssConstants.None);
        var line = first != null && CssBoxHelper.IsAnonymousTextBlock(first) && LayoutBoxUtils.ContainsInlinesOnly(first) ? first : this;

        _insideMarker = new CssBox(line, null, BaseUrl) { MarkerOf = this };
        StyleMarker(_insideMarker);
        if (line.Boxes.Count > 1)
            _insideMarker.SetBeforeBox(line.Boxes[0]);

        // Text may go on to the next line after a bullet, so there is a space.
        _insideMarker.Text = (HasBullet ? text + " " : text).AsMemory();
        _insideMarker.ParseToWords();

        if (HasBullet)
        {
            // Browsers draw a bullet as a shape, whose size goes by the ascent of the font, and give it this much room.
            double em = GetEmHeight();
            double shape = Math.Floor((Math.Floor(_insideMarker.ActualFont.Ascent * 2 / 3) + 1) / 2);
            double room = em + 1 + shape;
            double width = LayoutEnvironment.MeasureText(_insideMarker.ActualFont, text).Width
                + LayoutEnvironment.MeasureText(_insideMarker.ActualFont, " ").Width;
            string margin = (Math.Max(0, room - width) / EffectiveZoom).ToString("0.####", CultureInfo.InvariantCulture) + "px";
            if (Direction == CssConstants.Rtl)
                _insideMarker.MarginLeft = margin;
            else
                _insideMarker.MarginRight = margin;
        }
    }

    /// <summary>Lays out the marker of a list item beside it.</summary>
    private void CreateListItemBox(ILayoutEnvironment g)
    {
        if (!HasMarker || HasMarkerInside)
            return;

        if (_listItemBox == null)
        {
            string text = MarkerText();
            if (text.Length == 0)
                return;

            _listItemBox = new CssBox(null, null, BaseUrl) { MarkerOf = this };
            StyleMarker(_listItemBox);
            _listItemBox._htmlContainer = ContainerInt;
            _listItemBox._layoutEnvironment = LayoutEnvironment;

            // One word, with the spaces in it. It does not wrap.
            _listItemBox.Text = text.AsMemory();
            _listItemBox.Words.Add(new CssRectWord(_listItemBox, text, false, false));

            _listItemBox.PerformLayoutImp(g);
            _listItemBox.Size = new SizeF((float)_listItemBox.Words[0].Width, (float)_listItemBox.Words[0].Height);
            BidiParagraphs.PutInOrder(_listItemBox, Direction == CssConstants.Rtl);
        }

        // On the item's first line box, its baseline on that line's, wherever the line is: in a
        // heading the item starts with, too, as browsers draw it. It stood at the top of the item,
        // so beside a heading's larger text the bullet sat by the heading's cap height. With no
        // line, half the item's leading down, where a first line's text would stand (CSS 2.1 §10.8.1).
        double top = CssLayoutEngine.FirstLineBaseline(this) is { } baseline
            ? baseline - _listItemBox.ActualFont.Ascent
            : Location.Y + ActualPaddingTop + CssLayoutEngine.HalfLeading(this);

        // At the side where the lines of the item begin (CSS Lists 3 §3.5), which goes by the direction of the item and not by
        // that of its list. What a counter style has after the number, or a string at its end, is the space before the item.
        _listItemBox.RestoreUnturnedWords();
        double gap = (HasBullet ? BulletGap : 0) - FloatsAtStart(top - CssLayoutEngine.HalfLeading(this));
        double left = Direction == CssConstants.Rtl ? Location.X + Size.Width + gap : Location.X - _listItemBox.Size.Width - gap;

        double across = left - _listItemBox.Words.Min(static word => word.Left);
        foreach (var word in _listItemBox.Words)
        {
            word.Left += across;
            word.Top = top;
        }
    }

    /// <summary>
    /// How far the floats before this item reach into it at <paramref name="y"/>, from the side where its lines begin. Its text
    /// starts beside them, and browsers put the marker beside that. Floats in the item do not move it.
    /// </summary>
    private double FloatsAtStart(double y)
    {
        var floats = LineFloatBands.For(this);
        return floats.IsEmpty ? 0
            : Direction == CssConstants.Rtl ? ClientRight - floats.RightAt(y, height: 0, ClientRight)
            : floats.LeftAt(y, height: 0, ClientLeft) - ClientLeft;
    }

    /// <summary>Gives a marker the style of this item's text, but for what browsers set on <c>::marker</c> themselves.</summary>
    private void StyleMarker(CssBox marker)
    {
        marker.InheritStyle(this);
        marker.Display = CssConstants.Inline;
        marker.WhiteSpace = CssConstants.Pre;
        marker.TextTransform = CssConstants.None;
        if (HasBullet)
            marker.LetterSpacing = CssConstants.Normal;
    }

    /// <summary>The text of the marker, with the space after a number.</summary>
    private string MarkerText()
    {
        string style = ListStyleType.Trim();

        if (style.Length > 1 && style[0] is '"' or '\'' && style[^1] == style[0])
            return RendererStyleQueries.UnescapeIdentifier(style[1..^1]);

        // CSS Counter Styles 3 §6.1: disc, circle and square are the bullet, the white bullet
        // and the black small square. Circle was a letter "o" and square a spade.
        return style.ToLowerInvariant() switch
        {
            CssConstants.Disc => "•",
            CssConstants.Circle => "◦",
            CssConstants.Square => "▪",
            CssConstants.Decimal => GetIndexForList().ToString(CultureInfo.InvariantCulture) + ". ",
            _ => LayoutEnvironment.FormatListMarkerText(GetIndexForList(), style, DocumentOf(this)),
        };
    }

    /// <summary>The document that a box is in. That of a pseudo-element is found through the element.</summary>
    private static DomDocument? DocumentOf(CssBox? box)
    {
        while (box is { SourceElement: null })
            box = box.ParentBox;

        return box?.SourceElement?.OwnerDocument;
    }

    private int GetIndexForList()
    {
        // Phase 2: Read list attributes from CssBoxProperties instead of GetAttribute().
        var parent = ParentBox ?? throw new InvalidOperationException("List item box has no parent box.");
        bool reversed = parent.ListReversed;

        int index = parent.ListStart
            ?? (reversed ? parent.Boxes.FindAll(static box => box.Display == CssConstants.ListItem).Count : 1);

        foreach (CssBox b in parent.Boxes)
        {
            if (b.Display != CssConstants.ListItem)
                continue;

            // The items after one with a number of its own count on from there (HTML §4.4.8).
            index = b.ListValue ?? index;
            if (b == this)
                break;

            index += reversed ? -1 : 1;
        }

        return index;
    }
}
