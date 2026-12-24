using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An absolutely positioned child of a grid (CSS Grid §9). Where the grid is its containing block, that is its
/// grid area: between the lines it names, and to the grid's padding edges where it names none. Otherwise it
/// stands where it would as the grid's only item.
/// </summary>
/// <remarks>
/// The grid gave the child its area while it sized its rows, before it had a height of its own: a backdrop with
/// four insets of 0 in a grid with a <c>min-height</c> was only as tall as what is in the rows. And the child was
/// at the start of the area, however it was aligned. Every number is Chromium 159's.
/// </remarks>
public sealed class GridOutOfFlowChildTests
{
    private const string AllInsets = "top:0;right:0;bottom:0;left:0;";
    private const string Small = "width:20px;height:10px;";

    // Columns of 50px and 144px, 4px in from the left and 8px from the right, and one row, 60px tall.
    private const string Grid = "position:relative;display:grid;width:200px;padding-left:4px;padding-right:8px;"
        + "min-height:60px;grid-template-columns:50px 1fr;column-gap:6px;";

    /// <summary>
    /// The child is placed in the padding box of the grid, 212 by 60px. It was placed in one 20px tall, and its
    /// alignment did nothing.
    /// </summary>
    [Theory]
    [InlineData(Small, "0,0,20,10", "192,0,20,10")]
    [InlineData(Small + "justify-self:end;align-self:center", "192,25,20,10", "0,25,20,10")]
    [InlineData(AllInsets, "0,0,212,60", "0,0,212,60")]
    [InlineData(AllInsets + Small + "margin-top:auto;margin-right:auto;margin-bottom:auto;margin-left:auto", "96,25,20,10", "96,25,20,10")]
    [InlineData(AllInsets + Small + "justify-self:end;align-self:end", "192,50,20,10", "0,50,20,10")]
    [InlineData(Small + "bottom:4px;right:5px", "187,46,20,10", "187,46,20,10")]
    [InlineData(Small + "top:50%;left:50%", "106,30,20,10", "106,30,20,10")]
    [InlineData("top:0;width:20px;height:100%", "0,0,20,60", "192,0,20,60")]
    public void A_Child_That_Names_No_Lines_Has_The_Whole_Grid(string style, string ltr, string rtl) =>
        AssertPlaced(style, ltr, rtl);

    /// <summary>
    /// Where the child names lines, its area ends at them, less the gutter. A span counts from the other line,
    /// lines in the wrong order change places, there is one track between two that are the same, as for
    /// <c>1 / -1</c> in the rows here, and a line the grid does not have counts as none.
    /// </summary>
    [Theory]
    [InlineData("grid-column:2;" + Small, "60,0,20,10", "128,0,20,10")]
    [InlineData("grid-column:2;justify-self:end;" + Small, "192,0,20,10", "0,0,20,10")]
    [InlineData("grid-column:2;" + AllInsets, "60,0,152,60", "0,0,148,60")]
    [InlineData("grid-column:1 / -1;grid-row:1;align-self:end;" + Small, "4,50,20,10", "184,50,20,10")]
    [InlineData("grid-row:1 / -1;" + AllInsets, "0,0,212,60", "0,0,212,60")]
    [InlineData("grid-row:2;" + AllInsets, "0,60,212,0", "0,60,212,0")]
    [InlineData("grid-column:3 / 2;" + AllInsets, "60,0,144,60", "4,0,144,60")]
    [InlineData("grid-column:1 / span 2;" + AllInsets, "4,0,200,60", "4,0,200,60")]
    [InlineData("grid-column:9;justify-self:end;" + Small, "192,0,20,10", "0,0,20,10")]
    public void A_Child_Is_Placed_Between_The_Lines_It_Names(string style, string ltr, string rtl) =>
        AssertPlaced(style, ltr, rtl);

    /// <summary>So is one in a grid that sticks to the window. It was placed in the content box of that, as if the grid did not contain it.</summary>
    [Theory]
    [InlineData(Small, "0,0,20,10", "192,0,20,10")]
    [InlineData("justify-self:end;align-self:center;" + Small, "192,25,20,10", "0,25,20,10")]
    [InlineData("grid-column:2;" + Small, "60,0,20,10", "128,0,20,10")]
    public void So_Is_One_In_A_Grid_That_Sticks(string style, string ltr, string rtl) =>
        AssertPlaced(style, ltr, rtl, "sticky");

    private static void AssertPlaced(string style, string ltr, string rtl, string position = "relative")
    {
        foreach (var (direction, expected) in new[] { ("ltr", ltr), ("rtl", rtl) })
        {
            var page = new LayoutTestPage("800px");
            var grid = Styled(page.Block, Grid.Replace("relative", position) + "direction:" + direction);
            Styled(grid, "width:30px;height:20px");
            Styled(grid, "width:30px;height:20px");
            var child = Styled(grid, "position:absolute;" + style);
            page.Layout();

            Assert.Equal((direction, expected), (direction, Boxes(child)));
        }
    }

    /// <summary>
    /// In a grid with columns of 50 and 60px, 6px apart, and rows of 30 and 20px, 4px apart, an area has no
    /// gutter at its end, a name alone stands for one track, and one the grid does not have for no line. The
    /// items in the flow keep their places beside each other. The area reached over the gutter to the next track.
    /// </summary>
    [Theory]
    [InlineData("grid-row:1 / 2", "0,0,200,30")]
    [InlineData("grid-column:1 / 2", "0,0,50,90")]
    [InlineData("grid-row:2 / 3;grid-column:2 / 3", "56,34,60,20")]
    [InlineData("grid-column:9", "0,0,200,90")]
    [InlineData("grid-column:-9 / 2", "0,0,50,90")]
    [InlineData("grid-column:b", "56,0,60,90")]
    [InlineData("grid-column:zz", "0,0,200,90")]
    [InlineData("grid-column:a / c", "0,0,116,90")]
    public void An_Area_Ends_At_Its_Lines(string lines, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "position:relative;display:grid;width:200px;height:90px;column-gap:6px;row-gap:4px;"
            + "grid-template-columns:[a] 50px [b] 60px [c];grid-template-rows:30px 20px");
        CssBox first = Styled(grid, ""), second = Styled(grid, "");
        var child = Styled(grid, "position:absolute;" + AllInsets + lines);
        page.Layout();

        Assert.Equal("0,0,50,30 56,0,60,30 " + expected, Boxes(first, second, child));
    }

    /// <summary>
    /// A name the grid does not have on a positioned child is no reason to lay the items in the flow out in one
    /// column, as one on an item is.
    /// </summary>
    [Theory]
    [InlineData("zz")]
    [InlineData("zz / 3")]
    public void A_Name_The_Grid_Does_Not_Have_Leaves_Its_Items_Alone(string lines)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "position:relative;display:grid;width:200px;grid-template-columns:1fr 1fr");
        CssBox first = Styled(grid, ""), second = Styled(grid, "");
        Words(first, "aaaaaa bbbbbb cccccc");
        Words(second, "aa");
        Styled(grid, "position:absolute;grid-column:" + lines);
        page.Layout();

        Assert.Equal("0,0,100,48 100,0,100,48", Boxes(first, second));
    }

    /// <summary>
    /// A grid with nothing in the flow has the columns and rows of its template, for the areas of what is
    /// positioned in it. A child larger than its area, 10px here, is aligned in that, but kept in the grid.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:180px 10px", "grid-column:2 / 3;justify-self:end", "160,0,30,16")]
    [InlineData("grid-template-columns:180px 10px", "grid-column:2 / 3;justify-self:center", "170,0,30,16")]
    [InlineData("grid-template-rows:40px 10px", "grid-row:2 / 3;align-self:end", "0,34,30,16")]
    [InlineData("grid-template-rows:40px 10px", "grid-row:2 / 3;align-self:start", "0,40,30,16")]
    public void A_Child_Larger_Than_Its_Area_Is_Kept_In_The_Grid(string template, string style, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "position:relative;display:grid;width:200px;height:60px;" + template);
        var child = Styled(grid, "position:absolute;width:30px;height:16px;" + AllInsets + style);
        page.Layout();

        Assert.Equal(expected, Boxes(child));
    }

    /// <summary>
    /// In a grid with no columns or rows there is a first line of each still, at the edge of its content, 5px and
    /// 3px in, and no second.
    /// </summary>
    [Theory]
    [InlineData("grid-column:1 / -1;grid-row:1 / -1", "5,3,205,63")]
    [InlineData("grid-column:1;grid-row:1", "5,3,205,63")]
    [InlineData("grid-column:auto / 2", "0,0,210,66")]
    [InlineData("grid-row:auto / 1", "0,0,210,3")]
    public void A_Grid_Without_Tracks_Has_A_First_Line(string lines, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "position:relative;display:grid;width:200px;height:60px;"
            + "padding-top:3px;padding-right:5px;padding-bottom:3px;padding-left:5px");
        var child = Styled(grid, "position:absolute;" + AllInsets + lines);
        page.Layout();

        Assert.Equal(expected, Boxes(child));
    }

    /// <summary>
    /// The lines of an earlier layout are forgotten: a child is where it is in a new page once the grid has
    /// columns that it can't place anything between (a calculation), or the child names no lines.
    /// </summary>
    [Theory]
    [InlineData("minmax(min(60px,100%),1fr)", "2")]
    [InlineData("50px 60px", "auto")]
    public void The_Lines_Of_An_Earlier_Layout_Are_Forgotten(string columns, string lines)
    {
        var places = new List<string>();

        foreach (bool isLaidOutBefore in new[] { false, true })
        {
            var page = new LayoutTestPage("800px");
            var grid = Styled(page.Block, "position:relative;display:grid;width:200px;height:60px;grid-template-columns:50px 60px");
            Words(Styled(grid, ""), "aa");
            var child = Styled(grid, "position:absolute;grid-column:2;" + AllInsets);

            if (isLaidOutBefore)
                page.Layout();

            Style(grid, "grid-template-columns:" + columns);
            Style(child, "grid-column:" + lines);
            page.Layout();
            places.Add(Boxes(child));
        }

        Assert.Equal(places[0], places[1]);
    }

    /// <summary>
    /// What the child holds is laid out in its area, here centred in the 152 by 60px beside the first column.
    /// </summary>
    [Fact]
    public void A_Flex_Container_Is_Laid_Out_In_Its_Area()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, Grid);
        Styled(grid, "width:30px;height:20px");
        var child = Styled(grid, "position:absolute;grid-column:2;display:flex;justify-content:center;align-items:center;" + AllInsets);
        var box = Styled(child, Small);
        page.Layout();

        Assert.Equal("60,0,152,60 126,25,20,10", Boxes(child, box));
    }

    /// <summary>
    /// A backdrop is as large as the grid, however that is laid out and gets its height, and a child aligned in
    /// the middle of the grid is in its middle.
    /// </summary>
    [Theory]
    [InlineData("", "display:grid;min-height:80px")]
    [InlineData("", "display:grid;height:80px")]
    [InlineData("position:relative;height:80px", "display:grid;position:absolute;top:0;bottom:0")]
    [InlineData("height:160px", "display:grid;height:50%")]
    [InlineData("display:flex;flex-direction:column", "display:grid;min-height:80px")]
    [InlineData("display:flex;align-items:flex-start", "display:grid;min-height:80px")]
    [InlineData("display:grid;grid-template-rows:80px", "display:grid")]
    [InlineData("", "display:inline-grid;min-height:80px")]
    [InlineData("", "display:grid;float:left;min-height:80px")]
    public void A_Backdrop_Is_As_Large_As_Its_Grid(string outer, string style)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(Styled(page.Block, outer), "position:relative;width:200px;grid-template-columns:70px 1fr;" + style);
        Styled(grid, "height:20px");
        var backdrop = Styled(grid, "position:absolute;" + AllInsets);
        var middle = Styled(grid, "position:absolute;justify-self:center;align-self:center;" + Small);
        page.Layout();

        Assert.Equal("0,0,200,80 0,0,200,80 90,35,20,10", Boxes(grid, backdrop, middle));
    }

    /// <summary>
    /// In a grid with vertical text and a width, a child is placed by that width, 120px, and not by what the
    /// grid's rows, side by side, take of it.
    /// </summary>
    [Theory]
    [InlineData("vertical-rl", AllInsets, "0,0,120,140")]
    [InlineData("vertical-lr", AllInsets, "0,0,120,140")]
    [InlineData("vertical-rl", "right:5px;top:0;width:20px;height:10px", "95,0,20,10")]
    [InlineData("vertical-lr", "left:50%;top:50%;width:20px;height:10px", "60,70,20,10")]
    public void A_Child_Of_A_Vertical_Grid_Is_Placed_By_The_Grids_Width(string writingMode, string style, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "position:relative;display:grid;width:120px;height:140px;writing-mode:" + writingMode);
        Styled(grid, "width:20px;height:10px");
        var child = Styled(grid, "position:absolute;" + style);
        page.Layout();

        Assert.Equal(expected, Boxes(child));
    }

    /// <summary>
    /// CSS Grid §9.2: a box that is positioned out of a grid with no insets stands where it would as the only
    /// item, at the top left of the grid's content box, 9px in here, or where its alignment has it, and by its
    /// own margins from there. The <c>justify-items</c> and <c>align-items</c> of the grid did nothing for it,
    /// and its <c>align-self</c> moved it up from there, out of the grid.
    /// </summary>
    [Theory]
    [InlineData("", "", "9,9,20,10")]
    [InlineData("justify-items:center", "", "99,9,20,10")]
    [InlineData("justify-items:center", "justify-self:end", "189,9,20,10")]
    [InlineData("", "margin-left:6px;margin-top:4px", "15,13,20,10")]
    [InlineData("position:relative", "", "0,0,20,10")]
    [InlineData("height:60px", "justify-self:center;align-self:center", "99,34,20,10")]
    [InlineData("height:60px;justify-items:end;align-items:end", "", "189,59,20,10")]
    [InlineData("height:60px;align-items:center", "align-self:start", "9,9,20,10")]
    [InlineData("height:60px", "align-self:end;margin-bottom:4px", "9,55,20,10")]
    public void A_Box_Positioned_Out_Of_The_Grid_Stands_As_Its_Only_Item(string grid, string box, string expected)
    {
        var page = new LayoutTestPage("800px");
        var outer = Styled(page.Block, "position:relative;width:300px;height:200px");
        var gridBox = Styled(outer, "display:grid;width:200px;padding-left:9px;padding-right:9px;padding-top:9px;" + grid);
        Styled(Styled(gridBox, ""), "width:40px;height:10px");
        var positioned = Styled(gridBox, "position:absolute;" + Small + box);
        page.Layout();

        Assert.Equal(expected, Boxes(positioned));
    }

    /// <summary>
    /// It does so in a grid on a line, and in one in another grid or in a column, too, where it stood below the
    /// items before it.
    /// </summary>
    [Theory]
    [InlineData("", "display:inline-grid")]
    [InlineData("display:grid", "display:grid")]
    [InlineData("display:flex;flex-direction:column", "display:grid")]
    public void It_Stands_Over_The_First_Item_In_Any_Grid(string outer, string grid)
    {
        var page = new LayoutTestPage("800px");
        var gridBox = Styled(Styled(page.Block, "position:relative;width:300px;" + outer), "width:200px;" + grid);
        var first = Styled(gridBox, "width:40px;height:10px");
        Styled(gridBox, "width:40px;height:10px");
        var positioned = Styled(gridBox, "position:absolute;width:40px;height:10px");
        page.Layout();

        Assert.Equal(Boxes(first), Boxes(positioned));
    }
}
