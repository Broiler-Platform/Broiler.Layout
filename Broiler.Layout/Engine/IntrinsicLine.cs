using System;

using Broiler.CSS;
using Broiler.Dom;

namespace Broiler.Layout.Engine;

/// <summary>
/// The running lines of a box's intrinsic widths (CSS Sizing 3 §5.1): the one of its min-content width,
/// which breaks wherever a line may, and the one of its max-content width, which breaks only where it
/// has to.
/// </summary>
/// <remarks>
/// <para>
/// An inline box has its margins, borders and padding at its two ends, on the line of its first word and
/// on that of its last, where any other box has them beside every line in it. A label with
/// <c>padding: 0 5px</c> around two 32px words makes two lines of 37px. Its padding was counted on both
/// sides of each word, 42px, and its margins only after the last.
/// </para>
/// <para>
/// Content comes in the order of the document, and the min-content lines are those Chromium makes: it does
/// not break a text into a line for each word, but takes the words that have nothing before them on their
/// line for one line as wide as the widest, and what ends after the text goes on that line. The last
/// word is on a line of its own where the text goes on in the next box, or a space there follows it.
/// </para>
/// <para>
/// A space is a break where its own box wraps, and any other place between two boxes where the innermost box
/// around both does (CSS Text 3 §5.1).
/// </para>
/// </remarks>
internal struct IntrinsicLine
{
    // The min-content line, and its last word, if an atomic inline does not come after that.
    private double _min;
    private bool _minHoldsContent;
    private CssRect? _lastWord;

    // Whether that line may break before whatever comes next; whether the innermost box around that and what
    // the line holds wraps; and how wide the space between them is, if there is one that is no break.
    private bool _mayBreak, _wraps;
    private double? _space;

    // Whether a box that wraps has just ended; and whether another has ended right after such a one, where
    // Chromium lets the line break if a space comes next, in whatever box.
    private bool _wrappingBoxEnded, _mayBreakBeforeSpace;

    // The widest of the words before the last one of the last text, what has ended since that word, and
    // whether it is on a line without the others if anything follows.
    private double _otherWords, _ended;
    private bool _lastIsAlone;

    // The inline boxes that have begun since the last content, which go to the next line with theirs.
    private double _begun;
    private int _begunBoxes;

    // The max-content line, and how wide the space at its end is, if there is one.
    private double _max;
    private double? _maxTrailingSpace;
    private bool _maxHoldsContent;

    // The floats beside that line, on its left and its right, the widest row of them that a later one cleared, and
    // the side of the last one.
    private double _leftFloats, _rightFloats, _clearedFloats;
    private bool _lastFloatIsRight;

    // Whether there has been anything but floats since the last block, on this line or one before it; and whether
    // a line break has ended both lines, and nothing but the ends of inline boxes has come since.
    private bool _hasInlines, _isBroken;

    /// <summary>The widest of the min-content lines that have ended.</summary>
    internal double MinWidth { get; private set; }

    /// <summary>The widest of the max-content lines that have ended.</summary>
    internal double MaxWidth { get; private set; }

    /// <summary>Begins <paramref name="box"/>, an inline box, before its content.</summary>
    internal void Begin(CssBox box)
    {
        StartInline();

        double edge = Edge(box, atEnd: false);
        _begun += edge != 0 && GoesOn(box, after: false) ? 0 : edge;
        _begunBoxes++;
        _wrappingBoxEnded = false;
        _max += edge;
    }

    /// <summary>Ends <paramref name="box"/>, an inline box, after its content.</summary>
    internal void End(CssBox box)
    {
        // One that holds nothing stays on the line it comes to.
        if (_begunBoxes > 0)
            KeepBegun();

        double edge = Edge(box, atEnd: true);
        _max += edge;

        if (edge != 0 && GoesOn(box, after: true))
            edge = 0;

        _min += edge;
        _ended += edge;
        _wraps = ParentWraps(box);

        // A text comes in a box of its own, which is none in the document.
        if (box.HtmlTag != null)
        {
            _mayBreakBeforeSpace |= _wrappingBoxEnded;
            _wrappingBoxEnded = Wraps(box);
        }
    }

    /// <summary>Adds the words of <paramref name="box"/>.</summary>
    internal void AddText(CssBox box)
    {
        StartInline();
        AddMinText(box);

        // White space collapses after white space, in whatever box that is, and is not there at either end
        // of a line (CSS Text 3 §4.1.1, §4.1.3).
        bool collapses = CssLayoutEngine.CollapsesSpaces(box);
        double space = WordSpacing(box);

        foreach (var word in box.Words)
        {
            if (word.IsLineBreak)
            {
                EndMaxLine();
                continue;
            }

            if (word.HasSpaceBefore && (!collapses || (_maxHoldsContent && _maxTrailingSpace == null)))
                _max += space;

            _max += word.HasSpaceAfter ? word.Width + space : word.Width;
            _maxHoldsContent = true;
            _maxTrailingSpace = collapses && word.HasSpaceAfter ? space : null;
        }
    }

    /// <summary>
    /// Adds <paramref name="box"/>, a text box whose white space has collapsed to a space between its
    /// neighbours.
    /// </summary>
    internal void AddSpace(CssBox box)
    {
        StartInline();

        if (_mayBreakBeforeSpace)
            _mayBreak = _lastIsAlone = true;

        AddMinSpace(box);

        double width = SpaceWidth(box);

        if (!CssLayoutEngine.CollapsesSpaces(box))
        {
            // One that `break-spaces` keeps is there like a word.
            _max += width;
            _maxHoldsContent = true;
            _maxTrailingSpace = null;
        }
        else if (_maxHoldsContent && _maxTrailingSpace == null)
        {
            _max += width;
            _maxTrailingSpace = width;
        }
    }

    /// <summary>
    /// Adds <paramref name="box"/>, an atomic inline, by the widths of its own with its margins. It is on a
    /// line whole, and the line may break on either side of it.
    /// </summary>
    internal void AddAtomicInline(CssBox box, double min, double max)
    {
        StartInline();
        GoOnBefore(null);

        _min += min;
        _minHoldsContent = true;
        _lastWord = null;
        _mayBreak = _lastIsAlone = false;
        _otherWords = _ended = 0;
        _wraps = ParentWraps(box);

        _max += max;
        _maxHoldsContent = true;
        _maxTrailingSpace = null;
    }

    /// <summary>
    /// Adds <paramref name="box"/>, a float, by its max-content width with its margins, which the max-content line
    /// has beside it. Where every line breaks, the line goes below the float.
    /// </summary>
    internal void AddFloat(CssBox box, double max)
    {
        PassOver(box);
        ClearFloats(box);

        _lastFloatIsRight = box.Float == CssConstants.Right;

        // Margins that take a float out of the box make no room for anything else.
        if (_lastFloatIsRight)
            _rightFloats += Math.Max(0, max);
        else
            _leftFloats += Math.Max(0, max);
    }

    /// <summary>
    /// Ends both lines and adds <paramref name="box"/>, a replaced block or one that establishes a formatting
    /// context, by its max-content width and its margins. It stands beside the floats that come right before it, if
    /// they are not among text, and its margins overlap them (CSS 2.1 §9.5).
    /// </summary>
    internal void AddBesideFloats(CssBox box, double marginLeft, double max, double marginRight)
    {
        if (_hasInlines)
            Finish();

        ClearFloats(box);

        double left = marginLeft > 0 ? Math.Max(marginLeft, _leftFloats) : _leftFloats + marginLeft;
        double right = marginRight > 0 ? Math.Max(marginRight, _rightFloats) : _rightFloats + marginRight;

        Finish();
        MaxWidth = Math.Max(MaxWidth, left + max + right);
    }

    /// <summary>
    /// Passes over <paramref name="box"/>, which is not displayed or floats. The white space beside such a
    /// box does not reach the layout, so the lines may break there (<see cref="SoftWrapOpportunities"/>).
    /// </summary>
    internal void PassOver(CssBox box)
    {
        if (_isBroken)
            EndLines();

        if (_minHoldsContent && ParentWraps(box))
            _mayBreak = _lastIsAlone = true;
    }

    /// <summary>Adds a <c>&lt;wbr&gt;</c>, after which a line may break.</summary>
    internal void AddOpportunity()
    {
        StartInline();
        KeepBegun();
        MinWidth = Math.Max(MinWidth, _otherWords);
        _otherWords = 0;
        _minHoldsContent = _mayBreak = true;
    }

    /// <summary>
    /// Ends both lines at a <c>&lt;br&gt;</c>, but for the inline boxes that end right after it, which browsers
    /// keep on the line it ends.
    /// </summary>
    internal void AddLineBreak()
    {
        StartInline();
        _isBroken = true;
    }

    /// <summary>Ends both lines, before a block or where the content ends.</summary>
    internal void Finish()
    {
        EndLines();
        _hasInlines = false;
    }

    private void StartInline()
    {
        if (_isBroken)
            EndLines();

        _hasInlines = true;
    }

    private void EndLines()
    {
        _isBroken = false;
        KeepBegun();

        // Nothing follows the last word, and a space after it is not there.
        _lastIsAlone = false;
        BreakMin();
        EndMaxLine();
    }

    private void EndMaxLine()
    {
        double floats = Math.Max(_clearedFloats, _leftFloats + _rightFloats);
        MaxWidth = Math.Max(MaxWidth, Math.Max(0, _max - (_maxTrailingSpace ?? 0)) + floats);
        _max = _leftFloats = _rightFloats = _clearedFloats = 0;
        _maxTrailingSpace = null;
        _maxHoldsContent = false;
    }

    // What clears the floats on one side is not beside them. Among text it clears all of them in Chromium, if the
    // last one is on that side, and none if not.
    private void ClearFloats(CssBox box)
    {
        bool left = box.Clear is CssConstants.Left or "both";
        bool right = box.Clear is CssConstants.Right or "both";

        if (_hasInlines)
            left = right = _lastFloatIsRight ? right : left;

        if (left || right)
            _clearedFloats = Math.Max(_clearedFloats, _leftFloats + _rightFloats);

        if (left)
            _leftFloats = 0;

        if (right)
            _rightFloats = 0;
    }

    /// <summary>
    /// Adds the words of <paramref name="box"/> to the min-content line, which breaks between them if the box
    /// wraps, and otherwise only at the line breaks it keeps.
    /// </summary>
    private void AddMinText(CssBox box)
    {
        var words = box.Words;
        var first = words[0];

        if (StartsWithSpace(first))
        {
            if (_mayBreakBeforeSpace)
                _mayBreak = _lastIsAlone = true;

            // After an atomic inline the line breaks before the boxes that have begun, and the space goes with them,
            // unless their margins take all of the line back: then it goes on as far as the space.
            if (!MayBreakAfterLast || (!_mayBreak && _min + _begun <= 0))
                AddMinSpace(box);
        }

        GoOnBefore(first);

        var last = words[^1];
        bool wraps = Wraps(box);
        double space = 0, others = 0;

        if (wraps)
        {
            int next = 0;

            // With anything before it, the first word is on that line, and the others begin lines of their own. Margins
            // can take the line back before its start, and then it breaks only where a word would go past that.
            if (_min != 0)
            {
                do
                {
                    _min += space + words[next].Width;
                    space = SpaceAfter(words[next++]);
                }
                while (next < words.Count && _min + space + words[next].Width <= 0);

                if (next < words.Count)
                {
                    MinWidth = Math.Max(MinWidth, _min);
                    _min = 0;
                }
            }

            if (next < words.Count)
            {
                for (; next < words.Count - 1; next++)
                    others = Math.Max(others, words[next].Width);

                _min = last.Width;

                if (SoftWrapOpportunities.After(last))
                {
                    _min = Math.Max(_min, others);
                    others = 0;
                }
            }
        }
        else
        {
            foreach (var word in words)
            {
                if (word.IsLineBreak)
                    BreakMin();
                else
                    _min += space + word.Width;

                space = SpaceAfter(word);
            }

            _space = last.HasSpaceAfter ? space : null;
        }

        _minHoldsContent = true;
        _lastWord = last;
        _mayBreak = last.IsLineBreak || (wraps && last.HasSpaceAfter);
        _wraps = ParentWraps(box);
        _otherWords = others;
        _ended = 0;
        _lastIsAlone = false;
    }

    /// <summary>
    /// Adds the space <paramref name="box"/> is, or begins with, to the min-content line. At the start of a line
    /// it is not there (CSS Text 3 §4.1.3), and no break.
    /// </summary>
    private void AddMinSpace(CssBox box)
    {
        if (!_minHoldsContent)
            return;

        if (Wraps(box))
        {
            // It keeps the boxes that have begun before it on the line it ends, unless there was white space before
            // them, and their margins take all of that line back.
            if (!_mayBreak || _min + _begun > 0)
                KeepBegun();

            _mayBreak = _lastIsAlone = true;
        }
        else if (_lastWord == null && _wraps)
        {
            _mayBreak = true;
        }
        else if (!_mayBreak)
        {
            _space ??= SpaceWidth(box);
        }
    }

    /// <summary>
    /// Goes on with the min-content line before <paramref name="next"/>, the first word of a text, or null for an
    /// atomic inline: on the next line, if the line may break there.
    /// </summary>
    private void GoOnBefore(CssRect? next)
    {
        if (_minHoldsContent && MayBreakBefore(next))
        {
            BreakMin();
        }
        else if (_minHoldsContent)
        {
            MinWidth = Math.Max(MinWidth, _otherWords);
            _min += _space ?? 0;
        }

        _space = null;
        _wrappingBoxEnded = _mayBreakBeforeSpace = false;
        KeepBegun();
    }

    private readonly bool MayBreakBefore(CssRect? next) =>
        MayBreakAfterLast
        || (_wraps && _space == null
            && (next == null || SoftWrapOpportunities.Before(next) || SoftWrapOpportunities.Between(_lastWord!, next)));

    private readonly bool MayBreakAfterLast =>
        _mayBreak || (_wraps && _space == null && (_lastWord == null || SoftWrapOpportunities.After(_lastWord)));

    private void BreakMin()
    {
        if (_otherWords > 0)
            MinWidth = Math.Max(MinWidth, _otherWords + (_lastIsAlone ? 0 : _ended));

        MinWidth = Math.Max(MinWidth, _min);
        _min = _otherWords = _ended = 0;
        _minHoldsContent = _mayBreak = _lastIsAlone = false;
        _space = null;
        _lastWord = null;
    }

    private void KeepBegun()
    {
        _min += _begun;
        _ended += _begun;
        _begun = 0;
        _begunBoxes = 0;
    }

    private static bool Wraps(CssBox box) => box.WhiteSpace is not (CssConstants.NoWrap or CssConstants.Pre);

    private static bool ParentWraps(CssBox box) => box.ParentBox is not { } parent || Wraps(parent);

    private static double SpaceAfter(CssRect word) => word.HasSpaceAfter ? WordSpacing(word.OwnerBox) : 0;

    // Text that was never measured, as that in an <object>, takes no room, and the rest of its line still does.
    private static double WordSpacing(CssBox box) => double.IsNaN(box.ActualWordSpacing) ? 0 : box.ActualWordSpacing;

    // A text box of nothing but white space holds no word, and may not have been measured. It is not narrower
    // than nothing, whatever its `word-spacing`.
    private static double SpaceWidth(CssBox box) =>
        Math.Max(0, WordSpacing(double.IsNaN(box.ActualWordSpacing) && box.ParentBox is { } parent ? parent : box));

    /// <summary>
    /// The margin, border and padding of <paramref name="box"/>, an inline box, where it begins, or ends:
    /// on its left and its right, or the other way round in right-to-left text. The margins of the box
    /// being measured are no part of its width.
    /// </summary>
    private static double Edge(CssBox box, bool atEnd) =>
        atEnd != (box.Direction == "rtl")
            ? box.ActualBorderRightWidth + box.ActualPaddingRight + (box.IsBeingMeasured ? 0 : box.ActualMarginRight)
            : box.ActualBorderLeftWidth + box.ActualPaddingLeft + (box.IsBeingMeasured ? 0 : box.ActualMarginLeft);

    /// <summary>
    /// Whether <paramref name="box"/>, an inline box, goes on from the lines before the block it is in, or
    /// after it in the lines after that.
    /// </summary>
    /// <remarks>
    /// Broiler.HTML breaks an inline box around a block or a line break in it into parts, each in an
    /// anonymous block and each with all of the box's margins, borders and padding. The box begins in
    /// the first and ends in the last (CSS 2.1 §8.3, §9.2.1.1). Beside a block at either end of the box
    /// there may be no part on that side, but an empty one always stands before a block.
    /// </remarks>
    private static bool GoesOn(CssBox box, bool after)
    {
        var lines = box.ParentBox;

        while (lines != null && SoftWrapOpportunities.IsInlineBox(lines))
            lines = lines.ParentBox;

        if (box.HtmlTag is not { } tag || lines is not { HtmlTag: null, ParentBox: { } parent })
            return false;

        // What the box is broken around, if it is, and the next part of it, past that.
        CssBox? around = null;
        int step = after ? 1 : -1;

        for (int i = SoftWrapOpportunities.IndexIn(parent, lines) + step; i >= 0 && i < parent.Boxes.Count; i += step)
        {
            var node = parent.Boxes[i];

            if (node.HtmlTag != null)
            {
                around ??= node;
                continue;
            }

            while (node.Boxes.Count > 0)
            {
                node = after ? node.Boxes[0] : node.Boxes[^1];

                if (node.HtmlTag == tag)
                    return true;
            }

            if (around != null)
                break;
        }

        return around is { IsBrElement: false }
            && ((after && box.SourceElement == null && box.Boxes.Count == 0)
                || IsBrokenAround(around, box, lines, after, parent.SourceElement));
    }

    /// <summary>
    /// Whether <paramref name="block"/>, before or after <paramref name="lines"/>, comes from inside the
    /// inline box that <paramref name="part"/> is a part of.
    /// </summary>
    /// <remarks>
    /// The block keeps its element, but a part has none. The parts of the boxes that the block was in are
    /// those next to it in <paramref name="lines"/>, in the order of its ancestors.
    /// </remarks>
    private static bool IsBrokenAround(CssBox block, CssBox part, CssBox lines, bool after, DomElement? root)
    {
        int i = after ? lines.Boxes.Count - 1 : 0;

        for (var node = block.SourceElement?.ParentNode; node is DomElement element && element != root; node = node.ParentNode)
        {
            if (i < 0 || i >= lines.Boxes.Count || lines.Boxes[i] is not { HtmlTag: { } tag, SourceElement: null } box)
                return false;

            if (!element.LocalName.Equals(tag.Name, StringComparison.OrdinalIgnoreCase))
                continue;

            if (box == part)
                return true;

            i += after ? -1 : 1;
        }

        return false;
    }

    // A space that `pre-wrap` keeps is a word, which hangs at the end of a line (CSS Text 3 §4.1.3).
    private static bool StartsWithSpace(CssRect word) =>
        word.HasSpaceBefore || (word.OwnerBox.WhiteSpace == CssConstants.PreWrap && word.Text is " " or "\t");
}
