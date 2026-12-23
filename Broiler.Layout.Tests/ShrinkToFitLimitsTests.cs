using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The <c>min-width</c> and <c>max-width</c> of a box as wide as its content, as a float is, hold the box that its
/// <c>box-sizing</c> names (CSS Sizing 3 §3.3).
/// </summary>
/// <remarks>
/// <para>
/// They held its content box, whichever it was, and its padding was added to that: under <c>border-box</c>, a float
/// with <c>min-width: 200px</c> and 10px of padding at its sides was 220px wide.
/// </para>
/// <para>
/// The boxes here have that padding, and are in a block 500px wide. All sizes and places are Chromium 159's.
/// </para>
/// </remarks>
public sealed class ShrinkToFitLimitsTests
{
    /// <summary>It is 96px wide on one line, and 48px wide on two.</summary>
    private const string Text = "xxxxxx xxxxx";

    private const string BorderBox = "box-sizing:border-box;";
    private const string Padding = "padding:0 10px;";

    /// <summary>
    /// The box with its padding is as wide as a <c>border-box</c> limit, and never narrower than the padding. It was
    /// as wide as one with a <c>content-box</c> limit, whose sizes are the control here.
    /// </summary>
    [Theory]
    [InlineData("min-width:200px", "200x16", "220x16")]
    [InlineData("min-width:100px", "116x16", "120x16")]
    [InlineData("max-width:100px", "100x32", "116x16")]
    [InlineData("max-width:5px", "20x32", "25x32")]
    [InlineData("min-width:200px;max-width:100px", "200x16", "220x16")]
    [InlineData("min-width:50%", "250x16", "270x16")]
    [InlineData("max-width:20%", "100x32", "116x16")]
    [InlineData("max-width:calc(20% + 10px)", "110x32", "116x16")]
    public void A_Limit_Holds_The_Box_That_Box_Sizing_Names(string limit, string borderBox, string contentBox)
    {
        string[] boxes =
        [
            "float:left",
            "float:right",
            "position:absolute",
            "position:absolute;left:0;right:0;justify-self:start",
            "width:fit-content",
            "width:max-content",
        ];

        foreach (string box in boxes)
        {
            foreach (var (sizing, size) in new[] { ("border-box", borderBox), ("content-box", contentBox) })
            {
                var laidOut = Lay("position:relative;height:100px", $"box-sizing:{sizing};{Padding}{box};{limit}");
                Assert.Equal($"{box}, {sizing}: {size}", $"{box}, {sizing}: {SizeOf(laidOut)}");
            }
        }
    }

    /// <summary>
    /// The same for a fixed box, whose percentages are of the view, 1024px, and for one with <c>min-content</c>, which
    /// is 68px wide without a limit.
    /// </summary>
    [Theory]
    [InlineData("position:fixed;min-width:200px", "200x16")]
    [InlineData("position:fixed;min-width:50%", "512x16")]
    [InlineData("width:min-content;min-width:200px", "200x16")]
    [InlineData("width:min-content;max-width:60px", "60x32")]
    public void So_It_Does_With_Other_Widths_To_Start_From(string box, string size) =>
        Assert.Equal(size, SizeOf(Lay("", BorderBox + Padding + box)));

    /// <summary>
    /// The width decides where a box at the right or in the middle starts, which was 20px or 10px too far left.
    /// </summary>
    [Theory]
    [InlineData("float:right", 300)]
    [InlineData("position:absolute;right:10px", 290)]
    [InlineData("position:absolute;left:10px;right:10px;justify-self:end", 290)]
    [InlineData("position:absolute;left:0;right:0;justify-self:center", 150)]
    [InlineData("position:absolute;left:0;right:0;width:fit-content;margin:0 auto", 150)]
    [InlineData("width:fit-content;margin:0 auto", 150)]
    public void A_Box_Is_Placed_By_The_Width_It_Is_Held_To(string box, double left)
    {
        var laidOut = Lay("position:relative;height:100px", $"{BorderBox}{Padding}min-width:200px;{box}");

        Assert.Equal((left, 200), Place(laidOut.ParentBox!, laidOut));
    }

    /// <summary>
    /// Three floats held to 100px are side by side in 300px. They were 116px wide, and the third was below the others.
    /// </summary>
    [Fact]
    public void Floats_Held_To_A_Third_Of_A_Block_Are_Side_By_Side_In_It()
    {
        var page = new LayoutTestPage("300px");
        string box = $"<div style='float:left;max-width:100px;{BorderBox}{Padding}'>{Text}</div>";
        var block = MarkupBoxes.Add(page.Block, $"<div>{box}{box}{box}</div>");
        page.Layout();

        Assert.Equal(["0,0 100x32", "100,0 100x32", "200,0 100x32"],
            block.Boxes.Select(b => $"{Rounded(b.Location.X)},{Rounded(b.Location.Y)} {SizeOf(b)}"));
    }

    /// <summary>What is in the box has the 180px between its padding. It had 200px.</summary>
    [Theory]
    [InlineData("display:block")]
    [InlineData("display:flex")]
    [InlineData("display:grid")]
    public void What_Is_In_A_Box_Has_The_Room_Between_Its_Padding(string display)
    {
        var box = Lay("", $"float:left;min-width:200px;{BorderBox}{Padding}{display}", "<div style='flex-grow:1'>x</div>");

        Assert.Equal((0, 180), Place(box, box.Boxes[0]));
    }

    /// <summary>
    /// The lines of vertical text go down the page, so the limits of its height hold their length, and those of its
    /// width don't, but how wide they make the box. It was the other way round: <c>min-width: 200px</c> made such a box
    /// 220px tall. The last row is a control, which passes before and after: these boxes are as tall as their longest line
    /// without a limit, too.
    /// </summary>
    /// <remarks>
    /// The block is 400px tall. The text is 96px long, and goes on a second line, 16px further, where it has less room.
    /// </remarks>
    [Theory]
    [InlineData("min-height:200px", "16x200", "16x220")]
    [InlineData("max-height:100px", "32x100", "16x116")]
    [InlineData("min-height:200px;max-height:100px", "16x200", "16x220")]
    [InlineData("min-height:50%", "16x200", "16x220")]
    [InlineData("max-height:25%", "32x100", "16x116")]
    [InlineData("min-width:200px", "200x116", "200x116")]
    [InlineData("max-width:20px", "16x116", "16x116")]
    [InlineData("max-height:max-content", "16x116", "16x116")]
    public void The_Limits_Of_Its_Height_Hold_The_Lines_Of_Vertical_Text(string limit, string borderBox, string contentBox)
    {
        string[] boxes =
        [
            "float:left",
            "position:absolute",
            "position:absolute;left:0;right:0;justify-self:start",
            "height:fit-content",
            "height:max-content",
        ];

        foreach (string box in boxes)
        {
            foreach (var (sizing, size) in new[] { ("border-box", borderBox), ("content-box", contentBox) })
            {
                var laidOut = Lay("position:relative;height:400px",
                    $"writing-mode:vertical-rl;box-sizing:{sizing};padding:10px 0;{box};{limit}");
                Assert.Equal($"{box}, {sizing}: {size}", $"{box}, {sizing}: {SizeOf(laidOut)}");
            }
        }
    }

    /// <summary>
    /// A percentage in the limits of its height is one of the height of the block it is in, here 400px, or 300px where
    /// that has vertical text itself. For a block that fills it, it was one of its width, 500px.
    /// </summary>
    [Theory]
    [InlineData("height:400px", "writing-mode:vertical-rl;max-height:40%", 160)]
    [InlineData("height:300px;writing-mode:vertical-rl", "float:left;max-height:25%", 75)]
    [InlineData("height:300px;writing-mode:vertical-rl", "float:left;min-height:90%", 270)]
    public void A_Percentage_In_Vertical_Text_Is_One_Of_The_Height(string block, string box, double height) =>
        Assert.Equal(height, HeightOf(Lay(block, box, $"{Text} {Text}")), 1);

    /// <summary>Lays out a block with a box in it, both with these declarations, and returns the box.</summary>
    private static CssBox Lay(string block, string box, string content = Text)
    {
        var page = new LayoutTestPage("500px");
        var parent = MarkupBoxes.Add(page.Block, $"<div style='{block}'><div style='{box}'>{content}</div></div>");
        page.Layout();

        return parent.Boxes[0];
    }

    private static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(HeightOf(box))}";

    private static double HeightOf(CssBox box) => box.ActualBottom - box.Location.Y;
}
