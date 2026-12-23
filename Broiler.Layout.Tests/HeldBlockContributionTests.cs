using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Sizing 3 §5.2: a box as wide as its content is as wide as its <c>max-width</c> and
/// <c>min-width</c> let the blocks in it be, and not as those would be without.
/// </summary>
/// <remarks>
/// <para>
/// Their limits counted for nothing there. A float around a block with <c>min-width: 400px</c> and
/// <c>margin: 0 20px</c> was 40px wide, and one around a paragraph with <c>max-width: 100px</c> as wide as
/// its text on one line. What such a block's side margins are solved for (CSS2.1 §10.4; see
/// <see cref="HeldBlockSideMarginTests"/>) was wrong by as much: in right-to-left text the first would
/// hang out of its float at the left, and with <c>margin: 0 auto</c> the second stand in the middle of a
/// line of text.
/// </para>
/// <para>
/// Each width was measured in Chromium 159. A letter and a space are 8px wide.
/// </para>
/// </remarks>
public sealed class HeldBlockContributionTests
{
    /// <summary>312px of text on one line, whose words are 72px wide.</summary>
    private const string Text = "abcdefghi abcdefghi abcdefghi abcdefghi";

    /// <summary>
    /// The width of a box around the held one, where there is room for it, and in 150px, where a paragraph
    /// makes it no wider than its maximum all the same.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-width:400px;margin-left:20px;margin-right:20px", "", 440, 440)]
    [InlineData("min-width:400px", "abcdefghi", 400, 400)]
    [InlineData("max-width:100px", Text, 100, 100)]
    [InlineData("max-width:100px;margin-left:auto;margin-right:auto", Text, 100, 100)]
    [InlineData("max-width:100px;margin-left:20px;margin-right:20px", Text, 140, 140)]
    [InlineData("max-width:100px;padding-left:10px;padding-right:10px", Text, 120, 120)]
    [InlineData("max-width:100px;padding-left:10px;padding-right:10px;box-sizing:border-box", Text, 100, 100)]
    [InlineData("max-width:100px;min-width:200px", Text, 200, 200)]
    [InlineData("width:50px;min-width:200px", "", 200, 200)]
    [InlineData("width:300px;max-width:200px", "", 200, 200)]
    [InlineData("width:100%;max-width:200px", Text, 200, 150)]
    [InlineData("float:left;max-width:100px", Text, 100, 100)]
    [InlineData("float:left;min-width:200px", "", 200, 200)]
    [InlineData("display:inline-block;max-width:100px", Text, 100, 100)]
    [InlineData("display:flex;max-width:100px", Text, 100, 100)]
    public void A_Box_As_Wide_As_Its_Content_Holds_It_To_Its_Limits(string style, string text, int width, int inNarrow) =>
        AssertWidths(style, text, width, inNarrow);

    /// <summary>
    /// A percentage refers to the width that is measured: a maximum with one holds nothing there, and in a
    /// minimum it is zero (§5.2.1). But for the last one, these pass before, too.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("max-width:50%", Text, 312, 150)]
    [InlineData("max-width:calc(100% - 40px)", Text, 312, 150)]
    [InlineData("width:300px;max-width:50%", "", 300, 300)]
    [InlineData("min-width:50%", "abcdefghi", 72, 72)]
    [InlineData("min-width:calc(50% + 100px)", "abcdefghi", 100, 100)]
    public void A_Percentage_Holds_Nothing_There(string style, string text, int width, int inNarrow) =>
        AssertWidths(style, text, width, inNarrow);

    /// <summary>
    /// Control, which passes before and after: the minimum that Broiler.HTML's default style gives an
    /// <c>input</c> is a placeholder for the size browsers give it, and counts for nothing here, as for one
    /// on a line (<see cref="CssBoxHelper.IsFormControlWithDefaultMinWidth"/>).
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_The_Default_Minimum_Of_A_Form_Control_Is_Not_Counted()
    {
        var page = new LayoutTestPage("800px");
        var box = Styled(page.Block, "float:left");
        Styled(box, "width:50px;height:5px");
        _ = new CssBox(box, new HtmlTag("input", false, null), new Uri("file:///input.html")) { Display = "block", MinWidth = "173px" };

        page.Layout();
        Assert.Equal(50, box.Size.Width, 1);
    }

    /// <summary>
    /// The items of a row count held to theirs: beside a 30px one, one with <c>max-width: 100px</c> makes a
    /// float around the row 130px wide, and one with <c>min-width: 200px</c> 230px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("max-width:100px", Text, 130)]
    [InlineData("min-width:200px", "", 230)]
    public void So_Do_The_Items_Of_A_Row(string style, string text, int width)
    {
        var page = new LayoutTestPage("800px");
        var box = Styled(page.Block, "float:left");
        var row = Styled(box, "display:flex");
        Held(row, style, text);
        Styled(row, "width:30px;height:5px");

        page.Layout();
        Assert.Equal(width, box.Size.Width, 1);
    }

    /// <summary>
    /// A block wider than a column flex container runs out of its item: the item is stretched to the 160px
    /// of the container, and was as wide as the block. One aligned to the start is as wide as the block.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-width:260px", "")]
    [InlineData("width:260px", "")]
    [InlineData("", "abcdefghijklmnopqrstuvwxyzabcdefghijklmn")]
    public void A_Stretched_Column_Item_Is_As_Wide_As_Its_Container(string style, string text)
    {
        foreach (string align in (string[])["stretch", "flex-start"])
        {
            var page = new LayoutTestPage("160px");
            var item = Styled(Styled(page.Block, $"display:flex;flex-direction:column;align-items:{align}"), "");
            Held(item, style, text);

            page.Layout();
            Assert.Equal(align == "stretch" ? 160 : Math.Max(260, 8 * text.Length), item.Size.Width, 1);
        }
    }

    /// <summary>
    /// The lines of a column that wraps are as wide as the widest item on them, and not as the 100px of the
    /// column. That item keeps its width, and what it lays out in a column of its own stays 10px apart.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-width:150px", 150)]
    [InlineData("width:150px", 150)]
    [InlineData("min-width:60px", 60)]
    [InlineData("width:60px", 60)]
    public void In_A_Column_That_Wraps_It_Is_As_Wide_As_What_It_Holds(string style, int width)
    {
        foreach (string wrap in (string[])["wrap", "wrap-reverse"])
        {
            var page = new LayoutTestPage("400px");
            var column = Styled(page.Block, $"display:flex;flex-direction:column;flex-wrap:{wrap};align-content:flex-start;width:100px");
            var item = Styled(column, "display:flex;flex-direction:column;row-gap:10px");
            Styled(item, style + ";height:20px");
            Styled(item, "height:20px");

            page.Layout();
            Assert.Equal((wrap, width), (wrap, (int)item.Size.Width));
            Assert.Equal([(0, width), (30, width)], item.Boxes.Select(box => ((int)box.Location.Y, (int)box.Size.Width)));
        }
    }

    /// <summary>
    /// One wider than a grid's column runs out of that, and the grid keeps its columns, 100px and the 300px
    /// left of 400px. It gave them up around content that is wider, for want of its height in a narrower
    /// column, which this has anyway.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-width:260px", "")]
    [InlineData("width:260px", "")]
    [InlineData("", "abcdefghijklmnopqrstuvwxyzabcdefghijklmn")]
    public void A_Grid_Keeps_Its_Columns_Around_It(string style, string text)
    {
        var page = new LayoutTestPage("400px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:100px 1fr");
        Held(Styled(grid, ""), style, text);
        Styled(grid, "height:5px");

        page.Layout();
        Assert.Equal([(0, 100), (100, 300)], grid.Boxes.Select(item => ((int)item.Location.X, (int)item.Size.Width)));
    }

    private static void AssertWidths(string style, string text, int width, int inNarrow)
    {
        foreach (string kind in (string[])["float", "inline-block", "flex item", "table cell", "positioned", "fit-content"])
        {
            Assert.Equal((kind, width), (kind, Around(kind, "800px")));

            // A positioned one has the whole page for its containing block.
            if (kind != "positioned")
                Assert.Equal((kind, inNarrow), (kind, Around(kind, "150px")));
        }

        int Around(string kind, string pageWidth)
        {
            var page = new LayoutTestPage(pageWidth);
            var box = kind switch
            {
                "float" => Styled(page.Block, "float:left"),
                "inline-block" => Styled(Styled(page.Block, ""), "display:inline-block"),
                "flex item" => Styled(Styled(page.Block, "display:flex"), ""),
                "table cell" => Styled(Styled(Styled(Styled(page.Block, "display:table"), "display:table-row-group"), "display:table-row"), "display:table-cell"),
                "positioned" => Styled(page.Block, "position:absolute;left:0;top:0"),
                "fit-content" => Styled(page.Block, "width:fit-content"),
                _ => throw new ArgumentOutOfRangeException(nameof(kind)),
            };
            Held(box, style, text);

            page.Layout();
            return (int)Math.Round(box.Size.Width);
        }
    }

    private static void Held(CssBox parent, string style, string text)
    {
        var block = Styled(parent, "height:10px;" + style);

        if (text.Length > 0)
            Words(block, text);
    }
}
