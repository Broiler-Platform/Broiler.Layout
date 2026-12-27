using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// Goes along a line with its content, in document order, and says whether the line may break before what comes next: where
/// there is something to break at (<see cref="SoftWrapOpportunities"/>), and the <c>white-space</c> of the boxes there lets it.
/// </summary>
/// <remarks>
/// <para>
/// CSS Text 3 §5.1 leaves it to the box that white space is in whether a line breaks at it, and where there is none, to the
/// nearest box around what is on both sides. Browsers go by the boxes they come past. This is where Chromium 159 breaks a line,
/// both when it lays one out and when it measures one:
/// </para>
/// <list type="bullet">
/// <item><description>At white space, if a box that wraps holds any of it, also where that collapses into what is before it, or
/// ends right before it. "aa " in a <c>nowrap</c> span stays with "bb" after the span, but not with " bb".</description></item>
/// <item><description>Without white space, as after a hyphen, if the box that the first side is in wraps, or one of those around
/// that which the line comes out into. What the other side is in does not count.</description></item>
/// <item><description>After an image or another box placed whole, if the box around it wraps, whatever comes next.</description></item>
/// <item><description>At a <c>&lt;wbr&gt;</c>, even where nothing wraps.</description></item>
/// </list>
/// </remarks>
internal struct SoftWrapTracker
{
    // The last word, or null after a box placed whole.
    private CssRect? _previous;

    // Whether the line may break here, whatever comes next.
    private bool _mayBreak;

    // Whether the last content is a box placed whole, and the box around that wraps.
    private bool _followsBoxInWrapping;

    // Whether the box around the last content wraps, or one that the line has come out into since.
    private bool _comesFromWrapping;

    // Whether white space came after that, and whether all of it is in the text of the last word, but for what collapses into it.
    private bool _followsSpace;
    private bool _followsOwnSpace;

    // Whether a box that wraps has just ended, with none begun after it.
    private bool _followsEndOfWrapping;

    /// <summary>Whether text wraps in <paramref name="box"/>.</summary>
    internal static bool Wraps(CssBox box) => box.WhiteSpace is not (CssConstants.NoWrap or CssConstants.Pre) && !box.IsUnbrokenRubyBase;

    /// <summary>
    /// Whether the line may break here whatever comes next, once the inline boxes that end here have: it does not break
    /// before their ends.
    /// </summary>
    internal readonly bool MayBreak => _mayBreak;

    /// <summary>
    /// Whether the line may break here, before the inline boxes that begin next, if what comes in them lets it without any
    /// white space.
    /// </summary>
    internal readonly bool MayBreakWithoutSpace => _comesFromWrapping && !_followsSpace;

    /// <summary>
    /// Whether text comes last, with white space after it or without, and not a box placed whole, nor something to break at.
    /// </summary>
    internal readonly bool FollowsText => _previous != null;

    /// <summary>Whether a box placed whole comes last that the line may break right after, before any white space.</summary>
    internal readonly bool FollowsBoxInWrapping => _followsBoxInWrapping;

    /// <summary>
    /// Whether the line may break before <paramref name="next"/>, a word, or a box placed whole where it is null. It holds
    /// content already.
    /// </summary>
    internal readonly bool MayBreakBefore(CssRect? next) =>
        _mayBreak
        || !_followsSpace && _comesFromWrapping
            && (_previous == null || next == null || SoftWrapOpportunities.BetweenWords(_previous, next));

    /// <summary>
    /// Whether the line may break before white space that is kept, in the text box <paramref name="around"/>. It stays with
    /// a word or other white space before it, but where no line breaks after it, one may where a box that wraps has ended.
    /// </summary>
    internal readonly bool MayBreakBeforeKeptSpace(CssBox around) =>
        _mayBreak && !_followsSpace || _followsEndOfWrapping && !Wraps(around);

    /// <summary>
    /// Whether the place to break is right where the text of the last word ends, after the white space in it if there is any,
    /// and not at white space that comes later.
    /// </summary>
    internal readonly bool IsAtEndOfText => _previous != null && (_followsOwnSpace || !_followsSpace);

    /// <summary>Goes past <paramref name="word"/>, or past a box placed whole where it is null, in <paramref name="around"/>.</summary>
    internal void Pass(CssRect? word, CssBox around)
    {
        bool wraps = Wraps(around);
        bool isBox = word is null or { IsImage: true };

        this = new SoftWrapTracker
        {
            _previous = isBox ? null : word,
            _comesFromWrapping = wraps,
            _mayBreak = isBox && wraps,
            _followsBoxInWrapping = isBox && wraps,
        };
    }

    /// <summary>
    /// Goes past <paramref name="word"/> with the white space after it, or past white space that is kept and a word of its own. The
    /// word of a box placed whole, as an image has one, stands for the box.
    /// </summary>
    internal void PassWord(CssRect word)
    {
        if (LineJustification.IsPreservedSpace(word))
        {
            PassKeptSpace(word.OwnerBox);
        }
        else if (SoftWrapOpportunities.IsPlacedWhole(word.OwnerBox))
        {
            Pass(null, word.OwnerBox.ParentBox!);
        }
        else
        {
            Pass(word, word.OwnerBox);

            if (word.HasSpaceAfter)
                PassSpace(word.OwnerBox, collapses: false);
        }
    }

    /// <summary>
    /// Goes past white space that collapses, in the text box <paramref name="around"/>, and returns whether it is what lets
    /// the line break here.
    /// </summary>
    /// <param name="collapses">Whether it does, into white space before it.</param>
    internal bool PassSpace(CssBox around, bool collapses)
    {
        bool couldBreak = _mayBreak;

        _mayBreak |= Wraps(around) || _followsEndOfWrapping && !collapses;
        NoteSpace(around, collapses);
        return _mayBreak && !couldBreak;
    }

    /// <summary>Goes past white space that is kept: the line may break after it, and not at what is before it any more.</summary>
    internal void PassKeptSpace(CssBox around)
    {
        _mayBreak = Wraps(around);
        NoteSpace(around, collapses: false);
    }

    private void NoteSpace(CssBox around, bool collapses)
    {
        _followsOwnSpace = _previous?.OwnerBox == around || _followsOwnSpace && collapses;
        _followsSpace = true;
        _followsEndOfWrapping = false;
    }

    /// <summary>Goes into an inline box.</summary>
    internal void Enter() => _followsEndOfWrapping = false;

    /// <summary>
    /// Comes out of <paramref name="box"/>, an inline box. Out of one that wraps, the line does not come into anything that wraps
    /// again: the last content was in what wraps already, or is before the box, if that is empty.
    /// </summary>
    internal void Leave(CssBox box)
    {
        bool wraps = Wraps(box);

        _followsEndOfWrapping |= wraps;
        _comesFromWrapping |= !wraps && box.ParentBox is { } parent && Wraps(parent);
    }

    /// <summary>Goes past something that puts nothing on the line, and that it may break at, as a <c>&lt;wbr&gt;</c>.</summary>
    internal void PassBreak() => (_mayBreak, _previous, _followsBoxInWrapping) = (true, null, false);
}
