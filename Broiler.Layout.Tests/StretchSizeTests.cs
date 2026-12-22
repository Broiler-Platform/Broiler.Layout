using System.Drawing;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box with a <c>stretch</c> width or height, or <c>-webkit-fill-available</c>, its older name, fills its
/// containing block with its margins, whatever its <c>box-sizing</c> (CSS Sizing 3 §4.2). As a
/// <c>min-</c> or <c>max-</c> size, it holds a box to that.
/// </summary>
/// <remarks>
/// Layout knew neither name and read both as 0: such a box had no width or no height, and one with
/// <c>max-width: stretch</c> was gone from the page. Each box here is in a block 400px wide and 200px
/// tall, unless a test says otherwise, in a 1024×768px page. Every size and place is Chromium's.
/// </remarks>
public sealed class StretchSizeTests
{
    /// <summary>
    /// The width leaves out the margins, and of the containing block of an absolutely positioned box its
    /// insets, or, without any, what lies before it. An auto margin is nothing, and margins wider than the
    /// containing block leave the box its padding. A table and a grid item stretch as well, the item in its
    /// own column.
    /// </summary>
    [Theory]
    [InlineData("", "", 0, 400)]
    [InlineData("", "margin-left:10px;margin-right:20px;padding-left:5px", 10, 370)]
    [InlineData("", "margin-left:10px;margin-right:20px;padding-left:5px;box-sizing:border-box", 10, 370)]
    [InlineData("", "margin-left:10px;border-left-width:3px;border-left-style:solid", 10, 390)]
    [InlineData("", "margin-left:10%;margin-right:10%;padding-left:5%", 40, 320)]
    [InlineData("", "margin-left:auto;margin-right:auto", 0, 400)]
    [InlineData("", "max-width:300px;margin-left:auto;margin-right:auto", 50, 300)]
    [InlineData("direction:rtl", "margin-left:10px;margin-right:30px", 10, 360)]
    [InlineData("", "float:left;margin-left:20px;margin-right:20px", 20, 360)]
    [InlineData("", "float:right;margin-right:20px", 0, 380)]
    [InlineData("", "float:left;margin-left:-20px", -20, 420)]
    [InlineData("", "float:left;margin-left:250px;margin-right:250px;padding-left:5px", 250, 5)]
    [InlineData("", "float:left;margin-left:195px;margin-right:195px;padding-left:15px;box-sizing:border-box", 195, 15)]
    [InlineData("", "display:inline-block;margin-left:20px;margin-right:20px", 20, 360)]
    [InlineData("position:relative", "position:absolute;left:30px;margin-left:5px", 35, 365)]
    [InlineData("position:relative", "position:absolute;right:30px", 0, 370)]
    [InlineData("position:relative", "position:absolute;left:10%;right:20px", 40, 340)]
    [InlineData("position:relative;padding-left:10px", "position:absolute", 10, 400)]
    [InlineData("", "position:fixed;margin-left:10px", 10, 1014)]
    [InlineData("position:relative", "position:fixed;left:25%", 256, 768)]
    [InlineData("display:flex", "margin-left:20px", 20, 380)]
    [InlineData("display:flex;flex-direction:column;align-items:center", "margin-left:20px", 20, 380)]
    [InlineData("display:grid;grid-template-columns:150px 1fr;justify-items:start", "margin-left:10px", 10, 140)]
    [InlineData("", "display:table;margin-left:20px;padding-left:5px", 20, 380)]
    public void A_Box_Fills_The_Width_With_Its_Margins(string container, string style, float x, float width)
    {
        var box = Lay(container, "width:stretch;" + style);

        Assert.Equal(x, box.Location.X, 1);
        Assert.Equal(width, box.Size.Width, 1);
    }

    /// <summary>
    /// The height leaves out the margins too, but for a block's that no padding or border of its parent
    /// keeps from the parent's own (CSS2.1 §8.3.1): those are nothing, at each end for itself.
    /// </summary>
    [Theory]
    [InlineData("", "", 0, 200)]
    [InlineData("", "margin-top:10px;margin-bottom:20px;padding-top:5px", 10, 200)]
    [InlineData("padding-top:1px", "margin-top:10px;margin-bottom:20px", 11, 190)]
    [InlineData("padding-bottom:1px", "margin-top:10px;margin-bottom:20px", 10, 180)]
    [InlineData("overflow:hidden", "margin-top:10px;margin-bottom:20px", 10, 170)]
    [InlineData("overflow:hidden", "margin-top:10px;padding-top:5px;box-sizing:border-box", 10, 190)]
    [InlineData("overflow:hidden", "margin-top:10%", 40, 160)]
    [InlineData("overflow:hidden", "margin-top:auto", 0, 200)]
    [InlineData("", "float:left;margin-top:10px;margin-bottom:20px", 10, 170)]
    [InlineData("", "display:inline-block;margin-top:10px;margin-bottom:20px", 10, 170)]
    [InlineData("position:relative", "position:absolute;top:20px;margin-top:5px", 25, 175)]
    [InlineData("position:relative", "position:absolute;bottom:20px", 0, 180)]
    [InlineData("position:relative;padding-top:10px", "position:absolute", 10, 200)]
    [InlineData("", "position:fixed;top:0;margin-top:8px", 8, 760)]
    [InlineData("display:flex;align-items:flex-start", "margin-top:10px", 10, 190)]
    [InlineData("display:grid;grid-template-rows:100px 100px;align-items:start", "margin-top:10px", 10, 90)]
    [InlineData("", "display:table;padding-top:5px", 0, 200)]
    public void A_Box_Fills_The_Height_With_Its_Margins(string container, string style, float y, float height)
    {
        var box = Lay(container, "height:stretch;" + style);

        Assert.Equal(y, box.Location.Y, 1);
        Assert.Equal(height, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// After a 32px word on its line, a positioned box without insets begins there, and has the 368px and
    /// the 200px from there on.
    /// </summary>
    [Fact]
    public void A_Positioned_Box_On_A_Line_Fills_What_Is_After_It()
    {
        var page = Page("position:relative");
        Words(page.Block, "word");
        var box = Styled(page.Block, "display:inline;position:absolute;width:stretch;height:stretch");
        page.Layout();

        Assert.Equal(32, box.Location.X, 1);
        Assert.Equal(368, box.Size.Width, 1);
        Assert.Equal(200, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// In a cell 100px tall, by its own height or by its table's, a box fills the cell with its margins,
    /// which a cell keeps from its own.
    /// </summary>
    [Theory]
    [InlineData("", "height:100px")]
    [InlineData("height:100px", "height:10px")]
    public void A_Box_In_A_Cell_Fills_It(string table, string cell)
    {
        var page = Page("");
        var row = Styled(Styled(page.Block, "display:table;" + table), "display:table-row");
        var box = Styled(Styled(row, "display:table-cell;" + cell), "width:50px;height:stretch;margin-top:10px;margin-bottom:10px");
        page.Layout();

        Assert.Equal(80, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// In a block with <c>zoom: 2</c>, 800px wide with that, a box with a margin of 10px, or 20px with that,
    /// is 780px wide. The margin is zoomed once, though it is subtracted in a function, which is zoomed too.
    /// </summary>
    [Fact]
    public void Zoom_Counts_Once()
    {
        bool zoom = NativeZoom.Enabled;
        NativeZoom.Enabled = true;
        try
        {
            var page = Page("");
            page.Block.Zoom = "2";
            var box = Styled(page.Block, "width:stretch;margin-left:10px");
            page.Layout();

            Assert.Equal(800, page.Block.Size.Width, 1);
            Assert.Equal(780, box.Size.Width, 1);
        }
        finally
        {
            NativeZoom.Enabled = zoom;
        }
    }

    /// <summary>
    /// As a minimum or a maximum, it holds the box to the same size. A maximum never makes a block with an
    /// auto width narrower, and a minimum wins over a maximum.
    /// </summary>
    [Theory]
    [InlineData("width:10px;min-width:stretch", 360)]
    [InlineData("width:900px;max-width:stretch", 360)]
    [InlineData("width:100px;max-width:stretch", 100)]
    [InlineData("max-width:stretch", 360)]
    [InlineData("float:left;min-width:stretch", 360)]
    [InlineData("float:left;width:900px;max-width:stretch", 360)]
    [InlineData("display:inline-block;min-width:stretch", 360)]
    [InlineData("display:inline-block;width:900px;max-width:stretch", 360)]
    [InlineData("display:table;width:900px;max-width:stretch", 360)]
    [InlineData("width:stretch;min-width:500px;max-width:100px", 500)]
    public void A_Limit_Holds_The_Width(string style, float width)
    {
        var box = Lay("", "margin-left:20px;margin-right:20px;" + style);

        Assert.Equal(width, box.Size.Width, 1);
    }

    /// <summary>The same for the height.</summary>
    [Theory]
    [InlineData("height:10px;min-height:stretch", 180)]
    [InlineData("min-height:stretch", 180)]
    [InlineData("height:900px;max-height:stretch", 180)]
    [InlineData("height:100px;max-height:stretch", 100)]
    public void A_Limit_Holds_The_Height(string style, float height)
    {
        var box = Lay("overflow:hidden", "margin-top:20px;" + style);

        Assert.Equal(height, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>Its older name, capitals and the flow-relative names of the sizes all do.</summary>
    [Theory]
    [InlineData("width:-webkit-fill-available;height:-webkit-fill-available")]
    [InlineData("width:STRETCH;height:-WebKit-Fill-Available")]
    [InlineData("inline-size:stretch;block-size:stretch")]
    [InlineData("min-inline-size:stretch;min-block-size:stretch;width:1px;height:1px")]
    [InlineData("max-inline-size:stretch;max-block-size:stretch;width:900px;height:900px")]
    public void It_Goes_By_Other_Names(string style)
    {
        var box = Lay("overflow:hidden", "margin-left:20px;margin-top:20px;" + style);

        Assert.Equal(380, box.Size.Width, 1);
        Assert.Equal(180, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// In a containing block with an auto height there is no height to fill: <c>height: stretch</c> is
    /// <c>auto</c>, as tall as the 16px word in the box, also through a parent with the same height and in a
    /// box that hides what overflows; and as a minimum or a maximum, <c>stretch</c> is no limit there.
    /// </summary>
    [Theory]
    [InlineData("height:auto", "height:stretch", 16)]
    [InlineData("height:auto", "height:stretch;overflow:hidden", 16)]
    [InlineData("height:auto", "min-height:stretch", 16)]
    [InlineData("height:auto", "height:300px;max-height:stretch", 300)]
    [InlineData("height:auto;min-height:150px", "height:stretch", 16)]
    public void Without_A_Height_To_Fill_It_Is_As_If_Not_Given(string container, string style, float height)
    {
        var page = Page(container);
        var parent = Styled(page.Block, "height:stretch");
        var inner = Styled(parent, style);
        Words(inner, "word");
        page.Layout();

        Assert.Equal(height, inner.ActualBottom - inner.Location.Y, 1);
        Assert.Equal(height, parent.ActualBottom - parent.Location.Y, 1);
    }

    /// <summary>
    /// To a parent as wide as its content, the box is as wide as an auto one; and it then fills that parent.
    /// </summary>
    [Theory]
    [InlineData("float:left")]
    [InlineData("display:inline-block")]
    [InlineData("position:absolute")]
    [InlineData("width:max-content")]
    public void A_Box_In_A_Shrinking_Parent_Fills_What_The_Others_Make_It(string parentStyle)
    {
        var page = Page("position:relative");
        var parent = Styled(page.Block, parentStyle);
        Styled(parent, "width:250px;height:5px");
        var box = Styled(parent, "width:stretch;margin-left:20px");
        Words(box, "word");
        page.Layout();

        Assert.Equal(250, parent.Size.Width, 1);
        Assert.Equal(230, box.Size.Width, 1);
    }

    /// <summary>
    /// Beside a 100px float, a box that keeps off floats stretches in the 300px left, also where only its
    /// limits do, and one with <c>width: 100%</c> goes below the float.
    /// </summary>
    [Theory]
    [InlineData("display:flow-root", 0, 300)]
    [InlineData("display:flex", 0, 300)]
    [InlineData("overflow:hidden;margin-right:20px", 0, 280)]
    [InlineData("display:table", 0, 300)]
    [InlineData("display:flow-root;width:0;min-width:stretch", 0, 300)]
    [InlineData("display:flow-root;width:900px;max-width:stretch", 0, 300)]
    [InlineData("display:flow-root;width:100%", 50, 400)]
    public void A_Box_Beside_A_Float_Fills_The_Rest_Of_The_Line(string style, float y, float width)
    {
        var page = Page("");
        Float(page.Block, "left", 100, 50);
        var box = WithCell(Styled(page.Block, "width:stretch;" + style));
        page.Layout();

        Assert.Equal(y, box.Location.Y, 1);
        Assert.Equal(width, box.Size.Width, 1);
    }

    /// <summary>
    /// As a <c>flex-basis</c>, it is what the item's size would be along the line, or down the column. Across,
    /// an item fills its line, 90px with the item beside it, wherever it is aligned: in a container without a
    /// height, and in one of two lines, which may be larger than the container.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "flex-basis:stretch;flex-shrink:0;margin-left:20px", 380, 200)]
    [InlineData("display:flex", "flex:0 0 stretch;margin-left:20px;padding-left:5px", 380, 200)]
    [InlineData("display:flex;flex-direction:column", "flex-basis:stretch;flex-shrink:0;margin-top:20px", 400, 180)]
    [InlineData("display:flex;height:auto;align-items:center", "width:50px;height:stretch;margin-top:20px", 50, 70)]
    [InlineData("display:flex;height:auto;align-items:center", "width:50px;height:stretch;margin-top:auto", 50, 90)]
    [InlineData("display:flex;height:60px;align-items:center", "width:50px;height:stretch;margin-top:20px", 50, 40)]
    [InlineData("display:flex;height:60px;flex-wrap:wrap;align-items:center", "width:50px;height:stretch;margin-top:20px", 50, 70)]
    [InlineData("display:flex;width:60px;flex-direction:column;flex-wrap:wrap;align-items:center", "width:stretch;height:50px;margin-left:20px", 70, 50)]
    [InlineData("display:flex", "min-width:stretch;margin-left:20px", 380, 200)]
    [InlineData("display:flex", "min-inline-size:stretch;margin-left:20px", 380, 200)]
    public void A_Flex_Item_Stretches_Along_And_Across_Its_Line(string container, string style, float width, float height)
    {
        var page = Page(container);
        var item = Styled(page.Block, style);
        if (container.Contains("center"))
            Styled(page.Block, container.Contains("column") ? "width:90px;height:10px" : "width:10px;height:90px");
        if (container.Contains("wrap"))
            Styled(page.Block, container.Contains("column") ? "width:10px;height:190px" : "width:380px;height:10px");
        page.Layout();

        Assert.Equal(width, item.Size.Width, 1);
        Assert.Equal(height, item.ActualBottom - item.Location.Y, 1);
    }

    /// <summary>
    /// The limits of a grid item hold it to its area, 150×100px, and what it holds is laid out in that. The
    /// grid holds an item to no percentage of its area: one is worked out against the whole grid.
    /// </summary>
    [Theory]
    [InlineData("", "min-width:stretch", 150, 100)]
    [InlineData("", "max-width:stretch;max-height:stretch", 150, 100)]
    [InlineData("justify-items:start", "min-width:stretch;margin-left:10px", 140, 100)]
    [InlineData("justify-items:start", "width:900px;max-width:stretch;margin-left:10px", 140, 100)]
    [InlineData("justify-items:start", "width:50px;max-width:stretch", 50, 100)]
    [InlineData("align-items:start", "min-height:stretch;margin-top:10px", 150, 90)]
    [InlineData("align-items:start", "height:900px;max-height:stretch;margin-top:10px", 150, 90)]
    [InlineData("align-items:start", "height:50px;max-height:stretch", 150, 50)]
    public void The_Limits_Of_A_Grid_Item_Hold_It_To_Its_Area(string container, string style, float width, float height)
    {
        var page = Page("display:grid;grid-template-columns:150px 1fr;grid-template-rows:100px 1fr;" + container);
        var item = Styled(page.Block, style);
        var content = Styled(item, "height:10px");
        page.Layout();

        Assert.Equal(width, item.Size.Width, 1);
        Assert.Equal(height, item.Size.Height, 1);
        Assert.Equal(width, content.Size.Width, 1);
    }

    /// <summary>An item without anything in it to lay out again is held to its area as well.</summary>
    [Theory]
    [InlineData("width:900px;max-width:stretch", 150)]
    [InlineData("width:50px;min-width:stretch", 150)]
    public void The_Limits_Of_An_Empty_Grid_Item_Hold_It_Too(string style, float width)
    {
        var item = Lay("display:grid;grid-template-columns:150px 1fr;grid-template-rows:100px 1fr", style);

        Assert.Equal(width, item.Size.Width, 1);
    }

    /// <summary>
    /// A box with a vertical writing mode leaves out the margins of each axis as another does. It is laid
    /// out turned by a right angle, and its side margins came off its height. The container is square, as
    /// percentages are of the wrong side there.
    /// </summary>
    [Theory]
    [InlineData("overflow:hidden", "writing-mode:vertical-rl", 370, 380)]
    [InlineData("overflow:hidden", "writing-mode:vertical-lr", 370, 380)]
    [InlineData("overflow:hidden;writing-mode:vertical-rl", "writing-mode:vertical-rl", 370, 380)]
    [InlineData("", "writing-mode:vertical-rl", 370, 400)]
    [InlineData("writing-mode:vertical-rl", "writing-mode:vertical-rl", 370, 380)]
    public void A_Vertical_Box_Leaves_Out_The_Margins_Of_Each_Axis(string container, string style, float width, float height)
    {
        var box = Lay("height:400px;" + container, "width:stretch;height:stretch;margin-top:15px;margin-right:10px;margin-bottom:5px;margin-left:20px;" + style);

        Assert.Equal(width, box.Size.Width, 1);
        Assert.Equal(height, box.Size.Height, 1);
    }

    /// <summary>
    /// Between vertical blocks, it is the side margins that take nothing off the size, but for one that
    /// padding at its side keeps from the parent's own.
    /// </summary>
    [Theory]
    [InlineData("vertical-rl", "", 400)]
    [InlineData("vertical-rl", "padding-right:1px", 390)]
    [InlineData("vertical-rl", "padding-left:1px", 380)]
    [InlineData("vertical-lr", "padding-right:1px", 390)]
    [InlineData("vertical-lr", "padding-left:1px", 380)]
    public void Between_Vertical_Blocks_The_Side_Margins_Collapse(string writingMode, string parentStyle, float width)
    {
        string mode = "writing-mode:" + writingMode + ";";
        var page = Page(mode + "height:400px");
        var parent = Styled(page.Block, mode + "width:400px;height:400px;" + parentStyle);
        var box = Styled(parent, mode + "width:stretch;height:stretch;margin-top:15px;margin-right:10px;margin-bottom:5px;margin-left:20px");
        page.Layout();

        Assert.Equal(width, box.Size.Width, 1);
        Assert.Equal(380, box.Size.Height, 1);
    }

    /// <summary>
    /// The parts of a table don't stretch: a cell with <c>width: stretch</c> has an auto one, so the two
    /// share the 300px evenly. The caption does, over the width of the table.
    /// </summary>
    [Fact]
    public void Of_The_Parts_Of_A_Table_Only_The_Caption_Stretches()
    {
        var page = Page("");
        var table = Styled(page.Block, "display:table;width:300px");
        var caption = Styled(table, "display:table-caption;width:stretch;margin-left:20px");
        Words(caption, "word");
        var row = Styled(table, "display:table-row;height:stretch");
        var cells = new[] { "width:stretch;min-width:stretch;max-width:stretch;height:stretch", "" }
            .Select(style => Styled(row, "display:table-cell;" + style)).ToArray();
        foreach (var cell in cells)
            Words(cell, "word");
        page.Layout();

        Assert.Equal(300, table.Size.Width, 1);
        Assert.Equal(280, caption.Size.Width, 1);
        Assert.Equal([150f, 150f], cells.Select(cell => MathF.Round(cell.Size.Width, 1)));
        Assert.Equal([16f, 16f], cells.Select(cell => MathF.Round(cell.Size.Height, 1)));
    }

    /// <summary>An <c>&lt;hr&gt;</c>, which is laid out apart from other blocks, is as wide as with an auto width.</summary>
    [Fact]
    public void A_Rule_Stretches()
    {
        var page = Page("");
        var rules = new[] { "margin-left:20px", "margin-left:20px;width:stretch" }.Select(style =>
        {
            var rule = new CssBoxHr(page.Block, new HtmlTag("hr", true, null), page.Block.BaseUrl);
            Style(rule, style);
            return rule;
        }).ToArray();
        page.Layout();

        Assert.Equal([380f, 380f], rules.Select(rule => rule.Size.Width));
    }

    /// <summary>A table with <c>table-layout: fixed</c> that stretches is laid out by the fixed algorithm.</summary>
    [Fact]
    public void A_Table_That_Stretches_Can_Have_Fixed_Columns()
    {
        var page = Page("");
        var table = Styled(page.Block, "display:table;width:stretch;table-layout:fixed");
        var row = Styled(table, "display:table-row");
        var cells = new[] { "word", "longerword" }.Select(text =>
        {
            var cell = Styled(row, "display:table-cell");
            Words(cell, text);
            return cell;
        }).ToArray();
        page.Layout();

        Assert.Equal([200f, 200f], cells.Select(cell => MathF.Round(cell.Size.Width, 1)));
    }

    /// <summary>
    /// A replaced box of 800×400px follows with its other side, by its ratio, unless both are given.
    /// </summary>
    [Theory]
    [InlineData("max-width:stretch", 360, 180)]
    [InlineData("width:stretch", 360, 180)]
    [InlineData("max-height:stretch", 400, 200)]
    [InlineData("height:stretch;max-width:stretch", 360, 200)]
    [InlineData("display:inline-block;max-width:stretch;padding-left:10px;box-sizing:border-box", 360, 175)]
    public void A_Replaced_Box_Keeps_Its_Ratio(string style, float width, float height)
    {
        var box = Lay("", "margin-left:20px;margin-right:20px;" + style, box => box.IntrinsicReplacedSize = new SizeF(800, 400));

        Assert.Equal(width, box.Size.Width, 1);
        Assert.Equal(height, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// A positioned one is held to what it is positioned in, 410px with its padding, however narrow its
    /// parent.
    /// </summary>
    [Fact]
    public void A_Positioned_Replaced_Box_Is_Held_To_What_It_Is_Positioned_In()
    {
        var page = Page("position:relative;padding-left:10px");
        var box = Styled(Styled(page.Block, "width:100px"), "position:absolute;left:0;top:0;max-width:stretch");
        box.IntrinsicReplacedSize = new SizeF(800, 400);
        page.Layout();

        Assert.Equal(410, box.Size.Width, 1);
        Assert.Equal(205, box.ActualBottom - box.Location.Y, 1);
    }

    /// <summary>
    /// Two items that share a container keep the sizes their author gave them, though the container states a
    /// length in the place of each while it lays the items out: in a block made 300px wide and 100px tall
    /// after, they share that.
    /// </summary>
    [Theory]
    [InlineData("display:flex", 200, 150)]
    [InlineData("display:flex;flex-direction:column", 400, 300)]
    [InlineData("display:flex;flex-direction:column;flex-wrap:wrap", 400, 300)]
    [InlineData("display:grid;grid-template-columns:1fr 1fr", 200, 150)]
    public void Items_Keep_The_Sizes_They_Were_Given(string container, float before, float after)
    {
        var page = Page(container);
        CssBox[] items = [Styled(page.Block, "width:stretch;height:stretch"), Styled(page.Block, "width:stretch;height:stretch")];
        foreach (var item in items)
            Styled(item, "height:10px");

        page.Layout();
        AssertWidths(before);

        page.Block.Width = "300px";
        page.Block.Height = "100px";
        page.Layout();
        AssertWidths(after);

        void AssertWidths(float width)
        {
            foreach (var item in items)
            {
                Assert.Equal(width, item.Size.Width, 1);
                Assert.Equal("stretch", CssUtils.GetPropertyValue(item, "width"));
                Assert.Equal("stretch", CssUtils.GetPropertyValue(item, "height"));
            }
        }
    }

    /// <summary>
    /// Auto margins are nothing in a later layout too, though the first gave them the 50px at each side of
    /// the box: in a block made 320px wide after, the box keeps its 300px. A positioned box, a dialog say,
    /// is centred again, 10px in; it stayed 50px in.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("position:absolute;left:0;right:0")]
    public void Auto_Margins_Are_Nothing_In_Every_Layout(string style)
    {
        var page = Page("position:relative");
        var box = Styled(page.Block, "width:stretch;max-width:300px;margin-left:auto;margin-right:auto;" + style);
        page.Layout();
        Assert.Equal(50, box.Location.X, 1);

        page.Block.Width = "320px";
        page.Layout();
        Assert.Equal(300, box.Size.Width, 1);

        if (style.Length > 0)
            Assert.Equal(10, box.Location.X, 1);
    }

    /// <summary>
    /// Percentage margins and padding refer to the new width in a later layout, 300px after 400px, and the
    /// box leaves out what they come to then; as does the padding that is all it has between wide margins.
    /// </summary>
    [Theory]
    [InlineData("margin-left:5%", 380, 285)]
    [InlineData("float:left;margin-left:195px;margin-right:195px;padding-left:5%;box-sizing:border-box", 20, 15)]
    public void Percentages_Are_Of_The_Width_In_Every_Layout(string style, float before, float after)
    {
        var page = Page("");
        var box = Styled(page.Block, "width:stretch;" + style);
        page.Layout();
        Assert.Equal(before, box.Size.Width, 1);

        page.Block.Width = "300px";
        page.Layout();
        Assert.Equal(after, box.Size.Width, 1);
    }

    /// <summary>
    /// The body leaves its margins out of the 768px of the page, though the root element has no padding or
    /// border: the root's margins don't collapse with its children's.
    /// </summary>
    [Fact]
    public void The_Body_Leaves_Out_Its_Margins()
    {
        var page = Page("");
        var root = new CssBox(page.Root, new HtmlTag("html", false, null), page.Block.BaseUrl) { Display = "block", Height = "stretch" };
        var body = Styled(root, "height:stretch;margin-top:8px;margin-bottom:8px");
        page.Layout();

        Assert.Equal(768, root.ActualBottom - root.Location.Y, 1);
        Assert.Equal(752, body.ActualBottom - body.Location.Y, 1);
    }

    /// <summary>
    /// The box itself keeps the sizes its author gave it, and stretches again in a block made 300px wide and
    /// 100px tall after. A child that inherits a size, and a copy of the box, take <c>stretch</c>, and work
    /// it out for themselves.
    /// </summary>
    [Theory]
    [InlineData("overflow:hidden")]
    [InlineData("display:flex")]
    [InlineData("display:flex;flex-direction:column")]
    [InlineData("display:grid;grid-template-columns:1fr;grid-template-rows:1fr")]
    public void It_Stretches_Again_In_Every_Layout(string container)
    {
        var page = Page(container);
        var box = Styled(page.Block, "width:stretch;height:stretch;min-width:stretch;max-width:stretch;min-height:stretch;max-height:stretch;margin-left:20px;margin-top:20px");
        Styled(box, "display:flex;height:10px");
        page.Layout();

        Assert.Equal(380, box.Size.Width, 1);
        Assert.Equal(180, box.ActualBottom - box.Location.Y, 1);

        foreach (var name in new[] { "width", "height", "min-width", "max-width", "min-height", "max-height" })
            Assert.Equal("stretch", CssUtils.GetPropertyValue(box, name));

        page.Block.Width = "300px";
        page.Block.Height = "100px";
        page.Layout();

        Assert.Equal(280, box.Size.Width, 1);
        Assert.Equal(80, box.ActualBottom - box.Location.Y, 1);

        var copy = Box(page.Block);
        copy.InheritStyle(box, everything: true);

        Assert.Equal(["stretch", "stretch", "stretch"], [copy.SpecifiedWidth, copy.SpecifiedMinWidth, copy.SpecifiedMaxWidth]);
        Assert.Equal(["stretch", "stretch", "stretch"], [copy.SpecifiedHeight, copy.SpecifiedMinHeight, copy.SpecifiedMaxHeight]);
    }

    /// <summary>A box with <paramref name="style"/> in the page's block with <paramref name="container"/>, laid out.</summary>
    private static CssBox Lay(string container, string style, Action<CssBox>? more = null)
    {
        var page = Page(container);
        var box = WithCell(Styled(page.Block, style));
        more?.Invoke(box);
        page.Layout();
        return box;
    }

    /// <summary><paramref name="box"/>, with a cell in it if it is a table, which has no width without one.</summary>
    private static CssBox WithCell(CssBox box)
    {
        if (box.Display == "table")
            Styled(Styled(box, "display:table-row"), "display:table-cell");
        return box;
    }

    private static LayoutTestPage Page(string container)
    {
        var page = new LayoutTestPage("400px");
        Style(page.Block, "height:200px;" + container);
        return page;
    }
}
