using System.Drawing;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An image whose width is a function with a percentage, as <c>min(100%, 300px)</c>, in a box that is as wide as its
/// content. The percentage is one of the very width that is to be found. So the image counts as if its width were
/// <c>auto</c> in the greatest width of the box, and as 0 in the least: it gives way where there is little room
/// (CSS Sizing 3 §5.2).
/// </summary>
/// <remarks>
/// The image was measured before the box had a width, and came to 0 there. An inline-block, a float or a table cell
/// around it was 0px wide, and the image in it, too. The sizes and places are Chromium 159's.
/// </remarks>
public sealed class ImageThatGivesWayTests
{
    /// <summary>The boxes around an image of 400×200px, and the image, where there are 600px of room and where there are 100px.</summary>
    [Theory]
    [InlineData("min(100%, 300px)", 400, 300, 100, 100)]
    [InlineData("calc(100% - 20px)", 400, 380, 100, 80)]
    [InlineData("max(50%, 30px)", 400, 200, 100, 50)]
    [InlineData("calc(50% + 30px)", 400, 230, 100, 80)]
    [InlineData("clamp(50px, 50%, 200px)", 400, 200, 100, 50)]
    // Without a percentage, as before.
    [InlineData("calc(5rem + 40px)", 120, 120, 120, 120)]
    [InlineData("120px", 120, 120, 120, 120)]
    [InlineData("auto", 400, 400, 400, 400)]
    public void A_Box_Is_As_Wide_As_The_Image_Is_By_Itself(
        string width, double box, double image, double boxIn100, double imageIn100)
    {
        AssertWidths(room => Styled(room, "display:inline-block"));
        AssertWidths(room => Styled(room, "float:left"));
        AssertWidths(room => Styled(room, "position:absolute"));
        AssertWidths(room => Styled(room, "width:fit-content"));
        AssertWidths(room => Styled(Styled(room, "display:flex"), ""));
        AssertWidths(room => Styled(Styled(room, "display:flex;flex-direction:column;align-items:flex-start"), ""));
        AssertWidths(room => Styled(Styled(Styled(room, "display:table;border-spacing:0"), "display:table-row"), "display:table-cell"));
        AssertWidths(room => Styled(Styled(room, "float:left"), ""));

        void AssertWidths(Func<CssBox, CssBox> addBox)
        {
            foreach (var (room, expectedBox, expectedImage) in new[] { ("600px", box, image), ("100px", boxIn100, imageIn100) })
            {
                var page = new LayoutTestPage(room);
                page.Block.Position = "relative";
                var around = addBox(page.Block);
                var word = Image(around, 400, 200, $"width:{width}").Words[0];
                page.Layout();

                Assert.Equal(expectedBox, around.Size.Width, 1);
                Assert.Equal(expectedImage, word.Width, 1);
                Assert.Equal(expectedImage / 2, word.Height, 1);
            }
        }
    }

    /// <summary>A canvas has no bitmap to be measured, but a size of its own as well.</summary>
    [Theory]
    [InlineData("min(100%, 300px)", 400, 300, 100, 100)]
    [InlineData("calc(50% + 30px)", 400, 230, 100, 80)]
    [InlineData("120px", 120, 120, 120, 120)]
    public void So_It_Is_Around_A_Canvas(string width, double box, double canvas, double boxIn100, double canvasIn100)
    {
        foreach (var (room, expectedBox, expectedCanvas) in new[] { ("600px", box, canvas), ("100px", boxIn100, canvasIn100) })
        {
            var page = new LayoutTestPage(room);
            var around = Styled(page.Block, "float:left");
            var inside = Box(around, box =>
            {
                Style(box, $"display:inline-block;width:{width}");
                box.IntrinsicReplacedSize = new SizeF(400, 200);
            });
            page.Layout();

            Assert.Equal(expectedBox, around.Size.Width, 1);
            Assert.Equal(expectedCanvas, inside.Size.Width, 1);
        }
    }

    /// <summary>
    /// Each inline-block on a line is as wide as it is by itself in the block, and goes to the next line where it does not
    /// fit on this one. In what the first one left of the line, the image in the second was narrower, or 0px wide. Where
    /// the block does not wrap, the second is beside the first.
    /// </summary>
    [Theory]
    [InlineData("1000px", "", "", 400, 300, 400, 0)]
    [InlineData("600px", "", "", 400, 300, 0, 150)]
    [InlineData("300px", "", "", 300, 300, 0, 150)]
    [InlineData("300px", "white-space:nowrap", "", 300, 300, 300, 0)]
    [InlineData("300px", "", "padding-left:10px;padding-right:10px;margin-left:5px;margin-right:5px", 290, 270, 0, 135)]
    public void Each_Box_On_A_Line_Has_The_Whole_Room(
        string room, string blockStyle, string boxStyle, double box, double image, double secondLeft, double secondTop)
    {
        var page = new LayoutTestPage(room);
        Style(page.Block, blockStyle);
        CssBox[] boxes = [Styled(page.Block, "display:inline-block;" + boxStyle), Styled(page.Block, "display:inline-block;" + boxStyle)];
        var words = boxes.Select(around =>
        {
            around.VerticalAlign = "top";
            return Image(around, 400, 200, "width:min(100%, 300px);vertical-align:top").Words[0];
        }).ToArray();
        page.Layout();

        Assert.All(boxes, around => Assert.Equal(box, around.Size.Width, 1));
        Assert.All(words, word => Assert.Equal(image, word.Width, 1));
        Assert.Equal(secondLeft, boxes[1].Location.X - boxes[0].Location.X, 1);
        Assert.Equal(secondTop, boxes[1].Location.Y - boxes[0].Location.Y, 1);
    }

    /// <summary>
    /// The <c>zoom</c> of the image is in its natural size and in the lengths of the function, but not in the percentage.
    /// </summary>
    [Theory]
    [InlineData("zoom:2;width:min(100%, 100px)", 600, 200, 100, 100)]
    [InlineData("zoom:2;width:calc(50% + 30px)", 600, 360, 100, 110)]
    [InlineData("zoom:0.5;width:min(100%, 100px)", 200, 50, 100, 50)]
    [InlineData("zoom:0.5;width:calc(50% + 30px)", 200, 115, 100, 65)]
    public void It_Is_Zoomed(string style, double box, double image, double boxIn100, double imageIn100)
    {
        bool zoomed = NativeZoom.Enabled;
        NativeZoom.Enabled = true;

        try
        {
            foreach (var (room, expectedBox, expectedImage) in new[] { ("600px", box, image), ("100px", boxIn100, imageIn100) })
            {
                var page = new LayoutTestPage(room);
                var aroundImage = Styled(page.Block, "display:inline-block");
                var aroundCanvas = Styled(page.Block, "display:inline-block");
                var word = Image(aroundImage, 400, 200, style).Words[0];
                var canvas = Box(aroundCanvas, box =>
                {
                    Style(box, "display:inline-block;" + style);
                    box.IntrinsicReplacedSize = new SizeF(400, 200);
                });
                page.Layout();

                Assert.Equal(expectedBox, aroundImage.Size.Width, 1);
                Assert.Equal(expectedImage, word.Width, 1);
                Assert.Equal(expectedBox, aroundCanvas.Size.Width, 1);
                Assert.Equal(expectedImage, canvas.Size.Width, 1);
            }
        }
        finally
        {
            NativeZoom.Enabled = zoomed;
        }
    }

    /// <summary>
    /// What limits the image, or gives it a height, holds for both widths, but no percentage does in a limit. The room is
    /// 600px and 10px wide.
    /// </summary>
    [Theory]
    [InlineData("width:min(100%, 300px);min-width:50px", 400, 300, 50, 50)]
    [InlineData("width:calc(50% + 30px);min-width:50%", 400, 230, 10, 35)]
    [InlineData("width:min(100%, 300px);max-width:250px", 250, 250, 10, 10)]
    [InlineData("width:min(100%, 300px);max-width:calc(100% - 10px)", 400, 300, 10, 0)]
    [InlineData("width:calc(100% - 20px);max-height:50px", 100, 80, 10, 0)]
    [InlineData("width:min(100%, 300px);height:50px", 100, 100, 10, 10)]
    public void Its_Limits_Hold(string style, double box, double image, double boxIn10, double imageIn10)
    {
        foreach (var (room, expectedBox, expectedImage) in new[] { ("600px", box, image), ("10px", boxIn10, imageIn10) })
        {
            var page = new LayoutTestPage(room);
            var around = Styled(page.Block, "float:left");
            var word = Image(around, 400, 200, style).Words[0];
            page.Layout();

            Assert.Equal(expectedBox, around.Size.Width, 1);
            Assert.Equal(expectedImage, word.Width, 1);
        }
    }

    /// <summary>
    /// The least width of a box around it is that of the rest, a word of 32px, or the <c>min-width</c> of the image, with
    /// the padding of that.
    /// </summary>
    [Theory]
    [InlineData("width:calc(50% + 40px)", 32)]
    [InlineData("width:min(100%, 300px);min-width:50px", 50)]
    [InlineData("width:min(100%, 300px);min-width:50px;padding-left:4px;padding-right:6px", 60)]
    [InlineData("width:120px", 120)]
    public void It_Gives_Way(string style, double expected)
    {
        foreach (var least in new[] { "width:min-content", "display:table-cell;width:1px" })
        {
            var page = new LayoutTestPage("600px");
            var parent = least.StartsWith("width")
                ? page.Block
                : Styled(Styled(page.Block, "display:table;border-spacing:0;width:1px"), "display:table-row");
            var box = Styled(parent, least);
            Image(box, 400, 200, style);
            Words(box, "aaaa");
            page.Layout();

            Assert.Equal(expected, box.Size.Width, 1);
        }
    }

    /// <summary>
    /// In a grid, a column grows for the image as far as there is room (CSS Grid §11.6). The second item is empty, and
    /// comes after the column of the first.
    /// </summary>
    [Theory]
    [InlineData("auto 1fr", "min(100%, 300px)", 600, 300, 400)]
    [InlineData("auto 1fr", "min(100%, 300px)", 200, 200, 200)]
    [InlineData("auto auto", "min(100%, 300px)", 600, 300, 500)]
    [InlineData("auto auto", "min(100%, 300px)", 200, 200, 200)]
    [InlineData("auto 50px", "min(100%, 300px)", 600, 300, 550)]
    [InlineData("auto 50px", "min(100%, 300px)", 200, 150, 150)]
    [InlineData("1fr 1fr", "min(100%, 500px)", 600, 300, 300)]
    [InlineData("1fr 1fr", "calc(100% - 20px)", 200, 80, 100)]
    [InlineData("200px 1fr", "calc(100% - 20px)", 600, 180, 200)]
    [InlineData("max-content 1fr", "calc(100% - 20px)", 600, 380, 400)]
    [InlineData("max-content 1fr", "calc(100% - 20px)", 200, 380, 400)]
    [InlineData("fit-content(200px) 1fr", "calc(100% - 20px)", 600, 180, 200)]
    [InlineData("fit-content(200px) 1fr", "calc(100% - 20px)", 150, 130, 150)]
    [InlineData("minmax(0, max-content) 1fr", "min(100%, 300px)", 600, 300, 400)]
    [InlineData("minmax(0, max-content) 1fr", "min(100%, 300px)", 200, 200, 200)]
    [InlineData("minmax(100px, auto) 1fr", "calc(50% + 30px)", 600, 230, 400)]
    [InlineData("minmax(100px, auto) 1fr", "calc(50% + 30px)", 200, 130, 200)]
    [InlineData("auto 1fr", "120px", 600, 120, 120)] // Without a percentage, as before.
    public void A_Column_Of_A_Grid_Grows_For_It(string columns, string width, int room, double image, double second)
    {
        var page = new LayoutTestPage(room + "px");
        var grid = Styled(page.Block, $"display:grid;grid-template-columns:{columns}");
        var word = Image(Styled(grid, ""), 400, 200, $"width:{width}").Words[0];
        var beside = Styled(grid, "height:10px");
        page.Layout();

        Assert.Equal(image, word.Width, 1);
        Assert.Equal(second, beside.Location.X, 1);
        Assert.Equal(0, beside.Location.Y, 1);
    }

    /// <summary>
    /// Two columns grow by equal shares of the 300px of room, and what the one for an image of 60px leaves of its share is
    /// for the one with an image of 400px.
    /// </summary>
    [Fact]
    public void Columns_Share_The_Room()
    {
        var page = new LayoutTestPage("300px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:auto auto");
        var large = Image(Styled(grid, ""), 400, 200, "width:min(100%, 300px)");
        var small = Image(Styled(grid, ""), 60, 30, "width:min(100%, 300px)");
        page.Layout();

        Assert.Equal(240, large.Words[0].Width, 1);
        Assert.Equal(60, small.Words[0].Width, 1);
        Assert.Equal(240, small.ParentBox!.Location.X, 1);
    }

    /// <summary>An item that does not fill its column is as wide as its content, but not wider than the column.</summary>
    [Theory]
    [InlineData("start", 0, 0)]
    [InlineData("center", 0, 40)]
    [InlineData("end", 0, 80)]
    public void An_Item_That_Does_Not_Fill_Its_Column(string alignment, double left, double secondInColumn)
    {
        var page = new LayoutTestPage("600px");
        var grid = Styled(page.Block, $"display:grid;grid-template-columns:100px 100px;justify-items:{alignment}");
        var item = Styled(grid, "");
        var word = Image(item, 400, 200, "width:min(100%, 300px)").Words[0];
        var beside = Styled(grid, "width:20px;height:10px");
        page.Layout();

        Assert.Equal(left, item.Location.X, 1);
        Assert.Equal(100, item.Size.Width, 1);
        Assert.Equal(100, word.Width, 1);
        Assert.Equal(100 + secondInColumn, beside.Location.X, 1);
    }

    /// <summary>One in two columns makes them grow alike, and an image that is smaller than its column fills it.</summary>
    [Fact]
    public void Items_Across_Columns_And_Small_Images()
    {
        var page = new LayoutTestPage("600px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:auto auto auto");
        var wide = Image(Styled(grid, "grid-column:span 2"), 400, 200, "width:min(100%, 300px);vertical-align:top").Words[0];
        var beside = Styled(grid, "height:10px");
        var single = Styled(page.Block, "display:grid;grid-template-columns:auto");
        var small = Image(Styled(single, ""), 60, 30, "width:min(100%, 300px);vertical-align:top").Words[0];
        var below = Styled(single, "height:10px");
        page.Layout();

        Assert.Equal(300, wide.Width, 1);
        Assert.Equal(533.3, beside.Location.X, 1);
        Assert.Equal(300, small.Width, 1);
        Assert.Equal(150, small.Height, 1);
        Assert.Equal(single.Location.Y + 150, below.Location.Y, 1);
    }

    /// <summary>
    /// A line that does not wrap counts whole in the least width of a column, but an image in it can give way.
    /// </summary>
    [Theory]
    [InlineData("1fr 1fr", 600, 300, 300)]
    [InlineData("1fr 1fr", 80, 48, 48)]
    [InlineData("auto auto", 100, 100, 100)]
    [InlineData("auto 50px", 300, 250, 250)]
    public void In_A_Line_That_Does_Not_Wrap(string columns, int room, double image, double second)
    {
        var page = new LayoutTestPage(room + "px");
        var grid = Styled(page.Block, $"display:grid;grid-template-columns:{columns}");
        var line = Styled(Styled(grid, ""), "white-space:nowrap");
        Words(line, "aa aa ").WhiteSpace = line.WhiteSpace; // It inherits that in a page.
        var word = Image(line, 400, 200, "width:min(100%, 300px)").Words[0];
        var beside = Styled(grid, "height:10px");
        page.Layout();

        Assert.Equal(image, word.Width, 1);
        Assert.Equal(second, beside.Location.X, 1);
    }

    /// <summary>Text under the image wraps in the column, and the row is as tall as both.</summary>
    [Theory]
    [InlineData("50px 1fr", 50, 50, 25 + 32)]
    [InlineData("100px 100px", 100, 100, 50 + 16)]
    [InlineData("auto 1fr", 300, 400, 150 + 16)]
    public void With_Text_In_A_Column(string columns, double image, double second, double height)
    {
        var page = new LayoutTestPage("600px");
        var grid = Styled(page.Block, $"display:grid;grid-template-columns:{columns}");
        var item = Styled(grid, "");
        var word = Image(Styled(item, ""), 400, 200, "width:min(100%, 300px);vertical-align:top").Words[0];
        Words(Styled(item, ""), "aa aa aa a");
        var beside = Styled(grid, "height:10px");
        page.Layout();

        Assert.Equal(image, word.Width, 1);
        Assert.Equal(second, beside.Location.X, 1);
        Assert.Equal(0, beside.Location.Y, 1);
        Assert.Equal(height, item.ActualBottom - item.Location.Y, 1);
    }

    /// <summary>How far the page reaches is a matter of the width that an image has, and not of the least one.</summary>
    [Theory]
    [InlineData("min(100%, 500px)", 1024)]
    [InlineData("calc(100% + 1000px)", 1600)]
    [InlineData("500px", 1024)]
    [InlineData("auto", 2000)]
    public void The_Width_Of_The_Page(string width, double expected)
    {
        var page = new LayoutTestPage("600px");
        Image(page.Block, 2000, 100, $"width:{width}");
        page.Layout();

        Assert.Equal(expected, page.Root.LayoutEnvironment.ActualSize.Width, 1);
    }
}
