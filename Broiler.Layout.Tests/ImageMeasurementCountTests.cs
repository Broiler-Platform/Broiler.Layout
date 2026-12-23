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

    /// <summary>
    /// A block in a link in an inline-block has no width itself, and the images in it ask it for the one it would have (see
    /// <see cref="ImageThatGivesWayTests.In_A_Block_In_A_Link"/>). Each block asks the one around it in turn, and measures its
    /// content for a limit that goes by that. If what is in it asked again meanwhile, it would take ten times the
    /// measurements with each level.
    /// </summary>
    [Fact]
    public void Nested_Blocks_In_A_Link_With_Limits_By_Their_Content()
    {
        long visits = Visits(2, "max-width:max-content", inLink: true);

        Assert.InRange(visits, 1, 1_000);
        Assert.InRange(Visits(4, "max-width:max-content", inLink: true), visits, visits * 10);
    }

    private static long Visits(int depth, string style, bool inLink = false)
    {
        var page = new LayoutTestPage("1000px");
        var parent = inLink ? Styled(Styled(page.Block, "display:inline-block"), "display:inline") : Styled(page.Block, "float:left");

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
