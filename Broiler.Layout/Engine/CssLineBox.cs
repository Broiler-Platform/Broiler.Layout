using Broiler.CSS;
using System;
using System.Collections.Generic;
using System.Drawing;


namespace Broiler.Layout.Engine;

internal sealed class CssLineBox
{
    public CssLineBox(CssBox ownerBox)
    {
        Rectangles = [];
        RelatedBoxes = [];
        Words = [];
        OwnerBox = ownerBox;

        if (OwnerBox.LineBoxes.Count > 0)
            ContentStart = OwnerBox.LineBoxes[^1].ContentStart + OwnerBox.LineBoxes[^1].ContentCount;

        OwnerBox.LineBoxes.Add(this);
        Justification = LineJustification.For(ownerBox);
    }

    public List<CssBox> RelatedBoxes { get; }
    public List<CssRect> Words { get; }
    public CssBox OwnerBox { get; }
    public Dictionary<CssBox, RectangleF> Rectangles { get; }

    /// <summary>
    /// The inline boxes on the line whose box is not their rectangle in <see cref="Rectangles"/>, as they hold no text of
    /// their own that it would go by.
    /// </summary>
    internal Dictionary<CssBox, FontBoxEdges> FontBoxes { get; } = [];

    /// <summary>
    /// The inline boxes the flow put on the line with nothing in them, in the order it put them
    /// there, each at its <see cref="CssBoxProperties.Location"/>: the left of its content, at the
    /// top of the line.
    /// </summary>
    /// <remarks>
    /// They are not in <see cref="Rectangles"/> while the line is laid out, since a rectangle
    /// would make a line holding nothing else count as content (CssLayoutEngine.FlowBox); they get
    /// theirs once the line's baseline is placed (CssLayoutEngine.PlaceEmptyInlineBoxes).
    /// </remarks>
    internal List<EmptyInlineBox> EmptyInlineBoxes { get; } = [];

    /// <summary>
    /// How wide the collapsible white space is that ends what the flow has put on the line so far,
    /// after the last word or box it placed on it whole, or null when the line ends in none.
    /// </summary>
    /// <remarks>
    /// Whether there is a space is not for its width to say: a negative <c>word-spacing</c> makes one
    /// 0 wide, or less.
    /// </remarks>
    internal double? TrailingSpace { get; set; }

    /// <summary>
    /// How many inline boxes the flow had opened on the line (<see cref="Openings"/>) when it came to the
    /// last word, box placed whole or collapsible space on it, one that collapses included. Where the line
    /// breaks after that, a box opened since is not on it.
    /// </summary>
    internal int OpeningsBeforeBreak { get; private set; }

    /// <summary>
    /// How many words and boxes placed whole the flow has put on the line, not counting the forced
    /// break that starts it.
    /// </summary>
    internal int ContentCount { get; private set; }

    /// <summary>
    /// How many of them the flow had put on the lines before this one. With <see cref="ContentCount"/>
    /// it tells what is on the line (<see cref="SettledLineHeights"/>).
    /// </summary>
    internal int ContentStart { get; }

    /// <summary>
    /// The box placed whole that is the last of the words and boxes the flow has put on the line, or null where that is
    /// a word, or a space that its <c>white-space</c> keeps.
    /// </summary>
    internal CssBox? LastBox { get; private set; }

    /// <summary>
    /// The inline boxes the flow opened on the line, in the order it opened them, and what it had
    /// put on the line when it did (CssLayoutEngine.CarryOpenedInlineBoxes).
    /// </summary>
    internal List<InlineBoxOpening> Openings { get; } = [];

    // Where the line may break after what the flow has put on it.
    private SoftWrapTracker _breaks;

    /// <summary>Where the line may break after what the flow has put on it.</summary>
    internal SoftWrapTracker Breaks => _breaks;

    // How many inline boxes the flow had opened when it came to the last word or box placed whole, and where the white space after
    // that begins, if there is any, which text box begins it, and whether a box that wraps holds some of it.
    private int _openingsBeforeContent;
    private double _spaceStart;
    private CssBox? _spaceBox;
    private bool _spaceWraps;

    /// <summary>
    /// Whether the line holds content and may break before <paramref name="next"/>, a word, or a box placed whole where it is
    /// null. After text, the flow breaks it before a word also where <see cref="CssLayoutEngine.MayBreakBetweenTexts"/> lets it.
    /// </summary>
    internal bool MayBreakBefore(CssRect? next) => ContentCount > 0
        && (_breaks.MayBreak || (LineJustification.IsPreservedSpace(next)
            ? _breaks.MayBreakBeforeKeptSpace(next!.OwnerBox) : _breaks.MayBreakBefore(next)));

    /// <summary>Notes that the flow opened an inline box on the line, or came to white space between two boxes.</summary>
    internal void Open(InlineBoxOpening opening)
    {
        Openings.Add(opening);

        if (!SoftWrapOpportunities.IsCollapsedSpace(opening.Box))
            _breaks.Enter();
    }

    /// <summary>Notes that the flow is through with <paramref name="box"/>, which it had opened.</summary>
    internal void Close(CssBox box)
    {
        if (!SoftWrapOpportunities.IsCollapsedSpace(box))
            _breaks.Leave(box);
    }

    /// <summary>
    /// Notes that the flow came to something that puts nothing on the line, and that it may break at
    /// (<see cref="SoftWrapOpportunities.IsBreakWithoutContent"/>).
    /// </summary>
    internal void PassBreak() => _breaks.PassBreak();

    /// <summary>
    /// The floats the flow came to on the line, in that order, beside it or to go below it
    /// (<see cref="InlineFloats"/>).
    /// </summary>
    internal List<FloatOnLine> Floats { get; } = [];

    /// <summary>
    /// The absolutely and fixed positioned boxes the flow came to on the line, in that order, with their
    /// places on it (<see cref="InlineStaticPositions"/>).
    /// </summary>
    internal List<OutOfFlowBox> OutOfFlowBoxes { get; } = [];

    /// <summary>
    /// Whether the line runs from right to left. The flow lays such a line out from left to right too, as its
    /// mirror image, with the right side of each box first, and it is mirrored once it is aligned
    /// (CssLayoutEngine.ApplyRightToLeftOnLine).
    /// </summary>
    /// <remarks>
    /// With <c>unicode-bidi: plaintext</c> the text on the line says so. Until that is flowed, the line is taken
    /// to run as the first text in its block does.
    /// </remarks>
    internal bool IsRightToLeft { get; set; }

    /// <summary>
    /// Whether what is on the line is not in the order of its text, nor in the opposite one: some of it runs from left to
    /// right, and some from right to left (<see cref="BidiParagraphs"/>).
    /// </summary>
    internal bool IsReordered { get; set; }

    /// <summary>
    /// Whether the line ends because what comes next did not fit on it, and not at a forced break or with
    /// its block.
    /// </summary>
    internal bool IsWrapped { get; set; }

    /// <summary>
    /// The margin, border and padding of <paramref name="box"/> on the side the flow comes to first on the
    /// line: the left, and on a line that runs from right to left the right (CSS 2.1 §8.6).
    /// </summary>
    /// <remarks>
    /// An annotation in a ruby reaches over the text before it, but not out of the line.
    /// </remarks>
    internal double EdgesBefore(CssBox box) => SideEdges(box, right: IsRightToLeft)
        + (box.RubyColumn is { } column && ContentCount == 0 ? column.OverhangBefore(IsRightToLeft) : 0);

    /// <summary>Those on the other side, which the flow comes to last (<see cref="EdgesBefore"/>).</summary>
    internal double EdgesAfter(CssBox box) => SideEdges(box, right: !IsRightToLeft);

    /// <summary>The margin, border and padding of <paramref name="box"/> on its right, or on its left.</summary>
    internal static double SideEdges(CssBox box, bool right) => right
        ? box.ActualMarginRight + box.ActualBorderRightWidth + box.ActualPaddingRight
        : box.ActualMarginLeft + box.ActualBorderLeftWidth + box.ActualPaddingLeft;

    /// <summary>
    /// What justifying the line has to know of what the flow puts on it; null on the lines of a block
    /// that justifies none.
    /// </summary>
    internal LineJustification? Justification { get; }

    /// <summary>Notes that the flow put <paramref name="word"/> on the line, with the space after it.</summary>
    internal void ReportContent(CssRect word)
    {
        ReportContent(word.HasSpaceAfter && CssLayoutEngine.CollapsesSpaces(word.OwnerBox) ? word.ActualWordSpacing : null);
        Justification?.Add(word);
        _breaks.PassWord(word);

        if (word.HasSpaceAfter)
            Justification?.AddSpace();
    }

    /// <summary>Notes that the flow put <paramref name="box"/> on the line whole, where its rectangle is.</summary>
    internal void ReportContent(CssBox box)
    {
        ReportContent(trailingSpace: null, box);
        Justification?.Add(box, Rectangles[box].X);
        _breaks.Pass(null, box.ParentBox!);
    }

    /// <summary>
    /// Notes that the flow put a space on the line that the <c>white-space</c> of <paramref name="box"/>, the text box it is
    /// in, keeps.
    /// </summary>
    internal void ReportKeptSpace(CssBox box)
    {
        ReportContent(trailingSpace: null);
        Justification?.AddSpace();
        _breaks.PassKeptSpace(box);
    }

    private void ReportContent(double? trailingSpace, CssBox? box = null)
    {
        ContentCount++;
        LastBox = box;
        TrailingSpace = trailingSpace;
        OpeningsBeforeBreak = _openingsBeforeContent = Openings.Count;
    }

    /// <summary>
    /// Puts a collapsible space <paramref name="width"/> wide on the line, after what is there, and
    /// returns how much room it takes. <paramref name="box"/> is the text box it is in, and <paramref name="x"/> where the flow
    /// is.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Text 3 §4.1.1: a collapsible space after another one collapses to nothing, also outside
    /// the inline box the first is in. Both were kept where an element's edge was between them: "b"
    /// stood 24px in after "a &lt;b&gt; b&lt;/b&gt;", "&lt;a&gt;a &lt;/a&gt; b" and "a
    /// &lt;i&gt;&lt;/i&gt; b" in a font whose characters are 8px wide, where browsers put it 16px in.
    /// A space that <c>pre</c>, <c>pre-wrap</c> or <c>break-spaces</c> keeps is content
    /// (<see cref="ReportKeptSpace"/>), and one after it does not collapse.
    /// </para>
    /// <para>
    /// §4.1.3: nor does one take room at the start of a line, where it is removed, whatever empty
    /// inline boxes, box boundaries and boxes out of the flow come before it. It was kept there:
    /// after an empty named anchor starting a paragraph its words stood a space in, where browsers
    /// start them at its edge, and a right-to-left line, which is mirrored with the anchor
    /// (ApplyRightToLeftOnLine), ended a space short of its edge.
    /// </para>
    /// </remarks>
    internal double AddCollapsibleSpace(CssBox box, double width, double x)
    {
        if (ContentCount == 0)
            return 0;

        OpeningsBeforeBreak = Openings.Count;
        _breaks.PassSpace(box, collapses: TrailingSpace != null);

        if (TrailingSpace != null)
        {
            _spaceWraps |= SoftWrapTracker.Wraps(box);
            return 0;
        }

        (TrailingSpace, _spaceStart, _spaceBox, _spaceWraps) = (width, x, box, SoftWrapTracker.Wraps(box));
        Justification?.AddSpace();
        return width;
    }

    /// <summary>
    /// What begins the next line, where this one breaks before content in <paramref name="inner"/>: the first
    /// inline box (<see cref="Openings"/>) or box out of the flow (<see cref="OutOfFlowBoxes"/>) at the end of
    /// this line that goes along. All that comes after it does too, as far from it as it is here. Null when
    /// nothing goes along but the content.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS Text 3 §5: the line breaks at the soft wrap opportunity the white space ending it gives. An inline
    /// box that opens after that begins the next line, when it holds the content or a box out of the flow. One
    /// that ends with neither in it stays, and so does a box out of the flow right after the white space. White
    /// space in an inline box collapses there (§4.1.1), and a box out of the flow after it still stays: the
    /// inline box is on both lines then.
    /// </para>
    /// <para>
    /// White space that does not fit hangs at the end of the line, and no box out of the flow after it stays.
    /// But an inline box does that has more white space in it before the content, an inline box that ends
    /// with nothing in it, or a float, which stays with it. A float that comes after what begins the next line
    /// goes along otherwise (<see cref="InlineFloats.TakeBack"/>).
    /// </para>
    /// <para>
    /// After a box placed whole, the line can also break right there, before any white space. So it does where the white space is
    /// in what does not wrap, or comes past the end of the line. All that opens after the box goes along then, and the white space
    /// is removed. In a 60px block, a 50px inline-block and a link that begins with a space and holds another are on two lines,
    /// and the link is on the second with its left padding, which was on neither.
    /// </para>
    /// <para>
    /// This follows Chromium 159, which does so in all but one of the arrangements of up to five spaces, starts
    /// and ends of inline boxes, and boxes out of the flow, that it breaks the line in after the first space.
    /// With floats among them it is the same, but where white space of its own, between two inline boxes, fits
    /// on the line only without the float after it: Chromium takes that float along, and it stays here.
    /// </para>
    /// </remarks>
    /// <returns>
    /// Where that is on this line, the first of <see cref="Openings"/> and of <see cref="OutOfFlowBoxes"/>
    /// to go along, and how much white space comes after that, which is removed.
    /// </returns>
    internal (double X, int FirstOpening, int FirstOutOfFlow, double Space)? StartOfNextLine(CssBox inner, double lineRight)
    {
        int opening = Openings.Count, outOfFlow = OutOfFlowBoxes.Count;
        bool breaksAtBox = TrailingSpace != null && _breaks.FollowsBoxInWrapping && (!_spaceWraps || _spaceStart > lineRight);

        while (opening > 0 && IsAfterBreak(Openings[opening - 1].ContentBefore, Openings[opening - 1].SpaceBefore))
            opening--;

        while (outOfFlow > 0 && IsAfterBreak(OutOfFlowBoxes[outOfFlow - 1].ContentBefore, OutOfFlowBoxes[outOfFlow - 1].SpaceBefore))
            outOfFlow--;

        bool startsOutOfFlow = outOfFlow < OutOfFlowBoxes.Count && OutOfFlowBoxes[outOfFlow].OpeningsBefore == opening;

        if (opening == Openings.Count && !startsOutOfFlow)
            return null;

        // Whether the white space fits is for where the first of all that comes after it is, floats too.
        double startX = startsOutOfFlow ? OutOfFlowBoxes[outOfFlow].X : Openings[opening].X;

        if (Floats.Find(box => IsAfterBreak(box.ContentBefore, box.SpaceBefore)) is { } firstFloat
            && firstFloat.OpeningsBefore <= opening && firstFloat.OutOfFlowBefore <= outOfFlow)
        {
            startX = firstFloat.X;
        }

        bool spaceFits = TrailingSpace == null || breaksAtBox || startX <= lineRight;

        // What comes before a box out of the flow that stays, stays with it.
        int staying = OutOfFlowBoxes.FindLastIndex(box => breaksAtBox
            ? box.OpeningsBefore <= _openingsBeforeContent
            : !box.FollowsOpening && (box.SpaceBefore == null || box.X <= lineRight));

        if (staying >= outOfFlow)
        {
            opening = Math.Max(opening, OutOfFlowBoxes[staying].OpeningsBefore);
            outOfFlow = staying + 1;
        }

        // The first box out of the flow to go along, or else the content, takes the inline boxes it is in along.
        var first = outOfFlow < OutOfFlowBoxes.Count ? OutOfFlowBoxes[outOfFlow] : null;
        var held = first?.Box ?? inner;
        int end = first?.OpeningsBefore ?? Openings.Count;

        if (spaceFits)
        {
            while (opening < end && !Holds(opening))
                opening++;
        }
        else
        {
            int after = Math.Max(opening, first?.OpeningsBeforeBreak ?? OpeningsBeforeBreak);

            if (Floats.FindLast(box => box.OutOfFlowBefore <= outOfFlow) is { } lastFloat)
                after = Math.Max(after, lastFloat.OpeningsBefore);

            for (opening = end; opening > after && Holds(opening - 1);)
                opening--;
        }

        return opening < end ? (Openings[opening].X, opening, outOfFlow, SpaceAfter(Openings[opening].SpaceBefore))
            : first != null ? (first.X, end, outOfFlow, SpaceAfter(first.SpaceBefore))
            : null;

        // Since the white space the line breaks at, or since its content where it breaks without any.
        bool IsAfterBreak(int contentBefore, double? spaceBefore) =>
            contentBefore == ContentCount && (spaceBefore != null || TrailingSpace == null || breaksAtBox);

        double SpaceAfter(double? spaceBefore) => spaceBefore == null ? TrailingSpace ?? 0 : 0;

        // White space in what does not wrap is not left at the end of this line, and takes the inline boxes it is in along.
        bool Holds(int i) => Openings[i].Box == held || CssLayoutEngine.IsInside(held, Openings[i].Box)
            || breaksAtBox && !_spaceWraps && CssLayoutEngine.IsInside(_spaceBox!, Openings[i].Box);
    }

    /// <summary>What the flow has put on the line so far, for <see cref="RestoreFlowState"/>.</summary>
    internal FlowState SaveFlowState() =>
        new(ContentCount, LastBox, TrailingSpace, Openings.Count, OpeningsBeforeBreak, _openingsBeforeContent, _breaks, Justification?.Save() ?? default);

    /// <summary>
    /// Takes the line back to what the flow had put on it before it laid out a box out of the flow
    /// there: its words, white space and inline boxes are no part of the line.
    /// </summary>
    internal void RestoreFlowState(FlowState state)
    {
        ContentCount = state.ContentCount;
        LastBox = state.LastBox;
        TrailingSpace = state.TrailingSpace;
        OpeningsBeforeBreak = state.OpeningsBeforeBreak;
        _openingsBeforeContent = state.OpeningsBeforeContent;
        _breaks = state.Breaks;

        if (Openings.Count > state.Openings)
            Openings.RemoveRange(state.Openings, Openings.Count - state.Openings);

        Justification?.Restore(state.Justification);
    }

    internal readonly record struct FlowState(
        int ContentCount, CssBox? LastBox, double? TrailingSpace, int Openings, int OpeningsBeforeBreak,
        int OpeningsBeforeContent, SoftWrapTracker Breaks,
        LineJustification.State Justification);

    /// <summary>
    /// The top of the line, where the flow put it, before vertical alignment moved what is on it;
    /// null for a line made outside the flow.
    /// </summary>
    /// <remarks>
    /// What is on a line does not say where the line starts once it is aligned: an image stands
    /// on the strut's baseline from the start, and an inline-block moves down to it, below the
    /// line's top, when no text on the line starts there.
    /// </remarks>
    internal double? FlowTop { get; set; }

    /// <summary>
    /// The left edge of the line when the flow began it: that of the block, or of the floats before the
    /// line. The first line's <c>text-indent</c> comes after it.
    /// </summary>
    internal double FlowLeft { get; set; }

    /// <summary>
    /// How much of the line's width the floats at its left take that the flow has come to since it began
    /// the line. The flow goes on along the line as it began it, with a right edge that is as much closer,
    /// and once it is through, what is on the line moves right by this.
    /// </summary>
    /// <remarks>
    /// A left float shortens the whole line it is on, and what came before it there moves over too (CSS 2.1
    /// §9.5): after "aaa", an 80px left float and "bbb", the line begins with "aaa", 80px in.
    /// </remarks>
    internal double FloatShift { get; set; }

    /// <summary>
    /// Where <c>ApplyVerticalAlignment</c> put the line's baseline, and where moving the line or
    /// the box it belongs to has taken it since; null before the alignment has put it, or for a
    /// line with nothing on it. An empty line that a <c>&lt;br&gt;</c> makes has one, too: where the
    /// text would stand (<see cref="EmptyLineBreak"/>).
    /// </summary>
    internal double? Baseline { get; set; }

    /// <summary>The annotations over and under its text.</summary>
    internal RubyLine? Ruby { get; set; }

    /// <summary>
    /// The bottom of the line, once what is on it is aligned and the line has moved below the one
    /// above it: the bottom of its lowest box, or of its strut (CSS 2.1 §10.8.1). Null for a line with
    /// nothing on it, and for one that holds an item of a flex column.
    /// </summary>
    /// <remarks>
    /// A float that does not fit beside what is on its line goes below the line (CSS 2.1 §9.5.1),
    /// which is here, not at the next line's top: that line may be moved further down, past floats
    /// it does not fit beside.
    /// <para>
    /// It went below where the flow had ended the line, which is before the alignment, and for the
    /// block's last line after the flow had taken up the block's <c>height</c>, or gone back to its
    /// top where it is absolutely positioned. In a block with <c>height: 200px</c>, a float that did
    /// not fit beside a line of 16px text went 200px down, to the bottom of the block, where browsers
    /// put it 16px down. In an absolutely positioned block it went beside the line, and then to where
    /// the text ended that wrapped there; and below text lowered by 10px it covered the text.
    /// </para>
    /// </remarks>
    internal double? SettledBottom { get; set; }

    /// <summary>The <c>&lt;br&gt;</c> that makes this line, an empty one, or null for any other line.</summary>
    internal CssBox? EmptyLineBreak { get; set; }

    /// <summary>
    /// How far below its <see cref="Baseline"/> the line ends. The baseline moves with the box that the line is in, and
    /// <see cref="SettledBottom"/> does not, so this says where the line ends after that. Null where that is.
    /// </summary>
    internal double? BelowBaseline { get; set; }

    /// <summary>
    /// The bottom of the line where the flow ended it, before vertical alignment moved what is on it: the
    /// lowest the flow had reached when it began the next line, or when it ended. Null for a line made
    /// outside the flow.
    /// </summary>
    /// <remarks>
    /// So far down the line goes by the floats beside it when it is aligned, before <see cref="SettledBottom"/>
    /// is known.
    /// </remarks>
    internal double? FlowBottom { get; set; }

    /// <summary>
    /// How far the line's top has moved down since the flow put it at <see cref="FlowTop"/>: by as
    /// much as content raised above the lines before it moved them (CSS2.1 §10.8.1). It is set before the
    /// line is aligned, which goes by the floats beside it there.
    /// </summary>
    internal double RestackTop { get; set; }

    /// <summary>
    /// How far the line's bottom has moved down since vertical alignment placed what is on it:
    /// <see cref="RestackTop"/>, and as much again as content raised above the line's own top.
    /// </summary>
    internal double RestackBottom { get; set; }

    /// <summary>
    /// How far the floats beside the line reach into its block from the left (CSS 2.1 §9.5), where layout
    /// has put the line; 0 where there is none.
    /// </summary>
    /// <remarks>
    /// The floats can say it only as long as nothing has moved. An offset moves a block with its lines and the
    /// floats in it, but not <see cref="FlowTop"/>, nor the floats outside the block, and what is on the line
    /// keeps to the room it was laid out in: with <c>top: 100px</c>, a line stays as short as it was beside a
    /// float before its block.
    /// </remarks>
    internal double FloatsAtLeft { get; set; }

    /// <summary>How far they reach into it from the right (see <see cref="FloatsAtLeft"/>).</summary>
    internal double FloatsAtRight { get; set; }

    public double LineBottom
    {
        get
        {
            double bottom = 0;

            foreach (var rect in Rectangles)
                bottom = Math.Max(bottom, rect.Value.Bottom);

            return bottom;
        }
    }

    internal void ReportExistanceOf(CssRect word)
    {
        if (word.Line != this)
        {
            word.Line = this;
            Words.Add(word);
        }

        // Words come box by box, so the last box is nearly always the one.
        if ((RelatedBoxes.Count == 0 || RelatedBoxes[^1] != word.OwnerBox) && !RelatedBoxes.Contains(word.OwnerBox))
            RelatedBoxes.Add(word.OwnerBox);
    }

    internal List<CssRect> WordsOf(CssBox box)
    {
        List<CssRect> r = [];

        foreach (CssRect word in Words)
            if (word.OwnerBox.Equals(box))
                r.Add(word);

        return r;
    }

    internal void UpdateRectangle(CssBox box, double x, double y, double r, double b)
    {
        double leftspacing = box.ActualBorderLeftWidth + box.ActualPaddingLeft;
        double rightspacing = box.ActualBorderRightWidth + box.ActualPaddingRight;
        double topspacing = box.ActualBorderTopWidth + box.ActualPaddingTop;
        double bottomspacing = box.ActualBorderBottomWidth + box.ActualPaddingBottom;

        // What the box holds reaches as high and as low in the inline box around it as it does in
        // this one: its own vertical padding and border lie outside its content area and take no
        // part in its parent's (CSS2.1 §10.6.1), where its horizontal ones take up the parent's line.
        // Carried out with the rest, they grew every inline box around it by as much, so a link
        // with no padding holding one with 10px painted 10px above and below its words.
        double contentTop = y;
        double contentBottom = b;

        var (hasLeft, hasRight) = SidesOnLine(box);

        if (hasLeft || box.IsImage)
            x -= leftspacing;

        if (hasRight || box.IsImage)
            r += rightspacing;

        if (!box.IsImage)
        {
            y -= topspacing;
            b += bottomspacing;
        }

        if (!Rectangles.TryGetValue(box, out RectangleF f))
        {
            Rectangles.Add(box, RectangleF.FromLTRB((float)x, (float)y, (float)r, (float)b));
        }
        else
        {
            Rectangles[box] = RectangleF.FromLTRB(
                (float)Math.Min(f.X, x), (float)Math.Min(f.Y, y),
                (float)Math.Max(f.Right, r), (float)Math.Max(f.Bottom, b));
        }

        // An inline box's rectangle is part of the rectangles of the inline boxes it sits in, up to
        // the block this line belongs to and not into it. That block can itself be inline-level, an
        // inline-block or an absolutely positioned inline box laid out as a block, with its content
        // on lines of its own. Bubbling into it gave it a rectangle on its own line, as though it
        // were its own inline content, reaching out to its border edge: its lines then reached above
        // its content box by its top padding and border, and were moved down by as much, the box
        // with them. A `display: inline-block; padding: 40px` box holding a word came out 40px low
        // and 139px tall, where it is 96px tall at the top of its line. The inline boxes around it
        // got their rectangles from its lines too; CssLayoutEngine.BubbleAtomicInlineRectangles
        // gives them theirs on the line it sits on.
        //
        // It holds their margins, too (CSS 2.1 §9.4.2, see UpdateRectangleAlongLine).
        if (box.ParentBox != null && box.ParentBox.IsInline && box.ParentBox != OwnerBox)
        {
            UpdateRectangle(box.ParentBox,
                hasLeft ? x - OuterMargin(box.ActualMarginLeft) : x, contentTop,
                hasRight ? r + OuterMargin(box.ActualMarginRight) : r, contentBottom);
        }
    }

    /// <summary>
    /// Gives <paramref name="box"/>, an inline box holding nothing on the line, its rectangle there:
    /// from <paramref name="x"/> to <paramref name="r"/>, the edges of its content, with its padding
    /// and border around them, and as tall as the content area <paramref name="contentArea"/> gives
    /// it. The inline boxes around it take it in along the line only.
    /// </summary>
    /// <remarks>
    /// <para>
    /// CSS 2.1 §10.6.1: an inline box's content area is as tall as its own font, whatever it holds.
    /// An inline box around the box keeps the height what else it holds on the line gives it, and
    /// one holding nothing else there gets its own content area. Fitted to the box as
    /// <see cref="UpdateRectangle"/> fits them to a word, a span of 16px text around an empty span in
    /// a 40px font was 46.4px tall, where browsers keep it 17px tall.
    /// </para>
    /// <para>
    /// One that takes no room on the line, and holds what it does on a later line, gets no
    /// rectangle here: browsers leave such a piece of it out of <c>getBoundingClientRect</c> and
    /// hit testing, and a link starting with an empty span at the end of a full line, its text
    /// wrapped to the next, was found across both lines, over the words of the first. The boxes
    /// around it still take it in: skipped with it, a link with <c>padding-left: 5px</c> around such
    /// a box had no piece on the line, and its padding was not drawn there, where browsers draw it.
    /// </para>
    /// <para>
    /// CSS 2.1 §9.4.2: the horizontal margins of the boxes on a line are respected between them, so
    /// an inline box's content holds the margin boxes of the inline boxes in it, and each box passes
    /// its margins at its edges on the line to the box around it. They were left out, so a link
    /// starting with an empty span with <c>margin-left: 5px</c> started at the span's border, 5px
    /// after browsers start it.
    /// </para>
    /// </remarks>
    internal void UpdateRectangleAlongLine(
        CssBox box, double x, double r, Func<CssBox, (double Top, double Bottom)> contentArea)
    {
        var (hasLeft, hasRight) = SidesOnLine(box);

        if (hasLeft)
            x -= box.ActualBorderLeftWidth + box.ActualPaddingLeft;

        if (hasRight)
            r += box.ActualBorderRightWidth + box.ActualPaddingRight;

        if (Rectangles.TryGetValue(box, out RectangleF f))
        {
            Rectangles[box] = RectangleF.FromLTRB(
                (float)Math.Min(f.X, x), f.Top, (float)Math.Max(f.Right, r), f.Bottom);
        }
        else if (r > x || box.LastHostingLineBox == this || box.LastHostingLineBox == null)
        {
            var (top, bottom) = contentArea(box);
            Rectangles.Add(box, RectangleF.FromLTRB(
                (float)x, (float)(top - box.ActualBorderTopWidth - box.ActualPaddingTop),
                (float)r, (float)(bottom + box.ActualBorderBottomWidth + box.ActualPaddingBottom)));
        }

        if (box.ParentBox != null && box.ParentBox.IsInline && box.ParentBox != OwnerBox)
        {
            UpdateRectangleAlongLine(box.ParentBox,
                hasLeft ? x - OuterMargin(box.ActualMarginLeft) : x,
                hasRight ? r + OuterMargin(box.ActualMarginRight) : r,
                contentArea);
        }
    }

    /// <summary>
    /// Whether <paramref name="box"/>, an inline box, has its left and its right side on the line. One that
    /// goes on over several lines has the left on the first of them and the right on the last, and where the
    /// lines run from right to left the other way round (CSS 2.1 §8.6).
    /// </summary>
    internal (bool Left, bool Right) SidesOnLine(CssBox box)
    {
        bool starts = box.FirstHostingLineBox == this, ends = box.LastHostingLineBox == this;
        return IsRightToLeft ? (ends, starts) : (starts, ends);
    }

    /// <summary>
    /// The room a margin takes outside a box's border on its line. A negative one takes room back:
    /// the box around starts where the margin does, and the box's border sticks out before it, as an
    /// icon hung before a link's text by a negative margin does in browsers.
    /// </summary>
    private static double OuterMargin(double margin) => double.IsNaN(margin) ? 0 : margin;

    /// <summary>
    /// Projects this line's per-box rectangles onto the boxes, as the per-line map
    /// the paint walker and <c>FragmentTreeBuilder</c> read back.
    /// </summary>
    /// <remarks>
    /// The write overwrites rather than inserts, because the projection has to be
    /// idempotent: a line box can reach this twice. <c>CreateLineBoxes</c> empties
    /// <see cref="CssBox.LineBoxes"/> when it starts, so a layout pass that lands
    /// inside another one for the same block — a host callback made from inside the
    /// flow (text measurement, an image that completes synchronously) that re-enters
    /// <c>PerformLayout</c> — leaves the inner pass's already-assigned lines in the
    /// list, and the outer pass then walks the same list and re-projects them. An
    /// insert throws <see cref="ArgumentException"/> on the second one, which
    /// <c>PerformLayout</c> catches as a layout error, so the block loses the rest of
    /// its lines and everything below it lays out from a half-finished pass. The
    /// outer pass has just recomputed each line's rectangles (BubbleRectangles and
    /// vertical alignment run immediately before this), so overwriting is also what
    /// leaves the boxes agreeing with the line boxes they came from.
    /// </remarks>
    internal void AssignRectanglesToBoxes()
    {
        foreach (CssBox b in Rectangles.Keys)
            b.Rectangles[this] = Rectangles[b];
    }

    internal void SetBaseLine(CssBox b, double baseline)
    {
        //TODO: Aqui me quede, checar poniendo "by the" con un font-size de 3em
        List<CssRect> ws = WordsOf(b);

        if (!Rectangles.TryGetValue(b, out RectangleF r))
            return;

        // CSS 2.1 §10.8.1: For inline-block boxes, vertical-align adjusts
        // the position of the entire atomic box.  Move the box's rectangle
        // and its Location/ActualBottom directly.
        //
        // An inline flex, grid or table container is an atomic box too, moved here as a whole. It
        // was left where the flow put it, at the top of the line, whatever its alignment.
        //
        // An image is none of these, whatever its `display` says: that is about how a box lays its
        // content out, and an image has none (CSS Display 3 §2). The flow puts an image's word on the
        // line, and not its box, which gets its place and its size below. Moved here, the box got a
        // top and a height, and no left edge and no width: script found a 20px wide image with
        // `display: inline-block; vertical-align: top` 0px wide at the left edge of the page.
        if (!b.IsImage && b.Display is CssConstants.InlineBlock or "inline-flex" or "inline-grid" or CssConstants.InlineTable)
        {
            bool usesDefaultBaseline = string.IsNullOrEmpty(b.VerticalAlign)
                || b.VerticalAlign == CssConstants.Baseline;

            // The default `baseline` case used to return here, on the premise — written down in
            // the <img> branch below — that an inline-block's flow position is already on the
            // baseline. It is not: the flow puts it at the top of the line, exactly like an image.
            // That is only harmless while the box's baseline really is at its top, so the boxes
            // this skipped came out top-aligned; two inline-blocks of different heights on one
            // line, and an inline <svg> beside a taller one, sat with their tops flush instead of
            // their bottoms. A box whose baseline is its bottom margin edge
            // (CssBox.UsesBottomMarginEdgeBaseline) is moved here, and so is one with a line of
            // text in it, whose baseline is that line's (CssLayoutEngine.LastLineBaseline). Any
            // other keeps the position it has always had.
            if (b.Display == CssConstants.InlineBlock
                && usesDefaultBaseline && !b.UsesBottomMarginEdgeBaseline && CssLayoutEngine.LastLineBaseline(b) == null)
            {
                return;
            }

            double inlineBlockShift = baseline - r.Top;
            if (Math.Abs(inlineBlockShift) > 0.01)
            {
                // Moving the box has to move what is in it. Descendant positions are absolute, so
                // rewriting this box's own rectangle and Location alone left its content behind —
                // which no existing case noticed only because an inline-block being aligned had
                // nothing inside it to leave. OffsetTopInFlow walks the subtree, and leaves what is
                // placed in a box further out, as an image at the top of the page; Location and
                // ActualBottom are then set to the aligned position, as they were before, because
                // the box's own placement is what the rest of the pass reads back.
                b.OffsetTopInFlow(inlineBlockShift);
                Rectangles[b] = new RectangleF(r.X, (float)baseline, r.Width, r.Height);
                b.Location = new PointF(b.Location.X, (float)baseline);
                b.ActualBottom = baseline + r.Height;
            }
            return;
        }

        // CSS2.1 §10.8: an inline replaced element is an atomic box too, and aligning it means
        // moving the box — paint reads an <img>'s geometry off the box (FragmentTreeBuilder reads
        // Location/ActualBottom and only the *source* rect off the word), so moving the word alone
        // moved nothing on screen. An image is placed by the flow at the line's top and always
        // needs this: a 30px and a 90px image on one line came out top-aligned rather than
        // standing on a shared baseline. The same is true of an atomic inline-block, which the
        // branch above now moves for the same reason. Re-running the alignment is
        // idempotent, because an atomic box that has been moved reports the same baseline it was
        // aligned to.
        if (b.IsImage)
        {
            double shift = baseline - r.Top;
            if (Math.Abs(shift) > 0.01)
            {
                Rectangles[b] = new RectangleF(r.X, (float)baseline, r.Width, r.Height);
                foreach (var word in ws)
                    word.Top += shift;
            }

            // The box stands where its rectangle does, moved or not, and is as wide and as tall.
            // It was put there only when the alignment moved it, so an image the flow had already
            // stood on the baseline, one beside text or alone on its line, kept the place the box
            // had before its line was laid out, the page's top-left corner. Only its top and
            // height were set: script, which reads the box in preference to the line's rectangle
            // once the box has a size, found an image beside text at the left edge of the page,
            // 0px wide.
            b.Location = new PointF(r.X, (float)baseline);
            b.Size = new SizeF(r.Width, r.Height);
            return;
        }

        //Save top of words related to the top of rectangle
        double gap = 0f;

        if (ws.Count > 0)
        {
            gap = ws[0].Top - r.Top;
        }
        else
        {
            CssRect? firstw = CssBoxHelper.FirstWordOccourence(b, this);

            if (firstw != null)
                gap = firstw.Top - r.Top;
        }

        // The `baseline` parameter is the desired word.Top (visual text
        // top coordinate) already computed by ApplyVerticalAlignment.
        double newtop = baseline;

        // An inline box's rectangle on this line goes where its words go. It was moved only for a
        // box inside a taller inline box, so one in the block itself stayed at the top of the line
        // when the baseline brought its words down, and getBoundingClientRect, which unions these
        // rectangles, reported the line's top: beside an empty 30px inline-block, a span holding
        // "a" was 0px down its line, where its "a" was drawn 15.15px down and browsers report 15.
        // An atomic box has no words on this line to go with, and its place is not set here.
        if (b.Display == CssConstants.Inline
            || (b.ParentBox != null && b.ParentBox.Rectangles.ContainsKey(this) && r.Height < b.ParentBox.Rectangles[this].Height))
        {
            double recttop = newtop - gap;
            Rectangles[b] = new RectangleF(r.X, (float)recttop, r.Width, r.Height);
        }

        foreach (var word in ws)
        {
            if (!word.IsImage)
                word.Top = newtop;
        }
    }

    public override string ToString()
    {
        string[] ws = new string[Words.Count];

        for (int i = 0; i < ws.Length; i++)
            ws[i] = Words[i].Text ?? string.Empty;

        return string.Join(" ", ws);
    }
}

/// <summary>
/// An inline box the flow put on a line with nothing in it (<see cref="CssLineBox.EmptyInlineBoxes"/>).
/// </summary>
/// <param name="Box">The box.</param>
/// <param name="SpaceBefore">
/// How wide the collapsible white space is that the flow put on the line between the word or box
/// placed whole before the box and the box (<see cref="CssLineBox.TrailingSpace"/>), null for none.
/// </param>
/// <param name="ContentBefore">
/// How many words and boxes placed whole the flow had put on the line before the box; when it had
/// put no more by the end of the line, nothing but white space and empty boxes follows the box there.
/// </param>
/// <param name="X">Where the flow put the box: the left of its content.</param>
/// <param name="Opportunities">
/// How many spaces, and other places to stretch, come before the box on a line that may be justified
/// (<see cref="CssLineBox.Justification"/>).
/// </param>
internal readonly record struct EmptyInlineBox(CssBox Box, double? SpaceBefore, int ContentBefore, double X, int Opportunities = 0);

/// <summary>An inline box the flow opened on a line (<see cref="CssLineBox.Openings"/>).</summary>
/// <param name="Box">The box.</param>
/// <param name="X">Where its margin box starts.</param>
/// <param name="ContentBefore">The line's <see cref="CssLineBox.ContentCount"/> when it opened.</param>
/// <param name="SpaceBefore">The line's <see cref="CssLineBox.TrailingSpace"/> when it opened.</param>
/// <param name="EmptyBefore">How many empty inline boxes the flow had put on the line when it opened.</param>
internal readonly record struct InlineBoxOpening(CssBox Box, double X, int ContentBefore, double? SpaceBefore, int EmptyBefore);

/// <summary>
/// How tall the lines of a block came out once aligned, for the flow to begin the next line below them when it lays
/// the same content out on a line again.
/// </summary>
/// <remarks>
/// The flow begins a line where it has come to on the line before. Vertical alignment, which comes after it, can make a
/// line taller than that (CSS 2.1 §10.8.1), and the lines after it move down then, away from the floats the flow had
/// beside them.
/// </remarks>
internal sealed class SettledLineHeights
{
    private readonly Dictionary<(int Start, int Count, CssBox? Empty), double> _heights = [];

    /// <summary>Notes how tall each line of <paramref name="block"/> is, which have been laid out.</summary>
    internal void Note(CssBox block)
    {
        foreach (var line in block.LineBoxes)
        {
            if (line.SettledBottom is double bottom && line.FlowTop is double top)
                _heights[ContentOf(line)] = bottom - top - line.RestackTop;
        }
    }

    /// <summary>
    /// Where <paramref name="line"/>, which the flow is through with, ends once it is aligned: null when
    /// what is on it was not on one line before.
    /// </summary>
    internal double? BottomOf(CssLineBox line) =>
        line.FlowTop is double top && _heights.TryGetValue(ContentOf(line), out double height)
            ? top + height
            : null;

    /// <summary>
    /// What a line is known by: which of the block's words are on it, and the first empty inline box, which can make it one
    /// without any. The line that is left over around a <c>&lt;br&gt;</c> has neither, and was taken for such a one: beside a
    /// float, the text after <c>&lt;a style="padding-left: 6px"&gt;&lt;/a&gt;&lt;br&gt;</c> was a line too low.
    /// </summary>
    private static (int Start, int Count, CssBox? Empty) ContentOf(CssLineBox line) =>
        (line.ContentStart, line.ContentCount, line.EmptyInlineBoxes is [var first, ..] ? first.Box : null);
}
