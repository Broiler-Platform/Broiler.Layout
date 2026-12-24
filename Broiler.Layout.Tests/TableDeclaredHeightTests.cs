using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A percentage of the height of a cell is one of the height of its row where the table has a <c>height</c> of its own, and
/// is <c>auto</c> where neither has one.
/// </summary>
/// <remarks>
/// <para>
/// In a flex column it went by the height that the table is laid out with: none while the column measures it, and one in any
/// case once the column has flexed it.
/// </para>
/// <para>
/// All places are measured in Chromium 159, and asserted after a second layout, too.
/// </para>
/// <para>
/// Serialized, because the tests of the work take <see cref="LayoutWorkTrace"/>'s process-wide latch.
/// </para>
/// </remarks>
[Collection(nameof(TableDeclaredHeightTests))]
[CollectionDefinition(nameof(TableDeclaredHeightTests), DisableParallelization = true)]
public sealed class TableDeclaredHeightTests
{
    /// <summary>
    /// The height that a column flexes a table to is none that the table declares. So a percentage in its cells is
    /// <c>auto</c> without one, and with one it is of the height that the cell has got.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:120px", "", "height:100%", 40)]
    [InlineData("height:120px", "", "min-height:100%", 40)]
    [InlineData("height:120px", "min-height:60px", "height:100%", 40)]
    [InlineData("height:120px", "height:1px", "height:100%", 110)]
    [InlineData("height:120px", "height:1px", "height:50%", 55)]
    [InlineData("min-height:120px", "", "height:100%", 40)]
    [InlineData("height:120px", "height:fit-content", "height:100%", 110)]
    [InlineData("min-height:120px", "height:1px", "height:100%", 110)]
    [InlineData("min-height:120px", "height:50%", "height:100%", 110)]
    public void A_Table_That_A_Column_Flexes_Goes_By_Its_Own_Height(string column, string table, string box, int height) =>
        AssertPlaces($"0,0 800x120(0,0 30x110(0,0 30x110(0,0 30x{height}(0,0 30x40))) 0,110 10x10)",
            Item("display:flex;flex-direction:column;align-items:flex-start;" + column,
                Table("flex-grow:1;" + table, Item(box, Item("width:30px;height:40px"))), Item("width:10px;height:10px")));

    /// <summary>
    /// A box with <c>height: 100%</c> beside a cell with 50px in it fills its row where the column does not flex the table,
    /// too. The column has laid the table out as tall as it stays when it measured it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:120px", "height:1px", 50)]
    [InlineData("height:120px", "height:50px", 50)]
    [InlineData("height:50px", "height:1px", 50)]
    [InlineData("", "height:1px", 50)]
    [InlineData("height:120px", "", 20)]
    public void A_Table_That_A_Column_Does_Not_Flex_Has_Its_Percentages(string column, string table, int height) =>
        AssertPlaces($"0,0 800x{(column == "height:120px" ? 120 : 50)}(0,0 20x50(0,0 10x50(0,0 10x{height}(0,0 10x20)) 10,0 10x50(10,0 10x50)))",
            Item("display:flex;flex-direction:column;align-items:flex-start;" + column,
                Table(table, Item("height:100%", Item("width:10px;height:20px")), Item("width:10px;height:50px"))));

    /// <summary>
    /// A pane that scrolls takes the room that its row leaves it. So it does not make a table with <c>height: 1px</c> taller
    /// where it is by itself, nor in a column, which measures the table without that height first. Of two values of
    /// <c>overflow</c>, the second counts.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("overflow:auto", 1)]
    [InlineData("overflow:hidden auto", 1)]
    [InlineData("overflow-y:auto", 1)]
    [InlineData("overflow-x:hidden", 1)]
    [InlineData("overflow:auto hidden", 40)]
    [InlineData("overflow-y:hidden", 40)]
    public void A_Pane_That_Scrolls_Does_Not_Make_A_Table_Taller(string pane, int height)
    {
        var table = Table("height:1px", Item("height:100%;" + pane, Item("width:30px;height:40px")));
        string places = $"0,0 30x{height}(0,0 30x{height}(0,0 30x{height}(0,0 30x40)))";

        AssertPlaces(places, table);
        AssertPlaces($"0,0 800x120({places} 0,{height} 10x10)",
            Item("display:flex;flex-direction:column;align-items:flex-start;height:120px", table, Item("width:10px;height:10px")));
    }

    /// <summary>
    /// A pane that scrolls has the height of the area of a grid that the table takes, in a cell that takes all of that, and
    /// not the 40px of its content. A grid laid the table out before the area had a height, and not again.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid-template-rows:40px", "height:100%", 40)]
    [InlineData("grid-template-rows:100px", "height:100%", 100)]
    [InlineData("grid-template-rows:100px", "height:30%", 30)]
    [InlineData("height:100px", "height:100%", 100)]
    public void A_Pane_Has_The_Height_Of_The_Area_Of_A_Grid(string rows, string table, int height)
    {
        int area = rows.Contains("40px") ? 40 : 100;

        AssertPlaces($"0,0 800x{area}(0,0 100x{height}(0,0 100x{height}(0,0 100x{height}(0,0 30x40))))",
            Item("display:grid;grid-template-columns:100px;" + rows,
                Table(table + ";width:100px", Item("height:100%;overflow:auto", Item("width:30px;height:40px")))));
    }

    /// <summary>
    /// Control, which passes before and after: cells with percentages are laid out for their row, and again at its height. A
    /// column lays a table with a height out four times, and one of those only measures the table and leaves the second out.
    /// So ten blocks in such a cell are laid out seven times each at the most, and not eight.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Column_Does_Not_Finish_The_Cells_Of_A_Table_That_It_Measures()
    {
        Assert.InRange(Layouts(InAColumn(10)) - Layouts(InAColumn(0)), 10, 7 * 10);

        static Action<CssBox> InAColumn(int blocks) =>
            Item("display:flex;flex-direction:column;height:120px", Table("height:1px;flex-grow:1",
                Item("height:100%", [.. Enumerable.Repeat(Item("height:1px"), blocks)]), Item("width:10px;height:50px")));
    }

    /// <summary>
    /// Control, which passes before and after: <c>height: 100%</c> of nothing is not known. In browsers, it counts for the
    /// percentages in a cell all the same. But each cell beside a taller one would be laid out twice for that, and in a nest
    /// of such tables, everything once more with every level: 429 boxes for twelve tables, and not 63.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Nest_Of_Tables_Is_Not_Laid_Out_Twice_Per_Level()
    {
        long six = Layouts(Nest(6)), twelve = Layouts(Nest(12));
        Assert.True(twelve <= 2 * six, $"{six} boxes laid out for 6 levels, {twelve} for 12");

        static Action<CssBox> Nest(int levels) => levels == 0 ? Item("width:10px;height:10px")
            : Table("height:100%", Item($"width:5px;height:{30 + 20 * levels}px"), Item("height:100%", Nest(levels - 1)));
    }

    /// <summary>How many boxes the first layout of a page with <paramref name="content"/> lays out.</summary>
    private static long Layouts(Action<CssBox> content)
    {
        var page = new LayoutTestPage("800px");
        content(page.Block);
        LayoutWorkTrace.Enabled = true;

        try
        {
            LayoutWorkTrace.Reset();
            page.Layout();
            return LayoutWorkTrace.Counts()[LayoutWorkTrace.Counters.BoxesLaidOut];
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }

    /// <summary>A table with each of <paramref name="content"/> in a cell of its own, beside each other.</summary>
    private static Action<CssBox> Table(string style, params Action<CssBox>[] content) =>
        Item("display:table;" + style,
            Item("display:table-row", [.. content.Select(item => Item("display:table-cell;vertical-align:top", item))]));
}
