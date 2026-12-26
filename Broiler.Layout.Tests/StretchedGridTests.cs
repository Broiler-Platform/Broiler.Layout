using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.BoxNotation;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A flex row gives a grid that it stretches a height, which is definite (CSS Flexbox §9.8). The rows of the grid share it out
/// or are placed in it, and its items are laid out in what that gives them.
/// </summary>
/// <remarks>
/// <para>
/// The grid was laid out for the height of its content alone, and only made taller after that. What was centred in it stood at
/// its top, and a footer below a <c>1fr</c> row right under what is above that.
/// </para>
/// <para>
/// All sizes and places are those of Chromium 159, after one layout of the page and after two. The items of a grid, and what
/// comes of them, are given as <see cref="BoxNotation"/> has it.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(StretchedGridTests))]
[CollectionDefinition(nameof(StretchedGridTests), DisableParallelization = true)]
public sealed class StretchedGridTests
{
    private const string Column = "display:flex;flex-direction:column;";
    private const string Cell = " > display:table;width:60px > display:table-row > display:table-cell";

    /// <summary>
    /// Rows that are 100px tall, and what they are in. Those that are so by a box beside the grid, which is that tall, are
    /// marked.
    /// </summary>
    private static readonly (string Around, bool HasATallBox)[] Rows =
    [
        ("display:flex", true),
        ("display:flex;height:100px", false),
        ("display:flex;min-height:100px", false),
        ("display:flex;width:200px;aspect-ratio:2", false),
        ("display:flex;flex-wrap:wrap", true),
        ("display:flex;flex-wrap:wrap;height:100px", false),
        ("display:inline-flex;vertical-align:top", true),
        ("display:flex;height:100px > display:flex", false),
        (Column + "height:100px > display:flex;flex-grow:1", false),
        ("display:grid;height:100px > display:flex", false),
        ("position:relative;height:100px > display:flex;position:absolute;top:0;bottom:0", false),
    ];

    /// <summary>A grid 80px wide, whatever makes its row 100px tall.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("align-content:center", "30x10", "80x100 | 0,45 30x10")]
    [InlineData("align-content:end", "30x10 | 30x20", "80x100 | 0,70 30x10 | 0,80 30x20")]
    [InlineData("align-content:space-between", "30x10 | 30x20", "80x100 | 0,0 30x10 | 0,80 30x20")]
    [InlineData("align-items:center", "30x10", "80x100 | 0,45 30x10")]
    [InlineData("", "width:30px", "80x100 | 0,0 30x100")]
    [InlineData("", "30x10 | 30x20", "80x100 | 0,0 30x10 | 0,45 30x20")]
    [InlineData("grid-template-rows:auto 1fr auto", "30x10 | width:30px | 30x20", "80x100 | 0,0 30x10 | 0,10 30x70 | 0,80 30x20")]
    [InlineData("grid-template-rows:1fr 2fr", "30x10 | width:30px", "80x100 | 0,0 30x10 | 0,33.3 30x66.7")]
    [InlineData("grid-template-rows:50% auto", "width:30px | width:30px", "80x100 | 0,0 30x50 | 0,50 30x50")]
    [InlineData("grid-template-rows:repeat(auto-fill,30px);grid-auto-flow:column", "5x5 | 5x5 | 5x5 | 5x5", "80x100 | 0,0 5x5 | 0,30 5x5 | 0,60 5x5 | 40,0 5x5")]
    [InlineData("grid-template-columns:auto auto", "30x10 | width:20px", "80x100 | 0,0 30x10 | 45,0 20x100")]
    [InlineData("row-gap:10%", "30x10 | 30x20", "80x100 | 0,0 30x10 | 0,50 30x20")]
    // The items are as tall as their rows, and what is in them goes by that.
    [InlineData("", "width:30px;height:50%", "80x100 | 0,0 30x50")]
    [InlineData("", "width:30px > width:9px;height:50%", "80x100 | 0,0 30x100 | 0,0 9x50")]
    [InlineData("", "width:30px;display:flex;align-items:center > 9x9", "80x100 | 0,0 30x100 | 0,45.5 9x9")]
    [InlineData("", "width:30px;display:flex;flex-direction:column;justify-content:flex-end > 9x9", "80x100 | 0,0 30x100 | 0,91 9x9")]
    [InlineData("grid-template-rows:auto 1fr", "30x10 | width:30px;display:grid;grid-template-rows:1fr auto > width:9px + 9x9", "80x100 | 0,0 30x10 | 0,10 30x90 | 0,10 9x81 | 0,91 9x9")]
    // Its own box can be another, and what it has around that is not for its rows.
    [InlineData("align-content:end;padding:5px;border:2px solid", "30x10", "94x100 | 0,76 30x10")]
    [InlineData("align-content:end;padding:5px;border:2px solid;box-sizing:border-box", "30x10", "80x100 | 0,76 30x10")]
    [InlineData("align-content:end;margin:5px 0", "30x10", "80x90 | 0,80 30x10")]
    [InlineData("align-content:end;max-height:60px", "30x10", "80x60 | 0,50 30x10")]
    [InlineData("align-content:end;position:relative", "30x10 | 9x9;position:absolute;bottom:0", "80x100 | 0,90 30x10 | 0,91 9x9")]
    public void It_Is_Laid_Out_In_The_Height_Of_The_Row(string style, string items, string boxes)
    {
        foreach (var (around, hasATallBox) in Rows)
            AssertBoxes(boxes, around, "display:grid;width:80px;" + style, items, hasATallBox ? "9x100" : null);
    }

    /// <summary>Control: a grid that the row does not stretch, for its alignment, its margins or its own height, is as it was.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("align-self:flex-start", "80x10 | 0,0 30x10")]
    [InlineData("margin-top:auto", "80x10 | 0,0 30x10")]
    [InlineData("height:40px", "80x40 | 0,30 30x10")]
    [InlineData("min-height:120px", "80x120 | 0,110 30x10")]
    public void Control_Another_Grid_Goes_By_Its_Own_Height(string style, string boxes) =>
        AssertBoxes(boxes, "display:flex;height:100px", "display:grid;width:80px;align-content:end;" + style, "30x10");

    /// <summary>
    /// A row can leave a grid less than its rows come to. They keep what their items need, unless their least height is another,
    /// and what is in them can scroll.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("grid-template-rows:1fr 1fr", "30x40 | 30x40", "80x50 | 0,0 30x40 | 0,40 30x40")]
    [InlineData("grid-template-rows:auto minmax(0,1fr)", "30x10 | width:30px > 9x200", "80x50 | 0,0 30x10 | 0,10 30x40 | 0,10 9x200")]
    [InlineData("grid-template-rows:auto 1fr", "30x10 | width:30px;overflow:auto;min-height:0 > 9x200", "80x50 | 0,0 30x10 | 0,10 30x40 | 0,10 9x200")]
    [InlineData("align-content:end", "30x40 | 30x40", "80x50 | 0,-30 30x40 | 0,10 30x40")]
    public void It_Can_Be_Lower_Than_Its_Rows(string style, string items, string boxes) =>
        AssertBoxes(boxes, "display:flex;height:50px", "display:grid;width:80px;" + style, items);

    /// <summary>
    /// A percentage in the <c>min-height</c> or <c>max-height</c> of an item refers to its grid area (CSS Grid §6.2), and not to
    /// the grid, also where that has a height of its own, or none. While the rows are sized, it holds nothing.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex;height:90px", "", "30x32 | 30x50;max-height:50% | 30x26", "80x90 | 0,0 30x32 | 0,32 30x25 | 0,82 30x26")]
    [InlineData("width:200px", "height:90px", "30x32 | 30x50;max-height:50% | 30x26", "80x90 | 0,0 30x32 | 0,32 30x25 | 0,82 30x26")]
    [InlineData("width:200px", "", "30x32 | 30x50;max-height:50% | 30x26", "80x108 | 0,0 30x32 | 0,32 30x25 | 0,82 30x26")]
    [InlineData("display:flex;height:90px", "", "30x10 | width:30px;min-height:50%;align-self:start > 9x12 | 30x10", "80x90 | 0,0 30x10 | 0,29.3 30x15.7 | 0,29.3 9x12 | 0,60.7 30x10")]
    [InlineData("width:200px", "height:90px", "30x10 | width:30px;min-height:50%;align-self:start > 9x12 | 30x10", "80x90 | 0,0 30x10 | 0,29.3 30x15.7 | 0,29.3 9x12 | 0,60.7 30x10")]
    [InlineData("display:flex;height:90px", "", "30x60;max-height:50%", "80x90 | 0,0 30x45")]
    [InlineData("display:flex;min-height:90px", "", "30x60;max-height:50%", "80x90 | 0,0 30x45")]
    public void Percentage_Limits_Of_Its_Items_Refer_To_Their_Areas(string around, string style, string items, string boxes) =>
        AssertBoxes(boxes, around, "display:grid;width:80px;" + style, items);

    /// <summary>
    /// An item that such a limit holds has no definite height by that, and percentages in it hold nothing. It has one where it
    /// fills its area, or has a height of its own.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:30px;align-self:start;min-height:50%;display:flex;flex-direction:column > 9x20;max-height:50%", "80x80 | 0,0 30x40 | 0,0 9x20")]
    [InlineData("width:30px;align-self:start;max-height:50%;display:flex;flex-direction:column > 9x60;flex-shrink:0 + width:9px;height:50%", "80x80 | 0,0 30x40 | 0,0 9x60 | 0,60 9x0")]
    [InlineData("width:30px;align-self:start;min-height:50% > width:9px;height:50%", "80x80 | 0,0 30x40 | 0,0 9x0")]
    [InlineData("width:30px;max-height:50% > width:9px;height:50%", "80x80 | 0,0 30x40 | 0,0 9x20")]
    [InlineData("width:30px;height:60px;max-height:50% > width:9px;height:50%", "80x80 | 0,0 30x40 | 0,0 9x20")]
    [InlineData("width:30px;aspect-ratio:1/2;max-height:50% > width:9px;height:50%", "80x80 | 0,0 30x40 | 0,0 9x20")]
    [InlineData("width:30px;align-self:start;min-height:50%;max-height:20px > width:9px;height:50%", "80x80 | 0,0 30x40 | 0,0 9x0")]
    public void An_Item_Held_To_A_Limit_Has_No_Definite_Height(string item, string boxes)
    {
        AssertBoxes(boxes, "width:200px", "display:grid;width:80px;height:80px", item);
        AssertBoxes(boxes, "display:flex;height:80px", "display:grid;width:80px", item);
    }

    /// <summary>
    /// A container with an aspect ratio, 30px tall by that, or as tall as its content where that is taller. If a row stretches it
    /// to the height that it has already, percentages still refer to the 30px. Else, they refer to the other height.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex", "display:grid;row-gap:10%", "width:30px;display:flex;align-items:flex-end > 9x9 | 30x40", "90x52 | 0,0 30x9 | 0,0 9x9 | 0,14.2 30x40")]
    [InlineData("display:flex;height:80px", "display:grid;row-gap:10%", "width:30px;display:flex;align-items:flex-end > 9x9 | 30x40", "90x80 | 0,0 30x20.5 | 0,11.5 9x9 | 0,28.5 30x40")]
    [InlineData("display:flex", "display:grid;grid-template-rows:1fr 1fr", "30x10 | width:30px", "90x30 | 0,0 30x10 | 0,15 30x15")]
    [InlineData("display:flex;height:80px", "display:grid;grid-template-rows:1fr 1fr", "30x10 | width:30px", "90x80 | 0,0 30x10 | 0,40 30x40")]
    [InlineData("display:flex", "display:flex", "9x50 | width:9px;height:50% | width:30px;display:grid;align-content:end > 9x9", "90x50 | 0,0 9x50 | 9,0 9x15 | 18,0 30x50 | 18,41 9x9")]
    [InlineData("display:flex;height:80px", "display:flex", "9x50 | width:9px;height:50% | width:30px;display:grid;align-content:end > 9x9", "90x80 | 0,0 9x50 | 9,0 9x40 | 18,0 30x80 | 18,71 9x9")]
    [InlineData("display:flex", "display:grid;grid-template-rows:50% 50%", "width:30px > width:9px", "90x30 | 0,0 30x15 | 0,0 9x0")]
    [InlineData("display:flex", "display:grid", "width:30px;display:flex > width:9px", "90x30 | 0,0 30x30 | 0,0 9x30")]
    // What such a ratio gives it is what a limit by the content comes to, too, and it is known before the content is laid out.
    [InlineData("display:flex;height:80px", "display:grid;max-height:max-content", "width:30px", "90x30 | 0,0 30x30")]
    [InlineData("display:flex;height:80px", "display:block;max-height:max-content", "width:30px;height:100%", "90x30 | 0,0 30x30")]
    [InlineData("display:flex;height:20px", "display:grid;min-height:max-content", "width:30px", "90x30 | 0,0 30x30")]
    public void It_Can_Have_Its_Height_By_Its_Ratio(string around, string style, string items, string boxes) =>
        AssertBoxes(boxes, around, "width:90px;aspect-ratio:3;" + style, items);

    /// <summary>
    /// A row 100px tall by its ratio, which a box beside the others makes taller, or the <c>min-height</c> of one of them. They
    /// all go by the height that comes of that, whichever of them is first.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:40px;display:grid;align-content:center > 20x10 | 9x130", "200x130 | 0,0 40x130 | 0,60 20x10 | 40,0 9x130")]
    [InlineData("width:40px;display:grid;align-content:center > 20x10 | width:30px;display:grid;min-height:150px > 20x10 | width:40px;display:grid;align-content:center > 20x10", "200x150 | 0,0 40x150 | 0,70 20x10 | 40,0 30x150 | 40,0 20x10 | 70,0 40x150 | 70,70 20x10")]
    [InlineData("width:40px;display:flex;align-items:center > 20x10 | width:30px;display:flex;min-height:150px > 20x10 | width:40px;display:flex;align-items:center > 20x10", "200x150 | 0,0 40x150 | 0,70 20x10 | 40,0 30x150 | 40,0 20x10 | 70,0 40x150 | 70,70 20x10")]
    [InlineData("width:40px > width:9px;height:50% | width:30px;min-height:150px > width:9px;height:50% | width:40px > width:9px;height:50%", "200x150 | 0,0 40x150 | 0,0 9x75 | 40,0 30x150 | 40,0 9x75 | 70,0 40x150 | 70,0 9x75")]
    [InlineData("width:40px;display:grid;align-content:center > 20x10 | width:30px;display:table;min-height:150px | width:40px;display:grid;align-content:center > 20x10", "200x150 | 0,0 40x150 | 0,70 20x10 | 40,0 30x150 | 70,0 40x150 | 70,70 20x10")]
    [InlineData("width:40px;display:grid;align-content:center > 20x10 | 9x130 | width:30px;display:grid;min-height:fit-content > 9x150 | width:40px;display:grid;align-content:center > 20x10", "200x150 | 0,0 40x150 | 0,70 20x10 | 40,0 9x130 | 49,0 30x150 | 49,0 9x150 | 79,0 40x150 | 79,70 20x10")]
    public void Its_Row_Can_Be_Taller_Than_The_Ratio_Of_That(string items, string boxes) =>
        AssertBoxes(boxes, "width:300px", "display:flex;width:200px;aspect-ratio:2", items);

    /// <summary>
    /// For a limit by the content, a grid is as tall as its rows from the first to the last, with the space that
    /// <c>align-content</c> puts between them, and wherever it puts them. So it is at a plain <c>height</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-height:fit-content;align-content:end", "9x40 | 9x50", "30x90 | 0,-10 9x40 | 0,30 9x50")]
    [InlineData("min-height:fit-content;align-content:center", "9x40 | 9x50", "30x90 | 0,-5 9x40 | 0,35 9x50")]
    [InlineData("max-height:fit-content;align-content:end", "9x10 | 9x20", "30x30 | 0,50 9x10 | 0,60 9x20")]
    [InlineData("max-height:fit-content;align-content:space-between", "9x10 | 9x20", "30x80 | 0,0 9x10 | 0,60 9x20")]
    [InlineData("max-height:fit-content;align-content:space-around", "9x10 | 9x20", "30x55 | 0,12.5 9x10 | 0,47.5 9x20")]
    public void It_Can_Be_Held_To_Its_Rows(string style, string items, string boxes)
    {
        AssertBoxes(boxes, "display:flex;height:80px", "display:grid;width:30px;" + style, items);
        AssertBoxes(boxes, "width:200px", "display:grid;width:30px;height:80px;" + style, items);
    }

    /// <summary>
    /// A <c>min-height</c> that goes by the content can be above the <c>max-height</c>. It is the one that counts, also for what
    /// is in the container.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:grid;aspect-ratio:1/3", "width:9px", "30x90 | 0,0 9x90")]
    [InlineData("display:block;aspect-ratio:1/3", "width:9px;height:50%", "30x90 | 0,0 9x45")]
    [InlineData("display:grid;align-content:end", "9x20 | 9x50", "30x70 | 0,-10 9x20 | 0,10 9x50")]
    public void Its_Limits_Can_Exclude_Each_Other(string style, string items, string boxes) =>
        AssertBoxes(boxes, "display:flex;height:80px", "width:30px;min-height:fit-content;max-height:60px;" + style, items);

    /// <summary>
    /// A grid that has no width, as one with nothing but empty boxes, has its rows all the same, and so it has at a plain
    /// <c>height</c>. What is in it overflows its columns.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "", "0x80 | 0,0 0x80")]
    [InlineData("align-content:center;grid-template-rows:auto 1fr", "", "0x80 | 0,0 0x0")]
    [InlineData("grid-template-rows:auto 1fr", "20x20 | width:20px", "0x80 | 0,0 20x20 | 0,20 20x60")]
    [InlineData("grid-template-columns:auto auto", "20x20 | 20x20", "0x80 | 0,0 20x20 | 20,0 20x20")]
    [InlineData("grid-template-columns:1fr 1fr", "20x20 | height:20px", "0x80 | 0,0 20x20 | 20,0 0x20")]
    [InlineData("align-content:end", "display:flex;flex-wrap:wrap > 20x20 + 20x20", "0x80 | 0,40 20x40 | 0,40 20x20 | 0,60 20x20")]
    public void It_Can_Have_No_Width(string style, string items, string boxes)
    {
        AssertBoxes(boxes, "display:flex;height:80px", "display:grid;width:0;" + style, items);
        AssertBoxes(boxes, "width:200px", "display:grid;width:0;height:80px;" + style, items);
    }

    /// <summary>
    /// With vertical text, the height of the row is how long the lines are, and the columns of a grid share it out. So it is for
    /// flex containers and blocks.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:grid", "width:20px", "60x100 | 40,0 20x100")]
    [InlineData("display:grid;grid-template-columns:1fr 1fr", "width:20px | width:20px", "60x100 | 40,0 20x50 | 40,50 20x50")]
    [InlineData("display:grid;justify-content:center;grid-template-columns:20px", "width:20px", "60x100 | 40,40 20x20")]
    [InlineData("display:flex;justify-content:center", "20x20", "60x100 | 40,40 20x20")]
    [InlineData("display:flex;flex-direction:column", "width:20px | 10x10", "60x100 | 40,0 20x100 | 30,0 10x10")]
    [InlineData("display:block", "width:20px", "60x100 | 40,0 20x100")]
    [InlineData("display:block", "width:20px;height:50%", "60x100 | 40,0 20x50")]
    public void Vertical_Text_Has_Its_Height_For_Its_Lines(string style, string items, string boxes)
    {
        const string Vertical = ";writing-mode:vertical-rl";

        // The items inherit it.
        items = items.Replace(" | ", Vertical + " | ") + Vertical;

        AssertBoxes(boxes, "display:flex", "width:60px;" + style + Vertical, items, "9x100");
        AssertBoxes(boxes, "display:flex;height:100px", "width:60px;" + style + Vertical, items);
    }

    /// <summary>
    /// A column stretches a box with vertical text across the lines, and its <c>max-width</c> holds it, also one that goes by the
    /// content. So does a <c>min-width</c> in a row, but where an aspect ratio makes that, it goes by how high the box is before
    /// the row stretches it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex;flex-direction:column;width:200px", "max-width:60px;height:40px;display:grid", "width:50%", "60x40 | 30,0 30x40")]
    [InlineData("display:flex;flex-direction:column;width:200px", "max-width:60px;height:40px;display:flex;align-items:center", "20x9", "60x40 | 20,0 20x9")]
    [InlineData("display:flex;width:200px;height:80px", "width:20px;min-width:50%;max-width:30px;display:grid", "width:50%", "100x80 | 50,0 50x80")]
    [InlineData("display:flex;flex-direction:column;width:200px", "max-width:max-content", "20x30", "20x30 | 0,0 20x30")]
    [InlineData("display:flex;flex-direction:column;width:200px", "max-width:max-content;display:grid", "width:20px | width:10px", "200x0 | 180,0 20x0 | 85,0 10x0")]
    [InlineData("display:flex;height:80px", "min-width:max-content;display:grid", "width:20px | width:10px", "30x80 | 10,0 20x80 | 0,0 10x80")]
    [InlineData("display:flex;width:200px;min-height:80px", "min-width:max-content;width:50%;aspect-ratio:3;display:flex", "20x10", "100x80 | 80,0 20x10")]
    public void Limits_Of_Vertical_Text(string around, string style, string items, string boxes)
    {
        const string Vertical = ";writing-mode:vertical-rl";

        AssertBoxes(boxes, around, style + Vertical, items.Replace(" | ", Vertical + " | ") + Vertical);
    }

    /// <summary>
    /// What is in a column with a height is laid out late where a row around it asks for that, and a grid in it is finished
    /// after. So is one in any box that the row lays out again, and one in a row or a table that stays as tall as it is.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex > display:flex", Column + "height:40px", "display:grid > min-height:42px > width:22px;height:100%", "22x40 | 0,0 22x42 | 0,0 22x42 | 0,0 22x42")]
    [InlineData("display:flex > display:flex", Column + "height:80px", "display:grid;height:100% > display:flex > width:11px", "11x80 | 0,0 11x80 | 0,0 11x80 | 0,0 11x80")]
    [InlineData("display:flex", "display:flex", "display:grid;grid-template-rows:1fr auto > width:9px + 9x9 | 5x40", "14x40 | 0,0 9x40 | 0,0 9x31 | 0,31 9x9 | 9,0 5x40")]
    [InlineData("display:flex", "display:grid;width:60px;max-height:39px", "width:20px;min-height:50% > 9x10 | width:20px > width:9px;height:50% | 20x42", "60x39 | 0,0 20x0 | 0,0 9x10 | 0,0 20x0 | 0,0 9x0 | 0,0 20x42")]
    [InlineData("display:flex", "display:grid;width:60px;grid-template-rows:repeat(auto-fill,30px);align-content:space-between", "width:20px | width:20px;padding:10% 0 > width:9px;height:50%", "60x42 | 0,0 20x30 | 0,30 20x12 | 0,36 9x0")]
    [InlineData("display:flex", "width:60px", "height:50%;width:9px | display:grid;align-content:end;height:40px > 9x9", "60x40 | 0,0 9x20 | 0,20 60x40 | 0,51 9x9")]
    [InlineData("display:flex" + Cell, "display:grid;grid-template-columns:auto auto", "width:20px;display:flex;align-items:flex-end > 9x9 | 9x30", "60x30 | 0,0 20x30 | 0,21 9x9 | 35.5,0 9x30")]
    [InlineData("display:flex;height:80px" + Cell, "display:grid;grid-template-columns:auto auto", "width:20px;display:flex;align-items:flex-end > 9x9 | 9x30", "60x30 | 0,0 20x30 | 0,21 9x9 | 35.5,0 9x30")]
    [InlineData("display:flex > display:flex" + Cell, "display:grid;grid-template-columns:auto auto", "width:20px;display:flex;align-items:flex-end > 9x9 | 9x30", "60x30 | 0,0 20x30 | 0,21 9x9 | 35.5,0 9x30")]
    public void Nothing_In_It_Is_Left_Unfinished(string around, string style, string items, string boxes) =>
        AssertBoxes(boxes, around, style, items);

    /// <summary>
    /// Each grid is laid out twice, for the height of its content and in that of its row, and not twice as often as the one
    /// around it. At every level, a box before or after the grid makes the row a little taller.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex", "display:grid")]
    [InlineData("display:flex;flex-wrap:wrap", "display:grid")]
    [InlineData("display:flex", "display:grid", "")]
    [InlineData("display:flex;flex-wrap:wrap", "display:grid", "display:flex")]
    [InlineData("display:flex", "display:grid", Column, "flex:1")]
    [InlineData("display:flex", "", "display:flex", "display:grid")]
    [InlineData("display:grid;grid-template-columns:1fr auto", "display:flex;flex-wrap:wrap")]
    [InlineData("display:flex", "display:grid;grid-template-rows:1fr auto;flex:1")]
    // The ratio makes the row lower than that box.
    [InlineData("display:flex;aspect-ratio:40", "display:grid")]
    [InlineData("display:flex;aspect-ratio:40", "display:flex")]
    [InlineData("display:flex;aspect-ratio:40", "display:table", "display:table-row", "display:table-cell")]
    [InlineData("display:flex;writing-mode:horizontal-tb", "display:flex;flex-direction:column;writing-mode:vertical-rl")]
    public void Nests_Do_Not_Double_The_Work_Per_Level(params string[] styles) =>
        AssertDoesNotDouble("width:3px;height:", styles);

    /// <summary>
    /// The same where a table makes the row taller than its ratio does. It is laid out before the grid for that.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Nor_Do_They_Beside_A_Table_That_Makes_The_Row_Taller() =>
        AssertDoesNotDouble("width:3px;display:table;min-height:", "display:flex;aspect-ratio:40", "display:grid");

    /// <summary>
    /// Nests boxes with <paramref name="styles"/> five times and ten times, and compares how many boxes that lays out. Beside each
    /// one in a flex container or a grid, before it or after it, is a box with the style <paramref name="beside"/>, which a height
    /// in px completes.
    /// </summary>
    private static void AssertDoesNotDouble(string beside, params string[] styles)
    {
        foreach (bool isBefore in new[] { true, false })
        {
            long some = Cost(5, isBefore), more = Cost(10, isBefore);

            Assert.True(more <= 4.2 * some, $"{some} boxes laid out for 5 levels, and {more} for 10");
        }

        long Cost(int depth, bool isBefore)
        {
            var page = new LayoutTestPage("800px");
            Nest(page.Block, level: 0);
            return BoxesLaidOut(page);

            void Nest(CssBox parent, int level)
            {
                if (level == depth * styles.Length)
                {
                    Styled(parent, "width:10px;height:10px");
                    return;
                }

                // It is taller than what is beside it, and those further in are lower.
                string? other = parent.Display is "flex" or "grid" ? $"{beside}{60 + 9 * (depth - level / styles.Length)}px" : null;

                if (isBefore && other is not null)
                    Styled(parent, other);

                Nest(Styled(parent, styles[level % styles.Length]), level + 1);

                if (!isBefore && other is not null)
                    Styled(parent, other);
            }
        }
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
    /// Lays a box with <paramref name="style"/> and <paramref name="items"/> out in the boxes that <paramref name="around"/> has,
    /// beside one of the size <paramref name="beside"/>, and compares what comes of it.
    /// </summary>
    private static void AssertBoxes(string boxes, string around, string style, string items, string? beside = null)
    {
        var page = new LayoutTestPage("800px");
        var row = Nested(page.Block, around);
        var container = Styled(row, style);
        AddItems(container, items);

        if (beside is not null)
            AddItems(row, beside);

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();

            Assert.Equal($"[{around}] {layout}: {boxes}", $"[{around}] {layout}: {Describe(container)}");
            page.AssertNothingWaits($" after layout {layout} in [{around}] {style}: {items}");
        }
    }
}
