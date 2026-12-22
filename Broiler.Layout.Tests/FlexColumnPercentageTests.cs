namespace Broiler.Layout.Tests;

/// <summary>
/// In a column flex container whose height comes from its items, a <c>flex-basis</c> in percent is
/// <c>content</c> (CSS Flexbox §7.2.3), and a <c>min-height</c> or <c>max-height</c> in percent no
/// limit (CSS2.1 §10.7).
/// </summary>
/// <remarks>
/// <para>
/// A reversed column took them of what its items came to, and so did one that wraps and has its line
/// placed by <c>align-content</c>: with <c>flex: 0 0 100%</c>, which the full-width columns of a grid
/// framework have, each of two items was as tall as both.
/// </para>
/// <para>
/// The items hold boxes 60px and 20px tall. Each is given by how far its top is from the
/// container's, and by its height, as measured in Chromium 159.
/// </para>
/// </remarks>
public sealed class FlexColumnPercentageTests
{
    [Theory(Timeout = 600000)]
    [InlineData("flex-basis:100%")]
    [InlineData("flex-basis:50%")]
    [InlineData("flex-basis:stretch")]
    [InlineData("min-height:100%")]
    [InlineData("min-height:50%")]
    [InlineData("max-height:50%")]
    [InlineData("max-height:10%")]
    public void A_Percentage_Of_A_Height_From_The_Items_Is_None(string item)
    {
        foreach (string wrap in (string[])["nowrap", "wrap"])
        {
            Assert.Equal("80: 20+60 0+20", Column($"flex-flow:column-reverse {wrap}", item));
            Assert.Equal("80: 0+60 60+20", Column($"flex-flow:column {wrap};align-content:flex-start", item));
        }
    }

    /// <summary>Control, which passes before and after: a container with a height, 200px here.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex-basis:50%", "200: 100+100 0+100")]
    [InlineData("min-height:50%", "200: 100+100 0+100")]
    [InlineData("max-height:10%", "200: 180+20 160+20")]
    public void Control_A_Percentage_Of_A_Given_Height(string item, string expected) =>
        Assert.Equal(expected, Column("flex-flow:column-reverse nowrap;height:200px", item));

    /// <summary>The height of the container, and the top and height of each item.</summary>
    private static string Column(string container, string item)
    {
        var page = new LayoutTestPage("200px");
        var column = LayoutTestPage.Styled(page.Block, "display:flex;" + container);

        foreach (int tall in (int[])[60, 20])
            LayoutTestPage.Styled(LayoutTestPage.Styled(column, "flex-shrink:0;" + item), $"width:40px;height:{tall}px");

        page.Layout();

        return $"{Rounded(column.Size.Height)}: " + string.Join(" ", column.Boxes.Select(box =>
            $"{Rounded(box.Location.Y - column.ClientTop)}+{Rounded(box.ActualBottom - box.Location.Y)}"));
    }

    private static int Rounded(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
