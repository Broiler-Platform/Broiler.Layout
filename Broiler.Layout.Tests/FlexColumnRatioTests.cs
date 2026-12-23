using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// An item of a flex column with an <c>aspect-ratio</c> that the column does not stretch is as tall as its ratio
/// makes it, but no shorter than its content (CSS Flexbox §4.5, CSS Sizing 4 §5.1), and without a width of its own
/// as wide as that height makes it.
/// </summary>
/// <remarks>
/// <para>
/// It was as tall as its ratio alone makes it, and what was in it ran over the next item: 50px wide with a ratio of
/// 5, around a box 40px tall, it was 10px tall. And it was as wide as its content, whatever height it had, unless
/// the column flexed it.
/// </para>
/// <para>
/// All sizes are those of Chromium 159. What an item holds is given as the size of a box, or as the text in one. They are
/// the same whatever the item is itself, a block, a flex container or a grid, and they are tried with each of these.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(FlexColumnRatioTests))]
[CollectionDefinition(nameof(FlexColumnRatioTests), DisableParallelization = true)]
public sealed class FlexColumnRatioTests
{
    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>
    /// In a column 100px wide, whether it has a height, a minimum height or neither. The next item is right below.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:50px;aspect-ratio:5", "30x40", "50x40")]
    [InlineData("align-self:flex-start;aspect-ratio:2", "30x40", "80x40")]
    [InlineData("align-self:flex-start;aspect-ratio:5", "xxx xxx xxx xxx xxx", "160x32")]
    [InlineData("align-self:flex-start;aspect-ratio:5;margin-top:3px;margin-bottom:4px", "30x40", "200x40")]
    // Its `min-width` goes before its `max-width`, through the ratio as well.
    [InlineData("align-self:flex-start;aspect-ratio:2;min-width:90px;max-width:25px", "30x70", "90x45")]
    // Its ratio makes it taller than its content. A flex container and a grid were as tall as that.
    [InlineData("align-self:flex-start;aspect-ratio:1/2", "30x40", "30x60")]
    public void An_Item_Is_As_Tall_As_Its_Content(string item, string content, string size) =>
        AssertSize(size, item, content);

    /// <summary>
    /// Controls, which pass before and after: an item that the column stretches, and one without a ratio.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("aspect-ratio:5", "30x40", "100x40")]
    [InlineData("align-self:flex-start", "30x40", "30x40")]
    public void Control_Other_Items_Keep_Their_Sizes(string item, string content, string size) =>
        AssertSize(size, item, content);

    /// <summary>
    /// The ratio is that of the content box, or with <c>box-sizing: border-box</c> of the border box, and an item is
    /// as tall as its borders at the least.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("aspect-ratio:2;border:10px solid", "", "20x20", "40x20")]
    [InlineData("aspect-ratio:2;border:10px solid", "30x5", "50x35", "50x25")]
    [InlineData("aspect-ratio:2;border:10px solid", "30x40", "100x60", "120x60")]
    [InlineData("aspect-ratio:2", "30x40", "80x40", "80x40")]
    [InlineData("aspect-ratio:5;border:10px solid", "30x5", "50x26", "125x25")]
    public void A_Ratio_Is_That_Of_The_Box_That_Box_Sizing_Names(string item, string content, string contentBox, string borderBox)
    {
        AssertSize(contentBox, "align-self:flex-start;" + item, content, "width:300px");
        AssertSize(borderBox, "align-self:flex-start;box-sizing:border-box;" + item, content, "width:300px");
    }

    /// <summary>
    /// An item with a ratio of 2 around a 30px by 40px box. A <c>min-height</c>, <c>0</c> as well, goes before the
    /// height of its content, and so does scrolling, and a <c>max-height</c> or <c>max-width</c> holds it to less.
    /// Whatever gives it its height, it is twice as wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-height:0", "30x15")]
    [InlineData("overflow:hidden", "30x15")]
    [InlineData("min-height:50px", "100x50")]
    [InlineData("max-height:30px", "60x30")]
    [InlineData("max-width:60px", "60x30")]
    [InlineData("max-width:60px;width:100px", "60x30")]
    [InlineData("min-width:100px", "100x50")]
    [InlineData("height:20px", "40x20")]
    [InlineData("flex-basis:20px", "80x40")]
    [InlineData("flex-basis:50px", "100x50")]
    public void Its_Limits_Go_Before_Its_Content(string item, string size) =>
        AssertSize(size, "align-self:flex-start;aspect-ratio:2;" + item, "30x40", "width:300px");

    /// <summary>
    /// In a column too short for it, an item shrinks to what it is by its ratio, or to its content where that is taller,
    /// and to nothing only where it may.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("aspect-ratio:2", "80x40")]
    [InlineData("aspect-ratio:1/2", "30x60")]
    [InlineData("aspect-ratio:2;flex-basis:50px", "80x40")]
    [InlineData("aspect-ratio:2;height:60px", "80x40")]
    [InlineData("aspect-ratio:2;height:20px", "40x20")]
    [InlineData("aspect-ratio:2;min-height:0", "0x0")]
    public void An_Item_Shrinks_No_Further_Than_Its_Content(string item, string size) =>
        AssertSize(size, "align-self:flex-start;" + item, "30x40", "width:300px", "height:5px");

    /// <summary>
    /// An item with a ratio of 2 around a 30px by 40px box, and so 80px by 40px, is aligned in the 200px of a column
    /// by that width, and over both sides of a narrower one. In one that wraps, its line is as wide as it is: the
    /// next begins beside it, and it does not run over the near side of the column. So it is where the item flexes
    /// from less than its own height.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("align-items:center", "", "60,0", "95,40")]
    [InlineData("align-items:flex-end", "", "120,0", "190,40")]
    [InlineData("align-items:center;width:50px", "", "-15,0", "20,40")]
    [InlineData("align-items:center;flex-direction:column-reverse", "", "60,10", "95,0")]
    [InlineData("align-items:flex-start;height:90px;justify-content:center", "", "0,20", "0,60")]
    [InlineData("align-items:center;width:50px;flex-wrap:wrap", "", "0,0", "35,40")]
    [InlineData("align-items:center;width:50px;flex-wrap:wrap", "height:60px;flex-basis:0px", "0,0", "35,40")]
    [InlineData("align-items:flex-start;align-content:flex-start;height:45px;flex-wrap:wrap", "", "0,0", "80,0")]
    [InlineData("align-items:flex-start;align-content:flex-start;height:45px;flex-wrap:wrap-reverse", "", "120,0", "110,0")]
    public void An_Item_Is_Placed_By_The_Width_It_Ends_Up_With(string column, string item, string place, string next)
    {
        var (_, box, below) = LayOut("width:200px;" + column, "aspect-ratio:2;" + item, "30x40");

        Assert.Equal((place, "80x40", next), (Place(box), Size(box), Place(below)));
    }

    /// <summary>
    /// What is in an item is laid out in the width that its ratio gives it: a block fills the 80px, and text that was
    /// on two lines in 100px is on one in 160px, where the item keeps the height of the two.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Its_Content_Fills_The_Width_It_Ends_Up_With()
    {
        var page = new LayoutTestPage("800px");
        var column = Styled(page.Block, Column + "align-items:flex-start;width:100px");
        var filled = Styled(Styled(column, "aspect-ratio:2"), "");
        Styled(filled, "width:30px;height:40px");
        var item = Styled(column, "aspect-ratio:5");
        var text = Styled(item, "");
        Words(text, "xxx xxx xxx xxx xxx");

        page.Layout();

        Assert.Equal("80x40", Size(filled));
        Assert.Equal("160x32", Size(item));
        Assert.Equal("160x16", Size(text));
    }

    /// <summary>
    /// What is in an item is laid out in the height that its ratio gives it, 64px here: it is centred or stretched in
    /// that, or fills it, whether the item has a width of its own or its column's. It was as in one as tall as its
    /// content.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex;align-items:center;justify-content:center", "width:30px;height:10px", "17,27 30x10")]
    [InlineData("display:flex;flex-direction:column;justify-content:flex-end", "width:30px;height:10px", "0,54 30x10")]
    [InlineData("display:flex", "width:30px", "0,0 30x64")]
    [InlineData("display:flex;flex-direction:column", "width:30px;flex-grow:1", "0,0 30x64")]
    [InlineData("", "width:30px;height:100%", "0,0 30x64")]
    public void Its_Content_Is_Laid_Out_In_The_Height_It_Ends_Up_With(string item, string content, string expected)
    {
        foreach (string column in (string[])["", "height:300px"])
        {
            foreach (string width in (string[])["", "width:64px", "align-self:flex-start;width:64px"])
            {
                var page = new LayoutTestPage("800px");
                var box = Styled(Styled(page.Block, $"{Column}width:64px;{column}"), $"{width};aspect-ratio:1;{item}");
                var inner = Styled(box, content);

                page.Layout();

                Assert.Equal($"{column} {width}: 64x64, {expected}", $"{column} {width}: {Size(box)}, {Place(inner)} {Size(inner)}");
            }
        }
    }

    /// <summary>
    /// 50px wide with a ratio of 5 around a 30px by 40px box, an item of a column is 40px tall unless something goes
    /// before its content, and so is any other box with a ratio. An inline-block and an inline flex container were 10px
    /// tall too, and a <c>min-height: 0</c>, for one, counted as none on the rest. Unlike those, an item of a column is
    /// held by its <c>max-width</c>, and goes by its ratio alone where <c>contain</c> leaves its content out.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "50x40", "50x40")]
    [InlineData("min-height:0", "50x10", "50x10")]
    [InlineData("min-height:50%", "50x10", "50x10")]
    [InlineData("max-height:20px", "50x20", "50x20")]
    [InlineData("max-height:min-content", "50x10", "50x10")]
    [InlineData("max-width:50px", "50x10", "50x40")]
    [InlineData("overflow:hidden", "50x10", "50x10")]
    [InlineData("overflow-x:hidden", "50x10", "50x10")]
    [InlineData("overflow-y:auto", "50x10", "50x10")]
    [InlineData("overflow:clip", "50x40", "50x40")]
    [InlineData("overflow-x:clip", "50x40", "50x40")]
    [InlineData("contain:size", "50x10", "50x10")]
    [InlineData("contain:size;contain-intrinsic-height:30px", "50x10", "50x30")]
    [InlineData("content-visibility:hidden", "50x10", "50x10")]
    public void What_Goes_Before_The_Content_Of_A_Box(string style, string item, string other)
    {
        foreach (var (container, own, size) in new[]
        {
            (Column, "", item), (Column + "align-items:flex-start", "", item),
            ("", "display:inline-block", other), ("", "display:inline-flex", other), ("", "float:left", other), ("", "", other),
            ("display:flex;align-items:flex-start", "", other), ("display:grid;align-items:start;justify-items:start", "", other),
        })
        {
            var page = new LayoutTestPage("800px");
            var box = Styled(Styled(page.Block, container), $"width:50px;aspect-ratio:5;{own};{style}");
            Styled(box, "width:30px;height:40px");

            page.Layout();

            Assert.Equal($"{container} {own} {size}", $"{container} {own} {Size(box)}");
        }
    }

    /// <summary>
    /// With a <c>height</c> that is that of its content, or one in percent of nothing, an item is as tall as its ratio
    /// makes it, and as wide as its content.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:fit-content", "height:300px")]
    [InlineData("height:min-content", "min-height:300px")]
    [InlineData("height:50%", "")]
    [InlineData("height:50%", "min-height:300px")]
    public void A_Height_Of_Its_Content_Is_That_Of_Its_Ratio(string item, string column) =>
        AssertSize("30x15", "align-self:flex-start;aspect-ratio:2;" + item, "30x40", column, "");

    /// <summary>A table with a ratio is as tall as its rows at the least, whatever it says (CSS2.1 §17.5.3).</summary>
    [Theory(Timeout = 600000)]
    [InlineData("")]
    [InlineData("min-height:0")]
    [InlineData("overflow:hidden")]
    [InlineData("max-height:min-content")]
    public void A_Table_Is_As_Tall_As_Its_Rows(string style)
    {
        var page = new LayoutTestPage("800px");
        var column = Styled(page.Block, Column + "align-items:flex-start");
        var table = Styled(column, "display:table;width:50px;aspect-ratio:5;" + style);
        Styled(Styled(Styled(table, "display:table-row"), "display:table-cell"), "width:30px;height:40px");

        page.Layout();

        Assert.Equal("50x40", Size(table));
    }

    /// <summary>
    /// An item keeps the height that its first layout gives it, so what a line in it goes by is not left to the second.
    /// The baseline of an inline flex container is that of its first item, and goes by how tall that is flexed and
    /// where it is: the item around it is as tall as without a ratio.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "width:10px;flex-basis:40px", "")]
    [InlineData("height:60px;justify-content:flex-end", "aspect-ratio:2", "width:30px;height:40px")]
    [InlineData("min-height:60px;justify-content:flex-end", "aspect-ratio:2", "width:30px;height:40px")]
    public void An_Inline_Column_In_An_Item_Has_Its_Baseline_At_Once(string inline, string inner, string content)
    {
        var page = new LayoutTestPage("800px");
        var column = Styled(page.Block, Column + "align-items:flex-start");
        var items = new[] { "", "aspect-ratio:1" }.Select(ratio =>
        {
            var item = Styled(column, ratio);
            var box = Styled(Styled(item, $"display:inline-flex;flex-direction:column;align-items:flex-start;{inline}"), inner);
            Styled(box, content);
            return item;
        }).ToArray();

        page.Layout();

        Assert.True(items[0].Size.Height > 40);
        Assert.Equal(items[0].Size.Height, items[1].Size.Height, 2);
        Assert.Equal(items[1].Size.Height, items[1].Size.Width, 2);
    }

    /// <summary>
    /// An item that gets one of its sizes from the other is laid out twice, and what it holds waits for the second
    /// layout where it would be laid out twice itself. Ten such columns, each in an item of the one around it, lay out
    /// 89 boxes at the most, and up to 3,584 where they do not wait.
    /// </summary>
    [Theory]
    [InlineData("", "aspect-ratio:2", "80x40")]
    [InlineData("display:inline-flex", "aspect-ratio:2", "80x40")]
    [InlineData("height:500px", "aspect-ratio:2", "80x40")]
    [InlineData("min-height:20px", "aspect-ratio:2", "80x40")]
    [InlineData("flex-wrap:wrap", "aspect-ratio:2", "80x40")]
    [InlineData("flex-direction:column-reverse", "aspect-ratio:2", "80x40")]
    [InlineData("aspect-ratio:2", "", "80x40")]
    [InlineData("", "aspect-ratio:2;display:flex", "80x40")]
    [InlineData("", "aspect-ratio:2;display:flex|" + Column, "80x40")]
    [InlineData("", "aspect-ratio:2;display:grid", "80x40")]
    [InlineData("", "aspect-ratio:2|display:grid", "80x40")]
    [InlineData("", "aspect-ratio:1/2", "30x60")]
    [InlineData("", "aspect-ratio:1/2;width:calc(100% - 32px)", "480x960")]
    [InlineData("", "aspect-ratio:1/2;width:500px;display:flex", "500x1000")]
    [InlineData("height:2000px", "aspect-ratio:1/2;width:500px", "500x1000")]
    [InlineData("align-items:stretch", "aspect-ratio:1/2;display:flex", "30x60")]
    [InlineData("align-items:stretch", "aspect-ratio:50", "800x40")]
    public void Nested_Columns_Do_Not_Double_The_Work_Per_Level(string column, string between, string innermost)
    {
        var page = new LayoutTestPage("800px");
        var parent = page.Block;

        for (int level = 0; level < 10; level++)
        {
            parent = Styled(parent, $"{Column}align-items:flex-start;{column}");
            foreach (string box in between.Split('|', StringSplitOptions.RemoveEmptyEntries))
                parent = Styled(parent, box);
        }

        Styled(parent, "width:30px;height:40px");

        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;
        long laidOut;
        try
        {
            page.Layout();
            laidOut = LayoutWorkTrace.Counts().GetValueOrDefault(LayoutWorkTrace.Counters.BoxesLaidOut);
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }

        Assert.True(laidOut <= 100, $"{laidOut} boxes laid out for 10 nested columns");
        while (string.IsNullOrEmpty(parent.AspectRatio) || parent.AspectRatio == "auto")
            parent = parent.ParentBox!;
        Assert.Equal(innermost, Size(parent));
    }

    /// <summary>
    /// Lays out an item in a column 100px wide, unless <paramref name="column"/> says otherwise, without a height, with
    /// one and with a minimum one, and compares its size with <paramref name="size"/>. The next item is right below it.
    /// </summary>
    private static void AssertSize(string size, string item, string content, string column = "") =>
        AssertSize(size, item, content, column, "", "height:300px", "min-height:300px");

    private static void AssertSize(string size, string item, string content, string column, params string[] heights)
    {
        foreach (string height in heights)
        {
            foreach (string display in (string[])["block", "flex", "flex;flex-direction:column", "grid"])
            {
                var (_, box, next) = LayOut($"width:100px;{column};{height}", $"display:{display};{item}", content);

                Assert.Equal($"{display} {height} {size}", $"{display} {height} {Size(box)}");
                Assert.Equal(box.Location.Y + box.Size.Height + box.ActualMarginBottom, next.Location.Y, 1);
            }
        }
    }

    /// <summary>A column with an item that holds <paramref name="content"/>, and a 10px by 10px one after it.</summary>
    private static (CssBox Column, CssBox Item, CssBox Next) LayOut(string columnStyle, string itemStyle, string content)
    {
        var page = new LayoutTestPage("800px");
        var column = Styled(page.Block, Column + columnStyle);
        var item = Styled(column, itemStyle);
        var next = Styled(column, "width:10px;height:10px;flex-shrink:0");

        if (content.Contains('x') && content.Split('x') is [var width, var height] && int.TryParse(width, out _))
            Styled(item, $"width:{width}px;height:{height}px");
        else if (content.Length > 0)
            Words(Styled(item, ""), content);

        page.Layout();

        return (column, item, next);
    }

    private static string Place(CssBox box) =>
        $"{Rounded(box.Location.X - box.ParentBox!.ClientLeft)},{Rounded(box.Location.Y - box.ParentBox!.ClientTop)}";

    private static string Size(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.Size.Height)}";
}
