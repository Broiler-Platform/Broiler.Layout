using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// Native scroll-offset placement (HtmlBridge complexity-reduction roadmap Phase 5,
/// P5.8d.2b scroll expansion). A root post-pass — run after the main single-pass
/// layout, before <see cref="CssBox.RunNativeAnchorPlacement"/> — that shifts the
/// content of each scroll container the bridge marked with
/// <see cref="ScrollTopAttr"/>/<see cref="ScrollLeftAttr"/> by the negative scroll
/// offset, so a script-set <c>scrollTop</c>/<c>scrollLeft</c> renders natively instead
/// of via the bridge's DOM-shift wrapper. The container's own <c>overflow</c> clip
/// (applied at paint) clips the shifted content.
/// </summary>
/// <remarks>
/// Gated by <see cref="NativeAnchorPlacement.Enabled"/> (default off), so this is inert
/// until the cutover. The bridge marks a container only when the document has no anchor
/// content (see <c>DomBridge.ApplyScrollSimulationTree</c>), so this pass never
/// interacts with the anchor-scroll-container / position-visibility machinery, which
/// keeps the bridge's DOM-shift.
/// </remarks>
partial class CssBox
{
    internal const string ScrollTopAttr = "data-broiler-scroll-top";
    internal const string ScrollLeftAttr = "data-broiler-scroll-left";

    /// <summary>
    /// Where the page itself is scrolled to while a host draws this layout, for the root element: "0 400". Nothing is moved by
    /// that here, as the host scrolls the page. But how much room there is between an anchor and an edge of the window
    /// depends on it, and so does which place next to the anchor a box fits in.
    /// </summary>
    internal const string PageScrollAttr = "data-broiler-page-scroll";

    /// <summary>
    /// Entry point for the scroll post-pass, invoked from <c>PerformLayout</c> at the
    /// document root when the flag is on.
    /// </summary>
    internal static void RunScrollSimulation(CssBox root) => ApplyScrollSimulation(root);

    private static void ApplyScrollSimulation(CssBox box)
    {
        double top = ParseScrollOffset(box.GetAttribute(ScrollTopAttr));
        double left = ParseScrollOffset(box.GetAttribute(ScrollLeftAttr));

        if (top != 0 || left != 0)
        {
            // Shift the container's in-flow content up/left by the scroll offset. OffsetTop/
            // OffsetLeft translate a box and its whole subtree and already skip position:fixed
            // descendants (CSS2.1 §9.6.1), matching the bridge's fixed handling; the container
            // box itself stays put, so its overflow box clips the shifted content.
            foreach (var child in box.Boxes)
            {
                if (child.Position == CssConstants.Fixed)
                    continue;
                if (top != 0)
                    child.OffsetTop(-top);
                if (left != 0)
                    child.OffsetLeft(-left);
            }
        }

        // Recurse so nested scroll containers compose (each shifts its own content, on top
        // of any shift an ancestor already applied to it).
        foreach (var child in box.Boxes)
            ApplyScrollSimulation(child);
    }

    /// <summary>
    /// How far <paramref name="anchor"/> is from where this layout has it, as seen from this box, where the page is scrolled to
    /// (<see cref="PageScrollAttr"/>): the page takes it along, unless it sticks to the window, and a box that is fixed there
    /// stays.
    /// </summary>
    private SizeF MovedByPage(CssBox anchor)
    {
        if (RootElementBox?.GetAttribute(PageScrollAttr)?.Split(' ') is not [var x, var y])
            return SizeF.Empty;

        // Two boxes can be the anchors of each other. Then the second one goes by where the first one is without that.
        var page = new SizeF((float)ParseScrollOffset(x), (float)ParseScrollOffset(y));
        var followed = new HashSet<CssBox> { this };
        return Moved(anchor, this);

        // An anchor that is fixed in the window does not take along a box on the page (Chromium, measured).
        SizeF Moved(CssBox anchor, CssBox box) =>
            anchor.FindScroller() is null && box.FindScroller() is not null ? SizeF.Empty : MovedOnPage(anchor) - MovedAround(box);

        SizeF MovedAround(CssBox box) =>
            box.FindContainer() is { } container ? MovedOnPage(container) : box.ParentBox is null ? SizeF.Empty : page;

        SizeF MovedOnPage(CssBox box)
        {
            var by = MovedAround(box);
            if (box.IsSticky && box.HowItSticksToWindow(box._stuckBy) is { } sticky)
                by += sticky.ShiftIn(new RectangleF(PointF.Empty + page - by, box.LayoutEnvironment.ViewportSize)) - sticky.LaidOutBy;

            if (box is { Anchored: { } anchored, DefaultAnchor: { } with } && followed.Add(box))
            {
                int? place = box.AnchoredPlace?.Value;
                by += anchored.ShiftWith(Moved(with, box), ref place);
            }

            return by;
        }
    }

    /// <summary>How far to the left and up this box is by now, scrolled by the boxes that do not scroll <paramref name="other"/>.</summary>
    private SizeF ScrolledWithout(CssBox other)
    {
        var by = SizeF.Empty;
        for (var scroller = FindScroller(); scroller is not null && !scroller.Scrolls(other); scroller = scroller.FindScroller())
        {
            by += new SizeF(
                (float)ParseScrollOffset(scroller.GetAttribute(ScrollLeftAttr)),
                (float)ParseScrollOffset(scroller.GetAttribute(ScrollTopAttr)));
        }

        return by;
    }

    /// <summary>Whether <paramref name="other"/> moves when this box is scrolled, or the frame whose root this is.</summary>
    private bool Scrolls(CssBox other)
    {
        for (var box = other; box.FindContainer() is { } container; box = container)
        {
            if (ReferenceEquals(container, this))
                return !IsNestedViewportRoot || box.Position != CssConstants.Fixed;
        }

        return false;
    }

    private static double ParseScrollOffset(string? value) =>
        !string.IsNullOrEmpty(value)
        && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
            ? v
            : 0;
}
