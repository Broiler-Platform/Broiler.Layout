using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS 2.1 §10.4 and §17.5.2, CSS Sizing 3 §3.3: how wide a table is by its own <c>width</c>, <c>min-width</c> and
/// <c>max-width</c>. They are those of the box that its <c>box-sizing</c> names, zero is one of them, and the minimum wins. The
/// cells are the least that a table is around, whatever they say.
/// </summary>
/// <remarks>
/// <para>
/// The layout of a table took its <c>width</c> and its <c>max-width</c> for those of the border box, whatever its
/// <c>box-sizing</c> was, passed over a zero, and did not read its <c>min-width</c>. With <c>table-layout: fixed</c>, it read
/// neither limit. What is around a table did read them: around one with <c>width: 100px</c>, 3px borders and 4px of padding, a
/// float was 114px wide, and the table 100px.
/// </para>
/// <para>
/// All sizes and places are those of Chromium 159, after one layout and after another. The cells are aligned to the top: how they
/// stand in their row does not matter here.
/// </para>
/// </remarks>
public sealed class TableOwnWidthTests
{
    /// <summary>The borders that tables are tested with: what they add to a <c>width</c> under <c>content-box</c>, how far in they
    /// put a cell, and how wide a table with them is around 30px at the least.</summary>
    private static readonly (string Style, int Edges, int Inset, int Least)[] Borders =
    [
        ("", 0, 0, 30),
        ("border:3px solid;", 6, 3, 36),
        ("border:3px solid;border-spacing:5px;padding:4px;", 14, 12, 54),
        ("border:6px solid;border-collapse:collapse;", 6, 3, 42),
    ];

    /// <summary>The style of a container, that of the table in it, and whether the container is as wide as the table.</summary>
    public static TheoryData<string, string, bool> Ways => new()
    {
        { "", "", false },
        { "", "float:left", false },
        { "position:relative", "position:absolute", false },
        { "", "position:fixed", false },
        { "", "display:inline-table;vertical-align:top", false },
        { "float:left", "", true },
        { "display:inline-block;vertical-align:top", "", true },
        { "position:absolute", "", true },
        { "display:flex", "", false },
        { "display:inline-flex;vertical-align:top", "", true },
        { "display:flex;flex-direction:column", "", false },
        { "display:grid", "", false },
        { "display:grid;grid-template-columns:120px 20px;grid-template-rows:20px 20px", "", false },
    };

    /// <summary>
    /// A width goes by the <c>box-sizing</c>, wherever the table is, and what is around the table is as wide as that. The cell has
    /// what the borders, the padding and the spacing leave.
    /// </summary>
    [Theory]
    [MemberData(nameof(Ways))]
    public void A_Table_Goes_By_Its_Box_Sizing(string container, string way, bool isAsWide)
    {
        (string Sizes, int Width)[] sizes =
        [
            ("width:100px", 100),
            ("width:0", 0),
            ("width:100px;max-width:60px", 60),
            ("width:100px;max-width:0", 0),
            ("width:0;min-width:70px", 70),
            ("width:20px;min-width:50px;max-width:40px", 50),
        ];

        foreach (var (borders, edges, inset, least) in Borders)
        foreach (bool isBorderBox in (bool[])[false, true])
        foreach (var (size, given) in sizes)
        {
            string style = $"box-sizing:{(isBorderBox ? "border-box" : "content-box")};{borders}{size}";
            int width = Math.Max(least, isBorderBox ? given : edges + given);

            var page = new LayoutTestPage("300px");
            var around = Styled(page.Block, container);
            Table($"{style};{way}", Cell("", Item("width:30px;height:10px")))(around);
            var table = around.Boxes[^1];
            var cell = table.Boxes[0].Boxes[0];

            foreach (string layout in (string[])["first", "second"])
            {
                page.Layout();
                Assert.Equal(
                    $"{style}, {layout} layout: {width} in {(isAsWide ? width : "any")}, cell {width - 2 * inset} at {inset}",
                    $"{style}, {layout} layout: {Rounded(table.Size.Width)} in {(isAsWide ? Rounded(around.Size.Width) : "any")}, "
                        + $"cell {Rounded(cell.Size.Width)} at {Rounded(cell.Location.X - table.Location.X)}");
            }
        }
    }

    /// <summary>
    /// A zero makes a table as narrow as its cells get, however it is written, and as a <c>max-width</c>, too. The table was as
    /// wide as the two boxes and the space between them, and these on one line.
    /// </summary>
    [Theory]
    [InlineData("width:0")]
    [InlineData("width:0px")]
    [InlineData("width:0%")]
    [InlineData("width:calc(0px)")]
    [InlineData("width:calc(10px - 20px)")]
    [InlineData("max-width:0")]
    [InlineData("max-width:0%")]
    [InlineData("width:100px;max-width:0")]
    [InlineData("float:left;width:0")]
    [InlineData("display:inline-table;vertical-align:top;width:0")]
    [InlineData("position:absolute;width:0")]
    public void Zero_Is_A_Width(string style)
    {
        AssertTable(20, 32, "0,0 20x32(0,0 20x10 0,16 20x10)", style);
        AssertTable(44, 56, "12,12 20x32(12,12 20x10 12,28 20x10)", "border:3px solid;border-spacing:5px;padding:4px;" + style);
        AssertTable(32, 44, "3,3 26x38(6,6 20x10 6,22 20x10)", "border:6px solid;border-collapse:collapse;" + style);

        static void AssertTable(int width, int height, string cell, string style)
        {
            bool isInFlow = !style.Contains("float") && !style.Contains("position");
            AssertPlaces($"0,0 800x{(isInFlow ? height : 0)}(0,0 {width}x{height}({cell}))",
                Item("", Table(style, Cell("", InlineBlock, Space, InlineBlock))));
        }
    }

    /// <summary>
    /// What a <c>min-width</c> adds is shared out over the columns as any width is, in proportion to what is in them. It did
    /// nothing, and the table was 80px wide.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", 200)]
    [InlineData("min-width:25%", 200)]
    [InlineData("min-width:calc(25% - 20px)", 180)]
    [InlineData("min-width:200px;max-width:100px", 200)]
    [InlineData("width:100px;min-width:200px", 200)]
    [InlineData("width:0;min-width:200px", 200)]
    [InlineData("min-width:60px", 80)]
    [InlineData("min-width:0;max-width:90px", 80)]
    public void Columns_Share_Out_A_Minimum(string style, int width)
    {
        double first = width * 0.4;

        AssertPlaces($"0,0 {width}x16(0,0 {Rounded(first)}x16 {Rounded(first)},0 {Rounded(width - first)}x16)",
            Table(style, Cell("", Text("aaaa")), Cell("", Text("bbbbbb"))));
    }

    /// <summary>The limits hold a table with <c>table-layout: fixed</c>, too, whose cells do not keep it from getting narrower.</summary>
    [Theory]
    [InlineData("width:100px;max-width:60px", 60)]
    [InlineData("width:100px;max-width:0", 0)]
    [InlineData("width:20px;min-width:70px", 70)]
    [InlineData("width:0", 0)]
    [InlineData("width:0%;min-width:10%", 80)]
    [InlineData("width:100%;max-width:50%", 400)]
    public void Limits_Hold_A_Fixed_Table(string style, int width) =>
        AssertPlaces($"0,0 {width}x10(0,0 {width}x10(0,0 30x10))",
            Table("table-layout:fixed;" + style, Cell("", Item("width:30px;height:10px"))));

    /// <summary>
    /// A size that goes by the content goes by the columns: as narrow as they get, or as wide as what is in them is without a break,
    /// which <c>fit-content</c> keeps in the room there is. As a <c>width</c> or a <c>min-width</c>, it was none: a table with
    /// <c>width: max-content</c> got no wider than its block, and one with <c>min-width: max-content</c> as narrow as its
    /// <c>width</c> had it.
    /// </summary>
    [Theory]
    [InlineData(300, "width:min-content", 80)]
    [InlineData(300, "width:max-content", 104)]
    [InlineData(90, "width:max-content", 104)]
    [InlineData(90, "width:fit-content", 90)]
    [InlineData(300, "width:0;min-width:max-content", 104)]
    [InlineData(300, "width:0;min-width:fit-content", 104)]
    [InlineData(90, "width:0;min-width:fit-content", 90)]
    [InlineData(300, "width:300px;max-width:min-content", 80)]
    [InlineData(300, "width:300px;max-width:max-content", 104)]
    [InlineData(90, "width:300px;max-width:fit-content", 90)]
    [InlineData(300, "width:0;min-width:max-content;border:3px solid;border-spacing:5px;padding:4px", 133)]
    [InlineData(300, "box-sizing:border-box;width:300px;max-width:max-content;border:3px solid", 110)]
    public void A_Table_Goes_By_Its_Content(int room, string style, int width) =>
        AssertWidth(room, width, width, Table(style, Cell("", Text("aaaa bb")), Cell("", Text("cccccc"))));

    /// <summary><c>fit-content</c> is no more than the room beside a float, or that of a grid area with the margins in it.</summary>
    [Theory]
    [InlineData("width:fit-content")]
    [InlineData("width:0;min-width:fit-content")]
    [InlineData("width:200px;max-width:fit-content")]
    public void Fit_Content_Is_Held_To_The_Room(string style)
    {
        AssertPlaces("0,0 200x32(0,0 100x5 100,0 100x32(100,0 100x32))",
            Item("width:200px", Item("float:left;width:100px;height:5px"), Table(style, Cell("", Text("aaaa bbbb cccc dddd")))));
        AssertPlaces("0,0 200x70(10,0 100x32(10,0 100x32) 120,0 10x10)",
            Item("width:200px;display:grid;grid-template-columns:120px 40px;grid-template-rows:50px 20px;align-items:start",
                Table("margin:0 10px;" + style, Cell("", Text("aaaa bbbb cccc dddd"))), Item("width:10px;height:10px")));
    }

    /// <summary>
    /// A column of a grid is as wide as a table with <c>width: max-content</c> in it, whose limits hold that, and not what it is at
    /// the least.
    /// </summary>
    [Theory]
    [InlineData("width:max-content", 136)]
    [InlineData("width:max-content;max-width:fit-content", 136)]
    [InlineData("width:max-content;max-width:100px", 100)]
    [InlineData("width:max-content;min-width:150px", 150)]
    [InlineData("width:min-content", 48)]
    public void A_Column_Of_A_Grid_Has_Room_For_The_Content_Of_A_Table(string style, int width)
    {
        int height = width > 130 ? 16 : width == 100 ? 32 : 64;

        AssertPlaces($"0,0 90x80(0,0 {width}x{height}(0,0 {width}x{height}) {width},0 30x10)",
            Item("width:90px;display:grid;grid-template-columns:1fr 1fr;grid-template-rows:70px 10px;align-items:start",
                Table(style, Cell("", Text("aaaa bb cccccc dd"))), Item("width:30px;height:10px")));
    }

    /// <summary>
    /// The fixed algorithm goes by the first row alone, and where it gives a column a width, by that. The least is what the row
    /// gives. A <c>max-content</c> for the <c>width</c> itself is for the automatic algorithm. The table did not read any of them.
    /// </summary>
    [Theory]
    [InlineData("width:min-content", 20)]
    [InlineData("width:fit-content", 36)]
    [InlineData("width:max-content", 164)]
    [InlineData("width:0;min-width:min-content", 20)]
    [InlineData("width:0;min-width:max-content", 36)]
    [InlineData("width:300px;max-width:min-content", 20)]
    [InlineData("width:300px;max-width:max-content", 36)]
    [InlineData("width:300px;max-width:fit-content", 36)]
    public void A_Fixed_Table_Goes_By_Its_First_Row(string style, int width) =>
        AssertWidth(300, width, width, Item("display:table;table-layout:fixed;" + style,
            Row(Cell("width:20px", Text("aaaa bb")), Cell("", Text("cc"))),
            Row(Cell("", Text("dddddddd")), Cell("width:100px", Text("e")))));

    /// <summary>
    /// A float around a fixed table that stretches is as wide as its first row, and the table as the float. With a percentage, both
    /// take all the room there is.
    /// </summary>
    [Theory]
    [InlineData("width:stretch", 36)]
    [InlineData("width:100%", 300)]
    public void A_Fixed_Table_That_Stretches_Is_Measured_By_Its_First_Row(string style, int inFloat) =>
        AssertWidth(300, 300, inFloat, Item("display:table;table-layout:fixed;" + style,
            Row(Cell("width:20px", Text("aaaa bb")), Cell("", Text("cc"))),
            Row(Cell("", Text("dddddddd")), Cell("", Text("e")))));

    /// <summary>
    /// What the columns need for their percentages counts to the greatest width: "aa" is a quarter of 64px. Not with
    /// <c>width: max-content</c>, though, nor where a flex row holds the table to its limits.
    /// </summary>
    [Theory]
    [InlineData("", "width:0;min-width:max-content", 64)]
    [InlineData("", "width:300px;max-width:max-content", 64)]
    [InlineData("", "width:min-content;min-width:max-content", 64)]
    [InlineData("", "width:max-content", 48)]
    [InlineData("", "width:max-content;min-width:max-content", 48)]
    [InlineData("display:flex;flex-direction:column", "width:0;min-width:max-content", 64)]
    [InlineData("display:grid", "width:0;min-width:max-content", 64)]
    [InlineData("display:flex", "width:0;min-width:max-content", 48)]
    [InlineData("display:flex", "width:300px;max-width:max-content", 48)]
    public void Percentages_Of_Columns_Count_To_The_Content(string container, string style, int width) =>
        AssertPlaces($"0,0 300x16(0,0 {width}x16(0,0 16x16 16,0 {width - 16}x16))",
            Item("width:300px;" + container, Table(style, Cell("width:25%", Text("aa")), Cell("", Text("bbbb")))));

    /// <summary>
    /// Where the percentages leave nothing for another column, there is no end to that: such a <c>max-width</c> holds nothing,
    /// and <c>fit-content</c> is all the room there is.
    /// </summary>
    [Theory]
    [InlineData("width:200px;max-width:max-content", 200)]
    [InlineData("width:0;min-width:fit-content", 300)]
    public void There_Is_No_End_To_A_Column_Beside_All_Of_The_Table(string style, int width) =>
        AssertPlaces($"0,0 300x16(0,0 {width}x16(0,0 {width - 8}x16 {width - 8},0 8x16))",
            Item("width:300px", Table(style, Cell("width:100%", Text("aa")), Cell("", Text("b")))));

    /// <summary>Nor for a table that is as wide as that, which comes to a million pixels in browsers.</summary>
    [Fact]
    public void A_Table_With_A_Column_Beside_All_Of_It_Has_A_Width()
    {
        var page = new LayoutTestPage("300px");
        Table("width:0;min-width:max-content", Cell("width:100%", Text("aa")), Cell("", Text("b")))(page.Block);
        page.Layout();
        Assert.Equal("1000000", Rounded(page.Block.Boxes[0].Size.Width));
    }

    /// <summary>A float around a table has the room that such a minimum needs, whatever the <c>width</c> of the table is.</summary>
    [Theory]
    [InlineData("width:min-content;min-width:max-content")]
    [InlineData("width:0;min-width:max-content")]
    [InlineData("width:300px;max-width:max-content")]
    public void A_Float_Around_A_Table_Has_Room_For_The_Percentages_Of_Its_Columns(string style) =>
        AssertWidth(300, 64, 64, Table(style, Cell("width:25%", Text("aa")), Cell("", Text("bbbb"))));

    /// <summary>
    /// The columns of a table in a flex row are as wide together as the row makes the table, whichever of its limits is a length.
    /// </summary>
    [Theory]
    [InlineData("table-layout:fixed;width:0;min-width:max-content;max-width:20px")]
    [InlineData("width:0;min-width:max-content;max-width:20px")]
    [InlineData("width:300px;max-width:max-content;min-width:20px")]
    public void A_Flex_Row_Has_Held_A_Table_To_Its_Limits(string style) =>
        AssertPlaces("0,0 800x16(0,0 56x16(0,0 56x16))", Item("display:flex", Table(style, Cell("", Text("aaaa bb")))));

    /// <summary>A flex column stretches a table to its width, and the limits hold it there.</summary>
    [Theory]
    [InlineData("", 300)]
    [InlineData("max-width:50px", 50)]
    [InlineData("max-width:0", 30)]
    [InlineData("min-width:400px", 400)]
    [InlineData("max-width:max-content", 30)]
    public void Limits_Hold_A_Table_That_A_Flex_Column_Stretches(string style, int width) =>
        AssertPlaces($"0,0 300x10(0,0 {width}x10(0,0 {width}x10(0,0 30x10)))",
            Item("width:300px;display:flex;flex-direction:column", Table(style, Cell("", Item("width:30px;height:10px")))));

    /// <summary>
    /// A table with an <c>auto</c> width is not laid out by the fixed algorithm, also where a flex container or a grid gives it one:
    /// its columns go by what is in them. They were as wide as each other there.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "flex-grow:1")]
    [InlineData("display:flex", "min-width:300px")]
    [InlineData("display:flex;flex-direction:column", "")]
    [InlineData("display:grid", "")]
    [InlineData("display:grid;grid-template-columns:300px;grid-template-rows:20px;align-items:start", "")]
    public void A_Container_Does_Not_Make_A_Table_A_Fixed_One(string container, string table)
    {
        int height = container.Contains("rows") ? 20 : 16;

        AssertPlaces($"0,0 300x{height}(0,0 300x16(0,0 120x16 120,0 180x16))",
            Item("width:300px;" + container, Table("table-layout:fixed;" + table, Cell("", Text("aaaa")), Cell("", Text("bbbbbb")))));
    }

    /// <summary>
    /// A box as wide as its content has room for a table as its limits hold that. A percentage does not count there: it is one of
    /// the width that is being found, and the table takes it of that.
    /// </summary>
    [Theory]
    [InlineData("min-width:40px", 40, 40)]
    [InlineData("border:3px solid;min-width:40px", 46, 46)]
    [InlineData("box-sizing:border-box;border:3px solid;min-width:40px", 40, 40)]
    [InlineData("max-width:20px", 30, 30)]
    [InlineData("width:100px;max-width:60px", 60, 60)]
    [InlineData("width:100px;max-width:20px", 30, 30)]
    [InlineData("width:10px;min-width:70px;max-width:60px", 70, 70)]
    [InlineData("min-width:200%", 30, 60)]
    [InlineData("max-width:0%", 30, 30)]
    [InlineData("width:0%", 30, 30)]
    public void A_Box_Around_A_Table_Has_Room_For_Its_Limits(string style, int around, int width)
    {
        foreach (string box in (string[])["float:left", "display:inline-block;vertical-align:top", "position:absolute", "width:max-content", "width:min-content"])
        {
            int height = style.Contains("border:") ? 16 : 10, inset = (height - 10) / 2;

            AssertPlaces($"0,0 {around}x{height}(0,0 {width}x{height}({inset},{inset} {width - 2 * inset}x10({inset},{inset} 30x10)))",
                Item(box, Table(style, Cell("", Item("width:30px;height:10px")))));
        }
    }

    /// <summary>What comes after a table in a row starts where its limits have it end, and has its own width still.</summary>
    [Theory]
    [InlineData("display:flex", "min-width:40px", 40)]
    [InlineData("display:inline-flex;vertical-align:top", "min-width:40px", 40)]
    [InlineData("display:inline-flex;vertical-align:top", "width:100px;max-width:60px", 60)]
    [InlineData("display:inline-flex;vertical-align:top", "width:100px;max-width:0", 30)]
    [InlineData("display:inline-flex;vertical-align:top", "width:0;min-width:70px;border:3px solid", 76)]
    [InlineData("display:grid;grid-template-columns:auto auto;grid-template-rows:20px;align-items:start;justify-content:start", "min-width:40px", 40)]
    [InlineData("display:grid;grid-template-columns:auto auto;grid-template-rows:20px;align-items:start;justify-content:start", "width:100px;max-width:60px", 60)]
    [InlineData("display:grid;grid-template-columns:auto auto;grid-template-rows:20px;align-items:start;justify-content:start", "min-width:40px;max-width:20px;border:3px solid", 46)]
    public void What_Is_Beside_A_Table_Starts_Where_Its_Limits_Have_It_End(string container, string style, int width)
    {
        int height = style.Contains("border") ? 16 : 10, inset = (height - 10) / 2;

        AssertPlaces($"0,0 {(container.Contains("inline") ? width + 10 : 800)}x{(container.Contains("rows") ? 20 : height)}(0,0 {width}x{height}"
                + $"({inset},{inset} {width - 2 * inset}x10({inset},{inset} 30x10)) {width},0 10x{height})",
            Item(container, Table(style, Cell("", Item("width:30px;height:10px"))), Item("width:10px;height:" + height + "px")));
    }

    /// <summary>
    /// In a grid, a percentage is one of the area, and the limits hold a table that would fill it. It was as wide as its area
    /// whatever its limits were, and took a percentage of all of the grid.
    /// </summary>
    [Theory]
    [InlineData("", 0, 120)]
    [InlineData("width:50%", 0, 60)]
    [InlineData("width:50%;border:3px solid", 0, 66)]
    [InlineData("max-width:50%", 0, 60)]
    [InlineData("max-width:35px", 0, 35)]
    [InlineData("min-width:50%", 0, 120)]
    [InlineData("min-width:200px", 0, 200)]
    [InlineData("width:0", 0, 30)]
    [InlineData("justify-self:center;width:0", 45, 30)]
    [InlineData("justify-self:center;min-width:50%", 30, 60)]
    [InlineData("justify-self:end;width:200px;max-width:75%", 30, 90)]
    [InlineData("max-width:20px;min-width:stretch", 0, 120)]
    [InlineData("margin:0 10px", 10, 100)]
    [InlineData("margin:0 10px;width:0;min-width:stretch", 10, 100)]
    [InlineData("margin:0 10px;width:75%", 10, 90)]
    public void A_Grid_Holds_A_Table_To_Its_Limits_In_Its_Area(string style, int left, int width)
    {
        int height = style.Contains("border") ? 16 : 10, inset = (height - 10) / 2;

        AssertPlaces($"0,0 300x40({left},0 {width}x{height}({left + inset},{inset} {width - 2 * inset}x10({left + inset},{inset} 30x10)) 120,0 10x10)",
            Item("width:300px;display:grid;grid-template-columns:120px 20px;grid-template-rows:20px 20px;align-items:start",
                Table(style, Cell("", Item("width:30px;height:10px"))), Item("width:10px;height:10px")));
    }

    /// <summary>The same in a grid without a template, whose one column is all of it.</summary>
    [Theory]
    [InlineData("", 0, 300)]
    [InlineData("max-width:50px", 0, 50)]
    [InlineData("min-width:400px", 0, 400)]
    [InlineData("width:0;min-width:stretch", 0, 300)]
    [InlineData("width:0;min-width:stretch;border:3px solid", 0, 300)]
    [InlineData("width:stretch;max-width:50%", 0, 150)]
    [InlineData("margin:0 10px;width:50px;min-width:stretch", 10, 280)]
    public void A_Grid_Of_One_Column_Holds_A_Table_To_Its_Limits(string style, int left, int width)
    {
        int height = style.Contains("border") ? 16 : 10, inset = (height - 10) / 2;

        AssertPlaces($"0,0 300x{height}({left},0 {width}x{height}({left + inset},{inset} {width - 2 * inset}x10({left + inset},{inset} 30x10)))",
            Item("width:300px;display:grid", Table(style, Cell("", Item("width:30px;height:10px")))));
    }

    /// <summary>A table that stretches is as wide as its container with its borders, whichever box its sizes are of.</summary>
    [Theory]
    [InlineData("width:stretch")]
    [InlineData("width:0;min-width:stretch")]
    [InlineData("width:500px;max-width:stretch")]
    [InlineData("box-sizing:border-box;width:stretch")]
    public void A_Table_Stretches_With_Its_Borders(string style) =>
        AssertPlaces("0,0 300x16(0,0 300x16(3,3 294x10(3,3 30x10)))",
            Item("width:300px", Table("border:3px solid;" + style, Cell("", Item("width:30px;height:10px")))));

    /// <summary>
    /// A size that stretches is the room beside a float, whichever box it is of. Under <c>content-box</c>, the borders came off it
    /// once more, or the table went below the float for them.
    /// </summary>
    [Theory]
    [InlineData("width:stretch")]
    [InlineData("min-width:stretch")]
    [InlineData("width:500px;max-width:stretch")]
    [InlineData("box-sizing:border-box;width:stretch")]
    [InlineData("box-sizing:border-box;min-width:stretch")]
    public void A_Table_Stretches_Beside_A_Float(string style) =>
        AssertPlaces("0,0 300x16(0,0 100x10 100,0 200x16(103,3 194x10(103,3 30x10)))",
            Item("width:300px", Item("float:left;width:100px;height:10px"),
                Table("border:3px solid;" + style, Cell("", Item("width:30px;height:10px")))));

    /// <summary>
    /// A table is placed by the width that its limits give it: against the right edge, in the middle, or below a float that it has
    /// no room beside.
    /// </summary>
    [Theory]
    [InlineData("float:right;min-width:100px", 200, 0, 100)]
    [InlineData("float:right;width:100px;max-width:60px", 240, 0, 60)]
    [InlineData("float:left;min-width:100px", 40, 0, 100)]
    [InlineData("float:left;min-width:280px", 0, 5, 280)]
    [InlineData("float:left;width:280px;max-width:0", 40, 0, 30)]
    [InlineData("margin:0 auto;min-width:100px", 120, 0, 100)]
    [InlineData("min-width:280px", 0, 5, 280)]
    public void A_Table_Is_Placed_By_The_Width_That_Its_Limits_Give_It(string style, int left, int top, int width)
    {
        int height = style.StartsWith("float", StringComparison.Ordinal) ? 0 : top + 10;

        AssertPlaces($"0,0 300x{height}(0,0 40x5 {left},{top} {width}x10({left},{top} {width}x10({left},{top} 30x10)))",
            Item("width:300px", Item("float:left;width:40px;height:5px"), Table(style, Cell("", Item("width:30px;height:10px")))));
    }

    /// <summary>
    /// A floated table goes beside another float where it has room there as it is laid out, and below it where not. It was put
    /// there by a width found without its columns: its borders were not in its <c>min-width</c>, whatever its <c>box-sizing</c> is,
    /// and the first of its two columns was not the 25% that it is given of the table, which is 120px wide then.
    /// </summary>
    /// <remarks>So is one with a caption, which wraps in the width that the cells give the table.</remarks>
    [Fact]
    public void A_Floated_Table_Is_Placed_As_It_Is_Laid_Out()
    {
        AssertPlaces("0,0 200x0(0,0 100x5 100,0 40x26(100,0 40x16 100,16 40x10(100,16 30x10)))",
            Item("width:200px", Item("float:left;width:100px;height:5px"),
                Item("display:table;float:left", Item("display:table-caption;height:16px", Text("aaaa bbbbb cccc dddd")),
                    Row(Cell("", Item("width:30px;height:10px"))))));
        AssertPlaces("0,0 300x0(0,0 40x5 40,0 260x30(50,10 240x10(50,10 30x10)))",
            Item("width:300px", Item("float:left;width:40px;height:5px"),
                Table("float:left;box-sizing:border-box;border:10px solid;min-width:260px", Cell("", Item("width:30px;height:10px")))));
        AssertPlaces("0,0 300x0(0,0 200x5 0,5 120x10(0,5 30x10(0,5 30x10) 30,5 90x10(30,5 10x10)))",
            Item("width:300px", Item("float:left;width:200px;height:5px"),
                Table("float:left", Cell("width:25%", Item("width:30px;height:10px")), Cell("", Item("width:10px;height:10px")))));
    }

    /// <summary>
    /// The line that an <c>inline-table</c> is on has the table's width for it: the next box is right after it, and the table goes to
    /// the next line where it does not fit.
    /// </summary>
    [Theory]
    [InlineData("min-width:100px", "0,0 40x10 40,0 100x10(40,0 100x10(40,0 30x10)) 140,0 10x10", 16)]
    [InlineData("width:0", "0,0 40x10 40,0 30x10(40,0 30x10(40,0 30x10)) 70,0 10x10", 16)]
    [InlineData("min-width:280px", "0,0 40x10 0,16 280x10(0,16 280x10(0,16 30x10)) 280,16 10x10", 32)]
    [InlineData("width:280px;max-width:60px;border:3px solid", "0,0 40x10 40,0 66x16(43,3 60x10(43,3 30x10)) 106,0 10x10", 16)]
    [InlineData("max-width:0;border:120px solid", "0,0 40x10 0,16 270x250(120,136 30x10(120,136 30x10)) 270,16 10x10", 266)]
    public void A_Line_Has_Room_For_A_Table_As_Its_Limits_Hold_It(string style, string places, int height) =>
        AssertPlaces($"0,0 300x{height}({places})", Item("width:300px",
            Item("display:inline-block;vertical-align:top;width:40px;height:10px"),
            Table("display:inline-table;vertical-align:top;" + style, Cell("", Item("width:30px;height:10px"))),
            Item("display:inline-block;vertical-align:top;width:10px;height:10px")));

    /// <summary>
    /// An <c>inline-table</c> goes to the next line where all of its text does not fit beside what is before it, but does on a line of
    /// its own. It stayed there, and ran out of the block.
    /// </summary>
    [Fact]
    public void A_Table_Goes_To_The_Next_Line_With_Its_Text() =>
        AssertPlaces("0,0 200x32(0,0 40x10 0,16 192x16(0,16 192x16))",
            Item("width:200px", Item("display:inline-block;vertical-align:top;width:40px;height:10px"),
                Table("display:inline-table;vertical-align:top", Cell("", Text("aaaa bbbb cccc dddd eeee")))));

    /// <summary>
    /// The room for an <c>inline-table</c> in an inline box is that of the block both are in, and so is what a percentage is of.
    /// They were those of the inline box, which has no width of its own: the table was 32px wide, with each word on a line.
    /// </summary>
    [Theory]
    [InlineData("", 112, 16)]
    [InlineData("width:25%", 50, 48)]
    [InlineData("min-width:75%", 150, 16)]
    [InlineData("max-width:50%", 100, 32)]
    public void A_Table_In_An_Inline_Box_Has_The_Room_Of_Its_Block(string style, int width, int height) =>
        AssertPlaces($"0,0 200x{height}(0,0 {width}x{height}(0,0 {width}x{height}))",
            Item("width:200px", Item("display:inline",
                Table("display:inline-table;vertical-align:top;" + style, Cell("", Text("aaaa bbbb cccc"))))));

    /// <summary>
    /// A positioned inline box has a width of its own, here 80px, which is the room for a table in it, and what a percentage is of.
    /// </summary>
    [Theory]
    [InlineData("", 80, 32)]
    [InlineData("width:50%", 40, 48)]
    [InlineData("min-width:100%", 80, 32)]
    [InlineData("width:200px;max-width:75%", 60, 48)]
    public void A_Table_In_A_Positioned_Inline_Box_Has_The_Room_Of_That(string style, int width, int height) =>
        AssertPlaces($"0,0 200x0(0,0 {width}x{height}(0,0 {width}x{height}))",
            Item("position:relative;width:200px", Item("display:inline;position:absolute;width:80px",
                Table(style, Cell("", Text("aaaa bbbb cccc"))))));

    /// <summary>
    /// A percentage of a positioned table is one of its containing block, here 400px wide, and not of the 100px box that it is in.
    /// </summary>
    [Theory]
    [InlineData("width:50%", 200)]
    [InlineData("min-width:50%", 200)]
    [InlineData("width:100%;max-width:25%", 100)]
    [InlineData("border:3px solid;width:50%", 206)]
    public void A_Percentage_Of_A_Positioned_Table_Is_Of_Its_Containing_Block(string style, int width)
    {
        int height = style.Contains("border") ? 16 : 10, inset = (height - 10) / 2;

        AssertPlaces($"0,0 400x0(0,0 100x0(0,0 {width}x{height}({inset},{inset} {width - 2 * inset}x10({inset},{inset} 30x10))))",
            Item("position:relative;width:400px", Item("width:100px",
                Table("position:absolute;" + style, Cell("", Item("width:30px;height:10px"))))));
    }

    /// <summary>
    /// The lines of a table with vertical text are as long as its height is, and its limits are those of that. A
    /// <c>max-height: 0</c> breaks them where they can be, and a <c>min-width</c> does nothing to them.
    /// </summary>
    [Theory]
    [InlineData("", 16, 56)]
    [InlineData("height:0", 32, 32)]
    [InlineData("max-height:0", 32, 32)]
    [InlineData("height:100px;max-height:0", 32, 32)]
    [InlineData("height:100px", 16, 100)]
    [InlineData("width:0", 16, 56)]
    public void A_Table_With_Vertical_Text_Goes_By_Its_Height(string style, int width, int height)
    {
        const string vertical = "writing-mode:vertical-lr;";

        AssertPlaces($"0,0 {width}x{height}(0,0 {width}x{height})",
            Item($"display:table;{vertical}{style}", Item("display:table-row;" + vertical,
                Item("display:table-cell;" + vertical, Text("aaaa bb")))));
        AssertPlaces($"0,0 {width + 6}x{height + 6}(3,3 {width}x{height})",
            Item($"display:table;border:3px solid;{vertical}{style}", Item("display:table-row;" + vertical,
                Item("display:table-cell;" + vertical, Text("aaaa bb")))));
    }

    /// <summary>
    /// A percentage of such a table is one of the height of the block it is in, or of that of the view where the block has none. It
    /// was one of the block's width, and as a limit it held nothing.
    /// </summary>
    [Theory]
    [InlineData("height:200px", "height:50%", 100)]
    [InlineData("height:200px", "min-height:50%", 100)]
    [InlineData("height:200px", "height:300px;max-height:50%", 100)]
    [InlineData("height:200px", "height:50%;border:3px solid", 106)]
    [InlineData("", "height:50%", 384)]
    [InlineData("", "min-height:50%", 384)]
    [InlineData("", "height:700px;max-height:50%", 384)]
    public void A_Percentage_Of_A_Table_With_Vertical_Text_Is_Of_The_Height(string block, string style, int height)
    {
        const string vertical = "writing-mode:vertical-lr;";
        int edges = style.Contains("border") ? 3 : 0;

        AssertPlaces($"0,0 800x{(block.Length > 0 ? 200 : height)}(0,0 {16 + 2 * edges}x{height}({edges},{edges} 16x{height - 2 * edges}))",
            Item(block, Item($"display:table;{vertical}{style}", Item("display:table-row;" + vertical,
                Item("display:table-cell;" + vertical, Text("aaaa bb"))))));
    }

    /// <summary>
    /// A grid does not take the length of the lines of such a table for its width. It lays the table out before it has the height of
    /// the area, which a percentage is of, and passes over that then.
    /// </summary>
    [Theory]
    [InlineData("width:30px;height:80px", 30, 80)]
    [InlineData("max-height:100%", 16, 56)]
    public void A_Table_With_Vertical_Text_Has_Its_Sizes_In_A_Grid(string style, int width, int height)
    {
        const string vertical = "writing-mode:vertical-lr;";

        AssertPlaces($"0,0 300x120(0,0 {width}x{height}(0,0 {width}x{height}) 100,0 10x10)",
            Item("width:300px;display:grid;grid-template-columns:100px 50px;grid-template-rows:100px 20px;align-items:start;justify-items:start",
                Item($"display:table;{vertical}{style}", Item("display:table-row;" + vertical,
                    Item("display:table-cell;" + vertical, Text("aaaa bb")))),
                Item("width:10px;height:10px")));
    }

    /// <summary>
    /// A table without cells has its spacing in it where it has a <c>width</c> or a <c>min-width</c>, even if that is zero, and to a
    /// box <paramref name="around"/> it, always. It has no borders where they collapse, as there is nothing that it shares them with.
    /// </summary>
    [Theory]
    [InlineData("border:1px solid;border-spacing:5px", 2, 12, 2)]
    [InlineData("border:1px solid;border-spacing:5px;width:0", 12, 12, 2)]
    [InlineData("border:1px solid;border-spacing:5px;min-width:5px", 12, 12, 2)]
    [InlineData("border:1px solid;border-spacing:5px;width:50px", 52, 52, 2)]
    [InlineData("border:1px solid;border-spacing:5px;width:50px;max-width:30px", 32, 32, 2)]
    [InlineData("border:6px solid;border-collapse:collapse", 0, 0, 0)]
    [InlineData("border:6px solid;border-collapse:collapse;width:50px", 50, 50, 0)]
    [InlineData("border:6px solid;border-collapse:collapse;min-width:50px", 50, 50, 0)]
    public void A_Table_Without_Cells_Has_A_Width(string style, int width, int around, int height)
    {
        AssertPlaces($"0,0 {width}x{height}", Item("display:table;" + style));
        AssertPlaces($"0,0 {around}x{height}(0,0 {width}x{height})", Item("float:left", Item("display:table;" + style)));
    }

    /// <summary>A caption is as wide as its table is by its limits, and they do not make the table narrower than the caption needs.</summary>
    [Theory]
    [InlineData("min-width:100px", 100)]
    [InlineData("width:0", 40)]
    [InlineData("width:100px;max-width:0", 40)]
    [InlineData("width:0;min-width:60px;border:3px solid", 66)]
    public void A_Caption_Is_As_Wide_As_The_Limits_Have_The_Table(string style, int width)
    {
        var page = new LayoutTestPage("300px");
        Item("display:table;" + style, Item("display:table-caption;height:16px", Text("ccccc")),
            Row(Cell("", Item("width:30px;height:10px"))))(page.Block);
        var table = page.Block.Boxes[0];

        foreach (string layout in (string[])["first", "second"])
        {
            page.Layout();
            Assert.Equal((layout, Rounded(width), Rounded(width)),
                (layout, Rounded(table.Size.Width), Rounded(table.Boxes[0].Size.Width)));
        }
    }

    /// <summary>The <c>zoom</c> of a table scales its widths and its borders alike.</summary>
    [Theory]
    [InlineData("width:100px;border:3px solid", 212)]
    [InlineData("min-width:100px;border:3px solid", 212)]
    [InlineData("width:100px;max-width:0;border:3px solid", 72)]
    [InlineData("box-sizing:border-box;width:100px;border:3px solid", 200)]
    [InlineData("width:50%;border:3px solid", 312)]
    public void Zoom_Scales_The_Widths_Of_A_Table(string style, int width)
    {
        bool enabled = NativeZoom.Enabled;
        NativeZoom.Enabled = true;

        try
        {
            var page = new LayoutTestPage("600px");
            Table("zoom:2;" + style, Cell("", Item("width:30px;height:10px")))(page.Block);

            foreach (string layout in (string[])["first", "second"])
            {
                page.Layout();
                Assert.Equal((layout, Rounded(width)), (layout, Rounded(page.Block.Boxes[0].Size.Width)));
            }
        }
        finally
        {
            NativeZoom.Enabled = enabled;
        }
    }

    /// <summary>
    /// Asserts how wide a table is in a block with <paramref name="room"/> for it, and in a float there, which is as wide as the
    /// table, after one layout and after another.
    /// </summary>
    private static void AssertWidth(int room, int width, int inFloat, Action<CssBox> table)
    {
        foreach (bool isInFloat in (bool[])[false, true])
        {
            var page = new LayoutTestPage($"{room}px");
            var around = Styled(page.Block, isInFloat ? "float:left" : "");
            table(around);

            foreach (string layout in (string[])["first", "second"])
            {
                page.Layout();
                Assert.Equal(
                    isInFloat ? $"{layout} layout: {inFloat} in a float of {inFloat}" : $"{layout} layout: {width} in a block of {room}",
                    $"{layout} layout: {Rounded(around.Boxes[0].Size.Width)} in a {(isInFloat ? "float" : "block")} of {Rounded(around.Size.Width)}");
            }
        }
    }

    /// <summary>A table with a row of <paramref name="cells"/>.</summary>
    private static Action<CssBox> Table(string style, params Action<CssBox>[] cells) => Item("display:table;" + style, Row(cells));

    private static Action<CssBox> Row(params Action<CssBox>[] cells) => Item("display:table-row", cells);

    private static Action<CssBox> Cell(string style, params Action<CssBox>[] content) =>
        Item("display:table-cell;vertical-align:top;" + style, content);

    private static Action<CssBox> InlineBlock => Item("display:inline-block;vertical-align:top;width:20px;height:10px");

    private static Action<CssBox> Space => Text(" ");

    private static Action<CssBox> Text(string text) => parent => Words(parent, text);
}
