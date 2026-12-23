using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.IR;

namespace Broiler.Layout.Engine;

/// <summary>
/// <c>position: sticky</c> (CSS Positioned Layout 3 §3.4): a box that is laid out in the flow, and moved from there to stay
/// at the edges of what scrolls it, as far as its containing block goes.
/// </summary>
/// <remarks>
/// <para>
/// <b>In a box or a frame that scrolls</b> the layout puts it where it sticks. The markup says how far these are scrolled,
/// and <see cref="RunScrollSimulation"/> has moved what is in them by then. This is a pass over the whole page, before the
/// one for anchors (<see cref="RunNativeAnchorPlacement"/>), and like the two it runs only for a host that asks for it
/// (<see cref="NativeAnchorPlacement.Enabled"/>).
/// </para>
/// <para>
/// <b>In the window</b> that pass puts the box where it sticks while the page is not scrolled. A host scrolls the page
/// without another layout, so each box that sticks to the window also says how it does (<see cref="StickyPosition"/>), and
/// the painter has it where that takes it.
/// </para>
/// </remarks>
partial class CssBox
{
    // How far the pass has moved the box from where the flow has it.
    private SizeF _stuckBy;

    /// <summary>How the box sticks to the window, or null if it does not: it is not sticky, or something else scrolls it.</summary>
    internal StickyPosition? StickyPosition { get; private set; }

    private bool IsSticky => string.Equals(Position, "sticky", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Moves every sticky box in a box, and that itself, to where it sticks. One in another goes along with that first, and
    /// sticks from there.
    /// </summary>
    internal static void RunStickyPositioning(CssBox box)
    {
        if (box.IsSticky)
            box.Stick();

        foreach (var child in box.Boxes)
            RunStickyPositioning(child);
    }

    private void Stick()
    {
        // The parts of an element that a block in it has broken stick as one.
        if (SplitFrom?.SplitFragments is [var first, ..] && !ReferenceEquals(first, this))
            return;

        var by = SizeF.Empty;
        if (LayoutEnvironment is not null && ViewOf(FindScroller()) is var view && HowItSticks(view.Size) is { } position)
            by = position.ShiftIn(view);

        foreach (var part in Parts)
        {
            part._stuckBy = by;
            if (by.Height != 0)
                part.OffsetTop(by.Height);
            if (by.Width != 0)
                part.OffsetLeft(by.Width);
        }
    }

    /// <summary>
    /// Has every box say what a host that scrolls the page has to know of it: how it sticks to the window
    /// (<see cref="StickyPosition"/>), and whether it goes with an anchor (<see cref="Anchored"/>). That is the last thing a
    /// layout does, when all is in its place.
    /// </summary>
    /// <param name="placed">Whether this layout put boxes where they stick and at their anchors.</param>
    internal static void RecordScrolledPositions(CssBox box, bool placed)
    {
        box.StickyPosition = box.IsSticky && box.LayoutEnvironment is not null
            ? box.HowItSticksToWindow(placed ? box._stuckBy : SizeF.Empty)
            : null;
        if (!placed)
            (box.Anchored, box.DefaultAnchor) = (null, null);

        foreach (var child in box.Boxes)
            RecordScrolledPositions(child, placed);
    }

    /// <param name="by">How far the box has been moved from where the flow has it.</param>
    private StickyPosition? HowItSticksToWindow(SizeF by)
    {
        if (FindScroller() is { ParentBox: not null } || HowItSticks(LayoutEnvironment.ViewportSize) is not { } position)
            return null;

        return position with { InFlow = new RectangleF(position.InFlow.Location - by, position.InFlow.Size), LaidOutBy = by };
    }

    /// <summary>
    /// What a box that is scrolled by <paramref name="scroller"/> sticks to the edges of: what that shows, without its
    /// padding, or else the window.
    /// </summary>
    private RectangleF ViewOf(CssBox? scroller) => scroller switch
    {
        null or { ParentBox: null } => new RectangleF(PointF.Empty, LayoutEnvironment.ViewportSize),
        { IsNestedViewportRoot: true } => new RectangleF(scroller.ClientRectangle.Location, scroller.NestedViewportSize),
        _ => scroller.ClientRectangle,
    };

    /// <summary>How the box sticks from where it is now, or null if none of its insets asks for that.</summary>
    /// <param name="view">The size of what it sticks to the edges of, which a percentage is one of.</param>
    private StickyPosition? HowItSticks(SizeF view)
    {
        float? top = StickyInset(Top, view.Height), bottom = StickyInset(Bottom, view.Height);
        float? left = StickyInset(Left, view.Width), right = StickyInset(Right, view.Width);
        if (top is null && right is null && bottom is null && left is null)
            return null;

        var block = StickyBlock;
        return new StickyPosition
        {
            InFlow = BorderBox,
            Within = RectangleF.FromLTRB(
                (float)(block.ClientLeft + StretchMarginLeft), (float)(block.ClientTop + StretchMarginTop),
                (float)(block.ClientRight - StretchMarginRight), (float)(block.ClientBottom - StretchMarginBottom)),
            Top = top,
            Right = right,
            Bottom = bottom,
            Left = left,
        };
    }

    /// <summary>
    /// The block that the box does not leave. One that is only there for what stands next to others, or for a block in an
    /// inline element, is none as far as CSS is concerned: a header in an <c>&lt;app-root&gt;</c>, which is inline, sticks in
    /// what that is in.
    /// </summary>
    private CssBox StickyBlock
    {
        get
        {
            var block = ContainingBlock;
            while (block is { ParentBox: not null, Display: CssConstants.Block } && (block.HtmlTag is null || block.IsBlockifiedInlineSplit))
                block = block.ContainingBlock;
            return block;
        }
    }

    /// <summary>The boxes of the element: more than this one if a block in it has broken it.</summary>
    private IReadOnlyList<CssBox> Parts => SplitFrom?.SplitFragments ?? [this];

    private float? StickyInset(string? value, double size)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Equals(CssConstants.Auto, StringComparison.OrdinalIgnoreCase))
            return null;

        double inset = ParseUsedLength(value, size);
        return double.IsNaN(inset) ? null : (float)inset;
    }

    /// <summary>
    /// The border box of the element. Layout gives none to an inline box, which has its parts on the lines instead, nor to a
    /// row of a table or a group of rows, which are where their cells are.
    /// </summary>
    internal RectangleF BorderBox
    {
        get
        {
            RectangleF? around = null;
            foreach (var part in Parts)
            {
                if (part.Display == CssConstants.Inline)
                {
                    foreach (var onLine in part.Rectangles.Values)
                        Add(onLine);
                }
                else if (part.HoldsCells)
                {
                    AddCellsIn(part);
                }
                else
                {
                    Add(part.Bounds);
                }
            }

            return around ?? Bounds;

            void AddCellsIn(CssBox box)
            {
                foreach (var child in box.Boxes)
                {
                    if (child.Display == CssConstants.TableCell)
                        Add(child.Bounds);
                    else if (child.HoldsCells)
                        AddCellsIn(child);
                }
            }

            void Add(RectangleF one) => around = around is { } others ? RectangleF.Union(others, one) : one;
        }
    }
}
