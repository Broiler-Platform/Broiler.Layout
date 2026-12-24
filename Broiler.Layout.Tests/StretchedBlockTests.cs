using static Broiler.Layout.Tests.LayoutTestPage;
using static Broiler.Layout.Tests.MarkupBoxes;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>align-content</c> moves what is in a block (CSS Box Alignment §5.4) in the height that a flex row stretches the block to
/// as well. It did so only in a block with a <c>height</c> of its own.
/// </summary>
/// <remarks>
/// All numbers are Chromium 159's. Serialized, because the cost test takes <c>LayoutWorkTrace</c>'s process-wide latch.
/// </remarks>
[Collection(nameof(FlexItemPercentageTests))]
public sealed class StretchedBlockTests
{
    [Theory]
    [InlineData("center", "0,0,50,120 0,40,50,20 0,60,50,20")]
    [InlineData("end", "0,0,50,120 0,80,50,20 0,100,50,20")]
    [InlineData("start", "0,0,50,120 0,0,50,20 0,20,50,20")]
    [InlineData("center;align-self:flex-start", "0,0,50,40 0,0,50,20 0,20,50,20")]
    [InlineData("center;padding-top:20px", "0,0,50,120 0,50,50,20 0,70,50,20")]
    [InlineData("center;max-height:80px", "0,0,50,80 0,20,50,20 0,40,50,20")]
    public void Align_Content_Moves_What_Is_In_It(string alignment, string expected)
    {
        string item = $"<div id='item' style='width:50px;align-content:{alignment}'><div id='a' style='height:20px'></div>"
            + "<div id='b' style='height:20px'></div></div>";

        AssertBoxes(expected, $"<div style='display:flex'>{item}<div style='height:120px'></div></div>");
        AssertBoxes(expected, $"<div style='display:flex;height:120px'>{item}</div>");
        AssertBoxes(expected, $"<div style='display:flex'><div style='display:flex'>{item}</div><div style='height:120px'></div></div>");
    }

    /// <summary>
    /// What goes by the height of a block only if that changes stays as it was, where the block is as tall as its row already
    /// and is laid out again for a flex container in it: <c>height: stretch</c>, and a percentage in a block with a ratio.
    /// That refers to the 10px by the ratio, and not to the 30px that the block is tall by its content.
    /// </summary>
    [Theory]
    [InlineData("", "height:stretch", "<div style='flex-basis:20px'></div>", "0,0,20,30 0,0,20,20 0,20,20,10")]
    [InlineData("aspect-ratio:2/1", "max-height:100%", "<div style='height:30px'></div>", "0,0,20,20 0,0,20,10 0,10,20,10")]
    public void A_Block_That_Is_As_Tall_Keeps_What_Is_In_It(string item, string column, string content, string expected) =>
        AssertBoxes(expected,
            $"<div style='display:flex'><div id='item' style='width:20px;{item}'><div id='a' style='display:flex;flex-direction:column;{column}'>"
            + $"{content}</div><div id='b' style='height:10px'></div></div></div>");

    /// <summary>
    /// Nested rows and blocks take no more layouts than go with the square of how many there are, with something in each row
    /// that is taller than the block. They doubled with each, where what is in the block goes by its height only if that
    /// changes: it was laid out in full both times that the block was.
    /// </summary>
    [Theory]
    [InlineData("align-content:center", "width:5px;height:10px")]
    [InlineData("", "width:5px;height:stretch")]
    [InlineData("column-count:1", "width:5px;height:50%")]
    [InlineData("aspect-ratio:1/1", "width:5px;height:50%")]
    public void Nests_Do_Not_Double_The_Work_Per_Level(string block, string first)
    {
        long Cost(int depth)
        {
            var page = new LayoutTestPage("800px");
            var parent = page.Block;

            for (int i = 0; i < depth; i++)
            {
                var row = Styled(parent, "display:flex");
                Styled(row, $"width:5px;height:{100 + 30 * (depth - i)}px");
                parent = Styled(row, block);
                Styled(parent, first);
            }

            Styled(parent, "width:10px;height:10px");
            return FlexItemPercentageTests.BoxesLaidOut(page);
        }

        long some = Cost(6), more = Cost(12);

        Assert.True(more <= 4.2 * some, $"{some} boxes laid out for 6 levels, and {more} for 12");
    }
}
