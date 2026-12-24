using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A block-level image is placed across its container by its margins, as a block-level box is
/// (CSS2.1 §10.3.4, which applies §10.3.3's margin rules): <c>margin: 0 auto</c> centres it, and
/// <c>text-align</c> does not move it.
/// </summary>
/// <remarks>
/// <para>
/// The box fix-up in Broiler.HTML (<c>DomParser.CorrectImgBoxes</c>) wraps a <c>display: block</c>
/// image in an anonymous block and makes it inline inside it; only when the image declares a width
/// as well as an <c>auto</c> margin does it hand both to the wrapper. The wrapper's line then placed
/// every other block-level image: where <c>text-align</c> put the line's content, and with an
/// <c>auto</c> margin counting as nothing, as an inline box's does. So
/// <c>img { display: block; margin: 0 auto }</c>, the usual way to centre an image, left it at the
/// start of its container, and a container with <c>text-align: center</c> centred an image that
/// browsers leave at its start.
/// </para>
/// <para>
/// The wrapper that has the width of its image was as wide as that alone, whatever the padding and the borders of the image,
/// and it is the wrapper that the margins place. So an image with <c>width: 100px; padding: 10px</c>, 120px wide, started
/// where one 100px wide does, and stuck out of the wrapper at its end.
/// </para>
/// <para>
/// Now that layout places an image by its own width and margins, the fix-up leaves them to most images
/// (<see cref="WrapBlockLevelImages"/>). The wrapper got them wrong for some: it is in the flow, so it was centred, and not
/// a floated image in it; a positioned image that fills it is as wide as the box it is positioned in; and an <c>em</c> was
/// one of the font around the image.
/// </para>
/// <para>
/// Each tree is built the way <c>DomParser.PrepareCssTree</c> leaves it:
/// <see cref="FlexGridItemBlockification.Generate"/>, then what <c>CorrectImgBoxes</c> does. The
/// container is 320px wide, and an image is a 300×150 bitmap. Where an image has a width, they are
/// 400px and 30×20 (<see cref="AssertPlace"/>), and the places are Chromium 159's.
/// </para>
/// </remarks>
public sealed class BlockLevelImageHorizontalTests
{
    private static readonly Uri BaseUrl = new("file:///block-level-image-horizontal.html");

    /// <summary>
    /// The margins place the image: both <c>auto</c> centre it at 10, a left one alone puts it at
    /// the end, 20, and in a right-to-left container both centre it too, a right one alone puts it at
    /// the start, 10, and a 5px right margin leaves it 5px from the right, at 15. The line had put
    /// each at the start of the line: 0 in a left-to-right container and 20 in a right-to-left one.
    /// </summary>
    [Theory]
    [InlineData("auto", "auto", null, 10)]
    [InlineData("auto", "0", null, 20)]
    [InlineData("auto", "auto", "rtl", 10)]
    [InlineData("10px", "auto", "rtl", 10)]
    [InlineData("0", "5px", "rtl", 15)]
    public void The_Margins_Place_A_Block_Level_Image(
        string marginLeft, string marginRight, string? direction, float x)
    {
        var (container, image) = Lay(container =>
        {
            if (direction != null)
                container.Direction = direction;
        }, image =>
        {
            image.MarginLeft = marginLeft;
            image.MarginRight = marginRight;
        });

        AssertBorderBox(x, 300, container, image);
    }

    /// <summary>
    /// <c>text-align</c> places inline content, which a block-level image is not: with
    /// <c>center</c> and with <c>right</c> on its container, it starts at 0. It was at 10 and 20.
    /// </summary>
    [Theory]
    [InlineData("center")]
    [InlineData("right")]
    public void Text_Align_Does_Not_Move_A_Block_Level_Image(string textAlign)
    {
        var (container, image) = Lay(container => container.TextAlign = textAlign, _ => { });

        AssertBorderBox(0, 300, container, image);
    }

    /// <summary>
    /// It is the border box that is centred: a 2px border makes it 304px wide, at 8, with the image
    /// inside it at 10. It was at 0.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Auto_Margins_Centre_The_Border_Box()
    {
        var (container, image) = Lay(_ => { }, image =>
        {
            image.MarginLeft = image.MarginRight = CssConstants.Auto;
            image.BorderLeftWidth = image.BorderRightWidth = image.BorderTopWidth = image.BorderBottomWidth = "2px";
            image.BorderLeftStyle = image.BorderRightStyle = image.BorderTopStyle = image.BorderBottomStyle = "solid";
        });

        AssertBorderBox(8, 304, container, image);
        Assert.Equal(10, Assert.Single(image.Words).Left - container.Location.X, 1);
    }

    /// <summary>
    /// An image wider than its 200px container counts its <c>auto</c> margins as zero and is
    /// over-constrained: it starts at the left of a left-to-right container, and ends at the right of
    /// a right-to-left one, 100px outside its left edge.
    /// </summary>
    [Theory]
    [InlineData(null, 0)]
    [InlineData("rtl", -100)]
    public void An_Image_Too_Wide_For_Its_Container_Overflows_At_The_End(string? direction, float x)
    {
        var (container, image) = Lay(container =>
        {
            container.Width = "200px";
            if (direction != null)
                container.Direction = direction;
        }, image => image.MarginLeft = image.MarginRight = CssConstants.Auto);

        AssertBorderBox(x, 300, container, image);
    }

    /// <summary>
    /// A <c>stretch</c> height fills the 200px of the container (see <see cref="StretchSizeTests"/>). A
    /// block's margins take something off it only where the container has padding or a border to keep them
    /// from its own, and a block-level image is a block there, though it is laid out inline in an anonymous
    /// one. An inline image leaves out its 10px at both ends.
    /// </summary>
    [Theory]
    [InlineData(CssConstants.Block, "0", 400, 200)]
    [InlineData(CssConstants.Block, "1px", 380, 190)]
    [InlineData(CssConstants.Inline, "0", 360, 180)]
    public void A_Block_Level_Image_Stretches_As_A_Block(string display, string paddingTop, double width, double height)
    {
        var (_, image) = Lay(container => (container.Height, container.PaddingTop) = ("200px", paddingTop), image =>
        {
            image.Display = display;
            image.Height = "stretch";
            image.MarginTop = image.MarginBottom = "10px";
        });

        var word = Assert.Single(image.Words);
        Assert.Equal(width, word.Width, 1);
        Assert.Equal(height, word.Height, 1);
    }

    /// <summary>
    /// An image that is a column flex item with <c>margin: 0 auto</c> is centred on the column, at
    /// 10, as CSS Flexbox §8.1 centres an item with <c>auto</c> margins. The fix-up does not stretch
    /// such an image, and it was at 0 in the stretched item wrapping it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Column_Flex_Item_Image_With_Auto_Margins_Is_Centred()
    {
        var (container, image) = Lay(container =>
        {
            container.Display = "flex";
            container.FlexDirection = "column";
        }, image => image.MarginLeft = image.MarginRight = CssConstants.Auto);

        AssertBorderBox(10, 300, container, image);
    }

    /// <summary>
    /// Script reads a centred image where it is drawn: 300×150 at 10, the top of its container.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Script_Reads_A_Centred_Image_Where_It_Is_Drawn()
    {
        var (container, image) = Lay(_ => { }, image => image.MarginLeft = image.MarginRight = CssConstants.Auto);

        var rectangle = ScriptRectangle(image);
        Assert.Equal(10, rectangle.X - container.Location.X, 1);
        Assert.Equal(0, rectangle.Y - container.Location.Y, 1);
        Assert.Equal(300, rectangle.Width, 1);
        Assert.Equal(150, rectangle.Height, 1);
    }

    /// <summary>
    /// Controls, which pass before and after: an image with a 5px left margin starts at 5; one that
    /// is centred with a declared <c>width: 50%</c> is 160px wide at 80; and an inline image in a
    /// container with <c>text-align: center</c> is centred, at 10, since it is inline content.
    /// </summary>
    [Theory]
    [InlineData("margin-left", 5, 300)]
    [InlineData("declared width", 80, 160)]
    [InlineData("inline", 10, 300)]
    public void Control_Images_Placed_As_Before(string layout, float x, float width)
    {
        var (container, image) = Lay(container =>
        {
            if (layout == "inline")
                container.TextAlign = CssConstants.Center;
        }, image =>
        {
            switch (layout)
            {
                case "margin-left":
                    image.MarginLeft = "5px";
                    break;
                case "declared width":
                    image.Width = "50%";
                    image.MarginLeft = image.MarginRight = CssConstants.Auto;
                    break;
                case "inline":
                    image.Display = CssConstants.Inline;
                    break;
            }
        });

        AssertBorderBox(x, width, container, image);
    }

    /// <summary>
    /// An image with a width is placed by its border box as well: 120px wide with <c>width: 100px; padding: 10px</c>, it starts
    /// at 140. It was at 150, where one 100px wide is. With <c>box-sizing: border-box</c>, it was right unless its padding and
    /// borders are wider than its width.
    /// </summary>
    [Theory]
    [InlineData("padding:10px;width:100px", 140, 120)]
    [InlineData("padding:10px;width:50%", 90, 220)]
    [InlineData("padding:10px;width:calc(50% - 20px)", 100, 200)]
    [InlineData("padding:0 10px 0 30px;width:100px", 130, 140)]
    [InlineData("border:5px solid;width:100px", 145, 110)]
    [InlineData("box-sizing:border-box;padding:10px;width:5px", 190, 20)]
    [InlineData("box-sizing:border-box;border:5px solid;width:0", 195, 10)]
    [InlineData("position:relative;left:5px;padding:10px;width:100px", 145, 120)]
    [InlineData("margin:0 0 0 auto;padding:10px;width:100px", 280, 120)]
    [InlineData("margin:0 10px 0 auto;padding:10px;width:100px", 270, 120)]
    public void An_Image_With_A_Width_Is_Placed_By_Its_Border_Box(string image, double x, double width) =>
        AssertPlace("", image, x, width);

    /// <summary>
    /// So it is as an item of a column or a grid, which take the wrapper for the item, and lay it out again at the width they
    /// give it.
    /// </summary>
    [Theory]
    [InlineData("display:flex;flex-direction:column", "padding:10px;width:100px", 140, 120)]
    [InlineData("display:flex;flex-direction:column", "box-sizing:border-box;padding:10px;width:5px", 190, 20)]
    [InlineData("display:flex;flex-direction:column;align-items:center", "padding:10px;width:50%", 90, 220)]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start", "margin:0 0 0 auto;border:5px solid;width:100px", 290, 110)]
    [InlineData("display:grid", "padding:10px;width:100px", 140, 120)]
    [InlineData("display:grid", "box-sizing:border-box;padding:10px;width:5px", 190, 20)]
    [InlineData("display:grid;justify-items:center", "margin:0 0 0 auto;border:5px solid;width:100px", 290, 110)]
    [InlineData("display:grid;grid-template-columns:1fr 1fr", "padding:10px;width:50%", 40, 120)]
    [InlineData("display:grid;grid-template-columns:1fr 1fr", "padding:10%;width:50%", 30, 140)]
    [InlineData("display:grid;grid-template-columns:1fr 1fr", "padding:10px;width:20%;min-width:50%", 40, 120)]
    public void An_Image_With_A_Width_Is_Placed_By_Its_Border_Box_As_An_Item(string container, string image, double x, double width) =>
        AssertPlace(container, image, x, width);

    /// <summary>
    /// A container as wide as its content has room for the padding and the borders of the image. It was as wide as the image's
    /// <c>width</c>, and the image stuck out of it.
    /// </summary>
    [Theory]
    [InlineData("float:left", "padding:10px;width:100px", 120)]
    [InlineData("display:inline-block", "border:5px solid;width:100px", 110)]
    [InlineData("position:absolute", "box-sizing:border-box;padding:10px;width:5px", 20)]
    public void A_Container_As_Wide_As_Its_Content_Holds_The_Border_Box(string container, string image, double width) =>
        Assert.Equal(width, AssertPlace(container, image, 0, width).Size.Width, 1);

    /// <summary>
    /// The limits of the width hold the box that <c>box-sizing</c> names, and a percentage, be it of a limit, the padding or a
    /// margin, is one of the container. They were percentages of the wrapper: with <c>max-width: 50%</c>, the image was half as
    /// wide as browsers make it, and with <c>padding: 10%; width: 100px</c>, it had 10px of padding instead of 40px.
    /// </summary>
    [Theory]
    [InlineData("padding:10px;width:100px;max-width:80px", 150, 0, 100)]
    [InlineData("width:300px;max-width:50%", 100, 0, 200)]
    [InlineData("padding:10px;width:300px;max-width:50%", 90, 0, 220)]
    [InlineData("box-sizing:border-box;padding:10px;width:300px;max-width:50%", 100, 0, 200)]
    [InlineData("padding:10px;width:10px;min-width:100%", 0, 0, 420)]
    [InlineData("padding:10%;width:100px", 110, 0, 180)]
    [InlineData("margin:10% auto;width:100px", 150, 40, 100)]
    public void The_Limits_And_Percentages_Of_An_Image_Count_Once(string image, double x, double y, double width) =>
        AssertPlace("overflow:hidden", image, x, width, y);

    /// <summary>
    /// With a width that is a keyword for that of its content, an image is as wide as by nature, or as its height makes it, and
    /// held to its limits. It filled the container, and stuck out of that with its padding.
    /// </summary>
    [Theory]
    [InlineData("width:fit-content", 185, 30)]
    [InlineData("padding:10px;width:max-content", 175, 50)]
    [InlineData("padding:10px;width:fit-content;height:40px", 160, 80)]
    [InlineData("padding:10px;width:fit-content;max-width:20px", 180, 40)]
    [InlineData("padding:10px;width:fit-content;max-width:5%", 180, 40)]
    [InlineData("padding:10px;width:min-content;max-width:100%", 175, 50)]
    public void An_Image_With_A_Content_Based_Width_Has_Its_Natural_One(string image, double x, double width) =>
        AssertPlace("", image, x, width);

    /// <summary>
    /// So it does as an item of a column, however that aligns its items. A column lays the wrapper out on a line first, where
    /// the keyword was read as a length and came to 0: the image had its size, and was placed as if it was 0px wide. The two
    /// with a minimum are controls, which pass before and after.
    /// </summary>
    [Theory]
    [InlineData("width:fit-content", 185, 30)]
    [InlineData("width:max-content", 185, 30)]
    [InlineData("width:min-content", 185, 30)]
    [InlineData("width:fit-content;height:40px", 170, 60)]
    [InlineData("margin:0 0 0 auto;width:fit-content", 370, 30)]
    [InlineData("padding:10px;width:max-content", 175, 50)]
    [InlineData("border:5px solid;width:min-content", 180, 40)]
    [InlineData("box-sizing:border-box;padding:10px;border:5px solid;width:fit-content", 170, 60)]
    [InlineData("padding:10px;width:fit-content;max-width:20px", 180, 40)]
    [InlineData("box-sizing:border-box;padding:10px;width:fit-content;max-width:40px", 180, 40)]
    [InlineData("padding:10px;width:max-content;min-width:100px", 140, 120)]
    [InlineData("box-sizing:border-box;padding:10px;width:max-content;min-width:100px", 150, 100)]
    [InlineData("width:fit-content;max-width:5%", 190, 20)]
    public void An_Image_With_A_Content_Based_Width_Is_Placed_By_It_In_A_Column(string image, double x, double width)
    {
        foreach (string align in (string[])["", ";align-items:flex-start", ";align-items:center", ";align-items:flex-end"])
            AssertPlace("display:flex;flex-direction:column" + align, image, x, width);
    }

    /// <summary>
    /// With a percentage for its <c>max-width</c>, such an image does not make the box around it wider than that has room for:
    /// beside 100px in a row or a table, a 600px image is 300px wide, and with 10px of padding it sticks out of its 300px by
    /// that, as in browsers. Without the limit, it is 600px wide, and so is the box. The last two are controls: one with a
    /// length for its width is as wide as that.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "flex-grow:1;flex-basis:0px", "width:100px;flex-shrink:0", "width:fit-content;max-width:100%", 300, 300)]
    [InlineData("display:flex", "", "width:100px;flex-shrink:0", "width:max-content;max-width:100%;padding:10px", 300, 320)]
    [InlineData("display:flex", "flex-grow:1;flex-basis:0px", "width:100px;flex-shrink:0", "width:fit-content", 600, 600)]
    [InlineData("display:grid;grid-template-columns:1fr 1fr", "", "", "width:fit-content;max-width:100%", 200, 200)]
    [InlineData("display:table;width:400px > display:table-row", "display:table-cell", "display:table-cell;width:100px", "width:fit-content;max-width:100%", 300, 300)]
    [InlineData("", "display:inline-block", "display:none", "width:max-content;max-width:100%;padding:10px", 400, 420)]
    [InlineData("", "display:inline-block", "display:none", "width:min-content;max-width:100%", 400, 400)]
    [InlineData("", "display:inline-block", "display:none", "width:200px;max-width:100%", 200, 200)]
    [InlineData("", "float:left", "display:none", "width:200px;max-width:100%;padding:10px", 220, 220)]
    public void A_Wide_Image_With_A_Content_Based_Width_Gives_Way_To_Its_Container(
        string containers, string style, string beside, string image, double boxWidth, double width)
    {
        var page = new LayoutTestPage("400px");
        var container = page.Block;

        foreach (string declarations in containers.Split(" > "))
            container = LayoutTestPage.Styled(container, declarations);

        var box = LayoutTestPage.Styled(container, style);
        var img = AddImage(box, "margin:0 auto;" + image, natural: "600x300");
        LayoutTestPage.Styled(container, beside);
        Prepare(page.Root);

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();

            var place = ScriptRectangle(img);
            Assert.Equal((boxWidth, 0, width), (
                Math.Round(box.Size.Width, 1), Math.Round(place.X - box.Location.X, 1), Math.Round(place.Width, 1)));
        }
    }

    /// <summary>
    /// Laid out again in a container that is 300px wide instead of 400px, an image with <c>padding: 10%; width: 50%</c> has the
    /// place it would have had there from the start, and back at 400px the one it had before.
    /// </summary>
    [Fact]
    public void An_Image_With_A_Width_Is_Placed_Anew_At_Another_Width()
    {
        var page = new LayoutTestPage("400px");
        var image = AddImage(page.Block, "margin:0 auto;padding:10%;width:50%");
        Prepare(page.Root);

        foreach (var (container, x, width) in new[] { ("400px", 60, 280), ("300px", 45, 210), ("400px", 60, 280) })
        {
            page.Block.Width = container;
            page.Layout();
            AssertBorderBox(x, width, page.Block, image);
        }
    }

    /// <summary>
    /// A floated image is at the edge, the margins of a positioned one place it between its insets, in a column and a grid as
    /// well, and an <c>em</c> is one of the image's own font. Where the wrapper had the width and the margins, a floated image
    /// was in the middle, a positioned one was 400px wide, and <c>5em</c> of 20px were 80px.
    /// </summary>
    [Theory]
    [InlineData("", "float:left;width:100px", 0, 100)]
    [InlineData("", "float:right;width:100px", 300, 100)]
    [InlineData("position:relative", "position:absolute;left:0;right:0;width:100px", 150, 100)]
    [InlineData("position:relative", "position:absolute;left:0;right:0;width:300px;max-width:50%", 100, 200)]
    [InlineData("position:relative;display:flex;flex-direction:column", "position:absolute;left:0;right:0;width:100px", 150, 100)]
    [InlineData("position:relative;display:grid", "position:absolute;left:0;right:0;width:100px", 150, 100)]
    [InlineData("", "font-size:20px;width:5em;padding:10px", 140, 120)]
    [InlineData("", "font-size:20px;width:300px;max-width:5em", 150, 100)]
    public void An_Image_With_A_Width_Of_Its_Own_Is_Placed_By_That(string container, string image, double x, double width) =>
        AssertPlace(container, image, x, width);

    /// <summary>
    /// Controls, which pass before and after: without padding and borders, without a width, without an <c>auto</c> margin, and
    /// with a <c>border-box</c> width that has room for them, an image is where it was. One too wide for its container still
    /// starts at its start, a floated one is at its edge, and a percentage of a positioned one is not of the wrapper.
    /// </summary>
    [Theory]
    [InlineData("", "width:100px", 150, 100)]
    [InlineData("", "padding:10px", 175, 50)]
    [InlineData("", "margin:0;padding:10px;width:100%", 0, 420)]
    [InlineData("", "box-sizing:border-box;padding:10px;width:100px", 150, 100)]
    [InlineData("", "padding:10px;width:500px", 0, 520)]
    [InlineData("direction:rtl", "padding:10px;width:500px", -120, 520)]
    [InlineData("", "margin:0 0 0 auto;float:right;padding:10px;width:100px", 280, 120)]
    [InlineData("position:relative", "position:absolute;padding:10px;width:100%", 0, 420)]
    public void Control_Images_With_A_Width_Placed_As_Before(string container, string image, double x, double width) =>
        AssertPlace(container, image, x, width);

    /// <summary>
    /// A control, too: vertical text is laid out on its side, where the width that the fix-up hands over is the image's height.
    /// The wrapper does not have the width of the image then, and leaves it the size it had, 20×20 with its padding.
    /// </summary>
    [Theory]
    [InlineData("display:flex;flex-direction:column")]
    [InlineData("display:grid")]
    public void Control_An_Item_In_Vertical_Text_Has_The_Size_It_Had(string container)
    {
        var page = new LayoutTestPage("400px");
        var block = LayoutTestPage.Styled(page.Block, "writing-mode:vertical-rl;width:200px;" + container);
        var image = AddImage(block, "margin:auto;box-sizing:border-box;padding:0 10px;width:5px;height:20px");
        Prepare(page.Root);

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();
            Assert.Equal(new SizeF(20, 20), ScriptRectangle(image).Size);
        }
    }

    /// <summary>So has a floated one, which the fix-up leaves its width.</summary>
    [Fact]
    public void Control_An_Image_In_Vertical_Text_Has_The_Size_It_Had()
    {
        var page = new LayoutTestPage("400px");
        var block = LayoutTestPage.Styled(page.Block, "writing-mode:vertical-rl;width:200px");
        var image = AddImage(block, "margin:auto;float:left;box-sizing:border-box;padding:0 10px;width:5px;height:20px;max-height:50px");
        Prepare(page.Root);

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();
            Assert.Equal(new RectangleF(180, 0, 20, 20), ScriptRectangle(image));
        }
    }

    /// <summary>
    /// The image's border box on its line starts <paramref name="x"/> from the container's left edge
    /// and is <paramref name="width"/> wide.
    /// </summary>
    private static void AssertBorderBox(float x, float width, CssBox container, CssBoxImage image)
    {
        var rectangle = Assert.Single(image.Rectangles).Value;
        Assert.Equal(x, rectangle.X - container.Location.X, 1);
        Assert.Equal(width, rectangle.Width, 1);
    }

    /// <summary>
    /// The border box of a 30×20 image with <c>margin: 0 auto</c> and the declarations of <paramref name="image"/> starts
    /// <paramref name="x"/> from the left and <paramref name="y"/> from the top of a box with those of
    /// <paramref name="container"/>, in 400px, and is <paramref name="width"/> wide, in a second layout as in the first. Returns
    /// the box around the image.
    /// </summary>
    private static CssBox AssertPlace(string container, string image, double x, double width, double y = 0)
    {
        var page = new LayoutTestPage("400px", scalesFont: true);
        var box = LayoutTestPage.Styled(page.Block, container);
        var img = AddImage(box, "margin:0 auto;" + image);
        Prepare(page.Root);

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();

            var place = ScriptRectangle(img);
            Assert.Equal((x, y, width), (
                Math.Round(place.X - box.Location.X, 1), Math.Round(place.Y - box.Location.Y, 1), Math.Round(place.Width, 1)));
        }

        return box;
    }

    /// <summary>
    /// A <c>display: block</c> image, <paramref name="natural"/> by nature, with the declarations of <paramref name="style"/>.
    /// </summary>
    private static CssBoxImage AddImage(CssBox parent, string style, string natural = "30x20")
    {
        var tag = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = natural });
        var image = new CssBoxImage(parent, tag, BaseUrl) { Display = CssConstants.Block };
        LayoutTestPage.Style(image, style);
        return image;
    }

    private static void Prepare(CssBox root)
    {
        FlexGridItemBlockification.Generate(root);
        WrapBlockLevelImages(root);
    }

    /// <summary>
    /// A 320px container, styled by <paramref name="styleContainer"/>, holding a
    /// <c>display: block</c> image styled by <paramref name="styleImage"/> and a 10px block after
    /// it, prepared as <c>DomParser.PrepareCssTree</c> prepares a tree and laid out.
    /// </summary>
    private static (CssBox Container, CssBoxImage Image) Lay(
        Action<CssBox> styleContainer, Action<CssBoxImage> styleImage)
    {
        var root = new CssBox(null, new HtmlTag("div", false, null), BaseUrl)
        {
            Display = CssConstants.Block,
            Location = new PointF(0, 0),
            Size = new SizeF(1024, 768),
            LayoutEnvironment = new ImageLayoutEnvironment(),
        };

        var container = new CssBox(root, new HtmlTag("div", false, null), BaseUrl)
        {
            Display = CssConstants.Block,
            Width = "320px",
        };
        styleContainer(container);

        var image = new CssBoxImage(
            container,
            new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "i.png" }),
            BaseUrl)
        {
            Display = CssConstants.Block,
        };
        styleImage(image);

        _ = new CssBox(container, new HtmlTag("div", false, null), BaseUrl)
        {
            Display = CssConstants.Block,
            Height = "10px",
        };

        Prepare(root);

        // CorrectInlineBoxesParent: an inline image beside a block goes into an anonymous block.
        if (image.Display == CssConstants.Inline && image.ParentBox == container)
            image.ParentBox = CssBoxHelper.CreateBlock(container, BaseUrl, null, image);

        root.PerformLayout(root.LayoutEnvironment);
        return (container, image);
    }

    /// <summary>
    /// What <c>DomParser.CorrectImgBoxes</c> does: a <c>display: block</c> image that is not a row
    /// flex item is wrapped in an anonymous block and made inline. An image in the flow with an
    /// <c>auto</c> side margin and a declared width hands both to the wrapper and fills it, if it is an
    /// item of a column or a grid, which take the wrapper for the item, or has a percentage for its
    /// <c>max-width</c> (<see cref="CssBox.GivesWayToItsContainer"/>); one a column flex container will
    /// stretch is given <c>width: 100%</c> of the wrapper.
    /// </summary>
    internal static void WrapBlockLevelImages(CssBox box)
    {
        for (int i = box.Boxes.Count - 1; i >= 0; i--)
        {
            var child = box.Boxes[i];
            if (child is CssBoxImage
                && child.Display == CssConstants.Block
                && !FlexGridItemBlockification.IsRowFlexItem(child))
            {
                bool stretched = FlexGridItemBlockification.IsStretchedColumnFlexItem(child);
                var wrapper = CssBoxHelper.CreateBlock(box, BaseUrl, null, child);
                child.ParentBox = wrapper;
                child.Display = CssConstants.Inline;

                bool isInFlow = child.Float == CssConstants.None
                    && child.Position is not (CssConstants.Absolute or CssConstants.Fixed);
                bool isItem = box.Display is "flex" or "inline-flex" or "grid" or "inline-grid";
                bool percentageLimit = child.MaxWidth.Contains('%');
                bool autoMargin = child.MarginLeft == CssConstants.Auto || child.MarginRight == CssConstants.Auto;
                bool declaredWidth = !string.IsNullOrEmpty(child.Width) && child.Width != CssConstants.Auto;
                if (isInFlow && (isItem || percentageLimit) && autoMargin && declaredWidth)
                {
                    wrapper.Width = child.Width;
                    wrapper.MarginLeft = child.MarginLeft;
                    wrapper.MarginRight = child.MarginRight;
                    wrapper.MaxWidth = child.MaxWidth;
                    wrapper.MinWidth = child.MinWidth;
                    child.Width = "100%";
                    child.MarginLeft = "0";
                    child.MarginRight = "0";
                }
                else if (stretched)
                {
                    child.Width = "100%";
                }
            }
            else
            {
                WrapBlockLevelImages(child);
            }
        }
    }

    /// <summary>
    /// The border box script reads for the image (<c>getBoundingClientRect</c>), as
    /// <c>HtmlContainerInt.CollectLayoutGeometry</c> in Broiler.HTML takes it: the box's own bounds,
    /// unless they are empty, and otherwise the union of its line rectangles.
    /// </summary>
    private static RectangleF ScriptRectangle(CssBox box)
    {
        if (box.Bounds.Width != 0 || box.Bounds.Height != 0)
            return box.Bounds;

        RectangleF union = RectangleF.Empty;
        foreach (var rectangle in box.Rectangles.Values)
            union = union.IsEmpty ? rectangle : RectangleF.Union(union, rectangle);

        return union;
    }

    // Every word 8px wide and 16px tall, a space 4px, and every image a 300×150 bitmap that loads
    // at once.
    private sealed class ImageLayoutEnvironment : ILayoutEnvironment
    {
        private static readonly Broiler.Graphics.Text.ILayoutFont TheFont = new FakeFont();
        public Broiler.Graphics.Text.ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => TheFont;
        public SizeF MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text) => new(8, 16);
        public void MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth) { charFit = text.Length; charFitWidth = 8; }
        public double GetWhitespaceWidth(Broiler.Graphics.Text.ILayoutFont font) => 4;
        public ImageIntrinsics GetImageIntrinsics(object imageHandle) => new(300, 150, true);
        public Broiler.Graphics.Color.BColor ParseColor(string value) => default;
        public void RequestRefresh(bool relayout) { }
        public SizeF ViewportSize => new(1024, 768);
        public PointF RootLocation => PointF.Empty;
        public SizeF ActualSize { get; set; }
        public bool AvoidGeometryAntialias => false;
        public SizeF PageSize => new(1024, 768);
        public int MarginTop => 0;
        public void ReportLayoutError(string message, Exception? exception = null) { }
        public bool AvoidAsyncImagesLoading => true;
        public bool AvoidImagesLateLoading => true;
        public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => new ImageLoader(onComplete);
        public string FormatListMarker(int number, string style) => string.Empty;
    }

    private sealed class ImageLoader(Action<object?, RectangleF, bool> onComplete) : ILayoutImageLoader
    {
        private static readonly object TheImage = new();

        public object? Image { get; private set; }
        public RectangleF Rectangle => RectangleF.Empty;

        public void LoadImage(
            string src, IReadOnlyDictionary<string, string>? attributes, Uri baseUrl)
        {
            Image = TheImage;
            onComplete(TheImage, RectangleF.Empty, false);
        }

        public void Dispose() { }
    }

    private sealed class FakeFont : Broiler.Graphics.Text.ILayoutFont
    {
        public double Size => 16;
        public double Height => 16;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
