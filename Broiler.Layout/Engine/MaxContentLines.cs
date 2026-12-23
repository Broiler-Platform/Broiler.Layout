using System;

using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// The lines that the content of a box makes where nothing wraps, the widest of which is the box's max-content width
/// (CSS Sizing 3 §5.1): the line that content is put on, and the widest of the lines before it.
/// </summary>
/// <remarks>
/// <see cref="CssBoxHelper.GetMinMaxSumWords"/> puts the content on them in document order. A box that lays out lines
/// of its own, as a float, an inline-block or a table cell does, is measured on lines of its own and put on these whole.
/// </remarks>
internal sealed class MaxContentLines
{
    // Where the line starts: the margins, border and padding, on both sides, of the blocks it is in.
    private double _start;

    // _start and what is on the line in the flow, and how much of that is collapsible white space at its end: null for
    // none, since `word-spacing` can make white space 0 wide, or less, and more of it still collapses after that.
    private double _width;
    private double? _trailingSpace;

    // Whether a word or a box placed whole is on the line. Where neither is, white space is removed.
    private bool _holdsContent;

    // Whether the line ends before anything in the flow comes next: see StartAnonymousBlock.
    private bool _endsBeforeContent;

    // The floats on the line, and the widest row of them that a later one cleared.
    private double _leftFloats;
    private double _rightFloats;
    private double _clearedFloats;
    private string _lastFloat = CssConstants.None;

    private double _widest;

    /// <summary>Whether there is nothing on the line yet but floats beside it.</summary>
    internal bool HoldsOnlyFloats => !_holdsContent && _lastFloat != CssConstants.None;

    /// <summary>Puts <paramref name="word"/> on the line, with the white space before and after it, or ends the line.</summary>
    internal void AddWord(CssRect word)
    {
        if (word.IsLineBreak)
        {
            EndLine();
            return;
        }

        if (word.HasSpaceBefore)
            AddSpace(word.OwnerBox, word.OwnerBox.ActualWordSpacing);

        AddBox(word.Width);

        if (word.HasSpaceAfter)
            AddSpace(word.OwnerBox, word.OwnerBox.ActualWordSpacing);
    }

    /// <summary>Puts white space on the line, <paramref name="width"/> wide, from the text of <paramref name="box"/>.</summary>
    /// <remarks>
    /// CSS Text 3 §4.1.1 and §4.1.3: collapsible white space is removed at the start and at the end of a line, and after
    /// other collapsible white space, also where the edge of an element, a float or a positioned box lies between the two.
    /// <see cref="CssLineBox.AddCollapsibleSpace"/> lays it out the same way. White space that <c>white-space</c> keeps
    /// all stays, and is content as a word is.
    /// </remarks>
    internal void AddSpace(CssBox box, double width)
    {
        if (_endsBeforeContent)
            EndLine();

        if (!CssLayoutEngine.CollapsesSpaces(box))
        {
            AddBox(width);
        }
        else if (_holdsContent && _trailingSpace == null && !double.IsNaN(width))
        {
            Add(width);
            _trailingSpace = width;
        }
    }

    /// <summary>Puts a box on the line whole, as an image or an inline-block is.</summary>
    internal void AddBox(double width)
    {
        Add(width);
        _trailingSpace = null;
        _holdsContent = true;
    }

    /// <summary>
    /// Puts something on the line that is no content of it: the margin, border and padding on one side of an inline box,
    /// which are on the line that the box starts or ends on, or a table cell.
    /// </summary>
    internal void Add(double width)
    {
        if (_endsBeforeContent)
            EndLine();

        // Text that was never measured, as that of an <object> in inline boxes (Acid2), has no width. It takes no
        // room, and the rest of the line still does.
        if (!double.IsNaN(width))
            _width += width;
    }

    /// <summary>
    /// Puts a float beside the line, <paramref name="width"/> wide with its margins. Where nothing wraps, floats stand
    /// side by side with what is on the line, but not one that clears the float before it.
    /// </summary>
    internal void AddFloat(double width, string side, string clear)
    {
        if (_lastFloat != CssConstants.None && (clear == "both" || clear == _lastFloat))
        {
            _clearedFloats = Math.Max(_clearedFloats, _leftFloats + _rightFloats);
            _leftFloats = _rightFloats = 0;
        }

        // Margins that take a float out of the box make no room for the others.
        width = width > 0 ? width : 0;

        if (side == CssConstants.Right)
            _rightFloats += width;
        else
            _leftFloats += width;

        _lastFloat = side;
    }

    /// <summary>
    /// Puts a block that establishes a formatting context on a line of its own, beside the floats before it, which its
    /// margins may overlap (CSS 2.1 §9.5).
    /// </summary>
    internal void AddBlockBesideFloats(double width, double marginLeft, double marginRight)
    {
        Add(marginLeft > 0 ? Math.Max(0, marginLeft - _leftFloats) : marginLeft);
        Add(marginRight > 0 ? Math.Max(0, marginRight - _rightFloats) : marginRight);
        AddBox(width);
        EndLine();
    }

    /// <summary>
    /// Starts a block with <paramref name="margins"/> on both sides, and returns what <see cref="EndBlock"/> takes.
    /// </summary>
    internal double StartBlock(double margins)
    {
        EndLine();
        double outerStart = _start;
        Indent(margins);
        return outerStart;
    }

    /// <summary>
    /// Starts an anonymous block, which holds a run of the text between two blocks, and which nothing ends but what
    /// comes next. Its text goes on with a line that a float came to last, and starts a line of its own otherwise.
    /// </summary>
    /// <remarks>
    /// The text on both sides of a float is one run (CSS 2.1 §9.2.1.1): "aa", a float and "bb", then a block, are one line
    /// and the block. Broiler.HTML has it in one anonymous block, but up to 0.1.0-preview.36 in one on either side of the
    /// float, and a floated image in one of its own between them. An application can have an older one than this.
    /// </remarks>
    internal void StartAnonymousBlock() => _endsBeforeContent = _holdsContent && _lastFloat == CssConstants.None;

    /// <summary>
    /// Starts this line and those after it <paramref name="edges"/> further in, by what is on both sides of all of them.
    /// </summary>
    internal void Indent(double edges)
    {
        _start += edges;
        _width += edges;
    }

    /// <summary>Ends a block, and its last line with it.</summary>
    internal void EndBlock(double outerStart)
    {
        EndLine();
        _start = _width = outerStart;
    }

    /// <summary>Ends the line, as a forced break, a block or the end of the content does.</summary>
    internal void EndLine()
    {
        double floats = Math.Max(_clearedFloats, _leftFloats + _rightFloats);

        _widest = Math.Max(_widest, Math.Max(_start, _width - (_trailingSpace ?? 0)) + floats);
        _width = _start;
        _trailingSpace = null;
        _leftFloats = _rightFloats = _clearedFloats = 0;
        _lastFloat = CssConstants.None;
        _holdsContent = _endsBeforeContent = false;
    }

    /// <summary>Ends the last line, and returns how wide the widest of them is.</summary>
    internal double End()
    {
        EndLine();
        return _widest;
    }
}
