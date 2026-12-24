using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A grid lays a table out in its area, which is its containing block (CSS Grid §6.2), as any other block. The width of the
/// table, and where its lines break, are what they are there.
/// </summary>
/// <remarks>
/// <para>
/// A table was laid out in the whole grid, and then resized to its area. And a grid with tracks that it names on one axis
/// alone was laid out as one column for it, without those.
/// </para>
/// <para>
/// All places are measured in Chromium 159, and asserted after a second layout, too.
/// </para>
/// </remarks>
public sealed class TableInGridAreaTests
{
    /// <summary>Tables are in the columns of a grid, whether it has a <c>grid-template-rows</c> as well or not, or only that.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid-template-columns:200px 100px")]
    [InlineData("grid-template:20px / 200px 100px")]
    [InlineData("grid-auto-flow:column;grid-auto-columns:200px;grid-template-rows:20px")]
    public void Tables_Are_Beside_Each_Other_In_Columns(string tracks) =>
        AssertPlaces("0,0 800x20(0,0 200x20(0,0 200x20(0,0 5x20)) 200,0 100x20(200,0 100x20(200,0 5x20)))",
            Item("display:grid;" + tracks, Table("", Cell(5)), Table("width:100px", Cell(5))));

    /// <summary>
    /// A table fills its area, or is as wide as it says by that, or as its cells need. The area is 200px wide here, in a grid
    /// of 800px, and the cells have 30px and 60px in them.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 0, 200)]
    [InlineData("width:75%", 0, 150)]
    [InlineData("width:calc(100% - 20px)", 0, 180)]
    [InlineData("width:150px", 0, 150)]
    [InlineData("width:25%", 0, 90)]
    [InlineData("max-width:75%", 0, 150)]
    [InlineData("margin:0 20px 0 10px", 10, 170)]
    [InlineData("justify-self:start", 0, 90)]
    [InlineData("justify-self:center", 55, 90)]
    [InlineData("justify-self:end", 110, 90)]
    [InlineData("margin:0 auto", 55, 90)]
    [InlineData("width:75%;justify-self:end", 50, 150)]
    public void Its_Width_Is_One_In_Its_Area(string table, int left, int width)
    {
        foreach (string rows in (string[])["", "grid-template-rows:20px;", "height:20px;"])
        {
            var page = new LayoutTestPage("800px");
            Item($"display:grid;{rows}grid-template-columns:200px 100px", Table(table, Cell(30), Cell(60)), Item("height:20px"))(page.Block);
            var box = page.Block.Boxes[0].Boxes[0];

            foreach (string layout in (string[])["first", "second"])
            {
                page.Layout();
                Assert.Equal((rows, layout, $"{left}+{width}"), (rows, layout, $"{Rounded(box.Location.X)}+{Rounded(box.Size.Width)}"));
                Assert.Equal(box.Size.Width, box.Boxes[0].Boxes.Sum(cell => cell.Size.Width), 1);
            }
        }
    }

    /// <summary>It is so for a table with nothing in it, which takes no layout.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 0, 200)]
    [InlineData("width:75%", 0, 150)]
    [InlineData("width:150px;justify-self:end", 50, 150)]
    [InlineData("border:3px solid;justify-self:start", 0, 6)]
    public void So_Is_That_Of_An_Empty_Table(string table, int left, int width) =>
        AssertPlaces($"0,0 800x20({left},0 {width}x20 200,0 100x20)",
            Item("display:grid;grid-template-columns:200px 100px", Item("display:table;" + table), Item("height:20px")));

    /// <summary>
    /// The lines in a table break where its area ends, and its row is as tall as they are. A word is 24px wide here, and a
    /// line 16px tall.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(40, 40, 48)]
    [InlineData(80, 80, 32)]
    [InlineData(200, 88, 16)]
    [InlineData(200, 200, 16, "")]
    [InlineData(200, 60, 32, "width:30%")]
    public void Its_Lines_Break_Where_Its_Area_Ends(int area, int width, int height, string table = "justify-self:start") =>
        AssertPlaces($"0,0 800x{height}(0,0 {width}x{height}(0,0 {width}x{height}) {area},0 {800 - area}x{height})",
            Item($"display:grid;grid-template-columns:{area}px 1fr",
                Table(table, Item("display:table-cell;vertical-align:top", parent => Words(parent, "one two six"))), Item("")));

    /// <summary>
    /// With an <c>aspect-ratio</c>, it does not fill its area in height, but is as tall as that makes it, unless its own
    /// alignment stretches it (CSS Grid §6.2).
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("aspect-ratio:2", 200, 100)]
    [InlineData("width:75%;aspect-ratio:2", 150, 75)]
    [InlineData("width:100px;aspect-ratio:2;align-self:stretch", 100, 150)]
    [InlineData("height:80px;aspect-ratio:2", 160, 80)]
    public void Its_Ratio_Gives_It_The_Other_Size(string table, int width, int height) =>
        AssertPlaces($"0,0 800x150(0,0 {width}x{height}(0,0 {width}x{height}(0,0 20x20)))",
            Item("display:grid;grid-template:150px / 200px", Table(table, Cell(20))));

    /// <summary>
    /// A table asks as much of the columns and the rows as any item: what is in it, or its least width or height if it has
    /// one, or none where it hides what it has no room for. It scrolls nothing, and so <c>overflow: auto</c> is none. What is
    /// in the table takes 40px by 20px here, in a grid of 30px by 15px, and a box of 5px by 5px is after it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 40, 20)]
    [InlineData("overflow:auto", 40, 20)]
    [InlineData("overflow:hidden", 25, 10)]
    [InlineData("min-width:0;min-height:0", 25, 10)]
    [InlineData("min-width:10px;min-height:5px", 25, 10)]
    [InlineData("max-height:5px", 40, 20)]
    public void It_Asks_As_Much_Of_The_Tracks_As_Any_Item(string table, int right, int bottom)
    {
        AssertPlaces($"0,0 30x20(0,0 40x20(0,0 40x20(0,0 40x20)) {right},0 5x5)",
            Item("display:grid;width:30px;grid-template-columns:1fr 5px", Table(table, Cell(40)), Item("height:5px")));
        AssertPlaces($"0,0 800x15(0,0 100x20(0,0 100x20(0,0 40x20)) 0,{bottom} 100x5)",
            Item("display:grid;height:15px;grid-template-columns:100px", Table(table, Cell(40)), Item("height:5px")));
    }

    /// <summary>
    /// A pane that scrolls takes the room that its row leaves it where the table has a <c>height</c>, whatever that comes to,
    /// and so does not make the row of the grid taller. Without one, it is as tall as its content. Here, there are 10px above
    /// the pane and 40px in it, and 30px in the cell beside them.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:100%", 30, 30)]
    [InlineData("height:50%", 30, 30)]
    [InlineData("height:1px", 30, 30)]
    [InlineData("height:fit-content", 30, 30)]
    [InlineData("min-height:1px", 50, 40)]
    [InlineData("", 50, 40)]
    public void A_Pane_In_It_Makes_No_Row_Taller(string table, int height, int pane)
    {
        string cells = $"(0,0 50x{height}(0,0 50x10 0,10 50x{pane}(0,10 5x40)) 50,0 50x{height}(50,0 5x30))";

        AssertPlaces($"0,0 100x{height + 5}(0,0 100x{height}{cells} 0,{height} 100x5)",
            Item("display:grid;width:100px", Table(table,
                Item("display:table-cell;vertical-align:top", Item("height:10px"), Item("height:100%;overflow:auto", Item("width:5px;height:40px"))),
                Item("display:table-cell;vertical-align:top", Item("width:5px;height:30px"))), Item("height:5px")));
    }

    private static Action<CssBox> Table(string style, params Action<CssBox>[] cells) =>
        Item("display:table;" + style, Item("display:table-row", cells));

    /// <summary>A cell with a box in it that is <paramref name="content"/> px wide and 20px tall.</summary>
    private static Action<CssBox> Cell(int content) =>
        Item("display:table-cell;vertical-align:top", Item($"width:{content}px;height:20px"));
}
