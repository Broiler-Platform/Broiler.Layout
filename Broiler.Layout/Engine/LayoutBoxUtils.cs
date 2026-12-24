using Broiler.CSS;


namespace Broiler.Layout.Engine;

/// <summary>
/// Box-tree navigation helpers used by the layout engine (previous-sibling /
/// in-flow-sibling resolution, inline-content and whitespace checks). Split out
/// of <c>DomUtils</c> — which also holds renderer-only serialization — so this
/// pure <see cref="CssBox"/>-tree logic can travel with the layout code into
/// <c>Broiler.Layout</c> (see <c>Broiler.Layout/docs/roadmap.md</c>).
/// </summary>
internal static class LayoutBoxUtils
{
    /// <summary>
    /// Whether <paramref name="box"/>'s children are all inline-level, besides floats,
    /// <c>display: none</c> ones and positioned ones among text, where an inline table does not count as one.
    /// </summary>
    /// <remarks>
    /// An inline table is inline-level (see <see cref="CssBox.IsInline"/>), but the rows in it are
    /// not, and the parser's fix-up for a block inside an inline box
    /// (<c>DomParser.CorrectBlockInsideInline</c>, in Broiler.HTML) asks this method whether a box's
    /// children are all inline before it takes apart those of them holding blocks: it took the
    /// table apart, and its rows and cells went into the box beside it. The layout asks
    /// <see cref="LaysOutOnLines"/>, which counts the table in.
    /// </remarks>
    public static bool ContainsInlinesOnly(CssBox box) => ContainsInlinesOnly(box, inlineTablesCount: false);

    /// <summary>
    /// Whether <paramref name="box"/> lays its children out on lines: they are all inline-level,
    /// inline tables among them, besides floats, <c>display: none</c> ones and positioned ones among text.
    /// </summary>
    /// <remarks>
    /// An absolutely or fixed positioned box is out of the flow (CSS2.1 §9.6.1), and so no block between two
    /// lines, whatever its <c>display</c>. One that is block-level counted as one, and each text beside it was in
    /// an anonymous block of its own: "aaaa", a <c>&lt;div&gt;</c> with <c>position: absolute</c> and "bbbb" were
    /// two lines, where browsers make it one. Where nothing in the flow is on a line, there is none that it could
    /// break, and it still is laid out as the blocks beside it are.
    /// </remarks>
    public static bool LaysOutOnLines(CssBox box) => ContainsInlinesOnly(box, inlineTablesCount: true);

    private static bool ContainsInlinesOnly(CssBox box, bool inlineTablesCount)
    {
        // CSS Flexbox §4 / CSS Grid §6: All direct children of a flex or
        // grid container become flex/grid items, which are sized using
        // shrink-to-fit (similar to inline-block).  Since Broiler does
        // not implement a true flex/grid layout engine, force the inline
        // formatting context so children are routed to FlowInlineBlock
        // for content-based sizing instead of the block path (which
        // would make them expand to full container width).
        if (box.Display is "flex" or "inline-flex" or "grid" or "inline-grid")
            return true;

        bool holdsText = false, holdsPositionedBlock = false;

        foreach (CssBox b in box.Boxes)
        {
            // CSS2.1 §9.2.4: A 'display:none' box generates no box at all, so it
            // is transparent to the inline-only test — an invisible <style>,
            // <script>, or display:none <span> between two inline-level siblings
            // must not force the container onto the block path (which wraps the
            // siblings in anonymous blocks and stacks them vertically).
            if (b.Display == CssConstants.None)
                continue;

            // CSS2.1 §9.5: Floats are out-of-flow.  Their computed display
            // is promoted to 'block' (§9.7) but they participate in the
            // inline formatting context of their parent for line-box
            // purposes.  Treat them as inline-compatible so that a parent
            // with only text + floats is laid out using CreateLineBoxes
            // instead of the block path (which would split the text around
            // the float and introduce unwanted line breaks).
            if (b.Float != CssConstants.None)
                continue;

            bool isPositioned = CssBoxHelper.IsOutOfFlowPositioned(b);

            if (!b.IsInline && !isPositioned)
                return false;

            if (b.Display == CssConstants.InlineTable && !inlineTablesCount)
                return false;

            holdsText |= !isPositioned;
            holdsPositionedBlock |= !b.IsInline;
        }

        return holdsText || !holdsPositionedBlock;
    }

    public static CssBox? GetPreviousSibling(CssBox b)
    {
        if (b.ParentBox == null)
            return null;

        int index = b.SiblingIndex;

        if (index > 0)
        {
            int diff = 1;
            CssBox sib = b.ParentBox.Boxes[index - diff];

            while ((sib.Display == CssConstants.None || sib.Position == CssConstants.Absolute || sib.Position == CssConstants.Fixed) && index - diff - 1 >= 0)
                sib = b.ParentBox.Boxes[index - ++diff];

            return (sib.Display == CssConstants.None || sib.Position == CssConstants.Absolute || sib.Position == CssConstants.Fixed) ? null : sib;
        }

        return null;
    }

    /// <summary>
    /// Returns the previous in-flow sibling of <paramref name="b"/>,
    /// skipping floated, display:none, and absolutely/fixed positioned
    /// elements (CSS2.1 §9.5, §9.6.1). Relatively positioned elements
    /// remain in flow and are not skipped (CSS2.1 §9.3.1).
    /// </summary>
    public static CssBox? GetPreviousInFlowSibling(CssBox b)
    {
        if (b.ParentBox == null)
            return null;

        int index = b.SiblingIndex;

        for (int i = index - 1; i >= 0; i--)
        {
            var sib = b.ParentBox.Boxes[i];
            if (sib.Display == CssConstants.None
                || sib.Position == CssConstants.Absolute
                || sib.Position == CssConstants.Fixed
                || sib.Float != CssConstants.None)
                continue;
            return sib;
        }

        return null;
    }

    /// <summary>
    /// The box in the flow that comes before <paramref name="b"/>, or, where that begins its parent, before the
    /// boxes that it begins, as far out as its block.
    /// </summary>
    /// <remarks>
    /// Boxes out of the flow, floats among them, are nothing before it (CSS2.1 §9.5, §9.6.1): the space after one is
    /// the space after the text before it, and was dropped, so "a&lt;i style=float:left&gt;&lt;/i&gt; b" read "ab". It
    /// still was where the float began an inline box, as in "a&lt;a&gt;&lt;i style=float:left&gt;&lt;/i&gt; b&lt;/a&gt;".
    /// </remarks>
    public static CssBox? GetPreviousContainingBlockSibling(CssBox b)
    {
        CssBox box = b;
        CssBox? before;

        while ((before = GetPreviousInFlowSibling(box)) == null
            && box.ParentBox != null
            && box.Display is not (CssConstants.Block or CssConstants.Table or CssConstants.TableCell or CssConstants.ListItem))
        {
            box = box.ParentBox;
        }

        return before;
    }

    public static bool IsBoxHasWhitespace(CssBox box)
    {
        if (box.Words[0].IsImage || !box.Words[0].HasSpaceBefore || !box.IsInline)
            return false;

        var sib = GetPreviousContainingBlockSibling(box);
        if (sib != null && sib.IsInline)
            return true;

        return false;
    }
}
