using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A gap, a grid track, a border spacing, the size of an image and the width of a table can be calculations with more
/// than one unit, alone and beside other lengths: the spaces in <c>calc(1rem + 4px)</c> do not end it.
/// </summary>
/// <remarks>
/// <para>
/// A <c>gap</c> was split at every space, and what was left was no length, so there was none. A grid took no function
/// for the size of a track. A border spacing was the first length that an expression without <c>rem</c> found in it,
/// so <c>1rem</c> was none and <c>calc(1rem + 4px)</c> 4px. An image had the size of its bitmap with any function but
/// <c>calc()</c>, unless there was a percentage in it. With one, an inline-block around the image was 0px wide.
/// </para>
/// <para>
/// The font is 16px, and that of the root 16px or 10px. The container is 600px wide, and the boxes in it are 10px
/// tall. The sizes and places are Chromium's.
/// </para>
/// </remarks>
public sealed class LengthCalculationTests
{
    /// <summary>One value for both gaps, or one for the rows and one for the columns.</summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", 20, 20, 14, 14)]
    [InlineData("max(1rem, 4px)", 16, 16, 10, 10)]
    [InlineData("calc(1rem + 4px) 7px", 20, 7, 14, 7)]
    [InlineData("7px calc(1rem + 4px)", 7, 20, 7, 14)]
    [InlineData("max(1rem, 4px) clamp(1px, 1em + 1px, 30px)", 16, 17, 10, 17)]
    [InlineData("\n  calc(1rem\n + 4px)\n\t7px", 20, 7, 14, 7)]
    [InlineData("calc(1rem + 4px)max(1rem, 4px)", 20, 16, 14, 10)] // Minified.
    [InlineData("7px calc(1% + 4px)", 7, 10, 7, 10)]
    [InlineData("calc(1rem - 20px)", 0, 0, 0, 0)] // Below 0, which counts as 0 (CSS Values 4 §10.12).
    // Without a calculation, as before.
    [InlineData("5px 7px", 5, 7, 5, 7)]
    [InlineData("1rem", 16, 16, 10, 10)]
    public void A_Gap(string gap, double rowAt16, double columnAt16, double rowAt10, double columnAt10)
    {
        foreach (var (rootFontSize, row, column) in new[] { ("16px", rowAt16, columnAt16), ("10px", rowAt10, columnAt10) })
        {
            foreach (var property in new[] { "gap", "grid-gap" })
            {
                AssertGaps("grid", box => box.GridTemplateColumns = "100px 100px");
                AssertGaps("flex", box => { box.FlexWrap = "wrap"; box.Width = "250px"; }, ofWidth: 250);

                void AssertGaps(string display, Action<CssBox> style, double ofWidth = 600)
                {
                    var page = new LayoutTestPage("600px");
                    page.Root.FontSize = rootFontSize;
                    var container = Box(page.Block, box => { box.Display = display; style(box); });
                    CssUtils.SetPropertyValue(container, property, gap);
                    var items = Enumerable.Range(0, 3).Select(_ => Box(container, box => { box.Width = "100px"; box.Height = "10px"; })).ToList();
                    page.Layout();

                    double expected = gap.Contains('%') ? column + (0.01 * (ofWidth - 600)) : column;
                    Assert.Equal(100 + expected, items[1].Location.X, 1);
                    Assert.Equal(10 + row, items[2].Location.Y, 1);
                }
            }
        }
    }

    [Theory]
    [InlineData("calc(1rem + 4px) 20px", new double[] { 20, 20 }, new double[] { 14, 20 })]
    [InlineData("max(1rem,4px) 20px", new double[] { 16, 20 }, new double[] { 10, 20 })]
    [InlineData("20px clamp(1px, 1em + 1px, 30px) 1fr", new double[] { 20, 17, 563 }, new double[] { 20, 17, 563 })]
    [InlineData("minmax(calc(1rem + 4px), 1fr) 590px", new double[] { 20, 590 }, new double[] { 14, 590 })]
    [InlineData("fit-content(calc(1rem + 4px)) 20px", new double[] { 20, 20 }, new double[] { 14, 20 })]
    [InlineData("repeat(2, calc(1rem + 4px) 7px)", new double[] { 20, 7, 20, 7 }, new double[] { 14, 7, 14, 7 })]
    [InlineData("[a] calc(1rem + 4px) [b] 20px [c]", new double[] { 20, 20 }, new double[] { 14, 20 })]
    [InlineData("calc(1rem + 4px)max(1rem, 4px)1fr", new double[] { 20, 16, 564 }, new double[] { 14, 10, 576 })] // Minified.
    [InlineData("calc(1rem - 20px) 20px", new double[] { 0, 20 }, new double[] { 0, 20 })]
    // A percentage is one of the 600px.
    [InlineData("calc(10% + 4px) 20px", new double[] { 64, 20 }, new double[] { 64, 20 })]
    [InlineData("min(50%, 10rem) 20px", new double[] { 160, 20 }, new double[] { 100, 20 })]
    [InlineData("max(100px, 100% - 30rem) 1fr", new double[] { 120, 480 }, new double[] { 300, 300 })]
    [InlineData("minmax(calc(10% + 4px), 1fr) 590px", new double[] { 64, 590 }, new double[] { 64, 590 })]
    [InlineData("fit-content(calc(1% + 14px)) 20px", new double[] { 20, 20 }, new double[] { 20, 20 })]
    // Without a calculation, as before.
    [InlineData("20px 10% 1fr", new double[] { 20, 60, 520 }, new double[] { 20, 60, 520 })]
    [InlineData("fit-content(5%) 20px", new double[] { 30, 20 }, new double[] { 30, 20 })]
    public void The_Columns_Of_A_Grid(string columns, double[] at16, double[] at10)
    {
        foreach (var (rootFontSize, expected) in new[] { ("16px", at16), ("10px", at10) })
        {
            var page = new LayoutTestPage("600px");
            page.Root.FontSize = rootFontSize;
            var items = Grid(page, columns, expected.Length, grid => grid.GridTemplateRows = "10px");
            if (columns.Contains("fit-content"))
                Words(items[0], "a a a a a"); // From 8px to 72px wide.
            page.Layout();

            AssertEach(expected, items.Select(item => (double)item.Size.Width));
        }
    }

    /// <summary>As many tracks as fit: of 100px and of 70px here.</summary>
    [Theory]
    [InlineData("repeat(auto-fill, calc(5rem + 20px))", 6, 100, 8, 70)]
    [InlineData("repeat(auto-fill, minmax(calc(5rem + 20px), 1fr))", 6, 100, 8, 75)]
    public void The_Number_Of_Columns(string columns, int countAt16, double widthAt16, int countAt10, double widthAt10)
    {
        foreach (var (rootFontSize, count, width) in new[] { ("16px", countAt16, widthAt16), ("10px", countAt10, widthAt10) })
        {
            var page = new LayoutTestPage("600px");
            page.Root.FontSize = rootFontSize;
            var items = Grid(page, columns, count + 1);
            page.Layout();

            Assert.Equal((count - 1) * width, items[count - 1].Location.X, 1);
            Assert.Equal(0, items[count - 1].Location.Y, 1);
            Assert.Equal(0, items[count].Location.X, 1);
            Assert.All(items, item => Assert.Equal(width, item.Size.Width, 1));
        }
    }

    /// <summary>
    /// Tracks can be rows, and also the implicit ones, beyond those of the template. A percentage of the height of
    /// the grid is one of the content's if it has none.
    /// </summary>
    [Theory]
    [InlineData("calc(1rem + 4px) 30px", null, "auto", 20, 50)]
    [InlineData("calc(1rem + 4px)", "max(1rem, 4px)", "auto", 20, 36)]
    [InlineData(null, "calc(1rem + 4px)", "auto", 20, 40)]
    [InlineData("calc(10% + 4px) 30px", null, "200px", 24, 54)]
    [InlineData("calc(50% + 4px) 30px", null, "auto", 29, 59)]
    [InlineData("50% 30px", null, "auto", 25, 55)] // Without a calculation, as before.
    public void The_Rows_Of_A_Grid(string? rows, string? autoRows, string height, double second, double third)
    {
        var page = new LayoutTestPage("600px");
        var items = Grid(page, "100px", 3, grid =>
        {
            grid.Height = height;
            grid.GridTemplateRows = rows ?? grid.GridTemplateRows;
            grid.GridAutoRows = autoRows ?? grid.GridAutoRows;
        });
        page.Layout();

        Assert.Equal(second, items[1].Location.Y, 1);
        Assert.Equal(third, items[2].Location.Y, 1);
    }

    /// <summary>Other shorthands of lengths take each whole, too.</summary>
    [Fact]
    public void Other_Shorthands()
    {
        var page = new LayoutTestPage("600px");
        var box = Box(page.Block);

        CssUtils.SetPropertyValue(box, "flex", "2 0 calc(1rem + 4px)");
        Assert.Equal(("2", "0", "calc(1rem + 4px)"), (box.FlexGrow, box.FlexShrink, box.FlexBasis));

        CssUtils.SetPropertyValue(box, "columns", "calc(1rem + 4px) 3");
        Assert.Equal(("calc(1rem + 4px)", "3"), (box.ColumnWidth, box.ColumnCount));

        CssUtils.SetPropertyValue(box, "contain-intrinsic-size", "auto calc(1rem + 4px) max(1rem, 4px)");
        Assert.Equal(("auto calc(1rem + 4px)", "max(1rem, 4px)"), (box.ContainIntrinsicWidth, box.ContainIntrinsicHeight));
    }

    /// <summary>One value for both spacings, or one across and one down.</summary>
    [Theory]
    [InlineData("1rem", 16, 16, 10, 10)]
    [InlineData("calc(1rem + 4px)", 20, 20, 14, 14)]
    [InlineData("max(1rem, 4px)", 16, 16, 10, 10)]
    [InlineData("1rem 5px", 16, 5, 10, 5)]
    [InlineData("5px 1rem", 5, 16, 5, 10)]
    [InlineData("calc(1rem + 4px) 5px", 20, 5, 14, 5)]
    [InlineData("5px calc(1rem + 4px)", 5, 20, 5, 14)]
    [InlineData("0 calc(1rem + 4px)", 0, 20, 0, 14)]
    [InlineData("calc(1rem + 4px)0", 20, 0, 14, 0)] // Minified.
    [InlineData("calc(1em + 1px) 1rem", 17, 16, 17, 10)]
    [InlineData("calc(1rem - 20px) 5px", 0, 5, 0, 5)]
    // In no rem and without a calculation, as before.
    [InlineData("5px", 5, 5, 5, 5)]
    [InlineData("5px 7px", 5, 7, 5, 7)]
    [InlineData("1em 2px", 16, 2, 16, 2)]
    [InlineData("0", 0, 0, 0, 0)]
    public void The_Spacing_Of_A_Table(string spacing, double acrossAt16, double downAt16, double acrossAt10, double downAt10)
    {
        foreach (var (rootFontSize, across, down) in new[] { ("16px", acrossAt16, downAt16), ("10px", acrossAt10, downAt10) })
        {
            var page = new LayoutTestPage("600px");
            page.Root.FontSize = rootFontSize;
            var table = Table(page.Block, table => table.BorderSpacing = spacing);
            var (first, second) = (Row(table, [30, 40]), Row(table, [30, 40]));
            page.Layout();

            Assert.Equal(across, first[0].Location.X, 1);
            Assert.Equal((2 * across) + 30, first[1].Location.X, 1);
            Assert.Equal((3 * across) + 70, table.Size.Width, 1);
            Assert.Equal(down, first[0].Location.Y, 1);
            Assert.Equal((2 * down) + 10, second[0].Location.Y, 1);
        }
    }

    /// <summary>An image of 40×40px keeps its ratio where only one side is given.</summary>
    [Theory]
    [InlineData("max(5rem, 4px)", "10px", 80, 10, 50, 10)]
    [InlineData("max(5rem, 4px)", null, 80, 80, 50, 50)]
    [InlineData("calc(5rem + 4px)", null, 84, 84, 54, 54)]
    [InlineData(null, "min(5rem, 100px)", 80, 80, 50, 50)]
    [InlineData("clamp(10px, 5rem, 60px)", "max(1rem, 4px)", 60, 16, 50, 10)]
    [InlineData("calc(1rem - 20px)", "10px", 0, 10, 0, 10)] // Below 0, which counts as 0.
    // A percentage is one of the 600px.
    [InlineData("min(100%, 5rem)", null, 80, 80, 50, 50)]
    [InlineData("calc(10% + 4px)", "10px", 64, 10, 64, 10)]
    // Without a calculation, as before.
    [InlineData("80px", "10px", 80, 10, 80, 10)]
    [InlineData("10%", null, 60, 60, 60, 60)]
    [InlineData(null, null, 40, 40, 40, 40)]
    public void The_Size_Of_An_Image(string? width, string? height, double widthAt16, double heightAt16, double widthAt10, double heightAt10)
    {
        foreach (var (rootFontSize, expectedWidth, expectedHeight) in new[] { ("16px", widthAt16, heightAt16), ("10px", widthAt10, heightAt10) })
        {
            var page = new LayoutTestPage("600px");
            page.Root.FontSize = rootFontSize;
            var image = Image(page.Block, 40, 40, image => { image.Width = width ?? image.Width; image.Height = height ?? image.Height; });
            page.Layout();

            Assert.Equal(expectedWidth, image.Words[0].Width, 1);
            Assert.Equal(expectedHeight, image.Words[0].Height, 1);
        }
    }

    /// <summary>
    /// A percentage in the width of an image is one of its container, whose width is that of the image where it has
    /// no other. The image counts as if its width were <c>auto</c> for that, 400px here, but it gives way where there
    /// is less room than that (CSS Sizing 3 §5.2): the second pair is in a block of 100px.
    /// </summary>
    [Theory]
    [InlineData("min(100%, 300px)", 400, 300, 100, 100)]
    [InlineData("calc(100% - 20px)", 400, 380, 100, 80)]
    [InlineData("max(50%, 30px)", 400, 200, 100, 50)]
    [InlineData("calc(50% + 30px)", 400, 230, 100, 80)]
    [InlineData("calc(5rem + 40px)", 120, 120, 120, 120)]
    [InlineData("120px", 120, 120, 120, 120)] // Without a calculation, as before.
    public void An_Image_In_A_Container_That_Fits_It(string width, double container, double image, double containerIn100, double imageIn100)
    {
        AssertWidths(block => Box(block, box => box.Display = CssConstants.InlineBlock));
        AssertWidths(block => Box(block, box => box.Float = "left"));
        AssertWidths(block => Box(block, box => box.Position = "absolute"));
        AssertWidths(block => Box(Box(block, box => box.Display = "flex")));
        AssertWidths(block => Row(Table(block, _ => { }), [null], content: false)[0]);

        void AssertWidths(Func<CssBox, CssBox> addContainer)
        {
            foreach (var (room, containerWidth, imageWidth) in new[] { ("600px", container, image), ("100px", containerIn100, imageIn100) })
            {
                var page = new LayoutTestPage(room);
                page.Block.Position = "relative";
                var box = addContainer(page.Block);
                var word = Image(box, 400, 200, image => image.Width = width).Words[0];
                page.Layout();

                Assert.Equal(containerWidth, box.Size.Width, 1);
                Assert.Equal(imageWidth, word.Width, 1);
                Assert.Equal(imageWidth / 2, word.Height, 1);
            }
        }
    }

    /// <summary>
    /// So it does in the tracks of a grid. One that did not would keep the grid from laying its items out in their
    /// cells, as text does that has to wrap in them.
    /// </summary>
    [Theory]
    [InlineData("min(100%, 300px)", "1fr 1fr", 300, 300)]
    [InlineData("min(100%, 300px)", "200px 1fr", 200, 200)]
    [InlineData("min(100%, 300px)", "auto 50px", 300, 550)]
    [InlineData("calc(100% - 20px)", "1fr 2fr", 180, 200)]
    [InlineData("calc(100% - 20px)", "max-content 1fr", 380, 400)]
    [InlineData("calc(50% + 30px)", "20px 1fr", 40, 20)]
    [InlineData("min(100%, 300px)", "min-content 1fr", 0, 0)]
    [InlineData("calc(100% - 20px)", "min-content 1fr", 0, 0)]
    // Without a calculation, as before.
    [InlineData("100%", "1fr 1fr", 300, 300)]
    [InlineData("100%", "min-content 1fr", 0, 0)]
    public void An_Image_In_A_Grid(string width, string columns, double imageWidth, double second)
    {
        var page = new LayoutTestPage("600px");
        var grid = Box(page.Block, box => { box.Display = "grid"; box.GridTemplateColumns = columns; });
        var word = Image(Box(grid), 400, 200, image => image.Width = width).Words[0];
        var beside = Box(grid, box => box.Height = "10px");
        page.Layout();

        Assert.Equal(imageWidth, word.Width, 1);
        Assert.Equal(second, beside.Location.X, 1);
        Assert.Equal(0, beside.Location.Y, 1);
    }

    /// <summary>How far the page reaches is a matter of the size that an image has, and not of that of its bitmap.</summary>
    [Theory]
    [InlineData("min(100%, 500px)", 1024)]
    [InlineData("calc(100% + 1000px)", 1600)]
    [InlineData("500px", 1024)] // Without a calculation, as before.
    [InlineData("auto", 2000)]
    public void The_Width_Of_The_Page_Around_An_Image(string width, double expected)
    {
        var page = new LayoutTestPage("600px");
        Image(page.Block, 2000, 100, image => image.Width = width);
        page.Layout();

        Assert.Equal(expected, page.Root.LayoutEnvironment.ActualSize.Width, 1);
    }

    /// <summary>Cells of 80px and 90px, with little in them, take less in a table that is narrower than both.</summary>
    [Theory]
    [InlineData("calc(6rem + 4px)", 100, 64)]
    [InlineData("max(6rem, 4px)", 96, 60)]
    [InlineData("calc(10% + 40px)", 100, 100)]
    [InlineData("min(100%, 6rem)", 96, 60)]
    [InlineData("calc(20rem + 4px)", 324, 204)]
    // Without a calculation, as before.
    [InlineData("100px", 100, 100)]
    [InlineData("50%", 300, 300)]
    [InlineData("auto", 170, 170)]
    public void The_Width_Of_A_Table(string width, double at16, double at10)
    {
        foreach (var (rootFontSize, expected) in new[] { ("16px", at16), ("10px", at10) })
        {
            var page = new LayoutTestPage("600px");
            page.Root.FontSize = rootFontSize;
            var table = Table(page.Block, table => table.Width = width);
            var cells = Row(table, [80, 90]);
            page.Layout();

            Assert.Equal(expected, table.Size.Width, 1);
            Assert.Equal(expected, cells[1].ActualRight, 1);
        }
    }

    [Theory]
    [InlineData("calc(6rem + 4px)", 100, 64)]
    [InlineData("min(50%, 6rem)", 96, 60)]
    [InlineData("calc(10% + 40px)", 100, 100)]
    // Without a calculation, as before.
    [InlineData("100px", 100, 100)]
    [InlineData("none", 400, 400)]
    public void The_Maximum_Width_Of_A_Table(string maxWidth, double at16, double at10)
    {
        foreach (var (rootFontSize, expected) in new[] { ("16px", at16), ("10px", at10) })
        {
            var page = new LayoutTestPage("600px");
            page.Root.FontSize = rootFontSize;
            var table = Table(page.Block, table => { table.Width = "400px"; table.MaxWidth = maxWidth; });
            Row(table, [80, 90]);
            page.Layout();

            Assert.Equal(expected, table.Size.Width, 1);
        }
    }

    /// <summary>
    /// A table is laid out by the fixed algorithm only if it has a width. Its columns are 100px each then, where the
    /// automatic one gives most of it to the first.
    /// </summary>
    [Theory]
    [InlineData("calc(10rem + 40px)")]
    [InlineData("calc(20% + 5rem)")]
    [InlineData("max(200px, 5rem)")]
    [InlineData("200px")] // Without a calculation, as before.
    public void The_Width_Of_A_Fixed_Table(string width)
    {
        var page = new LayoutTestPage("600px");
        var table = Table(page.Block, table => { table.TableLayout = "fixed"; table.Width = width; });
        var cells = Row(table, [null, null]);
        Words(cells[0], "aa aa aa");
        page.Layout();

        AssertEach([100, 100], cells.Select(cell => (double)cell.Size.Width));
    }

    /// <summary>The items of a grid, each in the next cell.</summary>
    private static List<CssBox> Grid(LayoutTestPage page, string columns, int items, Action<CssBox>? style = null)
    {
        var grid = Box(page.Block, box => { box.Display = "grid"; box.GridTemplateColumns = columns; style?.Invoke(box); });
        return [.. Enumerable.Range(0, items).Select(_ => Box(grid, box => box.Height = "10px"))];
    }

    private static CssBox Table(CssBox parent, Action<CssBox> style) =>
        Box(parent, box => { box.Display = CssConstants.Table; box.BorderSpacing = "0"; style(box); });

    /// <summary>A row of cells with the widths given, each around a box of 10px if it is to have content.</summary>
    private static List<CssBox> Row(CssBox table, int?[] widths, bool content = true)
    {
        var row = Box(table, box => box.Display = CssConstants.TableRow);
        return [.. widths.Select(width => Box(row, box =>
        {
            box.Display = CssConstants.TableCell;
            box.Width = width is null ? CssConstants.Auto : width + "px";
            if (content)
                Box(box, inside => { inside.Width = "10px"; inside.Height = "10px"; });
        }))];
    }

    private static void AssertEach(double[] expected, IEnumerable<double> actual) =>
        Assert.Equal(expected, actual.Select(static size => Math.Round(size, 1)));
}
