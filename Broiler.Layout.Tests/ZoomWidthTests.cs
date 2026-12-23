using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// With native zoom, a table, its columns and its cells, and a box as wide as its content have the <c>zoom</c> in their
/// widths, once.
/// </summary>
/// <remarks>
/// <para>
/// The table layout and the measurement of a box by its content took widths without it: with <c>zoom: 2</c> on the
/// table, <c>td { width: 20px }</c> made a column 20px wide, and an inline-block with <c>zoom: 2</c> around a block with
/// <c>width: 20px</c> was 20px wide itself, where browsers make both 40px wide.
/// </para>
/// <para>
/// Each page has a block 1000px wide, a font of 16px and no border spacing, and is laid out twice, to the same widths.
/// They are Chromium's.
/// </para>
/// </remarks>
public sealed class ZoomWidthTests
{
    private static readonly Uri BaseUrl = new("file:///zoom-width.html");

    private readonly LayoutTestPage _page = new("1000px", scalesFont: true);

    /// <summary>The width of a cell is zoomed in any unit, and each term of a calculation by itself.</summary>
    [Theory]
    [MemberData(nameof(Lengths))]
    public void A_Cell_Has_Its_Width_Zoomed(string width, double expected)
    {
        var table = Add(_page.Block, "table", "zoom:2");
        var cell = Cell(Row(table), $"width:{width}");

        AssertWidths([expected, expected], table, cell);
    }

    /// <summary>The same in the fixed table layout, which leaves the rest of the table to the cell beside it.</summary>
    [Theory]
    [MemberData(nameof(Lengths))]
    public void A_Cell_Of_A_Fixed_Table_Has_Its_Width_Zoomed(string width, double expected)
    {
        var table = Add(_page.Block, "table", "zoom:2;table-layout:fixed;width:100px");
        var row = Row(table);
        var cell = Cell(row, $"width:{width}");
        var rest = Cell(row);

        AssertWidths([200, expected, 200 - expected], table, cell, rest);
    }

    public static TheoryData<string, double> Lengths => new()
    {
        { "20px", 40 },
        { "15pt", 40 },
        { "1.5rem", 48 },
        { "calc(1em + 4px)", 40 }, // (16 + 4) × 2
        { "max(1em, 30px)", 60 },  // 30 × 2, not the 32px of the zoomed font
        { "2em", 64 },             // by the zoomed font, and so right before
    };

    /// <summary>
    /// A calculated width that is the first length of a cell to be resolved, and so to need its font, zooms the font once.
    /// </summary>
    [Fact]
    public void A_Calculated_Width_Resolved_First_Zooms_The_Font_Once()
    {
        var cell = Cell(Row(Add(_page.Block, "table", "zoom:2")), "font-size:16px");

        Assert.Equal(40, WithNativeZoom(() => cell.ParseUsedWidth("calc(1em + 4px)", 0)), 3);
        Assert.Equal(32, WithNativeZoom(cell.GetEmHeight), 3);
    }

    /// <summary>A cell has its own zoom in its width, and that of everything it is in.</summary>
    [Theory]
    [InlineData("", "", "", "zoom:2", 40)]
    [InlineData("", "", "zoom:2", "", 40)]
    [InlineData("zoom:2", "", "", "", 40)]
    [InlineData("zoom:3", "zoom:200%", "", "zoom:0.5", 60)]
    public void A_Cell_Has_Each_Zoom_In_Its_Width(string block, string table, string row, string cell, double expected)
    {
        var outer = Add(_page.Block, "block", block);
        var box = Cell(Row(Add(outer, "table", table), row), $"width:20px;{cell}");

        AssertWidths([expected], box);
    }

    /// <summary>
    /// The width of a column element is zoomed, and so is that of a column group, which its columns without one take.
    /// </summary>
    [Theory]
    [InlineData("zoom:2", "", "width:20px", 40)]
    [InlineData("zoom:2", "width:20px", "", 40)]
    [InlineData("", "zoom:2", "width:20px", 40)]
    [InlineData("", "", "width:20px;zoom:2", 40)]
    [InlineData("zoom:2", "", "width:calc(1em + 4px)", 40)]
    [InlineData("zoom:1.5", "zoom:2", "width:20px;zoom:2", 120)]
    public void A_Column_Element_Has_Its_Width_Zoomed(string table, string group, string column, double expected)
    {
        var tableBox = Add(_page.Block, "table", table);
        Add(Add(tableBox, "table-column-group", group), "table-column", column);
        var cell = Cell(Row(tableBox));

        AssertWidths([expected, expected], tableBox, cell);
    }

    /// <summary>
    /// A table's <c>width</c> and <c>max-width</c> are zoomed, but not percentages, which are of the block around it. With
    /// <c>width: 50px</c>, the table was 100px wide around a cell of 50px, and with <c>max-width: 50px</c> both were 50px wide.
    /// </summary>
    [Theory]
    [InlineData("width:50px", 100)]
    [InlineData("width:100%;max-width:50px", 100)]
    [InlineData("width:50px;max-width:40px", 80)]
    [InlineData("width:calc(1em + 4px)", 40)]
    [InlineData("width:100%;max-width:calc(1em + 4px)", 40)]
    [InlineData("width:30%", 300)]
    [InlineData("width:100%;max-width:30%", 300)]
    [InlineData("width:calc(30% + 10px)", 320)]
    [InlineData("width:stretch;margin-left:10px", 980)]
    public void A_Table_Has_Its_Width_Zoomed(string style, double expected)
    {
        var table = Add(_page.Block, "table", $"zoom:2;{style}");
        var cell = Cell(Row(table));

        AssertWidths([expected, expected], table, cell);
    }

    /// <summary>
    /// A cell with <c>width: 25%</c> takes a quarter of a table with <c>width: 100px</c>, which has the table's zoom in it
    /// already. A zoom of the cell's own does not change that.
    /// </summary>
    [Theory]
    [InlineData("auto", "zoom:2", "", 50, 150)]
    [InlineData("auto", "", "zoom:2", 25, 75)]
    [InlineData("auto", "zoom:3", "zoom:2", 75, 225)]
    [InlineData("fixed", "zoom:2", "", 50, 150)]
    [InlineData("fixed", "", "zoom:2", 25, 75)]
    [InlineData("fixed", "zoom:3", "zoom:2", 75, 225)]
    public void A_Percentage_Of_The_Table_Is_Not_Zoomed_Again(
        string layout, string table, string cell, double expected, double expectedRest)
    {
        var tableBox = Add(_page.Block, "table", $"table-layout:{layout};width:100px;{table}");
        var row = Row(tableBox);
        var box = Cell(row, $"width:25%;{cell}");
        var rest = Cell(row);

        AssertWidths([expected, expectedRest], box, rest);
    }

    /// <summary>A cell spanning two columns gives them its zoomed width. They were 30px wide each.</summary>
    [Fact]
    public void A_Spanning_Cell_Has_Its_Width_Zoomed()
    {
        var table = Add(_page.Block, "table", "zoom:2");
        var spanning = Cell(Row(table), "width:60px", span: 2);
        var row = Row(table);
        var first = Cell(row);
        var second = Cell(row);

        AssertWidths([120, 60, 60], spanning, first, second);
    }

    /// <summary>
    /// A caption is as wide as its table with <c>width: 100px</c>, whichever of them is zoomed. Layout states that width as
    /// the caption's own, and the caption zooms it once more: with a zoom of its own, it was 200px wide.
    /// </summary>
    [Theory]
    [InlineData("zoom:2", "", 200)]
    [InlineData("", "zoom:2", 100)]
    [InlineData("zoom:2", "zoom:1.5", 200)]
    [InlineData("zoom:2", "zoom:1.5;caption-side:bottom", 200)]
    public void A_Caption_Is_As_Wide_As_Its_Table(string table, string caption, double expected)
    {
        var tableBox = Add(_page.Block, "table", $"width:100px;{table}");
        var captionBox = Add(tableBox, "table-caption", caption);
        var content = Add(captionBox, "block", "height:10px");
        var cell = Cell(Row(tableBox));

        AssertWidths([expected, expected, expected, expected], tableBox, captionBox, content, cell);
        Assert.Equal(CssConstants.Auto, captionBox.Width);
    }

    /// <summary>A caption with <c>width: 60px</c> makes its table as wide as that, zoomed. The table was 60px wide.</summary>
    [Fact]
    public void A_Table_Is_As_Wide_As_The_Width_Of_Its_Caption()
    {
        var table = Add(_page.Block, "table", "zoom:2");
        var caption = Add(table, "table-caption", "width:60px");
        var cell = Cell(Row(table));

        AssertWidths([120, 120, 120], table, caption, cell);
    }

    /// <summary>
    /// A zoomed box as wide as its content is 40px wide around a width of 20px, whatever box has that width and however
    /// deep it is. It was 20px wide, unless that was the <c>min-width</c> of an inline-block, or the width of a child of a
    /// float, of a positioned box or of one with <c>width: max-content</c>.
    /// </summary>
    [Theory]
    [MemberData(nameof(BoxesAndTheirContents))]
    public void A_Box_As_Wide_As_Its_Content_Has_The_Zoom_In_It(string box, string content)
    {
        var outer = box == "a cell"
            ? Cell(Row(Add(_page.Block, "table", "zoom:2")))
            : Add(_page.Block, "block", $"zoom:2;{box}");

        switch (content)
        {
            case "a block":
                Add(outer, "block", "width:20px");
                break;
            case "a calculation":
                Add(outer, "block", "width:calc(1em + 4px)");
                break;
            case "a block in a block":
                Add(Add(outer, "block"), "block", "width:20px");
                break;
            case "a float in a block":
                Add(Add(outer, "block"), "block", "float:left;width:20px;height:10px");
                break;
            case "an inline-block":
                Add(outer, "inline-block", "width:20px");
                break;
            case "an inline-block with a min-width":
                Add(outer, "inline-block", "min-width:20px");
                break;
            case "an inline table with a min-width":
                Cell(Row(Add(outer, "inline-table", "min-width:20px")));
                break;
            case "a table":
                Add(outer, "table", "width:20px");
                break;
            case "a cell":
                Cell(Row(Add(outer, "table")), "width:20px");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(content), content, null);
        }

        AssertWidths([40], outer);
    }

    public static TheoryData<string, string> BoxesAndTheirContents
    {
        get
        {
            var data = new TheoryData<string, string>();

            foreach (string box in new[] { "display:inline-block", "float:left", "position:absolute", "width:max-content", "a cell" })
            {
                foreach (string content in new[]
                {
                    "a block", "a calculation", "a block in a block", "a float in a block", "an inline-block",
                    "an inline-block with a min-width", "an inline table with a min-width", "a table", "a cell",
                })
                {
                    data.Add(box, content);
                }
            }

            return data;
        }
    }

    /// <summary>
    /// An inline-block, which the box around it is measured by, is laid out at the same width: its own and its limits are
    /// zoomed, and a percentage is not. All but the last were 20px wide.
    /// </summary>
    [Theory]
    [InlineData("width:20px", 40)]
    [InlineData("min-width:20px", 40)]
    [InlineData("width:10px;min-width:20px", 40)]
    [InlineData("width:50px;max-width:20px", 40)]
    [InlineData("width:calc(1em + 4px)", 40)]
    [InlineData("width:10%", 100)]
    public void An_Inline_Block_Has_Its_Width_Zoomed(string style, double expected)
    {
        var box = Add(_page.Block, "inline-block", $"zoom:2;{style}");

        AssertWidths([expected], box);
    }

    /// <summary>
    /// Of two inline tables 160px wide with their zoom, in a block of 250px, the second goes on a line of its own. It was
    /// put beside the first, as they would fit without the zoom.
    /// </summary>
    [Theory]
    [InlineData("width:80px")]
    [InlineData("width:100%;max-width:80px")]
    public void An_Inline_Table_Takes_Its_Zoomed_Width_On_A_Line(string style)
    {
        var block = Add(_page.Block, "block", "width:250px");
        var first = Add(block, "inline-table", $"zoom:2;{style}");
        Cell(Row(first), "height:10px");
        var second = Add(block, "inline-table", $"zoom:2;{style}");
        Cell(Row(second), "height:10px");

        AssertWidths([160, 160], first, second);
        Assert.Equal(first.Location.X, second.Location.X, 1);
        Assert.True(second.Location.Y >= first.Location.Y + 20);
    }

    /// <summary>
    /// A table in a zoomed flex or grid container 400px wide has the width that gives it, and so has its cell. Layout
    /// states that width as the table's own, which the table zooms, as a caption does.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "flex-grow:1", 400)]
    [InlineData("display:flex", "width:50px", 100)]
    [InlineData("display:flex", "width:100%", 400)]
    [InlineData("display:flex", "zoom:1.5;flex-grow:1", 400)]
    [InlineData("display:flex;flex-direction:column", "", 400)]
    [InlineData("display:flex;flex-direction:column", "width:50px", 100)]
    [InlineData("display:grid", "", 400)]
    [InlineData("display:grid", "width:50px", 100)]
    [InlineData("display:grid", "zoom:1.5", 400)]
    public void A_Table_As_An_Item_Has_The_Zoom_In_Its_Width_Once(string container, string style, double expected)
    {
        var table = Add(Add(_page.Block, "block", $"zoom:2;width:200px;{container}"), "table", style);
        string? width = table.Width;
        var cell = Cell(Row(table));

        AssertWidths([expected, expected], table, cell);
        Assert.Equal(width, table.Width);
    }

    /// <summary>
    /// Two tables that take a line each of a wrapping column share its 400px. Each was 400px wide, around a cell of 200px.
    /// </summary>
    [Fact]
    public void Tables_On_The_Lines_Of_A_Column_Have_The_Zoom_In_Their_Width_Once()
    {
        var column = Add(_page.Block, "block", "zoom:2;width:200px;height:20px;display:flex;flex-direction:column;flex-wrap:wrap");
        var first = Add(column, "table");
        var firstCell = Cell(Row(first), "height:15px");
        var second = Add(column, "table");
        var secondCell = Cell(Row(second), "height:15px");

        AssertWidths([200, 200, 200, 200], first, firstCell, second, secondCell);
    }

    /// <summary>
    /// A block in an item of such a container is as wide as the item. It was zoomed once more, and so 800px wide in an item
    /// of 400px, and in a column the item was, too.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "flex-grow:1", 400)]
    [InlineData("display:flex", "width:50px", 100)]
    [InlineData("display:flex;flex-direction:column", "", 400)]
    [InlineData("display:grid", "", 400)]
    public void The_Content_Of_An_Item_Is_As_Wide_As_The_Item(string container, string style, double expected)
    {
        var item = Add(Add(_page.Block, "block", $"zoom:2;width:200px;{container}"), "block", style);
        var content = Add(item, "block", "height:10px");

        AssertWidths([expected, expected], item, content);
    }

    /// <summary>
    /// An item of an auto width is as wide as the 20px block in it, zoomed, and an auto block in it is as wide as the item.
    /// In a column, an item that is not stretched keeps that width when its height changes.
    /// </summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("flex-direction:column;align-items:center;height:100px", "flex-grow:1")]
    public void An_Item_As_Wide_As_Its_Content_Has_The_Zoom_In_It_Once(string container, string style)
    {
        var item = Add(Add(_page.Block, "block", $"zoom:2;width:200px;display:flex;{container}"), "block", style);
        Add(item, "block", "width:20px;height:10px");
        var content = Add(item, "block", "height:10px");

        AssertWidths([40, 40], item, content);
    }

    /// <summary>
    /// An item of a column too short for it is laid out again to measure how tall its content is, and keeps its width of
    /// 200px. Each of these layouts zoomed it once more.
    /// </summary>
    [Fact]
    public void An_Item_Of_A_Column_Is_Measured_At_Its_Width()
    {
        var column = Add(_page.Block, "block", "zoom:2;width:100px;height:10px;display:flex;flex-direction:column");
        var item = Add(column, "block", "height:100px");
        var content = Add(item, "block", "height:20px");

        AssertWidths([200, 200], item, content);
    }

    /// <summary>Laid out in a narrower block, a zoomed table and its caption go by that one.</summary>
    [Fact]
    public void A_Layout_At_Another_Width_Starts_Afresh()
    {
        var table = Add(_page.Block, "table", "zoom:2;width:50%");
        var caption = Add(table, "table-caption");
        Add(caption, "block", "height:10px");
        var row = Row(table);
        var cell = Cell(row, "width:20px");
        var rest = Cell(row);

        AssertWidths([500, 500, 40, 460], table, caption, cell, rest);
        _page.Block.Width = "600px";
        AssertWidths([300, 300, 40, 260], table, caption, cell, rest);
    }

    /// <summary>
    /// The width of an <c>&lt;hr&gt;</c> is not zoomed when it is resolved, so the one layout states for it, to stretch it
    /// across a column of 400px, has the zoom in it.
    /// </summary>
    [Fact]
    public void Control_A_Rule_Is_Stretched_Across_A_Zoomed_Column()
    {
        var column = Add(_page.Block, "block", "zoom:2;width:200px;display:flex;flex-direction:column");
        var rule = new CssBoxHr(column, new HtmlTag("hr", true, null), BaseUrl) { Display = CssConstants.Block, Height = "3px" };

        AssertWidths([400], rule);
    }

    /// <summary>
    /// Nor is that of a replaced box: a <c>&lt;canvas&gt;</c> of 30 × 10 with <c>width: 50px</c> in a zoomed row is 100px
    /// wide and, by its ratio, 33.3px tall, and an image without a source is as wide.
    /// </summary>
    [Fact]
    public void Control_A_Replaced_Item_Is_As_Wide_As_The_Row_Makes_It()
    {
        var row = Add(_page.Block, "block", "zoom:2;width:200px;display:flex;align-items:flex-start");
        var canvas = Add(row, "block", "width:50px");
        canvas.IntrinsicReplacedSize = new SizeF(30, 10);
        var image = new CssBoxImage(row, new HtmlTag("img", true, null), BaseUrl) { Display = CssConstants.Block, Width = "50px" };

        AssertWidths([100, 100], canvas, image);
        Assert.Equal(33.3, canvas.ActualBottom - canvas.Location.Y, 1);
        Assert.Equal(100, image.Words[0].Width, 1);
    }

    /// <summary>
    /// A percentage height in a cell is one of the cell's height, 160px in a table with <c>height: 5em</c>. Layout states
    /// that height as the cell's own with the zoom in it, as such a percentage takes it without zooming it.
    /// </summary>
    [Theory]
    [InlineData("100%", 160)]
    [InlineData("50%", 80)]
    public void Control_A_Percentage_Height_In_A_Cell_Of_A_Zoomed_Table(string height, double expected)
    {
        var table = Add(_page.Block, "table", "zoom:2;width:40px;height:5em");
        var content = Add(Cell(Row(table)), "block", $"height:{height}");

        AssertWidths([80], table);
        Assert.Equal(expected, content.ActualBottom - content.Location.Y, 1);
    }

    /// <summary>Without native zoom, which is the default, <c>zoom</c> has no part in any width.</summary>
    [Fact]
    public void Control_Nothing_Is_Zoomed_Without_Native_Zoom()
    {
        var box = Add(_page.Block, "inline-block", "zoom:2");
        var table = Add(box, "table", "zoom:2");
        var caption = Add(table, "table-caption", "zoom:2");
        var cell = Cell(Row(table), "width:20px");
        var flex = Add(_page.Block, "block", "zoom:2;width:200px;display:flex");
        var item = Add(flex, "block", "flex-grow:1");
        var content = Add(item, "block", "height:10px");

        _page.Layout();

        Assert.Equal([20, 20, 20, 20, 200, 200], Widths(box, table, caption, cell, item, content));
    }

    /// <summary>A box of the given <c>display</c>, with the declarations of <paramref name="style"/>, after what its parent holds.</summary>
    private static CssBox Add(CssBox parent, string display, string style = "", Dictionary<string, string>? attributes = null)
    {
        var box = new CssBox(parent, new HtmlTag("div", false, attributes), BaseUrl) { Display = display };

        if (display is "table" or "inline-table")
            box.BorderSpacing = "0";

        foreach (string declaration in style.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int colon = declaration.IndexOf(':');
            CssUtils.SetPropertyValue(box, declaration[..colon], declaration[(colon + 1)..]);
        }

        return box;
    }

    private static CssBox Row(CssBox table, string style = "") => Add(table, "table-row", style);

    private static CssBox Cell(CssBox row, string style = "", int span = 1) =>
        Add(row, "table-cell", style, span == 1 ? null : new Dictionary<string, string> { ["colspan"] = $"{span}" });

    /// <summary>Lays the page out twice, and each time compares the widths of <paramref name="boxes"/>.</summary>
    private void AssertWidths(double[] expected, params CssBox[] boxes)
    {
        for (int layout = 1; layout <= 2; layout++)
        {
            WithNativeZoom(() => { _page.Layout(); return 0; });
            Assert.Equal(expected, Widths(boxes));
        }
    }

    private static double[] Widths(params CssBox[] boxes) => [.. boxes.Select(box => Math.Round(box.Size.Width, 1))];

    private static T WithNativeZoom<T>(Func<T> body)
    {
        bool previous = NativeZoom.Enabled;
        NativeZoom.Enabled = true;
        try { return body(); }
        finally { NativeZoom.Enabled = previous; }
    }
}
