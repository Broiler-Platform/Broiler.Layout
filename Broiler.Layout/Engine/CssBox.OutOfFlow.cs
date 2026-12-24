using System.Collections.Generic;
using System.Drawing;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

// Boxes out of the flow, absolutely and fixed positioned ones, are laid out last (CSS 2.1 §9.6), as in browsers.
//
// Nothing in the flow goes by such a box, but the box goes by what is around it: by the height of its containing block, by the lines and
// the boxes before it, and by how these are moved in the end. So it waits until the flow of the page is laid out, and is laid out once then,
// when all of that has the size and the place it keeps. A box in another one comes after that one.
//
// It was laid out in the flow, where its containing block had no height yet, and again once that had one, and both in every layout of the
// boxes around. So the work doubled with each level of a nest: twelve boxes with `bottom: 0`, each in a block in the one before, took 20,478
// layouts of a box, where there are 39 boxes.
internal partial class CssBox
{
    /// <summary>The boxes out of the flow on this page, in the order in which the flow has come to them, while they wait.</summary>
    private List<CssBox>? _outOfFlowBoxes;

    /// <summary>
    /// While this box waits to be laid out, where it was as the flow came to it, and where its static position was measured from
    /// (<see cref="StaticPositionOrigin"/>). It goes along with what is around it until then.
    /// </summary>
    private (PointF Own, PointF Origin)? _waitsSince;

    /// <summary>
    /// While this box is laid out after that, how far it has gone along without what its static position is measured from: by the relative
    /// offset of an inline element, or as the content of a table cell with <c>vertical-align: middle</c>.
    /// </summary>
    private (double Along, double Down) _movedWhileWaiting;

    private bool _isLaidOutLast;

    /// <summary>Whether this box is out of the flow: absolutely or fixed positioned.</summary>
    internal bool IsOutOfFlow => Position is CssConstants.Absolute or CssConstants.Fixed;

    /// <summary>Whether the flow has come to this box, which is out of it, and the box is still to be laid out.</summary>
    internal bool WaitsToBeLaidOut => _waitsSince != null;

    /// <summary>
    /// Whether the flow leaves this box, which it has come to, for last, as the box is out of it. It is laid out by
    /// <see cref="LayOutOutOfFlowBoxes"/> then.
    /// </summary>
    private bool IsLeftForLast()
    {
        // An <hr> has a layout of its own, which places it in the flow alone.
        if (!IsOutOfFlow || _isLaidOutLast || _layoutRoot is null || ParentBox is not { } page || this is CssBoxHr)
            return false;

        // The page that it is on can be the one in a frame.
        while (page != _layoutRoot && page.ParentBox is { } parent)
            page = parent;

        // A column that looks for its lines lays its items out again after that.
        if (page.IsFindingItsLines)
            return true;

        if (!WaitsToBeLaidOut)
            (page._outOfFlowBoxes ??= []).Add(this);

        _waitsSince = (Location, StaticPositionOrigin);
        return true;
    }

    /// <summary>Lays out the boxes out of the flow on this page, whose flow is laid out.</summary>
    private void LayOutOutOfFlowBoxes(ILayoutEnvironment g)
    {
        // The flow in one of them comes to others.
        for (int i = 0; i < _outOfFlowBoxes?.Count; i++)
            _outOfFlowBoxes[i].LayOutLast(g);

        _outOfFlowBoxes = null;
    }

    private void LayOutLast(ILayoutEnvironment g)
    {
        if (_waitsSince is not var (then, origin))
            return;

        _waitsSince = null;

        // Lines can go through a positioned box and come to this one in it first. Its own flow comes to it again.
        for (var box = ParentBox; box != null; box = box.ParentBox)
        {
            if (box.WaitsToBeLaidOut)
                return;
        }

        var newOrigin = StaticPositionOrigin;

        _movedWhileWaiting = (Location.X - then.X - (newOrigin.X - origin.X), Location.Y - then.Y - (newOrigin.Y - origin.Y));
        _isLaidOutLast = true;

        // One with a `bottom` is at its static position until its height is known, and makes the page no longer there.
        float lengthOfPage = LayoutEnvironment.ActualSize.Height;

        if (ParentBox is { } container && container.IsFlexContainer())
            container.LayOutOutOfFlowFlexChild(g, this, container.ClientLeft, container.ClientTop);
        else
            PerformLayout(g);

        LayoutEnvironment.ActualSize = new SizeF(LayoutEnvironment.ActualSize.Width, lengthOfPage);
        RecordExtents([this]);

        _isLaidOutLast = false;
        _movedWhileWaiting = default;
    }

    /// <summary>
    /// Where the static position of this box is measured from: the block that it is in or that its line belongs to, and down the page the box
    /// before it there.
    /// </summary>
    /// <remarks>
    /// Text before it in the same block is in an anonymous one, and the box is below all of its lines, also where <c>line-clamp</c> hides some in
    /// the end. Below another block, it is below what is left of that.
    /// </remarks>
    private PointF StaticPositionOrigin
    {
        get
        {
            var block = (InlineStaticPosition?.Block ?? ContainingBlock).Location;

            return InlineStaticPosition is null && LayoutBoxUtils.GetPreviousInFlowSibling(this) is { } before
                ? new PointF(block.X, before.HtmlTag is null ? (float)before.ActualBottom : before.Location.Y)
                : block;
        }
    }
}
