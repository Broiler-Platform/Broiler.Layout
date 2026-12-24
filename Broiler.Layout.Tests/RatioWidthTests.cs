using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Sizing 4 §5: a <c>height</c>, a <c>min-height</c> or a <c>max-height</c> gives a box with an <c>aspect-ratio</c> a width
/// where it has none of its own, and a box around it that is as wide as its content counts that width.
/// </summary>
/// <remarks>
/// <para>
/// It counted what is in the box with the ratio instead: a float around one with <c>height: 50px; aspect-ratio: 2</c> and a 30px
/// block in it was 30px wide, and the box, 100px wide, ran out of it. In a column that centres its items, it began 35px left of
/// the column. With <c>min-height: 50px</c>, the box itself was 30px wide as well.
/// </para>
/// <para>
/// All sizes are those of Chromium 159. What is in a box is given as the size of a block, or as a text, whose characters are 8px
/// wide and whose lines are 16px tall. The ratio is 2 unless another is given.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(RatioWidthTests))]
[CollectionDefinition(nameof(RatioWidthTests), DisableParallelization = true)]
public sealed class RatioWidthTests
{
    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>Boxes as wide as what is in them, each the last of those that are in each other. The grids are apart.</summary>
    private static readonly string[][] AsWideAsTheirContent =
    [
        ["float:left"], ["display:inline-block"], ["position:absolute"],
        ["width:max-content"], ["width:min-content"], ["width:fit-content"],
        ["display:flex", ""], ["float:left;display:flex"], ["display:inline-flex"], ["float:left;display:flex;flex-wrap:wrap"],
        ["float:left;" + Column], ["float:left;" + Column + "align-items:center"],
        ["display:table", "display:table-row", "display:table-cell"],
    ];

    private static readonly string[][] Grids =
        [["display:inline-grid"], ["float:left;display:grid"], ["display:inline-grid;grid-template-columns:auto auto"]];

    /// <summary>
    /// The box with the ratio is as large as the one around it, whichever of the three it has. A percentage for its
    /// <c>width</c> is one of the width that is measured, and counts as <c>auto</c> there.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:50px", "30x5", "100x50")]
    [InlineData("height:50px;width:100%", "30x5", "100x50")]
    [InlineData("min-height:50px", "30x5", "100x50")]
    [InlineData("max-height:10px", "30x40", "20x10")]
    public void A_Box_As_Wide_As_Its_Content_Counts_The_Width_By_The_Ratio(string style, string content, string size)
    {
        // Browsers have a grid 30px wide around the last: see A_Grid_Counts_The_Content_Of_An_Item_That_Its_Row_Stretches.
        bool alsoInGrids = !style.StartsWith("max", StringComparison.Ordinal);

        foreach (string[] outer in (string[][])[.. AsWideAsTheirContent, .. alsoInGrids ? Grids : []])
        {
            var (around, box) = LayOut(outer, "aspect-ratio:2;" + style, content);

            Assert.Equal($"{outer[^1]}: {size} {size}", $"{outer[^1]}: {Size(around)} {Size(box)}");
            Assert.Equal(around.Location.X, box.Location.X, 1);
        }
    }

    /// <summary>
    /// Control, which passes before and after: a height that only comes from the content says nothing of the width. In
    /// Chromium, that goes for all of them but the grids, whose columns it sizes once more by the heights of their rows.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Height_From_The_Content_Does_Not_Count()
    {
        foreach (string[] outer in AsWideAsTheirContent)
            Assert.Equal($"{outer[^1]}: 30x40", $"{outer[^1]}: {Size(LayOut(outer, "aspect-ratio:2", "30x40").Around)}");
    }

    /// <summary>
    /// A row that stretches an item gives it its height, which leaves its content the least width that it has beside a
    /// <c>height</c>: the item is 20px wide, but the grid around it 30px. So is one with two columns, the second 0px wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "30x10")]
    [InlineData("align-self:stretch;overflow:hidden", "20x10")]
    [InlineData("align-self:start", "20x10")]
    [InlineData("min-width:0px", "20x10")]
    public void A_Grid_Counts_The_Content_Of_An_Item_That_Its_Row_Stretches(string item, string grid)
    {
        foreach (string[] outer in Grids)
        {
            var (around, box) = LayOut(outer, "aspect-ratio:2;max-height:10px;" + item, "30x40");
            Assert.Equal($"{outer[^1]}: {grid} 20x10", $"{outer[^1]}: {Size(around)} {Size(box)}");
        }
    }

    /// <summary>
    /// Control, which passes before and after: a percentage for the height of a grid item is one of its row, and not of the
    /// grid, and the row is as tall as the item is without it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:60px", "aspect-ratio:1/2", "56x60", "56x112")]
    [InlineData("height:120px;align-content:start", "aspect-ratio:2", "56x120", "56x28")]
    public void Control_A_Percentage_Of_A_Row_Is_None_Of_Its_Grid(string grid, string item, string size, string itemSize)
    {
        var (around, box) = LayOut(["float:left;display:grid;" + grid], "height:100%;" + item, "aaa bbb");
        Assert.Equal((size, itemSize), (Size(around), Size(box)));
    }

    /// <summary>
    /// With a <c>height</c>, the box is no narrower than its content, unless it scrolls or has a <c>min-width</c>, and its
    /// <c>min-height</c> and <c>max-height</c> hold the height. Without, they hold the width of its content through the ratio,
    /// however wide that is. A length for its <c>width</c> goes before all of that, and its <c>min-width</c> and
    /// <c>max-width</c> after.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:5px", "30x5", "30x5")]
    [InlineData("height:5px", "aaa bbb", "24x5")]
    [InlineData("height:5px;overflow:hidden", "30x5", "10x5")]
    [InlineData("height:5px;min-width:0px", "30x5", "10x5")]
    [InlineData("height:5px;max-width:20px", "30x5", "20x5")]
    [InlineData("height:5px;max-width:max-content", "30x5", "10x5")]
    [InlineData("height:0px", "aaa bbb", "24x0")]
    [InlineData("height:50px;max-width:40px", "30x5", "40x50")]
    [InlineData("height:50px;min-width:120px", "30x5", "120x50")]
    [InlineData("height:50px;max-height:10px", "30x5", "30x10")]
    [InlineData("height:5px;min-height:50px", "30x5", "100x50")]
    [InlineData("height:50px;max-height:0px", "30x5", "30x0")]
    [InlineData("height:50px;width:60px", "30x5", "60x50")]
    [InlineData("height:50px;width:max-content", "30x5", "100x50")]
    [InlineData("height:5px;width:max-content", "aaa bbb", "24x5")]
    [InlineData("height:50px", "", "100x50")]
    [InlineData("min-height:50px", "", "100x50")]
    [InlineData("min-height:50px;max-height:10px", "30x5", "100x50")]
    [InlineData("min-height:50px;max-width:40px", "30x5", "40x50")]
    [InlineData("max-height:10px;min-width:25px", "30x40", "25x10")]
    [InlineData("max-height:10px;width:60px", "30x40", "60x10")]
    [InlineData("max-height:10px;width:max-content", "aaa bbb", "20x10")]
    [InlineData("min-height:50px;max-width:max-content", "30x5", "100x50")]
    [InlineData("max-height:60px", "30x5", "30x15")]
    [InlineData("height:50px;contain:size", "30x5", "100x50")]
    public void The_Limits_Of_A_Box_Count_In_Their_Order(string style, string content, string size)
    {
        var (around, box) = LayOut(["float:left"], "aspect-ratio:2;" + style, content);
        Assert.Equal((size, size), (Size(around), Size(box)));
    }

    /// <summary>
    /// The ratio is one of the content box, or of the border box with <c>box-sizing: border-box</c>, but not together with
    /// <c>auto</c> (CSS Sizing 4 §4). Around are 10px of padding.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:50px", "30x5", "120x70", "100x50", "80x50")]
    [InlineData("min-height:50px", "30x5", "120x70", "100x50", "80x50")]
    [InlineData("max-height:30px", "90x40", "80x50", "60x30", "40x30")]
    public void A_Ratio_Is_One_Of_The_Box_That_Box_Sizing_Names(
        string style, string content, string contentBox, string borderBox, string withAuto)
    {
        foreach (var (ratio, size) in new[]
        {
            ("aspect-ratio:2", contentBox), ("aspect-ratio:2;box-sizing:border-box", borderBox),
            ("aspect-ratio:auto 2;box-sizing:border-box", withAuto),
        })
        {
            foreach (string outer in (string[])["float:left", "float:left;" + Column + "align-items:center", "float:left;display:grid"])
            {
                string item = outer.EndsWith("grid", StringComparison.Ordinal) ? ";align-self:start" : "";
                var (around, box) = LayOut([outer], $"{ratio};padding:10px;{style}{item}", content);
                Assert.Equal($"{outer} {ratio}: {size} {size}", $"{outer} {ratio}: {Size(around)} {Size(box)}");
            }
        }
    }

    /// <summary>
    /// A box is itself as wide as it is to the one around it: one that is as wide as its content, and a block that would fill
    /// the 400px here, or the 60px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:400px", "float:left;min-height:50px", "30x5", "100x50")]
    [InlineData("width:400px", "float:left;max-height:10px", "30x40", "20x10")]
    [InlineData("width:400px", "display:inline-block;height:50px", "30x5", "100x50")]
    [InlineData("width:400px", "display:inline-block;min-height:50px", "30x5", "100x50")]
    [InlineData("width:400px", "display:inline-block;width:max-content;height:5px", "30x5", "30x5")]
    [InlineData("width:400px", "display:inline-flex;max-height:10px", "30x40", "20x10")]
    [InlineData("width:400px", "display:inline-grid;grid-template-columns:30px;height:50px", "30x5", "100x50")]
    [InlineData("width:400px", "position:absolute;min-height:50px", "30x5", "100x50")]
    [InlineData("width:400px;position:relative", "position:absolute;left:0px;right:0px;max-height:10px", "30x40", "20x10")]
    [InlineData("width:400px", "width:max-content;height:50px", "30x5", "100x50")]
    [InlineData("width:400px", "width:min-content;min-height:50px", "30x5", "100x50")]
    [InlineData("width:400px", "width:fit-content;max-height:10px", "30x40", "20x10")]
    [InlineData("width:400px", "height:5px", "30x5", "30x5")]
    [InlineData("width:400px", "max-height:10px", "30x40", "20x10")]
    [InlineData("width:400px", "max-height:10px;width:100%", "30x40", "400x10")]
    [InlineData("width:400px", "min-height:50px", "30x5", "400x200")]
    [InlineData("width:60px", "min-height:50px", "30x5", "100x50")]
    [InlineData("width:400px;display:grid", "height:5px;justify-self:start", "30x5", "30x5")]
    [InlineData("width:400px;display:grid", "width:max-content;min-height:50px", "30x5", "100x50")]
    [InlineData("width:400px;display:grid", "max-height:10px;justify-self:stretch", "30x40", "400x10")]
    [InlineData("width:400px;" + Column, "width:max-content;height:50px", "30x5", "100x50")]
    [InlineData("width:400px;" + Column, "width:max-content", "30x40", "80x40")]
    [InlineData("width:400px;" + Column, "max-height:10px", "30x40", "400x10")]
    [InlineData("float:left;height:60px;flex-wrap:wrap;" + Column, "max-height:10px", "30x40", "20x10")]
    [InlineData("width:min-content;" + Column, "max-height:0px;overflow:hidden", "30x40", "0x0")]
    [InlineData("position:relative;width:200px", "position:absolute;left:0px;right:0px;height:30px", "30x5", "60x30")]
    [InlineData("position:relative;width:200px", "position:absolute;left:0px;right:0px;height:30px;justify-self:stretch", "30x5", "200x30")]
    [InlineData("position:relative;width:200px", "position:absolute;left:0px;height:30px;justify-self:stretch", "30x5", "60x30")]
    [InlineData("position:relative;width:200px", "position:absolute;left:0px;right:0px;height:30px;justify-self:stretch;width:max-content", "30x5", "60x30")]
    [InlineData("position:relative;height:120px", "position:absolute;top:0px;bottom:0px;width:max-content", "30x5", "240x120")]
    [InlineData("position:relative;height:120px", "position:absolute;top:0px;bottom:0px;max-height:30px", "30x5", "60x30")]
    [InlineData("position:relative;height:120px", "position:absolute;top:0px;bottom:0px;max-height:30px;align-self:stretch", "90x5", "90x30")]
    [InlineData("position:relative;height:120px;writing-mode:vertical-rl", "aspect-ratio:1/2;position:absolute;top:0px;bottom:0px;writing-mode:vertical-rl", "aaaaaaaaaaaa bb", "60x120")]
    public void A_Box_Is_As_Wide_As_It_Counts(string around, string style, string content, string size) =>
        Assert.Equal(size, Size(LayOut([around], "aspect-ratio:2;" + style, content).Box));

    /// <summary>
    /// An item of a flex row asks for that width, and shrinks no further than it by its <c>height</c> or its
    /// <c>min-height</c>. A row with a height of its own gives it to an item that it stretches, which is as good as its own.
    /// But the lines of a row that wraps are as tall as their items. And with <c>contain: size</c>, which leaves an item no
    /// content to need room for, it shrinks as if it had no ratio.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:20px", "height:50px", "30x5", "20x50", "100x50")]
    [InlineData("width:20px", "min-height:50px", "30x5", "20x50", "100x50")]
    [InlineData("width:20px", "max-height:10px", "30x40", "20x10", "20x10")]
    [InlineData("width:400px", "min-height:50px", "30x5", "400x50", "100x50")]
    [InlineData("width:400px", "max-height:10px", "30x40", "400x10", "20x10")]
    [InlineData("width:400px", "height:50%;min-height:20px;max-height:50px", "150x5", "400x50", "100x50")]
    [InlineData("float:left", "height:50px;flex-basis:25px", "30x5", "100x50", "100x50")]
    [InlineData("float:left", "max-height:10px;flex:0 0 25px", "30x40", "25x10", "25x10")]
    [InlineData("float:left;height:50px", "", "30x5", "100x50", "100x50")]
    [InlineData("float:left;height:50px", "max-height:10px", "30x5", "30x50", "30x10")]
    [InlineData("float:left;height:50px", "max-height:0px", "30x5", "30x50", "30x0")]
    [InlineData("float:left;height:50px", "align-self:flex-start", "30x5", "30x50", "30x15")]
    [InlineData("float:left;height:50px;flex-wrap:wrap", "max-height:10px", "30x5", "20x50", "20x10")]
    [InlineData("width:20px;height:50px", "", "30x5", "20x50", "100x50")]
    [InlineData("width:60px", "height:50px;contain:size", "30x5", "60x50", "60x50")]
    [InlineData("width:60px", "min-height:50px;contain:size", "30x5", "60x50", "60x50")]
    [InlineData("width:60px", "height:50px;contain:inline-size", "30x5", "60x50", "100x50")]
    [InlineData("width:60px;height:50px", "max-height:10px;contain:size;contain-intrinsic-width:40px", "30x5", "60x50", "20x10")]
    public void An_Item_Of_A_Row_Asks_For_The_Width_By_Its_Ratio(
        string row, string item, string content, string size, string itemSize)
    {
        var (around, box) = LayOut(["display:flex;" + row], "aspect-ratio:2;" + item, content);
        Assert.Equal((size, itemSize), (Size(around), Size(box)));
    }

    /// <summary>
    /// A card with an avatar and a short name in it, as wide as the wider of the two, and both in its middle. The avatar began
    /// 38px left of the card.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:50px")]
    [InlineData("min-height:50px")]
    [InlineData("height:50px;align-self:center;margin:0px auto")]
    public void An_Avatar_Is_In_The_Middle_Of_Its_Card(string avatar)
    {
        var page = new LayoutTestPage("800px");
        var card = Styled(page.Block, "float:left;align-items:center;" + Column);
        var picture = Styled(card, "aspect-ratio:2;" + avatar);
        var name = Styled(card, "");
        Words(name, "aaa");
        page.Layout();

        Assert.Equal("0,0,100,66 0,0,100,50 38,50,24,16", Boxes(card, picture, name));
    }

    /// <summary>
    /// An item of a column without any height is as wide as its <c>min-width</c>, and so is its line, across which the next is
    /// stretched.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void The_Line_Of_An_Item_Without_A_Height_Is_As_Wide_As_Its_Minimum()
    {
        var page = new LayoutTestPage("800px");
        var column = Styled(page.Block, "width:50px;height:60px;flex-wrap:wrap;" + Column);
        var item = Styled(column, "aspect-ratio:2;height:0px;min-width:120px;align-self:flex-start");
        var next = Styled(column, "height:5px");
        page.Layout();

        Assert.Equal("0,0,120,0 0,0,120,5", Boxes(item, next));
    }

    /// <summary>
    /// A 200px picture that fills the box with the ratio, or gives way to it, does not make that any wider, nor the float
    /// around it. One of a fixed size does. With <c>max-width: 100%</c>, the float was 200px wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("img", "max-width:100%", "50x50")]
    [InlineData("img", "width:100%;height:100%", "50x50")]
    [InlineData("img", "width:70px;height:20px", "70x50")]
    [InlineData("canvas", "max-width:100%", "50x50")]
    [InlineData("canvas", "width:70px;height:20px", "70x50")]
    public void A_Picture_That_Gives_Way_Does_Not_Widen_Its_Box(string tag, string style, string size)
    {
        foreach (string height in (string[])["height:50px", "height:50px;display:flex"])
        {
            var page = new LayoutTestPage("800px");
            var around = Styled(page.Block, "float:left");
            var box = Styled(around, "aspect-ratio:1;" + height);

            if (tag == "img")
            {
                var img = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "200x200" });
                Style(new CssBoxImage(box, img, new Uri("file:///ratio-width.html")) { Display = CssConstants.Inline }, style);
            }
            else
            {
                Tagged(box, tag, style).IntrinsicReplacedSize = new System.Drawing.SizeF(200, 200);
            }

            page.Layout();
            Assert.Equal($"{height}: {size} {size}", $"{height}: {Size(around)} {Size(box)}");
        }
    }

    /// <summary>
    /// Vertical text is as wide as its lines are tall, which only its layout tells. It is measured by how long they are, and
    /// 48px long, it does not make the box around it that wide.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Vertical_Text_Does_Not_Widen_A_Box_By_Its_Length()
    {
        var page = new LayoutTestPage("800px");
        var around = Styled(page.Block, "float:left");
        var box = Styled(around, "aspect-ratio:2;height:20px");
        Words(Styled(box, "writing-mode:vertical-lr"), "cccccc");
        page.Layout();

        Assert.Equal(("40x20", "40x20"), (Size(around), Size(box)));
    }

    /// <summary>
    /// Half of the height of a box that has it from its own ratio is half of its width, too, which is not known while that is
    /// measured, and does not count then. It is known in a second layout, from the first, but does not count there either.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:50%")]
    [InlineData("min-height:50%")]
    public void A_Percentage_Of_A_Height_By_The_Measured_Width_Does_Not_Count(string style)
    {
        var page = new LayoutTestPage("800px");
        var around = Styled(page.Block, "float:left");
        var middle = Styled(around, "aspect-ratio:1");
        var box = Styled(middle, "aspect-ratio:4;" + style);
        Styled(box, "width:30px;height:5px");

        for (int layout = 0; layout < 3; layout++)
        {
            page.Layout();
            Assert.Equal(("30x30", "30x30", "60x15"), (Size(around), Size(middle), Size(box)));
        }
    }

    /// <summary>
    /// A percentage of a height that is known narrows a box through its ratio. In a flex item without a height, it refers to
    /// what the item comes to with the box in it. So 100% of that leaves the box as wide as it is without it, and does not make
    /// it as narrow as the 5px in it are tall.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:80px", "display:grid;max-height:100%", "30x5", "160x80")]
    [InlineData("display:flex;height:80px > flex:1", "display:grid;max-height:100%", "30x5", "160x80")]
    [InlineData("display:flex;height:80px > flex:1;display:flex > flex:1", "display:grid;max-height:100%", "30x5", "160x80")]
    [InlineData("display:flex;height:60px > ", "display:inline-block;height:100%", "30x5", "120x60")]
    [InlineData(Column + "height:120px > height:60px", "display:grid;max-height:100%", "30x5", "120x60")]
    [InlineData("display:flex > flex:1", "display:grid;max-height:100%", "30x5", "800x400")]
    [InlineData("display:flex > flex:1", "display:flex;min-height:50%;max-height:100%", "30x5", "800x400")]
    [InlineData("display:flex > flex:1", "display:flex;max-height:50%", "30x5", "400x200")]
    [InlineData("display:flex > flex:1", "display:inline-block;height:100%", "aaa bbb", "56x28")]
    [InlineData("display:flex > flex:1", "float:left;max-height:100%", "aaa bbb", "56x28")]
    [InlineData("display:flex > flex:1;display:flex > flex:1", "display:grid;max-height:100%", "30x5", "800x400")]
    [InlineData("display:flex > flex:1 > height:100%", "display:grid;max-height:100%", "30x5", "800x400")]
    [InlineData(Column + "height:120px > ", "display:grid;max-height:100%", "30x5", "800x400")]
    [InlineData(Column + "height:120px > flex:1;min-height:0px", "display:grid;max-height:100%", "30x5", "240x120")]
    public void A_Percentage_Refers_To_The_Height_That_The_Box_Around_Comes_To(
        string outer, string style, string content, string size)
    {
        Assert.Equal(size, Size(LayOut(outer.Split(" > "), "aspect-ratio:2;" + style, content).Box));
    }

    /// <summary>
    /// The content of such a box is measured for the least width that it needs, in place of the box, and not besides: 12 of
    /// them in each other take a few hundred visits to measure, and not twice as many with each.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:50px;float:left")]
    [InlineData("height:50px;display:flex")]
    [InlineData("height:50px;" + Column + "align-items:center")]
    [InlineData("height:50px;display:grid;justify-items:start")]
    [InlineData("min-height:20px;max-height:60px;float:left")]
    [InlineData("max-height:60px;display:grid")]
    [InlineData("max-height:60px;width:max-content")]
    public void Boxes_In_Each_Other_Do_Not_Double_The_Work(string style)
    {
        var page = new LayoutTestPage("800px");
        var box = page.Block;

        for (int level = 0; level < 12; level++)
            box = Styled(box, "aspect-ratio:2;" + style);

        Styled(box, "width:30px;height:5px");

        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;
        long visits;
        try
        {
            page.Layout();
            visits = LayoutWorkTrace.Counts().GetValueOrDefault(LayoutWorkTrace.Counters.IntrinsicVisits);
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }

        Assert.True(visits <= 1500, $"{visits} visits to measure 12 boxes in each other");
    }

    /// <summary>
    /// A box with the declarations of <paramref name="style"/> around <paramref name="content"/>, in the last of the boxes of
    /// <paramref name="outer"/>, which are in each other.
    /// </summary>
    private static (CssBox Around, CssBox Box) LayOut(string[] outer, string style, string content)
    {
        var page = new LayoutTestPage("800px");
        var around = outer.Aggregate(page.Block, Styled);
        var box = Styled(around, style);

        if (content.Split('x') is [var width, var height] && int.TryParse(width, out _))
            Styled(box, $"width:{width}px;height:{height}px");
        else if (content.Length > 0)
            Words(Styled(box, ""), content);

        page.Layout();
        return (around, box);
    }

    private static string Size(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.Size.Height)}";
}
