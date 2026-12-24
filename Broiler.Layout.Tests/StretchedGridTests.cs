using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;
using static Broiler.Layout.Tests.MarkupBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// The rows of a grid that a flex row stretches share the height that gives it, and what is in it is aligned in that. The
/// height counts as definite (CSS Flexbox §9.8).
/// </summary>
/// <remarks>
/// <para>
/// The grid was as tall as its line, but its rows stayed as tall as their content: the last row of a card, with
/// <c>grid-template-rows: auto 1fr auto</c>, did not stand at the bottom beside a taller card, and <c>align-items: center</c>
/// centred nothing in a bar.
/// </para>
/// <para>
/// All numbers are Chromium 159's. Serialized, because the cost test takes <c>LayoutWorkTrace</c>'s process-wide latch.
/// </para>
/// </remarks>
[Collection(nameof(FlexItemPercentageTests))]
public sealed class StretchedGridTests
{
    private const string Card = "<div id='card' style='display:grid;width:90px;grid-template-rows:20px 1fr 20px'>"
        + "<div id='head'></div><div id='body'></div><div id='foot'></div></div>";

    /// <summary>A row gets its height from its own style, from what it is in, or from another item.</summary>
    [Theory]
    [InlineData("<div style='display:flex'>{0}<div style='height:140px'></div></div>")]
    [InlineData("<div style='display:flex;flex-wrap:wrap'>{0}<div style='height:140px'></div></div>")]
    [InlineData("<div style='display:inline-flex;vertical-align:top'>{0}<div style='height:140px'></div></div>")]
    [InlineData("<div style='display:flex;height:140px'>{0}</div>")]
    [InlineData("<div style='display:flex;min-height:140px'>{0}</div>")]
    [InlineData("<div style='display:flex;height:200px;max-height:140px'>{0}</div>")]
    [InlineData("<div style='display:flex'><div style='display:flex'>{0}</div><div style='height:140px'></div></div>")]
    [InlineData("<div style='display:flex;flex-direction:column;height:140px'><div style='display:flex;flex-grow:1'>{0}</div></div>")]
    [InlineData("<div style='display:grid;height:140px'><div style='display:flex'>{0}</div></div>")]
    [InlineData("<div style='position:relative;height:140px'><div style='position:absolute;top:0;bottom:0;display:flex'>{0}</div></div>")]
    public void The_Foot_Of_A_Card_Is_At_Its_Bottom(string row) =>
        AssertBoxes("0,0,90,140 0,0,90,20 0,20,90,100 0,120,90,20", row.Replace("{0}", Card));

    /// <summary>In a grid 50px wide beside a box 120px tall.</summary>
    [Theory]
    [InlineData("", "", "", "0,0,50,120 0,0,50,60 0,60,50,60")]
    [InlineData("", "height:20px", "height:20px", "0,0,50,120 0,0,50,20 0,60,50,20")]
    [InlineData("align-items:center", "height:20px", "height:20px", "0,0,50,120 0,20,50,20 0,80,50,20")]
    [InlineData("align-items:end", "height:20px", "", "0,0,50,120 0,50,50,20 0,120,50,0")]
    [InlineData("align-content:center", "height:20px", "height:20px", "0,0,50,120 0,40,50,20 0,60,50,20")]
    [InlineData("align-content:space-between", "height:20px", "height:20px", "0,0,50,120 0,0,50,20 0,100,50,20")]
    [InlineData("grid-template-rows:1fr 2fr", "", "", "0,0,50,120 0,0,50,40 0,40,50,80")]
    [InlineData("grid-template-rows:50% 25%", "", "", "0,0,50,120 0,0,50,60 0,60,50,30")]
    [InlineData("grid-template-rows:auto 1fr", "height:20px", "", "0,0,50,120 0,0,50,20 0,20,50,100")]
    [InlineData("grid-auto-rows:minmax(10px,1fr)", "", "", "0,0,50,120 0,0,50,60 0,60,50,60")]
    [InlineData("padding-top:10px;border-bottom-style:solid;border-bottom-width:10px", "", "", "0,0,50,120 0,10,50,50 0,60,50,50")]
    [InlineData("margin-top:20px", "", "", "0,20,50,100 0,20,50,50 0,70,50,50")]
    [InlineData("max-height:80px", "", "", "0,0,50,80 0,0,50,40 0,40,50,40")]
    public void Its_Rows_Share_Its_Height(string grid, string first, string second, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:flex'><div id='grid' style='display:grid;width:50px;{grid}'><div id='a' style='{first}'></div>"
            + $"<div id='b' style='{second}'></div></div><div style='height:120px'></div></div>");

    /// <summary>One that is not stretched is as tall as before, and one that a <c>min-height</c> makes taller has that.</summary>
    [Theory]
    [InlineData("align-self:flex-start", "0,0,50,20 0,0,50,20 0,20,50,0")]
    [InlineData("margin-bottom:auto", "0,0,50,20 0,0,50,20 0,20,50,0")]
    [InlineData("height:60px", "0,0,50,60 0,0,50,20 0,40,50,20")]
    [InlineData("min-height:150px", "0,0,50,150 0,0,50,20 0,85,50,65")]
    public void Control_A_Grid_That_Is_Not_Stretched(string grid, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:flex'><div id='grid' style='display:grid;width:50px;{grid}'><div id='a' style='height:20px'></div>"
            + "<div id='b'></div></div><div style='height:120px'></div></div>");

    /// <summary>
    /// What is in the items goes by the heights that they get: the last item of a column in one stands at its bottom, and an
    /// image fills it.
    /// </summary>
    [Theory]
    [InlineData("display:grid;grid-template-rows:1fr 20px", "<div></div><div id='a'></div>", "0,100,50,20")]
    [InlineData("display:flex;flex-direction:column", "<div style='flex-grow:1'></div><div id='a' style='height:20px'></div>", "0,100,50,20")]
    [InlineData("display:flex;align-items:center", "<div id='a' style='width:10px;height:20px'></div>", "0,50,10,20")]
    [InlineData("", "<div id='a' style='height:50%'></div>", "0,0,50,60")]
    [InlineData("", "<img id='a' src='100x50' style='display:block;width:100%;height:100%'></img>", "0,0,50,120")]
    [InlineData("position:relative", "<div id='a' style='position:absolute;bottom:0;width:10px;height:10px'></div>", "0,110,10,10")]
    public void So_Does_What_Is_In_Them(string item, string content, string expected)
    {
        string grid = $"<div id='grid' style='display:grid;width:50px'><div id='item' style='{item}'>{content}</div></div>";

        AssertBoxes("0,0,50,120 0,0,50,120 " + expected, $"<div style='display:flex'>{grid}<div style='height:120px'></div></div>");
        AssertBoxes("0,0,50,120 0,0,50,120 " + expected, $"<div style='display:flex;height:120px'>{grid}</div>");
    }

    /// <summary>
    /// A logo in the grid of a link in a bar is centred, and keeps its size with <c>max-height: 100%</c>: its row is as tall
    /// as it is.
    /// </summary>
    [Theory]
    [InlineData("40x20", "", "0,0,40,60 0,20,40,20")]
    [InlineData("40x20", "max-height:100%", "0,0,40,60 0,20,40,20")]
    [InlineData("200x100", "max-height:100%", "0,0,200,60 0,0,200,100")]
    public void A_Logo_In_A_Link_Is_Centred(string size, string logo, string expected) =>
        AssertBoxes(expected,
            "<div style='display:flex;height:60px'><a id='link' style='display:grid;align-items:center'>"
            + $"<img id='logo' src='{size}' style='display:block;{logo}'></img></a></div>");

    /// <summary>
    /// <c>align-content</c> moves what is in a block, too, in the height that a row stretches it to. It moved it only in one
    /// with a <c>height</c> of its own.
    /// </summary>
    [Theory]
    [InlineData("center", "0,0,50,120 0,50,50,20")]
    [InlineData("end", "0,0,50,120 0,100,50,20")]
    [InlineData("space-between", "0,0,50,120 0,0,50,20")]
    [InlineData("center;align-self:flex-start", "0,0,50,20 0,0,50,20")]
    public void Align_Content_Moves_What_Is_In_A_Block(string alignment, string expected)
    {
        string item = $"<div id='item' style='width:50px;align-content:{alignment}'><div id='a' style='height:20px'></div></div>";

        AssertBoxes(expected, $"<div style='display:flex'>{item}<div style='height:120px'></div></div>");
        AssertBoxes(expected, $"<div style='display:flex;height:120px'>{item}</div>");
    }

    /// <summary>
    /// An item that is as tall as its row already keeps the percentages in it as they were, where it is laid out again for a
    /// flex container in it: <c>max-height: 100%</c> refers to the 10px that its ratio gives it, and not to the 30px that it
    /// is tall by its content.
    /// </summary>
    [Fact]
    public void An_Item_With_A_Ratio_Keeps_Its_Percentages() =>
        AssertBoxes("0,0,20,30 0,0,20,10 0,0,5,10",
            "<div style='display:flex'><div id='item' style='width:20px;aspect-ratio:2/1'>"
            + "<div id='a' style='display:flex;max-height:100%'><div id='b' style='width:5px'></div><div style='height:30px'></div></div>"
            + "<div style='height:20px'></div></div></div>");

    /// <summary>So does <c>height: stretch</c> in a block, which browsers leave at <c>auto</c> unless the block gets another height.</summary>
    [Fact]
    public void An_Item_That_Is_As_Tall_Keeps_What_Is_In_It() =>
        AssertBoxes("0,0,50,30 0,0,50,20 0,20,50,10",
            "<div style='display:flex'><div id='item' style='width:50px'><div id='a' style='display:flex;flex-direction:column;height:stretch'>"
            + "<div style='flex-basis:20px'></div></div><div id='b' style='height:10px'></div></div></div>");

    /// <summary>But the rows of a grid are sized once more, for a <c>max-height</c> that leaves them less than their content.</summary>
    [Fact]
    public void A_Grid_That_Is_As_Tall_Sizes_Its_Rows() =>
        AssertBoxes("0,0,50,10 0,10,50,16 0,20,50,10",
            "<div style='display:flex'><div id='grid' style='display:grid;width:50px;max-height:10px;grid-auto-rows:minmax(10px,auto)'>"
            + "<div style='display:flex'><div style='display:flex'></div></div><div id='a' style='height:16px'></div><div id='b'></div></div></div>");

    /// <summary>Nothing is left waiting, and a second layout moves nothing, in random rows with grids.</summary>
    [Fact(Timeout = 600000)]
    public void Random_Nests_Are_Settled_After_One_Layout()
    {
        for (int seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var page = new LayoutTestPage("200px");
            Fill(page.Block, random, depth: 0);

            page.Layout();
            page.AssertNothingWaits($" in the page of seed {seed}");
        }
    }

    private static void Fill(CssBox parent, Random random, int depth)
    {
        string Any(params string[] values) => values[random.Next(values.Length)];

        for (int count = depth == 0 ? 1 : random.Next(1, 4); count > 0; count--)
        {
            var box = Styled(parent, Any("display:flex;", "display:flex;", "display:flex;flex-direction:column;", "display:grid;", "display:grid;", "")
                + Any("grid-template-rows:auto 1fr;", "grid-template-rows:50% auto;", "align-content:center;", "align-items:center;", "", "")
                + Any("height:100px;", "height:50%;", "min-height:50px;", "max-height:50px;", "", "", "", "")
                + Any("flex-grow:1;", "align-self:center;", "row-gap:10%;", "", "", ""));

            if (depth < 5 && random.Next(4) > 0)
                Fill(box, random, depth + 1);
            else
                Styled(box, Any("width:10px;height:10px", "width:10px;height:50%", "height:30px", "position:absolute;bottom:0;height:50%"));
        }
    }

    /// <summary>
    /// Nested rows and grids take no more layouts than go with the square of how many there are, with something in each that
    /// makes the row taller. They would double with each, if what is in a grid was laid out in full each time that the grid is.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "display:grid")]
    [InlineData("display:flex", "display:grid;grid-template-rows:auto 1fr")]
    [InlineData("display:flex", "display:grid", "")]
    [InlineData("display:flex", "display:grid;align-items:center", "")]
    [InlineData("display:flex", "display:grid", "display:flex;flex-direction:column")]
    [InlineData("display:flex", "display:grid", "display:flex;flex-direction:column;height:100%")]
    [InlineData("display:flex", "", "display:grid")]
    [InlineData("display:flex;flex-wrap:wrap", "display:grid")]
    [InlineData("display:flex;height:800px", "display:grid", "")]
    [InlineData("display:flex;height:800px;max-height:400px", "display:grid", "")]
    [InlineData("display:flex", "align-content:center")]
    public void Nests_Do_Not_Double_The_Work_Per_Level(params string[] level)
    {
        long Cost(int depth)
        {
            var page = new LayoutTestPage("800px");
            var parent = page.Block;

            for (int i = 0; i < depth; i++)
            {
                foreach (string style in level)
                {
                    if (parent.Display == "flex")
                        Styled(parent, $"width:5px;height:{100 + 20 * (depth - i)}px");

                    parent = Styled(parent, style);
                }
            }

            Styled(parent, "width:10px;height:10px");
            return FlexItemPercentageTests.BoxesLaidOut(page);
        }

        long some = Cost(6), more = Cost(12);

        Assert.True(more <= 4.2 * some, $"{some} boxes laid out for 6 levels, and {more} for 12");
    }
}
