using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// In the automatic table layout, a column takes its width from its column element and from its
/// cells alike: the widest length, or the largest percentage, which goes before any length.
/// </summary>
/// <remarks>
/// <para>
/// CSS 2.1 §17.5.2.2: a column is at least as wide as its column element and as each of its cells.
/// Browsers take a column element for one more cell with that width and nothing in it. Here a table
/// with a <c>&lt;col&gt;</c> or a <c>&lt;colgroup&gt;</c> took the widths of these alone, and only
/// percentages and pixels, and the columns without one shrank to their content.
/// </para>
/// <para>
/// Each table is in a block 1000px wide unless stated, with no border spacing, and each cell holds
/// an x, 8px wide, unless stated. The widths are Chromium's.
/// </para>
/// </remarks>
public sealed class ColumnElementWidthTests
{
    private readonly LayoutTestPage _page = new("1000px");

    /// <summary>
    /// Two cells 60px wide make the table 120px wide whatever column elements it has. With any, the
    /// cells were 8px wide.
    /// </summary>
    [Theory]
    [MemberData(nameof(ColumnElementsWithoutWidths))]
    public void Cells_Keep_Their_Widths_Beside_Column_Elements(string columns)
    {
        var table = Table();
        AddColumns(table, columns);
        var cells = Row(table, "60px", "60px");
        _page.Layout();

        AssertWidths([120, 60, 60], table, cells[0], cells[1]);
    }

    /// <summary>
    /// In a table 300px wide, cells 60px and 40px wide share it in proportion to that. With column
    /// elements they were 150px wide each. A third one, with no cell and no width, takes none of it.
    /// </summary>
    [Theory]
    [MemberData(nameof(ColumnElementsWithoutWidths))]
    public void Cells_Share_The_Tables_Width_By_Their_Own(string columns)
    {
        var table = Table("300px");
        AddColumns(table, columns);
        var cells = Row(table, "60px", "40px");
        _page.Layout();

        AssertWidths([300, 180, 120], table, cells[0], cells[1]);
    }

    /// <summary>
    /// Over cells 60px wide, a column element 30px wide leaves its column 60px wide, and one 90px wide
    /// makes it 90px. The first was 30px wide, and the column beside them 8px.
    /// </summary>
    [Theory]
    [InlineData("30px", 60)]
    [InlineData("90px", 90)]
    public void The_Wider_Of_A_Column_Element_And_Its_Cells_Counts(string column, double expected)
    {
        var table = Table();
        Col(table, column);
        Col(table);
        var cells = Row(table, "60px", "60px");
        _page.Layout();

        AssertWidths([expected, 60], cells);
    }

    /// <summary>The widths of cells in any row count, not only the first's. The columns were 30px and 8px wide.</summary>
    [Fact]
    public void Cells_In_Later_Rows_Count()
    {
        var table = Table();
        Col(table, "30px");
        Row(table, "auto", "auto");
        var cells = Row(table, "60px", "40px");
        _page.Layout();

        AssertWidths([60, 40], cells);
    }

    /// <summary>
    /// Of 25 columns, each is as wide as its widest cell, 30px. With column elements they were 10px
    /// wide, and without, from the 21st on, as wide as their first cell, 20px.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Every_Column_Takes_Its_Widest_Cell(bool columns)
    {
        var table = Table();
        if (columns)
            Col(table, "10px", span: 25);

        Row(table, [.. Enumerable.Repeat<Cell>("20px", 25)]);
        var cells = Row(table, [.. Enumerable.Repeat<Cell>("30px", 25)]);
        _page.Layout();

        AssertWidths([.. Enumerable.Repeat(30.0, 25)], cells);
    }

    /// <summary>A column element's width counts in any unit, not in pixels alone. The columns were 8px wide.</summary>
    [Theory]
    [InlineData("5em", 80)]
    [InlineData("1in", 96)]
    [InlineData("calc(40px + 10px)", 50)]
    public void A_Column_Elements_Width_Counts_In_Any_Unit(string width, double expected)
    {
        var table = Table();
        Col(table, width);
        Col(table);
        var cells = Row(table, "auto", "60px");
        _page.Layout();

        AssertWidths([expected, 60], cells);
    }

    /// <summary>
    /// A column element without a width has that of its column group, 90px, and one with a width its
    /// own. The second column was 8px wide.
    /// </summary>
    [Fact]
    public void A_Column_Group_Gives_Its_Width_To_The_Columns_In_It()
    {
        var table = Table();
        var group = Group(table, "90px");
        Col(group, "30px");
        Col(group);
        var cells = Row(table, "auto", "auto");
        _page.Layout();

        AssertWidths([30, 90], cells);
    }

    /// <summary>
    /// A column element's width is the whole column's, and a cell's its content's: with 5px of
    /// padding on each side, a cell 60px wide makes a column 70px wide, whatever its column element's
    /// 65px. It was 65px wide.
    /// </summary>
    [Fact]
    public void A_Cells_Padding_Is_Added_To_Its_Width()
    {
        var table = Table();
        Col(table, "65px");
        var cells = Row(table, "60px", "auto");
        cells[0].PaddingLeft = cells[0].PaddingRight = "5px";
        _page.Layout();

        AssertWidths([70, 8], cells);
    }

    /// <summary>
    /// A cell spanning two columns gives them together what they lack of its width: one without a
    /// width takes it all, and two with widths take it in proportion to those. It counted for
    /// nothing, and without column elements half of it went to each column.
    /// </summary>
    [Theory]
    [InlineData("50px", "auto", 50, 150)]
    [InlineData("50px", "50px", 100, 100)]
    [InlineData("50px", "100px", 66.7, 133.3)]
    public void A_Spanning_Cells_Width_Is_Shared_Out_Over_Its_Columns(string first, string second, double expectedFirst, double expectedSecond)
    {
        var table = Table();
        Col(table, first);
        Col(table, second);
        Row(table, new Cell("200px", 2));
        var cells = Row(table, "auto", "auto");
        _page.Layout();

        AssertWidths([expectedFirst, expectedSecond], cells);
    }

    /// <summary>
    /// So it is where the widths are the cells': a cell 200px wide over one of 50px and one without a
    /// width leaves the first 50px wide. They were 8px wide each, and without column elements 100px.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Spanning_Cell_Leaves_Cells_Their_Widths(bool columns)
    {
        var table = Table();
        if (columns)
            AddColumns(table, "two");

        Row(table, new Cell("200px", 2));
        var cells = Row(table, "50px", "auto");
        _page.Layout();

        AssertWidths([50, 150], cells);
    }

    /// <summary>
    /// A heading without a width over two columns of 50px wraps in them, and the third column has the
    /// other 200px of the table. The heading made the two 140px wide each and left the third 20px.
    /// </summary>
    [Fact]
    public void A_Long_Heading_Does_Not_Widen_Columns_Given_A_Length()
    {
        var table = Table("300px");
        Col(table, "50px", span: 2);
        Row(table, new Cell("auto", 2, "xxxxx xxxxx xxxxx xxxxx xxxxx xxxxx"), "auto");
        var cells = Row(table, "auto", "auto", "auto");
        _page.Layout();

        AssertWidths([50, 50, 200], cells);
    }

    /// <summary>
    /// In a table 300px wide, a percentage goes before a length, whichever of the two the column
    /// element has, and the larger of two percentages counts. One mixed with a length is no width.
    /// </summary>
    [Theory]
    [InlineData("auto", "20%", 60)]
    [InlineData("80px", "20%", 60)]
    [InlineData("20%", "40%", 120)]
    [InlineData("calc(100% / 3)", "50px", 100)]
    [InlineData("calc(100% - 20px)", "50px", 50)]
    public void A_Percentage_Goes_Before_A_Length(string column, string cell, double expected)
    {
        var table = Table("300px");
        Col(table, column);
        Col(table);
        var cells = Row(table, cell, "auto");
        _page.Layout();

        AssertWidths([expected, 300 - expected], cells);
    }

    /// <summary>
    /// Of cells under column elements without a width, those given a percentage are served first
    /// where there is too little room, and the percentages are no more than 100% together: the later
    /// columns have what the ones before leave. The cells had half the table each.
    /// </summary>
    [Theory]
    [InlineData("100px", "40%", "90px", 40, 60)]
    [InlineData("300px", "20%", "50px", 60, 240)]
    [InlineData("300px", "60%", "60%", 180, 120)]
    public void Percentages_Are_Served_First(string width, string first, string second, double expectedFirst, double expectedSecond)
    {
        var table = Table(width);
        AddColumns(table, "two");
        var cells = Row(table, first, second);
        _page.Layout();

        AssertWidths([expectedFirst, expectedSecond], cells);
    }

    /// <summary>
    /// A cell spanning two columns gives those without a percentage what the others leave of its own.
    /// </summary>
    [Theory]
    [InlineData("20%", "auto", 60, 90, 150)]
    [InlineData("auto", "auto", 75, 75, 150)]
    public void A_Spanning_Cells_Percentage_Is_Shared_Out(string first, string second, double expectedFirst, double expectedSecond, double expectedThird)
    {
        var table = Table("300px");
        Col(table, first);
        Col(table, second);
        Col(table);
        Row(table, new Cell("50%", 2), "auto");
        var cells = Row(table, "auto", "auto", "auto");
        _page.Layout();

        AssertWidths([expectedFirst, expectedSecond, expectedThird], cells);
    }

    /// <summary>
    /// Of cells spanning as many columns, the one starting further left goes first: its 60% go to the
    /// first two columns, and leave the 25% of the one above it nothing to add. That one went first,
    /// and the columns were 124.1px, 124.1px and 51.7px wide.
    /// </summary>
    [Fact]
    public void Spanning_Cells_Go_From_The_Left()
    {
        var table = Table("300px");
        Row(table, "auto", new Cell("25%", 2));
        Row(table, new Cell("60%", 2), "auto");
        var cells = Row(table, "auto", "auto", "auto");
        _page.Layout();

        AssertWidths([90, 90, 120], cells);
    }

    /// <summary>
    /// A table with an auto width is as wide as its percentages need to hold the content of their
    /// columns, and to leave room for that of the others, up to the room there is. They were taken of
    /// that room, so 20% was 200px.
    /// </summary>
    [Theory]
    [InlineData("20%", "auto", "auto", 8, 32)]
    [InlineData("auto", "20%", "80%", 8, 32)]
    [InlineData("50%", "auto", "80px", 80, 80)]
    [InlineData("20%", "80px", "auto", 80, 320)]
    [InlineData("100%", "auto", "80px", 992, 8)]
    public void Percentages_Widen_A_Table_With_An_Auto_Width(string column, string cell, string otherCell, double expected, double expectedOther)
    {
        var table = Table();
        Col(table, column);
        Col(table);
        var cells = Row(table, cell, otherCell);
        _page.Layout();

        AssertWidths([expected + expectedOther, expected, expectedOther], table, cells[0], cells[1]);
    }

    /// <summary>
    /// Controls, which pass before and after: these columns were right with the widths of the cells
    /// left out, and stay so with them. Of a cell's length where its column has a percentage, and of
    /// a spanning cell's width where its columns have as much, nothing is left to add.
    /// </summary>
    [Theory]
    [InlineData("auto", "50px", "200px", "auto", "auto", "250px", 50, 200)]
    [InlineData("300px", "20%", "auto", "80px", "auto", null, 60, 240)]
    [InlineData("300px", "40%", "auto", "20%", "auto", null, 120, 180)]
    [InlineData("300px", "60%", "auto", "auto", "60%", null, 180, 120)]
    [InlineData("300px", "20%", "80%", "auto", "auto", "100%", 60, 240)]
    [InlineData("100px", "50%", "auto", "auto", "80px", null, 50, 50)]
    public void Control_What_Was_Right_Stays(string table, string column, string secondColumn, string cell, string secondCell, string? spanning, double expected, double expectedSecond)
    {
        var box = Table(table);
        Col(box, column);
        Col(box, secondColumn);
        if (spanning != null)
            Row(box, new Cell(spanning, 2));

        var cells = Row(box, cell, secondCell);
        _page.Layout();

        AssertWidths([expected, expectedSecond], cells);
    }

    /// <summary>
    /// In a block 100px wide, columns given 60px and 80px share it as they would a table's width.
    /// They were 8px wide each, and without column elements kept their lengths and ran out of the
    /// block.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lengths_Are_Narrowed_To_The_Room_There_Is(bool columns)
    {
        var table = Table(parent: Box(_page.Block, box => box.Width = "100px"));
        if (columns)
            AddColumns(table, "two");

        var cells = Row(table, "60px", "80px");
        _page.Layout();

        AssertWidths([100, 43.2, 56.8], table, cells[0], cells[1]);
    }

    /// <summary>
    /// Controls, which pass before and after: a box as wide as its content has room for the lengths of
    /// this table's columns together, which are more than the 108px of its widest row, and an
    /// absolutely positioned table does not depend on the 50px of what it is in. The lengths are not
    /// narrowed to those.
    /// </summary>
    [Theory]
    [InlineData("float")]
    [InlineData("inline-block")]
    [InlineData("flex item")]
    [InlineData("absolutely positioned")]
    public void Control_Lengths_Are_Kept_Where_The_Room_Is_Not_Definite(string placement)
    {
        var parent = placement switch
        {
            "float" => Box(_page.Block, box => box.Float = CssConstants.Left),
            "inline-block" => Box(_page.Block, box => box.Display = CssConstants.InlineBlock),
            "flex item" => Box(Box(_page.Block, box => box.Display = "flex")),
            _ => Box(_page.Block, box => box.Width = "50px"),
        };

        var table = Table(parent: parent);
        if (placement == "absolutely positioned")
            table.Position = CssConstants.Absolute;

        var first = Row(table, "100px", "auto");
        var second = Row(table, "auto", "80px");
        _page.Layout();

        AssertWidths([180, 100, 80], table, first[0], second[1]);
    }

    /// <summary>
    /// A column element past the last cell makes the table wider by its width: 50px past cells of
    /// 60px and 40px. The table was as wide as its cells.
    /// </summary>
    [Fact]
    public void A_Column_Element_Past_The_Last_Cell_Counts_With_Its_Width()
    {
        var table = Table();
        Col(table, span: 2);
        Col(table, "50px");
        var cells = Row(table, "60px", "40px");
        _page.Layout();

        AssertWidths([150, 60, 40], table, cells[0], cells[1]);
    }

    /// <summary>
    /// A column that no cell starts in and that has no width of its own takes nothing of the table's
    /// width, which the two others share. The cell spanning it was 900px wide.
    /// </summary>
    [Fact]
    public void A_Column_No_Cell_Starts_In_Takes_Nothing()
    {
        var table = Table("1000px");
        Col(table, "100px", span: 2);
        Col(table);
        var cells = Row(table, "auto", new Cell("auto", 2));
        _page.Layout();

        AssertWidths([500, 500], cells);
    }

    /// <summary>
    /// A table laid out by the fixed algorithm keeps to it where its caption is wider: 320px, for a
    /// table 200px wide. A column element goes before the cell under it, and the column without a
    /// width has the rest. The two columns beside the first were 145px wide each.
    /// </summary>
    [Fact]
    public void A_Fixed_Table_Widened_To_Its_Caption_Is_Laid_Out_By_The_Fixed_Algorithm()
    {
        var table = Table("200px");
        table.TableLayout = "fixed";
        Words(Box(table, box => box.Display = CssConstants.TableCaption), new string('x', 40));
        Col(table, "30px");
        Col(table, span: 2);
        var cells = Row(table, "60px", "70px", "auto");
        _page.Layout();

        AssertWidths([320, 30, 70, 220], table, cells[0], cells[1], cells[2]);
    }

    /// <summary>Laid out a second time, the columns have the same widths.</summary>
    [Fact]
    public void A_Second_Layout_Gives_The_Same_Widths()
    {
        var table = Table("300px");
        Col(table, "20%");
        Col(table, span: 2);
        Row(table, new Cell("50%", 2), "auto");
        var cells = Row(table, "80px", "auto", "60px");
        _page.Layout();
        _page.Layout();

        AssertWidths([60, 90, 150], cells);
    }

    /// <summary>Column elements without a width for a table of two columns (see AddColumns).</summary>
    public static TheoryData<string> ColumnElementsWithoutWidths =>
        ["none", "two", "one spanning two", "one only", "three", "in a group", "a group spanning two", "a group around white space"];

    private static void AddColumns(CssBox table, string columns)
    {
        switch (columns)
        {
            case "none":
                break;
            case "two":
                Col(table);
                Col(table);
                break;
            case "one spanning two":
                Col(table, span: 2);
                break;
            case "one only":
                Col(table);
                break;
            case "three":
                Col(table, span: 3);
                break;
            case "in a group":
                var group = Group(table);
                Col(group);
                Col(group);
                break;
            case "a group spanning two":
                Group(table, span: 2);
                break;
            case "a group around white space":
                Words(Group(table, span: 2), "\n  ");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(columns), columns, null);
        }
    }

    /// <summary>A cell's width and the columns it spans, and its text.</summary>
    private readonly record struct Cell(string Width, int Span = 1, string Text = "x")
    {
        public static implicit operator Cell(string width) => new(width);
    }

    private CssBox Table(string width = "auto", CssBox? parent = null) =>
        Box(parent ?? _page.Block, box =>
        {
            box.Display = CssConstants.Table;
            box.BorderSpacing = "0";
            box.Width = width;
        });

    private static CssBox Col(CssBox parent, string width = "auto", int span = 1) =>
        TablePart(parent, "col", CssConstants.TableColumn, width, "span", span);

    private static CssBox Group(CssBox table, string width = "auto", int span = 1) =>
        TablePart(table, "colgroup", CssConstants.TableColumnGroup, width, "span", span);

    private static CssBox[] Row(CssBox table, params Cell[] cells)
    {
        var row = Box(table, box => box.Display = CssConstants.TableRow);

        return
        [
            .. cells.Select(cell =>
            {
                var box = TablePart(row, "td", CssConstants.TableCell, cell.Width, "colspan", cell.Span);
                Words(box, cell.Text);
                return box;
            }),
        ];
    }

    private static CssBox TablePart(CssBox parent, string tag, string display, string width, string spanAttribute, int span)
    {
        var attributes = new Dictionary<string, string> { [spanAttribute] = span.ToString(CultureInfo.InvariantCulture) };
        return new CssBox(parent, new HtmlTag(tag, false, attributes), new Uri("file:///column-element-width.html"))
        {
            Display = display,
            Width = width,
        };
    }

    private static void AssertWidths(double[] expected, params CssBox[] boxes)
    {
        double[] widths = [.. boxes.Select(box => Math.Round(box.Size.Width, 1))];
        Assert.Equal(expected, widths);
    }
}
