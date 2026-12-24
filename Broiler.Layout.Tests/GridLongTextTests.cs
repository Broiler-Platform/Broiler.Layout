using System.Drawing;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A long text wraps in a column that is sized by its content, <c>auto</c>, where the grid has no more room for the
/// column to grow into (CSS Grid §11.5, §11.6).
/// </summary>
/// <remarks>
/// <para>
/// Such a column was as wide as the longest line in it, however narrow the grid, and all that was beyond the edge of
/// the page was lost. A grid without <c>grid-template-columns</c> has one, so it was so in the plainest of grids.
/// </para>
/// <para>
/// The long text is 180 words of 32px, 7,192px in one line. Boxes are given as <c>left,top,width,height</c>, and
/// every number is Chromium 159's.
/// </para>
/// </remarks>
public sealed class GridLongTextTests
{
    private const string Short = "bbbbbb";

    private static readonly string Long = Text(180);

    /// <summary>
    /// In a grid 800px wide, with the long text in the first item and a short one in the second, and the other way
    /// round. The text was 7,192px wide in the grids without columns in their template, and in the <c>auto</c>
    /// columns of those with two.
    /// </summary>
    [Theory]
    [InlineData("row-gap:10px", "0,0,800,144 0,154,800,16", "0,0,800,16 0,26,800,144")]
    [InlineData("grid-template-columns:auto", "0,0,800,144 0,144,800,16", "0,0,800,16 0,16,800,144")]
    [InlineData("grid-template-rows:auto 1fr auto;height:600px", "0,0,800,144 0,144,800,456", "0,0,800,16 0,16,800,584")]
    [InlineData("grid-template-columns:auto auto", "0,0,752,160 752,0,48,160", "0,0,48,160 48,0,752,160")]
    [InlineData("grid-template-columns:100px auto", "0,0,100,1440 100,0,700,1440", "0,0,100,176 100,0,700,176")]
    [InlineData("grid-template-columns:1fr", "0,0,800,144 0,144,800,16", "0,0,800,16 0,16,800,144")]
    [InlineData("grid-template-columns:minmax(0,1fr)", "0,0,800,144 0,144,800,16", "0,0,800,16 0,16,800,144")]
    public void It_Wraps_At_The_Width_Of_Its_Column(string style, string longFirst, string shortFirst)
    {
        Assert.Equal(longFirst, Lay(style, Long, Short));
        Assert.Equal(shortFirst, Lay(style, Short, Long));
    }

    /// <summary>
    /// The columns grow alike from the width of their longest words, 32px or 112px here, each as far as its text on
    /// one line, and share what that leaves.
    /// </summary>
    [Fact]
    public void Columns_Share_The_Room_They_Grow_Into()
    {
        string longWords = string.Join(' ', Enumerable.Repeat(new string('a', 14), 60));

        Assert.Equal("0,0,400,288 400,0,400,288", Lay("grid-template-columns:auto auto", Long, Long));
        Assert.Equal("0,0,390,320 410,0,390,320", Lay("grid-template-columns:auto auto;column-gap:20px", Long, Long));
        Assert.Equal("0,0,360,320 360,0,440,320", Lay("grid-template-columns:auto auto", Long, longWords));
        Assert.Equal("0,0,376,320 376,0,48,320 424,0,376,320", Lay("grid-template-columns:auto auto auto", Long, Short, Long));
        Assert.Equal("0,0,112,240 112,0,192,240 304,0,496,240", Lay("grid-template-columns:auto auto auto", Text(3), Text(5), Long));
    }

    /// <summary>
    /// A column of any other kind is as wide as it says beside the long text, here with three words in it, 112px in
    /// one line, and the text has the rest.
    /// </summary>
    [Theory]
    [InlineData("min-content auto", "0,0,32,160 32,0,768,160")]
    [InlineData("max-content auto", "0,0,112,176 112,0,688,176")]
    [InlineData("minmax(min-content,max-content) auto", "0,0,112,176 112,0,688,176")]
    [InlineData("fit-content(80px) auto", "0,0,80,160 80,0,720,160")]
    [InlineData("fit-content(300px) auto", "0,0,112,176 112,0,688,176")]
    [InlineData("minmax(200px,auto) auto", "0,0,200,192 200,0,600,192")]
    [InlineData("minmax(auto,60px) auto", "0,0,60,160 60,0,740,160")]
    [InlineData("25% auto", "0,0,200,192 200,0,600,192")]
    [InlineData("1fr auto", "0,0,32,160 32,0,768,160")]
    [InlineData("auto 1fr", "0,0,112,176 112,0,688,176")]
    public void Other_Columns_Keep_Their_Width_Beside_It(string columns, string expected) =>
        Assert.Equal(expected, Lay("grid-template-columns:" + columns, Text(3), Long));

    /// <summary>
    /// A grid as wide as its content has the width of its text on one line, 192px for five words, and beside a
    /// second column both widths together. Where there is no room for that, it is as wide as the block around it,
    /// 800px, and the text wraps.
    /// </summary>
    [Theory]
    [InlineData("display:inline-grid")]
    [InlineData("float:left")]
    [InlineData("width:fit-content")]
    public void A_Grid_As_Wide_As_Its_Content_Wraps_It_Only_Without_Room(string style)
    {
        Assert.Equal("0,0,192,16", Lay(style, Text(5)));
        Assert.Equal("0,0,192,16 192,0,48,16", Lay(style + ";grid-template-columns:auto auto", Text(5), Short));
        Assert.Equal("0,0,800,144", Lay(style, Long));
    }

    /// <summary>
    /// A column is wider than the grid only for a word that does not fit, 960px here, and the item in the next row
    /// with it.
    /// </summary>
    [Fact]
    public void A_Word_That_Does_Not_Fit_Widens_The_Column() =>
        Assert.Equal("0,0,960,32 0,32,960,16", Lay("", new string('a', 120) + " " + Text(5), Short));

    /// <summary>
    /// Laid out again at another width, as when a window is resized, the text wraps anew: in 400px it takes twice as
    /// many lines, and in 800px as many as before.
    /// </summary>
    [Fact]
    public void It_Wraps_Anew_At_Another_Width()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;row-gap:10px");
        CssBox[] items = [Item(grid, Long), Item(grid, Short)];
        var laid = new List<string>();

        foreach (string width in (string[])["800px", "400px", "800px"])
        {
            page.Block.Width = width;
            page.Layout();
            laid.Add(Boxes(items));
        }

        Assert.Equal(["0,0,800,144 0,154,800,16", "0,0,400,288 0,298,400,16", "0,0,800,144 0,154,800,16"], laid);
    }

    /// <summary>So many words of four letters.</summary>
    private static string Text(int words) => string.Join(' ', Enumerable.Repeat("aaaa", words));

    private static CssBox Item(CssBox grid, string text)
    {
        var item = Styled(grid, "");
        Words(item, text);
        return item;
    }

    /// <summary>Where the items are in a grid with this <paramref name="style"/> in a block 800px wide, one for each text.</summary>
    private static string Lay(string style, params string[] texts)
    {
        // Tall enough that no page ends in a line, which would move it down.
        var page = new LayoutTestPage("800px") { View = new SizeF(1024, 2000) };
        var grid = Styled(page.Block, "display:grid;" + style);
        CssBox[] items = [.. texts.Select(text => Item(grid, text))];
        page.Layout();
        return Boxes(items);
    }
}
