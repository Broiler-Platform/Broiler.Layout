using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// How often boxes are measured around images that give way (see <see cref="ImageThatGivesWayTests"/>). The count is a
/// switch for the whole process, so nothing else runs beside these tests.
/// </summary>
[Collection(nameof(ImageMeasurementCountTests))]
[CollectionDefinition(nameof(ImageMeasurementCountTests), DisableParallelization = true)]
public sealed class ImageMeasurementCountTests
{
    /// <summary>
    /// Boxes in one another, each with an image: twice as many of them are measured no more than four times as often, for
    /// each measures those in it once. With <c>width: max-content</c>, a box was measured once more to find how wide it is
    /// by itself, and each level took twice the measurements of the one in it: 16 levels took 0.6 seconds.
    /// </summary>
    [Theory]
    [InlineData("width:max-content")]
    [InlineData("float:left")]
    [InlineData("display:inline-block")]
    public void Nested_Boxes_Are_Not_Measured_Twice_As_Often_With_Each_Level(string style)
    {
        long visits = Visits(8, style);

        Assert.InRange(visits, 1, 10_000);
        Assert.InRange(Visits(16, style), visits, visits * 5);
    }

    private static long Visits(int depth, string style)
    {
        var page = new LayoutTestPage("1000px");
        var parent = Styled(page.Block, "float:left");

        for (int level = 0; level < depth; level++)
        {
            parent = Styled(parent, style);
            Image(parent, 400, 200, "width:50%");
        }

        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;
        try
        {
            page.Layout();
            return LayoutWorkTrace.Counts().GetValueOrDefault(LayoutWorkTrace.Counters.IntrinsicVisits);
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }
}
