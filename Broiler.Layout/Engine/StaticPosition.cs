namespace Broiler.Layout.Engine;

/// <summary>
/// The static position of an absolutely or fixed positioned box (CSS 2.1 §10.3.7, §10.6.4): where the
/// flow would have the box, given as the corner of its margin box that is there.
/// </summary>
/// <remarks>
/// A box goes where the text around it starts: to the right of that place in left-to-right text and to
/// the left of it in right-to-left text, whose static position holds its right edge. In vertical text
/// the lines go down or up the page, and one after another to the right or to the left of it.
/// </remarks>
/// <param name="X">Where its left margin edge is, or its right one.</param>
/// <param name="Y">Where its top margin edge is, or its bottom one.</param>
/// <param name="FromRight">Whether <paramref name="X"/> is that of the right edge.</param>
/// <param name="FromBottom">Whether <paramref name="Y"/> is that of the bottom edge.</param>
internal readonly record struct StaticPosition(double X, double Y, bool FromRight = false, bool FromBottom = false)
{
    internal StaticPosition Moved(double dx, double dy) => this with { X = X + dx, Y = Y + dy };
}
