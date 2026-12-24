using static Broiler.Layout.Tests.TableTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The <c>height</c> of a table is the least it is tall (CSS 2.1 §17.5.3), held to its <c>min-height</c> and
/// <c>max-height</c>: it is as tall as its rows, if they need more.
/// </summary>
/// <remarks>
/// <para>
/// It was exactly as tall as that, whatever its rows needed: in a table with <c>height: 20px</c>, a cell as tall as its 60px
/// block was drawn over what came after the table.
/// </para>
/// <para>
/// All sizes are those of Chromium 159. The heights are given as <see cref="Heights"/> has them, that of the table before
/// that of its cell, which has a 60px block in it.
/// </para>
/// </remarks>
public sealed class TableHeightTests
{
    /// <summary>A table with a height or limits, plain, and with 10px of padding and a 1px border around its cell.</summary>
    [Theory]
    [InlineData("height:20px", "60: 60", "82: 60")]
    [InlineData("height:0", "60: 60", "82: 60")]
    [InlineData("max-height:20px", "60: 60", "82: 60")]
    [InlineData("height:20px;max-height:40px", "60: 60", "82: 60")]
    [InlineData("height:100px;max-height:20px", "60: 60", "82: 60")]
    [InlineData("height:100px;max-height:80px", "80: 80", "102: 80")]
    [InlineData("height:20px;min-height:100px", "100: 100", "122: 100")]
    [InlineData("height:max-content", "60: 60", "82: 60")]
    [InlineData("height:50%", "60: 60", "82: 60")]
    // As tall as they were. With padding, the cell was 78px and 98px tall in these, and did not fill the table.
    [InlineData("height:100px", "100: 100", "122: 100")]
    [InlineData("min-height:100px", "100: 100", "122: 100")]
    [InlineData("min-height:20px", "60: 60", "82: 60")]
    [InlineData("max-height:100px", "60: 60", "82: 60")]
    public void A_Table_Is_As_Tall_As_Its_Rows_Need(string style, string plain, string padded)
    {
        string row = Row(Cell("", Block(60)));

        Assert.Equal((plain, padded), (Heights(TableOf(style, row)), Heights(TableOf("padding:10px;border:1px solid;" + style, row))));
    }

    /// <summary>
    /// The height is the border box's with <c>box-sizing: border-box</c>, and has the spacing around the cells in it. A
    /// caption is not in it: with one of 16px, a table with <c>height: 100px</c> is 116px tall, and was 100px.
    /// </summary>
    [Theory]
    [InlineData("height:20px;padding:10px;box-sizing:border-box", "", "80: 60")]
    [InlineData("height:100px;padding:10px;box-sizing:border-box", "", "100: 80")]
    [InlineData("min-height:100px;padding:10px;box-sizing:border-box", "", "100: 80")]
    [InlineData("height:20px;border-spacing:5px", "", "70: 60")]
    [InlineData("height:100px;border-spacing:5px", "", "100: 90")]
    [InlineData("min-height:100px;border-spacing:5px", "", "100: 90")]
    [InlineData("height:20px", "table-caption", "76: 60")]
    [InlineData("height:100px", "table-caption", "116: 100")]
    [InlineData("height:100px;max-height:80px", "table-caption", "96: 80")]
    [InlineData("height:100px", "table-caption;caption-side:bottom", "116: 100")]
    public void Padding_Spacing_And_Captions(string style, string caption, string heights)
    {
        string captionBox = caption.Length > 0 ? $"<div style='display:{caption}'>x</div>" : "";

        Assert.Equal(heights, Heights(TableOf(style, captionBox, Row(Cell("", Block(60))))));
    }

    /// <summary>A table without rows is as tall as its height, below its caption.</summary>
    [Theory]
    [InlineData("height:20px", "", 20)]
    [InlineData("height:20px", "<div style='display:table-caption'>x</div>", 36)]
    [InlineData("", "<div style='display:table-caption'>x</div>", 16)]
    public void A_Table_Without_Rows(string style, string content, double height)
    {
        var page = new TableTestPage(TableOf(style, content));

        Assert.Equal((height, height), (page.Table.Size.Height, page.Next.Location.Y - page.Table.Location.Y));
    }

    /// <summary>
    /// It is so wherever the table is: floated, positioned, on a line and in a flex container or a grid, which place it, and
    /// what is around it, by that height.
    /// </summary>
    [Theory]
    [InlineData("height:20px", 60)]
    [InlineData("max-height:20px", 60)]
    [InlineData("height:100px;max-height:80px", 80)]
    [InlineData("height:100px", 100)]
    public void It_Is_So_Wherever_The_Table_Is(string style, double height)
    {
        string Table(string placement) => $"<div style='display:table;width:200px;{style};{placement}'>{Row(Cell("", Block(60)))}</div>";

        string[] around =
        [
            "<div style='line-height:0'>" + Table("display:inline-table;vertical-align:top") + "</div>",
            "<div style='display:flex'>" + Table("") + "</div>",
            "<div style='display:flex;align-items:flex-start'>" + Table("") + "</div>",
            "<div style='display:flex;flex-direction:column'>" + Table("") + "</div>",
            "<div style='display:grid;align-items:start'>" + Table("") + "</div>",
            "<div>" + Table("float:left") + "<div style='clear:left'></div></div>",
            "<div style='position:relative;height:300px'>" + Table("position:absolute;top:0") + "</div>",
            "<div style='position:relative;height:300px'>" + Table("position:absolute;bottom:0") + "</div>",
        ];

        foreach (string markup in around)
        {
            var page = new TableTestPage(markup);
            double bottom = markup.Contains("bottom:0") ? 300 : height;

            Assert.Equal((markup, height, height), (markup, page.Table.Size.Height, page.Cells[0].Size.Height));
            Assert.Equal(bottom, page.Table.ActualBottom, 1);
            Assert.Equal(markup.Contains("absolute") ? 300 : height, page.Next.Location.Y, 1);
        }
    }

    /// <summary>A percentage is one of a height that is known, and the least height as a length is.</summary>
    [Theory]
    [InlineData(100, "height:50%", "60: 60")]
    [InlineData(200, "height:50%", "100: 100")]
    [InlineData(100, "max-height:50%", "60: 60")]
    [InlineData(200, "min-height:50%", "100: 100")]
    public void A_Percentage_Is_The_Least_Height_Too(int block, string style, string heights)
    {
        var page = new TableTestPage($"<div style='height:{block}px'>{TableOf(style, Row(Cell("", Block(60))))}</div>");

        Assert.Equal(heights, $"{LayoutTestPage.Rounded(page.Table.Size.Height)}: {LayoutTestPage.Rounded(page.Cells[0].Size.Height)}");
    }

    /// <summary>
    /// An <c>aspect-ratio</c> gives a table without a height one, by the width that it has, and the rows share that out. The
    /// table was as tall as that, and its rows were not. The ratio is that of the width inside of its borders and its padding
    /// to the height with them, whatever its <c>box-sizing</c>.
    /// </summary>
    [Theory]
    [InlineData("width:90px;aspect-ratio:1", "90: 90")]
    [InlineData("width:90px;aspect-ratio:3", "60: 60")]
    [InlineData("width:20%;aspect-ratio:1 / 2", "200: 200")]
    [InlineData("width:90px;aspect-ratio:1;max-height:70px", "70: 70")]
    [InlineData("width:90px;aspect-ratio:3;min-height:80px", "80: 80")]
    [InlineData("width:90px;height:70px;aspect-ratio:1", "70: 70")]
    [InlineData("width:90px;height:50%;aspect-ratio:1", "90: 90")]
    [InlineData("width:100px;padding:10px;box-sizing:border-box;aspect-ratio:1 / 2", "160: 140")]
    [InlineData("position:absolute;width:90px;aspect-ratio:1", "90: 90")]
    [InlineData("float:left;width:90px;aspect-ratio:1", "90: 90")]
    public void A_Ratio_Gives_It_A_Height(string style, string heights)
    {
        foreach (int layouts in (int[])[1, 2])
        {
            var page = new TableTestPage(TableOf(style, Row(Cell("", Block(60)))), layouts);

            Assert.Equal((layouts, heights),
                (layouts, $"{LayoutTestPage.Rounded(page.Table.Size.Height)}: {LayoutTestPage.Rounded(page.Cells[0].Size.Height)}"));
        }
    }

    private static string Heights(string table) => new TableTestPage(table).Heights();
}
