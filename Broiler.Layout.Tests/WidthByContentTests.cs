using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An inline-block, an inline flex or grid container, and an item of a flex column that does not stretch it, is as wide as its
/// content where its <c>width</c> is <c>max-content</c>, <c>min-content</c> or <c>fit-content</c>, or a limit of that is
/// (CSS Sizing 3 §5.1).
/// </summary>
/// <remarks>
/// <para>
/// Layout sizes them all where it puts a box on a line (<c>CssLayoutEngine.FlowInlineBlock</c>), and that read each of these as
/// a length, which came to 0. <see cref="WidthLimitsByContentTests"/> has blocks, floats, and the limits in full.
/// </para>
/// <para>
/// The text here is 56px wide on one line, 32px by its longest word, and 16px high. An image and a canvas are 40px wide, and
/// nothing in them wraps. All sizes and places are Chromium 159's.
/// </para>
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
        (Column + "align-items:center", ""),
        (Column + "align-items:flex-end", ""),
        (Column, "align-self:flex-start"),
        (Column, "margin-left:auto"),
        ("display:inline-flex;flex-direction:column;align-items:flex-start;width:100%", ""),
    ];

    /// <summary>
    /// <c>fit-content</c> takes the room there is between the two others, with the margins and the padding of the box in it.
    /// The padding and the borders go on top of the content, whichever box <c>box-sizing</c> names.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("300px", "width:fit-content", "56x16")]
    [InlineData("40px", "width:fit-content", "40x32")]
    [InlineData("20px", "width:fit-content", "32x32")]
    [InlineData("300px", "width:max-content", "56x16")]
    [InlineData("40px", "width:max-content", "56x16")]
    [InlineData("300px", "width:min-content", "32x32")]
    [InlineData("300px", "width:fit-content;padding:0 10px", "76x16")]
    [InlineData("70px", "width:fit-content;padding:0 10px", "70x32")]
    [InlineData("70px", "width:fit-content;border:3px solid;margin-right:12px", "58x38")]
    [InlineData("300px", "max-width:max-content", "56x16")]
    [InlineData("300px", "max-width:min-content", "32x32")]
    [InlineData("300px", "width:200px;max-width:max-content", "56x16")]
    [InlineData("40px", "width:200px;max-width:fit-content", "40x32")]
    [InlineData("300px", "width:20px;min-width:max-content", "56x16")]
    [InlineData("300px", "width:20px;min-width:min-content", "32x32")]
    [InlineData("300px", "width:20px;min-width:max-content;padding:0 10px", "76x16")]
    [InlineData("300px", "width:max-content;max-width:45px", "45x32")]
    [InlineData("300px", "width:min-content;min-width:50%", "150x16")]
    public void A_Box_Is_As_Wide_As_Its_Text(string room, string style, string size)
    {
        // A length and a percentage are those of the box that box-sizing names, which the rows with padding leave out.
        foreach (var (container, box) in Places)
        {
            foreach (string sizing in (string[])["content-box", "border-box"])
            {
                foreach (string content in (string[])[Text, $"<div>{Text}</div>"])
                {
                    var laidOut = Lay(room, container, $"{box};box-sizing:{sizing};{style}", content);
                    string size1 = $"{Rounded(laidOut.Size.Width)}x{Rounded(laidOut.ActualBottom - laidOut.Location.Y)}";
                    Assert.Equal($"{container}, {box}, {sizing}, {content}: {size}", $"{container}, {box}, {sizing}, {content}: {size1}");
                }
            }
        }
    }

    /// <summary>
    /// Around an image or a canvas, the three are one: 40px, whatever room there is. Around a block, it is the block's own width.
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
    public void So_Is_One_Around_An_Image_Or_A_Block(string room, string style, double width)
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

    /// <summary>What comes next on the line starts where the box ends, and a column aligns the box by its width.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:fit-content", 56)]
    [InlineData("width:min-content", 32)]
    [InlineData("width:20px;min-width:max-content", 56)]
    public void The_Boxes_Are_Placed_By_Their_Width(string style, double width)
    {
        var line = Lay("300px", "", "", $"<span style='display:inline-block;{style}'>{Text}</span><span style='display:inline-block'>b</span>");
        Assert.Equal((width, 8), Place(line, line.Boxes[1]));

        foreach (var (align, share) in new[] { ("flex-start", 0.0), ("center", 0.5), ("flex-end", 1.0) })
        {
            var item = Lay("300px", $"{Column}align-items:{align}", style, Text);
            Assert.Equal((align, (300 - width) * share, width), (align, Place(item.ParentBox!, item).Left, Width(item)));
        }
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
