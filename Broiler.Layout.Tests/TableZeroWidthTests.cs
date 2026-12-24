using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS 2.1 §17.5.2, CSS Tables 3: a zero is a width of a table like any other. No table is narrower than its columns need, so
/// it makes one as narrow as it gets.
/// </summary>
/// <remarks>
/// <para>
/// It counted as none, and the table was as wide as what is in it takes without a break. Each table here is around two 20px
/// inline-blocks with a space between them unless stated. That was 48px wide, on one line, and is 20px wide, on two.
/// </para>
/// <para>
/// All sizes and places are those of Chromium 159 unless a test says otherwise, after one layout and after another. The cells
/// are aligned to the top: how they stand in their row does not matter here.
/// </para>
/// </remarks>
public sealed class TableZeroWidthTests
{
    /// <summary>The borders that tables are tested with, and how far in they put a cell and what is in that.</summary>
    private static readonly (string Style, int Cell, int Content)[] Borders =
    [
        ("", 0, 0),
        ("border:3px solid;border-spacing:5px;padding:4px;", 12, 12),
        ("border:6px solid;border-collapse:collapse;", 3, 6),
    ];

    /// <summary>However it is written, and wherever the table is. A <c>max-width</c> that comes to nothing does the same.</summary>
    [Theory]
    [InlineData("width:0")]
    [InlineData("width:0px")]
    [InlineData("width:0em")]
    [InlineData("width:0%")]
    [InlineData("width:calc(0px)")]
    [InlineData("width:calc(10px - 20px)")]
    [InlineData("width:calc(100% - 900px)")]
    [InlineData("width:CALC((10px - 20px) * 2)")]
    [InlineData("width:min(0px, 50%)")]
    [InlineData("width:max(-5px, 0px)")]
    [InlineData("width:clamp(0px, 100% - 900px, 90px)")]
    [InlineData("box-sizing:border-box;width:0")]
    [InlineData("max-width:calc(0px)")]
    [InlineData("max-width:calc(100% - 900px)")]
    [InlineData("max-width:clamp(0px, 0%, 90px)")]
    [InlineData("width:100px;max-width:calc(10px - 20px)")]
    [InlineData("width:0;max-width:100px")]
    [InlineData("float:left;width:0")]
    [InlineData("position:absolute;width:0")]
    [InlineData("display:inline-table;vertical-align:top;width:0")]
    public void A_Zero_Makes_A_Table_As_Narrow_As_It_Gets(string style)
    {
        bool isInFlow = !style.Contains("float") && !style.Contains("position");

        foreach (var (borders, cell, content) in Borders)
        {
            int width = 20 + 2 * content, height = 32 + 2 * content;

            AssertPlaces($"0,0 800x{(isInFlow ? height : 0)}(0,0 {width}x{height}({cell},{cell} {width - 2 * cell}x{height - 2 * cell}"
                    + $"({content},{content} 20x10 {content},{content + 16} 20x10)))",
                Item("", Table(borders + style, Cell("", InlineBlocks))));
        }
    }

    /// <summary>A box around the table that goes by its content is as wide, and the table is so in any other, too.</summary>
    [Theory]
    [InlineData("float:left", true)]
    [InlineData("display:inline-block;vertical-align:top", true)]
    [InlineData("position:absolute", true)]
    [InlineData("width:max-content", true)]
    [InlineData("width:min-content", true)]
    [InlineData("display:inline-flex;vertical-align:top", true)]
    [InlineData("display:flex", false)]
    [InlineData("display:flex;flex-direction:column", false)]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", false)]
    [InlineData("display:grid", false)]
    [InlineData("display:grid;grid-template-columns:100px 50px;grid-template-rows:60px 10px;align-items:start", false)]
    public void A_Box_Around_It_Goes_By_That(string container, bool isAsWide)
    {
        foreach (string size in (string[])["width:0", "width:calc(0px)", "width:100px;max-width:calc(0px)"])
        foreach (var (borders, _, content) in Borders)
        {
            var page = new LayoutTestPage("300px");
            var around = Styled(page.Block, container);
            Table(borders + size, Cell("", InlineBlocks))(around);
            int width = 20 + 2 * content, height = 32 + 2 * content;

            foreach (string layout in (string[])["first", "second"])
            {
                page.Layout();
                var table = around.Boxes[0];
                Assert.Equal(
                    $"{borders}{size}, {layout} layout: {width}x{height} in {(isAsWide ? width : 300)}",
                    $"{borders}{size}, {layout} layout: {Rounded(table.Size.Width)}x{Rounded(table.Size.Height)} in {Rounded(around.Size.Width)}");
            }
        }
    }

    /// <summary>
    /// The table is placed by that width: against the right edge, in the middle, beside a float that leaves it as much room, or
    /// below one that does not. A right float began where it does now, but was 48px wide and ran out of its block.
    /// </summary>
    [Theory]
    [InlineData("float:right;width:0", 0, 280, 0)]
    [InlineData("margin:0 auto;width:0", 0, 140, 0)]
    [InlineData("width:0", 270, 270, 0)]
    [InlineData("width:0", 290, 0, 5)]
    [InlineData("float:left;width:0", 270, 270, 0)]
    [InlineData("float:left;width:0", 290, 0, 5)]
    [InlineData("float:right;max-width:calc(0px)", 0, 280, 0)]
    public void It_Is_Placed_By_That_Width(string style, int beside, int left, int top)
    {
        int height = style.StartsWith("float", StringComparison.Ordinal) ? 0 : top + 32;

        AssertPlaces($"0,0 300x{height}(0,0 {beside}x5 {left},{top} 20x32({left},{top} 20x32({left},{top} 20x10 {left},{top + 16} 20x10)))",
            Item("width:300px", Item($"float:left;width:{beside}px;height:5px"), Table(style, Cell("", InlineBlocks))));
    }

    /// <summary>A line has that much room for it, and the next box on it is right after the table.</summary>
    [Fact]
    public void The_Next_Box_On_Its_Line_Is_Right_After_It() =>
        AssertPlaces("0,0 800x32(0,0 20x10 20,0 20x32(20,0 20x32(20,0 20x10 20,16 20x10)) 40,0 20x10)",
            Item("", InlineBlock, Table("display:inline-table;vertical-align:top;width:0", Cell("", InlineBlocks)), InlineBlock));

    /// <summary>A <c>min-width</c> adds to what the cells need, and not to what they would take.</summary>
    [Theory]
    [InlineData("width:0;min-width:10px", 20, 32)]
    [InlineData("width:0;min-width:30px", 30, 32)]
    [InlineData("width:0;min-width:60px", 60, 16)]
    [InlineData("width:0;min-width:30px;max-width:25px", 30, 32)]
    [InlineData("max-width:calc(0px);min-width:30px", 30, 32)]
    public void A_Minimum_Widens_It_From_There(string style, int width, int height) =>
        AssertPlaces($"0,0 800x{height}(0,0 {width}x{height}(0,0 {width}x{height}(0,0 20x10 {(height == 16 ? "28,0" : "0,16")} 20x10)))",
            Item("", Table(style, Cell("", InlineBlocks))));

    /// <summary>
    /// The widths of the columns do not count then, be they lengths or percentages: each has what its longest word needs.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("width:100px")]
    [InlineData("width:50%")]
    public void Its_Columns_Have_What_Their_Words_Need(string cell) =>
        AssertPlaces("0,0 800x32(0,0 64x32(0,0 32x32 32,0 32x32))",
            Item("", Table("width:0", Cell(cell, Text("aaaa bb")), Cell("", Text("bb cccc")))));

    /// <summary>Nor is the table any narrower than its caption needs.</summary>
    [Fact]
    public void Its_Caption_Has_What_Its_Word_Needs()
    {
        var page = new LayoutTestPage("300px");
        Item("display:table;width:0", Item("display:table-caption", Text("ccccc dd")), Row(Cell("", InlineBlocks)))(page.Block);
        var table = page.Block.Boxes[0];

        foreach (string layout in (string[])["first", "second"])
        {
            page.Layout();
            Assert.Equal((layout, "40", "40", "40"), (layout, Rounded(table.Size.Width), Rounded(table.Boxes[0].Size.Width),
                Rounded(table.Boxes[1].Boxes[0].Size.Width)));
        }
    }

    /// <summary>
    /// With <c>table-layout: fixed</c>, a zero is a width that turns the fixed algorithm on. The columns have the lengths that they
    /// are given, or nothing, and what is in the cells runs out of them.
    /// </summary>
    [Theory]
    [InlineData("width:0", "", 0)]
    [InlineData("width:0%", "", 0)]
    [InlineData("width:calc(0px)", "", 0)]
    [InlineData("width:0", "width:25px", 25)]
    [InlineData("width:0", "width:50%", 0)]
    public void A_Fixed_Table_Has_The_Lengths_Of_Its_Columns(string style, string cell, int width) =>
        AssertPlaces($"0,0 800x32(0,0 {width}x32(0,0 {width}x32(0,0 20x10 0,16 20x10) {width},0 0x32({width},0 10x10)))",
            Item("", Table("table-layout:fixed;" + style, Cell(cell, InlineBlocks), Cell("", Item("width:10px;height:10px")))));

    /// <summary>
    /// A percentage is one of the width that a float around the table has, which goes by the content then. For a fixed table that is
    /// all the room there is, whatever the percentage.
    /// </summary>
    [Theory]
    [InlineData("width:0%", 48, 20)]
    [InlineData("table-layout:fixed;width:0%", 800, 0)]
    public void A_Float_Around_It_Does_Not_Go_By_A_Percentage(string style, int around, int width) =>
        AssertPlaces($"0,0 {around}x32(0,0 {width}x32(0,0 {width}x32(0,0 20x10 0,16 20x10)))",
            Item("float:left", Table(style, Cell("", InlineBlocks))));

    /// <summary>The lines of a table with vertical text are as long as its <c>height</c> is, and a zero breaks them.</summary>
    [Theory]
    [InlineData("height:0", 32, 32)]
    [InlineData("height:calc(0px)", 32, 32)]
    [InlineData("width:0", 16, 56)]
    public void A_Table_With_Vertical_Text_Goes_By_Its_Height(string style, int width, int height)
    {
        const string vertical = "writing-mode:vertical-lr;";

        AssertPlaces($"0,0 {width}x{height}(0,0 {width}x{height})",
            Item($"display:table;{vertical}{style}", Item("display:table-row;" + vertical,
                Item("display:table-cell;" + vertical, Text("aaaa bb")))));
    }

    /// <summary>
    /// What is no width leaves the table as wide as what is in it. So does a function that the style engine cannot read, which comes
    /// to nothing: browsers make the table as wide as it says, but without that, all of its content is better than one word on a line.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("width:")]
    [InlineData("width:auto")]
    [InlineData("width:-5px")]
    [InlineData("max-width:none")]
    [InlineData("width:round(up, 71px, 10px)")]
    [InlineData("width:min(round(up, 71px, 10px), 50%)")]
    [InlineData("max-width:round(up, 31px, 10px)")]
    [InlineData("max-width:calc(round(up, 31px, 10px) + 1px)")]
    public void What_Is_Not_A_Width_Is_Not_A_Zero(string style) =>
        AssertPlaces("0,0 800x16(0,0 48x16(0,0 48x16(0,0 20x10 28,0 20x10)))", Item("", Table(style, Cell("", InlineBlocks))));

    /// <summary>A function that the style engine can read is the width that it comes to, 10% of 800px here.</summary>
    [Theory]
    [InlineData("width:clamp(20px, 10%, 90px)")]
    [InlineData("width:min(clamp(20px, 10%, 90px), 50%)")]
    public void A_Function_Is_The_Width_It_Comes_To(string style) =>
        AssertPlaces("0,0 800x16(0,0 80x16(0,0 80x16(0,0 20x10 28,0 20x10)))", Item("", Table(style, Cell("", InlineBlocks))));

    /// <summary>
    /// Whether the style engine cannot read a function is told by what is in it, and only where it comes to nothing. Once it does
    /// read <c>round()</c>, a table has the width that this comes to.
    /// </summary>
    [Theory]
    [InlineData("calc(10px - 20px)", -10, false)]
    [InlineData("calc(50% - 10px)", double.NaN, true)]
    [InlineData("clamp(0px, 0%, 90px)", 0, false)]
    [InlineData("round(up, 71px, 10px)", 0, true)]
    [InlineData("round(up, 71px, 10px)", 80, false)]
    [InlineData("0px", 0, false)]
    public void A_Function_Is_Read_Where_It_Comes_To_Something(string size, double length, bool isNotRead) =>
        Assert.Equal(isNotRead, CssBox.IsFunctionNotRead(size, length));

    /// <summary>A table with a row of <paramref name="cells"/>.</summary>
    private static Action<CssBox> Table(string style, params Action<CssBox>[] cells) => Item("display:table;" + style, Row(cells));

    private static Action<CssBox> Row(params Action<CssBox>[] cells) => Item("display:table-row", cells);

    private static Action<CssBox> Cell(string style, params Action<CssBox>[] content) =>
        Item("display:table-cell;vertical-align:top;" + style, content);

    private static Action<CssBox> InlineBlock => Item("display:inline-block;vertical-align:top;width:20px;height:10px");

    private static Action<CssBox>[] InlineBlocks => [InlineBlock, Text(" "), InlineBlock];

    private static Action<CssBox> Text(string text) => parent => Words(parent, text);
}
