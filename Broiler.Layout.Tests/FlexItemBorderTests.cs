using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// The borders of a flex item count once in the size its container gives it, as its padding does: in
/// its flex base size, which is that of its content where it has no other (CSS Flexbox §9.2), and in
/// its automatic minimum size (§4.5).
/// </summary>
/// <remarks>
/// <para>
/// A row takes both from widths that have the borders in them, and added the borders once more. A
/// triangle, 10px borders around nothing, was 40px wide, and an item holding a 48px word between such
/// borders 88px wide, whether the row had room for it or not. Padding was counted once, so every case
/// here is laid out twice, with borders and with padding of the same width.
/// </para>
/// <para>
/// All sizes are those of Chromium 159.
/// </para>
/// </remarks>
public sealed class FlexItemBorderTests
{
    /// <summary>
    /// An empty item in a 200px row, with <paramref name="edge"/> px of border, or padding, on each side.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:0;height:0", 10, 20)]
    [InlineData("", 10, 20)]
    [InlineData("flex-basis:0px", 10, 20)]
    [InlineData("width:30px", 30, 90)]
    [InlineData("box-sizing:border-box;width:90px", 30, 90)]
    public void An_Empty_Item_Is_As_Wide_As_Its_Width_And_Its_Borders(string item, int edge, double width) =>
        AssertWidth(width, "200px", item, edge, word: false);

    /// <summary>
    /// An item holding a 48px word, with 10px of border, or padding, on each side. A row it does not
    /// fit in shrinks it no further than the word and the borders, and one with room to spare leaves
    /// it at that.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("40px", "", 68)]
    [InlineData("40px", "width:200px", 68)]
    [InlineData("40px", "flex-basis:0px", 68)]
    [InlineData("40px", "min-width:min-content", 68)]
    [InlineData("40px", "min-width:max-content", 68)]
    [InlineData("40px", "min-width:fit-content", 68)]
    [InlineData("40px", "min-width:0", 40)]
    [InlineData("200px", "", 68)]
    [InlineData("200px", "flex-basis:content", 68)]
    [InlineData("200px", "width:max-content", 68)]
    [InlineData("200px", "min-width:0", 68)]
    public void An_Item_Is_As_Wide_As_Its_Content_And_Its_Borders(string row, string item, double width) =>
        AssertWidth(width, row, item, edge: 10, word: true);

    /// <summary>
    /// A grid with two 40px columns is as wide as they are and its borders, whether they fit in the row or
    /// not.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("40px")]
    [InlineData("200px")]
    public void A_Grid_Is_As_Wide_As_Its_Columns_And_Its_Borders(string row) =>
        AssertWidth(100, row, "display:grid;grid-template-columns:40px 40px", edge: 10, word: false);

    /// <summary>
    /// What the item takes is what the row has left for the others. Beside it, a 48px word with
    /// nothing around it starts where the item ends, goes on the same 120px line, and grows by half of
    /// what the two leave of 300px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:200px", "", "0+68 68+48")]
    [InlineData("width:100px", "", "0+68 68+48")]
    [InlineData("width:200px;justify-content:flex-end", "", "84+68 152+48")]
    [InlineData("width:120px;flex-wrap:wrap", "", "0+68 68+48")]
    [InlineData("width:110px;flex-wrap:wrap", "", "0+68 0+48")]
    [InlineData("width:300px", "flex-grow:1", "0+160 160+140")]
    public void The_Other_Items_Get_The_Rest_Of_The_Row(string row, string items, string expected)
    {
        foreach (string edges in (string[])["border", "padding"])
        {
            var page = new LayoutTestPage("800px");
            var container = LayoutTestPage.Styled(page.Block, "display:flex;" + row);
            LayoutTestPage.Words(LayoutTestPage.Styled(container, Edges(edges, 10) + items), "xxxxxx");
            LayoutTestPage.Words(LayoutTestPage.Styled(container, items), "xxxxxx");

            page.Layout();

            Assert.Equal(expected, string.Join(" ", container.Boxes.Select(box =>
                $"{Rounded(box.Location.X - container.ClientLeft)}+{Rounded(box.Size.Width)}")));
        }
    }

    /// <summary>
    /// An item is never narrower than its borders and padding, whatever width it is given with
    /// <c>box-sizing: border-box</c>, or shrinks to with <c>min-width: 0</c> or where it scrolls: the
    /// content box is floored at zero (§9.7 step 4). With the borders counted twice the first was 25px
    /// wide, and with padding, or without a minimum, as narrow as it was told to be.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("200px", "box-sizing:border-box;width:5px")]
    [InlineData("200px", "box-sizing:border-box;width:0")]
    [InlineData("200px", "box-sizing:border-box;width:5px;min-width:0")]
    [InlineData("200px", "box-sizing:border-box;width:100px;max-width:5px")]
    [InlineData("10px", "box-sizing:border-box;width:100px;min-width:0")]
    [InlineData("10px", "width:100px;min-width:0")]
    [InlineData("10px", "width:100px;overflow:hidden")]
    public void An_Item_Is_Never_Narrower_Than_Its_Borders(string row, string item) =>
        AssertWidth(20, row, item, edge: 10, word: false);

    /// <summary>
    /// Control, which passes before and after: a table given no width keeps the width of its cells,
    /// which its own layout gives it, and that floor does not narrow it to its borders.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Table_Keeps_The_Width_Of_Its_Cells()
    {
        var page = new LayoutTestPage("800px");
        var row = LayoutTestPage.Styled(page.Block, "display:flex;width:200px");
        var table = LayoutTestPage.Styled(row, Edges("border", 10) + "display:table;box-sizing:border-box;width:0");
        var cell = LayoutTestPage.Styled(LayoutTestPage.Styled(table, "display:table-row"), "display:table-cell");
        LayoutTestPage.Styled(cell, "width:48px;height:20px");

        page.Layout();

        Assert.Equal(68, table.Size.Width, 1);
    }

    /// <summary>
    /// A replaced item, 300px by 150px, can shrink to its bitmap and its borders, and to the width its
    /// height gives it through its aspect ratio and its borders, whatever <c>box-sizing</c> is.
    /// </summary>
    /// <remarks>
    /// Under <c>border-box</c> the width from the height had no borders or padding in it. Counting the
    /// borders twice made up for that, but an item with padding was 60px wide in the row 50px tall. A
    /// ratio the author declares is that of the box <c>box-sizing</c> names, one with <c>auto</c> that
    /// of the content box, as the bitmap's is (CSS Sizing 4 §4).
    /// </remarks>
    [Theory(Timeout = 600000)]
    [InlineData("width:0", "box-sizing:content-box", 320)]
    [InlineData("width:0", "box-sizing:border-box", 320)]
    [InlineData("width:0", "box-sizing:content-box;width:999px", 320)]
    [InlineData("width:0", "box-sizing:border-box;width:50px", 50)]
    [InlineData("width:0;height:50px", "box-sizing:content-box", 80)]
    [InlineData("width:0;height:50px", "box-sizing:border-box", 80)]
    [InlineData("width:400px;height:50px", "box-sizing:content-box", 80)]
    [InlineData("width:400px;height:50px", "box-sizing:border-box", 80)]
    [InlineData("width:0", "box-sizing:content-box;height:60px", 140)]
    [InlineData("width:0", "box-sizing:border-box;height:60px", 100)]
    [InlineData("width:0;height:50px", "box-sizing:content-box;aspect-ratio:3", 110)]
    [InlineData("width:0;height:50px", "box-sizing:border-box;aspect-ratio:3", 150)]
    [InlineData("width:0;height:50px", "box-sizing:border-box;aspect-ratio:auto 2", 80)]
    [InlineData("width:0;height:50px", "box-sizing:border-box;aspect-ratio:1/4", 20)]
    public void A_Replaced_Item_Shrinks_To_Its_Content_And_Its_Borders(string row, string item, double width)
    {
        foreach (string edges in (string[])["border", "padding"])
            Assert.Equal(width, Replaced(row, item, edges).Size.Width, 1);
    }

    /// <summary>
    /// A box that is not replaced takes its flex base size from its height through a declared ratio in
    /// the same way. With <c>border-box</c>, the border and padding were left out of it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("box-sizing:content-box;aspect-ratio:2", 80)]
    [InlineData("box-sizing:border-box;aspect-ratio:2", 100)]
    [InlineData("box-sizing:border-box;aspect-ratio:auto 2", 80)]
    public void A_Declared_Ratio_Sizes_An_Item_With_Borders(string item, double width) =>
        AssertWidth(width, "400px;height:50px", item, edge: 10, word: false);

    /// <summary>
    /// Control, which passes before and after: down a column, 200px tall or too short for its item, the
    /// borders were counted once.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("200px", "width:0;height:0", 10, false, 20)]
    [InlineData("200px", "height:30px", 30, false, 90)]
    [InlineData("200px", "box-sizing:border-box;height:90px", 30, false, 90)]
    [InlineData("200px", "", 10, true, 68)]
    [InlineData("30px", "", 10, true, 68)]
    [InlineData("30px", "height:200px", 10, true, 68)]
    [InlineData("30px", "box-sizing:border-box;height:200px", 10, true, 68)]
    [InlineData("30px", "flex-basis:0px", 10, true, 68)]
    [InlineData("30px", "height:5px;min-height:min-content", 10, true, 68)]
    public void Control_A_Column_Counts_The_Borders_Once(
        string column, string item, int edge, bool holdsBox, double height)
    {
        foreach (string edges in (string[])["border", "padding"])
        {
            var page = new LayoutTestPage("800px");
            var container = LayoutTestPage.Styled(page.Block, "display:flex;flex-direction:column;height:" + column);
            var box = LayoutTestPage.Styled(container, Edges(edges, edge) + item);
            if (holdsBox)
                LayoutTestPage.Styled(box, "height:48px");

            page.Layout();

            Assert.Equal(height, box.ActualBottom - box.Location.Y, 1);
        }
    }

    /// <summary>
    /// An item of a column with an <c>aspect-ratio</c> takes its width from the height the column flexes
    /// it to, but no less than its content and its borders. Around a 60px box, 10px borders made it 100px
    /// wide. The last three are controls, which pass before and after: one that is wider by its ratio, and
    /// two that are held to their <c>max-width</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("30px", "box-sizing:content-box;height:100px;aspect-ratio:1", 80)]
    [InlineData("30px", "box-sizing:border-box;height:100px;aspect-ratio:1", 80)]
    [InlineData("200px", "box-sizing:content-box;height:40px;flex-grow:1;aspect-ratio:1/4", 80)]
    [InlineData("200px", "box-sizing:border-box;height:40px;flex-grow:1;aspect-ratio:1/4", 80)]
    [InlineData("200px", "box-sizing:content-box;height:40px;flex-grow:1;aspect-ratio:1", 200)]
    [InlineData("30px", "box-sizing:content-box;height:100px;aspect-ratio:1;max-width:50px", 70)]
    [InlineData("30px", "box-sizing:border-box;height:100px;aspect-ratio:1;max-width:50px", 50)]
    public void An_Item_Of_A_Column_Is_As_Wide_As_Its_Content_And_Its_Borders(string column, string item, double width)
    {
        foreach (string edges in (string[])["border", "padding"])
        {
            var page = new LayoutTestPage("800px");
            var container = LayoutTestPage.Styled(
                page.Block, "display:flex;flex-direction:column;align-items:flex-start;height:" + column);
            var box = LayoutTestPage.Styled(container, Edges(edges, 10) + item);
            LayoutTestPage.Styled(box, "width:60px;height:5px");

            page.Layout();

            Assert.Equal(width, box.Size.Width, 1);
        }
    }

    /// <summary>
    /// Control, which passes before and after: and so are those of a replaced item, 300px by 150px, in
    /// a column 10px tall.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("box-sizing:content-box", 320, 170)]
    [InlineData("box-sizing:border-box", 320, 170)]
    [InlineData("box-sizing:border-box;height:999px", 320, 170)]
    [InlineData("box-sizing:content-box;width:100px", 120, 70)]
    [InlineData("box-sizing:border-box;width:100px", 100, 60)]
    [InlineData("box-sizing:content-box;width:100px;aspect-ratio:1", 120, 120)]
    [InlineData("box-sizing:border-box;width:100px;aspect-ratio:1", 100, 100)]
    public void Control_A_Column_Counts_Those_Of_A_Replaced_Item_Once(string item, double width, double height)
    {
        foreach (string edges in (string[])["border", "padding"])
        {
            var box = Replaced("flex-direction:column;align-items:flex-start;width:400px;height:10px", item, edges);

            Assert.Equal(width, box.Size.Width, 1);
            Assert.Equal(height, box.ActualBottom - box.Location.Y, 1);
        }
    }

    private static void AssertWidth(double expected, string rowWidth, string item, int edge, bool word)
    {
        foreach (string edges in (string[])["border", "padding"])
        {
            var page = new LayoutTestPage("800px");
            var row = LayoutTestPage.Styled(page.Block, "display:flex;width:" + rowWidth);
            var box = LayoutTestPage.Styled(row, Edges(edges, edge) + item);
            if (word)
                LayoutTestPage.Words(box, "xxxxxx");

            page.Layout();

            Assert.Equal(expected, box.Size.Width, 1);
        }
    }

    /// <summary>A replaced item, 300px by 150px, with 10px of border, or padding, on each side.</summary>
    private static CssBox Replaced(string container, string item, string edges)
    {
        var page = new LayoutTestPage("800px");
        var box = LayoutTestPage.Styled(
            LayoutTestPage.Styled(page.Block, "display:flex;" + container), Edges(edges, 10) + item);
        box.IntrinsicReplacedSize = new SizeF(300, 150);

        page.Layout();
        return box;
    }

    /// <summary>The declarations of <paramref name="width"/> px of border, or padding, on each side.</summary>
    private static string Edges(string kind, int width) => string.Concat(
        ((string[])["top", "right", "bottom", "left"]).Select(side => kind == "border"
            ? $"border-{side}-width:{width}px;border-{side}-style:{CssConstants.Solid};"
            : $"padding-{side}:{width}px;"));

    private static int Rounded(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private const string Bordered =
        "border-left-width:3px;border-left-style:solid;border-right-width:3px;border-right-style:solid;";

    /// <summary>
    /// An item with a 48px box in it is 54px wide, and 64px with 5px of padding on each side, and the next one
    /// is beside it. It was 60px wide, and 70px.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "", 54)]
    [InlineData("display:flex", "padding-left:5px;padding-right:5px", 64)]
    [InlineData("display:flex", "box-sizing:border-box", 54)]
    [InlineData("display:flex;flex-wrap:wrap", "", 54)]
    [InlineData("display:flex", "display:flex", 54)]
    [InlineData("display:flex", "display:grid", 54)]
    public void An_Items_Width_Has_Its_Borders_Once(string container, string style, int width)
    {
        var page = new LayoutTestPage("800px");
        var row = LayoutTestPage.Styled(page.Block, "width:300px;" + container);
        var item = LayoutTestPage.Styled(row, Bordered + style);
        LayoutTestPage.Styled(item, "width:48px;height:10px");
        var next = LayoutTestPage.Styled(row, "width:20px;height:10px");
        page.Layout();

        Assert.Equal((width, width), (item.Size.Width, next.Location.X));
    }

    /// <summary>
    /// In a row that is too narrow for it, an item shrinks to its longest word, 48px, and its borders: to 54px
    /// by its automatic minimum, and by <c>min-width: min-content</c>. It was 60px wide.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("min-width:min-content")]
    [InlineData("flex:1 1 0")]
    public void An_Items_Least_Width_Has_Its_Borders_Once(string style)
    {
        var page = new LayoutTestPage("800px");
        var item = LayoutTestPage.Styled(LayoutTestPage.Styled(page.Block, "display:flex;width:40px"), Bordered + style);
        LayoutTestPage.Words(item, "aa bbbbbb cc");
        page.Layout();

        Assert.Equal(54, item.Size.Width, 1);
    }

    /// <summary>
    /// An item with a width of its own shrinks no further than its content, 48px, and its borders. It stayed
    /// 60px wide.
    /// </summary>
    [Fact]
    public void An_Item_With_A_Width_Shrinks_To_Its_Content_And_Borders()
    {
        var page = new LayoutTestPage("800px");
        var item = LayoutTestPage.Styled(LayoutTestPage.Styled(page.Block, "display:flex;width:40px"), Bordered + "width:200px");
        LayoutTestPage.Styled(item, "width:48px;height:10px");
        page.Layout();

        Assert.Equal(54, item.Size.Width, 1);
    }
}
