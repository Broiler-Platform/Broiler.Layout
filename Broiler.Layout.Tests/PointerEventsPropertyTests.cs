using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>pointer-events</c> is for who looks for what is at a point: the layout only hands it on, to what is in the box as well.
/// </summary>
public class PointerEventsPropertyTests
{
    private static readonly Uri BaseUrl = new("https://example.test/");

    [Fact]
    public void It_Is_Inherited()
    {
        var box = new CssBox(null, null, BaseUrl);
        Assert.Equal("auto", CssUtils.GetPropertyValue(box, "pointer-events"));

        CssUtils.SetPropertyValue(box, "pointer-events", "none");
        var inside = new CssBox(box, null, BaseUrl);
        inside.InheritStyle();
        Assert.Equal("none", CssUtils.GetPropertyValue(inside, "pointer-events"));

        CssUtils.SetPropertyValue(inside, "pointer-events", "auto");
        Assert.Equal(("none", "auto"), (box.PointerEvents, inside.PointerEvents));
    }
}
