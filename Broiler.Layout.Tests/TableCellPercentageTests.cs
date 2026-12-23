using Broiler.Layout.Diagnostics;
using static Broiler.Layout.Tests.TableTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// What in a table cell refers to its height is laid out for the height of the row, and does not make the row taller by what
/// it comes to (CSS Tables 3): the row gets its height from the content as it is without that.
/// </summary>
/// <remarks>
/// <para>
/// A percentage was one of the <c>height</c> of the cell, also where the row is taller. Browsers lay the cell out twice, and
/// so does the engine now, if there is anything in it that refers to its height: first with percentages as <c>auto</c>, and
/// then at the height that the row has got.
/// </para>
/// <para>
/// All sizes are those of Chromium 159. Boxes are given by where they are from the top of the table and how tall they are.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(TableCellPercentageTests))]
[CollectionDefinition(nameof(TableCellPercentageTests), DisableParallelization = true)]
public sealed class TableCellPercentageTests
{
    private const string Half = "<div style='height:50%'>x</div>";

    /// <summary>
    /// Half of a cell, after a block and alone, in a cell with a height and beside a taller one. It was half of the
    /// cell's <c>height</c>.
    /// </summary>
    [Theory]
    [InlineData("height:100px", 0, 0, "0+50", 100)]
    [InlineData("height:20px", 60, 0, "60+38", 76)]
    [InlineData("height:40px", 0, 100, "0+50", 100)]
    [InlineData("height:40px;padding:10px", 0, 100, "10+40", 100)]
    [InlineData("height:40px;padding:10px;box-sizing:border-box", 0, 100, "10+40", 100)]
    [InlineData("height:0", 0, 100, "0+50", 100)]
    [InlineData("height:0", 0, 0, "0+8", 16)]
    public void A_Percentage_Is_One_Of_The_Rows_Height(string cell, int before, int beside, string half, double row)
    {
        string content = (before > 0 ? Block(before) : "") + Half;
        var page = new TableTestPage(TableOf("", Row(Cell(cell, content), Cell("", Block(beside)))));

        Assert.Equal((half, row), (page.Place(page.Cells[0].Boxes.Last(box => box.HtmlTag != null)), page.Table.Size.Height));
    }

    /// <summary>
    /// It is, too, where the table has a height and the row makes the cell taller than its content, and is <c>auto</c> where
    /// neither the cell nor the table has one: not for the height of the row, of a cell beside it, or for a minimum.
    /// </summary>
    [Theory]
    [InlineData("height:100px", "", 0, "0+50")]
    [InlineData("height:100px", "", 160, "0+80")]
    [InlineData("height:20px", "", 100, "0+50")]
    [InlineData("height:100px", "height:50%", 0, "0+50")]
    [InlineData("", "", 100, "0+16")]
    [InlineData("min-height:100px", "", 0, "0+16")]
    [InlineData("", "min-height:100px", 0, "0+16")]
    [InlineData("", "height:50%", 100, "0+16")]
    public void It_Is_Auto_Without_A_Height_To_Refer_To(string table, string cell, int beside, string half)
    {
        var page = new TableTestPage(TableOf(table, Row(Cell(cell, Half), Cell("", Block(beside)))));

        Assert.Equal(half, page.Place(page.Content));
    }

    /// <summary>So it is with limits, and with how far <c>position: relative</c> moves a box, in a 40px cell of a 100px row.</summary>
    [Theory]
    [InlineData("min-height:100%", "0+100")]
    [InlineData("max-height:10%", "0+10")]
    [InlineData("position:relative;top:50%", "50+16")]
    [InlineData("height:calc(50% - 10px)", "0+40")]
    [InlineData("height:stretch", "0+100")]
    [InlineData("float:left;height:50%", "0+50")]
    [InlineData("display:inline-block;height:100%;vertical-align:top", "0+100")]
    [InlineData("display:table;height:100%", "0+100")]
    [InlineData("display:flex;height:100%", "0+100")]
    [InlineData("display:grid;height:100%", "0+100")]
    public void So_Is_Whatever_Else_Refers_To_It(string box, string place)
    {
        var page = new TableTestPage(TableOf("", Row(Cell("height:40px", $"<div style='{box}'>x</div>"), Cell("", Block(100)))));

        Assert.Equal(place, page.Place(page.Content));
    }

    /// <summary>
    /// A block that scrolls does not make the row taller by what is in it, 300px here, but takes the room it gets: with it
    /// counted, nothing would scroll. That goes for blocks, and where the height of the cell is known. The table was 300px
    /// tall for one in a table with a height, but for that <c>height</c>, which cut it off.
    /// </summary>
    [Theory]
    [InlineData("", "height:100px", "overflow:auto;height:100%", "100: 100", "0+100")]
    [InlineData("", "height:20px", "overflow:scroll;height:100%", "20: 20", "0+20")]
    [InlineData("height:100px", "", "overflow:auto;height:100%", "100: 100", "0+100")]
    [InlineData("", "height:100px", "overflow:auto;height:50%;padding:5px", "100: 100", "0+60")]
    [InlineData("", "height:20px", "overflow:auto;height:100%;min-height:30px", "30: 30", "0+30")]
    [InlineData("", "", "overflow:auto;height:100%", "300: 300", "0+300")]
    [InlineData("", "height:100px", "overflow:hidden;height:100%", "300: 300", "0+300")]
    [InlineData("", "height:100px", "overflow:auto;height:100%;float:left", "300: 300", "0+300")]
    [InlineData("", "height:100px", "overflow:auto;height:stretch", "300: 300", "0+300")]
    [InlineData("", "height:100px", "overflow:auto;max-height:50%", "300: 300", "0+150")]
    public void A_Block_That_Scrolls_Takes_The_Room_It_Gets(string table, string cell, string scroller, string heights, string place)
    {
        var page = new TableTestPage(TableOf(table, Row(Cell(cell, $"<div style='{scroller}'>{Block(300)}</div>"))));

        Assert.Equal((heights, place), (page.Heights(), page.Place(page.Content)));
    }

    /// <summary>
    /// A percentage for an image, 40px by 80px here, is one of the <c>height</c> of the cell, also where the row is taller.
    /// So it does not make the row as tall as the image is by nature. The limits of the cell, which do not hold the cell
    /// itself, hold that.
    /// </summary>
    [Theory]
    [InlineData("height:20px", "height:100%", 0, "20: 20 20", "10x20")]
    [InlineData("height:100px", "height:50%", 160, "160: 160 160", "25x50")]
    [InlineData("height:20px", "max-height:100%", 0, "20: 20 20", "10x20")]
    [InlineData("height:20px", "height:100%;display:block", 0, "20: 20 20", "10x20")]
    [InlineData("height:100px;max-height:40px", "height:100%", 0, "100: 100 100", "20x40")]
    [InlineData("height:20px;min-height:50px", "height:100%", 0, "50: 50 50", "25x50")]
    [InlineData("height:20px", "", 0, "80: 80 80", "40x80")]
    [InlineData("", "height:100%", 160, "160: 160 160", "40x80")]
    public void An_Image_Refers_To_The_Height_Of_The_Cell(string cell, string image, int beside, string heights, string size)
    {
        var page = new TableTestPage(TableOf("line-height:0", Row(
            Cell(cell, $"<img src='40x80' style='vertical-align:top;{image}'/>"), Cell("", Block(beside)))));
        var word = MarkupBoxes.WordsIn(page.Cells[0]).Single();

        Assert.Equal((heights, size), (page.Heights(), $"{LayoutTestPage.Rounded(word.Width)}x{LayoutTestPage.Rounded(word.Height)}"));
    }

    /// <summary>
    /// The lines of vertical text are as long as the <c>height</c> of the cell, and as long as the row is tall in the end,
    /// unless they cannot break. In a cell without a height, they are as long as its <c>max-height</c>, or as the view is
    /// high, 768px. They were as long as the cell is wide, and ran out of it. The text here, five words of 32px with a space
    /// of 8px between them, takes 192px on one line.
    /// </summary>
    [Theory]
    [InlineData("", "height:100px", 0, "100: 100 100", 100)]
    [InlineData("display:inline-block;vertical-align:top", "height:100px", 0, "100: 100 100", 100)]
    [InlineData("float:left", "height:100px", 0, "100: 100 100", 100)]
    [InlineData("", "height:40px", 100, "100: 100 100", 100)]
    [InlineData("", "height:20px", 0, "32: 32 32", 32)]
    [InlineData("height:50%", "height:100px", 0, "100: 100 100", 50)]
    [InlineData("max-height:50%", "height:100px", 0, "100: 100 100", 50)]
    [InlineData("padding:5px", "height:100px", 0, "100: 100 100", 100)]
    [InlineData("white-space:nowrap", "height:100px", 0, "192: 192 192", 192)]
    [InlineData("white-space:nowrap;display:inline-block;vertical-align:top", "height:100px", 0, "192: 192 192", 192)]
    [InlineData("white-space:nowrap;float:left", "height:100px", 0, "192: 192 192", 192)]
    [InlineData("", "", 0, "192: 192 192", 192)]
    [InlineData("", "", 100, "192: 192 192", 192)]
    [InlineData("height:50%", "", 0, "384: 384 384", 384)]
    [InlineData("", "max-height:40px", 0, "40: 40 40", 40)]
    [InlineData("display:inline-block;vertical-align:top", "max-height:40px", 0, "40: 40 40", 40)]
    [InlineData("", "height:20px;min-height:50px", 0, "50: 50 50", 50)]
    public void Vertical_Lines_Are_As_Long_As_The_Cell_Is_Tall(string box, string cell, int beside, string heights, double length)
    {
        var page = new TableTestPage(TableOf("", Row(
            Cell(cell, $"<div style='writing-mode:vertical-rl;{box}'>xxxx xxxx xxxx xxxx xxxx</div>"), Cell("", Block(beside)))));

        Assert.Equal((heights, length), (page.Heights(), page.Content.Size.Height));
    }

    /// <summary>
    /// What is positioned against the cell is placed by the height that it gets from its row, wherever it is in the cell. A
    /// box at the bottom of a cell beside a taller one stood where the content of the cell ends.
    /// </summary>
    [Theory]
    [InlineData("height:20px", 0, "bottom:0;height:10px", "50+10")]
    [InlineData("height:20px", 0, "top:0;bottom:0", "0+60")]
    [InlineData("height:20px", 0, "top:0;height:50%", "0+30")]
    [InlineData("height:80px", 0, "bottom:0;height:10px", "70+10")]
    [InlineData("height:20px", 100, "bottom:0;height:10px", "90+10")]
    [InlineData("", 100, "bottom:0;height:10px", "90+10")]
    [InlineData("", 100, "top:50%;height:10px", "50+10")]
    public void What_Is_Positioned_In_It_Goes_By_The_Rows_Height(string cell, int beside, string box, string place)
    {
        string positioned = $"<div style='position:absolute;left:0;width:10px;{box}'></div>";

        foreach (string content in (string[])[positioned + Block(60), Block(60) + positioned, $"<div>{positioned}{Block(60)}</div>"])
        {
            var page = new TableTestPage(TableOf("", Row(Cell("position:relative;" + cell, content), Cell("", Block(beside)))));
            var found = MarkupBoxes.InDocumentOrder(page.Cells[0]).Single(b => b.Position == "absolute");

            Assert.Equal((content, place), (content, page.Place(found)));
        }
    }

    /// <summary>A cell that is moved itself is laid out for the row's height where the row has it, and then moved once.</summary>
    [Fact]
    public void A_Cell_That_Is_Moved_Is_Moved_Once()
    {
        var page = new TableTestPage(TableOf("", Row(Cell("position:relative;top:5px;height:100px", Half), Cell("", Block(160)))));

        Assert.Equal(("5+160 0+160", "5+80", "5"), (page.Rows(), page.Place(page.Content), page.TextTop(page.Cells[0])));
    }

    /// <summary>
    /// A percentage in a table in a cell is laid out for good if the cell around it is not laid out again, and once more
    /// with that if it is. In the first of these, a table with a height does not make its cell taller.
    /// </summary>
    [Theory]
    [InlineData("height:20px", "", "0+16", "16+60", "16+60")]
    [InlineData("height:200px", "", "0+100", "100+60", "100+60")]
    [InlineData("", "height:20px", "0+38", "38+60", "38+60")]
    [InlineData("", "height:200px", "0+100", "100+60", "100+60")]
    public void Percentages_In_A_Nested_Table_Are_Laid_Out(string table, string cell, string half, string innerCell, string innerContent)
    {
        string inner = TableOf("width:100%", Row(Cell("height:60px", "<div style='height:100%'>x</div>")));
        var page = new TableTestPage(TableOf(table, Row(Cell(cell, Half + inner))));

        Assert.Equal((half, innerCell, innerContent),
            (page.Place(page.Content), page.Place(page.Cells[1]), page.Place(page.Cells[1].Boxes[0])));
    }

    /// <summary>
    /// Control, which passed without the second layout, too: that does not double the work at every level of a nest of tables
    /// with <c>height: 100%</c>, each in a cell with a height. Twice as many levels take four times the layouts at most, and
    /// not 4,096 times as many for twelve more.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:200px", "height:100%")]
    [InlineData("height:100%", "height:100%")]
    [InlineData("", "height:100%")]
    [InlineData("height:200px", "")]
    public void A_Nest_Of_Tables_Is_Not_Doubled(string cell, string table)
    {
        long twelve = Layouts(12), twentyFour = Layouts(24);
        Assert.True(twentyFour <= 4 * twelve && twelve <= 12 * 16, $"{twelve} layouts for 12 levels, {twentyFour} for 24");

        long Layouts(int depth)
        {
            string markup = "x";
            for (int i = 0; i < depth; i++)
                markup = TableOf("width:100%;" + table, Row(Cell(cell, markup)));

            LayoutWorkTrace.Enabled = true;

            try
            {
                LayoutWorkTrace.Reset();
                _ = new TableTestPage(markup);
                return LayoutWorkTrace.Counts()[LayoutWorkTrace.Counters.BoxesLaidOut];
            }
            finally
            {
                LayoutWorkTrace.Enabled = false;
                LayoutWorkTrace.Reset();
            }
        }
    }
}
