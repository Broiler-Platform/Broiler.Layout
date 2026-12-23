using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS 2.1 §9.5, §16.2: a float beside a line shortens it, and the line is aligned in the room that is left.
/// </summary>
/// <remarks>
/// <para>
/// A right-aligned, centred or right-to-left line was aligned in the whole width of its block, also where a float at its
/// right had taken part of that, and was drawn over the float. Beside a left float it was where it belongs, and a justified
/// line was beside either (<see cref="JustifiedLineTests"/>).
/// </para>
/// <para>
/// <c>228-300</c> is where the words on a line start and end, from the left of the block, which is 500px wide where a test
/// says nothing else; lines are apart by a bar. All of it is measured in Chromium 159 on the same markup, in a font like the
/// one here: 8px a character, in lines of 16px.
/// </para>
/// </remarks>
public sealed class AlignedLineBesideFloatTests
{
    /// <summary>In a block of 500px, from 300px on, and beside the first three lines.</summary>
    private const string RightFloat = "<div style='float:right;width:200px;height:40px'></div>";

    private const string LeftFloat = "<div style='float:left;width:200px;height:40px'></div>";

    /// <summary>100px wide, and below it, from 20px down, one that is 250px wide.</summary>
    private const string TwoFloats = "<div style='float:right;width:100px;height:20px'></div>"
        + "<div style='float:right;clear:right;width:250px;height:60px'></div>";

    /// <summary>The words were at 428-500, on the float, and centred at 214-286.</summary>
    [Theory]
    [InlineData("<div style='text-align:right'>" + RightFloat + "some text</div>", "228-300")]
    [InlineData("<div style='text-align:center'>" + RightFloat + "some text</div>", "114-186")]
    [InlineData("<div style='text-align:end'>" + RightFloat + "some text</div>", "228-300")]
    [InlineData("<div style='text-align:right'>some text" + RightFloat + "</div>", "228-300")]
    [InlineData("<div style='text-align:right'><span>some " + RightFloat + "text</span></div>", "228-300")]
    [InlineData("<div>" + RightFloat + "<div style='text-align:right'>some text</div></div>", "228-300")]
    [InlineData("<div style='direction:rtl'>" + RightFloat + "some text</div>", "228-300")]
    [InlineData("<div style='direction:rtl;text-align:center'>" + RightFloat + "some text</div>", "114-186")]
    [InlineData("<div style='text-align:-webkit-center'>" + RightFloat + "some text</div>", "114-186")]
    [InlineData("<div style='text-align:justify;text-align-last:right'>" + RightFloat + "some text</div>", "228-300")]
    public void A_Line_Is_Aligned_Beside_A_Right_Float(string markup, string line) => AssertLines(line, markup);

    /// <summary>
    /// Controls, which pass before and after: beside a left float the line ends where its block does, and so it does in a
    /// block that ends before the float.
    /// </summary>
    [Theory]
    [InlineData("<div style='text-align:right'>" + LeftFloat + "some text</div>", "428-500")]
    [InlineData("<div style='text-align:center'>" + LeftFloat + "some text</div>", "314-386")]
    [InlineData("<div style='direction:rtl'>" + LeftFloat + "some text</div>", "428-500")]
    [InlineData("<div>" + RightFloat + "<div style='text-align:right;margin-right:250px'>some text</div></div>", "178-250")]
    [InlineData("<div>" + RightFloat + "<div style='text-align:right;overflow:hidden'>some text</div></div>", "228-300")]
    public void Control_A_Line_That_No_Float_Shortens_At_Its_Right(string markup, string line) => AssertLines(line, markup);

    /// <summary>Below the float a line has the width of the block again. All four were aligned in that.</summary>
    [Theory]
    [InlineData("text-align:right", "28-100 | 28-100 | 28-100 | 228-300")]
    [InlineData("text-align:center", "14-86 | 14-86 | 14-86 | 114-186")]
    [InlineData("direction:rtl", "28-100 | 28-100 | 28-100 | 228-300")]
    public void Each_Line_Has_The_Room_There_Is_At_Its_Height(string style, string lines) =>
        AssertLines(lines, $"<div style='{style}'>{RightFloat}aaaa bbbb cccc dddd eeee ffff gggg hhhh</div>", "300px");

    /// <summary>
    /// The room is what is left between all the floats beside the line, and their margins. The words were at 264-336 between the
    /// two, and at 428-500.
    /// </summary>
    [Theory]
    [InlineData("center", "<div style='float:left;width:100px;height:40px'></div><div style='float:right;width:150px;height:40px'></div>", "189-261")]
    [InlineData("right", "<div style='float:right;width:100px;height:40px'></div><div style='float:right;width:120px;height:40px'></div>", "208-280")]
    [InlineData("right", "<div style='float:right;width:150px;height:40px;margin:5px 7px 9px 11px'></div>", "260-332")]
    public void All_The_Floats_Beside_The_Line_Count(string textAlign, string floats, string line) =>
        AssertLines(line, $"<div style='text-align:{textAlign}'>{floats}some text</div>");

    /// <summary>
    /// A line that ends where a float starts, or starts where one ends, is not beside it (<see cref="FloatBelowItsLineTests"/>),
    /// and is aligned in the whole width. The first float is on the second line. The other holds two lines itself, the first
    /// two here, and is beside two of the four after them.
    /// </summary>
    [Theory]
    [InlineData("aaaa bbbb cccccccccccccccc<div style='float:right;width:60px;height:30px'></div> dd", "128-200 | 12-140 | 124-140")]
    [InlineData("<div style='float:right;width:60px'>one two three</div>aaaa bbbb cccccccccccccccc dddd eeee ffffffffffffffff",
        "144-200 | 160-200 | 68-140 | 12-140 | 128-200 | 72-200")]
    public void A_Line_That_Only_Touches_A_Float_Is_Aligned_In_The_Whole_Width(string content, string lines) =>
        AssertLines(lines, $"<div style='text-align:right;line-height:18.4px'>{content}</div>", "200px");

    /// <summary>
    /// A line with more on it than fits beside the float is not aligned (CSS Text 3 §7.1), and runs over the float from the
    /// left. As the block has room for it, it was moved: to 148-500, and centred to 74-426.
    /// </summary>
    [Theory]
    [InlineData("right")]
    [InlineData("center")]
    public void A_Line_Too_Long_For_The_Room_Is_Not_Aligned(string textAlign) =>
        AssertLines("0-352", $"<div style='text-align:{textAlign};white-space:nowrap'>{RightFloat}aaaa bbbb cccc dddd eeee ffff gggg hhhh iiii</div>");

    /// <summary>
    /// The words of a right-to-left line start against the float also where something after them reaches past the left end of
    /// the line: the spaces that <c>pre-wrap</c> keeps, ten here, or an empty box with 30px of padding. They started at the
    /// right of the block, on the float.
    /// </summary>
    [Theory]
    [InlineData("white-space:pre-wrap", 60, "אבגד הוזח          ", "68-140")]
    [InlineData("", 120, "אבגדהוזח <span style='padding-left:30px'></span>", "16-80")]
    public void A_Right_To_Left_Line_Overflows_At_Its_Left(string style, int width, string content, string line) =>
        AssertLines(line, $"<div style='direction:rtl;{style}'><div style='float:right;width:{width}px;height:40px'></div>{content}</div>", "200px");

    /// <summary>What is in an inline-block goes with it, and it goes with the line. It was at 460px, on the float.</summary>
    [Fact]
    public void An_Inline_Block_Is_Aligned_Beside_The_Float()
    {
        const string Markup = $"<div style='text-align:right'>{RightFloat}abcd <span style='display:inline-block'>ef gh</span></div>";

        var page = new LayoutTestPage("500px");
        MarkupBoxes.Add(page.Block, Markup);
        page.Layout();

        Assert.Equal((260, 40), LayoutTestPage.Place(page.Block, MarkupBoxes.Find(page.Block, "span")));
        AssertLines("220-252 | 260-300", Markup);
    }

    /// <summary>
    /// An absolutely positioned box with neither <c>left</c> nor <c>right</c> is at its place on the line (CSS 2.1 §10.3.7),
    /// and goes where the line goes. The number is where it starts: it is 20px wide, and to the left of its place on a
    /// right-to-left line. In the last, padding keeps the words from the place, and it is no further right than the line
    /// starts. Each was 200px further right, on the float.
    /// </summary>
    [Theory]
    [InlineData("text-align:right", "abcd *", 300)]
    [InlineData("direction:rtl", "אבגד הוזח *", 208)]
    [InlineData("direction:rtl", "*<b style='padding-left:20px'>אבגד</b>", 280)]
    public void A_Positioned_Box_Keeps_Its_Place_On_The_Line(string style, string content, double left)
    {
        var page = new LayoutTestPage("500px");
        MarkupBoxes.Add(page.Block, $"<div style='position:relative;{style}'>{RightFloat}"
            + content.Replace("*", "<span style='position:absolute;width:20px;height:10px'></span>") + "</div>");
        page.Layout();

        Assert.Equal((left, 20), LayoutTestPage.Place(page.Block, MarkupBoxes.Find(page.Block, "span")));
    }

    /// <summary>
    /// A line of words in a box with <c>line-height: 40px</c> is 40px tall, and beside the second float as well. The flow
    /// has kept them clear of it, and aligned by the 16px of the block's own lines they would be on it, up to 400px.
    /// </summary>
    [Theory]
    [InlineData("text-align:right", 40, "178-250")]
    [InlineData("text-align:center", 40, "89-161")]
    [InlineData("direction:rtl", 40, "178-250")]
    [InlineData("text-align:justify;text-align-last:justify", 40, "0-250")]
    [InlineData("text-align:right", 16, "328-400")]
    public void A_Taller_Line_Is_Beside_A_Float_That_Starts_Further_Down(string style, int lineHeight, string line) =>
        AssertLines(line, $"<div style='{style}'>{TwoFloats}<span style='line-height:{lineHeight}px'>some text</span></div>");

    /// <summary>
    /// The words of a box out of the flow, as a <c>::before</c> with a <c>position</c> has them, make the line no taller.
    /// </summary>
    [Fact]
    public void A_Box_Out_Of_The_Flow_Makes_The_Line_No_Taller()
    {
        var page = new LayoutTestPage("500px");
        MarkupBoxes.Add(page.Block, $"<div style='text-align:right'>{TwoFloats}<b style='position:absolute;line-height:40px'></b>some text</div>");
        var before = MarkupBoxes.Find(page.Block, "b");
        before.Text = "x".AsMemory();
        before.ParseToWords();
        page.Layout();

        Assert.Equal([328, 368], MarkupBoxes.WordsIn(page.Block).Where(word => word.OwnerBox != before).Select(word => word.Left));
    }

    private static void AssertLines(string expected, string markup, string width = "500px") =>
        Assert.Equal(expected, MarkupBoxes.Lines(markup, width));
}
