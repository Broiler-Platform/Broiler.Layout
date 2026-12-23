using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// With native zoom, the tracks of a grid and the gaps of grids and flex containers are zoomed, wherever layout reads them.
/// </summary>
/// <remarks>
/// <para>
/// They went without the <c>zoom</c>, unless they are in a unit that goes by the font. In a block with <c>zoom: 2</c>, the
/// first column of <c>grid-template-columns: 50px 1fr</c> was 50px wide, where browsers make it 100px wide, and
/// <c>gap: 10px</c> was 10px.
/// </para>
/// <para>
/// Each page is laid out twice, to the same boxes. They are Chromium 159's, with the same markup. Where nothing else is said,
/// the container is 100px wide in a block with <c>zoom: 2</c>, so 200px on the page.
/// </para>
/// </remarks>
public sealed class ZoomTracksAndGapsTests
{
    private const string Grid = "display:grid;width:100px;";
    private const string Row = "display:flex;width:100px;";
    private const string Column = "display:flex;flex-direction:column;width:100px;";

    private readonly LayoutTestPage _page = new("1000px", scalesFont: true);

    /// <summary>
    /// A column in an absolute unit or in <c>rem</c> is zoomed. One in <c>em</c> goes by the font and a percentage by the grid, which
    /// have the zoom.
    /// </summary>
    [Theory]
    [InlineData("50px 1fr", "0+100 100+100")]
    [InlineData("3rem 1fr", "0+96 96+104")]
    [InlineData("0.5in 1fr", "0+96 96+104")]
    [InlineData("[a] 20px [b] 30px [c]", "0+40 40+60")]
    [InlineData("repeat(2,30px)", "0+60 60+60")]
    [InlineData("minmax(50px,1fr) 3fr", "0+100 100+100")]
    [InlineData("minmax(20px,40px) 1fr", "0+80 80+120")]
    [InlineData("3em 1fr", "0+96 96+104")]
    [InlineData("25% 1fr", "0+50 50+150")]
    public void A_Column_Has_Its_Width_Zoomed(string columns, string expected) =>
        AssertItems($"{Grid}grid-template-columns:{columns}", Items(2, "height:10px"), across: expected);

    /// <summary>
    /// <c>fit-content()</c> holds a column to its limit, which is zoomed, between the least and the greatest width of what is in
    /// it. Of three boxes of 20px that is 40px and 120px.
    /// </summary>
    [Theory]
    [InlineData("50px", "0+100 100+100")]
    [InlineData("30px", "0+60 60+140")]
    [InlineData("10px", "0+40 40+160")]
    [InlineData("80px", "0+120 120+80")]
    [InlineData("3rem", "0+96 96+104")]
    [InlineData("calc(1em + 30px)", "0+92 92+108")] // (16 + 30) × 2
    [InlineData("min(3em,35px)", "0+70 70+130")]    // 35 × 2, not the 96px of the zoomed font
    [InlineData("3em", "0+96 96+104")]
    [InlineData("25%", "0+50 50+150")]
    public void The_Limit_Of_Fit_Content_Is_Zoomed(string limit, string expected) =>
        AssertItems($"{Grid}grid-template-columns:fit-content({limit}) 1fr", [ThreeBoxes, Item("")], across: expected);

    /// <summary>A row is zoomed, in the template or not, and so is the least height of one that shares the room left.</summary>
    [Theory]
    [InlineData("grid-template-rows:50px", "0+100 100+0")]
    [InlineData("grid-auto-rows:50px", "0+100 100+100")]
    [InlineData("grid-template-rows:20px;grid-auto-rows:3rem", "0+40 40+96")]
    [InlineData("grid-template-rows:minmax(30px,1fr) 10px", "0+60 60+20")]
    [InlineData("grid-auto-rows:2em", "0+64 64+64")]
    public void A_Row_Has_Its_Height_Zoomed(string rows, string expected) =>
        AssertItems($"{Grid}{rows}", Items(2, ""), down: expected);

    /// <summary>
    /// As many columns are repeated as fit in the grid with the zoom, and with their zoomed gaps. <c>auto-fit</c> takes those out
    /// again that nothing is in, two of five here.
    /// </summary>
    [Theory]
    [InlineData("repeat(auto-fill,40px)", "0+80 80+80 0+80", "0+20 0+20 20+20")]
    [InlineData("repeat(auto-fill,40px);column-gap:10px", "0+80 100+80 0+80", "0+20 0+20 20+20")]
    [InlineData("repeat(auto-fill,30px)", "0+60 60+60 120+60", "0+20 0+20 0+20")]
    [InlineData("repeat(auto-fill,30px);column-gap:10px", "0+60 80+60 0+60", "0+20 0+20 20+20")]
    [InlineData("40px repeat(auto-fill,25px)", "0+80 80+50 130+50", "0+20 0+20 0+20")]
    [InlineData("repeat(auto-fit,40px)", "0+80 80+80 0+80", "0+20 0+20 20+20")]
    [InlineData("repeat(auto-fit,40px);column-gap:10px", "0+80 100+80 0+80", "0+20 0+20 20+20")]
    [InlineData("repeat(auto-fit,15px);column-gap:5px;justify-content:end", "90+30 130+30 170+30", "0+20 0+20 0+20")]
    public void As_Many_Columns_Are_Repeated_As_Fit_Zoomed(string columns, string across, string down) =>
        AssertItems($"{Grid}grid-template-columns:{columns}", Items(3, "height:10px"), across, down);

    /// <summary>
    /// As many rows are repeated as fit in the height of the grid, or as it takes to fill its <c>min-height</c>, and the next item
    /// begins another column.
    /// </summary>
    [Theory]
    [InlineData("height:80px", "0+40 40+40 80+40 120+40 0+40")]
    [InlineData("height:80px;row-gap:10px", "0+40 60+40 120+40 0+40 60+40")]
    [InlineData("min-height:50px", "0+40 40+40 80+40 0+40 40+40")]
    [InlineData("min-height:50px;row-gap:10px", "0+40 60+40 0+40 60+40 0+40")]
    public void As_Many_Rows_Are_Repeated_As_Fill_The_Height(string grid, string expected) =>
        AssertItems($"{Grid}grid-auto-flow:column;grid-template-rows:repeat(auto-fill,20px);{grid}", Items(5, ""), down: expected);

    /// <summary>The rows fill the height of the grid, 200px on the page: what the zoomed ones and the gaps leave goes to the others.</summary>
    [Theory]
    [InlineData("grid-template-rows:20px 1fr", "0+40 40+160")]
    [InlineData("grid-template-rows:20px auto;row-gap:10px", "0+40 60+140")]
    [InlineData("grid-template-rows:1fr 1fr;row-gap:10px", "0+90 110+90")]
    [InlineData("grid-template-rows:20px 20px;align-content:space-between", "0+40 160+40")]
    [InlineData("grid-template-rows:20px 20px;align-content:end;row-gap:10px", "100+40 160+40")]
    public void The_Rows_Fill_The_Height_Of_The_Grid(string rows, string expected) =>
        AssertItems($"{Grid}height:100px;grid-template-columns:1fr;{rows}", Items(2, ""), down: expected);

    /// <summary>
    /// The gaps of a grid are zoomed, and each term of a calculation by itself. A percentage is one of the grid's own width, which
    /// has the zoom.
    /// </summary>
    [Theory]
    [InlineData("gap:10px", "0+90 110+90 0+90", "0+20 0+20 40+20")]
    [InlineData("gap:5px 1rem", "0+84 116+84 0+84", "0+20 0+20 30+20")]
    [InlineData("row-gap:10px", "0+100 100+100 0+100", "0+20 0+20 40+20")]
    [InlineData("row-gap:max(1em,20px)", "0+100 100+100 0+100", "0+20 0+20 60+20")]
    [InlineData("column-gap:calc(1em + 4px)", "0+80 120+80 0+80", "0+20 0+20 20+20")]
    [InlineData("column-gap:calc(10% + 4px)", "0+86 114+86 0+86", "0+20 0+20 20+20")]
    [InlineData("column-gap:10%", "0+90 110+90 0+90", "0+20 0+20 20+20")]
    [InlineData("column-gap:1em", "0+84 116+84 0+84", "0+20 0+20 20+20")]
    public void A_Grid_Has_Its_Gaps_Zoomed(string gaps, string across, string down) =>
        AssertItems($"{Grid}grid-template-columns:1fr 1fr;{gaps}", Items(3, "height:10px"), across, down);

    /// <summary>The same of a flex row, between its items and between its lines, which it breaks by the zoomed gaps.</summary>
    [Theory]
    [InlineData("gap:10px", "0+60 80+60 0+60", "0+20 0+20 40+20")]
    [InlineData("gap:5px 1rem", "0+60 92+60 0+60", "0+20 0+20 30+20")]
    [InlineData("row-gap:10px;column-gap:10%", "0+60 80+60 0+60", "0+20 0+20 40+20")]
    [InlineData("column-gap:5px", "0+60 70+60 140+60", "0+20 0+20 0+20")]
    [InlineData("column-gap:calc(1em + 4px)", "0+60 100+60 0+60", "0+20 0+20 20+20")]
    [InlineData("column-gap:calc(10% + 4px)", "0+60 88+60 0+60", "0+20 0+20 20+20")]
    [InlineData("column-gap:1em", "0+60 92+60 0+60", "0+20 0+20 20+20")]
    public void A_Flex_Row_Has_Its_Gaps_Zoomed(string gaps, string across, string down) =>
        AssertItems($"{Row}flex-wrap:wrap;{gaps}", Items(3, "width:30px;height:10px"), across, down);

    /// <summary>The items of a flex row share what the zoomed gaps leave.</summary>
    [Fact]
    public void The_Items_Of_A_Flex_Row_Share_What_Its_Gaps_Leave() =>
        AssertItems($"{Row}column-gap:10px", Items(2, "flex-grow:1;height:10px"), across: "0+90 110+90");

    /// <summary>A flex column has its gaps zoomed, whether its height comes from its items, or they share it, or break into lines in it.</summary>
    [Theory]
    [InlineData("row-gap:10px", "height:10px", "0+20 40+20 80+20")]
    [InlineData("row-gap:calc(1em + 4px)", "height:10px", "0+20 60+20 120+20")]
    [InlineData("row-gap:10px;height:100px", "flex-grow:1", "0+53.3 73.3+53.3 146.7+53.3")]
    [InlineData("row-gap:10px;height:50px;flex-wrap:wrap", "width:10px;height:20px", "0+40 60+40 0+40")]
    [InlineData("row-gap:10px;min-height:100px;justify-content:flex-end", "height:10px", "100+20 140+20 180+20")]
    public void A_Flex_Column_Has_Its_Gaps_Zoomed(string column, string item, string expected) =>
        AssertItems($"{Column}{column}", Items(3, item), down: expected);

    /// <summary>The gap between the lines of a flex column is zoomed, too.</summary>
    [Fact]
    public void The_Lines_Of_A_Flex_Column_Have_The_Zoomed_Gap_Between_Them() =>
        AssertItems($"{Column}column-gap:10px;height:40px;flex-wrap:wrap;align-content:flex-start", Items(3, "width:20px;height:20px"), across: "0+40 0+40 60+40");

    /// <summary>
    /// A flex column that its row stretches is put together again in that height, with its zoomed gaps. In the 150px that the row
    /// allows, three items of 40px would fit on a line with 10px between them, but not with 20px. So the third begins another
    /// line, and each line takes half of the width.
    /// </summary>
    [Fact]
    public void A_Stretched_Flex_Column_Breaks_Into_Lines_By_Its_Zoomed_Gaps()
    {
        const string Tall = "<div style=\"height:20px\"><div style=\"width:10px\"></div></div>";

        AssertItems($"{Column}row-gap:10px;flex-wrap:wrap", [Tall, Tall, Tall],
            across: "0+100 0+100 100+100", down: "0+40 60+40 0+40", around: "display:flex;max-height:75px");
    }

    /// <summary>The items of a flex column share what the zoomed gaps leave of the height its row stretches it to.</summary>
    [Theory]
    [InlineData("height:75px")]
    [InlineData("min-height:75px")]
    public void The_Items_Of_A_Stretched_Flex_Column_Share_What_Its_Gaps_Leave(string row) =>
        AssertItems($"{Column}row-gap:10px", Items(3, "flex-grow:1"), down: "0+36.7 56.7+36.7 113.3+36.7", around: $"display:flex;{row}");

    /// <summary>
    /// A container as wide as its content has the zoomed tracks and gaps in its width, and its items are where these put them.
    /// Without a template, a grid has as many columns as its items take.
    /// </summary>
    [Theory]
    [MemberData(nameof(ShrunkContainers))]
    public void A_Container_As_Wide_As_Its_Content_Has_Its_Tracks_And_Gaps_In_Its_Width(string width, string content)
    {
        var (style, item, across) = Contents[content];

        AssertItems($"display:{(content == "a flex row" ? "flex" : "grid")};{style}{width}", Items(3, item), across: across, width: 180);
    }

    public static TheoryData<string, string> ShrunkContainers
    {
        get
        {
            var data = new TheoryData<string, string>();

            foreach (string width in new[] { "float:left", "position:absolute", "width:max-content", "width:min-content", "width:fit-content" })
            {
                foreach (string content in Contents.Keys)
                    data.Add(width, content);
            }

            return data;
        }
    }

    private static readonly Dictionary<string, (string Style, string Item, string Across)> Contents = new()
    {
        ["columns in a template"] = ("grid-template-columns:30px 20px 30px;column-gap:5px;", "height:10px", "0+60 70+40 120+60"),
        ["columns without one"] = ("grid-auto-flow:column;grid-auto-columns:25px;column-gap:7.5px;", "height:10px", "0+50 65+50 130+50"),
        ["columns as wide as what is in them"] = ("grid-template-columns:auto auto auto;column-gap:15px;", "width:20px;height:10px", "0+40 70+40 140+40"),
        ["as many columns as its limit has room for"] = ("max-width:90px;grid-template-columns:repeat(auto-fill,25px);column-gap:7.5px;", "height:10px", "0+50 65+50 130+50"),
        ["as many columns as fill its least width"] = ("min-width:90px;grid-template-columns:repeat(auto-fill,25px);column-gap:7.5px;", "height:10px", "0+50 65+50 130+50"),
        ["columns of named areas"] = ("grid-template-areas:'a b c';grid-auto-columns:25px;column-gap:7.5px;", "height:10px", "0+50 65+50 130+50"),
        ["a flex row"] = ("column-gap:15px;", "width:20px;height:10px", "0+40 70+40 140+40"),
    };

    /// <summary>
    /// A grid that flows down its columns is as wide as the columns it takes, and the zoomed gaps between its rows count in how many
    /// that are: 190px hold three rows of 40px with 20px between them, where they would hold four with 10px.
    /// </summary>
    [Fact]
    public void The_Gaps_Between_The_Rows_Count_In_The_Width_Of_A_Grid_That_Flows_Down() =>
        AssertItems(
            "display:grid;float:left;height:95px;grid-auto-flow:column;grid-template-rows:repeat(auto-fill,20px);gap:10px 5px",
            Items(4, "width:20px"), across: "0+40 0+40 0+40 50+40", down: "0+40 60+40 120+40 0+40", width: 90);

    /// <summary>The same of a grid that is an item of a flex row, inline or of a grid.</summary>
    [Theory]
    [InlineData("display:flex", "display:grid")]
    [InlineData("display:grid;justify-items:start", "display:grid")]
    [InlineData("font-size:0;line-height:0", "display:inline-grid")]
    public void A_Grid_As_An_Item_Has_Its_Tracks_And_Gaps_In_Its_Width(string around, string display) =>
        AssertItems($"{display};grid-template-columns:30px 20px;column-gap:5px", Items(2, "height:10px"), across: "0+60 70+40", width: 110, around: around);

    /// <summary>The tracks and gaps of a container have its own zoom and that of everything it is in, and not that of an item.</summary>
    [Theory]
    [InlineData("", "zoom:2;", "", "0+100 120+80 0+100", "0+20 0+20 40+20")]
    [InlineData("zoom:1.5", "zoom:2;", "", "0+150 180+120 0+150", "0+30 0+30 60+30")]
    [InlineData("zoom:0.5", "", "", "0+25 30+20 0+25", "0+5 0+5 10+5")]
    [InlineData("zoom:2", "", "zoom:1.5;", "0+100 120+80 0+100", "0+30 0+30 50+30")]
    public void Tracks_And_Gaps_Have_The_Zoom_Of_Their_Container(string block, string grid, string item, string across, string down) =>
        AssertItems($"{grid}{Grid}grid-template-columns:50px 1fr;gap:10px", Items(3, $"{item}height:10px"), across, down, block: block);

    /// <summary>
    /// A percentage is one of the container's own size, which has all the zoom there is, that of the container too, and it is not
    /// zoomed by that once more.
    /// </summary>
    [Theory]
    [InlineData($"{Grid}height:100px;grid-template-columns:1fr 1fr;grid-template-rows:1fr 1fr;gap:10%", "0+90 110+90 0+90", "0+90 0+90 110+90")]
    [InlineData($"{Grid}grid-template-columns:25% 1fr;column-gap:calc(10% + 4px)", "0+50 78+122 0+50", "0+20 0+20 20+20")]
    [InlineData($"{Row}flex-wrap:wrap;column-gap:10%", "0+60 80+60 0+60", "0+20 0+20 20+20")]
    [InlineData($"{Row}flex-wrap:wrap;column-gap:calc(10% + 4px)", "0+60 88+60 0+60", "0+20 0+20 20+20")]
    public void A_Percentage_Does_Not_Have_The_Zoom_Of_The_Container_Twice(string container, string across, string down)
    {
        string item = container.Contains("1fr 1fr") ? "" : container.StartsWith(Grid) ? "height:10px" : "width:30px;height:10px";

        AssertItems($"zoom:2;{container}", Items(3, item), across, down, block: "");
    }

    /// <summary>
    /// Items that are all in one cell and aligned by their baselines are laid out by themselves, in rows that are zoomed, too, as
    /// are the gaps between these.
    /// </summary>
    [Theory]
    [InlineData("grid-template-rows:20px 30px;row-gap:5px", 110, "50+20 50+20")]
    [InlineData("grid-template-rows:20px;grid-auto-rows:30px", 100, "40+20 40+20")]
    public void Items_In_One_Cell_Are_In_Its_Zoomed_Row(string rows, double height, string expected) =>
        AssertItems($"{Grid}align-items:baseline;{rows}", Items(2, "grid-row:2;grid-column:1;height:10px"), down: expected, height: height);

    /// <summary>
    /// A subgrid takes the tracks and gaps of the grid it is in as they are, with the zoom of that. Its own zoom has no part in them.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("zoom:1.5;")]
    public void A_Subgrid_Has_The_Zoomed_Tracks_And_Gaps_Of_Its_Grid(string zoom) =>
        AssertItems(
            $"{zoom}display:grid;grid-column:1 / 3;grid-row:1 / 3;grid-template-columns:subgrid;grid-template-rows:subgrid",
            [Item("grid-row:1;grid-column:1"), Item("grid-row:2;grid-column:2")],
            across: "0+60 80+40", down: "0+20 40+40",
            around: $"{Grid}grid-template-columns:30px 20px;grid-template-rows:10px 20px;gap:10px");

    /// <summary>A box positioned in a grid is between the lines it names, where the zoomed tracks and gaps put them.</summary>
    [Fact]
    public void A_Positioned_Box_Is_Between_The_Zoomed_Lines() =>
        AssertItems(
            $"{Grid}position:relative;grid-template-columns:20px 30px;grid-template-rows:10px 15px;gap:5px",
            [Item(""), Item("position:absolute;left:0;right:0;top:0;bottom:0;grid-column:2 / 3;grid-row:2 / 3")],
            across: "0+40 50+60", down: "0+20 30+30");

    /// <summary>Without native zoom, which is the default, <c>zoom</c> has no part in any track or gap.</summary>
    [Theory]
    [InlineData($"{Grid}grid-template-columns:50px 1fr;grid-auto-rows:20px;gap:10px", "0+50 60+40 0+50", "0+20 0+20 30+20")]
    [InlineData($"{Grid}grid-template-columns:repeat(auto-fill,40px);grid-auto-rows:20px;gap:5px", "0+40 45+40 0+40", "0+20 0+20 25+20")]
    [InlineData($"{Row}flex-wrap:wrap;row-gap:10px;column-gap:calc(1em + 4px)", "0+30 50+30 0+30", "0+20 0+20 30+20")]
    [InlineData($"{Column}gap:10px", "0+30 0+30 0+30", "0+20 30+20 60+20")]
    public void Control_Nothing_Is_Zoomed_Without_Native_Zoom(string container, string across, string down)
    {
        string item = container.StartsWith(Grid) ? "" : "width:30px;height:20px";

        Build(container, Items(3, item), around: "", block: "zoom:2");
        _page.Layout();

        Assert.Equal((across, down), (Across(Container), Down(Container)));
    }

    /// <summary>Three boxes of 20px by 10px that go on one line, or on one each.</summary>
    private const string ThreeBoxes = $"<div style=\"font-size:0;line-height:0\">{InlineBox}{InlineBox}{InlineBox}</div>";

    private const string InlineBox = "<i style=\"display:inline-block;width:20px;height:10px\"></i>";

    private static string Item(string style) => $"<div style=\"{style}\"></div>";

    private static string[] Items(int count, string style) => [.. Enumerable.Repeat(Item(style), count)];

    private CssBox Container => MarkupBoxes.Find(_page.Block, "main");

    /// <summary>
    /// Puts <paramref name="items"/> on the page, in a container with the style <paramref name="container"/>, in a box with the
    /// style <paramref name="around"/>, in one with the style <paramref name="block"/>.
    /// </summary>
    private void Build(string container, string[] items, string around, string block) => MarkupBoxes.Add(_page.Block,
        $"<div style=\"{block}\"><div style=\"{around}\"><main style=\"{container}\">{string.Concat(items)}</main></div></div>");

    /// <summary>
    /// Lays the page out twice, and each time compares where the items are in their container, across it and down it, and how wide
    /// and tall that is, as far as they are given.
    /// </summary>
    private void AssertItems(
        string container, string[] items, string? across = null, string? down = null, double? width = null, double? height = null,
        string around = "", string block = "zoom:2")
    {
        Build(container, items, around, block);

        for (int layout = 1; layout <= 2; layout++)
        {
            LayWithNativeZoom();

            Assert.Equal(
                (across, down, width, height),
                (across is null ? null : Across(Container), down is null ? null : Down(Container),
                    width is null ? null : Math.Round(Container.Size.Width, 1),
                    height is null ? null : Math.Round(Container.ActualBottom - Container.Location.Y, 1)));
        }
    }

    private void LayWithNativeZoom()
    {
        bool previous = NativeZoom.Enabled;
        NativeZoom.Enabled = true;
        try { _page.Layout(); }
        finally { NativeZoom.Enabled = previous; }
    }

    /// <summary>How far each item is from the left of its container, and how wide it is, as <c>0+100 100+100</c>.</summary>
    private static string Across(CssBox container) => string.Join(' ', container.Boxes.Select(item =>
        $"{LayoutTestPage.Rounded(item.Location.X - container.Location.X)}+{LayoutTestPage.Rounded(item.Size.Width)}"));

    /// <summary>How far each item is from the top of its container, and how tall it is.</summary>
    private static string Down(CssBox container) => string.Join(' ', container.Boxes.Select(item =>
        $"{LayoutTestPage.Rounded(item.Location.Y - container.Location.Y)}+{LayoutTestPage.Rounded(item.ActualBottom - item.Location.Y)}"));
}
