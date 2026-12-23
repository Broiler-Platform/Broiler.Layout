using System.Drawing;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An image with a percentage in its <c>width</c> or its <c>max-width</c>, as <c>100%</c> or <c>min(100%, 300px)</c>, in a
/// box that is as wide as its content. The percentage is one of the very width that is to be found. So the image counts as
/// if its width were <c>auto</c>, or its maximum <c>none</c>, in the greatest width of the box, and as 0 in the least: it
/// gives way where there is little room (CSS Sizing 3 §5.2).
/// </summary>
/// <remarks>
/// The image was measured before the box had a width, and came to 0 there. An inline-block, a flex item or a table cell
/// around it was 0px wide, and the image in it, too. A float has the room there is for its width before its content is
/// measured, and was as wide as the image is in that: half as wide as it is in browsers with <c>width: 50%</c>. The sizes
/// and places are Chromium 159's.
/// </remarks>
public sealed class ImageThatGivesWayTests
{
    /// <summary>The boxes around an image of 400×200px, and the image, where there are 600px of room and where there are 100px.</summary>
    [Theory]
    [InlineData("100%", 400, 400, 100, 100)]
    [InlineData("50%", 400, 200, 100, 50)]
    [InlineData("12.5%", 400, 50, 100, 12.5)]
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
        string width, double box, double image, double boxIn100, double imageIn100) =>
        AssertInEachBox($"width:{width}", box, image, boxIn100, imageIn100);

    /// <summary>
    /// A percentage in <c>max-width</c> makes the image give way as one in <c>width</c> does. One in <c>min-width</c> is 0
    /// for both widths of the box, and does not. Where the minimum is above the maximum, the image is as wide as that.
    /// </summary>
    [Theory]
    [InlineData("max-width:100%", 400, 400, 100, 100)]
    [InlineData("max-width:50%", 400, 200, 100, 50)]
    [InlineData("width:250px;max-width:50%", 250, 125, 100, 50)]
    [InlineData("height:50px;max-width:100%", 100, 100, 100, 100)]
    [InlineData("width:50%;max-width:120px", 120, 60, 100, 50)]
    [InlineData("width:50%;max-width:80%", 400, 200, 100, 50)]
    [InlineData("width:50%;min-width:80px", 400, 200, 100, 80)]
    [InlineData("width:50%;min-width:120px", 400, 200, 120, 120)]
    [InlineData("max-width:10%;min-width:120px", 400, 120, 120, 120)]
    [InlineData("min-width:90%", 400, 400, 400, 400)]
    [InlineData("width:250px;max-width:120px;min-width:10%", 120, 120, 120, 120)]
    // A limit by its content is its own width, and with such a minimum, browsers let it give way to nothing.
    [InlineData("width:50%;max-width:max-content", 400, 200, 100, 50)]
    [InlineData("width:500px;max-width:max-content;min-width:50%", 400, 400, 400, 400)]
    [InlineData("max-width:50%;min-width:fit-content", 400, 400, 400, 400)]
    [InlineData("width:120px;max-width:50%;min-width:max-content", 400, 400, 400, 400)]
    [InlineData("width:500px;max-width:50%;min-width:min-content", 500, 400, 500, 400)]
    // Layout reads `stretch` as a percentage, but browsers let no image give way for it.
    [InlineData("width:stretch", 400, 400, 400, 400)]
    [InlineData("max-width:stretch", 400, 400, 400, 400)]
    // Without a percentage, as before.
    [InlineData("width:250px;max-width:120px", 120, 120, 120, 120)]
    public void So_It_Is_With_A_Percentage_In_A_Limit(
        string style, double box, double image, double boxIn100, double imageIn100) =>
        AssertInEachBox(style, box, image, boxIn100, imageIn100);

    /// <summary>
    /// Lays an image and a canvas of 400×200px with <paramref name="style"/> out in each kind of box that is as wide as its
    /// content, in 600px and in 100px of room, twice, as a page is laid out again when something in it changes.
    /// </summary>
    private static void AssertInEachBox(string style, double box, double image, double boxIn100, double imageIn100)
    {
        Func<CssBox, CssBox>[] boxes =
        [
            room => Styled(room, "display:inline-block"),
            room => Styled(room, "float:left"),
            room => Styled(room, "position:absolute"),
            room => Styled(room, "width:fit-content"),
            room => Styled(Styled(room, "display:flex"), ""),
            room => Styled(Styled(room, "display:flex;flex-direction:column;align-items:flex-start"), ""),
            room => Styled(Styled(Styled(room, "display:table;border-spacing:0"), "display:table-row"), "display:table-cell"),
            room => Styled(Styled(room, "float:left"), ""),
        ];

        foreach (var addBox in boxes)
        {
            foreach (var (room, expectedBox, expectedImage) in new[] { ("600px", box, image), ("100px", boxIn100, imageIn100) })
            {
                var page = new LayoutTestPage(room);
                page.Block.Position = "relative";
                var aroundImage = addBox(page.Block);
                var word = Image(aroundImage, 400, 200, style).Words[0];
                var canvasPage = new LayoutTestPage(room);
                canvasPage.Block.Position = "relative";
                var aroundCanvas = addBox(canvasPage.Block);
                var canvas = Canvas(aroundCanvas, 400, 200, style);

                for (int layout = 0; layout < 2; layout++)
                {
                    page.Layout();
                    canvasPage.Layout();

                    Assert.Equal(expectedBox, aroundImage.Size.Width, 1);
                    Assert.Equal(expectedImage, word.Width, 1);
                    Assert.Equal(expectedImage / 2, word.Height, 1);
                    Assert.Equal(expectedBox, aroundCanvas.Size.Width, 1);
                    Assert.Equal(expectedImage, canvas.Size.Width, 1);
                    Assert.Equal(expectedImage / 2, canvas.Size.Height, 1);
                }
            }
        }
    }

    /// <summary>A canvas of the given size, whose <c>display</c> is <c>inline-block</c> here as in Broiler.HTML.</summary>
    private static CssBox Canvas(CssBox parent, int width, int height, string style) => Box(parent, box =>
    {
        Style(box, "display:inline-block;" + style);
        box.IntrinsicReplacedSize = new SizeF(width, height);
    });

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
            var inside = Canvas(around, 400, 200, $"width:{width}");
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
    [InlineData("width:min(100%, 300px)", "1000px", "", "", 400, 300, 400, 0)]
    [InlineData("width:min(100%, 300px)", "600px", "", "", 400, 300, 0, 150)]
    [InlineData("width:min(100%, 300px)", "300px", "", "", 300, 300, 0, 150)]
    [InlineData("width:min(100%, 300px)", "300px", "white-space:nowrap", "", 300, 300, 300, 0)]
    [InlineData("width:min(100%, 300px)", "300px", "", "padding:0 10px;margin:0 5px", 290, 270, 0, 135)]
    [InlineData("width:50%", "1000px", "", "", 400, 200, 400, 0)]
    [InlineData("width:50%", "600px", "", "", 400, 200, 0, 100)]
    [InlineData("width:50%", "300px", "white-space:nowrap", "", 300, 150, 300, 0)]
    [InlineData("width:50%", "300px", "", "padding:0 10px;margin:0 5px", 290, 135, 0, 67.5)]
    [InlineData("max-width:100%", "300px", "", "", 300, 300, 0, 150)]
    public void Each_Box_On_A_Line_Has_The_Whole_Room(
        string style, string room, string blockStyle, string boxStyle, double box, double image, double secondLeft, double secondTop)
    {
        var page = new LayoutTestPage(room);
        Style(page.Block, blockStyle);
        CssBox[] boxes = [Styled(page.Block, "display:inline-block;" + boxStyle), Styled(page.Block, "display:inline-block;" + boxStyle)];
        var words = boxes.Select(around =>
        {
            around.VerticalAlign = "top";
            return Image(around, 400, 200, style + ";vertical-align:top").Words[0];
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
    [InlineData("zoom:2;width:50%", 600, 300, 100, 50)]
    [InlineData("zoom:0.5;max-width:50%", 200, 100, 100, 50)]
    [InlineData("zoom:2;width:50%;max-width:100px", 200, 100, 100, 50)]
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
                var canvas = Canvas(aroundCanvas, 400, 200, style);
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
    [InlineData("width:50%", 32)]
    [InlineData("max-width:100%", 32)]
    [InlineData("max-width:100%;min-width:50px", 50)]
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
    [InlineData("auto 1fr", "100%", 600, 400, 400)]
    [InlineData("auto 1fr", "100%", 200, 200, 200)]
    [InlineData("auto 1fr", "50%", 600, 200, 400)]
    [InlineData("auto 50px", "50%", 200, 75, 150)]
    [InlineData("1fr 1fr", "100%", 200, 100, 100)]
    [InlineData("min-content 1fr", "50%", 600, 0, 0)]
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

    /// <summary>
    /// The <c>max-width</c> of a grid item holds what its image adds to the column, and the <c>min-width</c> of the image
    /// what the item is at the least: 80px in a column 50px wide that it is centred in, and 120px in a grid of 100px.
    /// </summary>
    [Theory]
    [InlineData("300px", "grid-template-columns:auto 1fr", "max-width:200px", "max-width:100%", 0, 200, 200)]
    [InlineData("100px", "grid-template-columns:50px 1fr;justify-items:center", "", "width:100%;min-width:80px", -15, 80, 80)]
    [InlineData("100px", "", "", "width:100%;min-width:120px", 0, 120, 120)]
    [InlineData("100px", "grid-template-columns:auto", "", "width:100%;min-width:120px", 0, 120, 120)]
    public void The_Limits_Of_An_Item_And_Its_Image(
        string room, string columns, string itemStyle, string style, double left, double width, double image)
    {
        var page = new LayoutTestPage(room);
        var item = Styled(Styled(page.Block, "display:grid;" + columns), itemStyle);
        var word = Image(item, 400, 200, style).Words[0];
        page.Layout();

        Assert.Equal((left, width), Place(page.Block, item));
        Assert.Equal(image, word.Width, 1);
    }

    /// <summary>
    /// The padding of the image is on top of its width, or in it under <c>box-sizing: border-box</c>, which the width that
    /// it adds to a float goes by, too.
    /// </summary>
    [Theory]
    [InlineData("width:50%;padding:0 10px", 420, 210, 100, 50)]
    [InlineData("width:200px;max-width:100%;padding:0 10px;box-sizing:border-box", 200, 180, 100, 80)]
    public void With_Padding(string style, double box, double image, double boxIn100, double imageIn100)
    {
        foreach (var (room, expectedBox, expectedImage) in new[] { ("600px", box, image), ("100px", boxIn100, imageIn100) })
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
    /// Under size containment, an image and a canvas have the size that <c>contain-intrinsic-size</c> gives them for their
    /// own (CSS Containment 2 §3.2), and the float around one is as wide as that.
    /// </summary>
    [Theory]
    [InlineData("300px", "contain:size;contain-intrinsic-size:100px 50px", 100, 50)]
    [InlineData("50px", "contain:size;contain-intrinsic-size:100px 50px", 50, 25)]
    [InlineData("300px", "contain:size", 0, 0)]
    public void Under_Size_Containment(string room, string containment, double box, double image)
    {
        var page = new LayoutTestPage(room);
        CssBox[] around = [Styled(page.Block, "float:left"), Styled(page.Block, "float:left")];
        var word = Image(around[0], 400, 200, "width:50%;" + containment).Words[0];
        var canvas = Canvas(around[1], 400, 200, "width:50%;" + containment);
        page.Layout();

        Assert.All(around, floated => Assert.Equal(box, floated.Size.Width, 1));
        Assert.Equal(image, word.Width, 1);
        Assert.Equal(image, canvas.Size.Width, 1);
    }

    /// <summary>By its content, a contained image is as wide as its <c>contain-intrinsic-size</c>, and so is the box around it.</summary>
    [Theory]
    [InlineData("width:200px;max-width:max-content;min-width:10%")]
    [InlineData("width:50px;max-width:50%;min-width:max-content")]
    public void Under_Size_Containment_With_A_Limit_By_Its_Content(string style)
    {
        var page = new LayoutTestPage("300px");
        var around = Styled(page.Block, "float:left");
        Image(around, 60, 30, "contain:size;contain-intrinsic-size:100px 50px;" + style);
        page.Layout();

        Assert.Equal(100, around.Size.Width, 1);
    }

    /// <summary>
    /// An image without a source has no size of its own, and none by its content, which layout asked for without end. It is
    /// 20px wide here.
    /// </summary>
    [Theory]
    [InlineData("max-width:50%;min-width:max-content", 20)]
    [InlineData("width:50%;max-width:max-content", 10)]
    public void Without_A_Source(string style, double expected)
    {
        var page = new LayoutTestPage("300px");
        var around = Styled(page.Block, "float:left");
        var image = new CssBoxImage(around, new HtmlTag("img", true), page.Block.BaseUrl);
        Style(image, "display:inline;" + style);
        page.Layout();

        Assert.Equal(20, around.Size.Width, 1);
        Assert.Equal(expected, image.Words[0].Width, 1);
    }

    /// <summary>
    /// An image in a grid item goes by the width of its column, also one that does not give way: with a percentage in its
    /// <c>min-width</c>, or stretched in some way.
    /// </summary>
    [Theory]
    [InlineData("", "", "width:50%", 300)]
    [InlineData("", "", "min-width:50%", 300)]
    [InlineData("", "", "width:stretch", 600)]
    [InlineData("", "display:flex;flex-direction:column", "", 600)]
    [InlineData("grid-template-columns:1fr 1fr", "", "min-width:50%", 150)]
    public void It_Goes_By_The_Column_Of_An_Item(string columns, string insideStyle, string style, double expected)
    {
        var page = new LayoutTestPage("600px");
        var item = Styled(Styled(page.Block, "display:grid;" + columns), "");
        var word = Image(insideStyle == "" ? item : Styled(item, insideStyle), 60, 30, style).Words[0];
        LayOutAsFixedUp(page);

        Assert.Equal(expected, word.Width, 1);
    }

    /// <summary>
    /// A percentage in a limit of an image that is an item is one of its area, 100px wide, also where the anonymous block
    /// around the image has taken over the width and the limits, for its <c>auto</c> margins.
    /// </summary>
    [Theory]
    [InlineData("width:50px;max-width:20%;margin:0 auto", 20)]
    [InlineData("width:100%;max-width:50%;margin:0 auto", 50)]
    [InlineData("width:50px;max-width:20%", 20)]
    public void Its_Limits_Are_Of_Its_Area(string style, double expected)
    {
        var page = new LayoutTestPage("300px");
        var word = Image(Styled(page.Block, "display:grid;grid-template-columns:100px 1fr"), 400, 200, style).Words[0];
        LayOutAsFixedUp(page);

        Assert.Equal(expected, word.Width, 1);
    }

    /// <summary>
    /// An image that is itself the item of a grid or of a flex column has the percentage of its area, or of the column,
    /// also where it is not stretched, and so does a canvas. The box fix-up puts the image in an anonymous block, which
    /// took its place, and its percentages went by that: 30px for 50% of the image's own 60px, or nothing at all.
    /// </summary>
    [Theory]
    [InlineData("display:flex;flex-direction:column;align-items:center", 60, "width:50%", 75, 150)]
    [InlineData("display:flex;flex-direction:column;align-items:center", 400, "max-width:50%", 75, 150)]
    [InlineData("display:flex;flex-direction:column;align-items:flex-end", 400, "width:80%", 60, 240)]
    [InlineData("display:flex;flex-direction:column;align-items:center", 400, "width:50%;padding-left:5%;padding-right:5%", 60, 180)]
    [InlineData("display:grid;grid-template-columns:100px 1fr;justify-items:center", 60, "width:80%", 10, 80)]
    [InlineData("display:grid;grid-template-columns:100px 1fr;justify-items:end", 400, "max-width:80%", 20, 80)]
    [InlineData("display:grid;grid-template-columns:100px 1fr", 400, "max-width:50%", 0, 50)]
    [InlineData("display:grid;grid-template-columns:100px 1fr", 400, "width:50%;min-width:80px", 0, 80)]
    [InlineData("display:grid;grid-template-columns:auto 50px", 400, "width:50%", 0, 125, "width:10px")]
    [InlineData("display:grid;grid-template-columns:auto 1fr", 400, "width:50%", 0, 145, "width:10px")]
    // Layout reads `stretch` as a percentage, which is one of the column, too.
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", 400, "max-width:stretch", 0, 300)]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", 60, "min-width:stretch", 0, 300)]
    // With `auto` margins, for which the anonymous block has the width.
    [InlineData("display:flex;flex-direction:column", 400, "width:50%;margin:0 auto", 75, 150)]
    [InlineData("display:flex;flex-direction:column", 400, "width:50%;max-width:20%;margin:0 auto", 120, 60)]
    [InlineData("display:grid;grid-template-columns:auto 50px", 400, "width:400px;max-width:50%;margin:0 auto", 62.5, 125, "width:10px")]
    [InlineData("display:grid;grid-template-columns:auto 50px", 400, "width:400px;max-width:100%;min-width:280px;margin:0 auto", 0, 280, "width:10px")]
    [InlineData("display:grid;grid-template-columns:1fr 1fr", 400, "width:80%;max-width:100%;margin-right:auto;padding-left:10px;padding-right:10px", 0, 36, "width:300px")]
    [InlineData("display:grid;grid-template-columns:1fr 1fr", 400, "width:250px;max-width:50%;margin-right:auto;padding-left:10px;padding-right:10px", 0, 30, "width:300px")]
    [InlineData("display:grid;grid-template-columns:auto 50px", 400, "width:50%;margin:0 auto", 62.5, 125, "width:10px")]
    [InlineData("display:grid;grid-template-columns:max-content 50px", 400, "width:50%;margin:0 auto", 100, 200, "width:10px")]
    [InlineData("display:grid;grid-template-columns:max-content 50px", 400, "width:50%;max-width:80%;margin:0 auto", 100, 200, "width:10px")]
    [InlineData("display:grid", 400, "width:10%;min-width:100%;max-width:250px;margin:0 auto", 0, 300)]
    [InlineData("display:grid;grid-template-columns:auto 50px", 400, "width:400px;max-width:stretch;margin:0 auto", 0, 400, "width:10px")]
    // A column is as wide as an item with `max-content`, 400px, and gives no way. With `min-content`, it does.
    [InlineData("display:grid;grid-template-columns:1fr 1fr", 400, "width:max-content;max-width:50%", 0, 200, "width:10px")]
    [InlineData("display:grid;grid-template-columns:1fr 1fr", 400, "width:min-content;max-width:50%", 0, 75, "width:10px")]
    [InlineData("display:inline-grid", 400, "width:max-content;max-width:50%;margin-right:auto", 0, 200)]
    [InlineData("display:inline-grid;grid-template-columns:auto auto", 200, "width:max-content;max-width:50%;margin-right:auto", 0, 100, "width:200px")]
    [InlineData("display:grid;grid-template-columns:auto auto", 60, "width:max-content;max-width:50%;margin:0 auto", 15, 30, "width:400px")]
    [InlineData("display:grid;grid-template-columns:auto 50px", 400, "width:80%;max-width:50%;margin:0 auto", 62.5, 125, "width:10px")]
    [InlineData("display:grid;grid-template-columns:auto 50px", 400, "width:fit-content;max-width:100%;margin:0 auto", 0, 250, "width:10px")]
    [InlineData("display:grid;grid-template-columns:auto 50px", 400, "width:250px;max-width:50%;margin:0 auto;padding-left:10px;padding-right:10px", 52.5, 145, "width:10px")]
    [InlineData("display:grid;grid-template-columns:auto 50px", 400, "width:500px;max-width:50%;min-width:min-content;margin:0 auto", 50, 400, "width:10px")]
    // A percentage in a limit of it is not known while it is measured itself.
    [InlineData("display:grid;grid-template-columns:auto 1fr", 60, "width:max-content;max-width:50%;min-width:10%;margin:0 auto", 15, 30, "width:10px")]
    // Without a percentage, as before.
    [InlineData("display:flex;flex-direction:column;align-items:center", 60, "width:200px", 50, 200)]
    [InlineData("display:grid;grid-template-columns:auto 50px", 400, "width:400px;margin:0 auto", 0, 400, "width:10px")]
    public void It_Is_An_Item_Itself(
        string containerStyle, int naturalWidth, string style, double left, double width, string? secondItem = null)
    {
        var page = new LayoutTestPage("300px");
        CssBox[] containers = [Styled(page.Block, containerStyle), Styled(page.Block, containerStyle)];
        var image = Image(containers[0], naturalWidth, naturalWidth / 2, style);
        var canvas = Canvas(containers[1], naturalWidth, naturalWidth / 2, style);

        foreach (var container in containers)
        {
            if (secondItem is not null)
                Styled(container, secondItem);
        }

        LayOutAsFixedUp(page);

        var rectangle = Assert.Single(image.Rectangles).Value;
        Assert.Equal(left, rectangle.X, 1);
        Assert.Equal(width, rectangle.Width, 1);
        Assert.Equal((left, width), Place(containers[1], canvas));
    }

    /// <summary>
    /// No block gives way for a percentage in its <c>max-width</c>, and no image for one in its <c>min-width</c>. A column is
    /// 400px wide for either, and the item after it stands there.
    /// </summary>
    [Fact]
    public void Nothing_Else_Gives_Way()
    {
        var page = new LayoutTestPage("300px");
        CssBox[] grids = [.. Enumerable.Range(0, 2).Select(_ => Styled(page.Block, "display:grid;grid-template-columns:auto 50px"))];
        var block = Styled(grids[0], "width:400px;max-width:50%");
        Image(grids[1], 400, 200, "width:400px;min-width:50%;margin:0 auto");
        CssBox[] beside = [.. grids.Select(grid => Styled(grid, "width:10px"))];
        LayOutAsFixedUp(page);

        Assert.Equal(200, block.Size.Width, 1);
        Assert.All(beside, item => Assert.Equal(400, item.Location.X, 1));
    }

    /// <summary>
    /// A flex column stretches an image without a width. The box fix-up writes that down as <c>width: 100%</c>, but the image
    /// does not give way for it: the float around the column is 400px wide in 300px of room, where it was 0px wide.
    /// </summary>
    [Theory]
    [InlineData("300px", "", 400, 400)]
    [InlineData("600px", "", 400, 400)]
    [InlineData("300px", "max-width:120px", 120, 120)]
    [InlineData("300px", "max-width:100%", 300, 300)]
    [InlineData("300px", "width:100%", 300, 300)]
    public void A_Flex_Column_Stretches_It(string room, string style, double box, double image)
    {
        var page = new LayoutTestPage(room);
        var around = Styled(page.Block, "float:left");
        var word = Image(Styled(around, "display:flex;flex-direction:column"), 400, 200, style).Words[0];
        LayOutAsFixedUp(page);

        Assert.Equal(box, around.Size.Width, 1);
        Assert.Equal(image, word.Width, 1);
    }

    /// <summary>
    /// A block-level image is in an anonymous block, which has its width and its limits where <c>auto</c> margins are to
    /// place it. A percentage in a limit is one of what is around that block, and counts once.
    /// </summary>
    [Theory]
    [InlineData("300px", "float:left", "width:50%", 300, 0, 150)]
    [InlineData("300px", "float:left", "width:50%;min-width:200px;margin:0 auto", 300, 50, 200)]
    [InlineData("100px", "float:left", "width:250px;max-width:50%;margin:0 auto", 100, 25, 50)]
    [InlineData("300px", "", "width:250px;max-width:50%;margin:0 auto", 300, 75, 150)]
    [InlineData("300px", "float:left", "width:250px;max-width:50%;margin:0 auto;padding-left:10px;padding-right:10px", 270, 57.5, 155)]
    [InlineData("300px", "float:left", "width:50%;min-width:80px;max-width:120px;margin:0 auto;padding-left:10px;padding-right:10px", 140, 20, 100)]
    // A width that is a keyword for that of its content is the image's natural one, and only the limit makes it give way.
    [InlineData("300px", "float:left", "width:fit-content;max-width:100%;margin:0 auto", 300, 0, 300)]
    [InlineData("300px", "float:left", "width:min-content;max-width:50%;margin:0 auto", 300, 75, 150)]
    [InlineData("300px", "display:inline-block", "width:max-content;max-width:50%;margin:0 auto", 300, 75, 150)]
    [InlineData("300px", "float:left", "width:fit-content;margin:0 auto", 400, 0, 400)]
    // It gives way for a percentage in the limit, and not for `stretch`, but that holds it as well once there is a width.
    [InlineData("300px", "float:left", "width:fit-content;max-width:stretch;margin:0 auto", 400, 0, 400)]
    [InlineData("300px", "width:0px", "width:fit-content;max-width:stretch;margin:0 auto", 0, 0, 0)]
    [InlineData("300px", "width:min-content", "width:200px;max-width:100%;margin:0 auto", 0, 0, 0)]
    [InlineData("300px", "width:min-content", "width:200px;max-width:stretch;margin:0 auto", 200, 0, 200)]
    [InlineData("300px", "width:0px", "width:fit-content;min-width:calc(50% + 450px);margin:0 auto", 0, 0, 450)]
    [InlineData("100px", "float:left", "width:120px;margin:0 auto", 120, 0, 120)] // Without a percentage, as before.
    public void It_Is_Block_Level(string room, string boxStyle, string style, double box, double left, double image)
    {
        var page = new LayoutTestPage(room);
        var around = Styled(page.Block, boxStyle);
        var inside = Image(around, 400, 200, "display:block;" + style);
        LayOutAsFixedUp(page);

        var rectangle = Assert.Single(inside.Rectangles).Value;
        Assert.Equal(box, around.Size.Width, 1);
        Assert.Equal(left, rectangle.X, 1);
        Assert.Equal(image, rectangle.Width, 1);
    }

    /// <summary>
    /// One that floats is beside the text after it, 16px wide, and a box as wide as its content is as wide as both, also
    /// where the anonymous block has the image's width for its <c>auto</c> margins. In a block of its own, the text is below.
    /// </summary>
    [Theory]
    [InlineData(false, "width:50%;max-height:90px", 196, 98)]
    [InlineData(false, "width:50%;max-height:90px;margin:0 auto", 196, 98)]
    [InlineData(true, "width:100%;max-width:120px", 120, 120)]
    [InlineData(true, "width:100%;max-width:120px;margin:0 auto", 120, 120)]
    public void It_Floats_Beside_Text(bool inBlock, string style, double box, double image)
    {
        var page = new LayoutTestPage("300px");
        var around = Styled(page.Block, "float:left");
        var word = Image(inBlock ? Styled(around, "") : around, 400, 200, "display:block;float:left;" + style).Words[0];
        Words(around, "aa");
        LayOutAsFixedUp(page);

        Assert.Equal(box, around.Size.Width, 1);
        Assert.Equal(image, word.Width, 1);
    }

    /// <summary>
    /// An absolutely positioned one goes by the padding box that it is positioned against, 400px wide, and not by the block
    /// around it, 100px wide.
    /// </summary>
    [Theory]
    [InlineData("max-width:50%")]
    [InlineData("width:50px;min-width:50%")]
    public void It_Is_Positioned(string style)
    {
        var page = new LayoutTestPage("300px");
        Style(page.Block, "position:relative;padding-left:50px;padding-right:50px");
        var word = Image(Styled(page.Block, "width:100px"), 400, 200, "display:block;position:absolute;" + style).Words[0];
        LayOutAsFixedUp(page);

        Assert.Equal(200, word.Width, 1);
    }

    /// <summary>
    /// The height of a positioned one follows from that width, too, in a float that is 0px wide as in a block of 100px. The
    /// room it is positioned against is 300px wide.
    /// </summary>
    [Theory]
    [InlineData("float:left", "width:100%", 300)]
    [InlineData("width:100px", "width:50%", 150)]
    [InlineData("width:100px", "width:calc(50% + 10px)", 160)]
    [InlineData("float:left", "width:120px", 120)] // Without a percentage, as before.
    public void A_Positioned_One_Keeps_Its_Ratio(string boxStyle, string style, double expected)
    {
        var page = new LayoutTestPage("300px");
        page.Block.Position = "relative";
        CssBox[] boxes =
        [
            Image(Styled(page.Block, boxStyle), 400, 200, "position:absolute;" + style),
            Canvas(Styled(page.Block, boxStyle), 400, 200, "position:absolute;" + style),
        ];
        page.Layout();

        Assert.All(boxes, box =>
        {
            Assert.Equal(expected, box.Size.Width, 1);
            Assert.Equal(expected / 2, box.ActualBottom - box.Location.Y, 1);
        });
    }

    /// <summary>
    /// A link that is positioned is what an image in it goes by, 100px wide, 200px between its sides, or as wide as the image,
    /// 60px. Its <c>display</c> still reads <c>inline</c>, and the image went by the block around it, 300px wide.
    /// </summary>
    [Theory]
    [InlineData("width:100px", "width:50%", 50)]
    [InlineData("width:100px", "display:block;width:50%", 50)]
    [InlineData("left:50px;right:50px", "width:100%", 200)]
    [InlineData("", "width:50%", 30)]
    public void In_A_Positioned_Link(string linkStyle, string style, double expected)
    {
        var page = new LayoutTestPage("300px");
        page.Block.Position = "relative";
        CssBox[] links = [.. Enumerable.Range(0, 2).Select(_ => Styled(page.Block, "display:inline;position:absolute;" + linkStyle))];
        var image = Image(links[0], 60, 30, style);
        var canvas = Canvas(links[1], 60, 30, style.Replace("display:block;", ""));
        LayOutAsFixedUp(page);

        Assert.Equal(expected, image.Words[0].Width, 1);
        Assert.Equal(expected, canvas.Size.Width, 1);
    }

    /// <summary>
    /// What it is positioned against can have no width of its own then. A block in a link in an inline-block is as wide as the
    /// lines, 32px of text and its padding. A table gets its width last, from its cells, and layout does not know that of a
    /// link that is positioned itself. A limit that is a percentage of those holds nothing. The image was 0px wide.
    /// </summary>
    [Theory]
    [InlineData("display:inline-block > display:inline > position:relative;padding:0 10px", "max-width:50%", 26)]
    [InlineData("display:inline-block > display:inline > position:relative;padding:0 10px > display:block", "width:50%", 26)]
    [InlineData("display:table;position:relative;width:200px > display:table-row > display:table-cell", "max-width:100%", 60)]
    [InlineData("display:table;width:200px > display:table-row;position:relative > display:table-cell", "max-width:100%", 60)]
    [InlineData("display:inline;position:absolute;left:0;right:0", "max-width:80%", 60)]
    public void It_Is_Positioned_Against_A_Box_Without_A_Width(string boxes, string style, double expected)
    {
        var page = new LayoutTestPage("300px");
        CssBox[] around = [.. Enumerable.Range(0, 2).Select(_ => boxes.Split(" > ").Aggregate(page.Block, Styled))];

        foreach (var box in around)
            Words(box, "aaaa");

        var word = Image(around[0], 60, 30, "position:absolute;" + style).Words[0];
        var canvas = Canvas(around[1], 60, 30, "position:absolute;" + style);
        page.Layout();

        Assert.Equal(expected, word.Width, 1);
        Assert.Equal(expected, canvas.Size.Width, 1);
    }

    /// <summary>
    /// The width of a link that is not positioned out of the flow is known, 32px of text here. That is the room for a box
    /// positioned against it, and the image gives way for that.
    /// </summary>
    [Theory]
    [InlineData("max-width:100%", 32)]
    [InlineData("width:50%", 16)]
    public void In_A_Box_Positioned_Against_A_Link(string style, double expected)
    {
        var page = new LayoutTestPage("300px");
        CssBox[] links = [.. Enumerable.Range(0, 2).Select(_ => Styled(page.Block, "display:inline;position:relative"))];

        foreach (var link in links)
            Words(link, "aaaa");

        var word = Image(Styled(links[0], "position:absolute;left:0"), 60, 30, style).Words[0];
        var canvas = Canvas(Styled(links[1], "position:absolute;left:0"), 60, 30, style);
        page.Layout();

        Assert.Equal(expected, word.Width, 1);
        Assert.Equal(expected, canvas.Size.Width, 1);
    }

    /// <summary>
    /// The room of the box around it can have no width yet, too, where that is positioned against a table or a positioned link,
    /// or in a cell that the box fix-up has taken out of its table, as in <c>&lt;b&gt;text &lt;table&gt;</c>. The image does
    /// not give way to nothing there, and was gone when it did. For a float around the cell, it gives way as anywhere.
    /// </summary>
    [Theory]
    [InlineData("display:table;position:relative;width:200px > display:table-row > display:table-cell > position:absolute", 60, "max-width:100%", 60)]
    [InlineData("display:table;position:relative;width:200px > display:table-row > display:table-cell > position:absolute;width:50%", 60, "max-width:100%", 60)]
    [InlineData("display:inline;position:absolute;left:0;right:0 > display:inline;position:absolute", 60, "max-width:50%", 30)]
    [InlineData("display:inline;position:absolute;left:0;right:0 > display:inline;position:absolute;left:0;right:0", 60, "max-width:50%", 60)]
    [InlineData("display:inline;position:absolute;left:0;right:0 > display:inline;position:absolute;left:0;right:0", 60, "width:50%", 150)]
    [InlineData("display:table-cell", 60, "max-width:100%", 60)]
    [InlineData("display:table-cell > float:left", 60, "max-width:100%", 60)]
    [InlineData("display:table-cell > float:left", 60, "width:50%", 30)]
    [InlineData("display:table-cell > float:left;width:100%", 60, "max-width:100%", 60)]
    [InlineData("float:left > display:table-cell", 400, "max-width:100%", 300)]
    public void In_A_Room_Without_A_Width(string boxes, int naturalWidth, string style, double expected)
    {
        var page = new LayoutTestPage("300px");
        CssBox[] around = [.. Enumerable.Range(0, 2).Select(_ => boxes.Split(" > ").Aggregate(page.Block, Styled))];
        var word = Image(around[0], naturalWidth, naturalWidth / 2, style).Words[0];
        var canvas = Canvas(around[1], naturalWidth, naturalWidth / 2, style);
        page.Layout();

        Assert.Equal(expected, word.Width, 1);
        Assert.Equal(expected, canvas.Size.Width, 1);
    }

    /// <summary>
    /// The box fix-up splits an inline box that a block is in, and links the block to it for what is positioned in that. It is
    /// in the tree no more, and has no environment to ask for its padding, which is when the float is measured around a box
    /// that has no width yet.
    /// </summary>
    [Fact]
    public void It_Is_Positioned_Against_A_Box_That_Is_Split()
    {
        var page = new LayoutTestPage("300px");
        var split = new CssBox(null, null, new Uri("about:blank"));
        Style(split, "display:block;position:relative;padding-left:1em");
        var block = Styled(Styled(page.Block, "float:left"), "");
        block.SplitPositionedAncestor = split;
        var word = Image(Styled(block, "position:absolute"), 60, 30, "max-width:100%").Words[0];
        page.Layout();

        Assert.Equal(60, word.Width, 1);
    }

    /// <summary>So does its padding, also in a flex column, which it is no item of.</summary>
    [Fact]
    public void The_Padding_Of_A_Positioned_One()
    {
        var page = new LayoutTestPage("300px");
        page.Block.Position = "relative";
        var column = Styled(page.Block, "display:flex;flex-direction:column;width:100px");
        var image = Image(column, 400, 200, "display:block;position:absolute;width:50%;padding-left:5%");
        LayOutAsFixedUp(page);

        Assert.Equal(15, image.ActualPaddingLeft, 1);
    }

    /// <summary>
    /// With <c>auto</c> margins, the box fix-up gives a positioned one <c>width: 100%</c>, too. Its height follows from a
    /// percentage of its own, but not from that 100% if it had a length: in a block as wide as that, it is right as it was.
    /// </summary>
    [Theory]
    [InlineData("width:50%;max-width:50%", 75)]
    [InlineData("width:120px", 60)] // Without a percentage, as before.
    public void The_Height_Of_A_Positioned_One_With_Auto_Margins(string style, double height)
    {
        var page = new LayoutTestPage("300px");
        page.Block.Position = "relative";
        var image = Image(Styled(page.Block, "width:120px"), 400, 200, "display:block;position:absolute;margin:0 auto;" + style);
        LayOutAsFixedUp(page);

        Assert.Equal(height, image.ActualBottom - image.Location.Y, 1);
    }

    /// <summary>
    /// Vertical text is laid out on its side, and measured by its height. The width of an image in it is none of that, and
    /// neither are its limits, so the image has the size it had before plain percentages counted, also where the box fix-up
    /// has written <c>width: 100%</c> on it in place of a length. The images are square, 30px wide.
    /// </summary>
    [Theory]
    // Without a percentage.
    [InlineData("width:200px", "", false, "margin:auto;float:left;box-sizing:border-box;padding-left:10px;padding-right:10px;width:5px;height:20px;max-height:50px", 20, 20)]
    [InlineData("float:left", "", false, "height:50px;max-width:100%", 50, 50)]
    [InlineData("display:flex;flex-direction:column", "", true, "width:5px;height:100%;margin:auto 0;padding-left:10px;padding-right:10px", 25, 16)]
    [InlineData("display:inline-block", "display:inline", true, "width:250px;max-width:50%;margin-left:auto", 250, 250)]
    public void In_Vertical_Text(string boxStyle, string insideStyle, bool isVertical, string style, double width, double height)
    {
        const string vertical = "writing-mode:vertical-rl;";
        var page = new LayoutTestPage("300px");
        var box = Styled(page.Block, vertical + boxStyle);
        var image = Image(insideStyle == "" ? box : Styled(box, vertical + insideStyle), 30, 30,
            (isVertical ? vertical : "") + "display:block;" + style);

        if (boxStyle.Contains("column"))
            Style(Words(box, "aa"), vertical);

        LayOutAsFixedUp(page);

        var rectangle = image.Bounds.IsEmpty ? Assert.Single(image.Rectangles).Value : image.Bounds;
        Assert.Equal(width, rectangle.Width, 1);
        Assert.Equal(height, rectangle.Height, 1);
    }

    /// <summary>Nor does a canvas in vertical text give way for a percentage in its height, which is what it is measured by.</summary>
    [Fact]
    public void A_Canvas_In_Vertical_Text()
    {
        var page = new LayoutTestPage("300px");
        var box = Styled(page.Block, "writing-mode:vertical-rl;width:200px");
        var canvas = Canvas(box, 100, 300, "writing-mode:vertical-rl;display:block;width:50%;height:100%");
        page.Layout();

        Assert.Equal(100, canvas.Size.Width, 1);
        Assert.Equal(300, canvas.Size.Height, 1);
    }

    /// <summary>
    /// A block in a link in an inline-block is laid out on the lines of the inline-block, and has no width itself, and
    /// neither have the blocks and tables in it. An image in one goes by the width that it would have.
    /// </summary>
    [Theory]
    [InlineData("", "display:block;width:50%", 150)]
    [InlineData("", "display:block;max-width:50%", 150)]
    [InlineData("width:50%", "width:50%", 75)]
    [InlineData("width:50%;padding:0 10px", "max-width:50%", 75)]
    [InlineData("display:list-item", "max-width:50%", 150)]
    [InlineData("width:50% > padding:0 10px", "width:50%", 65)]
    [InlineData("display:block > display:list-item > display:block", "max-width:50%", 150)]
    [InlineData("display:table > display:table-row > display:table-cell", "max-width:100%", 300)]
    [InlineData("display:block > display:inline-block", "max-width:50%", 150)]
    // That width can go by its content, and so by the image. Layout asked each for the other, until the stack was full.
    [InlineData("width:max-content", "max-width:50%", 200)]
    [InlineData("min-width:max-content", "display:block;width:50%", 200)]
    [InlineData("max-width:fit-content", "display:block;width:50%", 150)]
    [InlineData("width:50%;max-width:max-content > max-width:max-content", "max-width:50%", 75)]
    // These have a width of their own, 0px where the image gives way.
    [InlineData("display:inline-block;width:min-content", "max-width:50%", 0)]
    [InlineData("position:absolute;width:min-content", "max-width:50%", 0)]
    [InlineData("display:flex > width:min-content", "display:block;max-width:50%", 0)]
    [InlineData("", "display:block;width:120px", 120)] // Without a percentage, as before.
    public void In_A_Block_In_A_Link(string blockStyle, string style, double expected)
    {
        var page = new LayoutTestPage("300px");
        CssBox[] links = [.. Enumerable.Range(0, 2).Select(_ => Styled(Styled(page.Block, "display:inline-block"), "display:inline"))];
        CssBox Inside(CssBox link) => blockStyle.Split(" > ").Aggregate(link, Styled);
        var image = Image(blockStyle == "" ? links[0] : Inside(links[0]), 400, 200, style);
        var canvas = Canvas(Inside(links[1]), 400, 200, style.Replace("display:block;", ""));
        LayOutAsFixedUp(page);

        Assert.Equal(expected, image.Words[0].Width, 1);
        Assert.Equal(expected, canvas.Size.Width, 1);
    }

    /// <summary>
    /// Such a block is as wide as both images in it, 120px. The first is on its line when the second asks for that, and keeps
    /// its size.
    /// </summary>
    [Theory]
    [InlineData("width:max-content")]
    [InlineData("max-width:max-content")]
    public void Two_In_A_Block_In_A_Link(string blockStyle)
    {
        var page = new LayoutTestPage("300px");
        var link = Styled(Styled(page.Block, "display:inline-block;width:300px"), "display:inline");
        var block = Styled(link, blockStyle);
        CssRect[] words = [Image(block, 60, 30, "width:25%").Words[0], Image(block, 60, 30, "width:25%").Words[0]];
        page.Layout();

        Assert.All(words, word => Assert.Equal(30, word.Width, 1));
    }

    /// <summary>
    /// A box with <c>width: max-content</c> is as wide as the image is by itself in any room, and so is the float around it:
    /// 400px in 200px of room, where the image would have given way for the float.
    /// </summary>
    [Theory]
    [InlineData("width:50%", 400, 200)]
    [InlineData("max-width:25%", 400, 100)]
    [InlineData("width:250px;max-width:50%", 250, 125)]
    public void In_A_Box_As_Wide_As_Its_Content_In_Any_Room(string style, double box, double image)
    {
        var page = new LayoutTestPage("200px");
        var around = Styled(page.Block, "float:left");
        var inside = Styled(around, "width:max-content");
        var word = Image(inside, 400, 200, style).Words[0];
        page.Layout();

        Assert.Equal(box, inside.Size.Width, 1);
        Assert.Equal(box, around.Size.Width, 1);
        Assert.Equal(image, word.Width, 1);
    }

    /// <summary>
    /// A caption makes its table no wider than it is at the least (CSS 2.1 §17.5.2), and so the float around the table: they
    /// are as wide as a cell with a word of 32px, and the image is half that. In a box in the caption that is as wide as its
    /// content in any room, the image does not give way.
    /// </summary>
    [Theory]
    [InlineData("", 32, 16)]
    [InlineData("width:max-content", 400, 200)]
    public void In_A_Caption(string style, double box, double image)
    {
        var page = new LayoutTestPage("300px");
        var around = Styled(page.Block, "float:left");
        var table = Styled(around, "display:table;border-spacing:0");
        var word = Image(Styled(Styled(table, "display:table-caption"), style), 400, 200, "width:50%").Words[0];
        Words(Styled(Styled(table, "display:table-row"), "display:table-cell"), "aaaa");
        page.Layout();

        Assert.Equal(box, around.Size.Width, 1);
        Assert.Equal(image, word.Width, 1);
    }

    /// <summary>
    /// Once it is laid out, a percentage of a box 0px wide is 0, in <c>max-width</c> as in <c>width</c>, and a function that
    /// comes to less is 0 as well. The image was 400px wide there, as if it had no maximum.
    /// </summary>
    [Theory]
    [InlineData("width:min-content", "max-width:50%", 0)]
    [InlineData("width:min-content", "width:120px;max-width:100%", 0)]
    [InlineData("width:20px", "max-width:calc(100% - 40px)", 0)]
    [InlineData("width:20px", "max-width:calc(100% + 40px)", 60)]
    [InlineData("width:0px", "", 400)] // Without a percentage, as before.
    public void In_A_Box_Without_Width(string boxStyle, string style, double expected)
    {
        var page = new LayoutTestPage("300px");
        var word = Image(Styled(page.Block, boxStyle), 400, 200, style).Words[0];
        page.Layout();

        Assert.Equal(expected, word.Width, 1);
    }

    /// <summary>A cell has its width by then, also one of 0px, where a word beside it needs all the room there is.</summary>
    [Fact]
    public void In_A_Cell_Without_Width()
    {
        var page = new LayoutTestPage("40px");
        var row = Styled(Styled(page.Block, "display:table;border-spacing:0;width:100%"), "display:table-row");
        var word = Image(Styled(row, "display:table-cell"), 400, 200, "max-width:50%").Words[0];
        var canvas = Canvas(Styled(row, "display:table-cell"), 400, 200, "max-width:50%");
        Words(Styled(row, "display:table-cell"), "aaaaaa");
        page.Layout();

        Assert.Equal(0, word.Width, 1);
        Assert.Equal(0, canvas.Size.Width, 1);
    }

    /// <summary>
    /// A <c>min-width</c> gives an image its height, too, where its <c>width</c> comes to 0. With <c>width: 0</c> itself, it
    /// fills a box without making it wider than a word of 72px does.
    /// </summary>
    [Theory]
    [InlineData("float:left", "aaaaaaaaa", "width:0;min-width:100%", 72, 72)]
    [InlineData("display:inline-block", "aaaaaaaaa", "width:0;min-width:50%", 72, 36)]
    [InlineData("width:0px", "", "width:80%;min-width:50px", 0, 50)]
    public void Its_Minimum_Gives_It_A_Height(string boxStyle, string word, string style, double box, double image)
    {
        var page = new LayoutTestPage("300px");
        CssBox[] around = [Styled(page.Block, boxStyle), Styled(page.Block, boxStyle)];

        foreach (var inside in around)
            Words(inside, word);

        var picture = Image(around[0], 400, 200, style).Words[0];
        var canvas = Canvas(around[1], 400, 200, style);
        page.Layout();

        Assert.All(around, inside => Assert.Equal(box, inside.Size.Width, 1));
        Assert.Equal(image, picture.Width, 1);
        Assert.Equal(image / 2, picture.Height, 1);
        Assert.Equal(image, canvas.Size.Width, 1);
        Assert.Equal(image / 2, canvas.Size.Height, 1);
    }

    /// <summary>An item with a floated image is as tall as the image, 75px, though it is laid out only once.</summary>
    [Theory]
    [InlineData("display:grid")]
    [InlineData("display:flex;flex-direction:column")]
    [InlineData("display:flex")]
    public void It_Floats_In_An_Item(string containerStyle)
    {
        var page = new LayoutTestPage("300px");
        var item = Styled(Styled(page.Block, containerStyle), "");
        var word = Image(item, 400, 200, "display:block;float:left;width:50%").Words[0];
        LayOutAsFixedUp(page);

        Assert.Equal(300, item.Size.Width, 1);
        Assert.Equal(75, item.ActualBottom - item.Location.Y, 1);
        Assert.Equal(150, word.Width, 1);
    }

    /// <summary>
    /// Lays the page out as Broiler.HTML does, with its block-level images in anonymous blocks: see
    /// <see cref="BlockLevelImageHorizontalTests.WrapBlockLevelImages"/>.
    /// </summary>
    private static void LayOutAsFixedUp(LayoutTestPage page)
    {
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        page.Layout();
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
