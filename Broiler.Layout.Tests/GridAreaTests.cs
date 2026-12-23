using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Grids whose areas have names, by <c>grid-template-areas</c> (CSS Grid §7.3), or by the strings of <c>grid-template</c> and
/// <c>grid</c> (§7.4), and the items that name them.
/// </summary>
/// <remarks>
/// <para>
/// The engine did not know <c>grid-template-areas</c>. An item in <c>grid-area: main</c> went to the next free cell, or below
/// the items before it, as wide as the grid.
/// </para>
/// <para>
/// A box is given as <c>left,top,width,height</c>, from the top left of the page, where the grid is, and every number is
/// Chromium 159's.
/// </para>
/// </remarks>
public sealed class GridAreaTests
{
    private const string PageAreas = "grid-template-areas:\"head head\" \"side main\" \"foot foot\";grid-template-columns:100px 1fr;";

    /// <summary>
    /// A page with a header and a footer over both columns, and its main part beside a sidebar that comes after it in the
    /// document, at each width it is laid out at, and mirrored in right-to-left text.
    /// </summary>
    [Fact]
    public void A_Page_Has_Its_Parts_In_Their_Areas()
    {
        foreach (string direction in new[] { "ltr", "rtl" })
        {
            var page = new LayoutTestPage("400px");
            var grid = Styled(page.Block, $"display:grid;direction:{direction};" + PageAreas);
            var parts = Array.ConvertAll(["head", "main", "side", "foot"], name =>
                Styled(grid, $"direction:{direction};grid-area:{name};height:{(name == "main" ? 50 : 20)}px"));

            foreach (int width in new[] { 400, 250, 400 })
            {
                page.Block.Width = width + "px";
                page.Layout();

                var (side, main) = direction == "ltr" ? (0, 100) : (width - 100, 0);
                Assert.Equal((direction, $"0,0,{width},20 {main},20,{width - 100},50 {side},20,100,20 0,70,{width},20"), (direction, Boxes(parts)));
            }
        }
    }

    /// <summary>
    /// Each string is a row, and dots are a cell without a name. Where the strings differ in length, or the cells of a name
    /// make no rectangle, there are no areas, and items that name some are in the implicit column after the first.
    /// </summary>
    [Theory]
    [InlineData("\"a b\"", "0,0,150,20 150,0,150,20")]
    [InlineData("\"b a\"", "150,0,150,20 0,0,150,20")]
    [InlineData("\"a\" \"b\"", "0,0,300,20 0,20,300,20")]
    [InlineData("'a b'", "0,0,150,20 150,0,150,20")]
    [InlineData("\"a\tb\"", "0,0,150,20 150,0,150,20")]
    [InlineData("\"a . b\"", "0,0,100,20 200,0,100,20")]
    [InlineData("\"a...b\"", "0,0,100,20 200,0,100,20")]
    [InlineData("\"a a\" \"b .\"", "0,0,300,20 0,20,150,20")]
    [InlineData("\"a b\" \"b a\"", "150,0,150,20 150,0,150,20")]
    [InlineData("\"a b\" \"a a\"", "150,0,150,20 150,0,150,20")]
    [InlineData("\"a a\" \"b b\" \"a a\"", "150,0,150,20 150,0,150,20")]
    [InlineData("\"a b\" \"a\"", "150,0,150,20 150,0,150,20")]
    [InlineData("\"a\" \"a b\"", "150,0,150,20 150,0,150,20")]
    [InlineData("\"a,b\"", "150,0,150,20 150,0,150,20")]
    [InlineData("\"\"", "150,0,150,20 150,0,150,20")]
    [InlineData("none", "150,0,150,20 150,0,150,20")]
    public void Items_Are_In_The_Areas_They_Name(string areas, string expected) =>
        Assert.Equal(expected, GridItems("width:300px;grid-template-areas:" + areas, "grid-area:a", "grid-area:b"));

    /// <summary>
    /// The explicit grid is as large as the larger of its template and its areas (§7.1): the last of three columns, of 70px,
    /// is there with two areas, and areas that go on after a template of one column are as wide as implicit columns. Its last
    /// line, -1, comes after both.
    /// </summary>
    [Theory]
    [InlineData("grid-template-areas:\"a b\";grid-template-columns:50px 60px 70px;grid-template-rows:30px 40px", "50,0,60,20 50,30,130,20", "grid-area:b", "grid-column:-1 / -3")]
    [InlineData("grid-template-areas:\"a b c\" \"d d d\";grid-template-columns:50px;grid-auto-columns:80px;grid-auto-rows:25px", "50,0,80,20 0,25,210,20 50,50,160,20", "grid-area:b", "grid-area:d", "grid-column:-1 / -3")]
    [InlineData("grid-template-areas:\"a a\" \"b c\"", "0,20,200,20 0,0,200,20 200,0,200,20", "grid-area:b", "", "")]
    public void The_Grid_Has_The_Tracks_Of_Its_Template_And_Of_Its_Areas(string grid, string expected, params string[] items) =>
        Assert.Equal(expected, GridItems("width:400px;" + grid, items));

    /// <summary>
    /// The lines around an area <c>b</c> are called <c>b-start</c> and <c>b-end</c>, for any item to name, and <c>b</c> alone is
    /// the one on the side it is given for. All lines after the explicit grid have every name.
    /// </summary>
    [Theory]
    [InlineData("b", "50,0,60,20")]
    [InlineData("b-start / c-end", "50,0,130,20")]
    [InlineData("a / b", "0,0,110,20")]
    [InlineData("auto / b", "50,0,60,20")]
    [InlineData("span 2 / b", "0,0,110,20")]
    [InlineData("b / span 2", "50,0,130,20")]
    [InlineData("c-start / a-end", "50,0,60,20")]
    [InlineData("-1 b-start", "50,0,60,20")]
    [InlineData("2 b-start", "290,0,30,20")]
    [InlineData("spanish", "180,0,80,20")]
    [InlineData("zz", "290,0,30,20")]
    [InlineData("zz / b", "110,0,180,20")]
    [InlineData("b / zz", "50,0,240,20")]
    [InlineData("span 2 / zz", "180,0,110,20")]
    [InlineData("B", "290,0,30,20")]
    public void Areas_Name_The_Lines_Around_Them(string column, string expected) =>
        Assert.Equal(expected, GridItems(
            "width:400px;grid-template-areas:\"a b c spanish\";grid-template-columns:50px 60px 70px 80px;grid-auto-columns:30px",
            "grid-column:" + column));

    /// <summary>
    /// A line of the template with the name of an area's line counts first where it comes before that, and a name given for
    /// one side of an item after another shorthand of it is that of the one side alone.
    /// </summary>
    [Theory]
    [InlineData("grid-area:b", "0,0,110,20")]
    [InlineData("grid-area:b;grid-column-end:c", "0,0,180,20")]
    [InlineData("grid-column-start:c;grid-area:b", "0,0,110,20")]
    [InlineData("grid-column:b;grid-column-start:auto", "50,0,60,20")]
    [InlineData("grid-column-start:b", "0,0,50,20")]
    [InlineData("grid-column-end:b", "50,0,60,20")]
    [InlineData("grid-area:1 / b", "0,0,110,20")]
    public void A_Name_Is_That_Of_The_First_Line_That_Has_It(string item, string expected) =>
        Assert.Equal(expected, GridItems(
            "width:400px;grid-template-areas:\"a b c\";grid-template-columns:[b-start] 50px 60px 70px [b-end]", item));

    /// <summary>
    /// Whatever it is, a name alone in <c>grid-area</c> is that of all four sides: one that starts with a hyphen, or with the
    /// letters of <c>span</c>, was that of the row alone. One with a number is only what it is given for.
    /// </summary>
    [Theory]
    [InlineData("-x", "0,0,50,20")]
    [InlineData("spanish", "50,0,60,20")]
    [InlineData("--y", "50,20,60,20")]
    [InlineData("spanish-end 1", "0,20,50,20")]
    public void Any_Name_Stands_For_All_Four_Sides(string area, string expected) =>
        Assert.Equal(expected, GridItems(
            "width:300px;grid-template-areas:\"-x spanish\" \"a --y\";grid-template-columns:50px 60px;grid-template-rows:20px 20px",
            "grid-area:" + area));

    /// <summary>
    /// <c>grid-template</c> and <c>grid</c> give the strings of the areas with the sizes of the rows and the names of the lines
    /// around them, and the columns after a slash. Strings that make no areas make the whole value invalid.
    /// </summary>
    [Theory]
    [InlineData("grid-template:\"h h\" 30px \"s m\" auto / 100px 1fr", "0,0,400,20 100,30,300,20 0,30,100,20")]
    [InlineData("grid-template:[t] \"h h\" 30px [u v] \"s m\" 40px [w] / [l] 100px [c] 1fr [r]", "0,0,400,20 100,30,300,20 0,30,100,20")]
    [InlineData("grid-template:\"h h\" minmax(30px, auto) \"s m\" / 100px", "0,0,400,20 100,30,300,20 0,30,100,20")]
    [InlineData("grid:\"h h\" \"s m\" 25px", "0,0,400,20 200,20,200,20 0,20,200,20")]
    [InlineData("grid-template:\"h h\" 30px \"s\" / 1fr", "200,0,200,20 200,0,200,20 200,0,200,20")]
    [InlineData("grid-template-areas:\"m s\" \"h h\";grid-template:30px / 40px 50px", "245,30,155,20 245,30,155,20 245,30,155,20")]
    public void Shorthands_Draw_The_Areas(string grid, string expected) =>
        Assert.Equal(expected, GridItems("width:400px;" + grid, "grid-area:h", "grid-area:m", "grid-area:s"));

    /// <summary>
    /// What a shorthand sets: the rows with their names and sizes, <c>auto</c> for one without, the columns, and the areas,
    /// which one without strings resets. <c>grid</c> resets the implicit tracks as well. An invalid value sets nothing.
    /// </summary>
    [Theory]
    [InlineData("grid-template", "\"a b\" 20px [x] \"c d\"/1fr 2fr", "20px [x] auto", "1fr 2fr", "\"a b\" \"c d\"", "7px")]
    [InlineData("grid-template", "[x] \"a\" [y] [z] 'b' 30px [w]", "[x] auto [y] [z] 30px [w]", "none", "\"a\" 'b'", "7px")]
    [InlineData("grid", "\"a b\" 20px", "20px", "none", "\"a b\"", "auto")]
    [InlineData("grid", "1px / 2px", "1px", "2px", "none", "auto")]
    [InlineData("grid-template", "none", "none", "none", "none", "7px")]
    [InlineData("grid-template", "\"a b\" 20px 30px", "5px", "6px", "\"o\"", "7px")]
    [InlineData("grid-template", "20px \"a b\"", "5px", "6px", "\"o\"", "7px")]
    [InlineData("grid", "\"a b\" / ", "5px", "6px", "\"o\"", "7px")]
    [InlineData("grid", "\"a b", "5px", "6px", "\"o\"", "7px")]
    [InlineData("grid-template-areas", "\"a b\" \"b a\"", "5px", "6px", "\"o\"", "7px")]
    public void A_Shorthand_Sets_What_It_Stands_For(
        string property, string value, string rows, string columns, string areas, string autoRows)
    {
        var box = Styled(new LayoutTestPage("800px").Block,
            "grid-template-rows:5px;grid-template-columns:6px;grid-template-areas:\"o\";grid-auto-rows:7px");
        CssUtils.SetPropertyValue(box, property, value);

        Assert.Equal((rows, columns, areas, autoRows), (box.GridTemplateRows, box.GridTemplateColumns,
            CssUtils.GetPropertyValue(box, "grid-template-areas"), box.GridAutoRows));
    }

    /// <summary>
    /// A child positioned in an area has that for its containing block, between the lines it names, and the padding edge on a
    /// side it does not name.
    /// </summary>
    [Theory]
    [InlineData("b", "100,0,200,50")]
    [InlineData("a", "0,0,100,50")]
    [InlineData("auto / b", "100,0,200,75")]
    [InlineData("1 / a / 2 / b", "0,0,300,50")]
    public void A_Positioned_Child_Is_In_The_Area_It_Names(string area, string expected)
    {
        var page = new LayoutTestPage("400px");
        var grid = Styled(page.Block, "display:grid;position:relative;row-gap:5px;grid-template-areas:\"a b\";"
            + "grid-template-columns:100px 200px;grid-template-rows:50px");
        Styled(grid, "grid-row:2;height:20px");
        var child = Styled(grid, "position:absolute;left:0px;right:0px;top:0px;bottom:0px;grid-area:" + area);
        page.Layout();

        Assert.Equal(expected, Boxes(child));
    }

    /// <summary>
    /// A grid as wide as its content is as wide as its areas are: a third over both columns shares what it needs more than
    /// they have, and an area with nothing in it has the width of an implicit column.
    /// </summary>
    [Theory]
    [InlineData("grid-template-areas:\"a b c d\";grid-template-columns:40px;grid-auto-columns:30px", "0,0,130,10 0,0,40,10 40,0,30,10 70,0,30,10")]
    [InlineData("grid-template-areas:\"a b\" \"c c\";column-gap:10px", "0,0,100,20 0,0,50,10 60,0,40,10 0,10,100,10")]
    [InlineData("grid-template-areas:\"a b c\";align-items:baseline", "0,0,170,10 0,0,40,10 40,0,30,10 70,0,100,10")]
    [InlineData("grid-template-areas:\"a b c d\";grid-template-columns:40px;grid-auto-columns:minmax(30px,auto)", "0,0,200,10 0,0,40,10 40,0,30,10 70,0,100,10")]
    public void A_Grid_As_Wide_As_Its_Content_Has_All_Its_Areas(string areas, string expected)
    {
        var page = new LayoutTestPage("400px");
        var grid = Styled(Styled(page.Block, "float:left"), "display:grid;" + areas);
        var items = Array.ConvertAll([("a", 40), ("b", 30), ("c", 100)], item =>
        {
            var box = Styled(grid, "grid-area:" + item.Item1);
            Styled(box, $"width:{item.Item2}px;height:10px");
            return box;
        });
        page.Layout();

        Assert.Equal(expected, Boxes([grid, .. items]));
    }

    /// <summary>
    /// What is in an area is laid out there: a column flex container fills the height that a row of <c>1fr</c> leaves, and text
    /// wraps beside a navigation that is as wide as its longest line.
    /// </summary>
    [Fact]
    public void Items_Are_Laid_Out_In_Their_Areas()
    {
        var page = new LayoutTestPage("400px");
        var grid = Styled(page.Block, "display:grid;height:200px;" + PageAreas.Replace("100px 1fr", "auto 1fr") + "grid-template-rows:auto 1fr");
        var head = Styled(grid, "grid-area:head;display:flex;justify-content:space-between");
        Styled(head, "width:50px;height:20px");
        var last = Styled(head, "width:60px;height:20px");
        var main = Styled(grid, "grid-area:main;display:flex;flex-direction:column");
        var text = Styled(main, "");
        Words(text, "aaaaaaaaaa bbbbbbbbbb cccccccccc dddddddddd eeeeeeeeee");
        var rest = Styled(main, "flex-grow:1");
        var side = Styled(grid, "grid-area:side");
        Words(side, "aaaa bbbb");
        page.Layout();

        Assert.Equal("340,0,60,20 72,20,328,180 72,20,328,32 72,52,328,148 0,20,72,180", Boxes(last, main, text, rest, side));
    }

    /// <summary>
    /// Areas are laid out as they are drawn whatever is in them. An item on a baseline had the grid laid out as one column.
    /// </summary>
    [Fact]
    public void An_Item_On_A_Baseline_Is_In_Its_Area() =>
        Assert.Equal("100,0,140,20 0,0,100,20", GridItems(
            "width:240px;grid-template-areas:\"a b\";grid-template-columns:100px 1fr", "grid-area:b;align-self:baseline", "grid-area:a"));

    /// <summary>
    /// The box fix-up in Broiler.HTML puts a block-level image into an anonymous block, which is the item then. That is
    /// where the image is placed, also where the lines have no names: it was in the next free cell.
    /// </summary>
    [Theory]
    [InlineData("grid-area:b", "grid-area:a", "100,0,300,20 0,0,100,20")]
    [InlineData("grid-column:2;grid-row:2", "grid-column:1 / 3", "100,20,300,20 0,0,400,20")]
    public void An_Image_Is_In_The_Area_It_Names(string first, string second, string expected)
    {
        var page = new LayoutTestPage("400px");
        var grid = Styled(page.Block, "display:grid;grid-template-areas:\"a b\";grid-template-columns:100px 1fr");
        var items = Array.ConvertAll([first, second], style =>
        {
            var image = new CssBoxImage(grid, new HtmlTag("img", true, null), new Uri("file:///grid.html")) { Display = CssConstants.Block };
            Style(image, "width:30px;height:20px;" + style);
            return image;
        });

        FlexGridItemBlockification.Generate(page.Root);

        foreach (var image in items)
        {
            image.ParentBox = CssBoxHelper.CreateBlock(grid, new Uri("file:///grid.html"), null, image);
            image.Display = CssConstants.Inline;
        }

        page.Layout();

        Assert.Equal(expected, Boxes(Array.ConvertAll(items, image => image.ParentBox!)));
    }
}
