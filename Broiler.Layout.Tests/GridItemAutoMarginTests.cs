using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Grid §10.2: the <c>auto</c> side margins of a grid item with a width of its own take the free
/// space of its grid area, before <c>justify-self</c> aligns it there.
/// </summary>
/// <remarks>
/// <para>
/// An item is laid out as a block of the whole grid before the grid has its columns, and its margins
/// were solved for that, if they were solved at all: only an <c>inline-grid</c> with a width, which is
/// not measured first, had them right, and only with a single column. With two, an item with
/// <c>margin: 0 auto</c> was centred in the grid and not in its column.
/// </para>
/// <para>
/// Each number is how far a 50px item is from the left of its 200px wide grid, measured in Chromium
/// 159. The seven are for the margins of <see cref="Margins"/>, in that order.
/// </para>
/// </remarks>
public sealed class GridItemAutoMarginTests
{
    private static readonly (string Left, string Right)[] Margins =
        [("0", "0"), ("auto", "auto"), ("auto", "0"), ("0", "auto"), ("auto", "10px"), ("10px", "auto"), ("10px", "20px")];

    [Theory(Timeout = 600000)]
    [InlineData("grid", "200px", "0 75 150 0 140 10 10", "150 75 150 0 140 10 130")]
    [InlineData("grid", "100px 100px", "0 25 50 0 40 10 10", "150 125 150 100 140 110 130")]
    [InlineData("inline-grid", "200px", "0 75 150 0 140 10 10", "150 75 150 0 140 10 130")]
    [InlineData("inline-grid", "100px 100px", "0 25 50 0 40 10 10", "150 125 150 100 140 110 130")]
    [InlineData("inline-grid", "auto", "0 75 150 0 140 10 10", "150 75 150 0 140 10 130")]
    public void They_Take_The_Free_Space_Of_The_Items_Area(string display, string columns, string ltr, string rtl)
    {
        Assert.Equal(ltr, Lefts(display, columns, "ltr"));
        Assert.Equal(rtl, Lefts(display, columns, "rtl"));
    }

    /// <summary>
    /// Where <c>justify-items: center</c> aligns the items, it aligns one with no <c>auto</c> margin
    /// alone, by the space its margins leave.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid")]
    [InlineData("inline-grid")]
    public void They_Come_Before_Alignment(string display) =>
        Assert.Equal("75 75 150 0 140 10 70", Lefts(display, "200px", "ltr", grid => grid.JustifyItems = "center"));

    /// <summary>
    /// An item of <c>auto</c> width fills its area, 100px, and is laid out again to: there its margins
    /// are not solved for the grid either, and the 50px block in it, with <c>margin: 0 auto</c>, is
    /// 25px in.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid", "ltr", "0 100")]
    [InlineData("grid", "rtl", "100 0")]
    [InlineData("inline-grid", "ltr", "0 100")]
    [InlineData("inline-grid", "rtl", "100 0")]
    public void An_Item_That_Fills_Its_Area_Stands_In_It(string display, string direction, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Grid(page, display, "100px 100px", direction);
        var blocks = new List<CssBox>();

        for (int i = 0; i < 2; i++)
            blocks.Add(Item(LayoutTestPage.Box(grid, box => box.Direction = direction), direction, "auto", "auto"));

        page.Layout();

        Assert.Equal(expected, Join(grid.Boxes.Select(item => item.Location.X - grid.ClientLeft)));
        Assert.Equal("100 100", Join(grid.Boxes.Select(item => (double)item.Size.Width)));
        Assert.Equal("25 25", Join(blocks.Select(block => block.Location.X - (double)block.ParentBox!.Location.X)));
    }

    /// <summary>
    /// Laid out again at another width, with two columns of a share each: 400, 200 and 400px wide, the
    /// grid has its first item in the middle of a 200, a 100 and a 200px column.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid")]
    [InlineData("inline-grid")]
    public void Each_Layout_Solves_Them_For_Its_Own_Columns(string display)
    {
        var page = new LayoutTestPage("800px");
        var grid = Grid(page, display, "1fr 1fr", "ltr");
        var item = Item(grid, "ltr", "auto", "auto");
        var lefts = new List<double>();

        foreach (string width in (string[])["400px", "200px", "400px"])
        {
            grid.Width = width;
            page.Layout();
            lefts.Add(item.Location.X - grid.ClientLeft);
        }

        Assert.Equal("75 25 75", Join(lefts));
    }

    /// <summary>How far an item is from the left of its grid with each pair of <see cref="Margins"/>.</summary>
    private static string Lefts(string display, string columns, string direction, Action<CssBox>? style = null)
    {
        var lefts = new List<double>();

        foreach (var (left, right) in Margins)
        {
            var page = new LayoutTestPage("800px");
            var grid = Grid(page, display, columns, direction);
            style?.Invoke(grid);
            var item = Item(grid, direction, left, right);

            page.Layout();
            lefts.Add(item.Location.X - grid.ClientLeft);
        }

        return Join(lefts);
    }

    private static CssBox Grid(LayoutTestPage page, string display, string columns, string direction) =>
        LayoutTestPage.Box(page.Block, box =>
            (box.Display, box.GridTemplateColumns, box.Direction, box.Width) = (display, columns, direction, "200px"));

    private static CssBox Item(CssBox grid, string direction, string marginLeft, string marginRight) =>
        LayoutTestPage.Box(grid, box =>
            (box.Direction, box.Width, box.Height, box.MarginLeft, box.MarginRight) = (direction, "50px", "10px", marginLeft, marginRight));

    private static string Join(IEnumerable<double> values) =>
        string.Join(" ", values.Select(value => (int)Math.Round(value, MidpointRounding.AwayFromZero)));
}
