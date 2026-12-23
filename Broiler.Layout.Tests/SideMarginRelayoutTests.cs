using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// The same boxes laid out again at another width solve their side margins for that width (CSS2.1
/// §10.3.3), as a host lays a page out that is resized, or that it gave no width.
/// </summary>
/// <remarks>
/// <para>
/// What the margins came to in the first layout was written over what they were specified as, and
/// every layout after it kept that: a 200px block with <c>margin: 0 auto</c>, 400px in on a 1000px
/// page, stayed 400px in at 600px, where browsers put it 200px in. See
/// <see cref="LayoutIdempotenceTests"/> for other state that outlived its layout.
/// </para>
/// <para>
/// Each number was measured in Chromium 159, in a page laid out at that width alone.
/// </para>
/// </remarks>
public sealed class SideMarginRelayoutTests
{
    /// <summary>
    /// How far a 200px block is from the left of a container as wide as the page, laid out 1000, 600,
    /// 160 and again 1000px wide. The block was where the first layout put it in all four, in a box
    /// that is measured first at the left.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("block")]
    [InlineData("float")]
    [InlineData("inline-block")]
    [InlineData("flex item")]
    [InlineData("table cell")]
    public void Each_Layout_Solves_Them_For_Its_Own_Width(string container)
    {
        AssertLefts("0 0 0 0", "ltr", "0", "0");
        AssertLefts("400 200 0 400", "ltr", "auto", "auto");
        AssertLefts("800 400 0 800", "ltr", "auto", "0");
        AssertLefts("790 390 0 790", "ltr", "auto", "10px");
        AssertLefts("800 400 -40 800", "rtl", "0", "0");
        AssertLefts("400 200 -40 400", "rtl", "auto", "auto");
        AssertLefts("0 0 -40 0", "rtl", "0", "auto");
        AssertLefts("780 380 -60 780", "rtl", "10px", "20px");

        void AssertLefts(string expected, string direction, string marginLeft, string marginRight)
        {
            var page = new LayoutTestPage("1000px");
            var box = Container(page, container, direction);
            var block = Block(box, "200px", marginLeft, marginRight);

            Assert.Equal(expected, AtEach(page, () => block.Location.X - box.ClientLeft, "1000px", "600px", "160px", "1000px"));
        }
    }

    /// <summary>
    /// After a 100px left float, in the space beside it: a 200px block with <c>overflow: hidden</c> and
    /// <c>margin: 0 auto</c> is 450px in at 1000px and 250px in at 600px. Passes before, too.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Beside_A_Float_Each_Layout_Solves_Them_Too()
    {
        var page = new LayoutTestPage("1000px");
        LayoutTestPage.Float(page.Block, CssConstants.Left, 100, 30);
        var block = Block(page.Block, "200px", "auto", "auto");
        block.Overflow = "hidden";

        Assert.Equal("450 250 450", AtEach(page, () => block.Location.X, "1000px", "600px", "1000px"));
    }

    /// <summary>
    /// A box is measured with an <c>auto</c> margin as zero (CSS Sizing 3 §5.2.1), and not as what it
    /// came to in the layout before. A float at least half as wide as the page, around a 200px block
    /// with <c>margin: 0 auto</c>, is 500px wide at 1000px and leaves the block 300px. At 400px the
    /// block is all there is in it, and with those 300px it would be 400px wide.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void What_They_Came_To_Is_No_Part_Of_The_Next_Measure()
    {
        var page = new LayoutTestPage("1000px");
        var box = LayoutTestPage.Box(page.Block, box => (box.Float, box.MinWidth) = ("left", "50%"));
        var block = Block(box, "200px", "auto", "auto");

        Assert.Equal("500 200 500", AtEach(page, () => box.Size.Width, "1000px", "400px", "1000px"));
        Assert.Equal("150 0 150", AtEach(page, () => block.Location.X, "1000px", "400px", "1000px"));
    }

    /// <summary>
    /// A page of no given width is laid out in unbounded space, 99999px, and then as wide as that found
    /// its content to be: 300px for a 300px block and a 200px one, whose margins then share 100px. The
    /// first layout gave them all that space, and the page was 99799px wide for them, or the block was
    /// at its left where it was measured first.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("block", "ltr", "auto", "auto", 50)]
    [InlineData("block", "ltr", "auto", "0", 100)]
    [InlineData("block", "rtl", "0", "0", 100)]
    [InlineData("flex item", "ltr", "auto", "auto", 50)]
    [InlineData("flex item", "rtl", "0", "0", 100)]
    [InlineData("table cell", "ltr", "auto", "auto", 50)]
    public void A_Page_Of_No_Given_Width_Is_As_Wide_As_Its_Content(
        string container, string direction, string marginLeft, string marginRight, double expected)
    {
        var page = new LayoutTestPage("auto");
        var box = Container(page, container, direction);
        LayoutTestPage.Box(box, wide => (wide.Width, wide.Height) = ("300px", "5px"));
        var block = Block(box, "200px", marginLeft, marginRight);
        var environment = page.Root.LayoutEnvironment;

        page.Root.Size = new SizeF(99999, 0);
        page.Layout();
        Assert.Equal(300, environment.ActualSize.Width, 1);

        page.Root.Size = new SizeF(environment.ActualSize.Width, 0);
        environment.ActualSize = SizeF.Empty;
        page.Layout();
        Assert.Equal(300, environment.ActualSize.Width, 1);
        Assert.Equal(expected, block.Location.X - box.ClientLeft, 1);
    }

    /// <summary>
    /// Control, which passes before and after: a table places its captions by itself, from the margins
    /// they are specified with, which count into how narrow it can be. Half as wide as the page, it is
    /// 400px wide at 800px and 200px at 400px, and a caption of <c>auto</c> width as wide as the table.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("top", "auto", "400 200 400")]
    [InlineData("top", "50px", "50 50 50")]
    [InlineData("bottom", "auto", "400 200 400")]
    [InlineData("bottom", "50px", "50 50 50")]
    public void Control_The_Auto_Margins_Of_A_Caption_Widen_No_Table(string side, string captionWidth, string captionWidths)
    {
        var page = new LayoutTestPage("800px");
        var table = LayoutTestPage.Box(page.Block, box => (box.Display, box.Width) = ("table", "50%"));
        var caption = Block(table, captionWidth, "auto", "auto");
        (caption.Display, caption.CaptionSide) = ("table-caption", side);
        LayoutTestPage.Box(Cell(table), box => (box.Width, box.Height) = ("120px", "10px"));
        var found = new List<int>();

        Assert.Equal("400 200 400", AtEach(page, () =>
        {
            found.Add((int)Math.Round(caption.Size.Width));
            return table.Size.Width;
        }, "800px", "400px", "800px"));
        Assert.Equal(captionWidths, string.Join(" ", found));
    }

    /// <summary>A container of the given kind that takes the width of the page's block.</summary>
    private static CssBox Container(LayoutTestPage page, string kind, string direction) => kind switch
    {
        "block" => LayoutTestPage.Box(page.Block, box => box.Direction = direction),
        "float" => LayoutTestPage.Box(page.Block, box => (box.Direction, box.Float, box.Width) = (direction, "left", "100%")),
        "inline-block" => LayoutTestPage.Box(page.Block, box => (box.Direction, box.Display, box.Width) = (direction, "inline-block", "100%")),
        "flex item" => LayoutTestPage.Box(
            LayoutTestPage.Box(page.Block, box => box.Display = "flex"),
            box => (box.Direction, box.FlexGrow, box.FlexBasis, box.MinWidth, box.IsMinWidthSpecified) = (direction, "1", "0", "0", true)),
        "table cell" => Cell(
            LayoutTestPage.Box(page.Block, box => (box.Display, box.Width, box.TableLayout) = ("table", "100%", "fixed")),
            box => box.Direction = direction),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static CssBox Cell(CssBox table, Action<CssBox>? style = null)
    {
        var rows = LayoutTestPage.Box(table, box => box.Display = "table-row-group");
        var row = LayoutTestPage.Box(rows, box => box.Display = "table-row");
        return LayoutTestPage.Box(row, box =>
        {
            box.Display = "table-cell";
            style?.Invoke(box);
        });
    }

    private static CssBox Block(CssBox parent, string width, string marginLeft, string marginRight) =>
        LayoutTestPage.Box(parent, box =>
            (box.Width, box.Height, box.MarginLeft, box.MarginRight) = (width, "10px", marginLeft, marginRight));

    /// <summary>What <paramref name="measure"/> finds after each of the page's layouts, at each width in turn.</summary>
    private static string AtEach(LayoutTestPage page, Func<double> measure, params string[] widths)
    {
        var found = new List<int>();

        foreach (string width in widths)
        {
            page.Block.Width = width;
            page.Layout();
            found.Add((int)Math.Round(measure(), MidpointRounding.AwayFromZero));
        }

        return string.Join(" ", found);
    }
}
