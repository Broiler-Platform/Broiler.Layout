using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Sizing 3 §5.2.2: an image or a <c>&lt;canvas&gt;</c> with a percentage for its <c>width</c> or <c>max-width</c> is
/// compressible. A box that is measured by its content is as wide as the image at the most, and can be as narrow as the
/// image's <c>min-width</c>, and the image then takes its percentage of the box.
/// </summary>
/// <remarks>
/// <para>
/// Both widths were the one the image had been measured with last, when there was nothing yet for the percentage to refer to.
/// In a 200px block, a float around a 300px image with <c>max-width: 100%</c> was 300px wide, and with <c>width: 100%</c> it
/// was 0px wide, where browsers make both 200px wide. One of two panes with <c>flex: 1 1 0</c> in 400px took 300px for such
/// an image, and so did a table cell with <c>width: 50%</c> and a column of <c>1fr</c>.
/// </para>
/// <para>
/// An image is 300px wide and 200px tall by nature here, and a block, unless a test says otherwise. The sizes and places are
/// Chromium 159's.
/// </para>
/// </remarks>
public sealed class CompressibleImageTests
{
    /// <summary>
    /// Boxes as wide as their content, if there is room for that: the styles of the boxes in one another, down to the one the
    /// image is in.
    /// </summary>
    private static readonly Dictionary<string, string[]> AsWideAsTheirContent = new()
    {
        ["a float"] = ["float:left"],
        ["a float at the right"] = ["float:right"],
        ["an inline-block"] = ["display:inline-block"],
        ["a positioned box"] = ["position:relative", "position:absolute"],
        ["a box with fit-content"] = ["width:fit-content"],
        ["a cell"] = ["display:table", "display:table-row", "display:table-cell"],
        ["an item of a row"] = ["display:flex", ""],
        ["an item of a column"] = ["display:flex;flex-direction:column;align-items:flex-start", ""],
        ["an item of a grid"] = ["display:grid;justify-items:start", ""],
        ["an item of an inline-flex"] = ["display:inline-flex", ""],
        ["an item of an inline-grid"] = ["display:inline-grid", ""],
        ["a block in a float in a float"] = ["float:left", "float:left", ""],
        ["a cell that is an item of a row"] = ["display:flex", "display:table-cell"],
        ["a cell that floats"] = ["display:table-cell;float:left"],
        ["a box in a cell, positioned against the table"] =
            ["display:table;width:100%;position:relative", "display:table-row", "display:table-cell", "position:absolute"],
    };

    /// <summary>
    /// Boxes with half of a row that is twice as wide as there is room. There is another one like the last beside it.
    /// </summary>
    private static readonly Dictionary<string, string[]> HalvesOfARow = new()
    {
        ["a pane"] = ["display:flex;width:200%", "flex-grow:1;flex-basis:0"],
        ["a cell with 50%"] = ["display:table;width:200%", "display:table-row", "display:table-cell;width:50%"],
        ["a column of 1fr"] = ["display:grid;grid-template-columns:1fr 1fr;width:200%", ""],
    };

    /// <summary>
    /// Where a box is as wide as its content, it is as wide as the image, or as there is room for it, but not narrower than the
    /// image's <c>min-width</c>. The room is 200px, then 120px, and 200px again.
    /// </summary>
    [Theory]
    [InlineData("max-width:100%", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("width:100%", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("max-width:50%", "100x66.7 in 200", "60x40 in 120")]
    [InlineData("width:50%", "100x66.7 in 200", "60x40 in 120")]
    [InlineData("width:300px;max-width:100%", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("width:100%;max-width:150px", "150x100 in 150", "120x80 in 120")]
    // Functions of a percentage.
    [InlineData("max-width:calc(100% - 20px)", "180x120 in 200", "100x66.7 in 120")]
    [InlineData("width:calc(100% - 20px)", "180x120 in 200", "100x66.7 in 120")]
    [InlineData("max-width:min(100%, 150px)", "150x100 in 200", "120x80 in 120")]
    [InlineData("width:clamp(80px, 50%, 200px)", "100x66.7 in 200", "80x53.3 in 120")]
    [InlineData("max-width:clamp(80px, 50%, 200px)", "100x66.7 in 200", "80x53.3 in 120")]
    // A minimum holds the image and the box to it. A percentage of the box is none for the box.
    [InlineData("max-width:100%;min-width:150px", "200x133.3 in 200", "150x100 in 150")]
    [InlineData("width:50%;min-width:150px", "150x100 in 200", "150x100 in 150")]
    [InlineData("width:100%;min-width:20%", "200x133.3 in 200", "120x80 in 120")]
    // The width it would have without the percentage can come from its height.
    [InlineData("max-width:100%;height:100px", "150x100 in 150", "120x100 in 120")]
    [InlineData("width:100%;height:50px", "75x50 in 75", "75x50 in 75")]
    [InlineData("max-width:100%;max-height:100px", "150x100 in 150", "120x80 in 120")]
    // The percentage is the content box's, and the image runs out of the box by its padding and borders, or it is the border box's.
    [InlineData("max-width:100%;padding:5px 10px;border:3px solid", "226x149.3 in 200", "146x96 in 120")]
    [InlineData("width:100%;padding:5px 10px;border:3px solid", "226x149.3 in 200", "146x96 in 120")]
    [InlineData("max-width:100%;padding:5px 10px;border:3px solid;box-sizing:border-box", "200x132 in 200", "120x78.7 in 120")]
    [InlineData("width:100%;padding:5px 10px;border:3px solid;box-sizing:border-box", "200x132 in 200", "120x78.7 in 120")]
    [InlineData("max-width:50%;min-width:150px;padding:5px 10px;border:3px solid;box-sizing:border-box", "150x98.7 in 200", "150x98.7 in 150")]
    // Margins, from the side that the text starts at.
    [InlineData("max-width:100%;margin:0 10px", "200x133.3 in 200 at 10", "120x80 in 120 at 10")]
    [InlineData("width:50%;margin:0 auto", "100x66.7 in 200 at 50", "60x40 in 120 at 30")]
    [InlineData("max-width:50%;margin:0 auto", "100x66.7 in 200 at 50", "60x40 in 120 at 30")]
    [InlineData("width:300px;max-width:50%;margin:0 auto", "100x66.7 in 200 at 50", "60x40 in 120 at 30")]
    // With a width that goes by its content, it is as wide as it is by nature, and held to its percentage.
    [InlineData("width:min-content;max-width:100%", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("width:min-content;max-width:50%;margin:0 auto", "100x66.7 in 200 at 50", "60x40 in 120 at 30")]
    [InlineData("width:max-content;max-width:min-content", "300x200 in 300", "300x200 in 300")]
    [InlineData("width:100%;max-width:min-content;margin:0 auto", "200x133.3 in 200", "120x80 in 120")]
    // An image that is smaller than the room.
    [InlineData("width:100%", "60x40 in 60", "60x40 in 60", "60x40")]
    [InlineData("width:50%", "30x20 in 60", "30x20 in 60", "60x40")]
    [InlineData("max-width:50%", "30x20 in 60", "30x20 in 60", "60x40")]
    [InlineData("width:calc(100% - 20px)", "40x26.7 in 60", "40x26.7 in 60", "60x40")]
    [InlineData("width:50%;min-width:50px", "50x33.3 in 60", "50x33.3 in 60", "60x40")]
    [InlineData("width:100%;padding:5px 10px", "100x63.3 in 80", "100x63.3 in 80", "60x40")]
    // Without a percentage, or with a minimum that goes by its content, it is as wide as it is.
    [InlineData("max-width:100%;min-width:min-content", "300x200 in 300", "300x200 in 300")]
    [InlineData("", "300x200 in 300", "300x200 in 300")]
    [InlineData("max-width:250px", "250x166.7 in 250", "250x166.7 in 250")]
    [InlineData("width:250px", "250x166.7 in 250", "250x166.7 in 250")]
    [InlineData("width:250px;margin:0 auto", "250x166.7 in 250", "250x166.7 in 250")]
    [InlineData("max-width:100%", "60x40 in 60", "60x40 in 60", "60x40")]
    [InlineData("", "60x40 in 60", "60x40 in 60", "60x40")]
    public void A_Box_As_Wide_As_Its_Content_Fits_Its_Room(string style, string in200, string in120, string natural = "300x200") =>
        AssertInEach(AsWideAsTheirContent, style, natural, in200, in120);

    /// <summary>
    /// Where a box has its share of a row, the image does not take more of the row for it, unless its <c>min-width</c> does. It
    /// has the whole share, however small the image is. The share is 200px, then 120px, and 200px again.
    /// </summary>
    [Theory]
    [InlineData("max-width:100%", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("width:100%", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("max-width:50%", "100x66.7 in 200", "60x40 in 120")]
    [InlineData("width:50%", "100x66.7 in 200", "60x40 in 120")]
    [InlineData("width:300px;max-width:100%", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("max-width:calc(100% - 20px)", "180x120 in 200", "100x66.7 in 120")]
    [InlineData("width:calc(100% - 20px)", "180x120 in 200", "100x66.7 in 120")]
    [InlineData("max-width:min(100%, 150px)", "150x100 in 200", "120x80 in 120")]
    [InlineData("max-width:100%;min-width:150px", "200x133.3 in 200", "150x100 in 150")]
    [InlineData("width:50%;min-width:150px", "150x100 in 200", "150x100 in 150")]
    [InlineData("max-width:100%;height:100px", "150x100 in 200", "120x100 in 120")]
    [InlineData("width:100%;height:50px", "200x50 in 200", "120x50 in 120")]
    [InlineData("max-width:100%;padding:5px 10px;border:3px solid", "226x149.3 in 200", "146x96 in 120")]
    [InlineData("width:100%;padding:5px 10px;border:3px solid;box-sizing:border-box", "200x132 in 200", "120x78.7 in 120")]
    [InlineData("max-width:50%;min-width:150px;padding:5px 10px;border:3px solid;box-sizing:border-box", "150x98.7 in 200", "150x98.7 in 150")]
    [InlineData("max-width:100%;margin:0 10px", "200x133.3 in 200 at 10", "120x80 in 120 at 10")]
    [InlineData("width:300px;max-width:50%;margin:0 auto", "100x66.7 in 200 at 50", "60x40 in 120 at 30")]
    [InlineData("width:100%", "200x133.3 in 200", "120x80 in 120", "60x40")]
    [InlineData("width:calc(100% - 20px)", "180x120 in 200", "100x66.7 in 120", "60x40")]
    [InlineData("max-width:100%", "60x40 in 200", "60x40 in 120", "60x40")]
    [InlineData("", "300x200 in 300", "300x200 in 300")]
    [InlineData("width:250px", "250x166.7 in 250", "250x166.7 in 250")]
    public void A_Box_With_Its_Share_Of_A_Row_Keeps_It(string style, string in200, string in120, string natural = "300x200") =>
        AssertInEach(HalvesOfARow, style, natural, in200, in120);

    /// <summary>
    /// A column flex container and a grid that do not stretch the image align it by the width that its percentage of them gives it,
    /// and an <c>auto</c> margin takes what it leaves before that. It took its percentage of the anonymous block around it, which is
    /// as wide as it is. They are 200px wide, and a place is from the side that the text starts at.
    /// </summary>
    [Theory]
    [InlineData("max-width:100%", "200x133.3 in 200", "200x133.3 in 200")]
    [InlineData("max-width:50%", "100x66.7 in 200 at 50", "100x66.7 in 200 at 100")]
    [InlineData("width:50%", "100x66.7 in 200 at 50", "100x66.7 in 200 at 100")]
    [InlineData("width:50%", "100x66.7 in 200 at 50", "100x66.7 in 200 at 100", "60x40")]
    [InlineData("max-width:50%", "60x40 in 200 at 70", "60x40 in 200 at 140", "60x40")]
    [InlineData("max-width:calc(100% - 20px)", "180x120 in 200 at 10", "180x120 in 200 at 20")]
    [InlineData("max-width:50%;margin:0 auto", "100x66.7 in 200 at 50", "100x66.7 in 200 at 50")]
    [InlineData("width:50%;margin:0 auto", "100x66.7 in 200 at 50", "100x66.7 in 200 at 50", "60x40")]
    [InlineData("max-width:100%;margin:0 10px", "200x133.3 in 200", "200x133.3 in 200 at -10")]
    [InlineData("width:50%;margin:0 5%", "100x66.7 in 200 at 50", "100x66.7 in 200 at 90")]
    [InlineData("width:50%;padding:0 5%", "120x66.7 in 200 at 40", "120x66.7 in 200 at 80")]
    [InlineData("max-width:50%;padding:0 5%", "120x66.7 in 200 at 40", "120x66.7 in 200 at 80")]
    [InlineData("width:50%;padding:0 5%;box-sizing:border-box", "100x53.3 in 200 at 50", "100x53.3 in 200 at 100")]
    public void It_Is_Aligned_By_Its_Percentage_Of_Its_Container(
        string style, string centred, string atTheEnd, string natural = "300x200")
    {
        AssertInEach(new() { ["a column"] = ["display:flex;flex-direction:column;align-items:center"] }, style, natural, centred);
        AssertInEach(new() { ["a grid"] = ["display:grid;justify-items:center"] }, style, natural, centred);
        AssertInEach(new() { ["a column"] = ["display:flex;flex-direction:column;align-items:flex-end"] }, style, natural, atTheEnd);
        AssertInEach(new() { ["a grid"] = ["display:grid;justify-items:end"] }, style, natural, atTheEnd);
    }

    /// <summary>
    /// The same for an image that is as wide as its style says, with an <c>auto</c> margin: the anonymous block has its width then.
    /// </summary>
    [Theory]
    [InlineData("width:250px;max-width:100%;margin:0 auto", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("width:250px;max-width:50%;margin:0 auto", "100x66.7 in 200 at 50", "60x40 in 120 at 30")]
    [InlineData("width:min-content;max-width:100%;margin:0 auto", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("width:min-content;max-width:50%;margin:0 auto;padding:0 10px", "120x66.7 in 200 at 40", "80x40 in 120 at 20")]
    [InlineData("width:250px;max-width:100%;margin:0 auto;padding:0 10px;box-sizing:border-box", "200x120 in 200", "120x66.7 in 120")]
    public void With_An_Auto_Margin_It_Is_Placed_In_Its_Container(string style, string in200, string in120) =>
        AssertInEach(new()
        {
            ["a column"] = ["display:flex;flex-direction:column"],
            ["a grid"] = ["display:grid"],
            ["a grid that floats"] = ["float:left;display:grid"],
        }, style, "300x200", in200, in120);

    /// <summary>
    /// The host does the same to a floating and to a positioned image. Its size is the one its own <c>width</c> gives it: here,
    /// where it floats, in a block of 160px, and positioned, against one of 300px.
    /// </summary>
    [Theory]
    [InlineData("width:120px", "120,80", "120,80")]
    [InlineData("width:50%", "80,53.3", "150,100")]
    [InlineData("width:calc(50% - 30px)", "50,33.3", "120,80")]
    [InlineData("width:100%;max-width:120px", "120,80", "120,80")]
    [InlineData("width:max-content", "300,200", "300,200")]
    [InlineData("width:max-content;max-width:50%", "80,53.3", "150,100")]
    [InlineData("width:50%;padding:0 10px", "100,53.3", "170,100")]
    [InlineData("width:50%;padding:0 10px;box-sizing:border-box", "80,40", "150,86.7")]
    [InlineData("width:20px;min-width:50%", "80,53.3", "150,100")]
    public void With_An_Auto_Margin_It_Keeps_Its_Size_Out_Of_Flow(string style, string floating, string positioned)
    {
        foreach (var (place, expected) in new[] { ("float:left", floating), ("float:right", floating), ("position:absolute", positioned) })
        {
            var page = new LayoutTestPage("300px");
            var image = Picture(Nested(page.Block, "position:relative", "width:160px"), "img", "300x200", $"margin:0 auto;{place};{style}");
            Lay(page);

            Assert.Equal((place, expected), (place, SizeOf(image)));
        }
    }

    /// <summary>
    /// A float around one that floats is as wide as that, with its limits. The numbers are the width of the box and the size of the
    /// image.
    /// </summary>
    [Theory]
    [InlineData("300px", "width:100%;max-width:120px", "120 120,80")]
    [InlineData("100px", "width:100%;max-width:120px", "100 100,66.7")]
    [InlineData("300px", "width:100%;max-width:50%", "300 150,100")]
    [InlineData("100px", "width:50%", "100 50,33.3")]
    [InlineData("100px", "width:100%;min-width:350px", "350 350,233.3")]
    public void With_An_Auto_Margin_It_Can_Float_In_A_Float(string room, string style, string expected)
    {
        var page = new LayoutTestPage(room);
        var around = Styled(page.Block, "float:left");
        var image = Picture(around, "img", "300x200", "float:left;margin:0 auto;" + style);
        Lay(page);

        Assert.Equal(expected, $"{Rounded(around.Size.Width)} {SizeOf(image)}");
    }

    /// <summary>
    /// A column flex container stretches the image from margin edge to margin edge, and the host has it fill the anonymous block for
    /// that, by <c>width: 100%</c>. It overflowed by its margins, and with padding or borders it was not stretched.
    /// </summary>
    [Theory]
    [InlineData("", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("", "200x133.3 in 200", "120x80 in 120", "60x40")]
    [InlineData("margin:0 10px", "180x120 in 200 at 10", "100x66.7 in 120 at 10")]
    [InlineData("padding:0 10px", "200x120 in 200", "120x66.7 in 120")]
    [InlineData("margin:0 10px;padding:0 10px;box-sizing:border-box", "180x106.7 in 200 at 10", "100x53.3 in 120 at 10")]
    [InlineData("max-width:100%;border:3px solid", "200x135.3 in 200", "120x82 in 120")]
    [InlineData("max-width:50%;padding:0 10px", "120x66.7 in 200", "80x40 in 120")]
    [InlineData("min-width:250px;padding:0 10px", "270x166.7 in 200", "270x166.7 in 120")]
    public void A_Column_Stretches_It_With_Its_Edges(string style, string in200, string in120, string natural = "300x200") =>
        AssertInEach(new() { ["a column"] = ["display:flex;flex-direction:column"] }, style, natural, in200, in120, elements: ["img"]);

    /// <summary>
    /// That <c>width: 100%</c> is no percentage of its own, and a container that is as wide as its content is as wide as the image
    /// then.
    /// </summary>
    [Theory]
    [InlineData("", "300x200 in 300", "300x200 in 300")]
    [InlineData("margin:0 10px;padding:0 10px", "320x200 in 340 at 10", "320x200 in 340 at 10")]
    [InlineData("max-width:100%;padding:0 10px", "200x120 in 200", "120x66.7 in 120")]
    [InlineData("width:250px;margin:0 auto", "250x166.7 in 250", "250x166.7 in 250")]
    [InlineData("max-width:100%", "200x133.3 in 200", "120x80 in 120")]
    [InlineData("max-width:50%", "100x66.7 in 200", "60x40 in 120")]
    [InlineData("width:50%;margin:0 auto", "100x66.7 in 200 at 50", "60x40 in 120 at 30")]
    public void A_Column_That_Stretches_It_Is_As_Wide_As_It(string style, string in200, string in120) =>
        AssertInEach(new()
        {
            ["a column that floats"] = ["float:left;display:flex;flex-direction:column"],
            ["an inline column"] = ["display:inline-flex;flex-direction:column"],
        }, style, "300x200", in200, in120);

    /// <summary>
    /// On a line, it is measured with what is beside it, here a box 30px wide and 20px tall, and is as wide as its percentage of the box around both.
    /// The boxes are given as <c>left,top,width,height</c>: the one around them, and the image.
    /// </summary>
    [Theory]
    [InlineData("float:left", "max-width:100%", "300x200", "0,0,200,153.3 0,20,200,133.3")]
    [InlineData("float:left", "width:50%", "300x200", "0,0,200,66.7 30,0,100,66.7")]
    [InlineData("float:left", "width:50%", "60x40", "0,0,90,30 30,0,45,30")]
    [InlineData("float:left", "width:100%", "60x40", "0,0,90,80 0,20,90,60")]
    [InlineData("float:left", "max-width:100%", "60x40", "0,0,90,40 30,0,60,40")]
    [InlineData("display:inline-block;vertical-align:top", "max-width:100%", "300x200", "0,0,200,153.3 0,20,200,133.3")]
    [InlineData("display:inline-block;vertical-align:top", "width:50%", "60x40", "0,0,90,30 30,0,45,30")]
    public void It_Shares_A_Line_With_Other_Boxes(string box, string style, string natural, string expected)
    {
        var page = new LayoutTestPage("200px");
        var around = Styled(page.Block, box);
        Styled(around, "display:inline-block;vertical-align:top;width:30px;height:20px");
        var image = Picture(around, "img", natural, "display:inline;vertical-align:top;" + style);
        Lay(page);

        Assert.Equal(expected, $"{Boxes(around)} {Place(image)}");
    }

    /// <summary>
    /// An inline-block has the whole width of the block for room, wherever on the line it comes (CSS2.1 §10.3.9), and goes to the next
    /// line if it does not fit then. In what is left of the line, the image would be squeezed or gone. There are three, and the
    /// numbers are <c>left,top,width,height</c> of the images.
    /// </summary>
    [Theory]
    [InlineData("800px", "max-width:100%", "0,0,300,200 300,0,300,200 0,200,300,200")]
    [InlineData("800px", "width:100%", "0,0,300,200 300,0,300,200 0,200,300,200")]
    [InlineData("500px", "max-width:100%", "0,0,300,200 0,200,300,200 0,400,300,200")]
    [InlineData("500px", "max-width:50%", "0,0,150,100 0,100,150,100 0,200,150,100")]
    [InlineData("250px", "max-width:100%", "0,0,250,166.7 0,166.7,250,166.7 0,333.3,250,166.7")]
    public void In_A_Row_Of_Inline_Blocks_None_Is_Squeezed(string room, string style, string expected)
    {
        foreach (string element in new[] { "img", "canvas" })
        {
            var page = new LayoutTestPage(room);
            var images = new CssBox[3];

            for (int i = 0; i < images.Length; i++)
                images[i] = Picture(Styled(page.Block, "display:inline-block;vertical-align:top"), element, "300x200", style);

            Lay(page);
            Assert.Equal((element, expected), (element, string.Join(" ", images.Select(Place))));
        }
    }

    /// <summary>
    /// A line that does not wrap widens the column of a grid it is in, but an image on it can still be as narrow as the column.
    /// </summary>
    [Theory]
    [InlineData("1fr 1fr", "max-width:100%", "100x66.7 in 100")]
    [InlineData("1fr 1fr", "width:50%", "50x33.3 in 100")]
    [InlineData("min-content auto", "max-width:100%;min-width:30px", "30x20 in 30")]
    [InlineData("1fr 1fr", "", "300x200 in 300")]
    public void On_A_Line_That_Does_Not_Wrap_It_Can_Be_Narrower(string columns, string style, string expected)
    {
        var page = new LayoutTestPage("200px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:" + columns);
        var item = Styled(grid, "white-space:nowrap");
        var image = Picture(item, "img", "300x200", "white-space:nowrap;display:inline;vertical-align:top;" + style);
        Styled(grid, "");
        Lay(page);

        Assert.Equal(expected, Describe(item, image, "ltr"));
    }

    /// <summary>
    /// In a grid, browsers let an image with <c>max-content</c> for its width be no narrower than that, whatever its
    /// <c>max-width</c> is.
    /// </summary>
    [Theory]
    [InlineData("1fr 1fr", "width:max-content;max-width:100%", "300,200")]
    [InlineData("min-content auto", "width:max-content;max-width:100%", "300,200")]
    [InlineData("1fr 1fr", "width:fit-content;max-width:100%", "100,66.7")]
    [InlineData("min-content auto", "max-width:100%", "0,0")]
    public void An_Image_With_Max_Content_Keeps_Its_Width_In_A_Grid(string columns, string style, string expected)
    {
        foreach (string element in new[] { "img", "canvas" })
        {
            var page = new LayoutTestPage("200px");
            var grid = Styled(page.Block, "display:grid;grid-template-columns:" + columns);
            var image = Picture(grid, element, "300x200", style);
            Styled(grid, "width:20px;height:10px");
            Lay(page);

            Assert.Equal((element, expected), (element, SizeOf(image)));
        }
    }

    /// <summary>
    /// A percentage of nothing is nothing, also where a function of it comes to less than that. What is left of the image is its
    /// minimum, and its padding.
    /// </summary>
    [Theory]
    [InlineData("max-width:100%", "0,0")]
    [InlineData("width:100%", "0,0")]
    [InlineData("max-width:calc(100% - 20px)", "0,0")]
    [InlineData("width:calc(100% - 20px)", "0,0")]
    [InlineData("max-width:100%;min-width:120px", "120,80")]
    [InlineData("width:100%;min-width:120px", "120,80")]
    [InlineData("max-width:100%;padding:5px 10px", "20,10")]
    public void In_A_Box_Without_Width_It_Has_None(string style, string expected)
    {
        var page = new LayoutTestPage("200px");
        var image = Picture(Styled(page.Block, "width:0"), "img", "300x200", style);
        Lay(page);

        Assert.Equal(expected, SizeOf(image));
    }

    /// <summary>
    /// So it is in an item of a row that another one leaves no room. The item is no wider than the image's minimum, nor narrower
    /// (CSS Flexbox §4.5).
    /// </summary>
    [Theory]
    [InlineData("max-width:100%", "0x0 in 0")]
    [InlineData("width:100%", "0x0 in 0")]
    [InlineData("max-width:100%;min-width:120px", "120x80 in 120")]
    public void It_Gives_Way_To_The_Other_Items_Of_A_Row(string style, string expected)
    {
        var page = new LayoutTestPage("200px");
        var row = Styled(page.Block, "display:flex");
        var item = Styled(row, "");
        var image = Picture(item, "img", "300x200", style);
        Styled(row, "flex-shrink:0;width:200px;height:10px");
        Lay(page);

        Assert.Equal(expected, Describe(item, image, "ltr"));
    }

    /// <summary>
    /// An image that is an item of a row itself does not shrink below its percentage of the row: its automatic minimum is its whole
    /// width (CSS Flexbox §4.5), and only what it adds to the least width of the row is less. There are 100px beside it. The numbers
    /// are the widths of the row and of the image.
    /// </summary>
    [Theory]
    [InlineData("200px", "display:flex", "max-width:100%", "200 200")]
    [InlineData("200px", "display:flex", "max-width:100%;flex:0 1 10px", "200 200")]
    [InlineData("100px", "float:left;display:flex", "max-width:100%", "100 100")]
    [InlineData("500px", "float:left;display:flex", "max-width:100%;flex:0 1 10px", "400 300")]
    [InlineData("100px", "float:left;display:flex", "max-width:100%;flex:0 0 10px", "400 300")]
    [InlineData("500px", "float:left;display:flex", "max-width:50%;flex:0 0 10px", "400 200")]
    [InlineData("500px", "float:left;display:flex", "max-width:100%;height:50px;flex:0 0 10px", "175 75")]
    public void As_An_Item_Of_A_Row_It_Has_Its_Whole_Width_For_A_Minimum(string room, string row, string style, string expected)
    {
        var page = new LayoutTestPage(room);
        var container = Styled(page.Block, row);
        var image = Picture(container, "img", "300x200", style);
        Styled(container, "flex:none;width:100px;height:10px");
        Lay(page);

        Assert.Equal(expected, $"{Rounded(container.Size.Width)} {Rounded(Rectangle(image).Width)}");
    }

    /// <summary>
    /// A positioned image takes its percentage of what it is positioned against, here 200px, and not of the box it is in. That had
    /// a say in its height: in a float with nothing else in it, the image was 0px tall.
    /// </summary>
    [Theory]
    [InlineData("width:50%", "100,66.7")]
    [InlineData("width:100%", "200,133.3")]
    [InlineData("max-width:50%", "100,66.7")]
    [InlineData("max-width:100%", "200,133.3")]
    [InlineData("width:calc(100% - 50px)", "150,100")]
    public void A_Positioned_Image_Goes_By_What_It_Is_Positioned_Against(string style, string expected)
    {
        foreach (string box in new[] { "float:left", "display:inline-block", "width:100px", "" })
        {
            var page = new LayoutTestPage("200px");
            var image = Picture(Nested(page.Block, "position:relative;height:200px", box), "img", "300x200", "position:absolute;left:0;top:0;" + style);
            Lay(page);

            Assert.Equal((box, expected), (box, SizeOf(image)));
        }
    }

    /// <summary>
    /// A table gets its size after what is in it is laid out. An image that is positioned against it, or against a row or a cell of it,
    /// takes its percentage of the width it has all the same, here 80px.
    /// </summary>
    [Theory]
    [InlineData("max-width:100%", "60,40")]
    [InlineData("max-width:50%", "40,26.7")]
    [InlineData("width:100%", "80,53.3")]
    [InlineData("width:50%", "40,26.7")]
    [InlineData("width:calc(100% - 20px)", "60,40")]
    public void A_Positioned_Image_Goes_By_The_Table_It_Is_In(string style, string expected)
    {
        for (int i = 0; i < 3; i++)
        {
            var page = new LayoutTestPage("200px");
            string[] table = ["display:table", "display:table-row", "display:table-cell"];
            table[i] += ";position:relative";
            var cell = Nested(page.Block, table);
            Styled(cell, "width:80px;height:10px");
            var image = Picture(cell, "img", "60x40", "position:absolute;left:0;top:0;" + style);
            Lay(page);

            Assert.Equal((table[i], expected), (table[i], SizeOf(image)));
        }
    }

    /// <summary>
    /// A table is no narrower than its captions can be, and no wider for them (CSS 2.1 §17.5.2), and so is the box around it. The
    /// image is a percentage of that. The numbers are the widths of the box and the table, which has a cell of 40px, and the size of
    /// the image.
    /// </summary>
    [Theory]
    [InlineData("", "width:100%", "40 40 40,26.7")]
    [InlineData("", "max-width:50%", "40 40 20,13.3")]
    [InlineData("padding:0 5px", "max-width:100%", "40 40 30,20")]
    [InlineData("", "width:100%;min-width:60px", "60 60 60,40")]
    [InlineData("width:80px", "max-width:100%", "80 80 80,53.3")]
    [InlineData("", "width:120px", "120 120 120,80")]
    public void In_A_Caption_It_Does_Not_Widen_The_Table(string caption, string style, string expected)
    {
        foreach (string box in new[] { "float:left", "display:inline-block" })
        {
            foreach (string element in new[] { "img", "canvas" })
            {
                var page = new LayoutTestPage("300px");
                var around = Styled(page.Block, box);
                var table = Styled(around, "display:table");
                var image = Picture(Styled(table, "display:table-caption;" + caption), element, "300x200", style);
                Styled(Nested(table, "display:table-row", "display:table-cell"), "width:40px;height:10px");
                Lay(page);

                Assert.Equal((box, element, expected),
                    (box, element, $"{Rounded(around.Size.Width)} {Rounded(table.Size.Width)} {SizeOf(image)}"));
            }
        }
    }

    /// <summary>
    /// Vertical text is laid out on its side, and a percentage of an <c>auto</c> size there is none. The image is square, as its two
    /// sizes are mixed up.
    /// </summary>
    [Fact]
    public void Control_In_Vertical_Text_It_Has_The_Width_It_Is_Given()
    {
        const string vertical = "writing-mode:vertical-rl;";
        var page = new LayoutTestPage("300px");
        var link = Nested(page.Block, vertical + "display:inline-block", vertical + "display:inline");
        var image = Picture(link, "img", "30x30", vertical + "width:250px;max-width:50%;margin-left:auto");
        var canvas = Picture(Styled(page.Block, vertical + "width:200px"), "canvas", "100x300", vertical + "width:50%;height:100%");
        Lay(page);

        Assert.Equal("250,250 100,300", $"{SizeOf(image)} {SizeOf(canvas)}");
    }

    /// <summary>
    /// A positioned box is a block, and what is in it goes by its width, whatever its <c>display</c> is (CSS2.1 §9.7). An image in a
    /// link with <c>position: absolute</c> took its percentage of the block around the link.
    /// </summary>
    [Theory]
    [InlineData("position:absolute;width:100px", "max-width:100%", "100x66.7 in 100")]
    [InlineData("position:absolute;width:100px", "width:50%", "50x33.3 in 100")]
    [InlineData("position:absolute;left:50px;right:50px", "width:100%", "100x66.7 in 100")]
    [InlineData("position:absolute", "max-width:100%", "200x133.3 in 200")]
    public void A_Positioned_Inline_Box_Gives_It_Its_Width(string box, string style, string expected)
    {
        var page = new LayoutTestPage("200px");
        var link = Styled(Styled(page.Block, "position:relative;height:200px"), "display:inline;" + box);
        var image = Picture(link, "img", "300x200", "display:inline;vertical-align:top;" + style);
        Lay(page);

        Assert.Equal(expected, Describe(link, image, "ltr"));
    }

    /// <summary>
    /// So it does to a block in it, which was as wide as the block around the link, and to what is positioned in it. The numbers are the
    /// widths of the block or the link, and the size of the image.
    /// </summary>
    [Theory]
    [InlineData("position:absolute;width:100px", "", "max-width:100%", "100 100,66.7")]
    [InlineData("position:absolute;width:100px", "width:50%", "max-width:100%", "50 50,33.3")]
    [InlineData("position:absolute;width:100px", "padding:0 10px", "max-width:100%", "100 80,53.3")]
    [InlineData("position:absolute;left:50px;right:50px", "", "width:50%", "100 50,33.3")]
    [InlineData("position:absolute", "", "max-width:100%", "200 200,133.3")]
    [InlineData("position:absolute;width:100px", "display:block > width:min-content", "max-width:100%", "0 0,0")]
    [InlineData("position:absolute;width:100px", null, "position:absolute;max-width:100%", "100 100,66.7")]
    [InlineData("position:absolute;width:80px;padding:0 10px", null, "position:absolute;width:50%", "100 50,33.3")]
    [InlineData("position:absolute;left:50px;right:50px", null, "position:absolute;width:100%", "100 100,66.7")]
    public void And_What_Is_In_It(string link, string? blocks, string style, string expected)
    {
        var page = new LayoutTestPage("200px");
        var box = Styled(Styled(page.Block, "position:relative;height:200px"), "display:inline;" + link);

        if (blocks is not null)
            box = Nested(box, blocks.Split(" > "));

        var image = Picture(box, "img", "300x200", style);
        Lay(page);

        Assert.Equal(expected, $"{Rounded(box.Size.Width)} {SizeOf(image)}");
    }

    /// <summary>
    /// The host breaks a link around a block-level image that is positioned against it. The image is laid out after all of the link, and
    /// its percentages are of the 80px that the link is wide, by what comes before the image or after it. Before the text after it
    /// was laid out, the image kept its natural size.
    /// </summary>
    [Theory]
    [InlineData("max-width:100%", true, "60,40")]
    [InlineData("width:50%", true, "40,26.7")]
    [InlineData("max-width:50%", false, "40,26.7")]
    [InlineData("width:50%", false, "40,26.7")]
    public void In_A_Broken_Link_It_Goes_By_The_Whole_Link(string style, bool isFirst, string expected)
    {
        var page = new LayoutTestPage("200px");
        var link = Styled(page.Block, "display:inline;position:relative");
        page.Block.Boxes.Remove(link);
        var before = Styled(Styled(page.Block, ""), "display:inline;position:relative");
        var image = Picture(Styled(page.Block, ""), "img", "60x40", "position:absolute;left:0;top:0;" + style);
        var after = Styled(Styled(page.Block, ""), "display:inline;position:relative");
        Styled(isFirst ? after : before, "display:inline-block;width:80px;height:10px");
        link.AddSplitFragment(before);
        link.AddSplitFragment(after);
        image.ParentBox!.SplitPositionedAncestor = link;
        page.Layout();

        Assert.Equal(expected, SizeOf(image));
    }

    /// <summary>
    /// Where the host leaves a block in an inline box, as in an inline-block, what is in the block is laid out on the line the inline
    /// box is on, and the block has no width. The image goes by the one that the block would have, and does not vanish.
    /// </summary>
    [Theory]
    [InlineData("", "max-width:50%", "150,100", "75,50")]
    [InlineData("display:list-item", "max-width:50%", "150,100", "75,50")]
    [InlineData("width:50%", "width:100%", "150,100", "75,50")]
    [InlineData("max-width:50%", "width:100%", "150,100", "75,50")]
    [InlineData("width:120px;margin:0 20px", "width:100%", "120,80", "120,80")]
    [InlineData("padding:0 10px", "width:100%", "280,186.7", "130,86.7")]
    [InlineData("margin:0 20px", "max-width:50%", "130,86.7", "55,36.7")]
    [InlineData("width:50%;padding:0 10px;box-sizing:border-box", "width:100%", "130,86.7", "55,36.7")]
    [InlineData("width:50%;min-width:250px", "max-width:50%", "125,83.3", "125,83.3")]
    [InlineData("width:50% > padding:0 10px", "max-width:50%", "65,43.3", "27.5,18.3")]
    [InlineData("max-width:max-content", "max-width:100%", "300,200", "150,100")] // Its width goes by the image, and not back again.
    public void In_A_Block_On_A_Line_It_Goes_By_The_Width_That_The_Block_Would_Have(string blocks, string style, string in300, string in150)
    {
        foreach (var (element, display) in new[] { ("img", "display:block;"), ("img", "display:inline;"), ("canvas", "display:inline-block;") })
        {
            foreach (var (room, expected) in new[] { ("300px", in300), ("150px", in150) })
            {
                var page = new LayoutTestPage(room);
                var link = Nested(page.Block, "display:inline-block", "display:inline");
                var image = Picture(Nested(link, blocks.Split(" > ")), element, "300x200", $"{display}vertical-align:top;{style}");
                Lay(page);

                Assert.Equal((element, display, room, expected), (element, display, room, SizeOf(image)));
            }
        }
    }

    /// <summary>
    /// So does one that is positioned against such a block, or that is in a positioned box there. The inline-block is 120px wide, and
    /// 140px with the padding.
    /// </summary>
    [Theory]
    [InlineData("position:relative", "position:absolute;width:50%", "60,40")]
    [InlineData("position:relative;width:50%", "position:absolute;width:100%", "60,40")]
    [InlineData("position:relative;padding:0 10px", "position:absolute;width:100%", "140,93.3")]
    [InlineData("position:relative;width:50% > position:absolute;left:0", "width:100%", "60,40")]
    [InlineData("position:relative;padding:0 10px > position:absolute;left:0", "width:100%", "140,93.3")]
    [InlineData("position:relative > position:absolute;left:10px;right:10px", "width:50%", "50,33.3")]
    [InlineData("position:relative > position:absolute;left:0;width:50%", "max-width:50%", "30,20")]
    [InlineData("position:relative > display:inline > position:absolute;left:0;width:50%", "width:100%", "60,40")]
    [InlineData("position:relative > display:inline;position:absolute;left:0;width:50%", "width:100%", "60,40")]
    public void So_It_Does_Where_It_Is_Positioned_In_One(string blocks, string style, string expected)
    {
        var page = new LayoutTestPage("300px");
        var link = Nested(page.Block, "display:inline-block", "display:inline");
        var styles = blocks.Split(" > ");
        var block = Styled(link, styles[0]);
        Styled(block, "width:120px;height:10px");
        var image = Picture(Nested(block, styles[1..]), "img", "300x200", style);
        Lay(page);

        Assert.Equal(expected, SizeOf(image));
    }

    /// <summary>What is on such a line whole, or beside or above it, has a width of its own, also one of 0px as here.</summary>
    [Theory]
    [InlineData("float:left")]
    [InlineData("display:inline-block")]
    [InlineData("position:absolute")]
    public void Control_In_A_Box_There_That_Is_0px_Wide_It_Is_Gone(string box)
    {
        foreach (int beside in new[] { 120, 0 })
        {
            var page = new LayoutTestPage("300px");
            var link = Nested(page.Block, "display:inline-block", "display:inline");
            Styled(link, $"display:inline-block;width:{beside}px;height:10px");
            var image = Picture(Styled(link, "width:min-content;" + box), "img", "300x200", "max-width:100%");
            Lay(page);

            Assert.Equal((beside, "0,0"), (beside, SizeOf(image)));
        }
    }

    /// <summary>
    /// With size containment, <c>contain-intrinsic-width</c> is the natural width (CSS Containment 2 §3.2), and the box around can be
    /// narrower than that, too.
    /// </summary>
    [Theory]
    [InlineData("width:50%", "50 in 100", "30 in 60")]
    [InlineData("max-width:50%", "50 in 100", "30 in 60")]
    [InlineData("max-width:50%;width:80px", "40 in 80", "30 in 60")]
    [InlineData("max-width:50%;min-width:40px", "50 in 100", "40 in 60")]
    public void With_Size_Containment_It_Gives_Way_Too(string style, string in300, string in60)
    {
        foreach (string box in new[] { "float:left", "display:inline-block", "position:absolute", "display:inline-flex" })
        {
            foreach (string element in new[] { "img", "canvas" })
            {
                foreach (var (room, expected) in new[] { ("300px", in300), ("60px", in60) })
                {
                    var page = new LayoutTestPage(room);
                    Style(page.Block, "position:relative");
                    var around = Styled(page.Block, box);
                    var image = Picture(around, element, "300x200", "contain:size;contain-intrinsic-size:100px 50px;" + style);
                    Lay(page);

                    Assert.Equal((box, element, room, expected),
                        (box, element, room, $"{Rounded(Rectangle(image).Width)} in {Rounded(around.Size.Width)}"));
                }
            }
        }
    }

    /// <summary>
    /// An inline-block is as tall as a float in it (CSS2.1 §10.6.7), also where that is an image, which the host puts in an anonymous
    /// block. It was as tall as its padding.
    /// </summary>
    [Theory]
    [InlineData("float:left;max-width:100%", "0,0,200,136 4,4,192,128")]
    [InlineData("float:right;width:50%", "0,0,200,72 100,4,96,64")]
    [InlineData("float:left", "0,0,308,208 4,4,300,200")]
    [InlineData("float:left;position:absolute", "0,0,8,8 4,4,300,200")] // Positioned, it does not float (§9.7).
    public void An_Inline_Block_Is_As_Tall_As_An_Image_That_Floats_In_It(string style, string expected)
    {
        var page = new LayoutTestPage("200px");
        var around = Styled(page.Block, "display:inline-block;vertical-align:top;padding:4px");
        var image = Picture(around, "img", "300x200", style);
        Lay(page);

        Assert.Equal(expected, $"{Boxes(around)} {Boxes(image)}");
    }

    /// <summary>
    /// Lays an image and a <c>&lt;canvas&gt;</c> out in each of <paramref name="places"/>, in both directions, and compares their sizes, and
    /// how far they are from the start of the box they are in, with <paramref name="in200"/> where there are 200px for that, and with
    /// <paramref name="in120"/> in between, where there are 120px.
    /// </summary>
    private static void AssertInEach(Dictionary<string, string[]> places, string style, string natural, string in200, string? in120 = null,
        string[]? elements = null)
    {
        var wrong = new List<string>();

        foreach (var (place, boxes) in places)
        {
            foreach (string direction in new[] { "ltr", "rtl" })
            {
                foreach (string element in elements ?? ["img", "canvas"])
                {
                    var page = new LayoutTestPage("200px");
                    Style(page.Block, "direction:" + direction);
                    var box = Nested(page.Block, Array.ConvertAll(boxes, box => $"direction:{direction};{box}"));
                    var image = Picture(box, element, natural, $"direction:{direction};{style}");

                    if (places == HalvesOfARow)
                        Styled(box.ParentBox!, $"direction:{direction};{boxes[^1]}");

                    foreach (string room in in120 is null ? ["200px"] : new[] { "200px", "120px", "200px" })
                    {
                        page.Block.Width = room;
                        Lay(page);

                        string expected = room == "200px" ? in200 : in120!;
                        string actual = Describe(box, image, direction);

                        if (actual != expected)
                            wrong.Add($"{element} in {place}, {direction}, {room}: {actual}, not {expected}");
                    }
                }
            }
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }

    /// <summary>
    /// An element with an image in <paramref name="parent"/>, after what it holds, of the <paramref name="natural"/> size, as
    /// <c>300x200</c>. It is a block unless <paramref name="style"/> says otherwise.
    /// </summary>
    private static CssBox Picture(CssBox parent, string element, string natural, string style)
    {
        var tag = new HtmlTag(element, isSingle: true, new Dictionary<string, string> { ["src"] = natural });
        var url = new Uri("file:///compressible-image.html");
        CssBox box = element == "img" ? new CssBoxImage(parent, tag, url) : new CssBox(parent, tag, url);

        if (element == "canvas" && natural.Split('x') is [var width, var height])
            box.IntrinsicReplacedSize = new SizeF(int.Parse(width), int.Parse(height));

        Style(box, "display:block;" + style);
        return box;
    }

    /// <summary>Boxes in one another in <paramref name="parent"/>, one with each of <paramref name="styles"/>, and the innermost of them.</summary>
    private static CssBox Nested(CssBox parent, params string[] styles) => styles.Aggregate(parent, Styled);

    /// <summary>Prepares the page as the host does, which puts a block-level image in an anonymous block, and lays it out.</summary>
    private static void Lay(LayoutTestPage page)
    {
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);
        page.Layout();
    }

    /// <summary>The size of the image, the width of the box, and how far the image is from the box's start, where it is not there.</summary>
    private static string Describe(CssBox box, CssBox image, string direction)
    {
        RectangleF outer = box.Bounds, inner = Rectangle(image);
        string start = Rounded(direction == "rtl" ? outer.Right - inner.Right : inner.Left - outer.Left);
        string size = $"{Rounded(inner.Width)}x{Rounded(inner.Height)} in {Rounded(outer.Width)}";

        return start == "0" ? size : $"{size} at {start}";
    }

    private static string SizeOf(CssBox image) => $"{Rounded(Rectangle(image).Width)},{Rounded(Rectangle(image).Height)}";

    private static string Place(CssBox image) =>
        $"{Rounded(Rectangle(image).Left)},{Rounded(Rectangle(image).Top)},{SizeOf(image)}";

    /// <summary>The border box a script reads: that of the box, or where it is inline, its rectangle on the line.</summary>
    private static RectangleF Rectangle(CssBox box) =>
        box.Bounds is { Width: 0, Height: 0 } && box.Rectangles.Count > 0 ? box.Rectangles.Values.Single() : box.Bounds;
}
