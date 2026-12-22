using System;

using Broiler.CSS;

namespace Broiler.Layout.Engine;

partial class CssBox
{
    /// <summary>
    /// Whether this box's text runs from right to left, and with it its inline axis (CSS Writing
    /// Modes 4 §2.1).
    /// </summary>
    internal bool IsRightToLeft() =>
        string.Equals(Direction?.Trim(), CssConstants.Rtl, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether what this box is the containing block of starts at its right: its text runs from right
    /// to left, or, where the box is the root element or the initial containing block, the page's does.
    /// </summary>
    /// <remarks>
    /// CSS Writing Modes 4 §8: the root element and the initial containing block go by the
    /// <c>direction</c> and the <c>writing-mode</c> of the <c>&lt;body&gt;</c>, where the page has one,
    /// whatever the root element's own are. So <c>body { direction: rtl; width: 300px }</c> stands at the
    /// right of the page.
    /// </remarks>
    internal bool StartsAtRight() => WhereDirectionIsFrom().IsRightToLeft();

    /// <summary>
    /// Whether this box starts at its right across the page, for a box that is positioned in it: with its
    /// text, or with its first line where the text is vertical.
    /// </summary>
    internal bool StartsAtRightAcrossPage()
    {
        var box = WhereDirectionIsFrom();

        return IsVerticalWritingMode(box.WritingMode) ? box.IsMirroredVerticalWritingMode() : box.IsRightToLeft();
    }

    /// <summary>
    /// Whether this box starts at its bottom down the page, for a box that is positioned in it: where its
    /// text is vertical and its lines go up, as those of right-to-left text do, or in <c>sideways-lr</c>
    /// those of left-to-right text.
    /// </summary>
    internal bool StartsAtBottom()
    {
        var box = WhereDirectionIsFrom();

        return IsVerticalWritingMode(box.WritingMode)
            && box.IsRightToLeft() != string.Equals(box.WritingMode.Trim(), "sideways-lr", StringComparison.OrdinalIgnoreCase);
    }

    private CssBox WhereDirectionIsFrom()
    {
        if (ParentBox != null && !IsNestedViewportRoot && !CssBoxHelper.IsRootElement(this))
            return this;

        var root = CssBoxHelper.IsRootElement(this) ? this : Boxes.Find(CssBoxHelper.IsRootElement);

        return root?.Boxes.Find(static box => box.IsBodyElement) ?? root ?? this;
    }
}
