using System.Globalization;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A table shares the height that its container gives it out over its rows, as it does one of its own
/// (<see cref="TableRowHeightsTests"/>): that of a flex container that stretches or flexes it, and that of its area in a
/// grid.
/// </summary>
/// <remarks>
/// <para>
/// The table was resized, and nothing in it: in a flex row 120px tall it was 120px tall, and a cell with 10px in it 10px. And
/// it was stretched between a <c>top</c> and a <c>bottom</c>, where browsers leave it as tall as its rows.
/// </para>
/// <para>
/// All places are measured in Chromium 159, and asserted after a second layout, too.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(TableHeightFromItsContainerTests))]
[CollectionDefinition(nameof(TableHeightFromItsContainerTests), DisableParallelization = true)]
public sealed class TableHeightFromItsContainerTests
{
    /// <summary>Containers that are 120px tall, and how tall the box is that is beside a table in them, 100px along.</summary>
    public static TheoryData<string, int> Containers => new()
    {
        { "display:flex;height:120px", 0 },
        { "display:flex;min-height:120px", 0 },
        { "display:flex;max-height:120px", 200 },
        { "display:flex", 120 },
        { "display:flex;flex-wrap:wrap;height:120px", 0 },
        { "display:flex;flex-wrap:wrap", 120 },
        { "display:grid;grid-template:120px / 100px 20px", 0 },
        { "display:grid;grid-template-columns:100px 20px;height:120px", 0 },
        { "display:grid;grid-template-columns:100px 20px;min-height:120px", 0 },
        { "display:grid;grid-template-columns:100px 20px;grid-auto-rows:120px", 0 },
        { "display:grid;grid-template-columns:100px 20px", 120 },
    };

    /// <summary>
    /// The rows share the height out as they do the table's own: one keeps its height or its percentage of all of it, and
    /// those without take the rest.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Containers))]
    public void The_Rows_Share_The_Height_Of_The_Container(string container, int beside)
    {
        foreach (var (rows, heights) in new[]
        {
            ("auto", "120"), ("auto auto", "60 60"), ("30px auto 20px", "30 70 20"), ("30px 100% 20px", "30 70 20"),
            ("50% auto", "60 60"), ("60% 60%", "72 48"), ("30px 20px", "72 48"),
        })
        {
            AssertTable(container, beside, "", rows, 0, heights);
        }
    }

    /// <summary>
    /// The table is as tall as its container has room for beside its margins, held to its limits. It does not stretch with a
    /// height of its own, with another alignment, or between <c>auto</c> margins.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Containers))]
    public void It_Stretches_Beside_Its_Margins_And_Within_Its_Limits(string container, int beside)
    {
        foreach (var (table, top, heights) in new[]
        {
            ("margin:5px 0 15px", 5, "30 70"), ("max-height:80px", 0, "30 50"), ("min-height:80px;max-height:60px", 0, "30 50"),
            ("height:80px", 0, "30 50"), ("height:80px;align-self:center", 20, "30 50"), ("align-self:flex-start", 0, "30 10"),
            ("align-self:center", 40, "30 10"), ("align-self:flex-end", 80, "30 10"), ("margin:auto 0", 40, "30 10"),
            ("margin:auto 0 5px", 75, "30 10"),
        })
        {
            AssertTable(container, beside, table, "30px auto", top, heights);
        }
    }

    /// <summary>
    /// A percentage for the table is one of the height of the container, or of its area. It was as tall as that, and its rows
    /// were not, where a grid finds the height of the area only by laying the table out.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex;height:120px")]
    [InlineData("display:grid;grid-template:120px / 100px 20px")]
    [InlineData("display:grid;grid-template-columns:100px 20px;height:120px")]
    [InlineData("display:grid;grid-template:minmax(20px,120px) / 100px 20px;height:120px")]
    public void A_Percentage_Is_Shared_Out_Too(string container)
    {
        AssertTable(container, 0, "height:50%", "30px auto", 0, "30 30");
        AssertTable(container, 0, "height:100%", "30px auto", 0, "30 90");
        AssertTable(container, 0, "height:calc(100% - 20px)", "30px auto", 0, "30 70");
        AssertTable(container, 0, "min-height:75%;align-self:flex-end", "30px auto", 30, "30 60");
        AssertTable(container, 0, "max-height:50%", "30px auto", 0, "30 30");
    }

    /// <summary>
    /// It is as tall as its rows need at the least, whatever it is given: in a container that is shorter, or held to a lower
    /// <c>max-height</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex;height:25px", "", 25)]
    [InlineData("display:flex;flex-wrap:wrap;height:25px", "", 25)]
    [InlineData("display:grid;grid-template:25px / 100px 20px", "", 25)]
    [InlineData("display:grid;grid-template-columns:100px 20px;height:25px", "", 25)]
    [InlineData("display:flex;height:120px", "max-height:25px", 120)]
    [InlineData("display:grid;grid-template:120px / 100px 20px", "max-height:25px", 120)]
    [InlineData("display:grid;grid-template:120px / 100px 20px", "height:10%", 120)]
    public void It_Is_As_Tall_As_Its_Rows_Need(string container, string table, int height) =>
        AssertPlaces($"0,0 800x{height}({TableAt(0, "30 10")} 100,0 20x5)",
            Item(container, Table(table, "30px auto"), Item("width:20px;height:5px")));

    /// <summary>
    /// A row stretches it, or makes it shorter, whatever its <c>aspect-ratio</c> makes of its width, which is 200px here. It is
    /// that tall where nothing stretches it, and so is a line of a row that wraps with it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:120px", "", "30 90")]
    [InlineData("max-height:120px", "", "30 90")]
    [InlineData("max-height:120px", "margin:0 0 20px", "30 70")]
    [InlineData("max-height:120px", "min-height:150px", "30 120")]
    [InlineData("max-height:25px", "", "30 10")]
    [InlineData("max-height:120px", "align-self:flex-start", "30 170")]
    [InlineData("max-height:120px;flex-wrap:wrap", "", "30 170")]
    public void A_Row_Stretches_It_Whatever_Its_Ratio(string row, string table, string heights) =>
        AssertPlaces($"0,0 800x{(row == "max-height:25px" ? 25 : 120)}({TableAt(0, heights)} 100,0 20x5)",
            Item("display:flex;" + row, Table("aspect-ratio:0.5;" + table, "30px auto"), Item("width:20px;height:5px")));

    /// <summary>
    /// A container with an <c>aspect-ratio</c> gives it the height that comes of that, 120px here, or the one that a taller box
    /// beside the table makes of it. In a flex row, a percentage for the table is one of the 120px in both cases, also where
    /// the row is in another that does not stretch it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex", 5, "", "30 90")]
    [InlineData("display:flex", 200, "", "30 170")]
    [InlineData("display:flex", 200, "height:50%", "30 30")]
    [InlineData("display:grid;grid-template-columns:100px 20px", 5, "", "30 90")]
    [InlineData("display:grid;grid-template-columns:100px 20px", 200, "", "30 170")]
    [InlineData("display:grid;grid-template-columns:100px 20px", 200, "height:50%", "30 70")]
    public void The_Ratio_Of_Its_Container_Gives_It_A_Height(string container, int beside, string table, string heights)
    {
        int height = Math.Max(120, beside);
        string places = $"0,0 240x{height}({TableAt(0, heights)} 100,0 20x{beside})";
        var content = Item("width:240px;aspect-ratio:2;" + container, Table(table, "30px auto"), Item($"width:20px;height:{beside}px"));

        AssertPlaces(places, content);
        AssertPlaces($"0,0 800x{height}({places})", Item("display:flex", content));
    }

    /// <summary>Each line of a flex row that wraps, and each row of a grid, gives its height to the table in it.</summary>
    [Fact(Timeout = 600000)]
    public void Each_Line_Has_A_Height_Of_Its_Own()
    {
        Action<CssBox>[] tables = [Table("", "30px auto"), Table("", "auto auto")];

        AssertPlaces($"0,0 150x240({TableAt(0, "30 100")} {TableAt(130, "55 55")})",
            Item("display:flex;flex-wrap:wrap;width:150px;height:240px", tables));
        AssertPlaces($"0,0 800x200({TableAt(0, "30 50")} {TableAt(80, "60 60")})",
            Item("display:grid;grid-template-rows:80px 120px", tables));
    }

    /// <summary>
    /// Controls, which pass before and after: a column flexes a table with its rows, from what they need, and holds it to its
    /// limits after that. A 20px box is below the table here.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:140px", "flex-grow:1", "30 90")]
    [InlineData("height:140px", "flex:1", "30 90")]
    [InlineData("min-height:140px", "flex-grow:1", "30 90")]
    [InlineData("height:140px", "flex-basis:60px", "30 30")]
    [InlineData("height:140px", "flex-basis:50%", "30 40")]
    [InlineData("height:140px", "min-height:80px", "30 50")]
    [InlineData("height:140px", "flex-grow:1;max-height:80px", "30 50")]
    [InlineData("height:140px", "height:200px", "30 90")]
    [InlineData("height:140px", "height:200px;flex-shrink:0", "30 170")]
    [InlineData("height:30px", "", "30 10")]
    [InlineData("height:30px", "min-height:80px", "30 50")]
    public void Control_A_Column_Flexes_The_Rows(string column, string table, string heights)
    {
        int height = column == "height:30px" ? 30 : 140, end = heights.Split(' ').Sum(int.Parse);

        AssertPlaces($"0,0 800x{height}({TableAt(0, heights)} 0,{end} 20x20)",
            Item("display:flex;flex-direction:column;" + column, Table(table, "30px auto"), Item("width:20px;height:20px;flex-shrink:0")));
    }

    /// <summary>
    /// A positioned table is as tall as its rows between a <c>top</c> and a <c>bottom</c>, where any other box without a
    /// height is stretched to them. Its <c>auto</c> margins or its alignment take what it leaves, and more where it is
    /// taller. Only an <c>align-self: stretch</c> of its own has it stretch.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("top:0;bottom:0", 0, "30 10")]
    [InlineData("top:10px;bottom:20px", 10, "30 10")]
    [InlineData("top:10px;bottom:20px;margin:auto 0", 35, "30 10")]
    [InlineData("top:0;bottom:0;margin-top:auto", 80, "30 10")]
    [InlineData("top:0;bottom:90px;margin:auto 0", -5, "30 10")]
    [InlineData("top:0;bottom:0;align-self:center", 40, "30 10")]
    [InlineData("top:0;bottom:0;align-self:end", 80, "30 10")]
    [InlineData("top:0;bottom:0;margin:auto 0;align-self:end", 40, "30 10")]
    [InlineData("top:0;bottom:0;min-height:80px;margin:auto 0", 20, "30 50")]
    [InlineData("top:0;bottom:0;height:50%;margin:auto 0", 30, "30 30")]
    [InlineData("top:10px;bottom:20px;align-self:stretch", 10, "30 60")]
    [InlineData("top:10px;bottom:20px;align-self:stretch;margin:5px 0 15px", 15, "30 40")]
    [InlineData("top:0;bottom:0;align-self:stretch;max-height:80px", 0, "30 50")]
    [InlineData("top:0;bottom:90px;align-self:stretch", 0, "30 10")]
    [InlineData("top:0;align-self:stretch", 0, "30 10")]
    public void A_Positioned_Table_Is_As_Tall_As_Its_Rows(string insets, int top, string heights) =>
        AssertPlaces($"0,0 800x120({TableAt(top, heights)})",
            Item("position:relative;height:120px", Table("position:absolute;" + insets, "30px auto")));

    /// <summary>
    /// What is in a cell is aligned in the height that the cell gets, and what is positioned against it goes by that. In the
    /// second row, it moves with the row.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Containers))]
    public void What_Is_In_A_Cell_Goes_By_The_Height_That_It_Gets(string container, int beside)
    {
        Action<CssBox> Row(string alignment) =>
            Item("display:table-row", Item("display:table-cell;position:relative;vertical-align:" + alignment,
                Item("height:10px"), Item("position:absolute;bottom:0;width:5px;height:5px")));

        AssertPlaces($"0,0 800x120(0,0 100x120(0,0 100x60(0,25 100x10 0,55 5x5) 0,60 100x60(0,110 100x10 0,115 5x5)) 100,0 20x{beside})",
            Item(container, Item("display:table;width:100px", Row("middle"), Row("bottom")), Item($"width:20px;height:{beside}px")));
    }

    /// <summary>
    /// The height that a container gives is that of all of the table, and the rows get what its borders, its padding, the
    /// spacing and its captions leave.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Containers))]
    public void The_Rows_Get_What_Is_Not_Around_Them(string container, int beside)
    {
        Action<CssBox> box = Item($"width:20px;height:{beside}px"),
            row = Item("display:table-row", Item("display:table-cell;vertical-align:top;width:78px", Item("height:10px")));

        foreach (string sizing in (string[])["content-box", "border-box"])
        {
            AssertPlaces($"0,0 800x120(0,0 100x120(11,10 78x43(11,10 78x10) 11,57 78x43(11,57 78x10)) 100,0 20x{beside})",
                Item(container, Item($"display:table;box-sizing:{sizing};border:2px solid;padding:4px 5px 14px;border-spacing:4px", row, row), box));
        }

        // Its own height, and its limits, are those of its rows.
        foreach (var (limits, height) in new[] { ("", 103), ("max-height:80px", 80), ("height:60px", 60) })
        {
            AssertPlaces($"0,0 800x120(0,0 100x{height + 17}(0,0 100x12 0,12 100x{height}(0,12 100x10) 0,{height + 12} 100x5) 100,0 20x{beside})",
                Item(container, Item("display:table;width:100px;" + limits, Item("display:table-caption;height:12px"), row,
                    Item("display:table-caption;caption-side:bottom;height:5px")), box));
        }
    }

    /// <summary>
    /// The header of a table keeps its height above a body without rows, as in a table that waits for its data. The footer
    /// is at the end of the table.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Containers))]
    public void A_Body_Without_Rows_Takes_The_Height(string container, int beside)
    {
        Action<CssBox> Group(string kind, params Action<CssBox>[] rows) => Item($"display:table-{kind}-group", rows);
        var row = Item("display:table-row", Item("display:table-cell;vertical-align:top", Item("height:10px")));

        AssertPlaces($"0,0 800x120(0,0 100x120(0,0 100x10(0,0 100x10) 0,110 100x10(0,110 100x10)) 100,0 20x{beside})",
            Item(container, Item("display:table;width:100px", Group("header", row), Group("row"), Group("footer", row)),
                Item($"width:20px;height:{beside}px")));
    }

    /// <summary>
    /// A percentage of the height of a cell is <c>auto</c> unless the cell has a length for its height, or the table a height
    /// of its own, which that of the container is not. It is one of the height that the cell gets then.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Containers))]
    public void A_Percentage_In_A_Cell_Needs_A_Height_Of_Its_Own(string container, int beside)
    {
        foreach (var (cell, box, height) in new[]
        {
            ("", "height:50%", 40), ("", "height:100%;overflow:auto", 40), ("height:50%", "height:50%", 40),
            ("height:1px", "height:50%", 60), ("height:1px", "height:100%;overflow:auto", 120), ("height:1px", "min-height:75%", 90),
        })
        {
            AssertPlaces($"0,0 800x120(0,0 100x120(0,0 100x120(0,0 100x{height}(0,0 100x40))) 100,0 20x{beside})",
                Item(container, Item("display:table;width:100px", Item("display:table-row",
                    Item("display:table-cell;vertical-align:top;" + cell, Item(box, Item("height:40px"))))), Item($"width:20px;height:{beside}px")));
        }
    }

    /// <summary>
    /// A container that was taller or shorter in the last layout leaves nothing of that behind: the table and its rows are as
    /// tall as in a page that was never laid out before.
    /// </summary>
    [Theory(Timeout = 600000)]
    [MemberData(nameof(Containers))]
    public void Another_Height_Leaves_Nothing_Behind(string container, int beside)
    {
        foreach (string before in (string[])["300px", "15px"])
        {
            var page = new LayoutTestPage("800px");
            Item(container.Replace("120px", before), Table("", "30px auto"),
                Item($"width:20px;height:{(beside == 120 ? before : $"{beside}px")}"))(page.Block);
            page.Layout();

            var box = page.Block.Boxes[0];
            Style(box, container);
            Style(box.Boxes[1], $"height:{beside}px");
            page.Layout();

            Assert.Equal($"after {before}: 0,0 800x120({TableAt(0, "30 90")} 100,0 20x{beside})", $"after {before}: {PlacesOnThePage(page.Block)}");
        }
    }

    /// <summary>
    /// A table is laid out once more where its container finds the height only by that, and a cell where its row does. That
    /// does not double the work at every level of a nest: twice as many levels take four times the layouts at most, and not
    /// 64 times as many for six more.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex")]
    [InlineData("display:flex;flex-wrap:wrap")]
    [InlineData("display:flex;height:100%", "height:100%")]
    [InlineData("display:flex;min-height:100%", "height:1px")]
    [InlineData("display:flex;min-height:100%", "", "height:20px")]
    [InlineData("display:grid;grid-template-columns:400px 20px")]
    [InlineData("display:grid;grid-template-columns:400px 20px;height:100%", "height:100%")]
    [InlineData("display:grid;grid-template-columns:400px 20px;max-height:90%", "height:100%")]
    [InlineData("display:grid;grid-template:1fr / 400px 20px;min-height:100%", "height:50%", "height:50%")]
    [InlineData("display:grid;grid-template:200px / 400px 20px;height:100%", "height:300px")]
    [InlineData("display:grid;grid-template:200px / 400px 20px;height:50%", "", "height:100%")]
    public void A_Nest_Of_Tables_Is_Not_Doubled(string container, string table = "", string cell = "")
    {
        long six = Layouts(6), twelve = Layouts(12);
        Assert.True(twelve <= 4 * six && six <= 6 * 50, $"{six} layouts for 6 levels, {twelve} for 12");

        long Layouts(int depth)
        {
            var page = new LayoutTestPage("800px");
            Action<CssBox> content = Item("height:10px");

            for (int i = 1; i <= depth; i++)
            {
                content = Item(container,
                    Item("display:table;" + table, Item("display:table-row", Item("display:table-cell;vertical-align:top;" + cell, content),
                        Item("display:table-cell;vertical-align:top", Item($"width:20px;height:{5 + 10 * i}px")))),
                    Item($"width:20px;height:{10 + 10 * i}px"));
            }

            Item("height:1000px", content)(page.Block);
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
    }

    /// <summary>Asserts a table that is <paramref name="top"/> down in a container 120px tall, with rows as tall as <paramref name="heights"/>.</summary>
    private static void AssertTable(string container, int beside, string table, string rows, int top, string heights) =>
        AssertPlaces($"0,0 800x120({TableAt(top, heights)} 100,0 20x{beside})",
            Item(container, Table(table, rows), Item($"width:20px;height:{beside}px")));

    /// <summary>
    /// A table 100px wide, with a cell in each row that has the <c>height</c> of <paramref name="rows"/>, as <c>30px auto</c>,
    /// and 10px in it.
    /// </summary>
    private static Action<CssBox> Table(string style, string rows) =>
        Item("display:table;width:100px;" + style, [.. rows.Split(' ').Select(height =>
            Item("display:table-row", Item($"display:table-cell;vertical-align:top;height:{height}", Item("height:10px"))))]);

    /// <summary>Where such a table and what is in it are, for rows as tall as <paramref name="heights"/>, as <c>30 90</c>.</summary>
    private static string TableAt(int top, string heights)
    {
        double[] rows = [.. heights.Split(' ').Select(height => double.Parse(height, CultureInfo.InvariantCulture))];
        var cells = rows.Select((height, i) => (Top: Rounded(top + rows.Take(i).Sum()), Height: height));

        return $"0,{top} 100x{Rounded(rows.Sum())}("
            + $"{string.Join(' ', cells.Select(cell => $"0,{cell.Top} 100x{Rounded(cell.Height)}(0,{cell.Top} 100x10)"))})";
    }
}
