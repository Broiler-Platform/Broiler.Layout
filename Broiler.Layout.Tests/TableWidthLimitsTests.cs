using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A table is held to its <c>min-width</c> and its <c>max-width</c>, whichever algorithm lays it out, and what measures or
/// places it goes by the width that leaves it.
/// </summary>
/// <remarks>
/// <para>
/// CSS 2.1 §10.4 and CSS Tables 3: the maximum narrows a table and the minimum widens it, and wins where the two conflict,
/// but a table is never narrower than its columns' minimums. Nothing read the <c>min-width</c>, and with
/// <c>table-layout: fixed</c> nothing read the <c>max-width</c> either.
/// </para>
/// <para>
/// All sizes and places are Chromium 159's, unless a test says otherwise. The tables are in a block 500px wide, their
/// border spacing is 0, and their two cells hold "some words" and "of text", 80px and 56px on one line, and 40px and 32px by
/// their longest words. A few rows are controls, which pass before and after.
/// </para>
/// </remarks>
public sealed class TableWidthLimitsTests
{
    private const string Cells = "<div style='display:table-row'>"
        + "<div style='display:table-cell'>some words</div><div style='display:table-cell'>of text</div></div>";

    /// <summary>
    /// Around "some words" alone, the first was 80px wide, and the second 300px.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", "200(200)")]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", "100(100)")]
    public void A_Table_Of_One_Cell(string style, string widths)
    {
        var block = Lay($"<div style='display:table;{style}'><div style='display:table-row'><div style='display:table-cell'>some words</div></div></div>");
        Assert.Equal(widths, Widths(block.Boxes[0]));
    }

    /// <summary>
    /// The columns share out the width that the limits leave the table as they share out any other. A table with a
    /// <c>min-width</c> was 136px wide, or 72px with <c>width: 50px</c>.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", "200(118 82)")]
    [InlineData("width:50px;min-width:200px", "200(118 82)")]
    [InlineData("min-width:60px", "136(80 56)")]
    [InlineData("width:300px;max-width:90px", "90(51 39)")]
    [InlineData("width:300px;max-width:0", "72(40 32)")]
    [InlineData("min-width:200px;max-width:90px", "200(118 82)")]
    [InlineData("width:300px;min-width:200px;max-width:90px", "200(118 82)")]
    [InlineData("width:50px;min-width:max-content", "136(80 56)")]
    [InlineData("width:50px;min-width:fit-content", "136(80 56)")]
    [InlineData("width:20px;min-width:min-content", "72(40 32)")]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", "100(50 50)")]
    [InlineData("table-layout:fixed;width:50px;min-width:200px", "200(100 100)")]
    [InlineData("table-layout:fixed;width:300px;min-width:200px;max-width:100px", "200(100 100)")]
    [InlineData("table-layout:fixed;min-width:200px", "200(118 82)")]
    public void The_Columns_Share_What_The_Limits_Leave(string style, string widths)
    {
        foreach (string box in (string[])["", "float:left", "float:right", "display:inline-table", "position:absolute"])
        {
            var block = Lay($"<div style='position:relative;height:50px'>{Table($"{style};{box}")}</div>");
            Assert.Equal((box, widths), (box, Widths(TableIn(block))));
        }
    }

    /// <summary>A percentage refers to the containing block, also where that is not what the table is in, and <c>stretch</c> fills it.</summary>
    [Theory]
    [InlineData("min-width:50%", "250(147 103)")]
    [InlineData("width:50px;min-width:100%", "500(294 206)")]
    [InlineData("min-width:calc(50% + 10px)", "260(153 107)")]
    [InlineData("min-width:min(200px, 100%)", "200(118 82)")]
    [InlineData("table-layout:fixed;width:100%;max-width:30%", "150(75 75)")]
    [InlineData("min-width:stretch;margin:0 20px", "460(271 189)")]
    [InlineData("width:50px;min-width:stretch;max-width:100px", "500(294 206)")]
    public void A_Percentage_Is_One_Of_The_Containing_Block(string style, string widths)
    {
        Assert.Equal(widths, Widths(Lay(Table(style)).Boxes[0]));

        if (!style.Contains("stretch"))
        {
            var block = Lay($"<div style='position:relative;height:50px'><div style='width:100px'>{Table("position:absolute;" + style)}</div></div>");
            Assert.Equal(widths, Widths(TableIn(block)));
        }
    }

    /// <summary>
    /// With <c>table-layout: fixed</c>, only the first row counts for a limit that goes by the content: a column's least width is
    /// the one it is given, or none, and its greatest that, or its cell's on one line. Such a limit held nothing.
    /// </summary>
    [Theory]
    [InlineData("", "", "width:300px;max-width:max-content", "136(68 68)")]
    [InlineData("", "", "width:300px;max-width:min-content", "0(0 0)")]
    [InlineData("", "", "width:50px;min-width:max-content", "136(68 68)")]
    [InlineData("width:100px", "", "width:300px;max-width:max-content", "156(100 56)")]
    [InlineData("width:100px", "", "width:300px;max-width:min-content", "100(100 0)")]
    [InlineData("width:10px", "", "width:50px;min-width:max-content", "66(10 56)")]
    [InlineData("width:50%", "", "width:300px;max-width:max-content", "160(80 80)")]
    [InlineData("", "<div style='display:table-column;width:60px'></div>", "width:10px;min-width:max-content", "116(60 56)")]
    public void A_Fixed_Table_Goes_By_Its_First_Row(string firstCell, string column, string style, string widths)
    {
        var block = Lay($"<div style='display:table;table-layout:fixed;{style}'>{column}<div style='display:table-row'>"
            + $"<div style='display:table-cell;{firstCell}'>some words</div><div style='display:table-cell'>of text</div></div>"
            + "<div style='display:table-row'><div style='display:table-cell;width:50%'>x</div>"
            + "<div style='display:table-cell;width:300px'>a longer text than those</div></div></div>");

        Assert.Equal(widths, Widths(block.Boxes[0]));
    }

    /// <summary>
    /// A percentage for the width of such a table is as good as any width where it is positioned, or in a flex row, as Chromium has it:
    /// a maximum by the content does not hold it there, and <c>fit-content</c> is all the room there is. <c>stretch</c> is no percentage.
    /// </summary>
    [Theory]
    [InlineData("width:60%;max-width:max-content", "136(68 68)", "300(150 150)")]
    [InlineData("width:60%;max-width:fit-content", "136(68 68)", "300(150 150)")]
    [InlineData("width:calc(50% + 10px);max-width:max-content;min-width:200px", "200(100 100)", "260(130 130)")]
    [InlineData("width:60%;min-width:fit-content", "300(150 150)", "500(250 250)")]
    [InlineData("width:60%;max-width:100px", "100(50 50)", "100(50 50)")]
    [InlineData("width:300px;max-width:max-content", "136(68 68)", "136(68 68)")]
    [InlineData("width:stretch;max-width:max-content", "136(68 68)", "136(68 68)")]
    public void A_Percentage_For_The_Width_Of_A_Fixed_Table(string style, string inABlock, string positioned)
    {
        Assert.Equal(inABlock, Widths(Lay(Table("table-layout:fixed;" + style)).Boxes[0]));

        var block = Lay($"<div style='position:relative;height:50px'>{Table("position:absolute;table-layout:fixed;" + style)}</div>");
        Assert.Equal(positioned, Widths(TableIn(block)));

        var row = Lay($"<div style='display:flex'>{Table("table-layout:fixed;" + style)}</div>");
        Assert.Equal(positioned, Widths(TableIn(row)));
    }

    /// <summary>
    /// A box as wide as its content is as wide as the table in it. It was measured without the limits: a float around a table
    /// with <c>min-width: 200px</c> was 136px wide, and one around <c>width: 300px; max-width: 100px</c> 300px.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", 200)]
    [InlineData("width:50px;min-width:200px", 200)]
    [InlineData("width:300px;max-width:90px", 90)]
    [InlineData("width:300px;max-width:20px", 72)]
    [InlineData("width:50px;min-width:max-content", 136)]
    [InlineData("width:300px;max-width:max-content", 136)]
    [InlineData("width:300px;max-width:min-content", 72)]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", 100)]
    [InlineData("table-layout:fixed;width:50px;min-width:200px", 200)]
    [InlineData("table-layout:fixed;width:300px;max-width:max-content", 136)]
    [InlineData("float:left;min-width:200px", 200)]
    [InlineData("display:inline-table;min-width:200px", 200)]
    public void What_Is_Around_A_Table_Is_As_Wide(string style, double width)
    {
        string table = Table(style);
        string[] boxes =
        [
            $"<div style='float:left'>{table}</div>",
            $"<div style='float:right'>{table}</div>",
            $"<div style='display:inline-block'>{table}</div>",
            $"<div style='width:fit-content'>{table}</div>",
            $"<div style='position:relative;height:50px'><div style='position:absolute'>{table}</div></div>",
            $"<div style='display:flex'><div>{table}</div></div>",
            $"<div style='display:grid;justify-items:start'><div>{table}</div></div>",
            $"<div style='display:table'><div style='display:table-row'><div style='display:table-cell'>{table}</div></div></div>",
        ];

        foreach (string box in boxes)
        {
            var laidOut = TableIn(Lay(box));
            Assert.Equal((box, width, width), (box, Pixels(Around(laidOut).Size.Width), Pixels(laidOut.Size.Width)));
        }
    }

    /// <summary>So is a container that lays the table out as an item.</summary>
    [Theory]
    [InlineData("display:inline-grid")]
    [InlineData("display:inline-flex")]
    [InlineData("float:left;display:grid")]
    [InlineData("float:left;display:flex")]
    [InlineData("float:left;display:flex;flex-direction:column")]
    [InlineData("float:left;display:grid;grid-template-columns:auto;grid-template-rows:auto")]
    public void So_Is_A_Container_Of_Items(string container)
    {
        foreach (var (style, width) in new[] { ("min-width:200px", 200), ("width:50px;min-width:200px", 200), ("width:300px;max-width:90px", 90), ("width:50px;min-width:max-content", 136) })
        {
            var table = TableIn(Lay($"<div style='{container}'>{Table(style)}</div>"));
            Assert.Equal((style, width, width), (style, Pixels(table.ParentBox!.Size.Width), Pixels(table.Size.Width)));
        }
    }

    /// <summary>
    /// They go by the columns, each as wide as the widest of its cells, 80px here, and not by the rows, which need 88px each.
    /// </summary>
    [Theory]
    [InlineData("min-width:10px", 160, "160(80 80)")]
    [InlineData("min-width:max-content", 160, "160(80 80)")]
    [InlineData("width:50px;min-width:max-content", 160, "160(80 80)")]
    [InlineData("width:300px;max-width:max-content", 160, "160(80 80)")]
    [InlineData("max-width:140px", 140, "140(70 70)")]
    [InlineData("max-width:90%", 160, "144(72 72)")]
    [InlineData("max-width:20px", 80, "80(40 40)")]
    public void What_Is_Around_A_Table_Goes_By_Its_Columns(string style, double width, string widths)
    {
        string table = $"<div style='display:table;{style}'>"
            + "<div style='display:table-row'><div style='display:table-cell'>some words</div><div style='display:table-cell'>x</div></div>"
            + "<div style='display:table-row'><div style='display:table-cell'>x</div><div style='display:table-cell'>some words</div></div></div>";

        foreach (string container in (string[])["float:left", "display:inline-block", "float:left;display:grid", "display:inline-flex"])
        {
            var laidOut = TableIn(Lay($"<div style='{container}'>{table}</div>"));
            Assert.Equal((container, width, widths), (container, Pixels(Around(laidOut).Size.Width), Widths(laidOut)));
        }
    }

    /// <summary>
    /// A percentage for the width is <c>auto</c> in the measurement, and with that no <c>table-layout: fixed</c> has the first row count
    /// alone. The text in the second needs more than there is room, and what is around the table is as wide as the limit lets it be.
    /// </summary>
    [Theory]
    [InlineData("width:50%;max-width:400px", 400, "200(100 100)")]
    [InlineData("width:calc(50% + 10px);max-width:400px", 400, "210(105 105)")]
    [InlineData("width:100%;max-width:300px", 300, "300(150 150)")]
    [InlineData("width:100%;min-width:100px", 500, "500(250 250)")]
    public void All_Rows_Count_In_The_Measurement_Where_The_Width_Is_A_Percentage(string style, double width, string widths)
    {
        string table = $"<div style='display:table;table-layout:fixed;{style}'>"
            + "<div style='display:table-row'><div style='display:table-cell'>x</div><div style='display:table-cell'>y</div></div>"
            + "<div style='display:table-row'><div style='display:table-cell'>x</div>"
            + "<div style='display:table-cell'>text that is a good deal longer than all of the room there is for it in the block</div></div></div>";

        foreach (string container in (string[])["float:left", "display:inline-block"])
        {
            var laidOut = TableIn(Lay($"<div style='{container}'>{table}</div>"));
            Assert.Equal((container, width, widths), (container, Pixels(Around(laidOut).Size.Width), Widths(laidOut)));
        }
    }

    /// <summary>A percentage holds nothing in the measurement, and is one of the width found there, 136px, in the layout.</summary>
    [Theory]
    [InlineData("min-width:80%", "136(80 56)")]
    [InlineData("max-width:50%", "72(40 32)")]
    [InlineData("width:50px;min-width:100%", "72(40 32)")]
    public void A_Percentage_Holds_Nothing_In_The_Measurement(string style, string widths)
    {
        var table = TableIn(Lay($"<div style='float:left'>{Table(style)}</div>"));
        Assert.Equal((style.StartsWith("width") ? 72 : 136, widths), (Pixels(table.ParentBox!.Size.Width), Widths(table)));
    }

    /// <summary>The width decides where a table in the middle or at the right starts.</summary>
    [Theory]
    [InlineData("margin:0 auto", 150)]
    [InlineData("float:right", 300)]
    [InlineData("position:absolute;right:10px", 290)]
    [InlineData("position:absolute;left:0;right:0;margin:0 auto", 150)]
    public void A_Table_Is_Placed_By_Its_Width(string style, double left)
    {
        var block = Lay($"<div style='position:relative;height:50px'>{Table(style + ";min-width:200px")}</div>");
        Assert.Equal((left, 200), Place(block, TableIn(block)));
    }

    /// <summary>
    /// Beside a 300px float, <c>stretch</c> and <c>fit-content</c> are the 200px it leaves, and a percentage is one of the block.
    /// A table that its minimum makes wider goes below the float.
    /// </summary>
    [Theory]
    [InlineData("300px", "min-width:150px", "300,0,150,16")]
    [InlineData("300px", "min-width:250px", "0,20,250,16")]
    [InlineData("300px", "min-width:100%", "0,20,500,16")]
    [InlineData("300px", "min-width:stretch", "300,0,200,16")]
    [InlineData("300px", "width:700px;max-width:stretch", "300,0,200,16")]
    [InlineData("300px", "width:20px;min-width:stretch;margin:0 10px", "300,0,190,16")]
    [InlineData("300px", "width:20px;min-width:fit-content", "300,0,136,16")]
    [InlineData("300px", "table-layout:fixed;width:300px;max-width:100px", "300,0,100,32")]
    [InlineData("400px", "width:20px;min-width:fit-content", "400,0,100,32")]
    [InlineData("400px", "width:700px;max-width:fit-content;margin:0 10px", "400,0,90,32")]
    public void A_Table_Beside_A_Float(string floats, string style, string place)
    {
        var block = Lay($"<div style='float:left;width:{floats};height:20px'></div>{Table(style)}");
        Assert.Equal(place, Boxes(block.Boxes[1]));
    }

    /// <summary>
    /// A table that floats, or is on a line, goes where its columns fit. After 430px of 500px, one with a <c>max-width</c>
    /// narrower than they are stood there, and ran out of the block.
    /// </summary>
    [Theory]
    [InlineData("max-width:20px")]
    [InlineData("width:300px;max-width:20px")]
    [InlineData("width:300px;max-width:min-content")]
    [InlineData("width:20px;min-width:75px")]
    public void A_Table_Goes_Where_Its_Columns_Fit(string style)
    {
        var floats = Lay("<div style='float:left;width:430px;height:20px'></div>" + Table("float:left;" + style));
        Assert.Equal((0, 20), (floats.Boxes[1].Location.X, floats.Boxes[1].Location.Y));

        var line = Lay("<div style='display:inline-block;width:430px;height:20px'></div>" + Table("display:inline-table;" + style));
        Assert.Equal(0, line.Boxes[1].Location.X);
    }

    /// <summary>
    /// In a grid, a table fills its area within its limits, and is as wide as they make it where it does not. A percentage is
    /// one of the area. Its row is as tall as it is at that width, with the next item, 16px tall, below it.
    /// </summary>
    [Theory]
    [InlineData("300px 100px", "normal", "min-width:200px", "0,0,300,16", 300)]
    [InlineData("300px 100px", "normal", "min-width:100%", "0,0,300,16", 300)]
    [InlineData("300px 100px", "normal", "max-width:80px", "0,0,80,32", 300)]
    [InlineData("300px 100px", "normal", "max-width:50%", "0,0,150,16", 300)]
    [InlineData("300px 100px", "start", "min-width:200px", "0,0,200,16", 300)]
    [InlineData("300px 100px", "start", "min-width:50%", "0,0,150,16", 300)]
    [InlineData("300px 100px", "end", "width:50px;min-width:200px", "100,0,200,16", 300)]
    [InlineData("300px 100px", "start", "width:20px;min-width:50px", "0,0,72,32", 300)]
    [InlineData("100px 100px", "normal", "min-width:200px", "0,0,200,16", 100)]
    [InlineData("100px 100px", "normal", "min-width:100%", "0,0,100,32", 100)]
    [InlineData("100px 100px", "start", "width:300px;max-width:80px", "0,0,80,32", 100)]
    [InlineData("max-content 100px", "normal", "min-width:200px", "0,0,200,16", 200)]
    [InlineData("max-content 100px", "normal", "width:50px;min-width:max-content", "0,0,136,16", 136)]
    [InlineData("min-content 100px", "normal", "max-width:20px", "0,0,72,32", 72)]
    [InlineData("max-content 100px", "normal", "table-layout:fixed;width:300px;max-width:100px", "0,0,100,32", 100)]
    public void A_Table_In_A_Grid(string columns, string justify, string style, string place, double column)
    {
        var grid = Lay($"<div style='display:grid;grid-template-columns:{columns};grid-template-rows:auto auto'>"
            + $"{Table($"justify-self:{justify};{style}")}<div>ab</div><div>cd</div></div>").Boxes[0];

        Assert.Equal((place, column), (Boxes(grid.Boxes[0]), Pixels(grid.Boxes[1].Location.X)));
        Assert.Equal(grid.Boxes[0].ActualBottom, grid.Boxes[2].Location.Y, 1);
    }

    /// <summary>So does a table in a grid of one column, which only has its rows stacked where they have no size.</summary>
    [Theory]
    [InlineData("min-width:200px", "0,0,500,16")]
    [InlineData("max-width:80px", "0,0,80,32")]
    [InlineData("max-width:50%", "0,0,250,16")]
    [InlineData("max-width:20px", "0,0,72,32")]
    [InlineData("justify-self:end;min-width:200px", "300,0,200,16")]
    [InlineData("width:50px;min-width:max-content", "0,0,136,16")]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", "0,0,100,32")]
    public void A_Table_In_A_Grid_Of_One_Column(string style, string place)
    {
        foreach (string tracks in (string[])["", "grid-template-columns:auto;grid-template-rows:auto auto"])
        {
            var grid = Lay($"<div style='display:grid;{tracks}'>{Table(style)}<div>ab</div></div>").Boxes[0];
            Assert.Equal((tracks, place), (tracks, Boxes(grid.Boxes[0])));
            Assert.Equal(grid.Boxes[0].ActualBottom, grid.Boxes[1].Location.Y, 1);
        }
    }

    /// <summary>
    /// A flex row holds the table to its limits, but not to less than its columns, and the item after it stands beside them. With
    /// <c>max-width: 20px</c> that stood 20px in, over the cells.
    /// </summary>
    [Theory]
    [InlineData("500px", "min-width:200px", "0+200 200+40")]
    [InlineData("500px", "max-width:20px", "0+72 72+40")]
    [InlineData("500px", "flex:1;width:100%;max-width:60px", "0+72 72+40")]
    [InlineData("100px", "flex:1;min-width:60px", "0+72 72+28")]
    [InlineData("100px", "min-width:max-content", "0+136 136+16")]
    [InlineData("500px", "table-layout:fixed;width:300px;max-width:100px", "0+100 100+40")]
    [InlineData("500px", "table-layout:fixed;max-width:max-content", "0+136 136+40")]
    public void A_Table_In_A_Flex_Row(string room, string style, string places)
    {
        var row = Lay($"<div style='display:flex'>{Table(style)}<div>ab cd</div></div>", room).Boxes[0];
        Assert.Equal(places, string.Join(" ", row.Boxes.Select(item => $"{Pixels(item.Location.X)}+{Pixels(item.Size.Width)}")));
        Assert.Equal(Pixels(row.Boxes[0].Size.Width), CellsOf(row.Boxes[0]).Sum(cell => cell.Size.Width), 1);
    }

    /// <summary>
    /// With an auto width, <c>table-layout: fixed</c> is nothing to go by, and all rows count. A flex row states the width it gives an
    /// item, but the table is not held to its limits once more as the fixed table that this makes it.
    /// </summary>
    [Theory]
    [InlineData("max-width:max-content")]
    [InlineData("max-width:fit-content")]
    [InlineData("min-width:max-content")]
    public void All_Rows_Count_In_A_Flex_Row_Where_The_Width_Is_Auto(string style)
    {
        var row = Lay($"<div style='display:flex'><div style='display:table;table-layout:fixed;{style}'>"
            + "<div style='display:table-row'><div style='display:table-cell'>x</div></div>"
            + "<div style='display:table-row'><div style='display:table-cell'>some words</div></div></div><div>ab</div></div>").Boxes[0];

        Assert.Equal(("80(80)", 80), (Widths(row.Boxes[0]), Pixels(row.Boxes[1].Location.X)));
    }

    /// <summary>
    /// The widths of a table go by its <c>box-sizing</c>, wherever it is. That of a <c>&lt;table&gt;</c> is <c>border-box</c> in
    /// browsers' own style sheet. With 30px of padding and borders, the table was 200px wide either way, a float around it
    /// 230px, and a <c>&lt;table&gt;</c> in a flex row took 230px of it, and 30px less than its text needs if its width is auto.
    /// </summary>
    [Theory]
    [InlineData("table", "", "min-width:200px", "200(100 70)")]
    [InlineData("table", "", "width:300px;max-width:200px", "200(100 70)")]
    [InlineData("table", "", "width:200px", "200(100 70)")]
    [InlineData("table", "", "width:200px;max-width:400px", "200(100 70)")]
    [InlineData("table", "", "width:50px;min-width:max-content", "166(80 56)")]
    [InlineData("table", "", "", "166(80 56)")]
    [InlineData("div", "", "min-width:200px", "230(118 82)")]
    [InlineData("div", "", "width:300px;max-width:200px", "230(118 82)")]
    [InlineData("div", "", "width:200px", "230(118 82)")]
    [InlineData("div", "", "width:200px;max-width:400px", "230(118 82)")]
    [InlineData("div", "", "width:50px;min-width:max-content", "166(80 56)")]
    [InlineData("div", "", "table-layout:fixed;width:50px;min-width:200px", "230(100 100)")]
    [InlineData("div", "box-sizing:border-box", "min-width:200px", "200(100 70)")]
    [InlineData("div", "box-sizing:border-box", "width:300px;max-width:200px", "200(100 70)")]
    public void The_Limits_Go_By_The_Box_Sizing(string tag, string sizing, string style, string widths)
    {
        string table = $"<{tag} style='display:table;border-spacing:0;padding:10px;border:5px solid;{sizing};{style}'>{Cells}</{tag}>";
        string[] boxes =
        [
            "{0}",
            "<div style='float:left'>{0}</div>",
            "<div style='float:left'>x {0}</div>",
            "<div style='display:flex'>{0}<div>ab</div></div>",
            "<div style='display:flex;flex-direction:column;align-items:flex-start'>{0}<div>ab</div></div>",
            "<div style='display:grid;justify-items:start'>{0}</div>",
            "<div style='display:grid;justify-items:start;grid-template-columns:auto auto;grid-template-rows:auto auto'>{0}<div>ab</div></div>",
        ];

        foreach (string box in boxes)
        {
            bool isOnALine = box.Contains("x {0}");
            var laidOut = TableIn(Lay(box.Replace("{0}", isOnALine ? table.Replace("display:table;", "display:inline-table;") : table)));
            Assert.Equal((box, widths), (box, Widths(laidOut)));

            if (box.Contains("float"))
                Assert.Equal((box, laidOut.Size.Width + (isOnALine ? 16 : 0)), (box, laidOut.ParentBox!.Size.Width));

            if (laidOut.ParentBox!.Display == "flex" && laidOut.ParentBox.FlexDirection != "column")
                Assert.Equal(laidOut.ActualRight, laidOut.ParentBox.Boxes[1].Location.X, 1);
        }
    }

    /// <summary>
    /// A grid stretches the border box of such a table over its area, whatever its <c>box-sizing</c>. In a column of 400px, the cells
    /// had 340px of that, the padding and borders taken off twice, and with <c>max-width: 300px</c> the table was as wide as the area
    /// around cells of 270px.
    /// </summary>
    [Theory]
    [InlineData("table", "", "500(276 194)", "400(218 152)")]
    [InlineData("table", "min-width:200px", "500(276 194)", "400(218 152)")]
    [InlineData("table", "max-width:300px", "300(159 111)", "300(159 111)")]
    [InlineData("div", "", "500(276 194)", "400(218 152)")]
    [InlineData("div", "min-width:200px", "500(276 194)", "400(218 152)")]
    [InlineData("div", "max-width:300px", "330(176 124)", "330(176 124)")]
    public void A_Grid_Stretches_The_Border_Box(string tag, string style, string widths, string inAColumn)
    {
        string table = $"<{tag} style='display:table;border-spacing:0;padding:10px;border:5px solid;{style}'>{Cells}</{tag}>";

        Assert.Equal(widths, Widths(TableIn(Lay($"<div style='display:grid'>{table}</div>"))));
        Assert.Equal(inAColumn, Widths(TableIn(Lay($"<div style='display:grid;grid-template-columns:auto 100px;grid-template-rows:auto auto'>{table}</div>"))));
    }

    /// <summary>
    /// A flex column finds how low its item can get at the width it has. A <c>&lt;table&gt;</c> 170px wide has its text on one line, and
    /// is 46px tall with its padding and borders. It was measured 30px narrower, and was 62px tall, with room for two lines.
    /// </summary>
    [Theory]
    [InlineData("table", "width:170px", "0,0,170,46")]
    [InlineData("table", "width:300px;max-width:170px", "0,0,170,46")]
    [InlineData("table", "width:50px;min-width:170px", "0,0,170,46")]
    [InlineData("div", "width:300px;max-width:170px", "0,0,200,46")]
    [InlineData("div", "width:50px;min-width:140px", "0,0,170,46")]
    public void A_Flex_Column_Measures_A_Table_At_Its_Width(string tag, string style, string place)
    {
        string table = $"<{tag} style='display:table;border-spacing:0;padding:10px;border:5px solid;height:200px;{style}'>{Cells}</{tag}>";
        Assert.Equal(place, Boxes(TableIn(Lay($"<div style='display:flex;flex-direction:column;height:20px;align-items:flex-start'>{table}</div>"))));
    }

    /// <summary>
    /// The greatest width is wide enough for the percentages of the columns, but not in a flex row. Beside a column with 100%
    /// none is, and Chromium makes a table 1,000,000px wide for that minimum. Here it goes without the percentages.
    /// </summary>
    [Theory]
    [InlineData("50%", "width:50px;min-width:max-content", "160(80 80)", "136(68 68)")]
    [InlineData("50%", "width:450px;max-width:max-content", "160(80 80)", "136(68 68)")]
    [InlineData("100%", "width:450px;max-width:max-content", "450(418 32)", "136(104 32)")]
    [InlineData("100%", "width:50px;min-width:fit-content", "500(468 32)", "136(104 32)")]
    [InlineData("100%", "min-width:max-content", "500(468 32)", "136(104 32)")]
    [InlineData("100%", "width:50px;min-width:max-content", "136(104 32)", "136(104 32)")]
    public void The_Percentages_Of_The_Columns_Count(string column, string style, string widths, string inAFlexRow)
    {
        string table = Table(style).Replace("table-cell'>some", $"table-cell;width:{column}'>some");

        Assert.Equal(widths, Widths(Lay(table).Boxes[0]));
        Assert.Equal(inAFlexRow, Widths(TableIn(Lay($"<div style='display:flex'>{table}</div>"))));
    }

    /// <summary>
    /// They count in the width of a float around the table, but not where that is in a cell, or in a flex or grid container. The table
    /// is laid out at its limit all the same, and runs out of the float there.
    /// </summary>
    [Theory]
    [InlineData("min-width:max-content", 160, 136, "160(80 80)")]
    [InlineData("width:50px;min-width:max-content", 160, 136, "160(80 80)")]
    [InlineData("width:300px;max-width:max-content", 160, 136, "160(80 80)")]
    [InlineData("width:max-content;min-width:max-content", 136, 136, "136(68 68)")]
    public void The_Percentages_Of_The_Columns_Count_In_The_Measurement(string style, double width, double inAContainer, string widths)
    {
        string box = $"<div style='float:left'>{Table(style).Replace("table-cell'>some", "table-cell;width:50%'>some")}</div>";
        string cell = $"<div style='display:table'><div style='display:table-row'><div style='display:table-cell'>{box}</div></div></div>";

        foreach (string page in (string[])[box, cell, $"<div style='display:flex'><div>{box}</div></div>", $"<div style='display:grid'><div>{box}</div></div>"])
        {
            var table = TableIn(Lay(page));
            Assert.Equal((page, page == box ? width : inAContainer, widths), (page, Pixels(table.ParentBox!.Size.Width), Widths(table)));
        }
    }

    /// <summary>
    /// A caption is as good as a column: the table is not narrower than its longest word, 88px, and what is around the table, or
    /// beside it in a flex row or a grid, goes by that.
    /// </summary>
    [Theory]
    [InlineData("max-width:20px")]
    [InlineData("width:300px;max-width:20px")]
    [InlineData("width:50px;min-width:60px")]
    [InlineData("width:50px;min-width:max-content")]
    [InlineData("table-layout:fixed;width:300px;max-width:20px")]
    public void A_Table_Is_As_Wide_As_Its_Caption_Needs(string style)
    {
        string table = $"<div style='display:table;{style}'><div style='display:table-caption'>captionword</div>"
            + "<div style='display:table-row'><div style='display:table-cell'>ab</div><div style='display:table-cell'>cd</div></div></div>";

        Assert.Equal("88(44 44)", Widths(Lay(table).Boxes[0]));

        var box = Lay($"<div style='float:left'>{table}</div>").Boxes[0];
        Assert.Equal((88, "88(44 44)"), (Pixels(box.Size.Width), Widths(box.Boxes[0])));

        foreach (string container in (string[])["display:flex", "display:grid;grid-template-columns:max-content 100px;grid-template-rows:auto auto"])
        {
            var items = Lay($"<div style='{container}'>{table}<div>ab</div></div>").Boxes[0].Boxes;
            Assert.Equal((container, "88(44 44)", 88), (container, Widths(items[0]), Pixels(items[1].Location.X)));
        }
    }

    /// <summary>A table with no cells, and one with nothing but a caption, 88px wide, are held to them as well.</summary>
    [Theory]
    [InlineData("min-width:200px", 200, 200)]
    [InlineData("width:50px;min-width:200px", 200, 200)]
    [InlineData("min-width:200px;max-width:100px", 200, 200)]
    [InlineData("min-width:50%", 250, 250)]
    [InlineData("width:300px;max-width:50px", 50, 88)]
    [InlineData("width:50px;min-width:max-content", 50, 88)]
    public void A_Table_Without_Cells(string style, double width, double withCaption)
    {
        Assert.Equal(width, Lay($"<div style='display:table;{style}'></div>").Boxes[0].Size.Width, 1);
        Assert.Equal(withCaption, Lay($"<div style='display:table;{style}'><div style='display:table-caption'>captionword</div></div>").Boxes[0].Size.Width, 1);
    }

    /// <summary>
    /// Where the borders collapse, the table and its cells have halves of them, and the table has no padding. A box around the table
    /// that was measured before its first layout counted all of it, and on a line the table stood half a border off until the second.
    /// </summary>
    [Theory]
    [InlineData("", "", 148)]
    [InlineData("", "min-width:200px", 200)]
    [InlineData("", "width:300px;max-width:100px", 100)]
    [InlineData("", "width:50px;min-width:max-content", 148)]
    [InlineData("", "width:300px;max-width:max-content", 148)]
    [InlineData("border:10px solid", "", 160)]
    [InlineData("border:10px solid", "min-width:200px", 200)]
    [InlineData("border:10px solid", "width:300px;max-width:100px", 100)]
    [InlineData("border:10px solid", "width:50px;min-width:max-content", 160)]
    [InlineData("border:10px solid", "width:300px;max-width:max-content", 160)]
    public void Collapsed_Borders_Count_By_Half_From_The_First_Layout_On(string border, string style, double width)
    {
        string table = Table($"box-sizing:border-box;border-collapse:collapse;padding:10px;{border};{style}").Replace("table-cell'", "table-cell;border:4px solid'");

        foreach (string container in (string[])["", "float:left", "display:inline-block", "display:flex", "display:grid;justify-items:start"])
        {
            var laidOut = TableIn(Lay($"<div style='{container}'>{table}</div>"));
            Assert.Equal((container, width), (container, Pixels(laidOut.Size.Width)));

            if (container is "float:left" or "display:inline-block")
                Assert.Equal((container, width), (container, Pixels(Around(laidOut).Size.Width)));
        }

        var line = Lay("ab " + table.Replace("display:table;", "display:inline-table;"));
        Assert.Equal((24, width), Place(line, TableIn(line)));
    }

    /// <summary>
    /// A table that a narrower block has at its right starts left of the page, and its cells with it. They were put at the
    /// page's edge, and the table went on to where they ended, 500px wide. A table with a <c>width</c> was, too.
    /// </summary>
    [Theory]
    [InlineData("float:right;min-width:400px", "-100+400: -100+235 135+165")]
    [InlineData("position:absolute;right:0;min-width:400px", "-100+400: -100+235 135+165")]
    [InlineData("float:right;width:400px", "-100+400: -100+235 135+165")]
    [InlineData("margin-left:-50px;min-width:200px", "-50+200: -50+118 68+82")]
    [InlineData("position:absolute;left:-999px", "-999+136: -999+80 -919+56")]
    public void The_Cells_Of_A_Table_Left_Of_The_Page_Are_In_It(string style, string places) =>
        Assert.Equal(places, PlacesOf(TableIn(Lay($"<div style='position:relative;height:50px'>{Table(style)}</div>", "300px"))));

    /// <summary>
    /// The lines of vertical text are held to the limits of the height, and not to those of the width: these tables were 32px
    /// by 72px, 16px by 136px, and 16px by 300px.
    /// </summary>
    [Theory]
    [InlineData("max-width:20px", "0,0,16,136")]
    [InlineData("max-height:100px", "0,0,32,100")]
    [InlineData("table-layout:fixed;height:300px;max-height:100px", "0,0,32,100")]
    public void Vertical_Text_Has_The_Limits_Of_The_Height(string style, string place) =>
        Assert.Equal(place, Boxes(Lay(Table("writing-mode:vertical-lr;" + style)).Boxes[0]));

    /// <summary>
    /// The width of such a table in a flex row is not that of its columns, which stand one above the other, and its height is held by its
    /// own layout there. With <c>max-width: 20px</c>, it is no wider than that: 16px in Chromium, as its one line is, and 20px here.
    /// </summary>
    [Theory]
    [InlineData("max-height:100px", 100)]
    [InlineData("height:300px;max-height:90px", 90)]
    [InlineData("height:300px;max-height:max-content", 136)]
    [InlineData("height:50px;min-height:180px", 180)]
    [InlineData("max-width:20px", 136)]
    public void A_Flex_Row_Leaves_The_Height_Of_Vertical_Text_To_The_Table(string style, double height)
    {
        var table = Lay($"<div style='display:flex'>{Table("writing-mode:vertical-lr;" + style)}<div>ab</div></div>").Boxes[0].Boxes[0];

        Assert.Equal(height, table.Size.Height, 1);
        Assert.True(!style.StartsWith("max-width") || table.Size.Width <= 20, $"{table.Size.Width}px wide");
    }

    /// <summary>Nor does the limit of its width hold the lines of such a table in a float: they are 136px long, and not 72px.</summary>
    [Fact]
    public void The_Lines_Of_Vertical_Text_Are_As_Long_In_A_Float()
    {
        var table = TableIn(Lay($"<div style='float:left'>{Table("writing-mode:vertical-lr;max-width:20px")}</div>"));
        Assert.Equal((16, 136), (Pixels(table.Size.Width), Pixels(table.Size.Height)));
    }

    /// <summary>In a grid that is laid out on its side with the table, the limits of its width are for the rows.</summary>
    [Fact]
    public void A_Grid_With_Vertical_Text_Makes_Its_Row_As_Wide_As_The_Table()
    {
        var grid = Lay("<div style='display:grid;writing-mode:vertical-lr;height:300px;grid-template-columns:200px 100px;grid-template-rows:auto auto'>"
            + $"{Table("writing-mode:vertical-lr;min-width:100px")}<div>ab</div></div>").Boxes[0];

        Assert.Equal("0,0,100,200 0,200,100,100", Boxes([.. grid.Boxes]));
    }

    /// <summary>
    /// The lengths have the zoom of the table, once, and percentages do not. With <c>zoom: 2</c>, the text is twice as wide.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", 400)]
    [InlineData("width:200px;max-width:100px", 200)]
    [InlineData("width:50px;min-width:max-content", 272)]
    [InlineData("min-width:100%", 500)]
    [InlineData("table-layout:fixed;width:300px;max-width:100px", 200)]
    public void The_Limits_Are_Zoomed_Once(string style, double width)
    {
        foreach (string container in (string[])["", "float:left", "display:flex", "display:grid;justify-items:start"])
        {
            if (container != "float:left" || !style.Contains('%'))
                Assert.Equal((container, width), (container, ZoomedWidth(container, style)));
        }
    }

    /// <summary>So are those of a table that a grid stretches.</summary>
    [Theory]
    [InlineData("", "min-width:100%", 500)]
    [InlineData("", "max-width:50%", 250)]
    [InlineData("", "max-width:120px", 240)]
    [InlineData("grid-template-columns:240px 100px;grid-template-rows:auto auto", "min-width:100%", 240)]
    [InlineData("grid-template-columns:400px 100px;grid-template-rows:auto auto", "max-width:50%", 200)]
    [InlineData("grid-template-columns:400px 100px;grid-template-rows:auto auto", "max-width:120px", 240)]
    public void The_Limits_In_A_Grid_Are_Zoomed_Once(string tracks, string style, double width) =>
        Assert.Equal(width, ZoomedWidth("display:grid;" + tracks, style));

    private static double ZoomedWidth(string container, string style)
    {
        bool previous = NativeZoom.Enabled;
        NativeZoom.Enabled = true;

        try { return Pixels(TableIn(Lay($"<div style='{container}'>{Table("zoom:2;" + style)}</div>", scalesFont: true)).Size.Width); }
        finally { NativeZoom.Enabled = previous; }
    }

    /// <summary>A table has another width in the next layout if its limits have changed, or the room there is.</summary>
    [Fact]
    public void The_Next_Layout_Goes_By_The_Limits_There_Are()
    {
        var page = new LayoutTestPage("500px");
        var table = MarkupBoxes.Add(page.Block, Table("min-width:50%"));

        foreach (var (minWidth, room, width) in new[] { ("50%", "500px", 250), ("50%", "300px", 150), ("200px", "300px", 200), ("0", "300px", 136), ("max-content", "100px", 136) })
        {
            table.MinWidth = minWidth;
            page.Block.Width = room;
            page.Layout();
            Assert.Equal((minWidth, room, width), (minWidth, room, Pixels(table.Size.Width)));
        }
    }

    /// <summary>A table with the declarations of <paramref name="style"/> and the two cells.</summary>
    private static string Table(string style) => $"<div style='display:table;{style}'>{Cells}</div>";

    /// <summary>Lays <paramref name="markup"/> out in a block as wide as <paramref name="room"/>, twice, to the same places, and returns the block.</summary>
    private static CssBox Lay(string markup, string room = "500px", bool scalesFont = false)
    {
        var page = new LayoutTestPage(room, scalesFont);
        MarkupBoxes.Add(page.Block, markup);
        FlexGridItemBlockification.Generate(page.Root);
        page.Layout();
        string places = Boxes([.. All(page.Block)]);

        page.Layout();
        Assert.Equal(places, Boxes([.. All(page.Block)]));
        return page.Block;
    }

    /// <summary>The elements in <paramref name="box"/>, but for the rows of a table, which have no place of their own.</summary>
    private static IEnumerable<CssBox> All(CssBox box) =>
        box.Boxes.SelectMany(child => child.HtmlTag == null || child.Display == CssConstants.TableRow ? All(child) : All(child).Prepend(child));

    private static IEnumerable<CssBox> Tables(CssBox box) =>
        box.Boxes.SelectMany(child => child.Display is CssConstants.Table or CssConstants.InlineTable ? Tables(child).Prepend(child) : Tables(child));

    /// <summary>The innermost table in <paramref name="box"/>.</summary>
    private static CssBox TableIn(CssBox box) => Tables(box).Last();

    /// <summary>The box around <paramref name="table"/>, and not the anonymous one that a table on a line can be in.</summary>
    private static CssBox Around(CssBox table) => table.ParentBox is { HtmlTag: not null } parent ? parent : table.ParentBox!.ParentBox!;

    private static List<CssBox> CellsOf(CssBox table) => table.Boxes.Find(box => box.Display == CssConstants.TableRow)?.Boxes ?? [];

    /// <summary>How wide <paramref name="table"/> is, and in brackets how wide the cells in its first row are, to a pixel.</summary>
    private static string Widths(CssBox table) =>
        $"{Pixels(table.Size.Width)}({string.Join(" ", CellsOf(table).Select(cell => Pixels(cell.Size.Width)))})";

    /// <summary>The same with where each of them starts, as <c>10+200: 10+80 90+120</c>.</summary>
    private static string PlacesOf(CssBox table) =>
        $"{Pixels(table.Location.X)}+{Pixels(table.Size.Width)}: {string.Join(" ", CellsOf(table).Select(cell => $"{Pixels(cell.Location.X)}+{Pixels(cell.Size.Width)}"))}";

    private static double Pixels(double length) => Math.Round(length, MidpointRounding.AwayFromZero) + 0.0;
}
