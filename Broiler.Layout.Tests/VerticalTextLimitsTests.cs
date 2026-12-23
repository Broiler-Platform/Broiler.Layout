using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>min-width</c> and <c>max-width</c> hold the width of a box with vertical text, and <c>min-height</c> and
/// <c>max-height</c> its height, as they do with horizontal text (CSS 2.1 §10.4, §10.7).
/// </summary>
/// <remarks>
/// <para>
/// Such a box is laid out on its side, as wide as its lines are long, and turned afterwards. Its width and its height were
/// turned for that, and its limits were not: a float with <c>min-width: 200px</c> was 16px wide, as its line is, and one
/// with <c>min-height: 200px</c> was 200px high and 200px wide.
/// </para>
/// <para>
/// The text here is 144px long, on lines of 16px, in a block 500px wide. All sizes are Chromium 159's.
/// </para>
/// </remarks>
public sealed class VerticalTextLimitsTests
{
    private const string Text = "some words of text";
    private static readonly Uri BaseUrl = new("file:///vertical-text-limits.html");

    /// <summary>
    /// The sizes are those with <c>min-width: 200px</c> and <c>min-height: 200px</c>, and with a height of 100px, which
    /// makes two lines of the text, and <c>max-width: 20px</c> or <c>max-height: 60px</c>, which makes three.
    /// </summary>
    [Theory]
    [InlineData("height:400px", "float:left", "200x144 16x200 20x100 48x60")]
    [InlineData("height:400px", "float:right", "200x144 16x200 20x100 48x60")]
    [InlineData("height:400px", "height:fit-content", "200x144 16x200 20x100 48x60")]
    [InlineData("height:400px;position:relative", "position:absolute", "200x144 16x200 20x100 48x60")]
    [InlineData("height:400px;position:relative", "position:absolute;left:0;right:0;justify-self:start", "200x144 16x200 20x100 48x60")]
    [InlineData("height:400px", "display:inline-block", "200x144 16x200 20x100 48x60")]
    [InlineData("height:auto", "display:block", "200x144 16x200 20x100 48x60")]
    [InlineData("height:400px;display:flex;flex-direction:column", "", "500x144 500x200 20x100 500x60")]
    [InlineData("height:400px;display:flex;flex-direction:column;align-items:flex-start", "", "200x144 16x200 20x100 48x60")]
    [InlineData("height:400px;display:grid;align-items:start;justify-items:start", "", "200x144 16x200 20x100 48x60")]
    [InlineData("writing-mode:vertical-rl;width:400px;height:400px", "", "200x400 16x400 20x100 48x60")]
    [InlineData("writing-mode:vertical-rl;width:400px;height:400px", "float:left", "200x144 16x200 20x100 48x60")]
    [InlineData("writing-mode:vertical-rl;width:400px;height:400px", "display:inline-block", "200x144 16x200 20x100 48x60")]
    public void A_Limit_Holds_The_Side_It_Names(string container, string box, string sizes) =>
        AssertSizes(sizes, container, box);

    /// <summary>The other writing modes with vertical lines have the same sizes.</summary>
    [Theory]
    [InlineData("vertical-lr")]
    [InlineData("sideways-rl")]
    [InlineData("sideways-lr")]
    public void It_Does_In_Every_Vertical_Writing_Mode(string mode) =>
        AssertSizes("200x144 16x200 20x100 48x60", "height:400px", "float:left", mode);

    /// <summary>
    /// A percentage is one of the same side of the containing block, here 500px by 400px, or its padding box for a
    /// positioned box. In a block with vertical text, 300px by 200px, the two are laid out on their sides together, and
    /// where that has no width, it has none by its text, and a percentage of it holds nothing.
    /// </summary>
    [Theory]
    [InlineData("height:400px", "float:left;max-height:25%", "32x100")]
    [InlineData("height:400px", "float:left;min-height:75%", "16x300")]
    [InlineData("height:400px", "float:left;min-width:50%", "250x144")]
    [InlineData("height:400px", "float:left;height:100px;max-width:5%", "25x100")]
    [InlineData("height:400px", "float:left;max-height:calc(25% - 20px)", "32x80")]
    [InlineData("height:400px", "display:inline-block;max-height:25%", "32x100")]
    [InlineData("height:400px", "display:inline-block;min-width:50%", "250x144")]
    [InlineData("height:200px;position:relative", "position:absolute;min-height:90%", "16x180")]
    [InlineData("height:200px;position:relative", "position:absolute;min-width:50%", "250x144")]
    [InlineData("height:200px;position:relative;padding:20px", "position:absolute;left:0;top:0;max-height:25%", "48x60")]
    [InlineData("writing-mode:vertical-rl;width:300px;height:200px", "float:left;min-height:90%", "16x180")]
    [InlineData("writing-mode:vertical-rl;width:300px;height:200px", "float:left;max-height:25%", "64x50")]
    [InlineData("writing-mode:vertical-rl;width:300px;height:200px", "float:left;min-width:50%", "150x144")]
    [InlineData("writing-mode:vertical-rl;width:300px;height:200px", "max-width:5%", "15x200")]
    [InlineData("writing-mode:vertical-rl;height:200px", "min-width:50%", "16x200")]
    [InlineData("writing-mode:vertical-rl;height:200px", "float:left;max-width:5%", "16x144")]
    public void A_Percentage_Is_One_Of_The_Side_It_Limits(string container, string box, string size) =>
        Assert.Equal(size, SizeOf(Lay(container, box)));

    /// <summary>
    /// The lines of vertical text have as much room in a block without a height as the view is high, here 768px, or as the
    /// <c>max-height</c> of that block allows (CSS Writing Modes 4 §7.3.1), and a percentage in the limits of the height is
    /// one of that. It held nothing. In a view that is as high as the page turns out to be, it still does.
    /// </summary>
    [Theory]
    [InlineData("height:auto", "float:left;min-height:50%", "16x384", "16x144")]
    [InlineData("height:auto", "float:left;max-height:10%", "48x76.8", "16x144")]
    [InlineData("height:auto", "min-height:50%", "16x384", "16x144")]
    [InlineData("height:auto", "display:inline-block;max-height:10%", "48x76.8", "16x144")]
    [InlineData("max-height:200px", "float:left;min-height:90%", "16x180", "16x144")]
    [InlineData("max-height:200px", "float:left;max-height:25%", "64x50", "16x144")]
    [InlineData("height:auto", "float:left;min-width:50%", "250x144", "250x144")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "min-height:50%", "16x384", "16x144")]
    public void In_A_Block_Without_A_Height_It_Is_One_Of_The_View(string container, string box, string size, string inAnyHeight)
    {
        Assert.Equal(size, SizeOf(Lay(container, box)));
        Assert.Equal(inAnyHeight, SizeOf(Lay(container, box, viewHeight: 99999)));
    }

    /// <summary>
    /// A flex column without a height is as high as that lets its items be. It took no notice of the percentage, and the
    /// items reached out of it, or left a gap.
    /// </summary>
    [Theory]
    [InlineData("", "min-height:50%;flex-basis:20px", "500x384", "500x384")]
    [InlineData("max-height:300px", "min-height:50%", "500x150", "500x150")]
    [InlineData("max-height:300px", "max-height:10%", "500x30", "500x30")]
    [InlineData("min-height:100px", "max-height:10%", "500x100", "500x76.8")]
    public void A_Flex_Column_Is_As_High_As_Its_Items(string column, string item, string columnSize, string itemSize)
    {
        var laidOut = Lay("display:flex;flex-direction:column;" + column, item);

        Assert.Equal((columnSize, itemSize), (SizeOf(laidOut.ParentBox!), SizeOf(laidOut)));
    }

    /// <summary>
    /// The columns of a grid with horizontal text are at least as wide as the <c>min-width</c> of an item with vertical
    /// text, which is in the second of the two here.
    /// </summary>
    [Theory]
    [InlineData("1fr 1fr", "min-width:300px", "300x400")]
    [InlineData("1fr 1fr", "min-width:300px;height:50px", "300x50")]
    [InlineData("1fr 2fr", "min-width:100px", "333.3x400")]
    [InlineData("1fr min-content", "max-width:30px", "16x400")]
    [InlineData("1fr min-content", "min-width:120px", "120x400")]
    public void The_Columns_Of_A_Grid_Go_By_Them(string columns, string item, string size) =>
        Assert.Equal(size, SizeOf(Lay($"display:grid;height:400px;grid-template-columns:{columns}", "grid-column:2;" + item)));

    /// <summary>
    /// A grid holds an item with vertical text to its limits also where it stretches it, and lays its lines out again
    /// where that makes it lower. A percentage is one of the item's area, 200px by 200px here, or 200px high and 100px
    /// wide in a grid with vertical text, whose columns lie one below the other.
    /// </summary>
    [Theory]
    [InlineData("", "max-width:120px", "120x200")]
    [InlineData("", "max-height:60px", "200x60")]
    [InlineData("", "min-width:250px;min-height:250px", "250x250")]
    [InlineData("", "max-width:25%;max-height:40%", "50x80")]
    [InlineData("align-items:start;justify-items:start", "min-width:25%;min-height:90%", "50x180")]
    [InlineData("writing-mode:vertical-rl;grid-template-rows:100px 200px", "max-width:60px;max-height:120px", "60x120")]
    [InlineData("writing-mode:vertical-rl;grid-template-rows:100px 200px", "max-width:40%;max-height:25%", "40x50")]
    [InlineData("writing-mode:vertical-rl;grid-template-rows:100px 200px;align-items:start", "max-height:25%", "64x50")]
    public void A_Grid_Item_Is_Held_In_Its_Area(string grid, string item, string size)
    {
        const string areas = "display:grid;width:300px;height:400px;grid-template-columns:200px 100px;grid-template-rows:200px 200px;";

        Assert.Equal(size, SizeOf(Lay(areas + grid, item)));
    }

    /// <summary>
    /// The columns of a grid with vertical text are as long as the items in them, within their limits, and as a line that does
    /// not wrap, whatever the <c>max-width</c> of its box. The rows lie side by side, and share the width that the grid's own
    /// <c>min-width</c> gives it.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:auto auto;justify-content:start;width:300px;height:400px", "max-height:50px", "300x50")]
    [InlineData("grid-template-columns:auto auto;justify-content:start;width:300px;height:400px", "min-height:180px", "300x180")]
    [InlineData("grid-template-columns:auto 1fr;width:300px;height:100px", "max-width:40px;white-space:nowrap", "40x144")]
    [InlineData("height:144px;min-width:90px", "", "90x144")]
    [InlineData("height:144px;min-width:90px;align-content:start", "", "16x144")]
    public void The_Tracks_Of_A_Vertical_Grid_Go_By_The_Limits(string grid, string item, string size) =>
        Assert.Equal(size, SizeOf(Lay("writing-mode:vertical-rl;display:grid;" + grid, item)));

    /// <summary>
    /// A vertical box around it is as long as the limits of its height make it, and one with horizontal text as wide as
    /// its <c>min-width</c> at the least.
    /// </summary>
    [Theory]
    [InlineData("float:left;writing-mode:vertical-rl", "min-height:200px", "16x200")]
    [InlineData("float:left;writing-mode:vertical-rl", "max-height:50px", "64x50")]
    [InlineData("float:left;writing-mode:vertical-rl", "min-width:200px", "200x144")]
    [InlineData("float:left", "min-width:200px", "200x144")]
    [InlineData("float:left", "min-width:200px;height:50px", "200x50")]
    public void The_Box_Around_It_Goes_By_Them(string around, string box, string size)
    {
        var laidOut = Lay(around, box);

        Assert.Equal((size, size), (SizeOf(laidOut.ParentBox!), SizeOf(laidOut)));
    }

    /// <summary>
    /// So do those of a page that is vertical as a whole, by its <c>html</c> or its <c>body</c>, which hold 50px. A
    /// <c>body</c> makes the <c>html</c> around it vertical, too, and that is as wide as its text then: a percentage in its
    /// <c>max-width</c> does not cut a long page off at the width of the view, 1024px.
    /// </summary>
    [Theory]
    [InlineData("html", "max-width:30px", "30x768")]
    [InlineData("html", "min-width:200px", "200x768")]
    [InlineData("html", "min-width:50%", "512x768")]
    [InlineData("html", "min-height:900px", "50x900")]
    [InlineData("html", "height:900px;max-height:50%", "50x384")]
    [InlineData("body", "max-width:30px", "30x768")]
    [InlineData("body", "min-width:200px", "200x768")]
    [InlineData("body", "min-width:50%", "50x768")]
    [InlineData("body", "max-width:2%", "50x768")]
    [InlineData("body", "min-height:900px", "50x900")]
    [InlineData("body", "max-height:50%", "50x384")]
    [InlineData("body", "height:50%;max-height:200px", "50x200")]
    public void So_Do_Those_Of_A_Vertical_Page(string element, string limits, string size)
    {
        var page = new LayoutTestPage("0");
        const string vertical = "writing-mode:vertical-rl;";
        var html = Element(page.Root, "html", element == "html" ? vertical + limits : "");
        var body = Element(html, "body", element == "body" ? vertical + limits : vertical);
        Styled(body, vertical + "width:50px;height:40px");
        page.Layout();

        Assert.Equal(size, SizeOf(element == "html" ? html : body));
    }

    /// <summary>A <c>stretch</c> limit leaves out the margins of its own side, 6px across and 4px down here.</summary>
    [Theory]
    [InlineData("min-width:stretch", "494x144")]
    [InlineData("width:900px;max-width:stretch", "494x144")]
    [InlineData("min-height:stretch", "16x396")]
    [InlineData("height:900px;max-height:stretch", "16x396")]
    public void A_Stretch_Limit_Fills_Its_Own_Side(string limit, string size) =>
        Assert.Equal(size, SizeOf(Lay("height:400px", "float:left;margin:1px 2px 3px 4px;" + limit)));

    /// <summary>The columns of vertical text are cut, and the rows of a vertical table stretched, by its own limits.</summary>
    [Theory]
    [InlineData("column-count:2;height:80px;max-width:30px", "", "20x80")]
    [InlineData("column-count:2;height:80px;min-width:60px", "", "60x80")]
    [InlineData("display:table;min-width:200px", "display:table-cell;", "200x144")]
    [InlineData("display:table;max-height:60px", "display:table-cell;", "48x60")]
    public void Columns_And_Tables_Go_By_Them_Too(string box, string content, string size)
    {
        const string vertical = "writing-mode:vertical-rl;";
        string held = content.Length > 0
            ? $"<div style='{vertical}display:table-row'><div style='{vertical}{content}'>{Text}</div></div>"
            : string.Concat(Enumerable.Repeat($"<div style='{vertical}width:20px;height:30px'></div>", 2));

        Assert.Equal(size, SizeOf(Lay("height:400px", box, content: held)));
    }

    /// <summary>A length in a limit is zoomed with the box, as its text is.</summary>
    [Theory]
    [InlineData("min-width:200px", "400x288")]
    [InlineData("max-width:10px", "20x288")]
    [InlineData("min-height:200px", "32x400")]
    [InlineData("height:100px;max-width:20px", "40x200")]
    public void A_Limit_Is_Zoomed(string limit, string size)
    {
        bool previous = NativeZoom.Enabled;
        NativeZoom.Enabled = true;
        try
        {
            Assert.Equal(size, SizeOf(Lay("height:400px", "float:left;zoom:2;" + limit, scalesFont: true)));
        }
        finally
        {
            NativeZoom.Enabled = previous;
        }
    }

    /// <summary>
    /// Control, which passes before and after: the natural size of an image is not turned for its layout, and its limits
    /// hold it as it is. An image is drawn as large as its word is measured, in vertical text as in horizontal, here 40px by
    /// 20px without them.
    /// </summary>
    [Theory]
    [InlineData("", "40x20")]
    [InlineData("max-width:20px", "20x10")]
    [InlineData("min-width:80px", "80x40")]
    [InlineData("max-height:10px", "20x10")]
    [InlineData("min-height:40px", "80x40")]
    public void Control_An_Image_Is_Held_As_It_Is_Drawn(string limit, string size)
    {
        foreach (string around in (string[])["writing-mode:horizontal-tb", "writing-mode:vertical-rl"])
        {
            var page = new LayoutTestPage("500px");
            var tag = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "40x20" });
            var image = new CssBoxImage(Styled(page.Block, around + ";height:400px"), tag, BaseUrl) { Display = CssConstants.Inline };
            Style(image, "writing-mode:vertical-rl;" + limit);
            page.Layout();

            Assert.Equal($"{around}: {size}", $"{around}: {Rounded(image.Words[0].Width)}x{Rounded(image.Words[0].Height)}");
        }
    }

    /// <summary>
    /// Asserts the sizes of the box with <c>min-width: 200px</c>, with <c>min-height: 200px</c>, and with a height of 100px
    /// and <c>max-width: 20px</c> or <c>max-height: 60px</c>. Each page is laid out twice, to the same sizes.
    /// </summary>
    private static void AssertSizes(string expected, string container, string box, string mode = "vertical-rl")
    {
        string[] limits = ["min-width:200px", "min-height:200px", "height:100px;max-width:20px", "height:100px;max-height:60px"];

        for (int layouts = 1; layouts <= 2; layouts++)
        {
            Assert.Equal($"{layouts}: {expected}", $"{layouts}: " + string.Join(" ",
                limits.Select(limit => SizeOf(Lay(container, $"{box};{limit}", mode, layouts: layouts)))));
        }
    }

    /// <summary>
    /// Lays out a block with a box of vertical text in it, both with these declarations, and returns the box. A block with
    /// vertical text has the same writing mode.
    /// </summary>
    private static CssBox Lay(string container, string box, string mode = "vertical-rl", float viewHeight = 768,
        string content = Text, bool scalesFont = false, int layouts = 1)
    {
        var page = new LayoutTestPage("500px", scalesFont) { View = new SizeF(1024, viewHeight) };
        var parent = MarkupBoxes.Add(page.Block,
            $"<div style='{container.Replace("vertical-rl", mode)}'><div style='writing-mode:{mode};{box}'>{content}</div></div>");

        for (int i = 0; i < layouts; i++)
            page.Layout();

        return parent.Boxes[0];
    }

    private static CssBox Element(CssBox parent, string name, string style)
    {
        var box = new CssBox(parent, new HtmlTag(name, false, null), BaseUrl) { Display = CssConstants.Block };
        Style(box, style);
        return box;
    }

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";
}
