using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Lengths in <c>lh</c> and <c>rlh</c> go by the line height of the box and of the root.
/// </summary>
/// <remarks>
/// Line heights are looked up only for a length that may be in one of these units, by how it is
/// written. The box here has a line height of 20px, and the root one of 30px.
/// </remarks>
public sealed class LineHeightUnitTests
{
    private readonly CssBox _box;

    public LineHeightUnitTests()
    {
        var page = new LayoutTestPage("200px");
        page.Root.LineHeight = "30px";
        _box = Box(page.Block, box => box.LineHeight = "20px");
    }

    [Theory]
    [InlineData("2lh", 40)]
    [InlineData("0.5lh", 10)]
    [InlineData("2rlh", 60)]
    [InlineData("calc(1lh + 5px)", 25)]
    [InlineData("calc(1rlh + 5px)", 35)]
    [InlineData("max(1lh, 1rlh)", 30)]
    [InlineData("40px", 40)]
    [InlineData("2em", 32)]
    [InlineData("0", 0)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void Lengths_Go_By_The_Line_Heights(string? length, double expected)
    {
        _box.Height = length!;

        Assert.Equal(expected, _box.ActualHeight, 3);
    }
}
