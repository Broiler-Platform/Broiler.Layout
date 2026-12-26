using System;

using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// The lines that the content of a box makes where nothing wraps, the widest of which is the box's max-content width, and
/// the pieces that they break into where they break as soon as they may, the widest of which is its min-content width (CSS
/// Sizing 3 §5.1): the line that content is put on, with its last piece, and the widest of those before them.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="CssBoxHelper.GetMinMaxSumWords"/> puts the content on them in document order. A box that lays out lines
/// of its own, as a float, an inline-block or a table cell does, is measured on lines of its own and put on these whole.
/// </para>
/// <para>
/// A piece is a word where text wraps, and goes on as far as the line may not break (<see cref="SoftWrapTracker"/>). The
/// least width was that of the longest word under any <c>white-space</c>: in a 100px block, a float around "some words of
/// text" with <c>nowrap</c> was 100px wide and the text ran out of it, where browsers make it 144px wide.
/// </para>
/// </remarks>
internal sealed class ContentLines
{
    // Where the line starts: the margins, border and padding, on both sides, of the blocks it is in.
    private double _start;

    // _start and what is on the line in the flow, and how much of that is collapsible white space at its end: null for
    // none, since `word-spacing` can make white space 0 wide, or less, and more of it still collapses after that.
    private double _width;
    private double? _trailingSpace;

    // _start and the piece at the end of the line, with the same white space at its end, and how much of that goes on to
    // the next line if this one breaks before what comes next: the sides that the inline boxes begin with (Begin) that have
    // begun since the last place it could.
    private double _piece;
    private double _begun;

    private SoftWrapTracker _breaks;

    // The text that the last word is in, the widest piece that is one word of it alone, and how far the last word goes: see
    // EndPiece.
    private CssBox? _text;
    private double _widestOfText;
    private double _wordEnd;

    // Whether a word or a box placed whole is on the line. Where neither is, white space is removed.
    private bool _holdsContent;

    // Whether the line ends before anything in the flow comes next: see StartAnonymousBlock.
    private bool _endsBeforeContent;

    // How far in the line starts by the `text-indent` of its block, until it breaks (see IndentFirstLine), whether that counts by
    // now, with something on the line, and whether the line may break right there, after the floats that it begins with.
    private double _indent;
    private bool _isIndented;
    private bool _breaksAfterFloats;

    // Whether any line has started further out than the others in its block, by an indent of less than nothing.
    private bool _wasOutdented;

    // How many inline boxes the line is in, besides the text in them.
    private int _inlineBoxes;

    // The floats on the line, and the widest row of them that a later one cleared.
    private double _leftFloats;
    private double _rightFloats;
    private double _clearedFloats;
    private string _lastFloat = CssConstants.None;

    private double _widest;
    private double _widestPiece;

    /// <summary>
    /// Whether there is nothing on the line yet but floats beside it. An empty inline box is nothing, either, unless the line is
    /// indented with it.
    /// </summary>
    internal bool HoldsOnlyFloats => !_holdsContent && !_isIndented && _lastFloat != CssConstants.None;

    /// <summary>
    /// Puts <paramref name="word"/> on the line, <paramref name="width"/> wide, or <paramref name="least"/> in the piece that
    /// cannot be broken, with the white space before and after it, or ends the line. Only an image can be narrower there.
    /// </summary>
    internal void AddWord(CssRect word, double least, double width)
    {
        if (word.IsLineBreak)
        {
            AddLineBreak();
            return;
        }

        if (word.HasSpaceBefore)
            AddSpace(word.OwnerBox, word.OwnerBox.ActualWordSpacing);

        if (LineJustification.IsPreservedSpace(word))
            AddKeptSpace(word.OwnerBox, width);
        else
            AddContent(least, width, word, word.OwnerBox);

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
    /// <param name="isAlone">Whether the box holds nothing else.</param>
    internal void AddSpace(CssBox box, double width, bool isAlone = false)
    {
        EndWaitingLine();

        if (!CssLayoutEngine.CollapsesSpaces(box))
        {
            AddKeptSpace(box, width);
            return;
        }

        bool collapses = !_holdsContent || _trailingSpace != null;

        if (!collapses && !double.IsNaN(width))
        {
            Add(width);
            _trailingSpace = width;
        }

        // Where this is the first place to break, what has begun before it stays on the line: "aa", then a span holding
        // " bb", have the left side of the span on the line of "aa".
        if (_breaks.PassSpace(box, collapses) || isAlone)
            _begun = 0;
    }

    /// <summary>
    /// Puts white space on the line that <c>white-space</c> keeps. Under <c>pre-wrap</c>, the line breaks after it if more
    /// comes, and it hangs at the end, where it takes no room, nor does the white space before it (CSS Text 3 §4.1.3).
    /// </summary>
    private void AddKeptSpace(CssBox box, double width)
    {
        EndWaitingLine();

        if (_holdsContent && _breaks.MayBreakBeforeKeptSpace(box))
            BreakLine();

        bool hangs = box.WhiteSpace == CssConstants.PreWrap;
        Add(hangs ? -(_trailingSpace ?? 0) : width, width);

        _trailingSpace = null;
        _holdsContent = true;
        _begun = 0;
        _breaks.PassKeptSpace(box);
    }

    /// <summary>
    /// Puts a box in <paramref name="around"/> on the line whole, as an image or an inline-block is, between
    /// <paramref name="least"/> and <paramref name="greatest"/> wide.
    /// </summary>
    internal void AddBox(double least, double greatest, CssBox around) => AddContent(least, greatest, word: null, around);

    private void AddContent(double least, double greatest, CssRect? word, CssBox around)
    {
        ComeToLine();

        if (_holdsContent && _breaks.MayBreakBefore(word) && !FitsInOutdent(word, least))
            BreakLine();

        bool startsPiece = _piece == _start;
        Add(least, greatest);

        if (_text != word?.OwnerBox)
            (_text, _widestOfText) = (word?.OwnerBox, _start);

        if (startsPiece)
            _widestOfText = Math.Max(_widestOfText, _piece);

        _wordEnd = _piece;
        _trailingSpace = null;
        _holdsContent = true;
        _begun = 0;
        _breaks.Pass(word, around);
    }

    /// <summary>
    /// Whether <paramref name="word"/> ends before the edge of its block, on a line that starts further out than that. However
    /// narrow the block is, the line has room for it then, and does not break before it. Browsers go by that within one text,
    /// but break the line from one text to the next.
    /// </summary>
    private bool FitsInOutdent(CssRect? word, double width) =>
        _indent < 0 && word != null && word.OwnerBox == _text && _width + width <= _start;

    /// <summary>Breaks the line at the last place it could, and starts a piece with what has begun since.</summary>
    private void BreakLine()
    {
        EndPiece(_breaks.IsAtEndOfText);
        _piece = _start + _begun;
        _indent = 0;
    }

    /// <summary>Ends the last piece, before what has begun since the line could break.</summary>
    /// <param name="endsText">Whether the line breaks right where the text of the last word ends, or ends itself.</param>
    /// <remarks>
    /// Chromium takes that text for one word, as wide as its widest, and adds what ends after it to that. With 7px of
    /// padding at its right, a link of "aa bbbbb cc" makes a box 47px wide at least, though it is "cc" that has the padding
    /// beside it. Not so on a line that starts further out than its block, which it breaks word by word.
    /// </remarks>
    private void EndPiece(bool endsText)
    {
        double end = _piece - _begun - (_trailingSpace ?? 0);
        _widestPiece = Math.Max(_widestPiece, Math.Max(_start, end));

        if (endsText && _indent >= 0)
            _widestPiece = Math.Max(_widestPiece, _widestOfText + end - _wordEnd);
    }

    /// <summary>
    /// Begins <paramref name="box"/>, an inline box: the line it begins on has its left side, or its right one where its
    /// text runs from right to left (CSS 2.1 §8.6).
    /// </summary>
    internal void Begin(CssBox box)
    {
        double side = CssLineBox.SideEdges(box, right: box.Direction == CssConstants.Rtl);
        Add(side);

        if (HoldsOnlyText(box))
            return;

        _begun += double.IsNaN(side) ? 0 : side;
        _breaks.Enter();
        _inlineBoxes++;
    }

    /// <summary>
    /// Ends <paramref name="box"/>, an inline box: the line it ends on has its other side. A line that breaks after what is
    /// in the box breaks after the box, not in it (CSS Text 3 §5.1).
    /// </summary>
    internal void End(CssBox box)
    {
        Add(CssLineBox.SideEdges(box, right: box.Direction != CssConstants.Rtl));

        if (HoldsOnlyText(box))
            return;

        _begun = 0;
        _breaks.Leave(box);
        _inlineBoxes--;
    }

    /// <summary>Whether <paramref name="box"/> is the text in an element, and no element of its own.</summary>
    private static bool HoldsOnlyText(CssBox box) => box.HtmlTag == null && box.Words.Count > 0;

    /// <summary>Lets the line break here whatever is around it, as at a <c>&lt;wbr&gt;</c>.</summary>
    internal void AddBreak() => _breaks.PassBreak();

    /// <summary>Puts the columns of a table on the line, which does not break between them.</summary>
    internal void AddColumns(double least, double greatest) => Add(least, greatest);

    /// <summary>
    /// Puts something on the line that is no content of it: white space, or the margin, border and padding on one side of an
    /// inline box, which are on the line that the box starts or ends on.
    /// </summary>
    private void Add(double width) => Add(width, width);

    private void Add(double least, double greatest)
    {
        ComeToLine();

        // Text that was never measured, as that of an <object> in inline boxes (Acid2), has no width. It takes no
        // room, and the rest of the line still does.
        if (!double.IsNaN(greatest))
            _width += greatest;

        if (!double.IsNaN(least))
            _piece += least;
    }

    /// <summary>
    /// Ends the line where it waited for something to come in the anonymous block after it (<see cref="StartAnonymousBlock"/>),
    /// whose indent stays for the next.
    /// </summary>
    private void EndWaitingLine()
    {
        if (!_endsBeforeContent)
            return;

        double indent = _indent;
        EndLine();
        _indent = indent;
    }

    /// <summary>Something comes on the line, and the first of a block starts at its indent now.</summary>
    private void ComeToLine()
    {
        EndWaitingLine();

        if (_indent == 0 || _isIndented)
            return;

        _isIndented = true;
        _wasOutdented |= _indent < 0;
        _width += _indent;
        _piece += _indent;

        if (_breaksAfterFloats)
            BreakLine();
    }

    /// <summary>
    /// Starts the line that comes next <paramref name="indent"/> further in than those after it, as the <c>text-indent</c> of a
    /// block does its first (CSS Text 3 §8.1), or further out where it is less than nothing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It counts once anything is on the line, if only an empty inline box, but not where the block begins with another one or
    /// holds nothing but floats. It did not count at all. What is in an indented paragraph inherits the indent, and a box that is
    /// as wide as its content was too narrow for its first line: with 50px, an inline-block holding "aaaa bbbb" was 72px wide and
    /// its text on two lines, where browsers make it 122px wide.
    /// </para>
    /// <para>
    /// A block in an inline box has none here. Its content is laid out on the lines of the block around, which goes through it
    /// without indenting any.
    /// </para>
    /// </remarks>
    internal void IndentFirstLine(double indent) => _indent = _inlineBoxes > 0 ? 0 : indent;

    /// <summary>
    /// Makes the least width enough for something <paramref name="width"/> wide on a line of its own, whatever it adds to the
    /// piece that it is in.
    /// </summary>
    internal void CountAlone(double width) => _widestPiece = Math.Max(_widestPiece, _start + (double.IsNaN(width) ? 0 : width));

    /// <summary>
    /// Puts a float beside the line, between <paramref name="least"/> and <paramref name="greatest"/> wide with its margins.
    /// Where nothing wraps, floats stand side by side with what is on the line, but not one that clears the float before it.
    /// Where there is no room, each is on its own.
    /// </summary>
    /// <remarks>
    /// Browsers let the line break after the floats that it begins with, if text <paramref name="wraps"/> in the box they are in.
    /// What comes next can be on a line without the indent then.
    /// </remarks>
    internal void AddFloat(double least, double greatest, string side, string clear, bool wraps)
    {
        CountAlone(least);

        if (_indent != 0 && wraps && !_holdsContent)
        {
            if (!_isIndented)
                _breaksAfterFloats = true;
            else if (_piece == _start + _indent)
                BreakLine();
        }

        if (_lastFloat != CssConstants.None && (clear == "both" || clear == _lastFloat))
        {
            _clearedFloats = Math.Max(_clearedFloats, _leftFloats + _rightFloats);
            _leftFloats = _rightFloats = 0;
        }

        // Margins that take a float out of the box make no room for the others.
        greatest = greatest > 0 ? greatest : 0;

        if (side == CssConstants.Right)
            _rightFloats += greatest;
        else
            _leftFloats += greatest;

        _lastFloat = side;
    }

    /// <summary>
    /// Puts a block that establishes a formatting context on a line of its own, beside the floats before it, which its
    /// margins may overlap (CSS 2.1 §9.5). Where there is no room, it is below them.
    /// </summary>
    internal void AddBlockBesideFloats(double least, double greatest, double marginLeft, double marginRight)
    {
        _indent = 0;
        Add(marginLeft, marginLeft > 0 ? Math.Max(0, marginLeft - _leftFloats) : marginLeft);
        Add(marginRight, marginRight > 0 ? Math.Max(0, marginRight - _rightFloats) : marginRight);
        Add(least, greatest);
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
        _piece += edges;
    }

    /// <summary>Ends a block, and its last line with it.</summary>
    internal void EndBlock(double outerStart)
    {
        EndLine();
        _start = _width = _piece = outerStart;
    }

    /// <summary>Ends the line with a forced break. That is on the line, which has its indent with no more than that.</summary>
    internal void AddLineBreak()
    {
        ComeToLine();
        EndLine();
    }

    /// <summary>Ends the line, as a block or the end of the content does.</summary>
    private void EndLine()
    {
        double floats = Math.Max(_clearedFloats, _leftFloats + _rightFloats);

        _widest = Math.Max(_widest, Math.Max(_start, _width - (_trailingSpace ?? 0)) + floats);
        _begun = 0;
        EndPiece(endsText: _text != null);

        _width = _piece = _start;
        _text = null;
        _breaks = default;
        _trailingSpace = null;
        _leftFloats = _rightFloats = _clearedFloats = 0;
        _lastFloat = CssConstants.None;
        _holdsContent = _endsBeforeContent = _isIndented = _breaksAfterFloats = false;
        _indent = 0;
    }

    /// <summary>Ends the last line, and returns how wide the widest piece and the widest line are.</summary>
    /// <remarks>
    /// An indent of less than nothing can take the first line back so far that a word after it is wider: "aaaa bbbb" with one of
    /// -50px is 22px wide on its line, and 32px where that breaks. Browsers make the box as wide as the word.
    /// </remarks>
    internal (double Least, double Greatest) End()
    {
        EndLine();
        return (_widestPiece, _wasOutdented ? Math.Max(_widest, _widestPiece) : _widest);
    }
}
