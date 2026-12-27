using System.Drawing;

namespace Broiler.Layout.Engine;

// The boxes of an inline element, one on each of its lines. Script is told of them, and they are the containing block of what is
// positioned in the element. The rectangles are something else: they are around what the element holds (FontBoxEdges).
internal partial class CssBox
{
    /// <summary>The border box of this inline box on <paramref name="line"/>, where it has a rectangle.</summary>
    internal RectangleF InlineBorderBoxOn(CssLineBox line) =>
        line.FontBoxes.TryGetValue(this, out var edges) ? edges.BoxOf(Rectangles[line]) : Rectangles[line];

    /// <summary>
    /// The padding box of this inline box on <paramref name="line"/>, where it has a rectangle. It has a border at the left of the
    /// line that the box starts on and at the right of the one that it ends on, or from right to left the other way round.
    /// </summary>
    internal RectangleF InlinePaddingBoxOn(CssLineBox line)
    {
        var box = InlineBorderBoxOn(line);
        var (hasLeft, hasRight) = line.SidesOnLine(this);

        return RectangleF.FromLTRB(
            box.Left + (hasLeft ? (float)ActualBorderLeftWidth : 0),
            box.Top + (float)ActualBorderTopWidth,
            box.Right - (hasRight ? (float)ActualBorderRightWidth : 0),
            box.Bottom - (float)ActualBorderBottomWidth);
    }

    /// <summary>
    /// The smallest rectangle around the border boxes that this box has on its lines, without the empty ones. Empty if there
    /// are no others.
    /// </summary>
    internal RectangleF BoxAroundItsLines
    {
        get
        {
            RectangleF? around = null;
            foreach (var line in Rectangles.Keys)
            {
                var box = InlineBorderBoxOn(line);

                if (box is not { Width: 0, Height: 0 })
                    around = around is { } others ? RectangleF.Union(others, box) : box;
            }

            return around ?? RectangleF.Empty;
        }
    }
}
