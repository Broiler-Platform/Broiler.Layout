using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// Goes along a line from what the flow has come to, a text or a box placed whole, to the next place where the line may break,
/// before the flow gets there, and says how much room that takes: what the line may not break off goes where the text or the box
/// goes.
/// </summary>
/// <remarks>
/// <para>
/// That is the rest of a word in the elements after the one it begins in, all that is with it in an element that does not wrap,
/// boxes included, and the margin, border and padding that each inline box ends with there: the right ones, or the left ones on a
/// line that runs from right to left. An inline-block was put on the line if there was room for it alone. In a 181px block,
/// "aa " and then an element with <c>nowrap</c>, holding "word " and an inline-block of 152px, were on one line, where browsers
/// take the element to the next: with characters 8px wide, it ended 35px past the block's edge. A float among all that takes room
/// from what comes after it.
/// </para>
/// <para>
/// Where the line breaks is for <see cref="SoftWrapTracker"/> to say, and between two texts for
/// <see cref="CssLayoutEngine.MayBreakBetweenTexts"/>, too, as it is once the flow gets there.
/// </para>
/// </remarks>
internal struct UnbrokenRun
{
    private readonly ILayoutEnvironment _g;
    private readonly CssLineBox _line;

    // How much room the line has left after what the run starts with, and how much a whole line has.
    private readonly double _room;
    private readonly double _wholeLine;

    private SoftWrapTracker _breaks;

    // How far the run has come, with what is empty at its end, and, where the line could break before that if what comes next
    // lets it, how far it is to there.
    private double _width;
    private double? _widthBeforeEmpty;

    // The sides that the inline boxes begin with that have begun last, with nothing in them yet.
    private double _begun;

    // Whether the box around the last content wraps.
    private bool _followsWrapping;

    // How wide the white space is that ends the run and that other white space collapses into, if there is any, and how much of it
    // the width does not have in it yet, because the line may break after it.
    private double? _trailingSpace;
    private double _spaceAtBreak;

    // How wide the floats in the run are that go beside the line, all of them and those before the last content, and whether one
    // goes below the line, as each after it does then.
    private double _floats;
    private double _floatsBeforeContent;
    private bool _floatsGoBelow;

    // Whether no content comes any more before the line ends, once that has been looked for.
    private bool? _lineEnds;

    private UnbrokenRun(ILayoutEnvironment g, CssLineBox line, double room)
    {
        (_g, _line, _breaks, _room) = (g, line, line.Breaks, room);
        _wholeLine = line.OwnerBox.ClientRight - line.OwnerBox.ClientLeft;
        _floatsGoBelow = line.Floats.Exists(earlier => earlier.IsBelowLine);
    }

    /// <summary>
    /// How much room <paramref name="line"/> has to have after <paramref name="box"/>, a text or a box placed whole that comes
    /// next on it, for what it may not break off from it. It can be less than none, for a negative margin. Where that is more than a
    /// whole line has, it is not measured to its end.
    /// </summary>
    /// <param name="g">The environment to measure in.</param>
    /// <param name="line">The line, with what the flow has put on it before the box.</param>
    /// <param name="box">The box: the run goes on after its last word, or after its margin.</param>
    /// <param name="room">How much the line has left there.</param>
    internal static double After(ILayoutEnvironment g, CssLineBox line, CssBox box, double room)
    {
        var run = new UnbrokenRun(g, line, room);
        run.GoOnAfter(box);
        return (run._widthBeforeEmpty ?? run._width) + run._floatsBeforeContent;
    }

    private void GoOnAfter(CssBox box)
    {
        if (SoftWrapOpportunities.IsPlacedWhole(box))
        {
            Pass(null, box.ParentBox!);
        }
        else
        {
            // White space that is kept is a word of its own, and comes after the last of the others, if there are any.
            int last = box.Words.FindLastIndex(word => !LineJustification.IsPreservedSpace(word));

            if (last >= 0)
                Pass(box.Words[last], box);

            if (last < box.Words.Count - 1)
                _breaks.PassKeptSpace(box);
            else if (box.Words[last].HasSpaceAfter && GoPastSpace(box, box.ActualWordSpacing, isLast: true))
                return;
        }

        for (var node = box; node.ParentBox is { } parent; node = parent)
        {
            for (int i = node.SiblingIndex + 1; i < parent.Boxes.Count; i++)
            {
                if (GoInto(parent.Boxes[i]))
                    return;
            }

            if (parent == _line.OwnerBox || !SoftWrapOpportunities.SharesLines(parent))
            {
                EndWithBlock(parent);
                return;
            }

            End(parent);
        }
    }

    /// <summary>Ends the line with <paramref name="block"/>, the one that it is in.</summary>
    private void EndWithBlock(CssBox block)
    {
        // The host puts what comes before a <br> in a block of its own.
        if (block is { HtmlTag: null, ParentBox: { } parent }
            && block.SiblingIndex + 1 < parent.Boxes.Count && parent.Boxes[block.SiblingIndex + 1].IsBrElement)
        {
            BreakHere();
        }

        // What is empty can take less room than none, by a negative margin.
        if (_width < _widthBeforeEmpty)
            _widthBeforeEmpty = null;
    }

    /// <summary>Goes past <paramref name="box"/>, and returns whether the run ends before it, or in it.</summary>
    private bool GoInto(CssBox box)
    {
        // What is wider than a whole line has no room on any. Where `overflow-wrap` breaks a word that goes through thousands of
        // elements, each line of it would go along all the rest.
        if (_widthBeforeEmpty == null && _width + _floatsBeforeContent > _wholeLine)
            return true;

        if (box.Display == CssConstants.None)
            return false;

        // What is out of the flow is no break itself, but the line can end before it.
        if (CssBoxHelper.IsOutOfFlowPositioned(box))
            return EndsBeforeWhatIsEmpty();

        if (box.Float != CssConstants.None)
            return GoPastFloat(box);

        if (SoftWrapOpportunities.IsWordBreak(box))
            return BreakHere();

        // A <br> or a block ends the line.
        if (!box.IsInline)
        {
            if (box.IsBrElement)
                BreakHere();

            return true;
        }

        if (SoftWrapOpportunities.IsPlacedWhole(box))
            return GoPastBox(box);

        // As the flow does when it comes to a text, or white space.
        box.RestoreUnwrappedWords();
        box.MeasureWordsSize(_g);

        if (box.Words.Count > 0)
            return GoPastText(box);

        if (SoftWrapOpportunities.IsCollapsedSpace(box))
            return GoPastSpace(box, CssBoxHelper.LoneSpaceWidth(box), isLast: true);

        if (EndsBeforeWhatIsEmpty())
            return true;

        double side = _line.EdgesBefore(box);
        _width += side;
        _begun += side;
        _breaks.Enter();

        foreach (var child in box.Boxes)
        {
            if (GoInto(child))
                return true;
        }

        End(box);
        return false;
    }

    /// <summary>
    /// The run comes to something with nothing in it yet, and returns whether it ends before that. If the line breaks before what
    /// comes next, the inline boxes that begin here go along with that, and if it ends, it can do without the room for what is
    /// empty.
    /// </summary>
    private bool EndsBeforeWhatIsEmpty()
    {
        if (_breaks.MayBreakWithoutSpace)
            _widthBeforeEmpty ??= _width;

        return _breaks.MayBreak;
    }

    /// <summary>
    /// Goes past a <c>&lt;wbr&gt;</c> or a <c>&lt;br&gt;</c>, and returns whether the run ends before it. If not, the line breaks
    /// where it is, after what is empty before it.
    /// </summary>
    private bool BreakHere()
    {
        if (_breaks.MayBreak)
            return true;

        _widthBeforeEmpty = null;
        _breaks.PassBreak();
        return false;
    }

    /// <summary>
    /// Ends <paramref name="box"/>, an inline box. The side it ends with is on the line with what is in it, also where the line may
    /// break after that (CSS Text 3 §5.1).
    /// </summary>
    private void End(CssBox box)
    {
        double side = _line.EdgesAfter(box);

        // White space that the line can end with needs no room, but what comes after it does.
        if (side != 0)
        {
            _width += _spaceAtBreak + side;
            _spaceAtBreak = 0;
        }

        _begun = 0;
        _breaks.Leave(box);
    }

    /// <summary>
    /// Goes past <paramref name="box"/>, a float, and returns whether the run ends before it. Where the line so far has room for it
    /// (CSS 2.1 §9.5.1), it goes beside it, and what comes next has less.
    /// </summary>
    private bool GoPastFloat(CssBox box)
    {
        if (EndsBeforeWhatIsEmpty())
            return true;

        // As InlineFloats has it: the white space at the end of the line needs no room beside the float, but what ends after it
        // does. One that clears others is taken to have some to go below.
        double space = _spaceAtBreak > 0 ? 0 : _trailingSpace ?? 0;
        double width = CssLayoutEngine.MeasureBeforeItsLine(_g, _line.OwnerBox, box);

        _floatsGoBelow |= box.Clear != CssConstants.None || !HasRoomFor(width + InlineFloats.SidesEndingAfter(box, _line) - space);

        if (!_floatsGoBelow)
            _floats += width;

        return false;
    }

    private bool GoPastBox(CssBox box)
    {
        if (_breaks.MayBreakBefore(null))
            return true;

        Add(CssLayoutEngine.MeasureBeforeItsLine(_g, _line.OwnerBox, box));
        Pass(null, box.ParentBox!);
        return false;
    }

    private bool GoPastText(CssBox box)
    {
        if (_breaks.FollowsText && CssLayoutEngine.MayBreakBetweenTexts(box, _line.OwnerBox))
        {
            // At white space, a line breaks after what is empty before it. The flow takes the inline boxes that begin with a text
            // that wraps to the next line with it.
            if (box.Words[0].HasSpaceBefore)
                (_width, _widthBeforeEmpty) = (SoftWrapTracker.Wraps(box) ? _width - _begun : _width, null);

            return true;
        }

        for (int i = 0; i < box.Words.Count; i++)
        {
            var word = box.Words[i];

            if (word.IsLineBreak || word.HasSpaceBefore && GoPastSpace(box, box.ActualWordSpacing, isLast: false))
                return true;

            if (LineJustification.IsPreservedSpace(word))
            {
                if (GoPastKeptSpace(word))
                    return true;

                continue;
            }

            // A line may break between any two words of a text that wraps.
            if (i > 0 ? SoftWrapTracker.Wraps(box) : _breaks.MayBreakBefore(word))
                return true;

            Add(word.Width);
            Pass(word, box);

            if (word.HasSpaceAfter && GoPastSpace(box, word.ActualWordSpacing, isLast: i == box.Words.Count - 1))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Goes past collapsible white space, <paramref name="width"/> wide, in <paramref name="box"/>, and returns whether the run
    /// ends before it. <paramref name="isLast"/> says whether nothing in the box comes after it.
    /// </summary>
    private bool GoPastSpace(CssBox box, double width, bool isLast)
    {
        // At the end of a line it is removed (CSS Text 3 §4.1.3), and all is as if it were not there.
        if (isLast && (_lineEnds ??= SoftWrapOpportunities.LineEndsAfter(box)))
            return false;

        bool collapses = _trailingSpace != null;

        if (_breaks.MayBreak && !collapses)
            return true;

        _trailingSpace ??= width;
        _widthBeforeEmpty = null;
        _begun = 0;

        if (_breaks.PassSpace(box, collapses))
        {
            // The line may end with it, and does after what wraps itself, or where it does not fit. Otherwise, what ends right
            // after it has to fit with it.
            if (!collapses && (_followsWrapping || !HasRoomFor(width)))
                return true;

            _spaceAtBreak = collapses ? 0 : width;
        }
        else if (!collapses)
        {
            _width += width;
        }

        return false;
    }

    /// <summary>Goes past white space that is kept, and returns whether the run ends before it.</summary>
    private bool GoPastKeptSpace(CssRect word)
    {
        if (_breaks.MayBreak || _breaks.MayBreakBeforeKeptSpace(word.OwnerBox))
            return true;

        // Under `pre-wrap` it hangs at the end of the line, where it takes no room, as other white space there.
        bool hangs = word.OwnerBox.WhiteSpace == CssConstants.PreWrap;
        Add(hangs ? 0 : word.Width);

        if (hangs && (_followsWrapping || !HasRoomFor(word.Width)))
            return true;

        _spaceAtBreak = hangs ? word.Width : 0;
        _breaks.PassKeptSpace(word.OwnerBox);
        return false;
    }

    /// <summary>Whether the line has room for something <paramref name="width"/> wide after the run so far.</summary>
    private readonly bool HasRoomFor(double width) => _width + _floats + width <= _room + CssLayoutEngine.FitTolerance;

    private void Pass(CssRect? word, CssBox around)
    {
        _breaks.Pass(word, around);
        _followsWrapping = SoftWrapTracker.Wraps(around);
    }

    private void Add(double width)
    {
        _width += width;
        _widthBeforeEmpty = null;
        _floatsBeforeContent = _floats;
        _begun = 0;
        _trailingSpace = null;
        _lineEnds = null;
    }
}
