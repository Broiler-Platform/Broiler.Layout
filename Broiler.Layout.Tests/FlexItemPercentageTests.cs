using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A percentage in a flex item refers to the height that its container gives the item, where that is definite (CSS
/// Flexbox §9.8), also if the item is as tall as its content.
/// </summary>
/// <remarks>
/// <para>
/// An item is laid out for the height of its content first, in which a percentage counts as <c>auto</c>. A column laid it
/// out again only at another height, and a row never did for the height it stretched the item to, unless it was a flex
/// container. A box with <c>height: 50%</c> in an item 100px tall was 0px tall.
/// </para>
/// <para>
/// The pages are in a block 200px wide. The tests give where the elements with an <c>id</c> are, each as
/// <c>left,top,width,height</c>, after one layout of the page and after two. All numbers are Chromium 159's.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(FlexItemPercentageTests))]
[CollectionDefinition(nameof(FlexItemPercentageTests), DisableParallelization = true)]
public sealed class FlexItemPercentageTests
{
    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>
    /// The item is 100px tall by what is in it, in a column with a height or in one that gets a height from its own
    /// container, and in a row, with or without a height.
    /// </summary>
    [Theory]
    [InlineData("<div id='a' style='width:20px;height:50%'></div>", "0,0,20,50", 50)]
    [InlineData("<div id='a' style='width:20px;min-height:50%'></div>", "0,0,20,50", 50)]
    [InlineData("<div id='a' style='width:20px;height:calc(50% + 10px)'></div>", "0,0,20,60", 60)]
    [InlineData("<div id='a' style='width:20px;height:50%;border-left-width:2px;border-left-style:solid'></div>", "0,0,22,50", 50)]
    [InlineData("<div style='height:50%'><div id='a' style='width:20px;height:50%'></div></div>", "0,0,20,25", 50)]
    [InlineData("<div style='height:0'><div id='a' style='width:20px;height:50%'></div></div>", "0,0,20,0", 0)]
    [InlineData("<div><div id='a' style='width:20px;height:50%'></div></div>", "0,0,20,0", 0)]
    [InlineData("<div style='display:flex;height:50%'><div id='a' style='width:20px'></div></div>", "0,0,20,50", 50)]
    [InlineData("<div style='" + Column + "height:50%'><div id='a' style='width:20px;flex-grow:1'></div></div>", "0,0,20,50", 50)]
    [InlineData("<div style='position:relative;width:20px;height:50%'><div id='a' style='position:absolute;bottom:0;width:5px;height:50%'></div></div>", "0,25,5,25", 50)]
    [InlineData("<div style='height:0'><div id='a' style='width:20px;height:10px;position:relative;top:10%'></div></div>", "0,0,20,10", 0)]
    public void It_Refers_To_The_Height_Of_The_Item(string box, string expected, int bottom)
    {
        string item = $"<div id='item' style='width:200px'>{box}<div id='b' style='height:100px'></div></div>";
        expected = $"0,0,200,100 {expected} 0,{bottom},200,100";

        foreach (string container in (string[])
        [
            $"<div style='{Column}height:300px'>{item}</div>",
            $"<div style='{Column}height:50px'>{item}</div>",
            $"<div style='{Column}height:300px;flex-wrap:wrap;align-content:flex-start'>{item}</div>",
            $"<div style='{Column}height:300px;align-items:flex-start'>{item}</div>",
            $"<div style='{Column}height:300px'><div style='{Column}'>{item}</div></div>",
            $"<div style='display:flex'><div style='{Column}'>{item}</div></div>",
            $"<div style='display:flex'>{item}</div>",
            $"<div style='display:flex;height:100px'>{item}</div>",
            $"<div style='display:flex;min-height:100px'>{item}</div>",
            $"<div style='display:flex;flex-wrap:wrap'>{item}</div>",
            $"<div style='{Column}min-height:300px'><div style='display:flex'>{item}</div></div>",
            $"<div style='display:inline-flex;vertical-align:top'>{item}</div>",
        ])
        {
            AssertBoxes(expected, container);
        }
    }

    /// <summary>
    /// A box that is moved by a percentage takes no other room, and one that is held to one is as tall as that leaves it.
    /// </summary>
    [Theory]
    [InlineData("<div id='a' style='position:relative;top:10%;height:100px'></div>", "0,0,200,100 0,10,200,100")]
    [InlineData("<div id='a' style='position:relative;bottom:10%;height:100px'></div>", "0,0,200,100 0,-10,200,100")]
    [InlineData("<div id='a' style='max-height:50%'><div id='b' style='height:100px'></div></div>", "0,0,200,100 0,0,200,50 0,0,200,100")]
    public void So_Do_Offsets_And_Limits(string box, string expected)
    {
        AssertBoxes(expected, $"<div style='{Column}height:300px'><div id='item'>{box}</div></div>");
        AssertBoxes(expected, $"<div style='display:flex'><div id='item' style='width:200px'>{box}</div></div>");
    }

    /// <summary>
    /// A height that comes from the content is not definite: that of a column without a height, also with a
    /// <c>min-height</c>, or of an item that its row does not stretch.
    /// </summary>
    [Theory]
    [InlineData(Column, "")]
    [InlineData(Column + "min-height:300px", "")]
    [InlineData(Column + "max-height:300px", "")]
    [InlineData("display:flex;align-items:flex-start", "width:200px")]
    [InlineData("display:flex", "width:200px;align-self:flex-start")]
    [InlineData("display:flex", "width:200px;margin-bottom:auto")]
    public void It_Counts_For_Nothing_Without_A_Definite_Height(string container, string item) =>
        AssertBoxes("0,0,200,100 0,0,20,0 0,0,200,100",
            $"<div style='{container}'><div id='item' style='{item}'><div id='a' style='width:20px;height:50%'></div>"
            + "<div id='b' style='height:100px'></div></div></div>");

    /// <summary>In a grid it is one of the grid area around the box, and in a table one of the cell.</summary>
    [Theory]
    [InlineData("display:flex", "display:grid")]
    [InlineData("display:flex;height:100px", "display:grid")]
    [InlineData("display:flex", "display:table")]
    [InlineData("display:flex;height:100px", "display:table")]
    [InlineData(Column + "height:300px", "display:table")]
    public void In_A_Grid_Or_A_Table_It_Refers_To_Something_Else(string container, string item) =>
        AssertBoxes("0,0,200,100 0,0,20,0 0,0,200,100",
            $"<div style='{container}'><div id='item' style='width:200px;{item}'><div id='a' style='width:20px;min-height:50%'></div>"
            + "<div id='b' style='height:100px'></div></div></div>");

    /// <summary>
    /// In a multi-column item it counts only if the item gets another height than that of its content. The item is measured
    /// without it: an image that gets wider by it overflows the item.
    /// </summary>
    [Theory]
    [InlineData(Column + "height:60px", "column-count:1;flex-grow:1", 60, "0,0,200,60 0,0,200,0 0,0,200,60")]
    [InlineData(Column + "height:60px", "column-count:1;flex-grow:1", 30, "0,0,200,60 0,0,200,30 0,30,200,30")]
    [InlineData(Column + "height:100px", "column-width:150px", 60, "0,0,200,60 0,0,200,0 0,0,200,60")]
    [InlineData(Column + "height:100px", "display:grid;column-count:1;row-gap:10%", 60, "0,0,200,60 0,0,200,0 0,6,200,60")]
    [InlineData("display:flex;min-height:60px", "column-count:1;width:200px", 60, "0,0,200,60 0,0,200,0 0,0,200,60")]
    [InlineData("display:flex;min-height:60px", "column-count:1;width:200px", 30, "0,0,200,60 0,0,200,30 0,30,200,30")]
    [InlineData("display:flex;height:60px", "column-count:1;width:200px", 30, "0,0,200,60 0,0,200,30 0,30,200,30")]
    public void In_A_Multi_Column_Item_It_Needs_Another_Height(string container, string item, int height, string expected) =>
        AssertBoxes(expected,
            $"<div style='{container}'><div id='item' style='{item}'><div id='a' style='height:50%'></div>"
            + $"<div id='b' style='height:{height}px'></div></div></div>");

    /// <inheritdoc cref="In_A_Multi_Column_Item_It_Needs_Another_Height"/>
    [Theory]
    [InlineData(Column + "height:100px", "flex-grow:1", "0,0,200,100 0,0,200,100")]
    [InlineData(Column + "height:100px;align-items:flex-start", "", "0,0,20,10 0,0,20,10")]
    [InlineData("display:flex;height:100px", "", "0,0,20,100 0,0,200,100")]
    public void So_Does_An_Image_In_One(string container, string item, string expected) =>
        AssertBoxes(expected,
            $"<div style='{container}'><div id='item' style='column-count:1;{item}'>"
            + "<img id='image' src='20x10' style='display:block;height:100%'></img></div></div>");

    /// <summary>So does an image on a line in the item, also in an inline box: it is half as tall as its natural 100px.</summary>
    [Theory]
    [InlineData("display:flex", "", "0,0,200,100 0,0,10,50")]
    [InlineData("display:flex", "span", "0,0,200,100 0,0,10,50")]
    [InlineData("display:flex;height:80px", "span", "0,0,200,80 0,0,8,40")]
    [InlineData(Column + "height:300px", "span", "0,0,200,100 0,0,10,50")]
    [InlineData(Column, "span", "0,0,200,100 0,0,20,100")]
    public void So_Does_An_Image_On_A_Line(string container, string inline, string expected)
    {
        string image = "<img id='image' src='20x100' style='height:50%;vertical-align:top'></img>";
        AssertBoxes(expected, $"<div style='{container}'><div id='item' style='width:200px'>"
            + (inline.Length > 0 ? $"<{inline}>{image}</{inline}>" : image) + "</div></div>");
    }

    /// <summary>So does a block in an inline box, which has no height for it.</summary>
    [Theory]
    [InlineData("display:flex", "<div id='a' style='width:20px;min-height:50%'></div>", "0,0,200,100 0,0,20,50 0,50,200,100")]
    [InlineData(Column + "height:300px", "<div id='a' style='width:20px;min-height:50%'></div>", "0,0,200,100 0,0,20,50 0,50,200,100")]
    [InlineData(Column + "height:300px", "<b><div id='a' style='width:20px;min-height:50%'></div></b>", "0,0,200,100 0,0,20,50 0,50,200,100")]
    [InlineData(Column + "height:300px;align-items:flex-start", "<img id='a' src='20x10' style='display:block;height:50%'></img>",
        "0,0,110,110 0,0,110,55 0,55,110,100")]
    public void So_Does_A_Block_In_An_Inline_Box(string container, string content, string expected) =>
        AssertBoxes(expected,
            $"<div style='{container}'><div id='item'{(container.Contains("flex-start") ? "" : " style='width:200px'")}><span>{content}</span>"
            + "<div id='b' style='height:100px'></div></div></div>");

    /// <summary>
    /// What refers to the height of a column that is an item itself: its own items, their bases, and its gaps. So do the gaps
    /// of any other item.
    /// </summary>
    [Theory]
    [InlineData("", "height:50%", "height:50px", "0,0,200,50 0,50,200,50")]
    [InlineData("", "flex-basis:25%", "height:75px", "0,0,200,25 0,25,200,75")]
    [InlineData("", "flex-basis:25%;flex-shrink:0", "height:100px;flex-shrink:0", "0,0,200,25 0,25,200,100")]
    [InlineData("", "min-height:50%;flex-shrink:0", "height:100px", "0,0,200,50 0,50,200,50")]
    [InlineData("row-gap:10%", "height:40px;flex-shrink:0", "height:60px", "0,0,200,40 0,50,200,50")]
    [InlineData("row-gap:10%", "height:40px;flex-shrink:0", "height:60px;flex-shrink:0", "0,0,200,40 0,50,200,60")]
    [InlineData("display:grid;row-gap:10%", "height:40px", "height:60px", "0,0,200,40 0,50,200,60")]
    public void So_Does_What_Is_In_A_Column_In_The_Row(string column, string first, string second, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:flex'><div style='{Column}width:200px;{column}'><div id='a' style='{first}'></div>"
            + $"<div id='b' style='{second}'></div></div><div style='height:100px'></div></div>");

    /// <summary>
    /// A row lays an item with an <c>aspect-ratio</c> out in the height that has by its width, and keeps it as it is, 60px of
    /// percentages and all, if its content makes it taller than that.
    /// </summary>
    [Fact]
    public void In_An_Item_With_A_Ratio_It_Refers_To_The_Height_By_That() =>
        AssertBoxes("0,0,120,76 0,0,120,60",
            "<div style='display:flex'><div id='item' style='width:120px;aspect-ratio:2 / 1'><div id='a' style='height:100%'></div>"
            + "<div style='height:16px'></div></div></div>");

    /// <summary>An item that a row leaves no height has one of nothing, and so has a percentage of it.</summary>
    [Theory]
    [InlineData("", "max-height:0", 0)]
    [InlineData("height:20px", "margin-top:20px", 20)]
    [InlineData("height:20px", "margin-top:30px", 30)]
    public void In_An_Item_Without_Room_It_Is_Nothing(string row, string item, int top) =>
        AssertBoxes($"0,{top},200,0 0,{top},20,0 0,{top},200,30",
            $"<div style='display:flex;{row}'><div id='item' style='width:200px;{item}'><div id='a' style='width:20px;height:50%'></div>"
            + "<div id='b' style='height:30px'></div></div></div>");

    /// <summary>Nor does a row with <c>height: 0</c> give its items any height for it.</summary>
    [Theory]
    [InlineData("height:50%")]
    [InlineData("height:100px;max-height:100%")]
    public void In_A_Row_Without_Height_It_Is_Nothing(string style) =>
        AssertBoxes("0,0,20,0 0,0,50,40",
            $"<div style='display:flex;height:0'><div style='width:50px'><div id='a' style='width:20px;{style}'></div>"
            + "<div id='b' style='height:40px'></div></div></div>");

    /// <summary>
    /// Browsers do not lay an item out again for a <c>stretch</c> size alone, if it has its height already. Where the row
    /// gives it another, or it has a percentage in it as well, the size fills the item.
    /// </summary>
    [Theory]
    [InlineData("", "", "0,0,20,0")]
    [InlineData("height:100px", "", "0,0,20,100")]
    [InlineData("min-height:120px", "", "0,0,20,120")]
    [InlineData("", "<div style='height:0%'></div>", "0,0,20,100")]
    public void A_Stretch_Size_Fills_An_Item_That_Is_Laid_Out_Again(string row, string more, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:flex;{row}'><div style='width:200px'><div id='a' style='width:20px;height:stretch'></div>"
            + $"<div style='height:100px'></div>{more}</div></div>");

    /// <summary>
    /// One on a line does, too, unless there is a block beside the line: the anonymous block that the line is in then has no
    /// height for it.
    /// </summary>
    [Theory]
    [InlineData("<span><div id='a' style='display:inline-block;vertical-align:top;width:20px;height:stretch'></div></span>", "0,0,20,120")]
    [InlineData("<div id='a' style='display:inline-block;vertical-align:top;width:20px;height:stretch'></div><div style='height:10px'></div>", "0,0,20,0")]
    [InlineData("<span><div id='a' style='width:20px;min-height:stretch'></div></span>", "0,0,20,0")]
    public void A_Stretch_Size_On_A_Line_Fills_The_Item_Without_A_Block_Beside_It(string content, string expected) =>
        AssertBoxes(expected, $"<div style='display:flex;min-height:120px'><div style='width:200px'>{content}</div></div>");

    /// <summary>
    /// A logo with <c>height: 100%</c> in a bar with a height. The link around it is as wide as that makes the logo, and what
    /// follows is beside it. The logo was as large as its file, 200x100px, and what follows 200px from the left.
    /// </summary>
    [Theory]
    [InlineData("", "display:flex;height:60px", "", "0,0,120,60 0,0,120,60 120,0,16,60")]
    [InlineData("", "display:inline-flex;vertical-align:top;height:60px", "", "0,0,120,60 0,0,120,60 120,0,16,60")]
    [InlineData("", "float:left;display:flex;height:60px", "", "0,0,120,60 0,0,120,60 120,0,16,60")]
    [InlineData("", "display:flex;height:80px;max-height:60px", "", "0,0,120,60 0,0,120,60 120,0,16,60")]
    [InlineData("", "display:flex;height:70px;padding-top:10px;box-sizing:border-box", "", "0,10,120,60 0,10,120,60 120,10,16,60")]
    [InlineData("height:60px", "display:flex;height:100%", "", "0,0,120,60 0,0,120,60 120,0,16,60")]
    [InlineData("position:relative;height:60px", "display:flex;position:absolute;top:0;bottom:0", "", "0,0,120,60 0,0,120,60 120,0,16,60")]
    [InlineData(Column + "height:120px", "display:flex;flex-grow:1", "", "0,0,240,120 0,0,240,120 240,0,16,120")]
    [InlineData("", "display:flex;height:60px", "padding-top:10px;margin-bottom:10px", "0,0,80,50 0,10,80,40 80,0,16,60")]
    [InlineData("", "display:flex;height:60px", "padding-top:70px", "0,0,0,70 0,70,0,0 0,0,16,60")]
    public void A_Logo_Is_As_Tall_As_The_Bar_It_Is_In(string outer, string bar, string link, string expected) =>
        AssertBoxes(expected, Bar(outer, bar, link));

    /// <summary>
    /// Where the bar or the link has no definite height before both are laid out, the link is as wide as the logo is by
    /// itself. The logo is as tall as the link in the end, if the bar stretches that.
    /// </summary>
    [Theory]
    [InlineData("", "display:flex", "", "0,0,200,100 0,0,200,100 200,0,16,100")]
    [InlineData("", "display:flex;height:60px", "align-self:flex-start", "0,0,200,100 0,0,200,100 200,0,16,60")]
    [InlineData("", "display:flex;height:fit-content;min-height:60px", "", "0,0,200,100 0,0,200,100 200,0,16,100")]
    [InlineData("", "display:flex;flex-wrap:wrap;width:300px;height:60px", "", "0,0,200,100 0,0,200,100 200,0,16,100")]
    [InlineData("", "display:flex;height:100%;min-height:60px", "", "0,0,200,100 0,0,200,100 200,0,16,100")]
    [InlineData("", "display:flex;min-height:120px", "", "0,0,200,120 0,0,240,120 200,0,16,120")]
    [InlineData("float:left", "display:flex;height:100%;min-height:120px", "", "0,0,200,120 0,0,240,120 200,0,16,120")]
    [InlineData(Column + "min-height:120px", "display:flex;flex-grow:1", "", "0,0,200,120 0,0,240,120 200,0,16,120")]
    public void The_Link_Is_As_Wide_As_The_Logo_Is_By_Itself(string outer, string bar, string link, string expected) =>
        AssertBoxes(expected, Bar(outer, bar, link));

    /// <summary>So is one in a box in the link that has a percentage of the height itself.</summary>
    [Theory]
    [InlineData("height:100%", "height:100%", "0,0,120,60 0,0,120,60 120,0,16,60")]
    [InlineData("height:50%", "height:100%", "0,0,60,60 0,0,60,30 60,0,16,60")]
    [InlineData("height:50%;padding-top:10px;box-sizing:border-box", "max-height:100%", "0,0,40,60 0,10,40,20 40,0,16,60")]
    public void A_Logo_In_A_Box_In_The_Link_Goes_By_That(string box, string logo, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:flex;height:60px'><div id='link'><div style='{box}'>"
            + $"<img id='logo' src='200x100' style='display:block;{logo}'></img></div></div><div id='next'>ab</div></div>");

    private static string Bar(string outer, string bar, string link) =>
        $"<div style='{outer}'><div style='{bar}'><div id='link' style='{link}'>"
        + "<img id='logo' src='200x100' style='display:block;height:100%'></img></div><div id='next'>ab</div></div></div>";

    /// <summary>
    /// An item that is centred in a column is as wide as an image in it, which half the height of the item makes narrower. It
    /// was as wide as the image would be without that, and the image beside the middle.
    /// </summary>
    [Theory]
    [InlineData("height:50%", "", "50,0,100,100 50,0,100,50")]
    [InlineData("max-height:50%", "", "50,0,100,100 50,0,100,50")]
    [InlineData("height:50%", "flex-grow:1", "0,0,200,200 0,0,200,100")]
    [InlineData("height:50%", "max-width:60px", "70,0,60,100 70,0,100,50")]
    public void An_Item_Around_An_Image_Is_As_Wide_As_That(string image, string item, string expected) =>
        AssertBoxes(expected,
            $"<div style='{Column}align-items:center;height:200px'><div id='item' style='{item}'>"
            + $"<img id='image' src='200x100' style='display:block;{image}'></img></div></div>");

    /// <summary>
    /// The percentage of an image that is an item of a column itself is one of the column, though there is a block around the
    /// image, and the column flexes that. It was one of the block's height, too: half of half of the column.
    /// </summary>
    [Theory]
    [InlineData("height:300px", "height:50%", "0,0,200,150 0,150,200,20")]
    [InlineData("height:300px", "max-height:10%", "0,0,200,30 0,30,200,20")]
    [InlineData("height:300px", "min-height:50%", "0,0,200,150 0,150,200,20")]
    [InlineData("height:300px;align-items:flex-start", "height:50%", "0,0,300,150 0,150,0,20")]
    [InlineData("height:300px;align-items:center", "max-height:10%", "70,0,60,30 100,30,0,20")]
    [InlineData("height:300px;flex-wrap:wrap;align-content:flex-start", "height:50%", "0,0,300,150 0,150,300,20")]
    [InlineData("min-height:300px", "max-height:10%", "0,0,200,100 0,100,200,20")]
    public void An_Image_In_A_Column_Has_A_Percentage_Of_That(string column, string image, string expected) =>
        AssertBoxes(expected,
            $"<div style='{Column}{column}'><img id='image' src='100x50' style='display:block;{image}'></img>"
            + "<div id='next' style='height:20px'></div></div>");

    /// <summary>
    /// Only an image makes it so. An item with <c>contain: size</c> has no width by what is in it, before and after.
    /// </summary>
    [Fact]
    public void An_Item_With_Size_Containment_Keeps_Its_Width() =>
        AssertBoxes("0,0,0,0",
            $"<div style='{Column}height:60px'><div id='item' style='contain:size;align-self:flex-start'><div style='height:100%'>"
            + "<div style='width:150px'></div></div></div></div>");

    /// <summary>
    /// Of two cards in a row, the shorter one is as tall as the other, and so is what is as tall as the card in it. A link
    /// at its bottom was above it.
    /// </summary>
    [Fact]
    public void What_Is_In_A_Card_Goes_By_The_Tallest_One() =>
        AssertBoxes("0,0,90,140 0,120,90,20 0,0,4,140 100,0,90,140 100,120,90,20",
            "<div style='display:flex'>"
            + "<div id='card' style='position:relative;width:90px;margin-right:10px'>"
            + "<div id='link' style='position:absolute;bottom:0;left:0;right:0;height:20px'></div>"
            + "<div id='line' style='float:left;width:4px;height:100%'></div><div style='height:80px'></div></div>"
            + "<div id='tall' style='position:relative;width:90px'><div style='height:140px'></div>"
            + "<div id='other' style='position:absolute;bottom:0;left:0;right:0;height:20px'></div></div></div>");

    /// <summary>A positioned box in the card is placed by the height the row gives the card, whatever else is in it.</summary>
    [Theory]
    [InlineData("display:flex", "bottom:0;height:20px", "0,0,90,140 0,120,90,20")]
    [InlineData("display:flex", "top:50%;height:20px", "0,0,90,140 0,70,90,20")]
    [InlineData("display:flex", "top:0;bottom:0", "0,0,90,140 0,0,90,140")]
    [InlineData("display:flex;height:140px", "top:0;height:50%", "0,0,90,140 0,0,90,70")]
    [InlineData("display:flex;align-items:flex-start", "bottom:0;height:20px", "0,0,90,80 0,60,90,20")]
    public void A_Positioned_Box_In_A_Card_Goes_By_Its_Height(string row, string style, string expected) =>
        AssertBoxes(expected,
            $"<div style='{row}'><div id='card' style='position:relative;width:90px'>"
            + $"<div id='link' style='position:absolute;left:0;width:90px;{style}'></div><div style='height:80px'></div></div>"
            + "<div style='height:140px'></div></div>");

    /// <summary>
    /// The main part of a page between a header and a footer, with a side bar and a panel in it that are as tall as it is,
    /// and a bar at the bottom of the panel. They were as tall as their content.
    /// </summary>
    [Theory]
    [InlineData("height:300px")]
    [InlineData("min-height:300px")]
    public void Panels_Fill_The_Main_Part_Of_A_Page(string page) =>
        AssertBoxes("0,30,50,250 50,30,150,250 50,260,150,20 0,280,200,20",
            $"<div style='{Column}{page}'><div style='height:30px'></div><div style='flex-grow:1;display:flex'>"
            + "<div style='width:50px'><div id='side' style='height:100%'></div></div>"
            + $"<div style='flex-grow:1'><div id='panel' style='{Column}height:100%'><div style='flex-grow:1'></div>"
            + "<div id='bar' style='height:20px'></div></div></div></div><div id='footer' style='height:20px'></div></div>");

    /// <summary>Nothing is left waiting, and a second layout moves nothing, in random flex containers with percentages.</summary>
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
            var box = Styled(parent, Any(Column, Column, "display:flex;", "display:flex;flex-wrap:wrap;", "", "", "")
                + Any("height:100px;", "height:50%;", "height:100%;", "min-height:50%;", "max-height:50%;", "", "", "", "")
                + Any("flex-grow:1;", "flex-basis:50%;", "position:relative;top:10%;", "align-self:center;", "row-gap:10%;", "", "", ""));

            if (depth < 5 && random.Next(4) > 0)
                Fill(box, random, depth + 1);
            else
                Styled(box, Any("width:10px;height:10px", "width:10px;height:50%", "height:30px", "position:absolute;bottom:0;height:50%"));
        }
    }

    /// <summary>
    /// Nested flex containers, with a percentage in each of their items, take no more layouts than go with the square of how
    /// many there are. They would double with each, if what is in an item was laid out in full each time that the item is.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "")]
    [InlineData("display:flex;flex-wrap:wrap", "")]
    [InlineData("display:flex", "", "height:50%")]
    [InlineData("display:flex", Column)]
    [InlineData("display:flex", Column, "")]
    [InlineData("display:flex", Column, "height:50%")]
    [InlineData("display:flex", Column, "flex-basis:50%")]
    [InlineData("display:flex", "", Column + "min-height:200px")]
    [InlineData("display:flex", "", Column + "height:200px")]
    [InlineData("display:flex", "", "display:inline-block")]
    [InlineData("display:flex", "", "display:grid")]
    [InlineData("display:flex", "height:100%")]
    [InlineData(Column + "height:200px", "")]
    [InlineData(Column + "height:200px", Column)]
    [InlineData(Column + "min-height:200px", "display:flex;flex-grow:1", "")]
    public void Nests_With_Percentages_Do_Not_Double_The_Work_Per_Level(params string[] level)
    {
        long Cost(int depth)
        {
            var page = new LayoutTestPage("800px");
            var parent = page.Block;

            for (int i = 0; i < depth; i++)
            {
                foreach (string style in level)
                {
                    Styled(parent, "width:5px;height:50%");
                    parent = Styled(parent, style);
                }
            }

            Styled(parent, "width:10px;height:10px");
            return BoxesLaidOut(page);
        }

        long some = Cost(6), more = Cost(12);

        Assert.True(more <= 4.2 * some, $"{some} boxes laid out for 6 levels, and {more} for 12");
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

    private static void AssertBoxes(string expected, string markup)
    {
        var page = new LayoutTestPage("200px");
        MarkupBoxes.Add(page.Block, markup);

        // Broiler.HTML makes blocks of the inline boxes around a block.
        foreach (var inline in MarkupBoxes.InDocumentOrder(page.Block).Reverse().Where(box => box.Display == CssConstants.Inline))
        {
            if (inline.Boxes.Exists(box => box.Display == CssConstants.Block))
                (inline.Display, inline.IsBlockifiedInlineSplit) = (CssConstants.Block, true);
        }

        // And it puts a block around each block-level image that is not an item of a row.
        FlexGridItemBlockification.Generate(page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);

        var boxes = MarkupBoxes.InDocumentOrder(page.Block).Where(box => box.HtmlTag?.TryGetAttribute("id", null) is not null).ToArray();

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();

            Assert.Equal((markup, layout, expected), (markup, layout, string.Join(" ", boxes.Select(Place))));
            page.AssertNothingWaits($" after layout {layout} of {markup}");
        }
    }

    /// <summary>Where <paramref name="box"/> is, as <see cref="LayoutTestPage.Boxes"/> has it. An image on a line is where its word is.</summary>
    private static string Place(CssBox box) =>
        box is CssBoxImage { Display: CssConstants.Inline } && box.Words[0] is var word
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{word.Left:0.#},{word.Top:0.#},{word.Width:0.#},{word.Height:0.#}")
            : Boxes(box);
}
