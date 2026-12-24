using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An image is on its line as an inline one is, whichever inline-level <c>display</c> it has. <c>inline-block</c>,
/// <c>inline-flex</c> and the like say how a box lays out what is in it, and nothing is in an image (CSS Display 3 §2).
/// </summary>
/// <remarks>
/// <para>
/// It was taken for a container that is laid out on its own. Where its line moved it down, as beside a taller box, it had no
/// width and was at the left of the page. <c>overflow: hidden</c> clipped all of it away, and a relative offset did not move it.
/// So it was for every canvas that had been drawn on, which the host makes an image with <c>display: inline-block</c>.
/// </para>
/// <para>
/// The font is 20px tall, 16px of that above the baseline, and its characters are 10px wide. The places are Chromium 159's, in
/// a font like that, and the same there for each <c>display</c>. Each page is laid out twice, and comes out the same.
/// </para>
/// </remarks>
public sealed class ImageDisplayTests
{
    private static readonly string[] Displays = ["inline", "inline-block", "inline-flex", "inline-grid", "inline-table"];

    /// <summary>A box that is 50px wide, and at 40px taller than its line would be. It stands on the baseline.</summary>
    private const string Tall = "<span style='display:inline-block;width:50px;height:40px'/>";

    /// <summary>
    /// Beside a taller box, the image, 20px by 10px, stands on the baseline with its bottom margin edge, or where its alignment
    /// or an offset has it. The line is as tall as <paramref name="height"/>.
    /// </summary>
    [Theory]
    [InlineData("", "50,30 20x10", 44)]
    [InlineData("border:2px solid;padding:1px", "50,24 26x16", 44)]
    [InlineData("width:0;padding:3px", "50,34 6x6", 44)]
    [InlineData("vertical-align:top", "50,0 20x10", 44)]
    [InlineData("vertical-align:middle", "50,30 20x10", 44)]
    [InlineData("vertical-align:bottom", "50,34 20x10", 44)]
    [InlineData("vertical-align:text-top", "50,24 20x10", 44)]
    [InlineData("vertical-align:text-bottom", "50,34 20x10", 44)]
    [InlineData("vertical-align:sub", "50,35 20x10", 45)]
    [InlineData("vertical-align:super", "50,22.3 20x10", 44)]
    [InlineData("vertical-align:5px", "50,25 20x10", 44)]
    [InlineData("vertical-align:-25%", "50,35 20x10", 45)]
    [InlineData("margin:4px", "54,26 20x10", 44)]
    [InlineData("margin-bottom:-3px", "50,33 20x10", 44)]
    [InlineData("margin:0 0 6px 5px;height:38px", "55,0 76x38", 48)]
    [InlineData("position:relative;left:6px;top:3px", "56,33 20x10", 44)]
    [InlineData("position:relative;right:2px;bottom:4px;vertical-align:middle", "48,26 20x10", 44)]
    public void An_Image_Beside_A_Taller_Box(string style, string place, double height)
    {
        AssertPlaces(Tall + "*", style, (page, image) => (place, height) == (Place(image), page.Block.Size.Height)
            ? null
            : $"is {Place(image)} on a line {page.Block.Size.Height}px tall, not {place} on one of {height}px");
    }

    /// <summary>
    /// First on a line of text it is at the start of that, moved down or not, and the text begins where it ends.
    /// </summary>
    [Theory]
    [InlineData("vertical-align:middle", "0,6 20x10", 20)]
    [InlineData("vertical-align:text-top", "0,0 20x10", 20)]
    [InlineData("vertical-align:-4px", "0,10 20x10", 20)]
    [InlineData("position:relative;left:6px;top:3px", "6,9 20x10", 20)]
    [InlineData("margin:5px", "5,5 20x10", 30)]
    [InlineData("width:20px;height:40px;vertical-align:-4px;margin-bottom:6px", "0,0 20x40", 20)]
    [InlineData("width:20px;height:40px;vertical-align:sub;margin-bottom:6px", "0,0 20x40", 20)]
    public void An_Image_Before_Text(string style, string place, double text)
    {
        AssertPlaces("*xx", style, (page, image) =>
        {
            double left = MarkupBoxes.WordsIn(page.Block).Single(word => word.Text == "xx").Left;
            return (place, text) == (Place(image), left) ? null : $"is {Place(image)} before text at {left}, not {place} before {text}";
        });
    }

    /// <summary>A line that is not at the left takes the image along, once: its word was moved with the line and with the box.</summary>
    [Theory]
    [InlineData("left", "50,0 20x10")]
    [InlineData("center", "165,0 20x10")]
    [InlineData("right", "280,0 20x10")]
    public void An_Image_On_An_Aligned_Line(string align, string place)
    {
        AssertPlaces($"<div style='text-align:{align}'>{Tall}*</div>", "vertical-align:top", (_, image) =>
            place == Place(image) && image.Words[0].Left == image.Bounds.Left ? null : $"is {Place(image)}, drawn at {image.Words[0].Left}, not {place}");
    }

    /// <summary>
    /// A link that is an <c>inline-block</c> stands on the baseline with that of its last line, also where nothing but an image
    /// is on it. That is the bottom margin edge of the image only if it is on the baseline itself. The image is 20px by 30px here.
    /// </summary>
    [Theory]
    [InlineData("", "50,10 20x30", "50,10 20x34", 44)]
    [InlineData("margin-bottom:6px", "50,4 20x30", "50,4 20x40", 44)]
    [InlineData("vertical-align:top", "50,24 20x30", "50,24 20x30", 54)]
    [InlineData("vertical-align:middle", "50,20 20x30", "50,20 20x30", 50)]
    [InlineData("vertical-align:text-top", "50,24 20x30", "50,24 20x30", 54)]
    [InlineData("vertical-align:text-bottom", "50,14 20x30", "50,14 20x30", 44)]
    [InlineData("vertical-align:-4px", "50,14 20x30", "50,14 20x30", 44)]
    public void A_Link_Around_An_Image(string style, string place, string link, double height)
    {
        AssertPlaces($"{Tall}<a style='display:inline-block'>*</a>", "width:20px;height:30px;" + style, (page, image) =>
        {
            var a = MarkupBoxes.Find(page.Block, "a");
            return (place, link, height) == (Place(image), Place(a), page.Block.Size.Height)
                ? null
                : $"is {Place(image)} in a link {Place(a)} on a line {page.Block.Size.Height}px tall, not {place} in {link} on {height}px";
        });
    }

    /// <summary>
    /// Control, which passes before and after: nothing aligns an image that is a block, and a link around it stands on its bottom.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("vertical-align:top")]
    [InlineData("vertical-align:text-top")]
    [InlineData("vertical-align:-4px")]
    public void Control_A_Link_Around_A_Block_Image(string style)
    {
        var page = new LayoutTestPage("300px", scalesFont: true);
        Style(page.Block, "font-size:20px");
        MarkupBoxes.Add(page.Block, $"{Tall}<a style='display:inline-block'><img src='20x30' style='display:block;{style}'/></a>");
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();
            Assert.Equal("50,10 20x30", Place(BorderBoxImageTests.BoxOf(MarkupBoxes.Find(page.Block, "img"))));
            Assert.Equal("50,10 20x30", Place(MarkupBoxes.Find(page.Block, "a")));
            Assert.Equal(44, page.Block.Size.Height);
        }
    }

    /// <summary>
    /// An image among text in a box with columns stays on its line, which is not put into them here. It was taken to the top of
    /// a column, and the box was as tall as a line without the image.
    /// </summary>
    [Theory]
    [InlineData("column-count:2")]
    [InlineData("column-width:100px")]
    public void An_Image_Among_Text_In_Columns(string columns)
    {
        AssertPlaces($"<div style='{columns};column-gap:20px'>xx * xx</div>", "width:20px;height:30px", (page, image) =>
            (Place(image), page.Block.Size.Height) == ("30,0 20x30", 34) ? null : $"is {Place(image)} in a box {page.Block.Size.Height}px tall");
    }

    /// <summary>
    /// An item of a grid or of a flex column is moved by its relative offset. A canvas that had been drawn on was not: the host
    /// wraps it in a block, as every image there, and then makes it an <c>inline-block</c>.
    /// </summary>
    [Theory]
    [InlineData("display:grid", "6,3 20x10")]
    [InlineData("display:grid;justify-items:center", "146,3 20x10")]
    [InlineData("display:flex;flex-direction:column", "6,3 300x150")]
    [InlineData("display:flex", "6,3 20x10")]
    public void A_Canvas_As_An_Item(string container, string place)
    {
        var page = new LayoutTestPage("300px", scalesFont: true);
        MarkupBoxes.Add(page.Block, $"<div style='{container}'>{Canvas("position:relative;left:6px;top:3px")}</div>");
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        var canvas = MarkupBoxes.Find(page.Block, "canvas");

        if (canvas.Display == CssConstants.Inline)
            canvas.Display = CssConstants.InlineBlock;

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();
            Assert.Equal(place, Place(BorderBoxImageTests.BoxOf(canvas)));
        }
    }

    /// <summary>An image is <c>inline</c> however it is given one of these, and any other <c>display</c> is as it is given.</summary>
    [Theory]
    [InlineData("inline-block", "inline")]
    [InlineData("inline-flex", "inline")]
    [InlineData("inline-grid", "inline")]
    [InlineData("inline-table", "inline")]
    [InlineData("inline flow-root", "inline")]
    [InlineData("inline", "inline")]
    [InlineData("block", "block")]
    [InlineData("none", "none")]
    public void An_Image_Is_Inline_With_Any_Inline_Level_Display(string display, string expected)
    {
        var image = MarkupBoxes.Add(new LayoutTestPage("300px").Block, $"<img src='20x10' style='display:{display}'/>");
        Assert.Equal(expected, image.Display);

        image.Display = CssConstants.InlineBlock;
        Assert.Equal(CssConstants.Inline, image.Display);
    }

    /// <summary>
    /// Lays <paramref name="markup"/> out with an image in the place of the <c>*</c>, and with a canvas that was drawn on, with
    /// each inline-level <c>display</c>, and fails with what <paramref name="check"/> has to say of any of them.
    /// </summary>
    private static void AssertPlaces(string markup, string style, Func<LayoutTestPage, CssBox, string?> check)
    {
        foreach (string display in Displays)
        {
            foreach (string image in (string[])[$"<img src='20x10' style='display:{display};{style}'/>", Canvas($"display:{display};{style}")])
            {
                var page = new LayoutTestPage("300px", scalesFont: true);
                Style(page.Block, "font-size:20px");
                MarkupBoxes.Add(page.Block, markup.Replace("*", image));
                var box = MarkupBoxes.InDocumentOrder(page.Block).OfType<CssBoxImage>().Single();

                for (int layout = 1; layout <= 2; layout++)
                {
                    page.Layout();

                    if (check(page, box) is { } wrong)
                        Assert.Fail($"{image}, layout {layout}: {wrong}");
                }
            }
        }
    }

    /// <summary>A canvas of 20px by 10px that was drawn on.</summary>
    private static string Canvas(string style) =>
        $"<canvas width='20' height='10' data-broiler-canvas-bitmap='20x10' style='{style}'/>";

    private static string Place(CssBox box) => Place(box.Bounds);

    private static string Place(RectangleF box) => $"{Rounded(box.X)},{Rounded(box.Y)} {Rounded(box.Width)}x{Rounded(box.Height)}";
}
