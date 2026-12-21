using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box remembers its place among its parent's boxes, and finds it again after boxes have moved.
/// </summary>
public sealed class SiblingIndexTests
{
    private readonly CssBox _parent = new LayoutTestPage("100px").Block;

    [Fact]
    public void Each_Box_Has_Its_Place()
    {
        AssertPlaces(Box(_parent), Box(_parent), Box(_parent));
    }

    /// <summary>
    /// Moved to the front, taken out, and put back at the end. Every box is asked before and after
    /// each move, so most have a place remembered that is no longer right.
    /// </summary>
    [Fact]
    public void Boxes_Are_Found_Again_After_They_Move()
    {
        CssBox a = Box(_parent), b = Box(_parent), c = Box(_parent);
        AssertPlaces(a, b, c);

        c.SetBeforeBox(a);
        AssertPlaces(c, a, b);

        c.ParentBox = null;
        AssertPlaces(a, b);
        Assert.Equal(-1, c.SiblingIndex);

        c.ParentBox = _parent;
        AssertPlaces(a, b, c);
    }

    /// <summary>A box its parent no longer holds, though it still names the parent, has no place.</summary>
    [Fact]
    public void A_Box_Its_Parent_Dropped_Has_No_Place()
    {
        CssBox a = Box(_parent), b = Box(_parent);
        AssertPlaces(a, b);

        _parent.Boxes.Remove(a);

        Assert.Equal(-1, a.SiblingIndex);
        Assert.Equal(0, b.SiblingIndex);
    }

    private void AssertPlaces(params CssBox[] boxes)
    {
        Assert.Equal(boxes, _parent.Boxes);
        Assert.Equal(Enumerable.Range(0, boxes.Length), boxes.Select(box => box.SiblingIndex));
    }
}
