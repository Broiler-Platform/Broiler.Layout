using System.Drawing;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS2.1 §10.3.7: the <c>auto</c> side margins of a positioned box take what it leaves between its side
/// insets, whatever makes it as wide as it is. A page centres a dialog so, with
/// <c>left: 0; right: 0; max-width: 600px; margin: 0 auto</c>.
/// </summary>
/// <remarks>
/// <para>
/// They did so for two <c>auto</c> margins and a <c>width</c> only. A box that <c>max-width</c> holds, an
/// image and a table stood at the left inset, and so did any box with one <c>auto</c> margin.
/// </para>
/// <para>
/// Every number is Chromium 159's: how far the box is from the left of its containing block, which is 400px
/// wide, and how wide it is.
/// </para>
/// </remarks>
public sealed class PositionedSideMarginTests
{
    /// <summary>
    /// Two share it, and one takes it all, or lets the box out at the left where it is too wide. The same goes
    /// for a fixed box, in a view as wide. The last two are controls, which pass before and after.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("left:0;right:0;max-width:100px;margin:0 auto", 150, 100)]
    [InlineData("left:0;right:0;max-width:25%;margin:0 auto", 150, 100)]
    [InlineData("left:0;right:0;max-width:100px;padding:0 5px;border:1px solid;margin:0 auto", 144, 112)]
    [InlineData("left:10px;right:50px;max-width:100px;margin:0 auto", 130, 100)]
    [InlineData("left:10%;right:5%;max-width:100px;margin:0 auto", 160, 100)]
    [InlineData("left:0;right:0;max-width:100px;margin-left:auto", 300, 100)]
    [InlineData("left:10px;right:50px;max-width:100px;margin:0 10px 0 auto", 240, 100)]
    [InlineData("left:0;right:0;max-width:100px;margin-right:auto", 0, 100)]
    [InlineData("left:0;right:0;width:100px;margin-left:auto", 300, 100)]
    [InlineData("left:0;right:0;min-width:500px;margin-left:auto", -100, 500)]
    [InlineData("left:0;right:0;min-width:500px;margin:0 auto", 0, 500)]
    [InlineData("left:300px;right:200px;width:100px;margin-left:auto", 200, 100)]
    [InlineData("left:0;right:0;margin:0 auto", 0, 400)]
    [InlineData("left:0;right:0;max-width:100px", 0, 100)]
    public void Auto_Margins_Take_What_The_Box_Leaves_Between_Its_Insets(string style, double left, double width)
    {
        Assert.Equal((left, width), PlaceOf("position:relative;height:50px", "position:absolute;height:10px;" + style));
        Assert.Equal((left, width), PlaceOf("", "position:fixed;height:10px;" + style));
    }

    /// <summary>The <c>auto</c> width of an image or a <c>&lt;canvas&gt;</c> is its natural one, here 60px.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("left:0;right:0;margin:0 auto", 170)]
    [InlineData("left:0;right:0;margin-left:auto", 340)]
    [InlineData("left:0;right:100px;margin:0 auto", 120)]
    [InlineData("left:0;margin:0 auto", 0)]
    public void A_Canvas_Is_Placed_By_Its_Natural_Width(string style, double left) =>
        Assert.Equal((left, 60), PlaceOf("position:relative;height:50px", "position:absolute;" + style,
            box => box.IntrinsicReplacedSize = new SizeF(60, 10)));

    /// <summary>
    /// A table is as wide as its cells, which shows only once it has been laid out. Its content goes with it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:table;margin:0 auto", 170, 60)]
    [InlineData("display:inline-table;margin:0 auto", 170, 60)]
    [InlineData("display:table;margin-left:auto", 340, 60)]
    [InlineData("display:table;margin:0 10px 0 auto", 330, 60)]
    [InlineData("display:table;width:50%;margin:0 auto", 100, 200)]
    [InlineData("display:table;width:50%;margin:0 0 0 auto", 200, 200)]
    [InlineData("display:table", 0, 60)]
    public void A_Table_Is_Placed_By_Its_Cells(string style, double left, double width)
    {
        var page = new LayoutTestPage("400px");
        Style(page.Block, "position:relative;height:50px");
        var table = Styled(page.Block, "position:absolute;top:0;left:0;right:0;" + style);
        var cell = Styled(Styled(table, "display:table-row"), "display:table-cell;padding:0");
        var content = Styled(cell, "width:60px;height:10px");
        page.Layout();

        Assert.Equal((left, width), Place(page.Block, table));
        Assert.Equal((left, 60), Place(page.Block, content));
    }

    /// <summary>Laid out again at another width, the same box has them solved for that.</summary>
    [Fact(Timeout = 600000)]
    public void Each_Layout_Solves_Them_For_Its_Own_Width()
    {
        var page = new LayoutTestPage("400px");
        Style(page.Block, "position:relative;height:50px");
        var box = Styled(page.Block, "position:absolute;left:0;right:0;max-width:100px;height:10px;margin:0 auto");

        foreach (var (width, left, boxWidth) in ((string, double, double)[])[("400px", 150, 100), ("300px", 100, 100), ("80px", 0, 80), ("400px", 150, 100)])
        {
            page.Block.Width = width;
            page.Layout();
            Assert.Equal((left, boxWidth), Place(page.Block, box));
        }
    }

    /// <summary>The place of a box in a 400px block, in a view that is as wide.</summary>
    private static (double Left, double Width) PlaceOf(string container, string style, Action<CssBox>? more = null)
    {
        var page = new LayoutTestPage("400px") { View = new SizeF(400, 768) };
        Style(page.Block, container);
        var box = Styled(page.Block, "top:0;" + style);
        more?.Invoke(box);
        page.Layout();

        return Place(page.Block, box);
    }
}
