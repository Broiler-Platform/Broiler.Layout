using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Grids with as many columns or rows as fit, <c>repeat(auto-fill, …)</c> and <c>repeat(auto-fit, …)</c>, the second
/// without those that no item is in, and without their gutters (CSS Grid §7.2.3).
/// </summary>
/// <remarks>
/// <para>
/// The engine did not lay out <c>auto-fit</c>, which most galleries and pages of cards have, and put such a grid in one
/// column with an item to a row. It did the same with <c>auto-fill</c> where an item was a form control or a table, or
/// aligned to a baseline.
/// </para>
/// <para>
/// A grid is 500px wide here, with 10px between its columns. A box is given as <c>left,top,width,height</c>, from the
/// top left of the page, where the grid is, and every number is Chromium 159's.
/// </para>
/// </remarks>
public sealed class GridAutoFitTests
{
    private const string Grid = "width:500px;column-gap:10px;";
    private const string Fixed = Grid + "grid-template-columns:repeat(auto-fit,100px);";
    private const string Shared = "repeat(auto-fit,minmax(100px,1fr))";

    /// <summary>
    /// Four columns of 100px fit. Two items share all of the width with <c>auto-fit</c>, and have two quarters of it with
    /// <c>auto-fill</c>. A column wider than the grid is there once.
    /// </summary>
    [Theory]
    [InlineData(Shared, "0,0,245,20 255,0,245,20")]
    [InlineData("repeat(auto-fill,minmax(100px,1fr))", "0,0,117.5,20 127.5,0,117.5,20")]
    [InlineData("repeat(auto-fit,100px)", "0,0,100,20 110,0,100,20")]
    [InlineData("repeat(auto-fit,20%)", "0,0,100,20 110,0,100,20")]
    [InlineData("repeat(auto-fit,40px 60px)", "0,0,40,20 50,0,60,20")]
    [InlineData("80px repeat(auto-fit,100px)", "0,0,80,20 90,0,100,20")]
    [InlineData("repeat(auto-fit,minmax(600px,1fr))", "0,0,600,20 0,20,600,20")]
    [InlineData("repeat(auto-fit,0px)", "0,0,0,20 10,0,0,20")]
    public void Columns_With_Nothing_In_Them_Are_Left_Out(string columns, string expected) =>
        Assert.Equal(expected, GridItems(Grid + "grid-template-columns:" + columns, "", ""));

    /// <summary>
    /// How many columns fit goes by the largest size of one, if that is a length and not less than its smallest, and else by
    /// its smallest: four in each of these. The item is in the last. One with no width and no gutter counts for a pixel, and
    /// there are 500 of them, so that the third is none of the implicit columns, which are 30px wide.
    /// </summary>
    [Theory]
    [InlineData("minmax(100px,50px)", "10px", "-2", "330,0,100,20")]
    [InlineData("minmax(50px,100px)", "10px", "-2", "330,0,100,20")]
    [InlineData("minmax(100px,auto)", "10px", "-2", "382.5,0,117.5,20")]
    [InlineData("minmax(20%,1fr)", "10px", "-2", "382.5,0,117.5,20")]
    [InlineData("0px", "0px", "3", "0,0,0,20")]
    public void Columns_Are_Counted_By_Their_Largest_Size(string column, string gap, string line, string expected) =>
        Assert.Equal(expected, GridItems(
            $"width:500px;column-gap:{gap};grid-template-columns:repeat(auto-fill,{column});grid-auto-columns:30px",
            "grid-column:" + line));

    /// <summary>What two columns of 100px and one gutter leave of the grid is shared by <c>justify-content</c>.</summary>
    [Theory]
    [InlineData("center", "145,0,100,20 255,0,100,20")]
    [InlineData("end", "290,0,100,20 400,0,100,20")]
    [InlineData("space-between", "0,0,100,20 400,0,100,20")]
    [InlineData("space-around", "72.5,0,100,20 327.5,0,100,20")]
    [InlineData("space-evenly", "96.7,0,100,20 303.3,0,100,20")]
    public void The_Columns_That_Are_Left_Are_Aligned(string alignment, string expected) =>
        Assert.Equal(expected, GridItems(Fixed + "justify-content:" + alignment, "", ""));

    /// <summary>
    /// An item keeps the columns it spans, and one in the fourth of them stands beside the first item where the two
    /// between are left out.
    /// </summary>
    [Theory]
    [InlineData("4", "110,0,100,20 0,20,100,20")]
    [InlineData("span 2", "0,0,210,20 220,0,100,20")]
    [InlineData("1 / -1", "0,0,430,20 0,20,100,20")]
    [InlineData("-2", "110,0,100,20 0,20,100,20")]
    [InlineData("span 3 / -1", "110,0,320,20 0,20,100,20")]
    [InlineData("7", "376.7,0,123.3,20 0,20,100,20")]
    public void Columns_An_Item_Is_In_Stay(string column, string expected) =>
        Assert.Equal(expected, GridItems(Fixed, "grid-column:" + column, ""));

    /// <summary>
    /// The same goes for rows, of which four of 40px fit in 200px. An item in the last of them comes right after the others.
    /// In a grid that is filled by the column, three items take both rows of 100px, and a second column.
    /// </summary>
    [Theory]
    [InlineData("height:200px;row-gap:5px;align-content:end;grid-template-rows:repeat(auto-fit,40px)", "0,115,500,20 0,160,500,20")]
    [InlineData("height:200px;row-gap:5px;align-content:end;grid-template-rows:repeat(auto-fill,40px)", "0,25,500,20 0,70,500,20")]
    [InlineData("height:200px;row-gap:5px;align-content:end;grid-template-rows:repeat(auto-fit,40px)", "0,70,500,20 0,115,500,20 0,160,500,20", "grid-row:-2")]
    [InlineData("height:100px;grid-auto-flow:column;grid-template-rows:repeat(auto-fit,minmax(40px,1fr))", "0,0,245,20 0,50,245,20 255,0,245,20", "")]
    public void Rows_With_Nothing_In_Them_Are_Left_Out(string rows, string expected, params string[] more) =>
        Assert.Equal(expected, GridItems(Grid + rows, ["", "", .. more]));

    /// <summary>The columns are counted anew for each width: four at 500px, two at 230px, and four again.</summary>
    [Fact]
    public void Each_Layout_Counts_The_Columns()
    {
        var page = new LayoutTestPage("500px");
        var grid = Styled(page.Block, "display:grid;column-gap:10px;row-gap:5px;grid-template-columns:" + Shared);
        var items = Enumerable.Range(0, 5).Select(_ => Styled(grid, "height:20px")).ToArray();

        foreach (var (width, expected) in new[]
        {
            ("500px", "0,0,117.5,20 127.5,0,117.5,20 255,0,117.5,20 382.5,0,117.5,20 0,25,117.5,20"),
            ("230px", "0,0,110,20 120,0,110,20 0,25,110,20 120,25,110,20 0,50,110,20"),
            ("500px", "0,0,117.5,20 127.5,0,117.5,20 255,0,117.5,20 382.5,0,117.5,20 0,25,117.5,20"),
        })
        {
            page.Block.Width = width;
            page.Layout();
            Assert.Equal((width, expected), (width, Boxes(items)));
        }
    }

    /// <summary>The columns of a right-to-left grid start at its right.</summary>
    [Fact]
    public void Columns_Run_From_The_Right_In_Right_To_Left_Text() =>
        Assert.Equal("400,0,100,20 290,0,100,20", GridItems(Fixed + "direction:rtl", "direction:rtl", "direction:rtl"));

    /// <summary>
    /// The lines around columns that are left out are all where those were, after the gutter of the first column. A child
    /// positioned between two of them has no width, and one from there to the padding edge has what is left of the grid.
    /// </summary>
    [Theory]
    [InlineData("3", "110,0,390,10")]
    [InlineData("1 / 3", "0,0,100,10")]
    [InlineData("2 / 5", "110,0,0,10")]
    [InlineData("1 / -1", "0,0,100,10")]
    [InlineData("8", "0,0,500,10")]
    public void A_Positioned_Child_Goes_By_The_Lines_Of_Columns_Left_Out(string column, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "position:relative;display:grid;" + Fixed);
        Styled(grid, "height:20px");
        var child = Styled(grid, "position:absolute;left:0px;right:0px;top:0px;height:10px;grid-column:" + column);
        page.Layout();

        Assert.Equal(expected, Boxes(child));
    }

    /// <summary>
    /// A name in the repeated part is that of a line in each repetition: the third <c>col</c> is the line of the third
    /// column. One beyond them all is a line of the implicit grid.
    /// </summary>
    [Fact]
    public void Names_Are_Repeated_With_The_Columns() =>
        Assert.Equal("0,0,430,20 220,20,100,20 475,20,25,20", GridItems(
            Grid + "grid-template-columns:[all-start] repeat(auto-fit,[col] 100px) [all-end]",
            "grid-column:all", "grid-column:3 col", "grid-column:col-end"));

    /// <summary>
    /// A grid that is as wide as its content, in a float, repeats its columns once, but as often as fits where it has a
    /// width, or a largest or smallest one, of 250px. Of the five columns in 400px it has the three that its items are in.
    /// </summary>
    [Theory]
    [InlineData("", "0,0,60,30 0,0,80,10 0,10,50,10 0,20,30,10")]
    [InlineData("max-width:250px", "0,0,200,10 0,0,80,10 70,0,50,10 140,0,30,10")]
    [InlineData("max-width:400px", "0,0,200,10 0,0,80,10 70,0,50,10 140,0,30,10")]
    [InlineData("min-width:250px", "0,0,250,10 0,0,80,10 70,0,50,10 140,0,30,10")]
    [InlineData("width:250px", "0,0,250,10 0,0,80,10 70,0,50,10 140,0,30,10")]
    public void A_Grid_As_Wide_As_Its_Content_Repeats_Once(string width, string expected)
    {
        var page = new LayoutTestPage("500px");
        var grid = Styled(Styled(page.Block, "float:left"), "display:grid;column-gap:10px;grid-template-columns:repeat(auto-fit,60px);" + width);
        var items = Array.ConvertAll([80, 50, 30], w => Styled(grid, $"width:{w}px;height:10px"));
        page.Layout();

        Assert.Equal(expected, Boxes([grid, .. items]));
    }

    /// <summary>
    /// With <c>auto-fill</c>, such a grid has as many columns as it takes to reach its <c>min-width</c>, and is as wide as
    /// they are, unless a <c>max-width</c> says how many fit. The minimum did not count, and a grid with one of 250px had
    /// that width, and the two columns that fit in there. Under <c>border-box</c>, it has the padding in it.
    /// </summary>
    [Theory]
    [InlineData("min-width:250px", 320, 220)]
    [InlineData("min-width:320px", 320, 220)]
    [InlineData("min-width:330px", 430, 330)]
    [InlineData("box-sizing:border-box;padding:0 10px;min-width:230px", 230, 110)]
    [InlineData("box-sizing:border-box;padding:0 10px;min-width:250px", 340, 220)]
    [InlineData("box-sizing:border-box;padding:0 10px;min-width:340px", 340, 220)]
    [InlineData("min-width:250px;max-width:450px", 430, 330)]
    public void Columns_Reach_The_Minimum_Of_A_Grid_As_Wide_As_Its_Content(string width, double expected, double last)
    {
        foreach (string box in (string[])["display:grid;float:left", "display:grid;position:absolute", "display:grid;width:fit-content",
            "display:grid;width:min-content", "display:inline-grid"])
        {
            var page = new LayoutTestPage("500px");
            var grid = Styled(page.Block, $"{box};column-gap:10px;grid-template-columns:repeat(auto-fill,100px);{width}");
            var item = Styled(grid, "height:10px;grid-column:-2");
            page.Layout();

            Assert.Equal((box, expected, last), (box, Math.Round(grid.Size.Width, 1), Math.Round(item.Location.X - grid.ClientLeft, 1)));
        }
    }

    /// <summary>
    /// The columns of vertical text run down the page, so it is its <c>min-height</c> that they reach, with the padding above
    /// and below them. A <c>min-width</c> makes no more of them.
    /// </summary>
    [Theory]
    [InlineData("min-height:250px", 320, 220)]
    [InlineData("min-height:330px", 430, 330)]
    [InlineData("box-sizing:border-box;padding:10px 0;min-height:230px", 230, 110)]
    [InlineData("box-sizing:border-box;padding:10px 0;min-height:250px", 340, 220)]
    [InlineData("min-height:250px;max-height:450px", 430, 330)]
    [InlineData("min-width:250px", 100, 0)]
    public void Columns_Of_Vertical_Text_Reach_Its_Minimum_Height(string limits, double expected, double last)
    {
        foreach (string box in (string[])["display:grid", "display:grid;float:left", "display:grid;position:absolute",
            "display:grid;height:fit-content", "display:inline-grid"])
        {
            var page = new LayoutTestPage("500px");
            var grid = Styled(page.Block, "writing-mode:vertical-rl;"
                + $"{box};column-gap:10px;grid-template-columns:repeat(auto-fill,100px);{limits}");
            var item = Styled(grid, "writing-mode:vertical-rl;width:10px;grid-column:-2");
            page.Layout();

            Assert.Equal((box, expected, last), (box, Math.Round(grid.ActualBottom - grid.Location.Y, 1),
                Math.Round(item.Location.Y - grid.ClientTop, 1)));
        }
    }

    /// <summary>The text of a card wraps in its column, and all cards of a row are as tall as the tallest.</summary>
    [Fact]
    public void Cards_Are_Laid_Out_In_Their_Columns()
    {
        var page = new LayoutTestPage("480px");
        var grid = Styled(page.Block, "display:grid;column-gap:10px;grid-template-columns:repeat(auto-fit,minmax(150px,1fr))");
        var text = Styled(grid, "");
        Words(text, "aaaa bbbb cccc dddd eeee ffff gggg hhhh");
        var word = Styled(grid, "");
        Words(word, "aa");
        var flex = Styled(grid, "display:flex;justify-content:flex-end");
        var box = Styled(flex, "width:30px;height:10px");
        page.Layout();

        Assert.Equal("0,0,153.3,32 163.3,0,153.3,32 326.7,0,153.3,32 450,0,30,10", Boxes(text, word, flex, box));
    }

    /// <summary>
    /// Whatever the first item is, it is in the first column, and the second beside it. With each of these the grid was
    /// one column, 500px wide, as with <c>auto-fill</c> with a control, a table or a baseline.
    /// </summary>
    [Theory]
    [InlineData("div", "align-self:baseline;height:16px", 16)]
    [InlineData("div", "overflow:auto;height:12px", 12)]
    [InlineData("div", "display:flex", 20)]
    [InlineData("div", "display:table", 20)]
    [InlineData("button", "", 20)]
    [InlineData("textarea", "height:12px;width:100%", 12)]
    public void An_Item_Of_Any_Kind_Has_A_Column(string tag, string style, int height)
    {
        foreach (var (repeat, width, second) in new[] { ("auto-fit", "245", "255"), ("auto-fill", "117.5", "127.5") })
        {
            var page = new LayoutTestPage("800px");
            var grid = Styled(page.Block, $"display:grid;{Grid}grid-template-columns:repeat({repeat},minmax(100px,1fr))");
            var item = new CssBox(grid, new HtmlTag(tag, false, null), new Uri("file:///grid.html")) { Display = CssConstants.Block };
            Style(item, style);
            var other = Styled(grid, "height:20px");
            page.Layout();

            Assert.Equal((repeat, $"0,0,{width},{height} {second},0,{width},20"), (repeat, Boxes(item, other)));
        }
    }
}
