using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// <see cref="LayoutDiagnostics"/> names what the layout engine was handed and did not apply as
/// written: the properties it does not model and the fallbacks it takes.
/// </summary>
/// <remarks>The hooks are process-wide, so these tests do not run beside each other.</remarks>
[Collection(nameof(LayoutDiagnosticsTests))]
[CollectionDefinition(nameof(LayoutDiagnosticsTests), DisableParallelization = true)]
public sealed class LayoutDiagnosticsTests
{
    private static readonly Uri BaseUrl = new("https://example.test/");

    [Fact(Timeout = 600000)]
    public void A_Property_The_Box_Does_Not_Model_Is_Reported()
    {
        var reported = Record(static () =>
        {
            var box = new CssBox(null, null, BaseUrl);
            CssUtils.SetPropertyValue(box, "frobnicate-marker", "1px");
            CssUtils.SetPropertyValue(box, "color", "red");
            CssUtils.SetPropertyValue(box, "--custom-marker", "1");
        }, static handler => LayoutDiagnostics.PropertyNotModeled = handler, static () => LayoutDiagnostics.PropertyNotModeled = null);

        Assert.Equal([("frobnicate-marker", "1px")], reported);
    }

    /// <summary>The box has the height of its columns, but they are not laid out by it.</summary>
    [Fact(Timeout = 600000)]
    public void A_Column_Height_Is_Kept_And_Reported()
    {
        var box = new CssBox(null, null, BaseUrl);
        var reported = Record(() => CssUtils.SetPropertyValue(box, "column-height", "44px"),
            static handler => LayoutDiagnostics.PropertyNotModeled = handler, static () => LayoutDiagnostics.PropertyNotModeled = null);

        Assert.Equal("44px", box.ColumnHeight);
        Assert.Equal([("column-height", "44px")], reported);
    }

    /// <summary>
    /// The cascade hands a box <c>margin</c> beside <c>margin-top</c> and the rest, because the style
    /// engine's expansion keeps the shorthand; the longhands are applied, so the shorthand is no gap.
    /// <c>place-items</c> likewise expands into <c>align-items</c> and <c>justify-items</c>.
    /// <c>animation</c> has no expanded longhands here, so it is reported.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Shorthand_Is_Reported_Only_When_No_Longhand_Stands_In_For_It()
    {
        var reported = Record(static () =>
        {
            var box = new CssBox(null, null, BaseUrl);
            CssUtils.SetPropertyValue(box, "margin", "8px");
            CssUtils.SetPropertyValue(box, "border", "1px solid red");
            CssUtils.SetPropertyValue(box, "border-color", "red blue");
            CssUtils.SetPropertyValue(box, "outline", "3px dotted red");
            CssUtils.SetPropertyValue(box, "animation", "spin 2s steps(4) infinite");
            CssUtils.SetPropertyValue(box, "place-items", "center");
        }, static handler => LayoutDiagnostics.PropertyNotModeled = handler, static () => LayoutDiagnostics.PropertyNotModeled = null);

        Assert.Equal([("animation", "spin 2s steps(4) infinite")], reported);
    }

    [Fact(Timeout = 600000)]
    public void An_Unsupported_Timing_Function_Is_Reported_As_Sampled_Linearly()
    {
        double sampled = 0;
        var reported = Record(() =>
        {
            sampled = CssAnimationResolver.ApplyTimingFunction(0.25, "steps(4, end)");
            CssAnimationResolver.ApplyTimingFunction(0.25, "ease-in");
        }, static handler => LayoutDiagnostics.FallbackTaken = handler, static () => LayoutDiagnostics.FallbackTaken = null);

        Assert.Equal(0.25, sampled);
        var (feature, detail) = Assert.Single(reported);
        Assert.Equal("animation-timing-function", feature);
        Assert.Contains("steps(4, end)", detail, StringComparison.Ordinal);
    }

    [Fact(Timeout = 600000)]
    public void Only_A_Grid_That_Declares_A_Template_Is_Reported_As_Approximated()
    {
        Assert.Null(CssBox.DescribeApproximatedTemplates(null, "none"));
        Assert.Null(CssBox.DescribeApproximatedTemplates("  ", null));

        var described = CssBox.DescribeApproximatedTemplates("minmax(min(10rem, 100%), 1fr)", "none");
        Assert.NotNull(described);
        Assert.Contains("minmax(min(10rem, 100%), 1fr)", described, StringComparison.Ordinal);
        Assert.DoesNotContain("grid-template-areas", described, StringComparison.Ordinal);

        Assert.Contains("grid-template-areas: \"a b\"", CssBox.DescribeApproximatedTemplates("none", "none", "\"a b\""), StringComparison.Ordinal);
    }

    [Fact(Timeout = 600000)]
    public void A_Throwing_Handler_Does_Not_Break_The_Layout()
    {
        LayoutDiagnostics.PropertyNotModeled = static (_, _) => throw new InvalidOperationException("handler-marker");
        try
        {
            var box = new CssBox(null, null, BaseUrl);
            CssUtils.SetPropertyValue(box, "frobnicate-marker", "1px");
            CssUtils.SetPropertyValue(box, "color", "red");
        }
        finally
        {
            LayoutDiagnostics.PropertyNotModeled = null;
        }
    }

    private static List<(string, string)> Record(Action work, Action<Action<string, string>> subscribe, Action unsubscribe)
    {
        var reported = new List<(string, string)>();
        subscribe((first, second) =>
        {
            lock (reported)
                reported.Add((first, second));
        });
        try
        {
            work();
        }
        finally
        {
            unsubscribe();
        }

        return reported;
    }
}
