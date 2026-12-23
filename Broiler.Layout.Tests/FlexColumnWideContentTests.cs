using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §9.4 steps 11 and 15: an item stretched across a column that does not wrap is as wide as the
/// column, also where its content is wider and overflows it.
/// </summary>
/// <remarks>
/// <para>
/// Line layout, which stacks a column's items, makes an item no narrower than its content, and the column
/// only ever widened it. An item was as wide as its content then, unless the column had a height and laid
/// it out again for that: the same 120px wide content made its item 120px wide in a 50px column of
/// <c>height: auto</c>, and 50px in a growing item of one with <c>height: 100px</c>.
/// </para>
/// <para>
/// Each column is 50px wide and holds four items with a 120px wide and 10px tall box in them: a plain one,
/// one that grows, one with a height, and one that is aligned and not stretched. All numbers are measured
/// in Chromium 159.
/// </para>
/// </remarks>
public sealed class FlexColumnWideContentTests
{
    [Theory(Timeout = 600000)]
    [InlineData("column", CssConstants.Auto, "nowrap", "50 50 50 120", "10 10 10 10")]
    [InlineData("column", "100px", "nowrap", "50 50 50 120", "10 70 10 10")]
    [InlineData("column-reverse", CssConstants.Auto, "nowrap", "50 50 50 120", "10 10 10 10")]
    [InlineData("column-reverse", "100px", "nowrap", "50 50 50 120", "10 70 10 10")]
    // The one line of a column that wraps is as wide as its widest item.
    [InlineData("column", CssConstants.Auto, "wrap", "120 120 120 120", "10 10 10 10")]
    public void A_Stretched_Item_Is_As_Wide_As_Its_Column(
        string flexDirection, string height, string flexWrap, string widths, string heights)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            var page = new LayoutTestPage("800px");
            var column = LayoutTestPage.Box(page.Block, box =>
            {
                (box.Display, box.FlexDirection, box.FlexWrap) = (display, flexDirection, flexWrap);
                (box.Width, box.Height) = ("50px", height);
            });

            foreach (var style in (Action<CssBox>[])
                [_ => { }, item => item.FlexGrow = "1", item => item.Height = "10px", item => item.AlignSelf = "flex-start"])
            {
                LayoutTestPage.Box(LayoutTestPage.Box(column, style), box => (box.Width, box.Height) = ("120px", "10px"));
            }

            page.Layout();

            Assert.Equal(widths, string.Join(" ", column.Boxes.Select(item => item.Size.Width)));
            Assert.Equal(heights, string.Join(" ", column.Boxes.Select(item => item.Size.Height)));
            Assert.All(column.Boxes, item => Assert.Equal(120, item.Boxes[0].Size.Width, 1));
        }
    }

    /// <summary>
    /// A row in such an item has the column's width to share between its own items, 25px each here for
    /// two that can shrink from 40px.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Row_In_It_Shares_The_Columns_Width()
    {
        var page = new LayoutTestPage("800px");
        var column = LayoutTestPage.Box(page.Block, box =>
            (box.Display, box.FlexDirection, box.Width) = ("flex", "column", "50px"));
        var row = LayoutTestPage.Box(column, box => box.Display = "flex");
        foreach (var _ in (int[])[1, 2])
            LayoutTestPage.Box(row, box => (box.Width, box.Height, box.MinWidth, box.IsMinWidthSpecified) = ("40px", "10px", "0", true));

        page.Layout();

        Assert.Equal(50, row.Size.Width, 1);
        Assert.Equal([25f, 25f], row.Boxes.Select(item => item.Size.Width));
    }
}
