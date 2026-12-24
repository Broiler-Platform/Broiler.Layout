using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The box of an image is where its rectangle on the line is, and as large, whatever inline-level <c>display</c> the image
/// has. Script is told where the box is, and <c>overflow: hidden</c> and transforms are painted by it.
/// </summary>
/// <remarks>
/// <para>
/// <c>inline-block</c> and the like say how a box lays its content out, and an image has none (CSS Display 3 §2): it is on
/// its line like any other. Vertical alignment took it for a box that the flow has given a place and a size, but the flow
/// puts only the word of an image on the line. An image that the alignment moved had a box with a top and a height, 0px wide
/// at the left edge of the page, and one that it left where it was had none.
/// </para>
/// <para>
/// In the pages <c>*</c> is the image, 40 × 20px by nature. A character is 8px wide, and a line 16px tall with its baseline
/// 12.8px down, or 34.8px down one of 60px. Each page is laid out twice, and comes out the same. The places are Chromium
/// 159's with such a font, but for the fractions of a pixel that it rounds the baseline by.
/// </para>
/// </remarks>
public sealed class InlineBlockImageBoxTests
{
    /// <summary>What a page can give an image. An <c>&lt;object&gt;</c> with a picture is an <c>inline-block</c> without a style, too.</summary>
    private static readonly string[] Displays = [CssConstants.Inline, CssConstants.InlineBlock, "inline-flex", "inline-grid", CssConstants.InlineTable];

    /// <summary>
    /// The alignment moves an image that is not as tall as the baseline is far down its line, and leaves a taller one at the
    /// top of the line, where the flow has put it. It leaves the last one as well, which is on the baseline from the flow.
    /// </summary>
    [Theory]
    [InlineData("", "width:20px;vertical-align:top", "0,0,20,10")]
    [InlineData("", "width:25px;vertical-align:top", "0,0,25,12.5")]
    [InlineData("", "width:26px;vertical-align:top", "0,0,26,13")]
    [InlineData("line-height:60px", "width:20px", "0,24.8,20,10")]
    [InlineData("line-height:60px", "width:69px", "0,0.3,69,34.5")]
    [InlineData("line-height:60px", "width:70px", "0,0,70,35")]
    [InlineData("", "width:20px", "0,2.8,20,10")]
    public void The_Box_Is_As_Wide_As_The_Image_However_Tall_The_Line_Is(string block, string image, string expected) =>
        AssertBox(expected, $"<div style='{block}'>*</div>", image);

    /// <summary>It is, however the image is aligned. Half an x-height, by which <c>middle</c> raises it, is 4px here.</summary>
    [Theory]
    [InlineData("top", 0)]
    [InlineData("bottom", 50)]
    [InlineData("middle", 25.8)]
    [InlineData("text-top", 22)]
    [InlineData("text-bottom", 28)]
    [InlineData("5px", 19.8)]
    [InlineData("-5px", 29.8)]
    public void So_It_Is_However_The_Image_Is_Aligned(string align, double top) =>
        AssertBox($"24,{Rounded(top)},20,10", "<div style='line-height:60px'>aa *</div>", $"width:20px;vertical-align:{align}");

    /// <summary>It is where the image is on its line, and goes along with the line, and with what that is in.</summary>
    [Theory]
    [InlineData("<div style='line-height:60px;text-align:center'>*</div>", "90,24.8,20,10")]
    [InlineData("<div style='line-height:60px;text-align:right'>* a</div>", "164,24.8,20,10")]
    [InlineData("<div style='line-height:60px;direction:rtl'>*</div>", "180,24.8,20,10")]
    [InlineData("<div style='line-height:60px;text-indent:30px'>*</div>", "30,24.8,20,10")]
    [InlineData("<div style='line-height:60px;width:50px'>aaaa *</div>", "0,84.8,20,10")]
    [InlineData("<div style='line-height:60px'>aa <a>b *</a></div>", "40,24.8,20,10")]
    [InlineData("<div style='line-height:60px'><div style='float:left;width:30px;height:9px'></div>*</div>", "30,24.8,20,10")]
    [InlineData("<div style='line-height:60px;float:right'>*</div>", "180,24.8,20,10")]
    [InlineData("<div style='line-height:60px;position:absolute;left:30px;top:40px'>*</div>", "30,64.8,20,10")]
    [InlineData("<div style='line-height:60px;position:relative;left:30px;top:40px'>*</div>", "30,64.8,20,10")]
    [InlineData("<div style='line-height:60px;margin-top:40px'>*</div>", "0,64.8,20,10")]
    [InlineData("<div>aa <u style='display:inline-block;line-height:60px'>*</u></div>", "24,24.8,20,10")]
    public void The_Box_Is_Where_The_Image_Is(string page, string expected) =>
        AssertBox(expected, page, "width:20px");

    /// <summary>The padding and borders are in the box, and the margins outside.</summary>
    [Fact]
    public void The_Box_Has_The_Padding_And_Borders_In_It() =>
        AssertBox("28,3,36,24", "<div style='line-height:60px'>aa *</div>",
            "width:20px;vertical-align:top;margin:3px 6px 2px 4px;padding:1px 2px 3px 4px;border:5px solid");

    /// <summary>Vertical text is laid out on its side, and there it was the height that the box had none of.</summary>
    [Fact]
    public void The_Box_Is_As_Tall_As_The_Image_In_Vertical_Text() =>
        AssertBox("180,0,20,10", "<div style='writing-mode:vertical-rl;line-height:60px;width:200px;height:100px'>*</div>",
            "width:20px;height:10px;vertical-align:top");

    /// <summary>
    /// The box stayed where the layout before had moved it, and counted for what is in the cell in the next one: the cell had
    /// less room left to align its content in, and the text and the image in it went up.
    /// </summary>
    [Fact]
    public void A_Cell_Aligns_Its_Content_As_Before_In_The_Next_Layout()
    {
        foreach (string display in Displays)
        {
            string content = $"aa <img src='40x20' style='width:20px;display:{display}'/>";
            string table = TableTestPage.TableOf("", TableTestPage.Row(TableTestPage.Cell("height:100px;vertical-align:bottom", content)));

            for (int layouts = 1; layouts <= 3; layouts++)
            {
                var page = new TableTestPage(table, layouts);
                var tops = MarkupBoxes.WordsIn(page.Cells[0]).Select(word => Rounded(word.Top - page.Table.Location.Y));

                Assert.Equal((display, layouts, "84 86.8"), (display, layouts, string.Join(' ', tops)));
            }
        }
    }

    /// <summary>
    /// Fails unless an image with the declarations of <paramref name="style"/> and any inline-level <c>display</c> has the box
    /// <paramref name="expected"/>, as <c>left,top,width,height</c>, on the <paramref name="page"/>, and is there on its line,
    /// in the first layout and in the second.
    /// </summary>
    private static void AssertBox(string expected, string page, string style)
    {
        foreach (string display in Displays)
        {
            var test = new LayoutTestPage("200px");
            MarkupBoxes.Add(test.Block, page.Replace("*", $"<img src='40x20' style='display:{display};{style}'/>"));
            var image = MarkupBoxes.Find(test.Block, "img");

            for (int layout = 1; layout <= 2; layout++)
            {
                test.Layout();

                var box = image.Bounds;
                Assert.Equal((display, layout, expected), (display, layout,
                    $"{Rounded(box.X)},{Rounded(box.Y)},{Rounded(box.Width)},{Rounded(box.Height)}"));
                Assert.Equal((display, layout, box), (display, layout, Assert.Single(image.Rectangles).Value));
            }
        }
    }
}
