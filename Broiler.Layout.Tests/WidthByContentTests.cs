using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An inline-block, an inline flex or grid container, and an item of a flex column that does not stretch it, is as wide as its
/// content where its <c>width</c> is <c>max-content</c>, <c>min-content</c> or <c>fit-content</c>, or a limit of that is
/// (CSS Sizing 3 §5.1), also around images and other blocks, and in a box that is measured itself.
/// </summary>
/// <remarks>
/// <see cref="InlineBlockContentSizeTests"/> has their padding, their limits and their heights, and
/// <see cref="WidthLimitsByContentTests"/> has blocks and floats. The text here is 56px wide on one line, and 32px by its
/// longest word. An image and a canvas are 40px wide, and nothing in them wraps. All sizes and places are Chromium 159's.
/// </remarks>
public sealed class WidthByContentTests
{
    private const string Text = "aaaa aa";

    private const string Image = "<img src='40x20'/>";

    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>The style of a container, and what makes the box in it be laid out as an inline-block is.</summary>
    private static readonly (string Container, string Box)[] Places =
    [
        ("", "display:inline-block"),
        ("", "display:inline-flex"),
        ("", "display:inline-flex;flex-direction:column"),
        ("", "display:inline-grid"),
        (Column + "align-items:flex-start", ""),
        (Column + "align-items:flex-start", "display:flex"),
        (Column + "align-items:flex-start", "display:grid"),
        (Column + "align-items:flex-start", Column.TrimEnd(';')),
        (Column + "align-items:center", ""),
        (Column + "align-items:flex-end", ""),
        (Column, "align-self:flex-start"),
        (Column, "margin-left:auto"),
        ("display:inline-flex;flex-direction:column;align-items:flex-start;width:100%", ""),
    ];

    /// <summary>
    /// Around an image or a canvas, the three are one: 40px, whatever room there is. Around a block, it is the block's own width.
    /// The padding goes on top of that, whichever box <c>box-sizing</c> names.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("300px", "width:fit-content", 40)]
    [InlineData("20px", "width:fit-content", 40)]
    [InlineData("300px", "width:max-content", 40)]
    [InlineData("300px", "width:min-content", 40)]
    [InlineData("300px", "width:fit-content;padding:0 10px", 60)]
    [InlineData("300px", "max-width:max-content", 40)]
    [InlineData("300px", "width:10px;min-width:max-content", 40)]
    [InlineData("300px", "width:10px;min-width:min-content;padding:0 10px", 60)]
    public void A_Box_Is_As_Wide_As_The_Image_Or_The_Block_In_It(string room, string style, double width)
    {
        string[] contents =
        [
            Image,
            $"<div>{Image}</div>",
            "<img src='40x20' style='display:block;margin:0 auto'/>",
            "<canvas width='40' height='20'></canvas>",
            "<div style='width:40px;height:20px'></div>",
            "<div style='width:34px;height:20px;padding:0 3px'></div>",
            "<div style='width:max-content'>aaaaa</div>",
        ];

        foreach (var (container, box) in Places)
        {
            foreach (string sizing in (string[])["content-box", "border-box"])
            {
                foreach (string content in contents)
                {
                    var laidOut = Lay(room, container, $"{box};box-sizing:{sizing};{style}", content);
                    Assert.Equal((container, box, sizing, content, width), (container, box, sizing, content, Width(laidOut)));
                }
            }
        }
    }

    /// <summary>Text and an image beside it are on one line in <c>max-content</c>, and each wraps in <c>min-content</c>.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("300px", "width:fit-content", 104)]
    [InlineData("80px", "width:fit-content", 80)]
    [InlineData("300px", "width:min-content", 40)]
    [InlineData("300px", "width:10px;min-width:max-content", 104)]
    public void Text_And_An_Image_Add_Up(string room, string style, double width)
    {
        foreach (string box in (string[])["display:inline-block", "display:inline-grid"])
            Assert.Equal((box, width), (box, Width(Lay(room, "", $"{box};{style}", $"<div>{Text} {Image}</div>"))));

        Assert.Equal(width, Width(Lay(room, Column + "align-items:flex-start", style, $"{Text} {Image}")));
    }

    /// <summary>
    /// It has the whole line for its room, and not what the text before it leaves of that. So it is on the next line where it
    /// does not fit beside the text.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("110px", 40, 0)]
    [InlineData("90px", 0, 16)]
    [InlineData("50px", 0, 16)]
    public void It_Goes_To_The_Next_Line_Where_It_Does_Not_Fit(string room, double left, double top)
    {
        var line = Lay(room, "", "", $"bbbb <span style='display:inline-block;width:fit-content'>{Text}</span>");
        var box = MarkupBoxes.Find(line, "span");

        Assert.Equal((left, top), (Place(line, box).Left, Math.Round(box.Location.Y - line.Location.Y, 1)));
        Assert.Equal(room == "50px" ? 50 : 56, Width(box));
    }

    /// <summary>A box around one is as wide as that makes it: 56px, or 32px where it can wrap and there is no room.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("300px", "width:max-content", 56)]
    [InlineData("40px", "width:max-content", 56)]
    [InlineData("300px", "width:min-content", 32)]
    [InlineData("300px", "width:fit-content", 56)]
    [InlineData("40px", "width:fit-content", 40)]
    [InlineData("20px", "width:fit-content", 32)]
    public void A_Box_Around_One_Goes_By_Its_Width(string room, string style, double width)
    {
        foreach (string outer in (string[])["display:inline-block", "float:left", "width:fit-content", "display:inline-flex", "display:inline-grid"])
        {
            foreach (string inner in (string[])["display:inline-block", "display:inline-flex", "display:inline-grid"])
            {
                var around = Lay(room, "", outer, $"<div><div style='{inner};{style}'>{Text}</div></div>");
                Assert.Equal((outer, inner, width, width), (outer, inner, Width(around), Width(around.Boxes[0].Boxes[0])));
            }
        }
    }

    /// <summary>A box in a container in a block <paramref name="room"/> wide. A second layout has to leave it as it is.</summary>
    private static CssBox Lay(string room, string container, string style, string content)
    {
        var page = new LayoutTestPage(room);
        var box = MarkupBoxes.Add(page.Block, $"<div style='{container}'><div style='{style}'>{content}</div></div>").Boxes[0];
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        page.Layout();
        string boxes = Boxes([.. MarkupBoxes.InDocumentOrder(page.Block)]);

        page.Layout();
        Assert.Equal(boxes, Boxes([.. MarkupBoxes.InDocumentOrder(page.Block)]));
        return box;
    }

    private static double Width(CssBox box) => Math.Round(box.Size.Width, 1);
}
