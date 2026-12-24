using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// CSS 2.1 §9.2.1.1: a block container that holds a block-level box holds only block-level
/// boxes, so each run of inline-level content between them goes into an anonymous block box.
/// </summary>
/// <remarks>
/// <para>
/// <c>DomParser.CorrectInlineBoxesParent</c> makes those anonymous blocks, but not everywhere. It
/// leaves an inline-block's children as they are, and it goes down into a box's children only
/// when they are not all inline-level, so it never reaches what is inside an inline-level box: an
/// inline-block, an inline-flex or inline-grid container's items, or a block anywhere under one.
/// A box holding text beside a block there was laid out child by child, as blocks, and the text,
/// which a box of text laid out that way gets no line box for, was not painted at all:
/// <c>&lt;li style="display: inline-block"&gt;Menu&lt;ul style="position: absolute"&gt;</c>,
/// a dropdown menu's usual markup, lost its "Menu".
/// </para>
/// <para>
/// This pass makes the anonymous blocks the parser left out, the way it makes them: a run is the
/// inline-level children between two others, and a float or a <c>display: none</c> child neither
/// counts toward it nor makes the box need one, nor ends it. It runs once the parser is done, at the start of
/// the document's layout, because the parser's own passes, which split an inline box around a
/// block inside it, are what leave some of these boxes holding both. A box whose inline-level
/// content is broken only by <c>&lt;br&gt;</c>s keeps it: that is laid out as
/// lines of its own (see <see cref="CssBox.HoldsInlineContentBrokenByBrs"/>). It does nothing
/// to a tree it has run over already.
/// </para>
/// <para>
/// A float stands beside the line it comes to (§9.5), so one with text before it on that line is in the
/// anonymous block with that text, and the text after it goes on there. It ended the run, and the text after
/// it began a new line, which the float went down to: <c>aa &lt;i style="float: left"&gt;x&lt;/i&gt;
/// bb&lt;div&gt;cc&lt;/div&gt;</c> in an inline-block was three lines, where browsers make it two. One at the
/// start of a line stays before the block of that line.
/// </para>
/// <para>
/// Nor does a positioned block end a run (§9.6.1): it is among the text, whose lines go on past it, and where it is there
/// says where it is on the page (<see cref="LayoutBoxUtils.LaysOutOnLines"/>).
/// </para>
/// <para>
/// On its way it gives each table the rows and cells it lacks. A cell made for what is loose in a
/// table may need such blocks itself, so they are there when the pass gets to them. And it resolves
/// the borders of a table in the collapsing border model, which the table's layout did when it came to
/// it: whatever had been measured or placed by then went by the borders whole, and by the halves the
/// table and its cells take in the next layout.
/// </para>
/// <para>
/// And it returns the links to the tree that the parser took out of it (see <see cref="BrokenInlineBoxes"/>).
/// </para>
/// </remarks>
internal static class AnonymousBlockBoxes
{
    /// <summary>
    /// Wraps each run of inline-level children of every block container under
    /// <paramref name="root"/> that also holds a block-level child in an anonymous block, and completes
    /// every table (see <see cref="AnonymousTableBoxes.GenerateMissingChildren"/> and
    /// <see cref="CssLayoutEngineTable.EnsureCollapsedBorders"/>).
    /// </summary>
    internal static void Generate(CssBox root)
    {
        if (root == null)
            return;

        if (root.Display is CssConstants.Table or CssConstants.InlineTable)
        {
            AnonymousTableBoxes.GenerateMissingChildren(root);
            CssLayoutEngineTable.EnsureCollapsedBorders(root);
        }

        if (HoldsBlockAndInlineLevelBoxes(root))
            WrapInlineRuns(root);

        BrokenInlineBoxes.ReturnToTree(root);

        foreach (var child in root.Boxes)
            Generate(child);
    }

    /// <summary>
    /// Whether <paramref name="box"/> lays its children out as a block container, and holds both an
    /// inline-level and a block-level one besides floats and <c>display: none</c> ones.
    /// </summary>
    private static bool HoldsBlockAndInlineLevelBoxes(CssBox box)
    {
        // A flex or grid container's children are its items, and a table's are its rows and
        // captions: neither lays out a run of inline-level content as a block container does.
        // A positioned link or span does: it is a block (CSS 2.1 §9.7) that keeps `display: inline`
        // here. Text beside a block in one was not painted.
        if (box.Display is not (CssConstants.Block or CssConstants.InlineBlock or CssConstants.ListItem
            or CssConstants.TableCell or CssConstants.TableCaption or "flow-root")
            && !(box.Display == CssConstants.Inline && CssBoxHelper.IsOutOfFlowPositioned(box)))
        {
            return false;
        }

        return !box.HoldsInlineContentBrokenByBrs() && !LayoutBoxUtils.LaysOutOnLines(box)
            && box.Boxes.Exists(static child => child.IsInline && !IsOutOfTheLines(child));
    }

    /// <summary>
    /// Whether <paramref name="box"/> is neither on a line nor between two: a float, which stands beside the lines
    /// of the text it is in (CSS 2.1 §9.5), or a <c>display: none</c> box, which is not generated (§9.2.4).
    /// </summary>
    private static bool IsOutOfTheLines(CssBox box) => box.Display == CssConstants.None || box.Float != CssConstants.None;

    /// <summary>
    /// Moves each run of <paramref name="box"/>'s inline-level children into an anonymous block
    /// box put where the run began.
    /// </summary>
    private static void WrapInlineRuns(CssBox box)
    {
        for (int i = 0; i < box.Boxes.Count; i++)
        {
            if (!box.Boxes[i].IsInline || IsOutOfTheLines(box.Boxes[i]))
                continue;

            // The block goes in before the run's first box, which it then takes, and the rest of
            // the run follows it in: each moves out of box.Boxes, so the next is at i again.
            bool isAfterText = EndsInLine(box.Boxes[i]) == true;
            bool holdsText = !CssBoxHelper.IsOutOfFlowPositioned(box.Boxes[i]);
            var anonymousBlock = CssBoxHelper.CreateBlock(box, box.BaseUrl, null, box.Boxes[i++]);

            while (i < box.Boxes.Count && IsInRun(box.Boxes[i], isAfterText, holdsText))
            {
                isAfterText = EndsInLine(box.Boxes[i]) ?? isAfterText;
                holdsText |= !IsOutOfTheLines(box.Boxes[i]) && !CssBoxHelper.IsOutOfFlowPositioned(box.Boxes[i]);
                box.Boxes[i].ParentBox = anonymousBlock;
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="box"/> belongs to the run of inline-level content before it, which has something on
    /// its last line where <paramref name="isAfterText"/> says so, and anything in the flow where
    /// <paramref name="holdsText"/> does.
    /// </summary>
    /// <remarks>
    /// A positioned block is among the text of the run, as in <see cref="LayoutBoxUtils.LaysOutOnLines"/>. Without any
    /// it stays a block: in the anonymous one, it would be beside inline-level boxes again, and need another.
    /// </remarks>
    private static bool IsInRun(CssBox box, bool isAfterText, bool holdsText)
    {
        if (box.Display == CssConstants.None || box.Float == CssConstants.None && box.IsInline)
            return true;

        return box.Float != CssConstants.None ? isAfterText : holdsText && CssBoxHelper.IsOutOfFlowPositioned(box);
    }

    /// <summary>
    /// Whether <paramref name="box"/>, which is in a run, ends with something on a line, and what comes after it goes
    /// on there. After a line break that <c>white-space</c> keeps, it does not. Null if nothing in the box is on a
    /// line, and it depends on what is before the box.
    /// </summary>
    /// <remarks>
    /// A <c>&lt;br&gt;</c> or a block in an inline box counts as well. The parser has not taken the box apart there, and
    /// an empty line that a <c>&lt;br&gt;</c> makes in it has no height where nothing comes after it in the same block.
    /// </remarks>
    private static bool? EndsInLine(CssBox box)
    {
        if (IsOutOfTheLines(box) || CssBoxHelper.IsOutOfFlowPositioned(box))
            return null;

        if (box.Words.Count > 0)
            return !box.Words[^1].IsLineBreak;

        if (!box.IsInline || CssBoxHelper.IsAtomicInlineLevel(box.Display))
            return true;

        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            if (EndsInLine(box.Boxes[i]) is { } endsInLine)
                return endsInLine;
        }

        return null;
    }
}
