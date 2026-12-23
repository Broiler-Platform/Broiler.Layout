using System;
using System.Drawing;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// Native <c>position: sticky</c> placement (HtmlBridge complexity-reduction roadmap
/// Phase 5, P5.8d.2b sticky expansion). A root post-pass — run after
/// <see cref="CssBox.RunScrollSimulation"/> so it sees the scrolled content, before
/// <see cref="CssBox.RunNativeAnchorPlacement"/> — that moves each <c>position: sticky</c>
/// box from where the flow has it to where it sticks (<see cref="StickyRange"/>).
/// Gated by <see cref="NativeAnchorPlacement.Enabled"/> (default off).
/// </summary>
/// <remarks>
/// <para>
/// <b>What sticks in a scrolled box or in a frame</b> is where it belongs after this: the markup says how far these are
/// scrolled, and the scroll pass has moved what is in them.
/// </para>
/// <para>
/// <b>What sticks to the window of the page</b> is so only as long as the page is not scrolled. A host scrolls that
/// without another layout, and the renderer moves these boxes while it paints. <see cref="SticksToWindow"/> tells it how far.
/// </para>
/// </remarks>
partial class CssBox
{
    private const string Sticky = "sticky";

    /// <summary>
    /// What this box goes by when it sticks to the window of the page. It is null for one that does not: it has no inset to
    /// stick by, it sticks to a box or a frame that scrolls, or it is in a box that is fixed in the window itself.
    /// </summary>
    internal StickyRange? SticksToWindow { get; private set; }

    // How far this layout has the box from where the flow has it.
    private SizeF _stuckBy;

    /// <summary>
    /// Entry point for the sticky post-pass, invoked from <c>PerformLayout</c> at the
    /// document root when the flag is on.
    /// </summary>
    internal static void RunStickyPositioning(CssBox root) => ApplyStickyPositioning(root);

    private static void ApplyStickyPositioning(CssBox box)
    {
        box.SticksToWindow = null;
        box._stuckBy = default;
        if (string.Equals(box.Position, Sticky, StringComparison.OrdinalIgnoreCase))
            box.Stick();

        // What is in a box moves with it. From the outside in, each box that sticks finds itself and the block it is in
        // where those around them have taken both.
        foreach (var child in box.Boxes)
            ApplyStickyPositioning(child);
    }

    private void Stick()
    {
        if (OwnBorderBox() is not { } own || LayoutEnvironment is not { } environment)
            return;

        var scroller = ScrollerAround();
        var shown = scroller is null ? new RectangleF(environment.RootLocation, environment.ViewportSize)
            : scroller.IsNestedViewportRoot ? new RectangleF(new PointF((float)scroller.ClientLeft, (float)scroller.ClientTop), scroller.NestedViewportSize)
            : scroller.ClientRectangle;

        double? left = StickyInset(Left, shown.Width), right = StickyInset(Right, shown.Width);
        double? top = StickyInset(Top, shown.Height), bottom = StickyInset(Bottom, shown.Height);
        if (left is null && right is null && top is null && bottom is null)
            return;

        // The content of a box that scrolls goes on beyond the box, so there the margins say nothing. Nor does an auto one.
        var block = StickyContainingBlock();
        var room = block.ClientRectangle;
        if (block != scroller)
        {
            room = RectangleF.FromLTRB(
                room.Left + (IsSpecifiedMarginLeftAuto ? 0 : (float)ActualMarginLeft), room.Top + (IsSpecifiedMarginTopAuto ? 0 : (float)ActualMarginTop),
                room.Right - (IsSpecifiedMarginRightAuto ? 0 : (float)ActualMarginRight), room.Bottom - (IsSpecifiedMarginBottomAuto ? 0 : (float)ActualMarginBottom));
        }

        var range = new StickyRange(own, room, shown.Size, left, top, right, bottom);
        var shift = range.ShiftIn(shown.Location);
        if (shift.Height != 0)
            OffsetTop(shift.Height);
        if (shift.Width != 0)
            OffsetLeft(shift.Width);

        _stuckBy = shift;
        if (scroller is null && !IsInFixedBox())
            SticksToWindow = range with { LaidOutBy = shift };

        bool IsInFixedBox()
        {
            var box = ParentBox;
            while (box is { IsFixedInWindow: false })
                box = box.ParentBox;
            return box is not null;
        }
    }

    /// <summary>
    /// The box that this one does not leave by sticking: its containing block, which for the parts of a
    /// table is the table with its captions, and not their row group. An anonymous table, which layout puts
    /// around rows or cells without one, does not count: in Chromium they stick in the element around it.
    /// </summary>
    private CssBox StickyContainingBlock()
    {
        var cb = ContainingBlock;
        if (cb is { HtmlTag: null, Display: CssConstants.Table or CssConstants.InlineTable })
        {
            while (cb is { HtmlTag: null, ParentBox: not null })
                cb = cb.ContainingBlock;
        }

        return cb;
    }

    /// <summary>The box around this one that scrolls, or the frame, to whose edges it sticks; null for the window of the page.</summary>
    private CssBox? ScrollerAround()
    {
        for (var box = ParentBox; box is not null; box = box.ParentBox)
        {
            if (box.IsNestedViewportRoot || box.Scrolls())
                return box;
        }

        return null;
    }

    /// <summary>Whether this box scrolls what is in it, by its <c>overflow</c> or by that of one axis.</summary>
    /// <remarks>
    /// An <c>overflow: clip</c> scrolls nothing, and neither does a row of a table or a group of rows, whatever it has. And what
    /// the root element has for its <c>overflow</c> goes to the window, or what the body has if that is nothing (CSS Overflow 3
    /// §3.3): neither scrolls by it.
    /// </remarks>
    private bool Scrolls()
    {
        return HasOverflowToScroll(this) && RowBounds is null && !CssBoxHelper.IsRootElement(this)
            && !(IsBodyElement && ParentBox is { } root && CssBoxHelper.IsRootElement(root) && !HasOverflowToScroll(root));

        // A box that scrolls along one axis does along the other (§3.1).
        static bool HasOverflowToScroll(CssBox box) => IsToScroll(box.Overflow) || IsToScroll(box.OverflowX) || IsToScroll(box.OverflowY);

        static bool IsToScroll(string? overflow) => overflow is not null
            && (overflow.Contains("hidden", StringComparison.OrdinalIgnoreCase)
                || overflow.Contains("scroll", StringComparison.OrdinalIgnoreCase)
                || overflow.Contains("auto", StringComparison.OrdinalIgnoreCase));
    }

    private double? StickyInset(string? value, double shown) =>
        string.IsNullOrWhiteSpace(value) || value.Trim().Equals(CssConstants.Auto, StringComparison.OrdinalIgnoreCase)
            ? null
            : ParseUsedLength(value, shown);

    /// <summary>
    /// The border box as it is laid out. That of an inline box is what its parts on the lines take up, and of a row of a table or
    /// a group of rows where it lies (<see cref="RowBounds"/>). It is null for what has none, as a column.
    /// </summary>
    private RectangleF? OwnBorderBox()
    {
        if (RowBounds is { } rows)
            return rows;
        if (!Size.IsEmpty)
            return Bounds;

        RectangleF? around = null;
        foreach (var part in Rectangles.Values)
            around = around is { } others ? RectangleF.Union(others, part) : part;

        return around ?? (Display == CssConstants.Inline || Display.StartsWith("table-", StringComparison.Ordinal) ? null : Bounds);
    }
}
