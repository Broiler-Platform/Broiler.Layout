using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §9.4 and §9.7: an item of a column is laid out as a block at the height it ends up with, the
/// one it is flexed to or its own.
/// </summary>
/// <remarks>
/// <para>
/// A column first lays its items out one to a line, which does less than the layout of a block. It lays
/// those that flex out again, and those with a height of their own where the first layout falls short of a
/// block's. It did that for every item with a height, twice, and a table or a box with an
/// <c>aspect-ratio</c> that it had stretched lost its width.
/// </para>
/// <para>
/// Each column is 200px wide and 100px tall unless a test says otherwise. A rectangle is an item's, or that
/// of a box in one, from the top left of the column. All numbers are measured in Chromium 159.
/// </para>
/// </remarks>
public sealed class FlexColumnItemLayoutTests
{
    /// <summary>
    /// A 60px tall block centres a 10px box in it by <c>align-content</c>, or has two in columns of its
    /// width; half of <c>height: 30%</c> is 15px, and of the 10px that a <c>max-height</c> leaves of
    /// 100px, 5px; and a row with a percentage height stretches its item to it, or has a percentage of it
    /// for the item.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("align-content:center;height:60px", "height:10px", "60", "0,25 10")]
    [InlineData("column-count:2;column-gap:0px;height:60px", "height:60px|height:60px", "60", "0,0 60 | 25,0 60")]
    [InlineData("height:30%", "height:50%", "30", "0,0 15")]
    [InlineData("height:30%", "display:inline-block;width:10px;height:50%", "30", "0,0 15")]
    [InlineData("height:100px;max-height:10px", "height:50%", "10", "0,0 5")]
    [InlineData("display:flex;height:100%", "width:10px", "100", "0,0 100")]
    [InlineData("display:flex;height:50%", "width:10px;height:50%", "50", "0,0 25")]
    public void What_Is_In_An_Item_Is_Laid_Out_In_Its_Height(string style, string content, string height, string boxes)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            // Placed by its alignment, by a width of its own, and stretched to the same 50px.
            foreach (var (columnWidth, across) in new[] { ("200px", "align-self:flex-start;width:50px"), ("200px", "width:50px"), ("50px", "") })
            {
                var (page, column) = Column(display, $"width:{columnWidth}");
                var item = LayoutTestPage.Styled(column, $"{style};{across}");
                foreach (string box in content.Split('|'))
                    LayoutTestPage.Styled(item, box);

                page.Layout();

                Assert.Equal($"50x{height}", Size(item));
                Assert.Equal(boxes, string.Join(" | ", item.Boxes.Select(box =>
                    $"{Rounded(box.Location.X - item.Location.X)},{Rounded(box.Location.Y - item.Location.Y)} {Rounded(box.Size.Height)}")));
            }
        }
    }

    /// <summary>
    /// A box with an <c>aspect-ratio</c> is as wide as its height makes it, 20px at 10px, or 200px flexed
    /// to 100px, unless the column stretches it. That width went, too, and the box was 20px wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex-start", "height:10px", "20x10")]
    [InlineData("flex-start", "height:10px;flex-grow:1", "200x100")]
    [InlineData("stretch", "height:10px", "200x10")]
    [InlineData("stretch", "height:25%", "200x25")]
    [InlineData("stretch", "height:10px;flex-grow:1", "200x100")]
    // Too tall for the column, and it cannot shrink below the 100px it needs at that width.
    [InlineData("stretch", "height:200px", "200x100")]
    public void A_Stretched_Item_Keeps_Its_Width_Beside_An_Aspect_Ratio(string alignSelf, string height, string size)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            var (page, column) = Column(display);
            var item = LayoutTestPage.Styled(column, $"aspect-ratio:2 / 1;align-self:{alignSelf};{height}");

            page.Layout();

            Assert.Equal(size, Size(item));
        }
    }

    /// <summary>
    /// Where its height makes it narrower than its content, 20px with 80px in it here, such a box is as wide as
    /// that needs, if it has a <c>height</c> (CSS Sizing 4 §5.2.2.1): not one without, nor one that scrolls or
    /// has a <c>min-width</c>, and no wider than its <c>max-width</c>. It was 20px wide in all of them. And
    /// of no height it has no width. It was as wide as the column.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:20px", "80x20")]
    [InlineData("height:10px;flex-basis:20px", "80x20")]
    [InlineData("height:10px;flex-grow:1;max-height:20px", "80x20")]
    [InlineData("height:20px;overflow:hidden", "20x20")]
    [InlineData("height:20px;min-width:0", "20x20")]
    [InlineData("height:20px;max-width:50px", "50x20")]
    [InlineData("height:120px", "120x120")]
    [InlineData("flex-shrink:1;margin-top:80px", "20x20")]
    [InlineData("height:0", "80x0")]
    [InlineData("flex-basis:0px", "0x0")]
    public void A_Box_With_An_Aspect_Ratio_Is_As_Wide_As_Its_Content_Needs(string style, string size)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            var (page, column) = Column(display, "align-items:flex-start");
            var item = LayoutTestPage.Styled(column, $"aspect-ratio:1 / 1;min-height:0;flex-shrink:0;{style}");
            LayoutTestPage.Styled(item, "width:80px;height:5px");

            page.Layout();

            Assert.Equal(size, Size(item));
        }
    }

    /// <summary>
    /// An image of 34px by 47px stretched across a column is 200px by 276px, and one with
    /// <c>width: 100px</c> 138px tall. In a column too short for that they shrank into it, as far as the
    /// 47px it is tall by itself, and the stretched one lost its width. One of 26px by 42px with
    /// <c>height: 100%</c> has no width but the one it gets from its height, and makes room for a 10px
    /// item.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 34, 47, "200x276")]
    [InlineData("width:100px", 34, 47, "100x138")]
    [InlineData("align-self:flex-start", 34, 47, "34x47")]
    [InlineData("align-self:flex-start;height:100%", 26, 42, "56x90")]
    [InlineData("align-self:flex-start;flex-grow:1", 26, 42, "56x90")]
    // Its padding comes on top of that, inside a border-box height or not.
    [InlineData("box-sizing:border-box;padding-top:10px", 60, 30, "200x110")]
    [InlineData("box-sizing:border-box;padding-top:10px;align-self:flex-start", 60, 100, "60x110")]
    public void An_Image_Does_Not_Shrink_Below_Its_Height_At_Its_Width(string style, int width, int height, string size)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            foreach (bool stretchedColumn in (bool[])[false, true])
            {
                var (page, column) = Column(display, stretchedColumn: stretchedColumn);
                LayoutTestPage.Styled(column, "height:10px;flex-shrink:0");
                var image = LayoutTestPage.Styled(column, style);
                image.IntrinsicReplacedSize = new SizeF(width, height);

                page.Layout();

                Assert.Equal(size, Size(image));
            }
        }
    }

    /// <summary>
    /// Between limits that are the border box's, as its height is, an item is 20px tall with its 10px of
    /// padding, and so is a block outside a column. Its content was held to them, and it was as tall as its
    /// minimum.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:20px;min-height:15px")]
    [InlineData("height:20px;min-height:15px;max-height:25px")]
    [InlineData("height:30px;min-height:15px;max-height:20px")]
    [InlineData("height:10px;min-height:20px")]
    public void Limits_Of_A_Border_Box_Are_Not_Its_Contents(string style)
    {
        var (page, column) = Column("flex");
        foreach (var parent in (CssBox[])[column, page.Block])
            LayoutTestPage.Styled(parent, $"box-sizing:border-box;padding-top:10px;{style}");

        page.Layout();

        Assert.Equal(20, column.Boxes[0].Size.Height, 1);
        Assert.Equal(20, page.Block.Boxes[1].Size.Height, 1);
    }

    /// <summary>A table that grows is as wide as the column that stretches it, and as its cell otherwise.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("stretch", "200x100")]
    [InlineData("flex-start", "20x100")]
    public void A_Table_That_Grows_Keeps_Its_Width(string alignSelf, string size)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            var (page, column) = Column(display);
            var table = LayoutTestPage.Styled(column, $"display:table;flex-grow:1;align-self:{alignSelf}");
            var cell = LayoutTestPage.Styled(LayoutTestPage.Styled(table, "display:table-row"), "display:table-cell");
            LayoutTestPage.Styled(cell, "width:20px;height:10px");

            page.Layout();

            Assert.Equal(size, Size(table));
            Assert.Equal(size, Size(cell));
        }
    }

    /// <summary>
    /// An item with vertical text is as tall as that is long, 40px here, or as it says itself, and as wide as the
    /// column that stretches it. Centred with the 10px one below it, it is flexed and aligned as any other. It
    /// had the column's width for its height, 200px, and no width; and one that says how wide or tall it is
    /// had the one size for the other.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "0,25 200x40", 65)]
    [InlineData("align-self:flex-start", "0,25 16x40", 65)]
    [InlineData("align-self:flex-end", "184,25 16x40", 65)]
    [InlineData("width:30px;height:50px", "0,20 30x50", 70)]
    [InlineData("height:50px", "0,20 200x50", 70)]
    [InlineData("height:50%", "0,20 200x50", 70)]
    [InlineData("height:150px", "0,0 200x90", 90)]
    [InlineData("min-height:60px", "0,15 200x60", 75)]
    [InlineData("flex-basis:50px", "0,20 200x50", 70)]
    [InlineData("flex-grow:1", "0,0 200x90", 90)]
    [InlineData("margin-top:auto", "0,50 200x40", 90)]
    [InlineData("margin-top:4px;margin-bottom:4px;margin-left:5px;margin-right:6px", "5,25 189x40", 69)]
    [InlineData("padding-top:5px;padding-bottom:7px;padding-left:1px;padding-right:2px", "0,19 200x52", 71)]
    [InlineData("position:relative;top:7px;left:3px", "3,32 200x40", 65)]
    public void An_Item_With_Vertical_Text_Is_As_Tall_As_That_Is_Long(string style, string item, int below)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            foreach (bool stretchedColumn in (bool[])[false, true])
            {
                foreach (string mode in (string[])["vertical-lr", "vertical-rl"])
                {
                    var (page, column) = Column(display, "justify-content:center", stretchedColumn);
                    var vertical = VerticalItem(column, $"writing-mode:{mode};{style}", "ab cd");
                    var next = LayoutTestPage.Styled(column, "height:10px;flex-shrink:0");

                    page.Layout();

                    Assert.Equal((item, below), (Place(vertical, column), Rounded(next.Location.Y - column.ClientTop)));
                }
            }
        }
    }

    /// <summary>
    /// So it is in a column without a height, in one that wraps and in one that is reversed. Its lines break
    /// where the column is too short for them.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:auto", "ab cd", "0,0 200x40", 40)]
    [InlineData("flex-wrap:wrap", "ab cd", "0,0 200x40", 40)]
    [InlineData("flex-direction:column-reverse", "ab cd", "0,60 200x40", 50)]
    [InlineData("height:auto;flex-direction:column-reverse", "ab cd", "0,10 200x40", 0)]
    [InlineData("align-items:center", "abcd abcd abcd abcd abcd", "76,0 48x90", 90)]
    public void An_Item_With_Vertical_Text_Is_As_Tall_In_Other_Columns(string columnStyle, string text, string item, int below)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            var (page, column) = Column(display, columnStyle);
            var vertical = VerticalItem(column, "writing-mode:vertical-lr", text);
            var next = LayoutTestPage.Styled(column, "height:10px;flex-shrink:0");

            page.Layout();

            Assert.Equal((item, below), (Place(vertical, column), Rounded(next.Location.Y - column.ClientTop)));
        }
    }

    private static CssBox VerticalItem(CssBox column, string style, string text)
    {
        var item = LayoutTestPage.Styled(column, style);
        LayoutTestPage.Words(item, text);
        return item;
    }

    private static string Place(CssBox item, CssBox column) =>
        $"{Rounded(item.Location.X - column.ClientLeft)},{Rounded(item.Location.Y - column.ClientTop)} {Size(item)}";

    /// <summary>
    /// A 200px wide column with the declarations of <paramref name="style"/>, 100px tall by its own height
    /// or stretched to it by a row, whose <c>display</c> is <paramref name="display"/> then.
    /// </summary>
    private static (LayoutTestPage Page, CssBox Column) Column(string display, string style = "", bool stretchedColumn = false)
    {
        var page = new LayoutTestPage("800px");
        var parent = stretchedColumn ? LayoutTestPage.Styled(page.Block, $"display:{display};height:100px") : page.Block;
        string own = stretchedColumn ? "display:flex" : $"display:{display};height:100px";

        return (page, LayoutTestPage.Styled(parent, $"{own};flex-direction:column;width:200px;{style}"));
    }

    private static string Size(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.Size.Height)}";

    private static int Rounded(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
