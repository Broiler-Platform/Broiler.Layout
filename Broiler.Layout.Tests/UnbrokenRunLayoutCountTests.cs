using Broiler.Layout.Diagnostics;

namespace Broiler.Layout.Tests;

/// <summary>
/// How wide a box of vertical text is, only its layout tells. Where the line may not break before one, it is laid out once more
/// for that, before the line gets to it, but the ones in it are not, each time that it is.
/// </summary>
/// <remarks>
/// <para>
/// In a nest of them, the layouts would double with every level otherwise: 12 levels took 8,193 of them, and 24 came to no end.
/// </para>
/// <para>
/// Serialized, because <see cref="LayoutWorkTrace"/> is switched on for the whole process.
/// </para>
/// </remarks>
[Collection(nameof(UnbrokenRunLayoutCountTests))]
[CollectionDefinition(nameof(UnbrokenRunLayoutCountTests), DisableParallelization = true)]
public sealed class UnbrokenRunLayoutCountTests
{
    private const string Vertical = "display:inline-block;white-space:normal;writing-mode:vertical-rl";
    private const string Horizontal = "white-space:normal;writing-mode:horizontal-tb";

    [Theory]
    [InlineData($"<b style='{Vertical}'><div>{{0}}</div></b>")]
    [InlineData($"<b style='{Vertical}'><div style='{Horizontal}'>{{0}}</div></b>")]
    [InlineData($"<b style='{Vertical}'>c <i style='display:inline-block;{Horizontal}'><div>{{0}}</div></i></b>")]
    [InlineData($"<b style='{Vertical}'>c <u style='white-space:nowrap'>d<i style='display:inline-block;{Horizontal}'><div>{{0}}</div></i></u></b>")]
    public void A_Nest_Of_Vertical_Text_Does_Not_Double_With_Each_Level(string box)
    {
        foreach (int depth in (int[])[12, 24])
        {
            long layouts = Layouts(box, depth);
            Assert.True(layouts <= depth * depth, $"{layouts} layouts at {depth} levels");
        }
    }

    /// <summary>
    /// How many layouts a page takes with <paramref name="depth"/> of <paramref name="box"/> in each other, each after a text that
    /// the line may break before, but not between the two.
    /// </summary>
    private static long Layouts(string box, int depth)
    {
        string content = "x";

        for (int level = 0; level < depth; level++)
            content = $"a <u style='white-space:nowrap'>b{string.Format(box, content)}</u>";

        var page = new LayoutTestPage("600px");
        MarkupBoxes.Add(page.Block, $"<div>{content}</div>");
        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;

        try
        {
            page.Layout();
            return LayoutWorkTrace.Counts()[LayoutWorkTrace.Counters.BoxesLaidOut];
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }
}
