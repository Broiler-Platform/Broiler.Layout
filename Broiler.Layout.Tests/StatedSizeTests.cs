using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The sizes that a container states for what is in it, to lay it out in them, and those that a box has of its own,
/// which it keeps.
/// </summary>
/// <remarks>
/// <para>
/// A stated size was written over the box's own, which was put back after. But vertical text is laid out on its side,
/// and its two sizes are swapped where they are read, not where they are written. And an <c>inline-size</c> or a
/// <c>block-size</c> is read before them, or in horizontal text in place of an <c>auto</c>. So the width that a table
/// stated for its caption was read as the height of the caption, and the <c>auto</c> that a grid stated for an item
/// with a <c>block-size</c> was not read at all.
/// </para>
/// <para>
/// The boxes are those of the markup, in its order, each as <c>left,top,width,height</c> from the top left of the
/// page. Every number is Chromium 159's, in a font whose characters are 8px wide and whose lines are 16px.
/// </para>
/// </remarks>
public sealed class StatedSizeTests
{
    /// <summary>
    /// The items of a row with vertical text are as wide as the row, which is as wide as their lines. Those of a column
    /// stand side by side, each as wide as its lines or its own <c>width</c>, and as high as the column.
    /// </summary>
    [Theory]
    [InlineData("", "<div>a b c</div>", "0,0,16,40 0,0,16,40")]
    [InlineData("height:50px", "<div style=\"flex-grow:1\">bb</div>", "0,0,16,50 0,0,16,50")]
    [InlineData("height:50px;justify-content:center", "<div>x</div>", "0,0,16,50 0,21,16,8")]
    [InlineData("width:90px", "<div style=\"height:20px\">aa</div>", "0,0,90,20 0,0,90,20")]
    [InlineData("flex-direction:column;height:50px", "<div>bb</div>", "0,0,16,50 0,0,16,50")]
    [InlineData("flex-direction:column;height:50px", "<div style=\"width:20px\">bb</div>", "0,0,20,50 0,0,20,50")]
    [InlineData("flex-direction:column", "<div>bbbb cccc</div><div style=\"width:20px\">bb</div>", "0,0,36,72 0,0,16,72 16,0,20,72")]
    public void Flex_Items_Are_As_Wide_As_Their_Lines(string container, string items, string expected) =>
        Assert.Equal(expected, Lay($"<div style=\"writing-mode:vertical-lr;display:flex;{container}\">{items}</div>"));

    /// <summary>
    /// What a container states for an item goes before the item's own size, also where that is an <c>inline-size</c> or a
    /// <c>block-size</c>: the height it grows to, and the <c>auto</c> it has until there is an area for its percentage to
    /// refer to. The first item did not grow, and the rows of the others were sized by a percentage of the grid.
    /// </summary>
    [Theory]
    [InlineData("display:flex;flex-direction:column;width:150px;height:80px",
        "<div style=\"writing-mode:vertical-lr;inline-size:30px;flex-grow:1\">bbbb cccc</div>", "0,0,150,80 0,0,150,80")]
    [InlineData("display:grid;width:90px;height:50px",
        "<div style=\"block-size:50%\">aa</div><div>bbbb cccc</div>", "0,0,90,50 0,0,90,12.5 0,25,90,25")]
    [InlineData("writing-mode:vertical-lr;display:grid;width:90px;height:50px",
        "<div style=\"block-size:50%\">aa</div><div>bbbb cccc</div>", "0,0,90,50 0,0,18.5,50 37,0,53,50")]
    public void A_Stated_Size_Goes_Before_A_Flow_Relative_One(string container, string items, string expected) =>
        Assert.Equal(expected, Lay($"<div style=\"{container}\">{items}</div>"));

    /// <summary>
    /// The caption of a table is as long as the table and as wide as its lines. It was the other way round, and the cell
    /// after it stood that much further in.
    /// </summary>
    [Fact]
    public void A_Caption_Is_As_Wide_As_Its_Lines() =>
        Assert.Equal("0,0,48,50 0,0,16,50 16,0,32,50", Lay(
            "<div style=\"writing-mode:vertical-lr;display:table;border-spacing:0;height:50px\">"
            + "<div style=\"display:table-caption\">aa</div>" + Row("<div>bbbb cccc</div>") + "</div>"));

    /// <summary>A percentage width in a cell is one of the cell, 90px. It counted for nothing.</summary>
    [Fact]
    public void A_Percentage_In_A_Cell_Is_One_Of_Its_Width() =>
        Assert.Equal("0,0,90,16 0,0,90,16 0,0,45,16", Lay(
            "<div style=\"writing-mode:vertical-lr;display:table;border-spacing:0;width:90px\">"
            + Row("<div><div style=\"width:50%\">aa</div></div>") + "</div>"));

    /// <summary>
    /// A box still has the sizes its author gave it once a container has laid it out in others, whether that has vertical
    /// text as well or not, and the next layout of the page comes out the same.
    /// </summary>
    [Theory]
    [InlineData("writing-mode:vertical-lr;display:grid;width:90px;height:50px")]
    [InlineData("writing-mode:vertical-lr;display:flex;width:90px;height:50px")]
    [InlineData("writing-mode:vertical-lr;display:flex;flex-direction:column;width:90px;height:50px")]
    [InlineData("display:grid;width:90px;height:50px")]
    [InlineData("display:flex;width:90px;height:50px")]
    [InlineData("display:flex;flex-direction:column;width:90px;height:50px")]
    public void A_Box_Keeps_Its_Own_Sizes(string container)
    {
        foreach (string display in (string[])["block", "flex"])
        {
            foreach (string style in (string[])["width:20px", "height:30px", "width:20px;height:30px", "inline-size:30px;height:10px"])
            {
                var page = new LayoutTestPage("800px");
                var outer = Styled(page.Block, container);
                var item = Styled(outer, $"writing-mode:vertical-lr;display:{display};{style}");
                Words(Styled(item, "writing-mode:vertical-lr"), "aa bb");
                var own = (item.SpecifiedWidth, item.SpecifiedHeight);
                page.Layout();
                string once = Boxes(outer, item);
                page.Layout();

                Assert.Equal(
                    (display, style, own, once),
                    (display, style, (item.SpecifiedWidth, item.SpecifiedHeight), Boxes(outer, item)));
            }
        }
    }

    /// <summary>
    /// A block with vertical text that gets another <c>width</c> or <c>height</c> has it in the next layout. The new
    /// width was not: layout had kept what the old one came to.
    /// </summary>
    [Fact]
    public void A_New_Size_Is_Laid_Out()
    {
        var page = new LayoutTestPage("800px");
        var block = Styled(page.Block, "writing-mode:vertical-lr;width:100px;height:50px");
        Words(block, "aa");
        page.Layout();
        Assert.Equal("0,0,100,50", Boxes(block));

        block.Width = "200px";
        page.Layout();
        Assert.Equal("0,0,200,50", Boxes(block));

        block.Height = "70px";
        page.Layout();
        Assert.Equal("0,0,200,70", Boxes(block));
    }

    /// <summary>A copy of a box with vertical text has the sizes of that box. It had its width for its height.</summary>
    [Fact]
    public void A_Copy_Has_The_Same_Sizes()
    {
        var page = new LayoutTestPage("800px");
        var block = Styled(page.Block, "writing-mode:vertical-lr;width:100px;height:50px");
        var copy = Box(page.Block);
        copy.InheritStyle(block, everything: true);
        page.Layout();

        Assert.Equal("0,0,100,50 0,50,100,50", Boxes(block, copy));
    }

    private static string Row(string cell) =>
        $"<div style=\"display:table-row\">{cell.Insert("<div".Length, " style=\"display:table-cell;padding:0\"")}</div>";

    /// <summary>
    /// Where the boxes of <paramref name="markup"/> are, alone on a page that is 800px wide, but for the rows of a table,
    /// which have no place of their own here.
    /// </summary>
    private static string Lay(string markup)
    {
        var page = new LayoutTestPage("800px");
        MarkupBoxes.Add(page.Block, markup);
        page.Layout();
        return Boxes([.. Elements(page.Block)]);
    }

    private static IEnumerable<CssBox> Elements(CssBox box) => box.Boxes.SelectMany(child =>
        child.HtmlTag is null || child.Display == "table-row" ? Elements(child) : Elements(child).Prepend(child));
}
