using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The sizes that a container with vertical text gives what is in it, and those that a box with vertical text has of
/// its own, which layout leaves as they are.
/// </summary>
/// <remarks>
/// <para>
/// Vertical text is laid out on its side, and its width there is its height on the page. The two were swapped where
/// layout read them, and not where it wrote them. So the width that a flex container or a table stated for an item, to
/// lay it out, was read as the item's height, and when it put the item's own sizes back, it swapped those. Each layout
/// of the page began with what the last had left.
/// </para>
/// <para>
/// The boxes are those of the markup, in its order, each as <c>left,top,width,height</c> from the top left of the
/// page. Every number is Chromium 159's, in a font whose characters are 8px wide and whose lines are 16px.
/// </para>
/// </remarks>
public sealed class VerticalItemSizeTests
{
    /// <summary>
    /// An item in a row is as wide as its lines, and it was as wide as it is long: 40px by 40px, or 50px by 50px where
    /// it grows. One in a column that stretches it was 0px wide, or, with a width of its own, came out right only
    /// because its height had been read as 0px before.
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
    /// text as well or not, and the next layout of the page comes out the same. The two were swapped, once for each time
    /// the container had laid the box out.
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
