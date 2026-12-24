namespace Broiler.Layout.Tests;

/// <summary>
/// What comes first on a line stays on it (CSS Text 3 §5.1), and overflows it, where an indent or the padding, border or margin
/// that an inline box begins with leaves it no room. None of them is content for the line to break after.
/// </summary>
/// <remarks>
/// <para>
/// The flow broke the line before a box that did not fit wherever the box started past the start of the line. An inline-block lost
/// the indent or the padding before it, and text that does not wrap went to a second line, below an empty one.
/// </para>
/// <para>
/// The blocks are 80px wide, and a line is 20px tall. The numbers are how far the left of a box or a word is from that of its
/// block, and how tall the block is, as in Chromium 159 on the same markup in a font like the one here, with 8px characters. From
/// right to left, a line is the mirror image of one from left to right: the inline-block, 48px wide, starts 35px from the right,
/// and ends 3px past the left. <see cref="LineStartBesideFloatTests"/> has more about floats.
/// </para>
/// </remarks>
public sealed class LineStartAfterIndentTests
{
    private const string InlineBlock = "<i style='display:inline-block;width:48px;height:10px'/>";
    private const string Float = "<s style='display:block;float:left;width:40px;height:30px'/>";
    private const string RightFloat = "<s style='display:block;float:right;width:40px;height:30px'/>";

    /// <summary>
    /// It was at the edge that the line starts from in all of these, 0 or 32px from the left. Beside the float the line goes below
    /// it (CSS 2.1 §9.5), 30px down.
    /// </summary>
    [Theory]
    [InlineData("text-indent:35px", InlineBlock, 35, 20)]
    [InlineData("", "<b style='padding-left:35px'>" + InlineBlock + "</b>", 35, 20)]
    [InlineData("", "<b style='margin-left:35px'>" + InlineBlock + "</b>", 35, 20)]
    [InlineData("", "<b style='border-left-width:35px;border-left-style:solid'>" + InlineBlock + "</b>", 35, 20)]
    [InlineData("", "<b style='padding-left:35px'/>" + InlineBlock, 35, 20)]
    [InlineData("text-indent:20px", "<b style='padding-left:15px'> " + InlineBlock + "</b>", 35, 20)]
    [InlineData("text-indent:35px", InlineBlock + " aa", 35, 40)] // The text is on the second line.
    [InlineData("", "aaaaaa <b style='padding-left:35px'>" + InlineBlock + "</b>", 35, 40)] // It is on the second line itself.
    [InlineData("text-indent:35px", Float + InlineBlock, 35, 50)]
    [InlineData("", Float + "<b style='padding-left:35px'>" + InlineBlock + "</b>", 35, 50)]
    [InlineData("direction:rtl;text-indent:35px", InlineBlock, -3, 20)]
    [InlineData("direction:rtl", "<b style='padding-right:35px'>" + InlineBlock + "</b>", -3, 20)]
    [InlineData("direction:rtl", "<b style='margin-right:35px'>" + InlineBlock + "</b>", -3, 20)]
    [InlineData("direction:rtl", "<b style='border-right-width:35px;border-right-style:solid'>" + InlineBlock + "</b>", -3, 20)]
    [InlineData("direction:rtl", "<b style='padding-right:35px'/>" + InlineBlock, -3, 20)]
    [InlineData("direction:rtl;text-indent:20px", "<b style='padding-right:15px'> " + InlineBlock + "</b>", -3, 20)]
    [InlineData("direction:rtl;text-indent:35px", InlineBlock + " אא", -3, 40)]
    [InlineData("direction:rtl", "אאאאאא <b style='padding-right:35px'>" + InlineBlock + "</b>", -3, 40)]
    [InlineData("direction:rtl;text-indent:35px", RightFloat + InlineBlock, -3, 50)]
    [InlineData("direction:rtl", RightFloat + "<b style='padding-right:35px'>" + InlineBlock + "</b>", -3, 50)]
    [InlineData("direction:rtl", "<b style='padding-left:35px'>" + InlineBlock + "</b>", 32, 20)] // It belongs there: the padding follows.
    public void An_Inline_Block_Stays_Where_It_Starts(string style, string content, double left, double height)
    {
        var block = new InlineTestBlock(content, style, width: 80);

        Assert.Equal(left, block.Element("i").Location.X - block.Block.ClientLeft, 1);
        Assert.Equal(height, block.Block.Size.Height, 1);
    }

    /// <summary>
    /// The two words were at the edge that the line starts from, on the second line or below the float. A single word was right
    /// already.
    /// </summary>
    [Theory]
    [InlineData("text-indent:35px", "<b style='white-space:nowrap'>aaa bbb</b>", "35 67", 20)]
    [InlineData("", "<u style='padding-left:35px'><b style='white-space:nowrap'>aaa bbb</b></u>", "35 67", 20)]
    [InlineData("text-indent:35px", "<b style='white-space:nowrap'>aaa bbb</b> cc", "35 67 | 0", 40)]
    [InlineData("text-indent:35px", Float + "<b style='white-space:nowrap'>aaa bbb</b>", "35 67", 50)]
    [InlineData("text-indent:35px", "aaaaaaa", "35", 20)]
    [InlineData("direction:rtl;text-indent:35px", "<b style='white-space:nowrap'>אאא בבב</b>", "21 -11", 20)]
    [InlineData("direction:rtl", "<u style='padding-right:35px'><b style='white-space:nowrap'>אאא בבב</b></u>", "21 -11", 20)]
    [InlineData("direction:rtl;text-indent:35px", "<b style='white-space:nowrap'>אאא בבב</b> גג", "21 -11 | 64", 40)]
    [InlineData("direction:rtl;text-indent:35px", RightFloat + "<b style='white-space:nowrap'>אאא בבב</b>", "21 -11", 50)]
    [InlineData("direction:rtl;text-indent:35px", "אאאאאאא", "-11", 20)]
    public void So_Does_Text(string style, string content, string words, double height)
    {
        var block = new InlineTestBlock(content, style, width: 80);

        block.AssertLefts(words);
        Assert.Equal(height, block.Block.Size.Height, 1);
    }

    /// <summary>
    /// What comes after something is not first, though a negative indent or margin, or an inline-block that takes no room, has it
    /// begin where the line does or before. It goes to the next line, as an inline-block does
    /// (<see cref="InlineBlockRoomTests"/>). It stayed on its line and overflowed it. The last two have room there.
    /// </summary>
    [Theory]
    [InlineData("text-indent:-50px", "aaa <b style='white-space:nowrap'>bbbb cccc dddd</b>", "-50 | 0 40 80", 40)]
    [InlineData("text-indent:-50px", "aaa <b style='white-space:pre'>bbbb cccc dddd</b>", "-50 | 0 40 80", 40)]
    [InlineData("", "<u style='margin-left:-50px'>aaa</u> <b style='white-space:nowrap'>bbbb cccc dddd</b>", "-50 | 0 40 80", 40)]
    [InlineData("", "<u style='margin-right:-32px'>aaa</u> <b style='white-space:nowrap'>bbbb cccc dddd</b>", "0 | 0 40 80", 40)]
    [InlineData("", "<i style='display:inline-block;height:10px'/><b style='white-space:nowrap'>bbbb cccc dddd</b>", " | 0 40 80", 40)]
    [InlineData("direction:rtl;text-indent:-50px", "אאא <b style='white-space:nowrap'>בבבב גגגג דדדד</b>", "106 | 48 8 -32", 40)]
    [InlineData("direction:rtl", "<u style='margin-right:-50px'>אאא</u> <b style='white-space:nowrap'>בבבב גגגג דדדד</b>", "106 | 48 8 -32", 40)]
    [InlineData("direction:rtl", "<u style='margin-left:-32px'>אאא</u> <b style='white-space:nowrap'>בבבב גגגג דדדד</b>", "56 | 48 8 -32", 40)]
    [InlineData("text-indent:-50px", "aaa <b style='white-space:nowrap'>bbbb cccc</b>", "-50 -18 22", 20)]
    [InlineData("direction:rtl;text-indent:-50px", "אאא <b style='white-space:nowrap'>בבבב גגגג</b>", "106 66 26", 20)]
    public void Text_After_Something_Before_The_Start_Goes_To_The_Next_Line(string style, string content, string words, double height)
    {
        var block = new InlineTestBlock(content, style, width: 80);

        block.AssertLefts(words);
        Assert.Equal(height, block.Block.Size.Height, 1);
    }

    /// <summary>
    /// The flow places the items of these containers as it does inline-blocks. The indent moves none of them, but what comes
    /// first in them, which was at the edge as well.
    /// </summary>
    [Theory]
    [InlineData("flex", 35)]
    [InlineData("flex;flex-direction:column", 35)]
    [InlineData("grid", 35)]
    [InlineData("flex;direction:rtl", -3)]
    [InlineData("flex;flex-direction:column;direction:rtl", -3)]
    [InlineData("grid;direction:rtl", -3)]
    public void So_Does_What_Comes_First_In_An_Item(string display, double left)
    {
        var block = new InlineTestBlock(
            $"<u style='display:block;width:80px'>{InlineBlock}</u>", $"text-indent:35px;display:{display}", width: 80);

        Assert.Equal(0, block.Element("u").Location.X - block.Block.ClientLeft, 1);
        Assert.Equal(left, block.Element("i").Location.X - block.Block.ClientLeft, 1);
        Assert.Equal(20, block.Block.Size.Height, 1);
    }
}
