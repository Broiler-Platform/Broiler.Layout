using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A float among a block's text that does not fit beside the line before it goes right below that line (CSS 2.1 §9.5.1),
/// whatever height the block has and however it is laid out, and the text goes on beside the line, and below it beside the
/// float.
/// </summary>
/// <remarks>
/// <para>
/// The float went below where the flow had ended the line. For the block's last line that was taken after the flow had taken
/// up the <c>height</c> of the block, and the float went to the bottom of the block; or, in an absolutely positioned block,
/// after it had gone back to where the lines begin, and the float went beside the line. And it is before vertical alignment
/// places what is on the line. The float goes below where the line ends after that now.
/// </para>
/// <para>
/// A float right below a line touches that line, and one as tall as a line touches the next. The engine keeps the place of a
/// box in single precision, and took such a float for beside the line where rounding had the two overlap.
/// </para>
/// <para>
/// Every place here is the one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px wide, and a
/// line 16px tall where it is not given another height. The blocks are 500px wide, and most begin with 28 characters, which
/// leave 276px of their line.
/// </para>
/// </remarks>
public sealed class FloatBelowItsLineTests
{
    private const string Text = "that inline box inline a box";

    /// <summary>
    /// The float is below the line, 16px down. With <c>height: 200px</c> it was 200px down.
    /// </summary>
    [Theory]
    [InlineData("height:200px", "left", "0,16")]
    [InlineData("height:200px", "right", "150,16")]
    [InlineData("", "left", "0,16")]
    [InlineData("", "right", "150,16")]
    [InlineData("min-height:200px", "left", "0,16")]
    [InlineData("min-height:200px", "right", "150,16")]
    [InlineData("height:16px", "left", "0,16")]
    [InlineData("height:8px", "left", "0,16")]
    [InlineData("height:0", "left", "0,16")]
    [InlineData("max-height:8px", "left", "0,16")]
    [InlineData("height:50%", "left", "0,16")]
    [InlineData("height:220px;padding:10px;box-sizing:border-box", "right", "130,16")]
    public void The_Height_Of_The_Block_Does_Not_Move_The_Float(string height, string side, string place)
    {
        var block = Lay($"<section style='display:block;height:400px'><div style='{height}'>{Text}{Float(side, 350, 10)}</div></section>");

        Assert.Equal(place, Floats(block));
        Assert.Equal($"0,0 {Text}", Lines(block));
    }

    /// <summary>
    /// What comes after the float in a block with a height goes on beside the line, and then beside the float.
    /// </summary>
    [Theory]
    [InlineData("{left 350x10} after",
        "0,16", "0,0 that inline box inline a box after")]
    [InlineData("{left 350x40} and text after it that goes on below the line, beside the float and then below it",
        "0,16", "0,0 that inline box inline a box and text after it that goes on | 350,16 below the line, | 350,32 beside the float | 350,48 and then below it")]
    [InlineData("{right 350x40} and text after it that goes on below the line, beside the float and then below it",
        "150,16", "0,0 that inline box inline a box and text after it that goes on | 0,16 below the line, | 0,32 beside the float | 0,48 and then below it")]
    [InlineData(" that inline box inline a box that inline box inline a box{left 450x40} after",
        "0,32", "0,0 that inline box inline a box that inline box inline a box that | 0,16 inline box inline a box after")]
    [InlineData("{left 350x10}{right 350x10} after",
        "0,16 150,26", "0,0 that inline box inline a box after")]
    [InlineData("{left 350x10} and text after it that inline box inline a box{right 350x10} after",
        "0,16 150,32", "0,0 that inline box inline a box and text after it that inline box | 350,16 inline a box after")]
    [InlineData(" <span>in a span{left 350x10} and</span> after",
        "0,16", "0,0 that inline box inline a box in a span and after")]
    [InlineData("{left 200x10} after", // Fits, and is beside the line.
        "0,0", "200,0 that inline box inline a box after")]
    public void The_Text_After_The_Float_Goes_On_Beside_The_Line(string content, string floats, string lines)
    {
        foreach (string side in new[] { "left", "right" })
        {
            foreach (var (width, height) in new[] { (200, 10), (350, 10), (350, 40), (450, 40) })
                content = content.Replace($"{{{side} {width}x{height}}}", Float(side, width, height));
        }

        var block = Lay($"<div style='height:200px'>{Text}{content}</div>");

        Assert.Equal(floats, Floats(block));
        Assert.Equal(lines, Lines(block));
    }

    /// <summary>
    /// The float is below the line in every kind of box that lays out lines of its own. It was at the bottom of a box with a
    /// height; and in an absolutely positioned box, with a height or without, it began beside the line and went to where the
    /// text ended that wrapped there, 48px down.
    /// </summary>
    [Theory]
    [InlineData("<div style='height:200px'>{0}</div>")]
    [InlineData("<div style='height:200px;overflow:hidden'>{0}</div>")]
    [InlineData("<div style='height:200px;overflow:auto'>{0}</div>")]
    [InlineData("<div style='height:20px;overflow:scroll'>{0}</div>")]
    [InlineData("<div style='height:200px;display:flow-root'>{0}</div>")]
    [InlineData("<div style='height:200px;float:left;width:500px'>{0}</div>")]
    [InlineData("<div style='height:200px;position:relative;top:7px'>{0}</div>")]
    [InlineData("<div style='height:200px;position:absolute;width:500px'>{0}</div>")]
    [InlineData("<div style='position:absolute;width:500px'>{0}</div>")]
    [InlineData("<div style='position:absolute;width:500px;top:30px;left:20px'>{0}</div>")]
    [InlineData("<div style='position:absolute;width:500px;bottom:30px;right:20px'>{0}</div>")]
    [InlineData("<div style='position:absolute;width:500px;top:30px;bottom:30px'>{0}</div>")]
    [InlineData("<div style='height:200px;position:fixed;width:500px;top:30px;left:20px'>{0}</div>")]
    [InlineData("<div style='height:200px;display:inline-block;width:500px'>{0}</div>")]
    [InlineData("<section style='display:block'>text <div style='position:absolute;display:inline-block;width:500px'>{0}</div></section>")]
    [InlineData("<section style='display:table;width:500px'><p style='display:table-row'><div style='height:200px;display:table-cell'>{0}</div></p></section>")]
    [InlineData("<section style='display:flex'><div style='height:200px;width:500px'>{0}</div></section>")]
    [InlineData("<section style='display:flex;flex-direction:column'><div style='height:200px'>{0}</div></section>")]
    [InlineData("<section style='display:grid'><div style='height:200px'>{0}</div></section>")]
    public void The_Float_Is_Below_Its_Line_In_Every_Kind_Of_Box(string box)
    {
        var block = Lay(box.Replace("{0}", $"{Text}{Float("left", 450, 40)} after"));

        Assert.Equal("0,16", Floats(block));
        Assert.Equal($"0,0 {Text} after", Lines(block));
    }

    /// <summary>
    /// Floats right after the last word are below its line, one beside the other, in a box of 200px by 120px with lines of 20px.
    /// They were at the bottom of the box, 120px down. Those with something below their line after them, as text, a line break
    /// or a block, were in their place already, and so was one that fits beside the line.
    /// </summary>
    [Theory]
    [InlineData("aaaa bbbb cccc dddd eeee{F}", "170,20", "0,2 aaaa bbbb cccc dddd eeee")]
    [InlineData("aaaa bbbb cccc dddd eeee ffff gggg hhhh iiii jjjj{F}", "170,40", "0,2 aaaa bbbb cccc dddd eeee | 0,22 ffff gggg hhhh iiii jjjj")]
    [InlineData("aaaa bbbb cccc dddd eeee{F}{F}", "170,20 140,20", "0,2 aaaa bbbb cccc dddd eeee")]
    [InlineData("aaaa bbbb cccc dddd eeee{F} ff", "170,20", "0,2 aaaa bbbb cccc dddd eeee | 0,22 ff")]
    [InlineData("aaaa bbbb cccc dddd eeee{F}<br>ff", "170,20", "0,2 aaaa bbbb cccc dddd eeee | 0,22 ff")]
    [InlineData("aaaa bbbb cccc dddd eeee{F}<div>ff</div>", "170,20", "0,2 aaaa bbbb cccc dddd eeee | 0,22 ff")]
    [InlineData("aaaa bbbb cccc{F}", "170,0", "0,2 aaaa bbbb cccc")]
    public void Floats_After_The_Last_Word_Are_Below_Its_Line(string content, string floats, string lines)
    {
        foreach (string box in new[]
        {
            "<div style='{0}'>{1}</div>",
            "<div style='{0};display:inline-block'>{1}</div>",
            "<section style='display:flex'><div style='{0}'>{1}</div></section>",
            "<section style='display:table'><p style='display:table-row'><div style='{0};display:table-cell'>{1}</div></p></section>",
        })
        {
            var block = Lay(string.Format(box, "width:200px;height:120px;line-height:20px", content.Replace("{F}", Float("right", 30, 20))));

            Assert.Equal(floats, Floats(block));
            Assert.Equal(lines, Lines(block));
        }
    }

    /// <summary>
    /// The next block begins where the height of the box ends, and its line has the whole width. A block that goes below the
    /// floats was 140px down, below the one at the bottom of the box, and the last word of any other wrapped beside that float.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("clear:both")]
    [InlineData("overflow:hidden")]
    public void The_Next_Block_Begins_Where_The_Height_Ends(string style)
    {
        const string Line = "aaaa bbbb cccc dddd eeee";
        var block = Lay($"<div style='width:200px;height:120px;line-height:20px'>{Line}{Float("right", 30, 20)}</div>"
            + $"<div style='width:200px;line-height:20px;{style}'>{Line}</div>");
        var next = block.ParentBox!.Boxes[^1];

        Assert.Equal("0,120", Place(block, next.Location.X, next.Location.Y));
        Assert.Equal($"0,2 {Line}", Lines(next));
    }

    /// <summary>
    /// The line ends below the lowest box on it, wherever vertical alignment puts that, and whether it comes before the float
    /// or after it. Below a 30px box aligned <c>bottom</c>, the float was 44px down, and below text lowered by 10px it was
    /// 16px down, over the text.
    /// </summary>
    [Theory]
    [InlineData("<span style='display:inline-block;width:20px;height:30px;vertical-align:bottom'></span>", "0,30")]
    [InlineData("<span style='display:inline-block;width:20px;height:30px;vertical-align:middle'></span>", "0,30")]
    [InlineData("<span style='display:inline-block;width:20px;height:30px;vertical-align:top'></span>", "0,30")]
    [InlineData("<span style='vertical-align:-10px'>low</span>", "0,26")]
    [InlineData("<span style='vertical-align:10px'>high</span>", "0,26")]
    [InlineData("<span style='vertical-align:sub'>sub</span>", "0,20.2")]
    [InlineData("<span style='line-height:40px'>tall</span>", "0,40")]
    public void The_Float_Is_Below_The_Lowest_Box_On_Its_Line(string box, string place)
    {
        foreach (string height in new[] { "", "height:200px", "position:absolute;width:500px" })
        {
            Assert.Equal(place, Floats(Lay($"<div style='{height}'>{Text} {box}{Float("left", 450, 40)} after</div>")));
            Assert.Equal(place, Floats(Lay($"<div style='{height}'>{Text}{Float("left", 450, 40)} {box} after</div>")));
        }
    }

    /// <summary>
    /// A cell is as tall as its content for its <c>vertical-align</c> where the float ends, 56px down, and not where its
    /// <c>height</c> does. The content stayed at the top of the cell, with the float 200px down.
    /// </summary>
    [Theory]
    [InlineData("top", "0,16", "0,0")]
    [InlineData("middle", "0,88", "0,72")]
    [InlineData("bottom", "0,160", "0,144")]
    public void A_Cell_Aligns_The_Line_With_The_Float_Below_It(string align, string place, string line)
    {
        var cell = Lay("<section style='display:table;width:500px'><p style='display:table-row'>"
            + $"<div style='height:200px;display:table-cell;vertical-align:{align}'>{Text}{Float("left", 350, 40)} after</div></p></section>");

        Assert.Equal(place, Floats(cell));
        Assert.Equal($"{line} {Text} after", Lines(cell));
    }

    /// <summary>
    /// The line is not beside the float below it, where its bottom is not a whole number of pixels down. After one line of
    /// 18.4px, the text wrapped beside the float, and the float went to where the text ended, 73.6px down.
    /// </summary>
    [Theory]
    [InlineData("16.3px", 1, "0,16.3", "0,0")]
    [InlineData("17.6px", 1, "0,17.6", "0,0")]
    [InlineData("18.4px", 1, "0,18.4", "0,1")]
    [InlineData("22.4px", 1, "0,22.4", "0,3")]
    [InlineData("16.3px", 2, "0,32.6", "0,16.3")]
    [InlineData("18.4px", 2, "0,36.8", "0,19.4")]
    [InlineData("16.1px", 3, "0,48.3", "0,32.2")]
    [InlineData("19.2px", 3, "0,57.6", "0,39.4")]
    public void A_Line_Is_Not_Beside_The_Float_Right_Below_It(string lineHeight, int lines, string place, string lastLine)
    {
        // Each line after the first takes the last 23 characters of one text, and all of another.
        string text = string.Join(" ", Enumerable.Repeat(Text, (2 * lines) - 1));

        foreach (string height in new[] { "", "height:200px" })
        {
            var block = Lay($"<div style='line-height:{lineHeight};{height}'>{text}{Float("left", 450, 40)} after</div>");

            Assert.Equal(place, Floats(block));
            Assert.Equal($"{lastLine} {(lines == 1 ? Text : "inline box inline a box")} after", Lines(block).Split(" | ")[^1]);
        }
    }

    /// <summary>
    /// The second line begins where a float of one line ends, and has the whole width of the block. It was beside the float,
    /// 100px in, where rounding had the float reach a millionth of a pixel into it.
    /// </summary>
    [Theory]
    [InlineData("16.1px", "left", "100,0", "0,16.1")]
    [InlineData("16.1px", "right", "0,0", "0,16.1")]
    [InlineData("17.6px", "left", "100,0", "0,17.6")]
    [InlineData("17.6px", "right", "0,0", "0,17.6")]
    [InlineData("18.4px", "left", "100,1", "0,19.4")]
    [InlineData("20.8px", "left", "100,2", "0,22.8")]
    public void A_Line_Is_Not_Beside_A_Float_That_Ends_Where_It_Begins(string lineHeight, string side, string first, string second)
    {
        var block = Lay($"<div style='line-height:{lineHeight}'><div style='float:{side};width:100px'>a label</div>"
            + "text beside a label that is as tall as one line of it goes on below the label</div>");

        Assert.Equal($"{first} text beside a label that is as tall as one line of | {second} it goes on below the label", Lines(block));
    }

    /// <summary>
    /// Nor is the float below the line beside one that ends where the line does: it is at the side of the block. Below lines
    /// of 17.6px it was 200px in, next to the label.
    /// </summary>
    [Theory]
    [InlineData("16.1px", "left", "0,0 0,16.1", "200,0")]
    [InlineData("17.6px", "left", "0,0 0,17.6", "200,0")]
    [InlineData("17.6px", "right", "300,0 250,17.6", "0,0")]
    [InlineData("18.4px", "left", "0,0 0,18.4", "200,1")]
    public void The_Float_Is_Not_Beside_One_That_Ends_With_Its_Line(string lineHeight, string side, string places, string line)
    {
        foreach (string height in new[] { "", "height:200px" })
        {
            var block = Lay($"<div style='line-height:{lineHeight};{height}'>{Text}<div style='float:{side};width:200px'>a label</div>"
                + $"<div style='float:{side};width:250px'>below the line</div> after</div>");

            Assert.Equal(places, Floats(block));
            Assert.Equal($"{line} {Text} after", Lines(block));
        }
    }

    /// <summary>Lays <paramref name="markup"/> out in 500px, and returns the box of the first <c>div</c> in it.</summary>
    private static CssBox Lay(string markup)
    {
        var page = new LayoutTestPage("500px");
        var box = MarkupBoxes.Find(MarkupBoxes.Add(page.Block, markup), "div");
        page.Layout();
        return box;
    }

    private static string Float(string side, int width, int height) =>
        $"<div style='float:{side};width:{width}px;height:{height}px'></div>";

    /// <summary>Where the floats in <paramref name="block"/> are, each as <c>left,top</c> from its content box.</summary>
    private static string Floats(CssBox block) =>
        string.Join(" ", FloatsIn(block).Select(box => Place(block, box.Location.X, box.Location.Y)));

    private static IEnumerable<CssBox> FloatsIn(CssBox box) =>
        box.Boxes.SelectMany(child => child.Float == CssConstants.None ? FloatsIn(child) : [child]);

    /// <summary>
    /// The lines of <paramref name="block"/>, each as where its first word is, <c>left,top</c> from the block's content box, and
    /// its words. The words in floats are left out.
    /// </summary>
    private static string Lines(CssBox block)
    {
        var inFloats = FloatsIn(block).SelectMany(MarkupBoxes.WordsIn).ToHashSet();
        var lines = new List<string>();
        double top = double.NaN;

        foreach (var word in MarkupBoxes.WordsIn(block).Where(word => !inFloats.Contains(word)))
        {
            if (Math.Abs(word.Top - top) < 0.05)
                lines[^1] += " " + word.Text;
            else
                lines.Add($"{Place(block, word.Left, word.Top)} {word.Text}");

            top = word.Top;
        }

        return string.Join(" | ", lines);
    }

    private static string Place(CssBox block, double left, double top) =>
        $"{LayoutTestPage.Rounded(left - block.ClientLeft)},{LayoutTestPage.Rounded(top - block.ClientTop)}";
}
