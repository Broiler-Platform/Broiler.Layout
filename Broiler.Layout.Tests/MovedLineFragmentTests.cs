using System.Drawing;
using Broiler.Layout.IR;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>The bounds of a line in the fragment tree are around the words on it, also where its block has been moved.</summary>
/// <remarks>
/// They stayed where the line was laid out. A host that looks up the words of an underline by them found none, and drew it
/// at another place and as thick as it is without a font.
/// </remarks>
public sealed class MovedLineFragmentTests
{
    [Theory]
    [InlineData("", "", 0, 0)]
    [InlineData("position:relative;left:50px;top:100px", "", 50, 100)]
    [InlineData("display:flex;height:100px;align-items:flex-end;justify-content:flex-end", "", 760, 84)]
    [InlineData("display:grid;grid-template-columns:50px 50px;justify-items:end", "width:40px;grid-column:2", 60, 0)]
    public void They_Move_With_It(string outer, string inner, int left, int top)
    {
        var page = new LayoutTestPage("800px");
        Words(Styled(Styled(page.Block, outer), inner), "aa bb");
        page.Layout();

        var line = Assert.Single(Lines(FragmentTreeBuilder.Build(page.Root)));
        Assert.Equal(new RectangleF(left, top, 40, 16), new RectangleF(line.X, line.Y, line.Width, line.Height));
        Assert.Equal((left, top), ((int)line.Inlines[0].X, (int)line.Inlines[0].Y));
    }

    private static IEnumerable<LineFragment> Lines(Fragment fragment) => (fragment.Lines ?? []).Concat(fragment.Children.SelectMany(Lines));
}
