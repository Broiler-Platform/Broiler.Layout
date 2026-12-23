using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An image with a percentage for its <c>width</c> or its <c>max-width</c> can be as narrow as the box around it makes it. In
/// the least width of that box, it makes a line that does not wrap longer by its <c>min-width</c> alone (CSS Sizing 3 §5.2.2).
/// </summary>
/// <remarks>
/// <para>
/// Since such a line counts whole, the image did, too: in a flex row of 180px, an item holding "aaaa aaaa aa", which is 96px
/// wide, and an image of 60px with <c>max-width: 100%</c> was 156px wide, and "side" ran out of the row, where browsers make
/// the item 148px wide.
/// </para>
/// <para>
/// By itself, an image still counts with the width it has, as it does where the line wraps, and browsers count it for nothing
/// there as well. So the text is the longer of the two here.
/// </para>
/// <para>
/// All widths are Chromium 159's for the same markup, in a font of the same metrics: a character is 8px wide.
/// </para>
/// </remarks>
public sealed class ImageOnUnbrokenLineTests
{
    private const string Text = "aaaa aaaa aa";

    /// <summary>The least and the greatest width of a box around the text and the image.</summary>
    [Theory]
    [InlineData("max-width:100%", 96, 156)]
    [InlineData("max-width:50%", 96, 156)]
    [InlineData("max-width:calc(100% - 10px)", 96, 156)]
    [InlineData("max-width:100%;width:40px", 96, 136)]
    [InlineData("width:100%;max-width:50px", 96, 146)]
    [InlineData("max-width:100%;min-width:30px", 126, 156)]
    [InlineData("max-width:100%;min-width:calc(50% + 20px)", 116, 156)]
    [InlineData("max-width:100%;padding:0 4px", 104, 164)]
    [InlineData("max-width:100%;margin:0 5px", 106, 166)]
    [InlineData("max-width:100%;border:1px solid;padding:0 4px;box-sizing:border-box;min-width:30px", 126, 166)]
    [InlineData("max-width:100%;display:inline-block;padding:0 4px;margin-left:5px", 109, 169)]
    // Controls: any other image is as wide as it is.
    [InlineData("", 156, 156)]
    [InlineData("min-width:50%", 156, 156)]
    [InlineData("max-width:50px", 146, 146)]
    [InlineData("width:50px", 146, 146)]
    [InlineData("max-width:stretch", 156, 156)]
    public void It_Adds_Its_Minimum_To_The_Least_Width(string image, int least, int greatest) =>
        AssertWidths(least, greatest, Text + "{0}", image);

    /// <summary>So it does wherever it is on the line, in an inline box, too, which adds its own padding.</summary>
    [Theory]
    [InlineData("{0}aaaa aaaa aa", 96, 156)]
    [InlineData("aaaa aaaa aa {0} aa", 128, 188)]
    [InlineData("aaaa aaaa aa<b style='padding:0 4px'>{0}</b>", 104, 164)]
    [InlineData("{0}aaaa aaaa aa{0}", 96, 216)]
    [InlineData("aaaaa{0}aaaaa", 80, 140)]
    [InlineData("aaaa aaaa aa<br>{0}", 96, 96)]
    [InlineData("<b style='white-space:normal'>aa {0}</b>aaaa aaaa aa", 96, 180)]
    public void It_Does_Wherever_It_Is(string line, int least, int greatest) => AssertWidths(least, greatest, line, "max-width:100%");

    /// <summary>
    /// Where a box is between the two, it has what is left of the room, and what comes next begins after it, or at the end of the
    /// text where there is too little room for that.
    /// </summary>
    [Theory]
    [InlineData("180px", "<section style='display:flex'><div style='white-space:nowrap'>{0}</div><div>side</div></section>", "0+148 148+32")]
    [InlineData("120px", "<section style='display:flex'><div style='white-space:nowrap'>{0}</div><div>side</div></section>", "0+96 96+32")]
    [InlineData("150px", "<section style='display:flex'><div><b style='white-space:nowrap'>{0}</b></div><div>side</div></section>", "0+118 118+32")]
    [InlineData("180px", "<section style='display:table'><section style='display:table-row'><div style='display:table-cell;white-space:nowrap'>{0}</div><div style='display:table-cell'>some words</div></section></section>", "0+122.4 122.4+57.6")]
    [InlineData("130px", "<section style='display:grid;grid-template-columns:auto auto'><div style='white-space:nowrap'>{0}</div><div>some words</div></section>", "0+96 96+40")]
    [InlineData("130px", "<div style='float:left;white-space:nowrap'>{0}</div>", "0+130")]
    [InlineData("130px", "<div style='display:inline-block;white-space:nowrap'>{0}</div>", "0+130")]
    [InlineData("130px", "<div style='width:fit-content;white-space:nowrap'>{0}</div>", "0+130")]
    public void The_Box_Around_It_Gives_Way_To_What_Is_Beside_It(string room, string around, string places) =>
        Assert.All(Images("max-width:100%"), image => Assert.Equal(places, Lay(room, around.Replace("{0}", Text + image))));

    private static void AssertWidths(int least, int greatest, string line, string image) => Assert.All(Images(image), element =>
    {
        string content = line.Replace("{0}", element);

        Assert.Equal($"0+{least}", Lay("1000px", $"<div style='width:min-content;white-space:nowrap'>{content}</div>"));
        Assert.Equal($"0+{greatest}", Lay("1000px", $"<div style='width:max-content;white-space:nowrap'>{content}</div>"));
    });

    /// <summary>An image and a canvas of 60px by 10px.</summary>
    private static string[] Images(string style) =>
        [$"<img src='60x10' style='{style}'/>", $"<canvas width='60' height='10' style='{style}'/>"];

    /// <summary>How far each <c>div</c> is from the left of the block, <paramref name="room"/> wide, and how wide it is,
    /// as <c>148+32</c>.</summary>
    private static string Lay(string room, string markup)
    {
        var page = new LayoutTestPage(room);
        MarkupBoxes.Add(page.Block, markup);
        page.Layout();

        var boxes = MarkupBoxes.InDocumentOrder(page.Block).Where(box => box.HtmlTag?.Name == "div" && box != page.Block);
        return string.Join(" ", boxes.Select(box => $"{Rounded(box.Location.X - page.Block.ClientLeft)}+{Rounded(box.Size.Width)}"));
    }
}
