using System.Drawing;

namespace Broiler.Layout.Engine;

/// <summary>
/// How far the edges of an inline box on a line are from those of its rectangle there (<see cref="CssLineBox.Rectangles"/>).
/// </summary>
/// <remarks>
/// <para>
/// An inline box is as tall as its own font, whatever it holds (CSS 2.1 §10.6.1). The rectangle is around what the box
/// holds, and its background is painted there. Around an inline-block of 100px that stands on the baseline of 100px text,
/// the rectangle reaches up to the top of the inline-block, where the box begins below that, at the top of the font.
/// </para>
/// <para>
/// This is the difference, and not the box: whatever moves a line later moves its rectangles, and the box goes with them.
/// </para>
/// </remarks>
internal readonly record struct FontBoxEdges(float Left, float Top, float Right, float Bottom)
{
    /// <summary>The inline box whose rectangle is <paramref name="rectangle"/>.</summary>
    internal RectangleF BoxOf(RectangleF rectangle) => RectangleF.FromLTRB(
        rectangle.Left + Left, rectangle.Top + Top, rectangle.Right + Right, rectangle.Bottom + Bottom);

    /// <summary>
    /// The same on a line of vertical text, once that is turned: the top of the line is at its left then, or at its right if
    /// it is <paramref name="mirrored"/>.
    /// </summary>
    internal FontBoxEdges Turned(bool mirrored) => mirrored ? new(-Bottom, 0, -Top, 0) : new(Top, 0, Bottom, 0);
}
