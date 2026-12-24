using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The rows of a grid share out the height it has, or are placed in it by <c>align-content</c>, in whatever way
/// it has that height (CSS Grid §11, CSS Box Alignment §5).
/// </summary>
/// <remarks>
/// The rows of a grid with flex containers for items, as here, were as tall as those whatever its height. With
/// other items a <c>height</c> that is a length counted, without the <c>min-height</c> or <c>max-height</c> beside
/// it, and a percentage, a <c>min-height</c> alone, or <c>top</c> and <c>bottom</c> did not. Every number is
/// Chromium 159's.
/// </remarks>
public sealed class GridHeightTests
{
    /// <summary>
    /// Two rows of items 12px tall, each a flex container with a box at its right, in a grid that is 120, 60 or
    /// 100px tall in a block of 120px: each is half as tall as the grid, or both are in its middle or at its end.
    /// </summary>
    [Theory]
    [InlineData("height:120px", 0, 120)]
    [InlineData("height:100%", 0, 120)]
    [InlineData("height:50%", 0, 60)]
    [InlineData("height:calc(100% - 20px)", 0, 100)]
    [InlineData("min-height:60px", 0, 60)]
    [InlineData("min-height:50%", 0, 60)]
    [InlineData("height:20px;min-height:60px", 0, 60)]
    [InlineData("height:90px;max-height:60px", 0, 60)]
    [InlineData("position:absolute;width:200px;height:50%", 0, 60)]
    [InlineData("position:absolute;width:200px;top:10px;bottom:10px", 10, 100)]
    public void The_Rows_Share_Out_The_Height(string style, int top, int height)
    {
        foreach (var (alignment, first, second, row) in new[]
        {
            ("normal", 0, height / 2, height / 2),
            ("center", height / 2 - 12, height / 2, 12),
            ("end", height - 24, height - 12, 12),
        })
        {
            var page = new LayoutTestPage("800px");
            var outer = Styled(page.Block, "position:relative;width:200px;height:120px");
            var grid = Styled(outer, $"display:grid;align-content:{alignment};" + style);
            var items = new[] { Item(grid), Item(grid) };
            page.Layout();

            string expected = $"0,{top},200,{height} 0,{top + first},200,{row} 170,{top + first},30,12"
                + $" 0,{top + second},200,{row} 170,{top + second},30,12";
            Assert.Equal((alignment, expected),
                (alignment, Boxes(grid, items[0], items[0].Boxes[0], items[1], items[1].Boxes[0])));
        }
    }

    /// <summary>
    /// A grid that is positioned, and aligned between its <c>top</c> and <c>bottom</c>, is as tall as its rows:
    /// it has no height for them to share. Here it ends where the block of 100px does.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("grid-template-rows:1fr")]
    [InlineData("align-content:center")]
    public void A_Grid_Aligned_Between_Its_Insets_Is_As_Tall_As_Its_Rows(string style)
    {
        var page = new LayoutTestPage("800px");
        var outer = Styled(page.Block, "position:relative;width:200px;height:100px");
        var grid = Styled(outer, "position:absolute;top:0;right:0;bottom:0;left:0;align-self:end;display:grid;" + style);
        CssBox first = Item(grid), second = Item(grid);
        page.Layout();

        Assert.Equal("0,76,200,24 0,76,200,12 0,88,200,12", Boxes(grid, first, second));
    }

    /// <summary>
    /// A flexible row is as tall as its item, 12px, where the grid has no height, whatever its minimum, and takes
    /// what the row of 10px leaves of a <c>min-height</c> or <c>max-height</c>. That gives a percentage its height,
    /// too, and a <c>max-height</c> holds back no row that is not flexible.
    /// </summary>
    [Theory]
    [InlineData("grid-template-rows:10px minmax(0,1fr)", "0,0,200,22 0,0,200,10 0,10,200,12")]
    [InlineData("grid-template-rows:10px minmax(0,1fr);max-height:16px", "0,0,200,16 0,0,200,10 0,10,200,6")]
    [InlineData("grid-template-rows:10px 1fr;min-height:40px", "0,0,200,40 0,0,200,10 0,10,200,30")]
    [InlineData("grid-template-rows:50% 50%;min-height:40px", "0,0,200,40 0,0,200,20 0,20,200,20")]
    [InlineData("grid-template-rows:10px minmax(5px,30px);max-height:16px", "0,0,200,16 0,0,200,10 0,10,200,30")]
    public void Flexible_And_Percentage_Rows_Go_By_A_Limit(string style, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;" + style);
        CssBox first = Item(grid), second = Item(grid);
        page.Layout();

        Assert.Equal(expected, Boxes(grid, first, second));
    }

    /// <summary>
    /// Where the text is vertical the rows are side by side, and a <c>min-height</c> or <c>max-height</c> is no
    /// limit of what they share: they stay at the left of the grid, each as wide as its item.
    /// </summary>
    [Theory]
    [InlineData("min-height:90px;align-content:end", "0,0,20,12 20,0,20,12")]
    [InlineData("min-height:90px;align-content:center", "0,0,20,12 20,0,20,12")]
    [InlineData("grid-template-rows:auto 1fr;max-height:25px", "0,0,20,12 20,0,20,12")]
    public void The_Rows_Of_Vertical_Text_Do_Not_Share_A_Minimum_Height(string style, string expected)
    {
        var page = new LayoutTestPage("800px");
        var outer = Styled(page.Block, "position:relative;width:200px;height:160px");
        const string Vertical = "writing-mode:vertical-lr;";
        var grid = Styled(outer, Vertical + "display:grid;" + style);
        CssBox first = Styled(grid, Vertical + "width:20px;height:12px"), second = Styled(grid, Vertical + "width:20px;height:12px");
        page.Layout();

        Assert.Equal(expected, Boxes(first, second));
    }

    /// <summary>A percentage of a block that has no height itself comes to nothing, and the rows are 12px tall.</summary>
    [Fact]
    public void A_Percentage_Of_No_Height_Is_None()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(Styled(page.Block, "width:200px"), "display:grid;height:100%;align-content:end");
        var item = Item(grid);
        page.Layout();

        Assert.Equal("0,0,200,12 0,0,200,12", Boxes(grid, item));
    }

    /// <summary>
    /// A percentage height of an item is one of its row, and says nothing of how tall that is to be: an empty item with
    /// <c>height: 100%</c> makes its row no taller. In an inline grid, it was as tall as all of the grid.
    /// </summary>
    [Theory]
    [InlineData("align-content:center", "0,30,30,0 0,30,30,0")]
    [InlineData("", "0,0,30,30 0,30,30,15")]
    [InlineData("grid-template-rows:1fr 2fr", "0,0,30,20 0,20,30,20")]
    public void An_Empty_Item_With_A_Percentage_Height_Does_Not_Size_Its_Row(string style, string expected)
    {
        foreach (string display in (string[])["grid", "inline-grid;vertical-align:top"])
        {
            var page = new LayoutTestPage("800px");
            var grid = Styled(page.Block, $"display:{display};width:64px;height:60px;{style}");
            CssBox all = Styled(grid, "width:30px;height:100%"), half = Styled(grid, "width:30px;height:50%");
            page.Layout();

            Assert.Equal($"{display} {expected}", $"{display} {Boxes(all, half)}");
        }
    }

    /// <summary>
    /// Nor does a percentage in a limit of its height, which holds the item once the row is sized. A <c>max-height</c> leaves
    /// the height that the item declares to its row. A padding goes by the width of the area, which is known, and a grid without
    /// items has the rows of its template.
    /// </summary>
    [Theory]
    [InlineData("height:70px", "height:80px;max-height:70%", "0,0,200,56 0,80,200,0", "0,0,200,56")]
    [InlineData("height:70px", "min-height:50%", "0,0,200,35 0,35,200,35", "0,0,200,70")]
    [InlineData("height:70px;align-content:center", "min-height:50%", "0,35,200,0 0,35,200,0", "0,35,200,0")]
    [InlineData("height:90px", "display:flex;flex-direction:column;height:100%", "0,0,200,45 0,45,200,45", "0,0,200,90")]
    [InlineData("height:60px", "display:grid;height:50%", "0,0,200,15 0,30,200,30", "0,0,200,30")]
    [InlineData("height:60px", "display:grid;grid-template-rows:20px;height:50%", "0,0,200,20 0,40,200,20", "0,0,200,30")]
    [InlineData("height:45px", "display:grid;grid-template-rows:20px 1fr;height:100%", "0,0,200,32.5 0,32.5,200,12.5", "0,0,200,45")]
    [InlineData("", "height:30px;padding:10%;box-sizing:border-box", "0,0,200,40 0,40,200,0", "0,0,200,40")]
    [InlineData("", "height:15px;padding:10%;max-height:max-content", "0,0,200,40 0,40,200,0", "0,0,200,40")]
    [InlineData("height:70px;align-content:start", "height:15px;min-height:5%;max-height:max-content", "0,0,200,0 0,0,200,0", "0,0,200,0")]
    public void An_Empty_Item_Asks_For_No_Percentage_Of_Its_Row(string style, string item, string besideAnother, string alone)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, $"display:grid;width:200px;{style}");
        CssBox first = Styled(grid, item), second = Styled(grid, "");
        var one = Styled(Styled(page.Block, $"display:grid;width:200px;position:absolute;top:0;{style}"), item);
        page.Layout();

        Assert.Equal((besideAnother, alone), (Boxes(first, second), Boxes(one)));
    }

    /// <summary>
    /// Control: that is not so of a positioned box in the grid. It has no row, and is half as tall as what it is positioned
    /// in, also where a column measures the grid as an item.
    /// </summary>
    [Theory]
    [InlineData("", "grid")]
    [InlineData("", "inline-grid;vertical-align:top")]
    [InlineData("display:flex;flex-direction:column", "grid;width:max-content")]
    public void Control_A_Positioned_Box_Has_Its_Percentage_Height(string around, string display)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(Styled(page.Block, "position:relative;height:200px;" + around), $"display:{display}");
        Styled(grid, "width:20px;height:20px");
        var positioned = Styled(grid, "position:absolute;top:0;left:0;width:30px;height:50%");
        page.Layout();

        Assert.Equal("0,0,30,100", Boxes(positioned));
    }

    private static CssBox Item(CssBox grid)
    {
        var item = Styled(grid, "display:flex;justify-content:flex-end");
        Styled(item, "width:30px;height:12px");
        return item;
    }
}
