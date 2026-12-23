using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A size that is a function of a percentage, as <c>calc(100% - 40px)</c>, is a percentage like a plain one,
/// and a percentage height without a height to refer to is auto, also at second hand (CSS2.1 §10.5, CSS
/// Sizing 3 §5.2.1).
/// </summary>
/// <remarks>
/// Words are 8px wide a letter and 16px tall. The page is 1024×768px, and every size is Chromium's.
/// </remarks>
public sealed class PercentageSizeTests
{
    /// <summary>
    /// A box as wide as its content is 64px wide around "longword", and the block holding the word 24px, 40px
    /// less. The box was 984px wide around a function of a percentage, as wide as the page allowed.
    /// </summary>
    [Theory]
    [InlineData("float:left", "calc(100% - 40px)", 24)]
    [InlineData("display:inline-block", "calc(100% - 40px)", 24)]
    [InlineData("position:absolute", "calc(100% - 40px)", 24)]
    [InlineData("float:left", "min(100%, 40px)", 40)]
    [InlineData("float:left", "50%", 32)]
    public void A_Box_As_Wide_As_Its_Content_Takes_A_Percentage_For_Auto(string style, string width, float expected)
    {
        var page = new LayoutTestPage("1000px");
        var box = Styled(page.Block, style);
        var block = Styled(box, "width:" + width);
        Words(block, "longword");
        page.Layout();

        Assert.Equal(64, box.Size.Width, 1);
        Assert.Equal(expected, block.Size.Width, 1);
    }

    /// <summary>
    /// A table's <c>width</c> and <c>max-width</c> may be functions. They were taken for none, so the table
    /// was as wide as its word, or as its <c>width</c>, and with <c>table-layout: fixed</c> its columns as
    /// wide as theirs.
    /// </summary>
    [Theory]
    [InlineData("width:calc(100% - 40px)", 360)]
    [InlineData("width:min(100%, 200px)", 200)]
    [InlineData("width:900px;max-width:calc(100% - 40px)", 360)]
    [InlineData("width:calc(100% - 40px);table-layout:fixed", 360)]
    public void A_Table_Can_Have_A_Function_For_Its_Width(string style, float width)
    {
        var page = new LayoutTestPage("400px");
        var table = Styled(page.Block, "display:table;" + style);
        var row = Styled(table, "display:table-row");
        var first = Styled(row, "display:table-cell");
        Words(first, "word");
        Words(Styled(row, "display:table-cell"), "longerword");
        page.Layout();

        Assert.Equal(width, table.Size.Width, 1);

        if (style.Contains("fixed"))
            Assert.Equal(width / 2, first.Size.Width, 1);
    }

    /// <summary>
    /// In a block with an auto height, a percentage height is auto, and so is one of that, or in a block as tall
    /// as its content: each box is as tall as the word in the innermost. The inner one had no height, and one
    /// that hides what overflows had none even alone, so the word was not to be seen. In a 200px block, 100%
    /// and half of that are 200px and 100px.
    /// </summary>
    [Theory]
    [InlineData("height:auto", "height:100%", "height:100%", 16, 16)]
    [InlineData("height:auto", "height:100%", "height:50%", 16, 16)]
    [InlineData("height:auto", "height:auto", "height:100%;overflow:hidden", 16, 16)]
    [InlineData("height:auto", "height:auto", "height:calc(100% - 5px);overflow:auto", 16, 16)]
    [InlineData("height:auto", "height:100%", "height:100%;overflow:hidden", 16, 16)]
    [InlineData("height:200px", "height:max-content", "height:100%", 16, 16)]
    [InlineData("height:200px", "height:fit-content", "height:100%;overflow:hidden", 16, 16)]
    [InlineData("height:200px", "height:100%", "height:50%", 200, 100)]
    [InlineData("height:200px", "height:100%", "height:5%;overflow:hidden", 200, 10)]
    public void A_Percentage_Of_An_Auto_Height_Is_Auto(string block, string outer, string inner, float outerHeight, float innerHeight)
    {
        var page = new LayoutTestPage("400px");
        Style(page.Block, block);
        var outerBox = Styled(page.Block, outer);
        var innerBox = Styled(outerBox, inner);
        Words(innerBox, "word");
        page.Layout();

        Assert.Equal(outerHeight, Height(outerBox), 1);
        Assert.Equal(innerHeight, Height(innerBox), 1);

    }

    /// <summary>
    /// A percentage is of the height the block ends up with, by its <c>min-height</c> or <c>max-height</c>
    /// (CSS2.1 §10.7): 200px in each of these. It was of the <c>height</c> alone, and half of a block with
    /// <c>height: 150px; min-height: 200px</c> was 75px; and with <c>height: 0</c> it was nothing.
    /// </summary>
    [Theory]
    [InlineData("height:0;min-height:200px")]
    [InlineData("height:150px;min-height:200px")]
    [InlineData("height:300px;max-height:200px")]
    [InlineData("height:150px;min-height:220px;padding-top:20px;box-sizing:border-box")]
    public void A_Percentage_Is_Of_The_Height_Its_Block_Ends_Up_With(string block)
    {
        foreach (string inner in (string[])["height:50%", "display:inline-block;height:50%", "min-height:50%"])
        {
            var page = new LayoutTestPage("400px");
            var box = Styled(Styled(page.Block, block), inner);
            Words(box, "word");
            page.Layout();

            Assert.Equal(100, Height(box), 1);
        }
    }

    /// <summary>
    /// And of its content box, also where an <c>aspect-ratio</c> gives it its height: half of 100px, and not of
    /// the 120 with its padding, or half of 80px where those 100 are its border box's; and of 40 or 160px where
    /// a limit makes it that.
    /// </summary>
    [Theory]
    [InlineData("box-sizing:content-box", 50)]
    [InlineData("box-sizing:border-box", 40)]
    [InlineData("max-height:40px", 20)]
    [InlineData("min-height:160px", 80)]
    public void A_Percentage_Limit_Is_Of_The_Height_An_Aspect_Ratio_Gives(string style, float half)
    {
        var page = new LayoutTestPage("400px");
        var square = Styled(page.Block, $"width:100px;aspect-ratio:1 / 1;padding-top:20px;{style}");
        var least = Styled(square, "min-height:50%");
        var most = Styled(square, "max-height:50%");
        Styled(most, "height:300px");
        page.Layout();

        Assert.Equal(half, Height(least), 1);
        Assert.Equal(half, Height(most), 1);
    }

    /// <summary>
    /// What <c>height: 100%</c> comes to is asked once of each box around it. It was twice, and took twice as
    /// long with every box in another: half a second for 18 of them, and years for the 40 here.
    /// </summary>
    [Fact(Timeout = 60000)]
    public void Percentage_Heights_In_Each_Other_Are_Resolved_Once()
    {
        foreach (string block in (string[])["height:auto", "height:200px"])
        {
            var page = new LayoutTestPage("400px");
            Style(page.Block, block);
            var inner = page.Block;
            for (int level = 0; level < 40; level++)
                inner = Styled(inner, "height:100%");
            Words(inner, "word");
            page.Layout();

            Assert.Equal(block == "height:auto" ? 16 : 200, Height(inner), 1);
        }
    }

    /// <summary>
    /// So is the height of a grid that is a function of a percentage there: its rows are as tall as the
    /// words in them. The 100px of the function were taken for the height, and made two rows of 50px.
    /// </summary>
    [Fact]
    public void A_Grid_Takes_A_Function_Of_A_Percentage_For_No_Height()
    {
        var page = new LayoutTestPage("400px");
        var grid = Styled(page.Block, "display:grid;grid-template-rows:1fr 1fr;height:calc(50% + 100px)");
        CssBox[] items = [Styled(grid, ""), Styled(grid, "")];
        foreach (var item in items)
            Words(item, "word");
        page.Layout();

        Assert.Equal([16.0, 16.0], items.Select(Height));
    }

    private static double Height(CssBox box) => box.ActualBottom - box.Location.Y;
}
