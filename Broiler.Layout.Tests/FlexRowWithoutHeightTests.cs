using static Broiler.Layout.Tests.LayoutTestPage;
using static Broiler.Layout.Tests.MarkupBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// A flex row without any height, by <c>height: 0</c> or <c>max-height: 0</c>, stretches its items to that, too (CSS Flexbox
/// §9.4), and what is in them overflows them. The same goes for an item whose margins take up the line.
/// </summary>
/// <remarks>
/// <para>
/// Such an item was as tall as its content, or, if it was a flex container, as tall as the row was without its
/// <c>max-height</c>, or as another item.
/// </para>
/// <para>
/// All numbers are Chromium 159's. Serialized, because the cost test takes <c>LayoutWorkTrace</c>'s process-wide latch.
/// </para>
/// </remarks>
[Collection(nameof(FlexItemPercentageTests))]
public sealed class FlexRowWithoutHeightTests
{
    [Theory]
    [InlineData("height:0", "", "0,0,20,0 0,0,20,10")]
    [InlineData("max-height:0", "", "0,0,20,0 0,0,20,10")]
    [InlineData("height:30px;max-height:0", "", "0,0,20,0 0,0,20,10")]
    [InlineData("height:0", "padding-top:4px", "0,0,20,4 0,4,20,10")]
    [InlineData("height:0", "min-height:6px", "0,0,20,6 0,0,20,10")]
    [InlineData("height:20px", "margin-top:20px", "0,20,20,0 0,20,20,10")]
    [InlineData("height:20px", "margin-top:15px;margin-bottom:10px", "0,15,20,0 0,15,20,10")]
    [InlineData("height:0;align-items:flex-start", "", "0,0,20,10 0,0,20,10")]
    [InlineData("height:0;flex-wrap:wrap", "", "0,0,20,40 0,0,20,10")]
    public void Its_Items_Have_None_Either(string row, string item, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:flex;{row}'><div id='item' style='width:20px;{item}'><div id='a' style='height:10px'></div></div>"
            + "<div style='width:20px;height:40px'></div></div>");

    /// <summary>
    /// A flex container among the items flexes and aligns its own in that: one that grows is 0px tall, and one that is aligned
    /// to the end is 10px above the row. It goes by the <c>min-height</c> and <c>max-height</c> of the row otherwise.
    /// </summary>
    [Theory]
    [InlineData("height:0", "0,0,20,0 0,0,5,0", "0,0,20,0 0,-10,5,10")]
    [InlineData("height:30px;max-height:0", "0,0,20,0 0,0,5,0", "0,0,20,0 0,-10,5,10")]
    [InlineData("height:0;min-height:30px", "0,0,20,30 0,0,5,30", "0,0,20,30 0,20,5,10")]
    [InlineData("height:50px;max-height:20px", "0,0,20,20 0,0,5,20", "0,0,20,20 0,10,5,10")]
    public void A_Flex_Container_In_It_Has_None_To_Share(string row, string growing, string atTheEnd)
    {
        string Page(string container, string box) =>
            $"<div style='display:flex;{row}'><div id='c' style='display:flex;width:20px;{container}'>"
            + $"<div id='a' style='width:5px;{box}'></div></div><div style='width:20px;height:40px'></div></div>";

        AssertBoxes(growing, Page("flex-direction:column", "flex-grow:1"));
        AssertBoxes(atTheEnd, Page("align-items:flex-end", "height:10px"));
    }

    /// <summary>Nor has a row any that has a percentage of none.</summary>
    [Fact]
    public void A_Percentage_Of_None_Is_None() =>
        AssertBoxes("0,0,200,0 0,0,20,0 0,0,20,10",
            "<div style='height:0'><div id='row' style='display:flex;height:50%'><div id='item' style='width:20px'>"
            + "<div id='a' style='height:10px'></div></div></div></div>");

    /// <summary>What is positioned at the bottom of such an item is above it, and not at the bottom of its content.</summary>
    [Fact]
    public void Its_Bottom_Is_At_Its_Top() =>
        AssertBoxes("0,0,20,0 0,-5,5,5",
            "<div style='display:flex;height:0'><div id='item' style='position:relative;width:20px'><div style='height:10px'></div>"
            + "<div id='a' style='position:absolute;bottom:0;width:5px;height:5px'></div></div></div>");

    /// <summary>
    /// The line of a row is as tall as its <c>max-height</c> lets it be from the start, and a row in it is laid out at that
    /// once. It was laid out at the <c>height</c> first, and nested ones took twice as many layouts with every level.
    /// </summary>
    [Fact]
    public void Nested_Rows_With_A_Smaller_Maximum_Do_Not_Double_The_Work_Per_Level()
    {
        static long Cost(int depth)
        {
            var page = new LayoutTestPage("800px");
            var parent = page.Block;

            for (int i = 0; i < depth; i++)
                parent = Styled(Styled(parent, "display:flex;height:800px;max-height:400px"), "display:flex");

            Styled(parent, "width:10px;height:10px");
            return FlexItemPercentageTests.BoxesLaidOut(page);
        }

        long some = Cost(6), more = Cost(12);

        Assert.True(more <= 2.2 * some, $"{some} boxes laid out for 6 levels, and {more} for 12");
    }
}
