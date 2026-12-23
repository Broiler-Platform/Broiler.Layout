using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// With native zoom, a height is zoomed wherever layout reads it, and layout states the height it has given a box without
/// the zoom, so the box has it once.
/// </summary>
/// <remarks>
/// <para>
/// A block had the <c>zoom</c> in its <c>height</c>, and next to nothing else had it: not an inline-block, a flex or grid
/// container that shares its height out, a table, a limit of any box, or a height a percentage refers to. In a block with
/// <c>zoom: 2; height: 100px</c>, a box with <c>height: 50%</c> was 50px tall, where browsers make it 100px tall.
/// </para>
/// <para>
/// Each page is laid out twice, to the same heights. They are Chromium 159's.
/// </para>
/// </remarks>
public sealed class ZoomHeightTests
{
    private const string Column = "display:flex;flex-direction:column;";

    private static readonly Uri BaseUrl = new("file:///zoom-height.html");

    private readonly LayoutTestPage _page = new("1000px", scalesFont: true);

    /// <summary>
    /// Wherever a box is, its height and the limits of that are zoomed, in any unit, and each term of a calculation by itself.
    /// </summary>
    [Theory]
    [MemberData(nameof(PlacesAndHeights))]
    public void A_Box_Has_Its_Height_Zoomed(string place, string style, double expected)
    {
        var (container, own) = Places[place];
        var parent = Add(_page.Block, $"zoom:2;width:200px;{container}");

        if (place == "a positioned box in a grid")
            Add(parent, "height:5px");

        AssertHeights([expected], Add(parent, $"width:20px;{own}{style}"));
    }

    public static TheoryData<string, string, double> PlacesAndHeights
    {
        get
        {
            var data = new TheoryData<string, string, double>();

            foreach (string place in Places.Keys)
            {
                data.Add(place, "height:20px", 40);
                data.Add(place, "height:1.5rem", 48);
                data.Add(place, "height:calc(1em + 4px)", 40); // (16 + 4) × 2
                data.Add(place, "height:2em", 64);             // by the zoomed font, and so right before
                data.Add(place, "min-height:20px", 40);

                // The grid does not hold the height of a box positioned in it to its limits, zoomed or not.
                if (place == "a positioned box in a grid")
                    continue;

                data.Add(place, "height:5px;min-height:20px", 40);
                data.Add(place, "height:50px;max-height:20px", 40);
            }

            return data;
        }
    }

    private static readonly Dictionary<string, (string Container, string Style)> Places = new()
    {
        ["an inline-block"] = ("", "display:inline-block;"),
        ["a block"] = ("", ""),
        ["a float"] = ("", "float:left;"),
        ["a positioned box"] = ("position:relative", "position:absolute;"),
        ["a row"] = ("display:flex", ""),
        ["a column"] = (Column, ""),
        ["a grid"] = ("display:grid", ""),
        ["a positioned box in a grid"] = ("display:grid;position:relative", "position:absolute;"),
    };

    /// <summary>
    /// A percentage is one of the height around the box, 200px with the zoom of that, and has no zoom of its own. So is what
    /// the insets of a positioned box leave of that height, but for its limits.
    /// </summary>
    [Theory]
    [InlineData("height:100px", "height:50%", 100)]
    [InlineData("height:100px", "height:calc(50% + 10px)", 120)]
    [InlineData("height:100px", "min-height:50%", 100)]
    [InlineData("height:100px", "height:90px;max-height:50%", 100)]
    [InlineData("height:100px;padding-top:20px;box-sizing:border-box", "height:100%", 160)]
    [InlineData("height:100px", "display:inline-block;height:50%", 100)]
    [InlineData("height:100px", "display:inline-block;height:calc(50% + 10px)", 120)]
    [InlineData("height:100px", "display:inline-block;height:50%;zoom:2", 100)]
    [InlineData("height:100px;position:relative", "position:absolute;height:50%", 100)]
    [InlineData("height:100px;position:relative;display:inline-block", "position:absolute;height:50%", 100)]
    [InlineData("height:100px;position:relative", "position:absolute;top:10px;bottom:10px", 160)]
    [InlineData("height:100px;position:relative", "position:absolute;top:10px;bottom:10px;max-height:30px", 60)]
    [InlineData("height:100px;position:relative", "position:absolute;top:10px;bottom:10px;min-height:95px", 190)]
    public void A_Percentage_Refers_To_The_Zoomed_Height(string container, string style, double expected)
    {
        AssertHeights([expected], Add(Add(_page.Block, $"zoom:2;width:200px;{container}"), $"width:20px;{style}"));
    }

    /// <summary>The same of a height that is a percentage itself, or comes from insets and limits.</summary>
    [Theory]
    [InlineData("height:50%", 100, 50)]
    [InlineData("position:absolute;top:10px;bottom:10px;width:50px", 160, 80)]
    [InlineData("position:absolute;top:10px;bottom:10px;width:50px;max-height:30px", 60, 30)]
    [InlineData("position:absolute;top:10px;bottom:10px;width:50px;min-height:95px", 190, 95)]
    public void A_Percentage_Of_Such_A_Height_Has_The_Zoom_In_It_Once(string style, double expected, double half)
    {
        var outer = Add(Add(_page.Block, "zoom:2;height:100px;position:relative"), style);

        AssertHeights([expected, half], outer, Add(outer, "height:50%"));
    }

    /// <summary>
    /// The same for a box in a flex container, which is laid out before the inline-block around it has a height, and so by what
    /// that is specified as.
    /// </summary>
    [Fact]
    public void A_Percentage_Refers_To_The_Zoomed_Height_An_Inline_Block_Will_Have()
    {
        var inlineBlock = Add(_page.Block, "zoom:2;display:inline-block;position:relative;width:50px;height:100px");

        AssertHeights([100], Add(Add(inlineBlock, Column), "position:absolute;width:20px;height:50%"));
    }

    /// <summary>
    /// A block with vertical text is laid out turned, with its width as its height. A percentage width in it is one of that
    /// width with the zoom, 200px.
    /// </summary>
    [Fact]
    public void In_Vertical_Text_A_Percentage_Refers_To_The_Zoomed_Width()
    {
        var box = Add(Add(_page.Block, "zoom:2;width:100px;height:50px;position:relative;writing-mode:vertical-rl"), "position:absolute;width:50%;height:50%");

        AssertHeights([50], box);
        Assert.Equal(100, box.Size.Width, 1);
    }

    /// <summary>
    /// The items of a column share its zoomed height, or shrink to it. Of 200px, an item with <c>height: 20px</c> took 40px,
    /// and the one with <c>flex: 1</c> beside it 120px: the column gave it 60px of its 100px without the zoom, and the item
    /// zoomed that.
    /// </summary>
    [Theory]
    [InlineData("height:100px", new[] { "height:20px", "flex-grow:1" }, new double[] { 40, 160 })]
    [InlineData("height:100px", new[] { "height:20px", "flex-grow:1", "flex-grow:3" }, new double[] { 40, 40, 120 })]
    [InlineData("height:100px", new[] { "height:90px", "height:60px" }, new double[] { 120, 80 })]
    [InlineData("height:100px", new[] { "height:25%", "flex-grow:1" }, new double[] { 50, 150 })]
    [InlineData("height:50px;min-height:100px", new[] { "height:20px", "flex-grow:1" }, new double[] { 40, 160 })]
    [InlineData("height:200px;max-height:100px", new[] { "height:20px", "flex-grow:1" }, new double[] { 40, 160 })]
    public void The_Items_Of_A_Column_Share_Its_Zoomed_Height(string column, string[] items, double[] expected)
    {
        var container = Add(_page.Block, $"zoom:2;{Column}{column}");

        AssertHeights(expected, [.. items.Select(item => Add(container, item))]);
    }

    /// <summary>
    /// An item is as tall as its column makes it, whatever lays it out, and what is in it goes by that height. The column states
    /// it as the item's own, without the zoom.
    /// </summary>
    [Theory]
    [InlineData("", "height:50%", 80)]
    [InlineData("", "display:inline-block;height:50%", 80)]
    [InlineData("display:flex", "width:20px", 160)]
    [InlineData(Column, "flex-grow:1", 160)]
    [InlineData("display:grid;grid-template-rows:1fr", "", 160)]
    [InlineData("position:relative", "position:absolute;top:0;bottom:0", 160)]
    public void What_Is_In_An_Item_Goes_By_Its_Height(string item, string content, double expected)
    {
        var column = Add(_page.Block, $"zoom:2;{Column}height:100px");
        Add(column, "height:20px");
        var box = Add(column, $"flex-grow:1;{item}");

        AssertHeights([160, expected], box, Add(box, content));
        Assert.Equal(CssConstants.Auto, box.Height);
    }

    /// <summary>A table as an item is as tall as its column makes it, and its cell with it.</summary>
    [Fact]
    public void A_Table_As_An_Item_Has_The_Zoom_In_Its_Height_Once()
    {
        var column = Add(_page.Block, $"zoom:2;{Column}height:100px");
        Add(column, "height:20px");
        var table = Add(column, "display:table;flex-grow:1");
        var cell = Add(Add(table, "display:table-row"), "display:table-cell");

        AssertHeights([160, 160], table, cell);
    }

    /// <summary>A row stretches its items to its zoomed height, or its zoomed <c>min-height</c>.</summary>
    [Theory]
    [InlineData("height:100px")]
    [InlineData("min-height:100px")]
    public void The_Items_Of_A_Row_Are_Stretched_To_Its_Zoomed_Height(string row)
    {
        var container = Add(_page.Block, $"zoom:2;display:flex;{row}");
        var stretched = Add(container, "width:20px");
        var sized = Add(container, "width:20px;height:30px;align-self:flex-end");

        AssertHeights([200, 60], stretched, sized);
        Assert.Equal(140, sized.Location.Y - container.Location.Y, 1);
    }

    /// <summary>
    /// A column shares out the zoomed height its row stretches it to, and aligns its items in that, whether the row has it from the
    /// start or only from what is in it. The row states it as the column's own, without the zoom.
    /// </summary>
    [Theory]
    [MemberData(nameof(RowsAndColumns))]
    public void A_Column_Shares_The_Zoomed_Height_Its_Row_Gives_It(string row, string column)
    {
        var (style, first, second, expected) = Columns[column];
        var container = Add(_page.Block, $"zoom:2;display:flex;{row}");
        var box = Add(container, $"width:100px;{Column}{style}");
        CssBox[] items = [Add(box, first), Add(box, second)];

        if (row.Length == 0)
            Add(container, "width:10px;height:100px");

        for (int layout = 1; layout <= 2; layout++)
        {
            LayWithNativeZoom();
            Assert.Equal(expected, string.Join(' ', items.Select(item => $"{In(box, item).Y:0.#}+{In(box, item).Height:0.#}")));
            Assert.Equal(CssConstants.Auto, box.Height);
        }
    }

    public static TheoryData<string, string> RowsAndColumns
    {
        get
        {
            var data = new TheoryData<string, string>();

            foreach (string row in new[] { "height:100px", "min-height:100px", "height:100px;flex-wrap:wrap", "" })
            {
                foreach (string column in Columns.Keys)
                    data.Add(row, column);
            }

            return data;
        }
    }

    private static readonly Dictionary<string, (string Style, string First, string Second, string Expected)> Columns = new()
    {
        ["an item grows"] = ("", "height:20px", "flex-grow:1", "0+40 40+160"),
        ["a percentage"] = ("", "height:25%", "flex-grow:1", "0+50 50+150"),
        ["space between"] = ("justify-content:space-between", "height:10px", "height:10px", "0+20 180+20"),
        ["an auto margin"] = ("", "height:10px", "height:10px;margin-top:auto", "0+20 180+20"),
        ["a limit"] = ("max-height:50px", "height:10px", "flex-grow:1", "0+20 20+80"),
        ["edges"] = ("padding-top:5px;border-bottom-width:5px;border-bottom-style:solid", "height:20px", "flex-grow:1", "10+40 50+140"),
        ["edges in its height"] = ("padding-top:5px;border-bottom-width:5px;border-bottom-style:solid;box-sizing:border-box", "height:20px", "flex-grow:1", "10+40 50+140"),
    };

    /// <summary>The rows of a grid share its zoomed height, in fractions, in percentages, or for want of a size.</summary>
    [Theory]
    [InlineData("height:100px;grid-template-rows:1fr 3fr", 50, 150)]
    [InlineData("height:100px;grid-template-rows:25% 75%", 50, 150)]
    [InlineData("height:100px;grid-template-columns:1fr;grid-template-rows:1fr 1fr", 100, 100)]
    public void The_Rows_Of_A_Grid_Share_Its_Zoomed_Height(string grid, double first, double second)
    {
        var container = Add(_page.Block, $"zoom:2;display:grid;{grid}");

        AssertHeights([first, second], Add(container, ""), Add(container, ""));
    }

    /// <summary>
    /// As many rows of 2em, 64px, as it takes to fill a zoomed <c>min-height: 60px</c> are two, and the third item goes to the next
    /// column.
    /// </summary>
    [Fact]
    public void As_Many_Rows_Are_Repeated_As_Fill_The_Zoomed_Height()
    {
        var grid = Add(_page.Block, "zoom:2;display:grid;grid-template-rows:repeat(auto-fill,2em);grid-auto-flow:column;min-height:60px;width:200px");
        CssBox[] items = [Add(grid, ""), Add(grid, ""), Add(grid, "")];

        AssertHeights([64, 64, 64], items);
        Assert.Equal([0, 0, 200], items.Select(item => Math.Round(item.Location.X - grid.Location.X, 1)));
    }

    /// <summary>A flex container in a grid is laid out again at the height of its area, which is stated without the zoom.</summary>
    [Theory]
    [InlineData("display:flex", "width:20px")]
    [InlineData(Column, "flex-grow:1")]
    public void A_Flex_Container_In_A_Grid_Has_The_Zoom_In_Its_Height_Once(string item, string content)
    {
        var grid = Add(_page.Block, "zoom:2;display:grid;height:100px;grid-template-columns:1fr;grid-template-rows:1fr");
        var box = Add(grid, item);

        AssertHeights([200, 200], box, Add(box, content));
    }

    /// <summary>
    /// A box positioned in a grid has the zoom in its insets and its sizes. A percentage of either is one of the grid as it is.
    /// </summary>
    [Fact]
    public void A_Box_Positioned_In_A_Grid_Is_Zoomed()
    {
        var grid = Add(_page.Block, "zoom:2;display:grid;position:relative;width:200px;height:100px");
        Add(grid, "height:20px");
        var sized = Add(grid, "position:absolute;left:5px;top:10px;width:20px;height:30px");
        var stretched = Add(grid, "position:absolute;left:5px;right:15px;top:10px;bottom:20px");
        var percentages = Add(grid, "position:absolute;right:5px;bottom:10px;width:10%;height:10%");
        var nested = Add(Add(_page.Block, "zoom:2;height:100px"), "display:grid;position:relative;height:calc(50% + 10px)");
        Add(nested, "height:10px");
        var inPercentage = Add(nested, "position:absolute;top:0;bottom:0;width:10px");

        AssertHeights([60, 140, 20, 120], sized, stretched, percentages, inPercentage);
        Assert.Equal(new RectangleF(10, 20, 40, 60), In(grid, sized));
        Assert.Equal(new RectangleF(10, 20, 360, 140), In(grid, stretched));
        Assert.Equal(new RectangleF(350, 160, 40, 20), In(grid, percentages));
    }

    /// <summary>
    /// A box is positioned by the zoomed height its grid is going to have, before the grid has it. By 100px instead of 50px, the
    /// box was laid out again once the height was there, and that put it inside the padding, 5px from the side.
    /// </summary>
    [Fact]
    public void A_Box_Is_Positioned_By_The_Zoomed_Height_Its_Grid_Will_Have()
    {
        var parent = Add(Add(_page.Block, "zoom:0.5"), "display:grid");
        var grid = Add(parent, "display:grid;position:relative;height:100px;padding-left:10px");
        var box = Add(grid, "position:absolute;bottom:4px");
        Add(grid, "width:8px");

        for (int layout = 1; layout <= 2; layout++)
        {
            LayWithNativeZoom();
            Assert.Equal(new RectangleF(0, 48, 0, 0), In(grid, box));
        }
    }

    /// <summary>A table and its rows have the zoom in their heights, as its cells have.</summary>
    [Theory]
    [InlineData("height:50px", "", "", 100)]
    [InlineData("height:calc(1em + 4px)", "", "", 40)]
    [InlineData("min-height:50px", "", "", 100)]
    [InlineData("", "height:50px", "", 100)]
    [InlineData("", "", "height:50px", 100)]
    [InlineData("height:50px", "height:10px", "", 100)]
    public void A_Table_Has_Its_Height_Zoomed(string table, string row, string cell, double expected)
    {
        var tableBox = Add(_page.Block, $"zoom:2;display:table;width:20px;{table}");
        var cellBox = Add(Add(tableBox, $"display:table-row;{row}"), $"display:table-cell;{cell}");

        AssertHeights([expected, expected], tableBox, cellBox);
    }

    /// <summary>
    /// The document in a frame has the size of the frame, 200 × 100 here, and what is in it goes by that. Layout states it as the
    /// size of the document's box, and stated with the zoom in it, the document was 400px wide.
    /// </summary>
    [Theory]
    [InlineData("zoom:2", "")]
    [InlineData("", "zoom:2")]
    public void The_Document_In_A_Frame_Has_The_Size_Of_The_Frame(string block, string frame)
    {
        var frameBox = new CssBox(Add(_page.Block, block), new HtmlTag("iframe", false, null), BaseUrl) { Display = CssConstants.Block };
        LayoutTestPage.Style(frameBox, $"width:100px;height:50px;{frame}");
        var document = new CssBox(frameBox, new HtmlTag("div", false, null), BaseUrl) { Display = CssConstants.None, IsNestedBrowsingContextRoot = true };
        var content = Add(document, "height:50%");

        AssertHeights([100, 50], frameBox, content);
        Assert.Equal([200, 200], new[] { frameBox, content }.Select(box => Math.Round(box.Size.Width, 1)));
    }

    /// <summary>Without native zoom, which is the default, <c>zoom</c> has no part in any height.</summary>
    [Fact]
    public void Control_Nothing_Is_Zoomed_Without_Native_Zoom()
    {
        var column = Add(_page.Block, $"zoom:2;{Column}height:100px");
        var first = Add(column, "zoom:2;height:20px");
        var second = Add(column, "zoom:2;flex-grow:1");
        var half = Add(second, "height:50%;min-height:10px");
        var table = Add(_page.Block, "zoom:2;display:table;height:50px");
        var cell = Add(Add(table, "display:table-row"), "display:table-cell");
        var inlineBlock = Add(_page.Block, "zoom:2;display:inline-block;height:20px");

        _page.Layout();

        Assert.Equal([20, 80, 40, 50, 50, 20], Heights(first, second, half, table, cell, inlineBlock));
    }

    /// <summary>A block, unless <paramref name="style"/> says otherwise, after what its parent holds.</summary>
    private static CssBox Add(CssBox parent, string style)
    {
        var box = LayoutTestPage.Styled(parent, style);

        if (box.Display == "table")
            box.BorderSpacing = "0";

        return box;
    }

    /// <summary>Lays the page out twice, and each time compares the heights of <paramref name="boxes"/>.</summary>
    private void AssertHeights(double[] expected, params CssBox[] boxes)
    {
        for (int layout = 1; layout <= 2; layout++)
        {
            LayWithNativeZoom();
            Assert.Equal(expected, Heights(boxes));
        }
    }

    private void LayWithNativeZoom()
    {
        bool previous = NativeZoom.Enabled;
        NativeZoom.Enabled = true;
        try { _page.Layout(); }
        finally { NativeZoom.Enabled = previous; }
    }

    private static double[] Heights(params CssBox[] boxes) => [.. boxes.Select(box => Math.Round(box.ActualBottom - box.Location.Y, 1))];

    /// <summary>Where <paramref name="box"/> is in <paramref name="container"/>.</summary>
    private static RectangleF In(CssBox container, CssBox box) => new(
        box.Location.X - container.Location.X, box.Location.Y - container.Location.Y,
        box.Size.Width, (float)(box.ActualBottom - box.Location.Y));
}
