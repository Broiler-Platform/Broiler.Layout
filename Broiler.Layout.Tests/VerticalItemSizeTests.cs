using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A flex or grid container gives an item with vertical text its width and height on the page, or on its side where the
/// container has vertical text, too, and is laid out on its side with it.
/// </summary>
/// <remarks>
/// <para>
/// A box with vertical text gives its height as its width while it is laid out, and its width as its height, but takes the
/// two as they are. So the height that a row with vertical text flexed an item to became its width; a grid put an item's
/// width back as its height, which had the two exchanged after each layout; and an item with a height alone was stretched
/// down its area, and not across.
/// </para>
/// <para>
/// The items hold "some words of text", which is 144px long, on lines of 16px. All sizes and places are Chromium 159's, and
/// a second layout of each page gives the same.
/// </para>
/// </remarks>
public sealed class VerticalItemSizeTests
{
    private const string Text = "some words of text";
    private const string VerticalRow = "writing-mode:vertical-rl;display:flex;width:300px;height:400px";

    /// <summary>The items of a row with vertical text lie one below the other, and grow and shrink down the page.</summary>
    [Theory]
    [InlineData(VerticalRow, "height:100px|height:200px", "0,0 300x100 0,100 300x200")]
    [InlineData(VerticalRow, "height:300px|height:300px", "0,0 300x200 0,200 300x200")]
    [InlineData(VerticalRow, "flex-grow:1|flex-grow:3", "0,0 300x172 0,172 300x228")]
    [InlineData(VerticalRow, "height:100px;flex-grow:1|height:100px", "0,0 300x300 0,300 300x100")]
    [InlineData(VerticalRow, "flex-grow:1;max-height:100px|flex-grow:1", "0,0 300x100 0,100 300x300")]
    [InlineData(VerticalRow, "height:300px;min-height:250px|height:300px", "0,0 300x250 0,250 300x150")]
    [InlineData(VerticalRow + ";align-items:flex-start", "width:50px;height:100px|min-width:80px", "250,0 50x100 220,100 80x144")]
    public void The_Items_Of_A_Vertical_Row_Flex_Down_The_Page(string row, string items, string expected) =>
        AssertPlaces(expected, row, items);

    /// <summary>Without a height it is as high as its items are together. It was as high as the highest, and squeezed them.</summary>
    [Theory]
    [InlineData("writing-mode:vertical-rl;display:flex", "height:100px|height:200px;width:40px", "0,0 40x100 0,100 40x200")]
    [InlineData("writing-mode:vertical-rl;display:flex;float:left", "|min-height:200px", "0,0 16x144 0,144 16x200")]
    public void A_Vertical_Row_Is_As_High_As_Its_Items_Together(string row, string items, string expected) =>
        AssertPlaces(expected, row, items);

    /// <summary>
    /// An item of a row in horizontal text flexes from the width it is given. It flexed from its height. Without a width it
    /// is as wide as its lines are long still, where browsers have it as wide as its lines make it.
    /// </summary>
    [Theory]
    [InlineData("height:200px;display:flex", "width:100px;height:50px", "0,0 100x50")]
    [InlineData("height:200px;display:flex", "width:100px", "0,0 100x200")]
    [InlineData("display:flex", "width:100px;height:50px;max-width:40px", "0,0 40x50")]
    [InlineData("height:200px;display:flex", "width:100px;height:50px;max-height:30px", "0,0 100x30")]
    public void An_Item_Of_A_Row_Flexes_From_Its_Width(string row, string item, string expected) =>
        AssertPlaces(expected, row, item);

    /// <summary>
    /// A grid stretches the sides that the item is not given, and leaves the others. Its lines are as long as the item is
    /// high, also in a column narrower than that, which made the grid lay it out as wide as itself.
    /// </summary>
    [Theory]
    [InlineData("", "", "0,0 500x400")]
    [InlineData("", "width:100px", "0,0 100x400")]
    [InlineData("", "height:100px", "0,0 500x100")]
    [InlineData("", "height:100px;max-width:20px", "0,0 20x100")]
    [InlineData("", "height:100px;max-height:60px", "0,0 500x60")]
    [InlineData("grid-template-columns:100px 200px;align-items:start", "", "0,0 100x144")]
    [InlineData("grid-template-columns:100px 200px;align-items:start", "height:50px", "0,0 100x50")]
    [InlineData("grid-template-columns:100px 200px;justify-items:start", "width:30px", "0,0 30x400")]
    [InlineData("grid-template-rows:80px;justify-items:start", "", "0,0 32x80")]
    [InlineData("align-items:start;justify-items:start", "max-height:25%", "0,0 32x100")]
    [InlineData("height:auto;grid-template-columns:50px 50px", "", "0,0 50x144")]
    [InlineData("height:auto;grid-template-columns:50px 50px", "height:60px", "0,0 50x60")]
    [InlineData("writing-mode:vertical-rl;width:300px", "", "0,0 300x400")]
    [InlineData("writing-mode:vertical-rl;width:300px", "width:100px", "200,0 100x400")]
    [InlineData("writing-mode:vertical-rl;width:300px;grid-template-columns:100px 200px", "height:50px", "0,0 300x50")]
    public void A_Grid_Stretches_The_Sides_That_Are_Not_Given(string grid, string item, string expected) =>
        AssertPlaces(expected, "display:grid;height:400px;" + grid, item);

    /// <summary>
    /// The columns of a grid with vertical text lie one below the other. An item in a shorter one than its line has two
    /// lines, and one that reaches out of its column leaves the others where they are. The grid was laid out as one column
    /// with either.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:100px 200px", "|", "0,0 300x100 0,100 300x200")]
    [InlineData("grid-template-columns:100px 200px;align-items:start", "|", "268,0 32x100 284,100 16x200")]
    [InlineData("grid-template-columns:100px 200px;align-items:start;justify-items:start", "|", "268,0 32x100 284,100 16x144")]
    [InlineData("grid-template-columns:200px 150px", "max-height:280px|width:45px;height:165px", "0,0 300x200 255,200 45x165")]
    [InlineData("grid-template-columns:200px 150px", "|width:45px;height:100px;min-height:180px", "0,0 300x200 255,200 45x180")]
    [InlineData("grid-template-columns:200px 150px;align-items:start", "width:20%;height:25%|", "240,0 60x50 284,200 16x150")]
    [InlineData("grid-template-columns:1fr 1fr;height:100px", "min-height:0|min-height:0", "0,0 300x50 0,50 300x50")]
    [InlineData("grid-template-columns:1fr 1fr;height:100px", "min-height:0|min-height:70px", "0,0 300x30 0,30 300x70")]
    public void The_Items_Of_A_Vertical_Grid_Fit_In_Its_Columns(string grid, string items, string expected) =>
        AssertPlaces(expected, "writing-mode:vertical-rl;display:grid;width:300px;height:400px;" + grid, items);

    /// <summary>Without a height, it is as high as its columns are together. It was as high as the longest item.</summary>
    [Theory]
    [InlineData("grid-template-columns:auto auto", "|height:50px", "0,0 64x144 0,144 64x50")]
    [InlineData("grid-template-columns:auto auto;column-gap:10px", "|min-height:200px", "0,0 16x144 0,154 16x200")]
    [InlineData("grid-template-columns:1fr 1fr;max-height:100px", "max-height:30px|", "0,0 64x30 0,50 64x50")]
    public void A_Vertical_Grid_Is_As_High_As_Its_Columns_Together(string grid, string items, string expected) =>
        AssertPlaces(expected, "writing-mode:vertical-rl;display:grid;float:left;" + grid, items);

    /// <summary>
    /// The cases of <see cref="VerticalTextLimitsTests"/>, <c>min-width: 200px</c>, <c>min-height: 200px</c>, and a height
    /// of 100px with <c>max-width: 20px</c> or <c>max-height: 60px</c>, in containers with vertical text.
    /// </summary>
    [Theory]
    [InlineData("display:flex;align-items:flex-start")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start")]
    [InlineData("display:grid;align-items:start;justify-items:start")]
    public void A_Limit_Holds_An_Item_In_A_Vertical_Container(string container)
    {
        foreach (var (limit, size) in new[]
        {
            ("min-width:200px", "200x144"), ("min-height:200px", "16x200"),
            ("height:100px;max-width:20px", "20x100"), ("height:100px;max-height:60px", "48x60"),
        })
        {
            var item = Lay("writing-mode:vertical-rl;width:400px;height:400px;" + container, limit, layouts: 1).Boxes[0];
            Assert.Equal($"{limit}: {size}", $"{limit}: {SizeOf(item)}");
        }
    }

    /// <summary>
    /// The rows of a grid with vertical text lie side by side, and share what its <c>min-width</c> leaves, or are held by
    /// its <c>max-width</c> where they are flexible (CSS Grid 2 §12.7, §12.8). The items are 10 and 20px wide at the least.
    /// </summary>
    [Theory]
    [InlineData("min-width:90px", "0,0 40x12 40,0 50x12")]
    [InlineData("min-width:90px;align-content:end", "60,0 10x12 70,0 20x12")]
    [InlineData("min-width:90px;grid-template-rows:1fr 2fr", "0,0 30x12 30,0 60x12")]
    [InlineData("max-width:20px;grid-template-rows:1fr 1fr", "0,0 10x12 10,0 20x12")]
    public void The_Rows_Of_A_Vertical_Grid_Share_Its_Minimum_Width(string grid, string expected)
    {
        const string vertical = "writing-mode:vertical-lr;";
        var page = new LayoutTestPage("500px");
        var laidOut = Styled(Styled(page.Block, "height:160px"), vertical + "display:grid;height:12px;" + grid);
        Styled(laidOut, vertical + "min-width:10px");
        Styled(laidOut, vertical + "min-width:20px");
        page.Layout();

        Assert.Equal(expected, PlacesIn(laidOut));
    }

    private static void AssertPlaces(string expected, string container, string items)
    {
        for (int layouts = 1; layouts <= 2; layouts++)
            Assert.Equal($"{layouts}: {expected}", $"{layouts}: {PlacesIn(Lay(container, items, layouts))}");
    }

    /// <summary>
    /// Lays out a container with these declarations and items of vertical text in it, whose own <c>|</c> separates, and
    /// returns the container.
    /// </summary>
    private static CssBox Lay(string container, string items, int layouts)
    {
        var page = new LayoutTestPage("500px");
        var laidOut = MarkupBoxes.Add(page.Block, $"<div style='{container}'>"
            + string.Concat(items.Split('|').Select(item => $"<div style='writing-mode:vertical-rl;{item}'>{Text}</div>")) + "</div>");

        for (int i = 0; i < layouts; i++)
            page.Layout();

        return laidOut;
    }

    /// <summary>Where the items are from the top left of their container, and how large.</summary>
    private static string PlacesIn(CssBox container) => string.Join(" ", container.Boxes.Select(item =>
        $"{Rounded(item.Location.X - container.Location.X)},{Rounded(item.Location.Y - container.Location.Y)} {SizeOf(item)}"));

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";
}
