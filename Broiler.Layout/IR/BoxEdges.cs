using System;

namespace Broiler.Layout.IR;

public sealed class BoxEdges(double top, double right, double bottom, double left)
{
    public static BoxEdges Zero { get; } = new(0, 0, 0, 0);

    /// <summary>The edges given, <see cref="Zero"/> itself where there are none.</summary>
    internal static BoxEdges Of(double top, double right, double bottom, double left) =>
        top == 0 && right == 0 && bottom == 0 && left == 0 ? Zero : new BoxEdges(top, right, bottom, left);

    public double Top { get; } = top;
    public double Right { get; } = right;
    public double Bottom { get; } = bottom;
    public double Left { get; } = left;

    public override bool Equals(object? obj) =>
        obj is BoxEdges other &&
        Top == other.Top && Right == other.Right &&
        Bottom == other.Bottom && Left == other.Left;

    public override int GetHashCode() => HashCode.Combine(Top, Right, Bottom, Left);
}
