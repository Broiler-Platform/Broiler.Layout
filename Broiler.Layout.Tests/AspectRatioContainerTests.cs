using System.Drawing;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A flex container or a grid with an <c>aspect-ratio</c> and no height is as tall as that makes it (CSS Sizing 4 §4),
/// and aligns, stretches and flexes its items in that height as in one that it has of its own.
/// </summary>
/// <remarks>
/// <para>
/// Without a width of its own it was as tall as its content, and with one its items were laid out as if it had no
/// height: one centred in a 64px square was at its top.
/// </para>
/// <para>
/// All sizes and places are those of Chromium 159. The items of a container are given with <c> | </c> between them, each
/// by its size, as <c>30x10</c>, by declarations, or by both, and with what is in it after <c> &gt; </c>. What comes of
/// them is the size of the container, and then the place of each box from the top left of the container's content box,
/// and its size.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(AspectRatioContainerTests))]
[CollectionDefinition(nameof(AspectRatioContainerTests), DisableParallelization = true)]
public sealed class AspectRatioContainerTests
{
    private const string Column = "display:flex;flex-direction:column;";
    private const string Square = "width:64px;aspect-ratio:1;";
    private const string Vertical = ";writing-mode:vertical-rl";

    /// <summary>
    /// What a container is in, and the declarations that go with that. It is laid out in one way or another by these, and
    /// comes out the same.
    /// </summary>
    private static readonly (string Around, string Own)[] Places =
    [
        ("width:320px", ""),
        ("", "float:left"),
        ("position:relative;height:500px", "position:absolute;top:0;left:0"),
        ("", "vertical-align:top"),
        ("display:flex;align-items:flex-start", ""),
        ("display:flex", ""),
        ("display:grid;align-items:start;justify-items:start", ""),
    ];

    private static readonly (string Around, string Own) InAColumn = (Column + "align-items:flex-start", "");

    /// <summary>A 64px square, whatever it is in. Its lines, its items and its rows have all of its height.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex", "align-items:center;justify-content:center", "30x10", "64x64 | 17,27 30x10")]
    [InlineData("flex", "align-items:flex-end", "30x10", "64x64 | 0,54 30x10")]
    [InlineData("flex", "", "width:30px", "64x64 | 0,0 30x64")]
    [InlineData("flex", "", "30x10;margin-top:auto", "64x64 | 0,54 30x10")]
    [InlineData("flex", "flex-wrap:wrap;align-content:center", "40x10 | 40x10", "64x64 | 0,22 40x10 | 0,32 40x10")]
    [InlineData("flex", "flex-wrap:wrap", "40x10 | width:40px", "64x64 | 0,0 40x10 | 0,37 40x27")]
    [InlineData("flex", "flex-direction:column;align-items:center;justify-content:center", "30x10", "64x64 | 17,27 30x10")]
    [InlineData("flex", "flex-direction:column", "30x10 | width:20px;flex:1", "64x64 | 0,0 30x10 | 0,10 20x54")]
    [InlineData("flex", "flex-direction:column", "30x10 | 20x10;margin-top:auto", "64x64 | 0,0 30x10 | 0,54 20x10")]
    [InlineData("flex", "flex-direction:column-reverse", "30x10", "64x64 | 0,54 30x10")]
    [InlineData("grid", "align-content:center;justify-content:center", "30x10", "64x64 | 17,27 30x10")]
    [InlineData("grid", "align-items:end", "30x10", "64x64 | 0,54 30x10")]
    [InlineData("grid", "", "width:30px", "64x64 | 0,0 30x64")]
    [InlineData("grid", "grid-template-rows:1fr 2fr", "30x10 | width:20px", "64x64 | 0,0 30x10 | 0,21.3 20x42.7")]
    // The ratio is that of the box that `box-sizing` names.
    [InlineData("flex", "align-items:center;border:5px solid;padding:3px", "30x10", "80x80 | 0,27 30x10")]
    [InlineData("flex", "align-items:center;border:5px solid;padding:3px;box-sizing:border-box", "30x10", "64x64 | 0,19 30x10")]
    [InlineData("grid", "align-content:center;border:5px solid;box-sizing:border-box", "30x10", "64x64 | 0,22 30x10")]
    public void Items_Are_Laid_Out_In_The_Height_Of_The_Ratio(string display, string style, string items, string boxes) =>
        AssertEverywhere(boxes, display, Square + style, items, inAColumn: boxes);

    /// <summary>Controls, which pass before and after: the same in a height that the container has itself.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex", "align-items:center;justify-content:center", "30x10", "64x64 | 17,27 30x10")]
    [InlineData("flex", "flex-direction:column", "30x10 | width:20px;flex:1", "64x64 | 0,0 30x10 | 0,10 20x54")]
    [InlineData("grid", "align-content:center;justify-content:center", "30x10", "64x64 | 17,27 30x10")]
    [InlineData("grid", "grid-template-rows:1fr 2fr", "30x10 | width:20px", "64x64 | 0,0 30x10 | 0,21.3 20x42.7")]
    public void Control_Items_Are_Laid_Out_In_A_Height(string display, string style, string items, string boxes) =>
        AssertEverywhere(boxes, display, "width:64px;height:64px;" + style, items, inAColumn: boxes);

    /// <summary>
    /// A container without a width of its own is as wide as what it is in, or as its content, and as tall as its ratio
    /// makes it from that. It was as tall as its content, but for one in a column.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:320px", "flex", "align-items:center;justify-content:center;aspect-ratio:16/9", "30x10", "320x180 | 145,85 30x10")]
    [InlineData("width:320px", "flex", "flex-direction:column;justify-content:flex-end;aspect-ratio:16/9", "30x10", "320x180 | 0,170 30x10")]
    [InlineData("width:320px", "grid", "align-content:center;aspect-ratio:16/9", "30x10", "320x180 | 0,85 30x10")]
    [InlineData("width:320px", "flex", "max-width:100px;align-items:center;aspect-ratio:2", "30x10", "100x50 | 0,20 30x10")]
    [InlineData("display:flex;flex-direction:column;width:320px", "flex", "align-items:center;aspect-ratio:16/9", "30x10", "320x180 | 0,85 30x10")]
    [InlineData("display:grid;width:320px", "flex", "align-items:center;aspect-ratio:16/9", "30x10", "320x180 | 0,85 30x10")]
    [InlineData("display:grid;width:320px", "grid", "align-content:center;aspect-ratio:16/9", "30x10", "320x180 | 0,85 30x10")]
    [InlineData("display:flex;align-items:flex-start;width:320px", "flex", "flex:1;align-items:center;aspect-ratio:2", "30x10", "320x160 | 0,75 30x10")]
    [InlineData("display:flex;align-items:flex-start;width:320px", "grid", "align-content:center;aspect-ratio:1/2", "30x10", "30x60 | 0,25 30x10")]
    [InlineData("", "flex", "float:left;align-items:center;aspect-ratio:1/2", "30x10", "30x60 | 0,25 30x10")]
    [InlineData("", "grid", "float:left;align-content:center;aspect-ratio:1/2", "30x10", "30x60 | 0,25 30x10")]
    [InlineData("", "inline-flex", "vertical-align:top;align-items:center;aspect-ratio:1/2", "30x10", "30x60 | 0,25 30x10")]
    [InlineData("", "inline-grid", "vertical-align:top;align-content:center;aspect-ratio:1/2", "30x10", "30x60 | 0,25 30x10")]
    [InlineData("position:relative;height:200px", "flex", "position:absolute;top:0;align-items:center;aspect-ratio:1/2", "30x10", "30x60 | 0,25 30x10")]
    // Laid out again in its area, it still has its percentages of the height that its ratio gives it.
    [InlineData("display:grid;width:320px", "grid", "width:64px;aspect-ratio:1;grid-template-rows:20px 1fr", "width:9px > 5x5 | 9x57;min-height:50% | 9x90", "64x167 | 0,0 9x20 | 0,0 5x5 | 0,20 9x57 | 0,77 9x90")]
    // An item that is to be no shorter than its content makes it taller. Percentages in the item refer to the 30px still.
    [InlineData("width:320px", "flex", "width:90px;aspect-ratio:3", "width:20px;min-height:fit-content > 10x40 + width:9px;height:50%", "90x55 | 0,0 20x55 | 0,0 10x40 | 0,40 9x15")]
    public void Its_Height_Comes_From_Any_Width(string around, string display, string style, string items, string boxes) =>
        AssertBoxes(boxes, (around, ""), display, style, items);

    /// <summary>
    /// The container is as tall as its content where that is taller, and its items are laid out in that height. With a
    /// <c>min-height</c>, or where it scrolls, it is not, and they overflow it or shrink. Its limits hold it either way.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex", "align-items:center", "30x90 | 20x10", "64x90 | 0,0 30x90 | 30,40 20x10")]
    [InlineData("flex", "", "30x90 | width:20px", "64x90 | 0,0 30x90 | 30,0 20x90")]
    [InlineData("flex", "flex-direction:column", "30x50 | 20x50", "64x100 | 0,0 30x50 | 0,50 20x50")]
    [InlineData("grid", "", "30x90", "64x90 | 0,0 30x90")]
    [InlineData("flex", "align-items:center;min-height:0", "30x90", "64x64 | 0,-13 30x90")]
    [InlineData("flex", "flex-direction:column;min-height:0", "30x90", "64x64 | 0,0 30x64")]
    [InlineData("grid", "align-content:center;min-height:0", "30x90", "64x64 | 0,-13 30x90")]
    [InlineData("flex", "align-items:center;overflow:hidden", "30x90", "64x64 | 0,-13 30x90")]
    [InlineData("flex", "align-items:center;max-height:40px", "30x10", "64x40 | 0,15 30x10")]
    [InlineData("flex", "flex-direction:column;justify-content:center;max-height:40px", "30x10", "64x40 | 0,15 30x10")]
    [InlineData("grid", "align-content:center;max-height:40px", "30x10", "64x40 | 0,15 30x10")]
    [InlineData("flex", "align-items:center;min-height:80px", "30x10", "64x80 | 0,35 30x10")]
    [InlineData("flex", "flex-direction:column;justify-content:center;min-height:80px", "30x10", "64x80 | 0,35 30x10")]
    [InlineData("grid", "align-content:center;min-height:80px", "30x10", "64x80 | 0,35 30x10")]
    public void Its_Content_And_Its_Limits_Go_Before_The_Ratio(string display, string style, string items, string boxes) =>
        AssertEverywhere(boxes, display, Square + style, items, inAColumn: boxes);

    /// <summary>
    /// Percentages refer to the height of the ratio, within the limits of the container, even where its content makes it
    /// taller than that. In a block, too.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("block", "", "width:9px;height:50%", "64x64 | 0,0 9x32")]
    [InlineData("flex", "", "width:9px;height:50%", "64x64 | 0,0 9x32")]
    [InlineData("flex", "flex-direction:column", "width:9px;height:50%", "64x64 | 0,0 9x32")]
    [InlineData("grid", "", "width:9px;height:50%", "64x64 | 0,0 9x32")]
    [InlineData("block", "max-height:40px", "width:9px;height:50%", "64x40 | 0,0 9x20")]
    [InlineData("flex", "max-height:40px", "width:9px;height:50%", "64x40 | 0,0 9x20")]
    [InlineData("flex", "flex-direction:column;max-height:40px", "width:9px;height:50%", "64x40 | 0,0 9x20")]
    [InlineData("grid", "max-height:40px", "width:9px;height:50%", "64x40 | 0,0 9x20")]
    [InlineData("block", "min-height:90px", "width:9px;height:50%", "64x90 | 0,0 9x45")]
    [InlineData("flex", "min-height:90px", "width:9px;height:50%", "64x90 | 0,0 9x45")]
    [InlineData("flex", "flex-direction:column;min-height:90px", "width:9px;height:50%", "64x90 | 0,0 9x45")]
    [InlineData("flex", "flex-direction:column;row-gap:25%", "9x9 | 9x9", "64x64 | 0,0 9x9 | 0,25 9x9")]
    [InlineData("flex", "flex-wrap:wrap;align-content:flex-start;row-gap:25%", "40x9 | 40x9", "64x64 | 0,0 40x9 | 0,25 40x9")]
    [InlineData("flex", "flex-direction:column", "width:9px;flex:1 > width:5px;height:50%", "64x64 | 0,0 9x64 | 0,0 5x32")]
    [InlineData("flex", "", "width:9px;height:50% | 9x80", "64x80 | 0,0 9x32 | 9,0 9x80", "64x80 | 0,0 9x40 | 9,0 9x80")]
    // An item that it stretches has it laid out again in a row. That does not stretch it, and percentages stay the same.
    [InlineData("flex", "", "9x80 | display:flex > 5x5 | width:9px;height:50%", "64x80 | 0,0 9x80 | 9,0 5x80 | 9,0 5x5 | 14,0 9x32", "64x80 | 0,0 9x80 | 9,0 5x80 | 9,0 5x5 | 14,0 9x40")]
    [InlineData("flex", "flex-direction:column", "width:9px;height:50% | 9x80", "64x112 | 0,0 9x32 | 0,32 9x80", "64x80 | 0,0 9x26.7 | 0,26.7 9x53.3")]
    [InlineData("flex", "flex-direction:column;max-height:70px", "9x40 | width:9px;min-height:50%", "64x70 | 0,0 9x38 | 0,38 9x32", "64x64 | 0,0 9x32 | 0,32 9x32")]
    [InlineData("flex", "flex-direction:column;flex-wrap:wrap", "20x80 | width:20px;height:50%", "64x80 | 0,0 20x80 | 32,0 20x32", "64x80 | 0,0 20x80 | 32,0 20x40")]
    public void Percentages_Refer_To_The_Height_Of_The_Ratio(
        string display, string style, string items, string boxes, string? inAColumn = null) =>
        AssertEverywhere(boxes, display, Square + style, items, inAColumn ?? boxes);

    /// <summary>
    /// As a <c>min-height</c>, <c>fit-content</c> is that height, and goes before a <c>max-height</c>: percentages refer to it, and
    /// not to the 30px, and lines are broken at it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("block", "", "width:9px;height:50%", "64x64 | 0,0 9x32")]
    [InlineData("flex", "", "width:9px;height:50%", "64x64 | 0,0 9x32")]
    [InlineData("block", "", "9x60;max-height:50%", "64x64 | 0,0 9x32")]
    [InlineData("flex", "", "9x60;max-height:50%", "64x64 | 0,0 9x32")]
    [InlineData("flex", "flex-direction:column;row-gap:25%", "width:9px;height:50% | 9x9", "64x64 | 0,0 9x32 | 0,48 9x9")]
    [InlineData("flex", "flex-direction:column;flex-wrap:wrap", "20x40 | 20x20 | 20x20", "64x64 | 0,0 20x40 | 0,40 20x20 | 32,0 20x20")]
    [InlineData("grid", "row-gap:25%", "9x9 | 9x9", "64x64 | 0,0 9x9 | 0,40 9x9")]
    public void A_Least_Height_By_The_Content_Is_The_Height_Of_The_Ratio(string display, string style, string items, string boxes) =>
        AssertBoxes(boxes, ("width:320px", ""), display, Square + "min-height:fit-content;max-height:30px;" + style, items);

    /// <summary>
    /// They refer to the height that a row stretches the container to where that is another: 90px here, and not the 64px of the
    /// ratio. In <see cref="Places"/>, a row gives it the one it has.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex-direction:column", "9x20 | width:9px;height:50%", "64x90 | 0,0 9x20 | 0,20 9x45")]
    [InlineData("flex-direction:column", "9x40 | width:9px;height:50%", "64x90 | 0,0 9x40 | 0,40 9x45")]
    [InlineData("flex-direction:column;row-gap:10%", "9x20 | width:9px;flex:1", "64x90 | 0,0 9x20 | 0,29 9x61")]
    [InlineData("flex-direction:column;flex-wrap:wrap", "9x50 | width:9px;height:50%", "64x90 | 0,0 9x50 | 32,0 9x45")]
    [InlineData("", "9x20 | width:9px;height:50%", "64x90 | 0,0 9x20 | 9,0 9x45")]
    public void Percentages_Refer_To_The_Height_A_Row_Stretches_It_To(string style, string items, string boxes)
    {
        AssertBoxes(boxes, ("display:flex;height:90px", ""), "flex", Square + style, items);
        AssertBoxes(boxes, ("display:flex;min-height:90px", ""), "flex", Square + style, items);
    }

    /// <summary>
    /// Control: without a ratio, a column has a height only once its row stretches it, even to that of its <c>min-height</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex", "64x40 | 0,0 9x20")]
    [InlineData("display:flex;align-items:flex-start", "64x40 | 0,0 9x0")]
    public void Control_Percentages_Refer_To_A_Least_Height_That_A_Row_Stretches_It_To(string around, string boxes) =>
        AssertBoxes(boxes, (around, ""), "flex", "flex-direction:column;width:64px;min-height:40px", "width:9px;height:50%");

    /// <summary>
    /// Control: a canvas that a column shrinks into its <c>max-height</c> keeps that height. Under <c>contain: size</c>, its
    /// attributes give it a ratio, which would have it 120px tall.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Canvas_Keeps_The_Height_Its_Column_Gives_It()
    {
        var page = new LayoutTestPage("800px");
        var column = Styled(page.Block, Column + "width:200px;max-height:30px;align-items:flex-start");
        var tag = new HtmlTag("canvas", false, new Dictionary<string, string> { ["width"] = "20", ["height"] = "40" });
        var canvas = new CssBox(column, tag, new Uri("file:///aspect-ratio.html")) { IntrinsicReplacedSize = new SizeF(20, 40) };
        Style(canvas, "display:block;width:60px;contain:size;min-height:0");
        page.Layout();

        Assert.Equal("60x30", Size(canvas));
    }

    /// <summary>
    /// A row 90px by 30px. An item that is stretched to that is as tall, and what is in it overflows it: the row is taller
    /// only for one with a height or a <c>min-height</c> of its own. An item with a ratio is stretched as well.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "width:20px > 10x50", "90x30 | 0,0 20x30 | 0,0 10x50", "90x50 | 0,0 20x50 | 0,0 10x50")]
    [InlineData("", "width:20px > 10x50 | 10x40", "90x40 | 0,0 20x40 | 0,0 10x50 | 20,0 10x40", "90x50 | 0,0 20x50 | 0,0 10x50 | 20,0 10x40")]
    [InlineData("", "width:20px;min-height:35px > 10x50", "90x35 | 0,0 20x35 | 0,0 10x50", "90x50 | 0,0 20x50 | 0,0 10x50")]
    [InlineData("", "width:20px;aspect-ratio:1/4 > 10x5", "90x30 | 0,0 20x30 | 0,0 10x5", "90x80 | 0,0 20x80 | 0,0 10x5")]
    [InlineData("", "width:20px;display:flex;flex-direction:column > width:10px;flex:1", "90x30 | 0,0 20x30 | 0,0 10x30", "90x30 | 0,0 20x30 | 0,0 10x30")]
    [InlineData("", "width:20px;display:flex;flex-direction:column;justify-content:flex-end > 10x5 | 10x40", "90x40 | 0,0 20x40 | 0,35 10x5 | 20,0 10x40", "90x40 | 0,0 20x40 | 0,35 10x5 | 20,0 10x40")]
    // Percentages in the item refer to the height it is stretched to, also where another item has made that taller.
    [InlineData("", "width:20px > width:9px;height:50%", "90x30 | 0,0 20x30 | 0,0 9x15", "90x30 | 0,0 20x30 | 0,0 9x15")]
    [InlineData("", "width:20px > width:9px;height:50% | 10x40", "90x40 | 0,0 20x40 | 0,0 9x20 | 20,0 10x40", "90x40 | 0,0 20x40 | 0,0 9x20 | 20,0 10x40")]
    [InlineData("align-items:flex-start", "width:20px > 10x50", "90x50 | 0,0 20x50 | 0,0 10x50", "90x50 | 0,0 20x50 | 0,0 10x50")]
    // But for one that is to be no shorter than its content.
    [InlineData("", "width:20px;min-height:fit-content > 10x50", "90x50 | 0,0 20x50 | 0,0 10x50", "90x50 | 0,0 20x50 | 0,0 10x50")]
    [InlineData("", "width:20px;min-height:fit-content;margin:3px 0 > 10x50", "90x56 | 0,3 20x50 | 0,3 10x50", "90x56 | 0,3 20x50 | 0,3 10x50")]
    [InlineData("", "width:20px;min-height:fit-content > 10x40 | 10x60", "90x60 | 0,0 20x60 | 0,0 10x40 | 20,0 10x60", "90x60 | 0,0 20x60 | 0,0 10x40 | 20,0 10x60")]
    // What is in that one is laid out in the height of the line, too, where another item has made that taller.
    [InlineData("", "width:20px;min-height:fit-content;display:flex;align-items:flex-end > 10x10 | 10x70;align-self:flex-start", "90x70 | 0,0 20x70 | 0,60 10x10 | 20,0 10x70", "90x70 | 0,0 20x70 | 0,60 10x10 | 20,0 10x70")]
    [InlineData("", "width:20px;min-height:fit-content > width:9px;height:50% | 10x70;align-self:flex-start", "90x70 | 0,0 20x70 | 0,0 9x35 | 20,0 10x70", "90x70 | 0,0 20x70 | 0,0 9x35 | 20,0 10x70")]
    [InlineData("", "width:20px;min-height:fit-content > width:9px;height:50% | width:10px;min-height:fit-content > 10x70", "90x70 | 0,0 20x70 | 0,0 9x35 | 20,0 10x70 | 20,0 10x70", "90x70 | 0,0 20x70 | 0,0 9x35 | 20,0 10x70 | 20,0 10x70")]
    [InlineData("flex-wrap:wrap", "width:20px > 10x50", "90x50 | 0,0 20x50 | 0,0 10x50", "90x50 | 0,0 20x50 | 0,0 10x50")]
    public void What_Is_In_A_Stretched_Item_Does_Not_Make_A_Row_Taller(string style, string items, string boxes, string inAColumn) =>
        AssertEverywhere(boxes, "flex", "width:90px;aspect-ratio:3;" + style, items, inAColumn);

    /// <summary>The rows of a table do not overflow it. Stretched in such a row, it makes that as tall as they are.</summary>
    [Fact(Timeout = 600000)]
    public void A_Stretched_Table_Makes_A_Row_As_Tall_As_Its_Rows()
    {
        foreach (var (around, own) in Places.Where(place => !place.Own.StartsWith("vertical-align")))
        {
            var page = new LayoutTestPage("800px");
            var row = Styled(Styled(page.Block, around), "display:flex;width:90px;aspect-ratio:3;" + own);
            var table = Styled(row, "display:table");
            Styled(Styled(Styled(table, "display:table-row"), "display:table-cell"), "width:10px;height:50px");
            page.Layout();

            Assert.Equal($"[{around}] 90x50 around 10x50", $"[{around}] {Size(row)} around {Size(table)}");
        }
    }

    /// <summary>One with vertical text is stretched with its cells, too: the row is 30px tall here.</summary>
    [Fact(Timeout = 600000)]
    public void A_Table_With_Vertical_Text_Is_Stretched_With_Its_Cells()
    {
        foreach (var (around, own) in Places.Where(place => !place.Own.StartsWith("vertical-align")))
        {
            var page = new LayoutTestPage("800px");
            var row = Styled(Styled(page.Block, around), "display:flex;width:90px;aspect-ratio:3;" + own);
            var table = Styled(row, "display:table" + Vertical);
            var cell = Styled(Styled(table, "display:table-row"), "display:table-cell");
            Styled(cell, "width:20px;height:20px");
            page.Layout();

            Assert.Equal($"[{around}] 90x30 around 20x30 around 20x30",
                $"[{around}] {Size(row)} around {Size(table)} around {Size(cell)}");
        }
    }

    /// <summary>
    /// A column that wraps begins a new line where an item would go over the height of its ratio, 90px here, or its
    /// <c>max-height</c>. All of its lines are as long as the longest makes the column. In another column, they are broken
    /// at the height that this one gives it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "20x60 | 20x60 | 20x60", "90x90 | 0,0 20x60 | 30,0 20x60 | 60,0 20x60")]
    [InlineData("", "20x120 | 20x30", "90x120 | 0,0 20x120 | 45,0 20x30")]
    [InlineData("", "20x120 | width:20px;flex:1 1 30px", "90x120 | 0,0 20x120 | 45,0 20x120")]
    [InlineData("", "20x60 | 20x40 | 20x120", "90x120 | 0,0 20x60 | 30,0 20x40 | 60,0 20x120", "90x120 | 0,0 20x60 | 0,60 20x40 | 45,0 20x120")]
    [InlineData("", "20x120 | 20x0", "90x120 | 0,0 20x120 | 45,0 20x0", "90x120 | 0,0 20x120 | 0,120 20x0")]
    [InlineData("justify-content:flex-end", "20x120 | 20x30", "90x120 | 0,0 20x120 | 45,90 20x30")]
    [InlineData("justify-content:flex-end", "20x60 | 20x60", "90x90 | 0,30 20x60 | 45,30 20x60")]
    [InlineData("max-height:70px", "20x40 | 20x40", "90x70 | 0,0 20x40 | 45,0 20x40")]
    [InlineData("min-height:0", "20x120 | 20x30", "90x90 | 0,0 20x90 | 45,0 20x30")]
    [InlineData("row-gap:10%", "20x30 | 20x30 | 20x30", "90x90 | 0,0 20x30 | 0,39 20x30 | 45,0 20x30")]
    [InlineData("", "width:20px;height:50% | width:20px;height:50% | width:20px;height:50%", "90x90 | 0,0 20x45 | 0,45 20x45 | 45,0 20x45")]
    public void A_Column_Breaks_Its_Lines_At_The_Height_Of_The_Ratio(
        string style, string items, string boxes, string? inAColumn = null) =>
        AssertEverywhere(
            boxes, "flex", "flex-direction:column;flex-wrap:wrap;width:90px;aspect-ratio:1;" + style, items, inAColumn ?? boxes);

    /// <summary>
    /// A column that is as wide as its lines lays its items out to find them. They have a width in that, and the height that a
    /// ratio gives them: two of 20px by 40px do not fit on one line of 50px, and make the column 40px wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("block", "max-height:50px", "40x40 | 0,0 20x40 | 20,0 20x40")]
    [InlineData("flex", "max-height:50px", "40x40 | 0,0 20x40 | 20,0 20x40")]
    [InlineData("grid", "max-height:50px", "40x40 | 0,0 20x40 | 20,0 20x40")]
    [InlineData("block", "height:50px", "40x50 | 0,0 20x40 | 20,0 20x40")]
    [InlineData("block", "max-height:50px;aspect-ratio:1", "40x40 | 0,0 20x40 | 20,0 20x40")]
    public void A_Column_Finds_Its_Lines_By_The_Ratios_Of_Its_Items(string display, string style, string boxes)
    {
        string item = $"display:{display};width:20px;aspect-ratio:1/2";

        foreach (var place in Places.Append(InAColumn).Where(place => place.Around != "width:320px"))
            AssertBoxes(boxes, place, "flex", "flex-direction:column;flex-wrap:wrap;" + style, $"{item} | {item}");
    }

    /// <summary>
    /// A grid 40px by 80px. Rows and gaps that go by its height are sized in it, and again in that of the grid where they
    /// come to more.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid-template-rows:50% 50%;row-gap:10px", "width:9px | width:9px", "40x90 | 0,0 9x45 | 0,55 9x45", "40x80 | 0,0 9x40 | 0,50 9x40")]
    [InlineData("grid-template-rows:50% 50%;row-gap:10%", "width:9px | width:9px", "40x88 | 0,0 9x44 | 0,52.8 9x44", "40x80 | 0,0 9x40 | 0,48 9x40")]
    [InlineData("grid-template-rows:50% 50%;row-gap:10px;min-height:0", "width:9px | width:9px", "40x80 | 0,0 9x40 | 0,50 9x40", "40x80 | 0,0 9x40 | 0,50 9x40")]
    [InlineData("grid-template-rows:1fr 1fr", "9x60 | 9x30", "40x90 | 0,0 9x60 | 0,60 9x30", "40x120 | 0,0 9x60 | 0,60 9x30")]
    [InlineData("row-gap:10%", "9x50 | 9x50", "40x108 | 0,0 9x50 | 0,60.8 9x50", "40x100 | 0,0 9x50 | 0,60 9x50")]
    public void Rows_Are_Sized_Again_In_The_Height_They_Make(string style, string items, string boxes, string inAColumn) =>
        AssertEverywhere(boxes, "grid", "width:40px;aspect-ratio:1/2;" + style, items, inAColumn);

    /// <summary>
    /// A column measures its items without the heights that their ratios give them, and lays them out in those after. So
    /// percentages in them do not make them taller than their ratios do, or do it by less than they come to at last.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid", "grid-template-rows:1fr 2fr", "30x90", "90x90 | 0,0 30x90", "90x270 | 0,0 30x90")]
    [InlineData("flex", "flex-direction:column", "width:20px;height:100%;padding:4px", "90x38 | 0,0 28x38", "90x30 | 0,0 28x30")]
    [InlineData("flex", "flex-direction:column", "width:20px;height:50px;max-height:50%", "90x30 | 0,0 20x15", "90x50 | 0,0 20x25")]
    [InlineData("flex", "align-items:flex-start", "width:20px;height:100%;padding:4px", "90x38 | 0,0 28x38", "90x30 | 0,0 28x38")]
    [InlineData("block", "", "width:20px;height:100% > 9x50", "90x30 | 0,0 20x30 | 0,0 9x50", "90x50 | 0,0 20x50 | 0,0 9x50")]
    public void A_Column_Measures_Its_Items_Without_Their_Ratios(
        string display, string style, string items, string boxes, string inAColumn) =>
        AssertEverywhere(boxes, display, "width:90px;aspect-ratio:3;" + style, items, inAColumn);

    /// <summary>
    /// So it does a grid, though percentages in the items of one refer to their areas. Half of 30px in one, and 20px in the
    /// other, would make this 35px tall.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Column_Measures_A_Grid_Without_Its_Ratio()
    {
        var (_, grid) = LayOut(InAColumn, "grid", "width:90px;aspect-ratio:3", "width:9px;min-height:50% | 9x20");

        Assert.Equal("90x30", Size(grid));
    }

    /// <summary>
    /// With a <c>height</c> that is a percentage of nothing, a box 64px wide with a ratio of 2 is 32px tall whatever it holds. A
    /// percentage of a grid's row is that until the row is sized, and half of it then.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("block")]
    [InlineData("flex")]
    [InlineData("grid")]
    public void With_A_Percentage_Of_Nothing_It_Is_No_Taller_For_Its_Content(string display)
    {
        const string Style = "width:64px;aspect-ratio:2;height:50%";

        foreach (var place in Places.Append(InAColumn).Where(place => !place.Around.Contains("height:")))
            AssertBoxes(place.Around.StartsWith("display:grid") ? "64x16 | 0,0 20x80" : "64x32 | 0,0 20x80", place, display, Style, "20x80");
    }

    /// <summary>
    /// Control: the inner column is laid out for its content first, in which the last item is 32px tall. Flexed to those 92px,
    /// it has a height for the percentage, 46px, and the item is as wide as that makes it. It is not one of nothing then, and
    /// the item does not shrink.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_A_Percentage_Of_A_Flexed_Height_Is_One_Of_Something() =>
        AssertBoxes("800x92 | 0,0 800x46 | 0,46 92x46 | 0,46 64x64", (Column + "height:150px", ""), "flex", "flex-direction:column",
            "height:60px | aspect-ratio:2;height:50%;align-self:flex-start > 64x64");

    /// <summary>
    /// A row that stretches a grid to 100px lays its rows out in that, as it does with a flex container, and not in the 64px
    /// that the ratio of the grid gives it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("align-content:center", "height:10px", "64x100 | 0,45 64x10")]
    [InlineData("align-items:end", "height:10px", "64x100 | 0,90 64x10")]
    [InlineData("grid-template-rows:1fr 3fr", "width:64px | width:64px", "64x100 | 0,0 64x25 | 0,25 64x75")]
    [InlineData("grid-template-rows:50% 50%", "width:64px | width:64px", "64x100 | 0,0 64x50 | 0,50 64x50")]
    [InlineData("align-items:end", "display:flex;align-items:center;height:40px > 10x10", "64x100 | 0,60 64x40 | 0,75 10x10")]
    // But not past a limit that goes by its content, which is the height that the ratio gives it.
    [InlineData("max-height:fit-content", "width:10px", "64x64 | 0,0 10x64")]
    public void A_Row_Stretches_A_Grid_With_Its_Rows(string style, string items, string boxes)
    {
        AssertBoxes(boxes, ("display:flex;height:100px", ""), "grid", Square + style, items);

        var page = new LayoutTestPage("800px");
        var row = Styled(page.Block, "display:flex");
        Styled(row, "width:9px;height:100px");
        var grid = Styled(row, $"display:grid;{Square}{style}");
        Add(grid, items, " | ");
        page.Layout();

        Assert.Equal(boxes, Boxes(grid));
    }

    /// <summary>
    /// Nor does a row that is 30px tall by its own ratio have such a grid any shorter than a <c>min-height</c> that goes by its
    /// content. The rows of the grid are sized in the height that comes of the limit and the line, which another item can make
    /// 100px tall.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("aspect-ratio:1;min-height:fit-content", "", "90x64 | 0,0 64x64 | 0,0 10x64")]
    [InlineData("aspect-ratio:1;min-height:fit-content", " | 10x100;align-self:flex-start", "90x100 | 0,0 64x100 | 0,0 10x100 | 64,0 10x100")]
    [InlineData("aspect-ratio:1;max-height:fit-content", " | 10x100;align-self:flex-start", "90x100 | 0,0 64x64 | 0,0 10x64 | 64,0 10x100")]
    [InlineData("aspect-ratio:1;min-height:fit-content", " | min-height:fit-content > 10x100", "90x100 | 0,0 64x100 | 0,0 10x100 | 64,0 10x100 | 64,0 10x100")]
    [InlineData("min-height:fit-content", " | min-height:fit-content > 10x100", "90x100 | 0,0 64x100 | 0,0 10x100 | 64,0 10x100 | 64,0 10x100")]
    public void A_Row_With_A_Ratio_Holds_A_Grid_To_Its_Limits_With_Its_Rows(string grid, string beside, string boxes)
    {
        foreach (var place in Places)
            AssertBoxes(boxes, place, "flex", "width:90px;aspect-ratio:3", $"display:grid;width:64px;{grid} > width:10px{beside}");
    }

    /// <summary>
    /// Control: a column that breaks its lines at the height of its ratio, or at its <c>max-height</c>, is laid out again in
    /// that of its row, which is 90px or what is in it makes it. What is in its items waits for that, and is stretched, flexed
    /// and aligned then, also if all of them are on one line by now.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("aspect-ratio:1", "display:flex;height:40px > display:flex > width:20px", "0,0 20x40", "0,0 20x40")]
    [InlineData("max-height:50px", "display:flex;height:40px > display:flex > width:20px", "0,0 20x40", "0,0 20x40")]
    [InlineData("aspect-ratio:1", "display:grid;height:40px > display:flex > width:20px", "0,0 20x40", "0,0 20x40")]
    [InlineData("aspect-ratio:1", Column + "max-height:50% > width:30px;height:30px", "0,0 30x15", "0,0 30x30")]
    [InlineData("aspect-ratio:1", "width:100px > display:flex;flex-direction:column-reverse;aspect-ratio:1 > height:20px", "0,80 100x20", "0,80 100x20")]
    [InlineData("aspect-ratio:1", "width:20px > display:flex;flex-direction:column;height:40px > flex:1", "0,0 20x40", "0,0 20x40")]
    public void Control_What_Waits_In_A_Column_That_Wraps_Is_Finished(string style, string item, string alone, string beside90Px)
    {
        foreach (var (height, expected) in new[] { (0, alone), (90, beside90Px) })
        {
            var page = new LayoutTestPage("800px");
            var row = Styled(page.Block, "display:flex");
            Styled(row, $"width:9px;height:{height}px");
            var column = Styled(row, Column + "flex-wrap:wrap;" + style);
            var innermost = Nested(column, item);
            page.Layout();

            Assert.Equal($"{height}: {expected}", $"{height}: {Place(column, innermost)} {Size(innermost)}");
            page.AssertNothingWaits();
        }
    }

    /// <summary>
    /// The second item makes the row 170px tall, where its ratio makes it 150px, and has a <c>min-height</c>, for which the row
    /// around both lays this one out again in the height it has. The percentage still refers to the 150px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("10x150", "10x150")]
    [InlineData("width:10px;flex:1", "10x170")]
    public void Percentages_Refer_To_The_Ratio_In_The_Height_A_Row_Finds(string content, string size) =>
        AssertBoxes($"300x170 | 0,66.3 10x37.5 | 10,0 10x170 | 10,0 {size}", ("display:flex;width:300px", ""), "flex",
            "align-items:center;aspect-ratio:2;flex:1",
            $"width:10px;height:25% | {Column}width:10px;min-height:170px > {content}");

    /// <summary>
    /// A positioned container with a ratio of 1/2, in a box 200px by 120px. Between <c>top</c> and <c>bottom</c> it has its
    /// height from them, and its width from that, unless it has a width already or is aligned there. It is centred between
    /// them by <c>auto</c> margins with the height it has.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("top:5px;left:10px", "10,5 30x60 | 0,25 30x10")]
    [InlineData("top:5px;left:10px;width:40px", "10,5 40x80 | 0,35 30x10")]
    [InlineData("bottom:5px;right:10px", "160,55 30x60 | 0,25 30x10")]
    [InlineData("left:0;right:160px;top:5px", "0,5 40x80 | 0,35 30x10")]
    [InlineData("top:0;bottom:0", "0,0 60x120 | 0,55 30x10")]
    [InlineData("top:0;bottom:0;left:0;right:160px", "0,0 40x80 | 0,35 30x10")]
    [InlineData("top:0;bottom:0;left:0;right:160px;align-self:stretch", "0,0 60x120 | 0,55 30x10")]
    [InlineData("top:0;bottom:0;left:0;right:160px;align-self:stretch;justify-self:stretch", "0,0 40x120 | 0,55 30x10")]
    [InlineData("top:0;bottom:0;left:0;right:0;justify-self:start", "0,0 60x120 | 0,55 30x10")]
    [InlineData("top:0;bottom:0;left:0;right:0;width:40px;margin:auto", "80,20 40x80 | 0,35 30x10")]
    [InlineData("top:0;bottom:0;align-self:center", "0,30 30x60 | 0,25 30x10")]
    [InlineData("top:0;bottom:0;height:80px", "0,0 40x80 | 0,35 30x10")]
    public void A_Positioned_Container_Has_Its_Height_From_Its_Ratio_Or_Its_Insets(string insets, string boxes)
    {
        foreach (var (display, style) in new[] { ("flex", "align-items:center"), ("flex", "flex-direction:column;justify-content:center"), ("grid", "align-content:center") })
        {
            var (around, container) = LayOut(
                ("position:relative;width:200px;height:120px", "position:absolute"), display, $"{style};aspect-ratio:1/2;{insets}", "30x10");

            Assert.Equal($"{style} {boxes}", $"{style} {Place(around, container)} {Boxes(container)}");
        }
    }

    /// <summary>
    /// A width that is that of its content is none that it has already: its height is the one between <c>top</c> and
    /// <c>bottom</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("fit-content")]
    [InlineData("min-content")]
    public void A_Positioned_Container_With_A_Keyword_For_Its_Width_Fills_Its_Insets(string width)
    {
        var (_, container) = LayOut(("position:relative;width:200px;height:120px", "position:absolute"),
            "flex", $"aspect-ratio:1/2;top:0;bottom:0;width:{width}", "30x10");

        Assert.Equal(120, container.Size.Height, 1);
    }

    /// <summary>
    /// A positioned container that <c>justify-self: stretch</c> has fill the space between its <c>left</c> and <c>right</c> is
    /// as wide as that, and not as its ratio makes it from its height. A float has nothing to fill.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position:relative", "position:absolute", "200x30")]
    [InlineData("", "float:left;position:relative", "60x30")]
    public void A_Height_Does_Not_Give_A_Stretched_Container_Its_Width(string around, string own, string size)
    {
        var (_, container) = LayOut(("width:200px;height:120px;" + around, own),
            "flex", "aspect-ratio:2;height:30px;left:0;right:0;justify-self:stretch", "9x9");

        Assert.Equal(size, Size(container));
    }

    /// <summary>
    /// A container with vertical text is laid out on its side, and its ratio is turned with it. One 60px wide with a ratio of
    /// 2 was 120px high, and is 30px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:200px", "flex", "width:60px;aspect-ratio:2;align-items:center;justify-content:center", "30x10", "60x30 | 15,10 30x10")]
    [InlineData("width:200px", "flex", "height:60px;aspect-ratio:2;align-items:center;justify-content:center", "30x10", "120x60 | 45,25 30x10")]
    [InlineData("width:200px", "flex", "aspect-ratio:2;align-items:center", "10x30", "60x30 | 25,0 10x30")]
    [InlineData("width:200px", "flex", "aspect-ratio:2", "height:30px", "60x30 | 0,0 60x30")]
    [InlineData("width:200px", "flex", "aspect-ratio:2", "width:50%;height:30px", "60x30 | 30,0 30x30")]
    [InlineData("width:200px", "grid", "width:60px;aspect-ratio:1/2;align-content:center;justify-content:center", "30x10", "60x120 | 15,55 30x10")]
    [InlineData("width:200px", "grid", "height:60px;aspect-ratio:2;align-content:center;justify-content:center", "30x10", "120x60 | 45,25 30x10")]
    [InlineData("width:200px", "grid", "height:60px;aspect-ratio:2", "height:10px", "120x60 | 0,0 120x10")]
    [InlineData("display:flex;align-items:flex-start;width:200px", "flex", "height:60px;aspect-ratio:2;align-items:center", "30x10", "120x60 | 45,0 30x10")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start;width:200px", "flex", "height:60px;aspect-ratio:2;align-items:center", "30x10", "120x60 | 45,0 30x10")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start;width:200px", "flex", "aspect-ratio:2", "width:50%;height:30px", "60x30 | 30,0 30x30")]
    [InlineData("display:grid;align-items:start;justify-items:start;width:200px", "grid", "height:60px;aspect-ratio:2;align-content:center", "30x10", "120x60 | 45,0 30x10")]
    [InlineData("display:grid;justify-items:start;width:200px", "block", "aspect-ratio:2", "10x30", "60x30 | 50,0 10x30")]
    [InlineData("width:200px;height:120px;writing-mode:vertical-rl", "flex", "height:60px;aspect-ratio:2;align-items:center", "30x10", "120x60 | 45,0 30x10")]
    [InlineData("display:grid;width:200px;height:120px;writing-mode:vertical-rl", "flex", "width:60px;aspect-ratio:2", "30x10", "60x30 | 30,0 30x10")]
    [InlineData("position:relative;width:200px;height:120px", "flex", "position:absolute;height:60px;aspect-ratio:2;align-items:center", "30x10", "120x60 | 45,0 30x10")]
    [InlineData("width:200px", "inline-flex", "height:60px;aspect-ratio:2;align-items:center;vertical-align:top", "30x10", "120x60 | 45,0 30x10")]
    // So is what `fit-content` is for its width.
    [InlineData("width:200px", "flex", "height:60px;aspect-ratio:2;width:fit-content;align-items:center", "30x10", "120x60 | 45,0 30x10")]
    [InlineData("width:200px", "flex", "height:60px;aspect-ratio:2;width:10px;min-width:fit-content", "30x10", "120x60 | 90,0 30x10")]
    [InlineData("display:flex;flex-direction:column;align-items:flex-start;width:200px", "flex", "height:30px;aspect-ratio:1/3;width:fit-content", "50x10", "50x30 | 0,0 50x10")]
    public void The_Ratio_Of_Vertical_Text_Is_Turned_With_It(string around, string display, string style, string items, string boxes) =>
        AssertBoxes(boxes, (around, ""), display, style + Vertical, items + Vertical);

    /// <summary>
    /// A box that is positioned in one with vertical text is not laid out on its side, nor what is in it. Its height does not
    /// come from its width then, unless that is one of its own, but from its content or its insets.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "flex", "position:absolute;aspect-ratio:2", "30x10")]
    [InlineData("", "grid", "position:absolute;aspect-ratio:2", "30x10")]
    [InlineData("", "flex", "position:absolute;width:fit-content;aspect-ratio:2", "30x10")]
    [InlineData("position:absolute;width:150px;height:90px", "inline-flex", "aspect-ratio:2;vertical-align:top", "30x10")]
    [InlineData("", "flex", "position:absolute;width:60px;aspect-ratio:2", "60x30")]
    [InlineData("", "grid", "position:absolute;top:0;bottom:0;aspect-ratio:1", "120x120")]
    [InlineData("", "grid", "position:absolute;top:0;bottom:0;left:0;right:0;aspect-ratio:2", "240x120")]
    [InlineData("", "flex", "position:absolute;top:0;bottom:0;left:0;right:20px;aspect-ratio:1", "120x120")]
    public void Vertical_Text_That_Is_Not_Turned_Has_Its_Height_First(string around, string display, string style, string size)
    {
        var (_, container) = LayOut(($"position:relative;width:200px;height:120px{Vertical} > {around}{Vertical}", ""),
            display, style + Vertical, "30x10" + Vertical);

        Assert.Equal(size, Size(container));
    }

    /// <summary>
    /// A container that is as wide as its content finds that before it has a height. Around a canvas of 20px by 10px that is
    /// to be half as tall as the container, it is 20px wide, and 10px tall with a ratio of 2.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex", "", "canvas;height:50%", "20x10 | 0,0 10x5")]
    [InlineData("flex", "flex-direction:column", "canvas;height:50%", "20x10 | 0,0 20x5")]
    [InlineData("flex", "", "canvas;height:50% | 10x5", "30x15 | 0,0 15x7.5 | 15,0 10x5")]
    public void Its_Width_Is_Found_Without_The_Height_Of_The_Ratio(string display, string style, string items, string boxes)
    {
        foreach (var place in Places.Append(InAColumn).Where(place => place.Around != "width:320px"))
            AssertBoxes(boxes, place, display, "aspect-ratio:2;" + style, items);
    }

    /// <summary>
    /// So does a box around an image of 40px by 20px with <c>height: 50%</c>, and finds the same each time it is laid out,
    /// which is more than once in some of these. It was half as wide as the time before.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:320px", "float:left")]
    [InlineData("display:flex;align-items:flex-start", "")]
    [InlineData("display:flex;flex-direction:column;height:200px > display:flex;align-items:flex-start;flex:1", "")]
    [InlineData("display:flex > display:flex;align-items:flex-start", "")]
    [InlineData("display:grid;align-items:start;justify-items:start", "")]
    [InlineData("display:grid > display:flex;align-items:flex-start", "")]
    [InlineData("display:flex > display:grid;align-items:start;justify-items:start;width:200px", "")]
    public void An_Image_In_A_Box_Is_As_Large_After_Each_Layout(string around, string own)
    {
        foreach (string display in (string[])["block", "flex"])
        {
            var page = new LayoutTestPage("800px");
            var box = Styled(Nested(page.Block, around), $"display:{display};aspect-ratio:2;{own}");
            var tag = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "40x20" });
            var image = new CssBoxImage(box, tag, new Uri("file:///aspect-ratio.html")) { Display = CssConstants.Inline };
            Style(image, "height:50%;vertical-align:top");
            FlexGridItemBlockification.Generate(page.Root);
            BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);

            for (int layout = 1; layout <= 3; layout++)
            {
                page.Layout();

                Assert.Equal($"{layout} {display} 40x20 around 20x10",
                    $"{layout} {display} {Size(box)} around {Rounded(image.Words[0].Width)}x{Rounded(image.Words[0].Height)}");
            }
        }
    }

    /// <summary>
    /// Between its insets, a container 120px tall is 40px wide with a ratio of 1/3, but no narrower than the box of 70px in it
    /// needs, unless it scrolls or has a <c>min-width</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "70x120")]
    [InlineData("padding:0 5px", "80x120")]
    [InlineData("max-width:50px", "50x120")]
    [InlineData("min-width:0", "40x120")]
    [InlineData("overflow:hidden", "40x120")]
    public void A_Positioned_Container_Is_As_Wide_As_Its_Content_Needs(string style, string size)
    {
        foreach (string display in (string[])["block", "flex", "grid"])
        {
            var (_, container) = LayOut(("position:relative;width:200px;height:120px", "position:absolute;top:0;bottom:0;align-self:stretch"),
                display, "aspect-ratio:1/3;" + style, "70x10");

            Assert.Equal($"{display} {size}", $"{display} {Size(container)}");
        }
    }

    /// <summary>Nor than the longest word in it, 72px, which is measured before it is laid out.</summary>
    [Fact(Timeout = 600000)]
    public void A_Positioned_Container_Is_As_Wide_As_Its_Longest_Word()
    {
        var page = new LayoutTestPage("800px");
        var around = Styled(page.Block, "position:relative;width:200px;height:120px");
        var container = Styled(around, "position:absolute;top:0;bottom:0;align-self:stretch;aspect-ratio:1/3");
        Words(container, "aaaaaaaaa bb");
        page.Layout();

        Assert.Equal("72x120", Size(container));
    }

    /// <summary>
    /// Containers with ratios in each other, ten deep, are laid out as often as those without. An item of a column is laid
    /// out twice, for its content first, and not each level twice as often as the one around it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex;aspect-ratio:1")]
    [InlineData("display:flex;flex-wrap:wrap;aspect-ratio:1")]
    [InlineData("display:flex;flex-direction:column;aspect-ratio:1")]
    [InlineData("display:flex;flex-direction:column;flex-wrap:wrap;aspect-ratio:1")]
    [InlineData("display:flex;flex-direction:column;flex-wrap:wrap;aspect-ratio:1", "display:flex")]
    [InlineData("display:grid;aspect-ratio:1")]
    [InlineData("display:flex;aspect-ratio:1", "display:flex;flex-direction:column;aspect-ratio:1")]
    [InlineData("display:grid;aspect-ratio:1", "display:flex;aspect-ratio:1")]
    [InlineData("display:grid;aspect-ratio:1", "display:flex;flex-direction:column;aspect-ratio:1")]
    [InlineData("aspect-ratio:1", "display:flex;flex-direction:column;aspect-ratio:1")]
    [InlineData("display:flex;flex-direction:column;aspect-ratio:1;margin:0 5px", "flex-grow:1")]
    [InlineData("display:flex;aspect-ratio:3;min-height:0", "display:flex;flex-direction:column;aspect-ratio:1;height:100%")]
    public void Nested_Containers_Do_Not_Double_The_Work_Per_Level(string outer, string? inner = null)
    {
        var page = new LayoutTestPage("800px");
        var parent = page.Block;

        for (int level = 0; level < 10; level++)
            parent = Styled(parent, level % 2 == 0 ? outer : inner ?? outer);

        Styled(parent, "width:30px;height:40px");

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= 100, $"{laidOut} boxes laid out for 10 nested containers");
    }

    /// <summary>
    /// Nor do those with other boxes beside them, which make a container another height than its ratio or its
    /// <c>max-height</c> does, double the work with every level. That would be 32 times as much for ten levels as for five. Each
    /// box is laid out for its height first and for good after, and it is about four times as much, or five.
    /// </summary>
    /// <param name="level">The styles of the containers of one level in each other, with that of the box beside what is in
    /// it, after <c> + </c>.</param>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex;aspect-ratio:1/2;align-items:center + 1x900", "display:flex;aspect-ratio:1;align-self:center + 1x900")]
    [InlineData("display:flex;aspect-ratio:1 + 1x900", "display:flex;flex-direction:column;aspect-ratio:3")]
    [InlineData("display:flex + 1x900", "display:grid;aspect-ratio:40 + 1x30")]
    [InlineData("display:flex;flex-wrap:wrap;aspect-ratio:2", "display:grid;aspect-ratio:3;width:90%")]
    [InlineData("display:flex;aspect-ratio:1 + 1x900", "display:table")]
    // The one beside is taller than the rest at every level here, however wide that is.
    [InlineData("display:flex;aspect-ratio:1 + width:10%;aspect-ratio:1/20;align-self:flex-start", "display:table;flex:1")]
    [InlineData("display:flex;aspect-ratio:1 + width:10%;aspect-ratio:1/20;align-self:flex-start", "display:grid;max-height:fit-content;flex:1")]
    [InlineData("display:flex;aspect-ratio:1 + width:10%;aspect-ratio:1/20;align-self:flex-start", "max-height:fit-content;flex:1 + width:5px;height:50%")]
    [InlineData("display:flex", "display:flex;aspect-ratio:1;flex:1 + order:1;width:10%;aspect-ratio:1/20;min-height:fit-content", "display:grid;min-height:fit-content;flex:1")]
    [InlineData("display:flex;aspect-ratio:2 + 1x900", "display:table;width:100%", "display:flex;aspect-ratio:3 + 1x300")]
    [InlineData("display:flex", "display:flex;flex-direction:column;flex-wrap:wrap;aspect-ratio:40 + 1x300")]
    [InlineData("display:flex", "display:flex;flex-direction:column;flex-wrap:wrap;aspect-ratio:40 + 1x300", "display:grid")]
    [InlineData("display:flex", "display:flex;flex-direction:column;flex-wrap:wrap;max-height:350px + 1x300")]
    [InlineData("display:inline-flex;aspect-ratio:1/2 + width:9px;aspect-ratio:1", "display:flex;flex-direction:column;aspect-ratio:1 + 1x3", "")]
    [InlineData("display:flex;flex-direction:column;aspect-ratio:2;min-height:0 + 9x9", "overflow:hidden")]
    [InlineData("display:flex;flex-direction:column;aspect-ratio:1/2;height:50%", "", "display:flex;flex-direction:column-reverse + 1x30")]
    public void Nor_Do_Those_Beside_Other_Boxes(params string[] level)
    {
        long Cost(int depth)
        {
            var page = new LayoutTestPage("600px");
            var parent = page.Block;

            for (int i = 0; i < depth; i++)
            {
                foreach (string[] styles in level.Select(container => container.Split(" + ")))
                {
                    parent = Styled(parent, styles[0]);

                    if (styles.Length > 1)
                        Add(parent, styles[1], " | ");
                }
            }

            Styled(parent, "width:30px;height:40px");
            return BoxesLaidOut(page);
        }

        long some = Cost(5), more = Cost(10);

        Assert.True(more <= 6 * some, $"{some} boxes laid out for 5 levels, and {more} for 10");
    }

    private static long BoxesLaidOut(LayoutTestPage page)
    {
        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;
        try
        {
            page.Layout();
            return LayoutWorkTrace.Counts().GetValueOrDefault(LayoutWorkTrace.Counters.BoxesLaidOut);
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }

    /// <summary>
    /// Whether a percentage height comes to anything is asked of each box around it once. Asked twice, forty boxes with a
    /// ratio and <c>height: 100%</c> in each other were never done.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:block;aspect-ratio:1;height:100%")]
    [InlineData("display:flex;aspect-ratio:1;height:100%")]
    [InlineData("display:grid;aspect-ratio:1;height:100%")]
    [InlineData("display:block;height:100%")]
    public void Nested_Percentage_Heights_Are_Resolved_Once(string style)
    {
        var page = new LayoutTestPage("64px");
        var parent = page.Block;

        for (int level = 0; level < 40; level++)
            parent = Styled(parent, style);

        page.Layout();

        Assert.Equal(style.Contains("aspect-ratio") ? 64 : 0, parent.Size.Height, 1);
    }

    /// <summary>Lays a container out in each of the <see cref="Places"/>, and in a column, and compares what comes of it.</summary>
    private static void AssertEverywhere(string boxes, string display, string style, string items, string inAColumn)
    {
        foreach (var place in Places)
            AssertBoxes(boxes, place, display, style, items);

        AssertBoxes(inAColumn, InAColumn, display, style, items);
    }

    private static void AssertBoxes(string boxes, (string Around, string Own) place, string display, string style, string items)
    {
        var (_, container) = LayOut(place, display, style, items);

        Assert.Equal($"[{place}] {boxes}", $"[{place}] {Boxes(container)}");
    }

    private static (CssBox Around, CssBox Container) LayOut(
        (string Around, string Own) place, string display, string style, string items)
    {
        // On a line, it is laid out as an inline-level box.
        if (place.Own.StartsWith("vertical-align"))
            display = display == "block" ? "inline-block" : "inline-" + display;

        var page = new LayoutTestPage("800px");
        var around = Nested(page.Block, place.Around);
        var container = Styled(around, $"display:{display};{style};{place.Own}");
        Add(container, items, " | ");
        page.Layout();

        return (around, container);
    }

    /// <summary>The innermost of the boxes in each other that <paramref name="styles"/> has with <c> &gt; </c> between them.</summary>
    private static CssBox Nested(CssBox parent, string styles) => styles.Split(" > ").Aggregate(parent, Styled);

    private static void Add(CssBox parent, string items, string separator)
    {
        foreach (string item in items.Split(separator))
        {
            string[] parts = item.Split(" > ");
            var box = Styled(parent, Regex.Replace(parts[0].Replace("canvas;", ""), @"^(\d+)x(\d+)", "width:$1px;height:$2px"));

            if (parts[0].StartsWith("canvas;"))
                box.IntrinsicReplacedSize = new SizeF(20, 10);

            if (parts.Length > 1)
                Add(box, parts[1], " + ");
        }
    }

    /// <summary>The size of <paramref name="container"/>, and the place and size of each box in it.</summary>
    private static string Boxes(CssBox container)
    {
        var boxes = new List<string> { Size(container) };
        Add(container);
        return string.Join(" | ", boxes);

        void Add(CssBox parent)
        {
            foreach (var box in parent.Boxes.Where(box => box.HtmlTag is not null))
            {
                boxes.Add($"{Place(container, box)} {Size(box)}");
                Add(box);
            }
        }
    }

    private static string Place(CssBox container, CssBox box) =>
        $"{Rounded(box.Location.X - container.ClientLeft)},{Rounded(box.Location.Y - container.ClientTop)}";

    private static string Size(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.Size.Height)}";
}
