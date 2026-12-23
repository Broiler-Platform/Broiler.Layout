using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A percentage of the height of a cell is one of the height of its row where the table declares a <c>height</c>, whatever
/// that comes to, and is <c>auto</c> where neither does.
/// </summary>
/// <remarks>
/// <para>
/// It went by the height that a table has while it is laid out: one that a column flexes had one then in any case, and one
/// with a percentage of nothing, or with <c>fit-content</c>, had none.
/// </para>
/// <para>
/// All places are measured in Chromium 159, and asserted after a second layout, too.
/// </para>
/// </remarks>
public sealed class TableDeclaredHeightTests
{
    /// <summary>
    /// A box with <c>height: 100%</c> beside a cell with 50px in it. A percentage of nothing and the keywords for the
    /// height of the content count as a <c>height</c>, and a <c>min-height</c> does not.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:1px", 50)]
    [InlineData("height:50%", 50)]
    [InlineData("height:calc(50% + 1px)", 50)]
    [InlineData("height:fit-content", 50)]
    [InlineData("height:min-content", 50)]
    [InlineData("height:max-content", 50)]
    [InlineData("", 20)]
    [InlineData("min-height:10px", 20)]
    public void A_Percentage_Of_Nothing_Is_A_Height_As_Well(string table, int height) =>
        AssertPlaces($"0,0 20x50(0,0 10x50(0,0 10x{height}(0,0 10x20)) 10,0 10x50(10,0 10x50))",
            Table(table, Item("height:100%", Item("width:10px;height:20px")), Item("width:10px;height:50px")));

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
    [InlineData("min-height:120px", "height:50%", "height:100%", 110)]
    public void A_Table_That_A_Column_Flexes_Goes_By_Its_Own_Height(string column, string table, string box, int height) =>
        AssertPlaces($"0,0 800x120(0,0 30x110(0,0 30x110(0,0 30x{height}(0,0 30x40))) 0,110 10x10)",
            Item("display:flex;flex-direction:column;align-items:flex-start;" + column,
                Table("flex-grow:1;" + table, Item(box, Item("width:30px;height:40px"))), Item("width:10px;height:10px")));

    /// <summary>
    /// A pane that scrolls takes the room that its row leaves it. So it does not make a table with <c>height: 1px</c> taller
    /// where it is by itself, nor in a column, which measures the table without that height first. Of two values of
    /// <c>overflow</c>, the second counts.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("overflow:auto", 1)]
    [InlineData("overflow:hidden auto", 1)]
    [InlineData("overflow:auto hidden", 40)]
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

    /// <summary>A table with each of <paramref name="content"/> in a cell of its own, beside each other.</summary>
    private static Action<CssBox> Table(string style, params Action<CssBox>[] content) =>
        Item("display:table;" + style,
            Item("display:table-row", [.. content.Select(item => Item("display:table-cell;vertical-align:top", item))]));
}
