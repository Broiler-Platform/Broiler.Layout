using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Something wider than the room its flex or grid item has, by its <c>width</c> or its <c>min-width</c>: it runs out
/// of the item where the item may be narrower than its content (CSS Flexbox §4.5, CSS Grid §6.6 and §11.5). The
/// expected numbers are those of Chromium 159.
/// </summary>
public sealed class WideContentTests
{
    /// <summary>
    /// A pane beside a 50px box, in a row 200px wide. One that scrolls, or that has <c>min-width: 0</c>, has the
    /// 150px that are left, and one that does neither is as wide as what it holds.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("overflow:auto", 50, 150)]
    [InlineData("overflow:hidden", 50, 150)]
    [InlineData("min-width:0", 50, 150)]
    [InlineData("", 0, 300)]
    [InlineData("overflow:clip", 0, 300)]
    public void A_Row_Item_That_Scrolls_May_Be_Narrower_Than_What_It_Holds(string style, int left, int width)
    {
        foreach (string wide in (string[])["min-width:300px", "width:300px"])
        {
            var page = new LayoutTestPage("200px");
            var row = Styled(page.Block, "display:flex");
            Styled(row, "width:50px;height:10px");
            var pane = Styled(row, "flex-grow:1;flex-basis:0;" + style);
            Styled(pane, wide + ";height:20px");

            page.Layout();
            Assert.Equal((wide, left, width), (wide, (int)pane.Location.X, (int)pane.Size.Width));
        }
    }

    /// <summary>So may a grid in a row, where its columns may: it is as wide as their minimums at the least.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("80px 80px", 160)]
    [InlineData("minmax(0, 1fr) minmax(0, 1fr)", 150)]
    [InlineData("minmax(60px, 1fr) minmax(60px, 1fr)", 150)]
    [InlineData("minmax(80px, 1fr) minmax(80px, 1fr)", 160)]
    public void So_May_A_Grid_In_A_Row(string columns, int width)
    {
        foreach (string wide in (string[])["min-width:300px", "width:300px"])
        {
            var page = new LayoutTestPage("200px");
            var row = Styled(page.Block, "display:flex");
            Styled(row, "width:50px;height:10px;flex-shrink:0");
            var grid = Styled(row, "display:grid;flex-grow:1;grid-template-columns:" + columns);
            Styled(Styled(grid, ""), wide + ";height:20px");
            Styled(grid, "height:20px");

            page.Layout();
            Assert.Equal((wide, 50, width), (wide, (int)grid.Location.X, (int)grid.Size.Width));
            Assert.Equal((wide, 50 + width / 2, width / 2), (wide, (int)grid.Boxes[1].Location.X, (int)grid.Boxes[1].Size.Width));
        }
    }

    /// <summary>
    /// An item with a <c>min-width</c> of its own, or that scrolls, does not widen a <c>1fr</c> column by what it
    /// holds. The columns are 100px wide each.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-width:0", "")]
    [InlineData("min-width:80px", "")]
    [InlineData("min-width:50%", "")]
    [InlineData("overflow:hidden", ";grid-template-rows:20px")]
    public void It_Does_Not_Widen_A_Column_Whose_Item_May_Be_Narrower(string item, string rows)
    {
        foreach (string wide in (string[])["min-width:300px", "width:300px"])
        {
            var page = new LayoutTestPage("200px");
            var grid = Styled(page.Block, "display:grid;grid-template-columns:1fr 1fr" + rows);
            Styled(Styled(grid, item), wide + ";height:20px");
            Styled(grid, "height:20px");

            page.Layout();
            Assert.Equal((wide, 0, 100), (wide, (int)grid.Boxes[0].Location.X, (int)grid.Boxes[0].Size.Width));
            Assert.Equal((wide, 100, 100), (wide, (int)grid.Boxes[1].Location.X, (int)grid.Boxes[1].Size.Width));
        }
    }

    /// <summary>
    /// Control, which passes before and after: nor does the minimum that Broiler.HTML's default style gives an
    /// <c>input</c>, a placeholder for the size browsers give it (<see cref="CssBoxHelper.IsFormControlWithDefaultMinWidth"/>).
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_The_Default_Minimum_Of_A_Form_Control_Does_Not_Either()
    {
        var page = new LayoutTestPage("200px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:1fr 1fr;grid-template-rows:20px");
        Style(new CssBox(grid, new HtmlTag("input", false, null), new Uri("file:///input.html")), "display:block;min-width:173px;height:20px");
        Styled(grid, "height:20px");

        page.Layout();
        Assert.Equal((100, 100), ((int)grid.Boxes[1].Location.X, (int)grid.Boxes[1].Size.Width));
    }

    /// <summary>
    /// Nor does what an item across several columns holds widen the <c>1fr</c> ones, whatever its <c>min-width</c> is, or
    /// make an <c>auto</c> one beside them any wider: here the first column has nothing else in it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("1fr 1fr", "", 100, 100)]
    [InlineData("1fr 1fr", "min-width:0", 100, 100)]
    [InlineData("1fr 1fr", "min-width:240px", 120, 120)]
    [InlineData("1fr 1fr", "width:300px;min-width:0", 150, 150)]
    [InlineData("50px 1fr", "", 50, 150)]
    [InlineData("auto 1fr", "", 0, 200)]
    public void Nor_Does_An_Item_Across_Several_Columns(string columns, string item, int first, int second)
    {
        foreach (string wide in (string[])["min-width:300px", "width:300px"])
        {
            var page = new LayoutTestPage("200px");
            var grid = Styled(page.Block, "display:grid;grid-template-columns:" + columns);
            Styled(Styled(grid, "grid-column:1 / 3;" + item), wide + ";height:20px");
            Styled(grid, "height:20px");
            Styled(grid, "height:20px");

            page.Layout();
            Assert.Equal((wide, 0, first), (wide, (int)grid.Boxes[1].Location.X, (int)grid.Boxes[1].Size.Width));
            Assert.Equal((wide, first, second), (wide, (int)grid.Boxes[2].Location.X, (int)grid.Boxes[2].Size.Width));
        }
    }

    /// <summary>A <c>min-content</c> column is as wide as that whatever the item's minimum: 300px here.</summary>
    [Fact(Timeout = 600000)]
    public void It_Widens_A_Column_As_Wide_As_Its_Content()
    {
        var page = new LayoutTestPage("500px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:min-content 1fr");
        Styled(Styled(grid, "min-width:0"), "min-width:300px;height:20px");
        Styled(grid, "height:20px");

        page.Layout();
        Assert.Equal([(0, 300), (300, 200)], grid.Boxes.Select(item => ((int)item.Location.X, (int)item.Size.Width)));
    }

    /// <summary>
    /// Nothing grows a column to a fixed maximum yet, which is 100px here, so one with an <c>auto</c> minimum still
    /// holds what is in it. Without that it would be 0px wide, and the next item on top of this one.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Column_With_A_Fixed_Maximum_Is_Not_Lost()
    {
        var page = new LayoutTestPage("500px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:minmax(auto, 100px) 1fr");
        Styled(Styled(grid, "min-width:0"), "width:300px;height:20px");
        Styled(grid, "height:20px");

        page.Layout();
        Assert.InRange(grid.Boxes[1].Location.X, 100, 300);
    }

    /// <summary>
    /// An item 150px wide in the first of two 100px columns, from the grid's left edge. It runs out of its column on
    /// the side its alignment leaves, and starts where the column does if it is aligned safely or has auto margins.
    /// The grid had no columns then.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 0, 50)]
    [InlineData("justify-self:start", 0, 50)]
    [InlineData("justify-self:center", -25, 75)]
    [InlineData("justify-self:end", -50, 100)]
    [InlineData("justify-self:safe center", 0, 50)]
    [InlineData("margin-left:auto;justify-self:end", 0, 50)]
    public void A_Grid_Item_Wider_Than_Its_Column_Is_Aligned_In_It(string style, int ltr, int rtl)
    {
        foreach (var (direction, left, second) in ((string, int, int)[])[("ltr", ltr, 100), ("rtl", rtl, 0)])
        {
            var page = new LayoutTestPage("200px");
            page.Block.Direction = direction;
            var grid = Styled(page.Block, $"display:grid;grid-template-columns:100px 100px;direction:{direction}");
            Styled(grid, $"width:150px;height:20px;direction:{direction};{style}");
            Styled(grid, $"height:20px;direction:{direction}");

            page.Layout();
            Assert.Equal((direction, left), (direction, (int)grid.Boxes[0].Location.X));
            Assert.Equal((direction, second, 100), (direction, (int)grid.Boxes[1].Location.X, (int)grid.Boxes[1].Size.Width));
        }
    }
}
