using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An inline-block with <c>max-content</c>, <c>min-content</c> or <c>fit-content</c> for its <c>width</c> or its
/// <c>height</c> is as large as its content (CSS Sizing 3 §5.1), and so is an item of a flex column, which is laid out as an
/// inline-block is first.
/// </summary>
/// <remarks>
/// <para>
/// The keyword was read as a length, and came to 0, so that such a box was as wide, or as tall, as its padding and borders.
/// In vertical text, the <c>width</c> takes the way that a <c>height</c> does otherwise.
/// </para>
/// <para>
/// All sizes and places are Chromium 159's. A character is 8px wide, and a line 16px tall. The rows with a minimum that is
/// larger than the content are controls, which pass before and after.
/// </para>
/// </remarks>
public sealed class InlineBlockContentSizeTests
{
    private const string Column = "display:flex;flex-direction:column;";

    private const string Vertical = "writing-mode:vertical-rl;";

    /// <summary>
    /// Two boxes on a line, 50px and 40px wide, with a space of 8px between them: 98px wide at the most, and 50px at the least.
    /// </summary>
    private const string TwoBoxes =
        "<div><i style='display:inline-block;width:50px;height:10px'></i> <i style='display:inline-block;width:40px;height:10px'></i></div>";

    /// <summary>It is 144px long on one line, and 40px by its longest word.</summary>
    private const string Text = "some words of text";

    private static readonly string[] Keywords = ["max-content", "min-content", "fit-content"];

    /// <summary>The style of a container, and what makes the box in it be laid out as an inline-block is.</summary>
    public static TheoryData<string, string> Places => new()
    {
        { "", "display:inline-block" },
        { "", "display:inline-flex" },
        { "", "display:inline-flex;flex-direction:column" },
        { "", "display:inline-grid" },
        { Column, "" },
        { Column, "display:flex" },
        { Column, "display:grid" },
        { Column, "align-self:flex-start" },
        { Column, "margin:0 auto" },
        { Column + "align-items:flex-start", "" },
        { Column + "align-items:center", "" },
        { Column + "align-items:flex-end", "" },
        { "display:inline-flex;flex-direction:column;width:100%", "" },
    };

    /// <summary>
    /// The widths are those in 400px, in 80px and in 30px of room. <c>fit-content</c> takes no more than that, down to the
    /// least width of the content.
    /// </summary>
    [Theory]
    [MemberData(nameof(Places))]
    public void The_Width_Goes_By_The_Content(string container, string box)
    {
        AssertWidths("98 98 98", container, box, "width:max-content");
        AssertWidths("50 50 50", container, box, "width:min-content");
        AssertWidths("98 80 50", container, box, "width:fit-content");
    }

    /// <summary>
    /// It is the content box that is as wide as the content, whichever box <c>box-sizing</c> names, so the padding and the
    /// borders go around that, and into the room that <c>fit-content</c> takes.
    /// </summary>
    [Theory]
    [MemberData(nameof(Places))]
    public void Its_Padding_And_Borders_Go_Around_That(string container, string box)
    {
        foreach (string sizing in (string[])["content-box", "border-box"])
        {
            string style = $"box-sizing:{sizing};{box}";

            AssertWidths("118 118 118", container, style, "width:max-content;padding:0 10px");
            AssertWidths("60 60 60", container, style, "width:min-content;border:5px solid");
            AssertWidths("118 80 70", container, style, "width:fit-content;padding:0 10px");
            AssertWidths("108 80 60", container, style, "width:fit-content;border:5px solid");
            AssertWidths("128 80 80", container, style, "width:fit-content;padding:0 10px;border:5px solid");
            AssertWidths("138 80 53", container, style, "width:fit-content;padding:0 5%");
        }
    }

    /// <summary>
    /// The limits hold the box that <c>box-sizing</c> names, unless they go by the content themselves. The box has 10px of
    /// padding at its sides, and 400px of room.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", 220, 200)]
    [InlineData("min-width:50%", 220, 200)]
    [InlineData("max-width:30px", 50, 30)]
    [InlineData("max-width:10%", 60, 40)]
    [InlineData("max-width:10px", 30, 20)]
    [InlineData("min-width:120px;max-width:60px", 140, 120)]
    [InlineData("min-width:max-content", 118, 118)]
    [InlineData("max-width:min-content", 70, 70)]
    public void Its_Limits_Hold_It(string limits, double contentBox, double borderBox)
    {
        foreach (var (container, box) in Places.Select(place => place.Data))
        {
            foreach (string keyword in Keywords)
            {
                string style = $"width:{keyword};padding:0 10px;{limits}";

                AssertWidths($"{contentBox}", container, box, style, "400px");
                AssertWidths($"{borderBox}", container, box, style + ";box-sizing:border-box", "400px");
            }
        }
    }

    /// <summary>Laid out again where there is more or less room, it has the width that it would have had there from the start.</summary>
    [Theory]
    [InlineData("", "display:inline-block")]
    [InlineData(Column, "")]
    public void The_Next_Layout_Goes_By_The_Room_There_Is_Then(string container, string box)
    {
        var page = new LayoutTestPage("400px");
        var laidOut = MarkupBoxes.Add(Styled(page.Block, container), $"<div style='{box};width:fit-content;padding:0 10px'>{TwoBoxes}</div>");

        foreach (var (room, width) in new[] { ("400px", 118), ("80px", 80), ("30px", 70), ("400px", 118) })
        {
            page.Block.Width = room;
            page.Layout();

            Assert.Equal((room, width), (room, Math.Round(laidOut.Size.Width, 1)));
        }
    }

    /// <summary>What comes after an inline-block on its line starts where that ends. It started where the box did.</summary>
    [Theory]
    [InlineData("width:max-content", 98)]
    [InlineData("width:min-content", 50)]
    [InlineData("width:fit-content;padding:0 10px;border:5px solid", 128)]
    [InlineData("width:max-content;max-width:60px", 60)]
    public void What_Comes_After_It_Starts_Where_It_Ends(string style, double left)
    {
        var page = new LayoutTestPage("400px");
        MarkupBoxes.Add(page.Block, $"<div style='display:inline-block;{style}'>{TwoBoxes}</div>");
        var next = Styled(page.Block, "display:inline-block;width:20px;height:10px");
        page.Layout();

        Assert.Equal((left, 20), Place(page.Block, next));
    }

    /// <summary>A column places it by its width. It was in the middle, or at the end, as if it was 0px wide.</summary>
    [Theory]
    [InlineData(Column + "align-items:center", "width:max-content", 151, 98)]
    [InlineData(Column + "align-items:flex-end", "width:min-content", 350, 50)]
    [InlineData(Column, "width:fit-content;margin:0 auto", 151, 98)]
    [InlineData(Column, "width:fit-content;margin:0 0 0 auto;padding:0 10px", 282, 118)]
    [InlineData(Column, "width:max-content;align-self:flex-end;min-width:200px", 200, 200)]
    [InlineData(Column, "width:fit-content", 0, 98)]
    public void A_Column_Places_It_By_Its_Width(string container, string style, double left, double width)
    {
        var box = Lay("400px", container, style, TwoBoxes);

        Assert.Equal((left, width), Place(box.ParentBox!, box));
    }

    /// <summary>
    /// Its height goes by the content as well, which the padding and borders go around, and is held to its limits. The content
    /// is 30px tall. The sizes are those of an inline-block, and of an item of a column that does not lay it out again to
    /// stretch it: one that is not stretched, or is as wide as the column already.
    /// </summary>
    [Theory]
    [InlineData("", "50x30", "50x30")]
    [InlineData("padding:10px", "70x50", "70x50")]
    [InlineData("border:5px solid", "60x40", "60x40")]
    [InlineData("padding:10px;min-height:100px", "70x120", "70x100")]
    [InlineData("padding:10px;max-height:15px", "70x35", "70x20")]
    [InlineData("padding:10px;min-height:60px;max-height:15px", "70x80", "70x60")]
    [InlineData("padding:10px;max-height:max-content", "70x50", "70x50")]
    [InlineData("width:max-content;padding:10px", "70x50", "70x50")]
    public void Its_Height_Goes_By_The_Content(string style, string contentBox, string borderBox)
    {
        (string Container, string Box)[] places =
        [
            ("", "display:inline-block"),
            (Column + "align-items:flex-start", ""),
            (Column, "margin:0 auto"),
            ("display:inline-flex;flex-direction:column", ""),
        ];

        foreach (var (container, box) in places)
        {
            foreach (string keyword in Keywords)
            {
                foreach (var (sizing, size) in new[] { ("content-box", contentBox), ("border-box", borderBox) })
                {
                    string all = $"height:{keyword};box-sizing:{sizing};{box};{style}";
                    var laidOut = Lay("400px", container, all, "<div style='width:50px;height:30px'></div>");
                    Assert.Equal($"{container} > {all}: {size}", $"{container} > {all}: {SizeOf(laidOut)}");
                }
            }
        }
    }

    /// <summary>
    /// Vertical text is as wide as its lines are together, whichever of the three its <c>width</c> is: 16px on one line of 144px,
    /// and 32px on two where it may only be 100px high. The text is vertical in the box alone, or in its container as well.
    /// </summary>
    [Theory]
    [InlineData("", "16x144", "16x144")]
    [InlineData("height:100px", "32x100", "32x100")]
    [InlineData("padding:0 10px", "36x144", "36x144")]
    [InlineData("padding:0 10px;border:5px solid", "46x154", "46x154")]
    [InlineData("min-width:50px;padding:0 10px", "70x144", "50x144")]
    [InlineData("max-width:10px;padding:0 10px", "30x144", "20x144")]
    [InlineData("min-width:50px;max-width:10px", "50x144", "50x144")]
    public void So_Does_The_Width_Of_Vertical_Text(string style, string contentBox, string borderBox)
    {
        (string Container, string Box)[] places =
        [
            ("", Vertical + "display:inline-block"),
            (Column, Vertical),
            (Column + "align-items:center", Vertical),
            (Vertical, "display:inline-block"),
            (Vertical + Column + "align-items:flex-start", ""),
            (Vertical + Column + "align-items:center", ""),
        ];

        foreach (var (container, box) in places)
        {
            foreach (string keyword in Keywords)
            {
                foreach (var (sizing, size) in new[] { ("content-box", contentBox), ("border-box", borderBox) })
                {
                    string all = $"width:{keyword};box-sizing:{sizing};{box};{style}";
                    Assert.Equal($"{container} > {all}: {size}", $"{container} > {all}: {SizeOf(Lay("400px", container, all, Text))}");
                }
            }
        }
    }

    /// <summary>
    /// What comes after vertical text on its line starts where that ends, and a column places it by its width, too.
    /// </summary>
    [Fact]
    public void Vertical_Text_Is_Placed_By_Its_Width()
    {
        foreach (string keyword in Keywords)
        {
            var page = new LayoutTestPage("400px");
            MarkupBoxes.Add(page.Block, $"<div style='{Vertical}display:inline-block;width:{keyword}'>{Text}</div>");
            var next = Styled(page.Block, "display:inline-block;width:20px;height:10px");
            page.Layout();

            Assert.Equal((keyword, (16, 20)), (keyword, Place(page.Block, next)));

            var item = Lay("400px", Column + "align-items:flex-end", $"{Vertical}width:{keyword}", Text);
            Assert.Equal((keyword, (384, 16)), (keyword, Place(item.ParentBox!, item)));
        }
    }

    /// <summary>
    /// Fails unless a box around <see cref="TwoBoxes"/> has the <paramref name="widths"/>, one for each of
    /// <paramref name="rooms"/> or for 400px, 80px and 30px.
    /// </summary>
    private static void AssertWidths(string widths, string container, string box, string style, params string[] rooms)
    {
        if (rooms.Length == 0)
            rooms = ["400px", "80px", "30px"];

        var laidOut = rooms.Select(room => Rounded(Lay(room, container, $"{style};{box}", TwoBoxes).Size.Width));
        Assert.Equal($"{container} > {box};{style}: {widths}", $"{container} > {box};{style}: {string.Join(" ", laidOut)}");
    }

    /// <summary>Lays out a box around <paramref name="content"/>, in a container in a block that is <paramref name="room"/> wide.</summary>
    private static CssBox Lay(string room, string container, string style, string content)
    {
        var page = new LayoutTestPage(room);
        var box = MarkupBoxes.Add(Styled(page.Block, container), $"<div style='{style}'>{content}</div>");
        page.Layout();
        return box;
    }

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";
}
