using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.MeasuredBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// The columns of a right-to-left grid go from its right (CSS Grid §9), and what is too wide, for the
/// grid's container, for the grid or for its area, reaches out at the left.
/// </summary>
/// <remarks>
/// The numbers are <c>left..right</c> on the page, measured in Chromium 159. The grids are in a block
/// 300px wide, at the left of the page.
/// </remarks>
public sealed class GridTextDirectionTests
{
    /// <summary>
    /// Control, which passes before and after: columns that fit, and ones too wide for the grid, in
    /// either direction.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("rtl", "50px 60px 70px", "250..300 190..250 120..190")]
    [InlineData("rtl", "200px 200px 200px", "100..300 -100..100 -300..-100")]
    [InlineData("ltr", "50px 60px 70px", "0..50 50..110 110..180")]
    [InlineData("ltr", "200px 200px 200px", "0..200 200..400 400..600")]
    public void Control_Columns_Go_From_The_Start_Of_The_Text(string direction, string columns, string places) =>
        Assert.Equal(places, Items(direction, $"grid-template-columns:{columns}", "", "", ""));

    /// <summary>
    /// CSS Box Alignment 3 §4.2: <c>left</c> and <c>right</c> are the same sides in either direction,
    /// and <c>start</c> and <c>end</c> those of the text.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("start", "0..50 50..110", "250..300 190..250")]
    [InlineData("end", "190..240 240..300", "60..110 0..60")]
    [InlineData("left", "0..50 50..110", "60..110 0..60")]
    [InlineData("right", "190..240 240..300", "250..300 190..250")]
    [InlineData("center", "95..145 145..205", "155..205 95..155")]
    [InlineData("safe center", "95..145 145..205", "155..205 95..155")]
    [InlineData("space-between", "0..50 240..300", "250..300 0..60")]
    public void Justify_Content_Aligns_The_Columns(string justifyContent, string ltr, string rtl)
    {
        Assert.Equal(ltr, Items("ltr", $"grid-template-columns:50px 60px;justify-content:{justifyContent}", "", ""));
        Assert.Equal(rtl, Items("rtl", $"grid-template-columns:50px 60px;justify-content:{justifyContent}", "", ""));
    }

    /// <summary>
    /// A grid in a box as wide as its content is as wide as its columns, and leaves nothing to align them
    /// in. The layout makes some of these narrower, one in an inline-block or a table cell as wide as its
    /// widest item. Its columns are at the start of the text all the same, and so where browsers have
    /// them, and not beside the box, where they would be if they were aligned in it. In a right-to-left
    /// cell they had been, at the left of the page.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "center", "0..20 80..100")]
    [InlineData("ltr", "end", "0..20 80..100")]
    [InlineData("rtl", "center", "280..300 200..220")]
    [InlineData("rtl", "end", "280..300 200..220")]
    public void Columns_Of_A_Grid_As_Wide_As_They_Are_Go_From_The_Start(string direction, string justifyContent, string places)
    {
        foreach (string around in (string[])["display:inline-block;vertical-align:top", "display:flex", "display:flex;width:100px", "display:table"])
        {
            var page = new LayoutTestPage("1024px");
            var box = Add(Add(page.Block, $"width:300px;direction:{direction}"), around);

            if (around == "display:table")
                box = Add(Add(box, "display:table-row"), "display:table-cell");

            var grid = Add(box, $"display:grid;grid-template-columns:80px 40px 70px;justify-content:{justifyContent}");
            var items = Enumerable.Range(0, 2).Select(_ => Add(grid, "width:20px;height:10px")).ToArray();

            page.Layout();

            Assert.Equal(places, Across(items));
        }
    }

    /// <summary>
    /// An item of 40px and one of 140px in columns of 100px. The one too wide for its column was at the
    /// column's left whatever its alignment and the direction.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("normal", "0..40 100..240", "260..300 60..200")]
    [InlineData("start", "0..40 100..240", "260..300 60..200")]
    [InlineData("end", "60..100 60..200", "200..240 100..240")]
    [InlineData("left", "0..40 100..240", "200..240 100..240")]
    [InlineData("right", "60..100 60..200", "260..300 60..200")]
    [InlineData("center", "30..70 80..220", "230..270 80..220")]
    [InlineData("safe end", "60..100 100..240", "200..240 60..200")]
    public void An_Item_Is_Aligned_In_Its_Column(string justifySelf, string ltr, string rtl)
    {
        foreach (var (direction, places) in ((string, string)[])[("ltr", ltr), ("rtl", rtl)])
        {
            Assert.Equal(places, Items(direction, "grid-template-columns:100px 100px;grid-template-rows:20px",
                $"width:40px;justify-self:{justifySelf}", $"width:140px;justify-self:{justifySelf}"));
        }
    }

    /// <summary>
    /// So is one without a width that cannot be narrower than it is, here by a box of 150px in it or by
    /// its <c>min-width</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("start", "0..150 0..150 0..130", "150..300 150..300 170..300")]
    [InlineData("end", "-50..100 -50..100 -30..100", "200..350 200..350 200..330")]
    [InlineData("center", "-25..125 -25..125 -15..115", "175..325 175..325 185..315")]
    public void An_Item_That_Has_To_Be_Too_Wide_Is_Aligned(string justifyItems, string ltr, string rtl)
    {
        foreach (var (direction, places) in ((string, string)[])[("ltr", ltr), ("rtl", rtl)])
        {
            var (page, grid) = Grid(direction, $"grid-template-columns:100px 100px;grid-template-rows:20px 20px;justify-items:{justifyItems}");
            var item = Add(grid, "grid-column:1");
            var inner = Add(item, "width:150px;height:10px");
            var held = Add(grid, "grid-column:1;min-width:130px;height:10px");

            page.Layout();

            Assert.Equal(places, Across(item, inner, held));
        }
    }

    /// <summary>
    /// One whose line browsers break to make it fit is as long as the line here, too wide by the layout's
    /// own doing. It is at the start, and its content begins where it does in browsers: aligned by that
    /// width, it would begin 30px out of the column. In right-to-left text it began at the column's left.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "end", "0..60")]
    [InlineData("ltr", "center", "0..60")]
    [InlineData("rtl", "end", "240..300")]
    [InlineData("rtl", "center", "240..300")]
    public void An_Item_That_Could_Be_Narrower_Is_At_The_Start(string direction, string justifyItems, string places)
    {
        var (page, grid) = Grid(direction, $"grid-template-columns:100px 60px;grid-template-rows:30px;justify-items:{justifyItems}");
        var item = Add(grid);
        var first = Add(item, "display:inline-block;vertical-align:top;width:60px;height:10px");
        Add(item, "display:inline-block;vertical-align:top;width:70px;height:10px");

        page.Layout();

        Assert.Equal(places, Across(first));
    }

    /// <summary>
    /// <c>start</c> and <c>end</c> go by the direction of the grid, and <c>self-start</c> and
    /// <c>self-end</c> by that of the item. All four went by the item's.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "rtl", "start", "0..40")]
    [InlineData("ltr", "rtl", "self-start", "60..100")]
    [InlineData("rtl", "ltr", "end", "200..240")]
    [InlineData("rtl", "ltr", "self-end", "260..300")]
    [InlineData("rtl", "ltr", "normal", "260..300")]
    public void An_Item_Of_The_Other_Direction_Is_Aligned_By_The_Grid(string direction, string own, string justifySelf, string places) =>
        Assert.Equal(places, Items(direction, "grid-template-columns:100px 100px;grid-template-rows:20px",
            $"width:40px;direction:{own};justify-self:{justifySelf}"));

    /// <summary>
    /// <c>auto</c> margins take the room beside the item, and where there is none the item is at the
    /// start of its column, whatever its alignment.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("margin-left:auto;margin-right:auto", "30..70 100..240", "230..270 60..200")]
    [InlineData("margin-left:auto", "60..100 100..240", "260..300 60..200")]
    [InlineData("margin-right:auto", "0..40 100..240", "200..240 60..200")]
    [InlineData("margin-left:7px;margin-right:5px", "55..95 55..195", "207..247 107..247")]
    public void Margins_Come_Before_The_Alignment(string margins, string ltr, string rtl)
    {
        foreach (var (direction, places) in ((string, string)[])[("ltr", ltr), ("rtl", rtl)])
        {
            Assert.Equal(places, Items(direction, "grid-template-columns:100px 100px;grid-template-rows:20px;justify-items:end",
                $"width:40px;{margins}", $"width:140px;{margins}"));
        }
    }

    /// <summary>
    /// An item that would fill its column is held to its own <c>min-width</c> and <c>max-width</c>, and
    /// is then at the column's start, with its content at its own. It filled the column, and its content
    /// was laid out in the width it should have had.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "min-width:130px", "0..130 0..20")]
    [InlineData("rtl", "min-width:130px", "170..300 280..300")]
    [InlineData("ltr", "max-width:40px", "0..40 0..20")]
    [InlineData("rtl", "max-width:40px", "260..300 280..300")]
    [InlineData("rtl", "max-width:50%", "250..300 280..300")]
    public void An_Item_Held_To_A_Width_Is_At_The_Start(string direction, string style, string places)
    {
        var (page, grid) = Grid(direction, "grid-template-columns:100px 100px;grid-template-rows:20px");
        var item = Add(grid, style);
        var inner = Add(item, "width:20px;height:10px");

        page.Layout();

        Assert.Equal(places, Across(item, inner));
    }

    /// <summary>
    /// Control, which passes before and after: a grid without a template is one column, as wide as its
    /// widest item, 400px here. Its items are at the right of it, too, and it reaches out at the left.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Grid_Of_One_Column_Has_Its_Items_At_The_Right()
    {
        Assert.Equal("250..300 233..293 -100..300 -100..300", Items("rtl", "", "width:50px", "width:60px;margin-right:7px", "", "width:400px"));
        Assert.Equal("0..50 7..67 0..400 0..400", Items("ltr", "", "width:50px", "width:60px;margin-left:7px", "", "width:400px"));
    }

    /// <summary>
    /// A positioned item is held by its grid area, and that goes with the grid when it is moved, as an
    /// inline grid is to its place on a line. With both insets and a width it keeps to the right one.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid", "", "3..23 206..226 219..239 209..229")]
    [InlineData("inline-grid", "width:300px", "3..23 206..226 219..239 209..229")]
    [InlineData("inline-grid", "width:240px", "63..83 206..226 219..239 209..229")]
    public void A_Positioned_Item_Is_Held_By_Its_Area(string display, string style, string places)
    {
        var page = new LayoutTestPage("1024px");
        var block = Add(page.Block, "width:300px;direction:rtl");
        var grid = Add(block, $"display:{display};vertical-align:top;position:relative;grid-template-columns:60px 80px;grid-template-rows:30px;{style}");
        var inGrid = Add(grid, "position:absolute;left:3px;width:20px;height:5px");
        var inColumn = Add(grid, "position:absolute;grid-column:2;right:14px;width:20px;height:5px");
        var atRest = Add(grid, "position:absolute;grid-column:2;width:20px;height:5px;margin-right:1px");
        var byBoth = Add(grid, "position:absolute;grid-column:2;left:5px;right:11px;width:20px;height:5px");

        for (int i = 0; i < 2; i++)
        {
            page.Layout();
            Assert.Equal(places, Across(inGrid, inColumn, atRest, byBoth));
        }
    }

    /// <summary>
    /// A positioned child of the grid it is positioned in is aligned in all of it, with its padding, and
    /// is there in each layout: one with a <c>bottom</c> is laid out again once the grid has its height.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "center", "151..161")]
    [InlineData("rtl", "center", "139..149")]
    [InlineData("ltr", "end", "302..312")]
    [InlineData("rtl", "end", "-12..-2")]
    public void A_Positioned_Child_Is_Aligned_In_Its_Grid(string direction, string justifyItems, string places)
    {
        foreach (string columns in (string[])["none", "100px 100px"])
        {
            var (page, grid) = Grid(direction,
                $"position:relative;width:300px;padding-right:12px;grid-template-columns:{columns};justify-items:{justifyItems}");
            Add(grid, "width:20px;height:30px");
            var box = Add(grid, "position:absolute;bottom:-6px;width:10px;height:5px");

            for (int i = 0; i < 2; i++)
            {
                page.Layout();
                Assert.Equal(places, Across(box));
                Assert.Equal("31..36", Down(box));
            }
        }
    }

    /// <summary>
    /// A fixed child is placed in the viewport, wherever the grid is and however that is aligned: here at
    /// the right of its block, or at the end of a grid it is in. It was placed from the grid.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "", "right:0", "239..300 7..17 2..12")]
    [InlineData("rtl", "", "right:0", "239..300 7..17 2..12")]
    [InlineData("ltr", "display:grid;width:32px;justify-items:end", "", "-29..32 7..17 2..12")]
    [InlineData("rtl", "display:grid;width:32px;justify-items:end", "", "268..329 7..17 2..12")]
    public void A_Fixed_Child_Is_Placed_In_The_Viewport(string direction, string around, string style, string places)
    {
        var page = new LayoutTestPage("1024px");
        var block = Add(Add(page.Block, $"position:relative;width:300px;direction:{direction}"), around);
        var grid = Add(block, $"position:absolute;width:61px;display:grid;grid-template-columns:20px 30px;{style}");
        var box = Add(grid, "position:fixed;left:7px;top:2px;width:10px;height:10px");
        Add(grid, "height:7px");

        page.Layout();

        Assert.Equal(places, $"{Across(grid, box)} {Down(box)}");
    }

    private static string Items(string direction, string style, params string[] styles)
    {
        var (page, grid) = Grid(direction, style);
        var items = styles.Select(item => Add(grid, "height:10px;" + item)).ToArray();

        page.Layout();

        return Across(items);
    }

    private static (LayoutTestPage Page, CssBox Grid) Grid(string direction, string style)
    {
        var page = new LayoutTestPage("1024px");
        return (page, Add(Add(page.Block, $"width:300px;direction:{direction}"), "display:grid;" + style));
    }
}
