using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// An inline table has the width of the block its line is in for its room, less its own margins (CSS 2.1 §10.1, §10.3.5), as
/// an inline-block has, and its percentages are of that width.
/// </summary>
/// <remarks>
/// <para>
/// It had the width of what it was directly in. An inline element has none while its line is laid out, so a table in one was as
/// narrow as it could be: around "aaaa bbbb cccc dddd", 32px wide and four lines tall in a block of any width. And the margins
/// came on top: with 20px on either side, the table reached 40px past the edge of a block that its text filled.
/// </para>
/// <para>
/// Every place and size here is the one Chromium 159 gives the same markup in a font of the same metrics: a character is 8px
/// wide and a line 16px tall. They are written as in <c>40,16 152x16</c>: how far the table is from the left and the top of
/// the block's content, and how wide and tall it is.
/// </para>
/// </remarks>
public sealed class InlineTableRoomTests
{
    [Theory]
    [InlineData("width:180px", "<u>{0}</u>", "", "0,0 152x16")]
    [InlineData("width:180px", "<u>word {0}</u>", "", "0,16 152x16")]
    [InlineData("width:180px", "<u style='padding:0 10px'>{0}</u>", "", "10,0 152x16")]
    [InlineData("width:120px", "<u><u>{0}</u></u>", "", "0,0 120x32")]
    [InlineData("width:300px", "<u style='display:inline-block;width:120px;vertical-align:top'><u>{0}</u></u>", "", "0,0 120x32")]
    public void In_An_Inline_Element_It_Has_The_Room_Of_The_Block(string style, string around, string tableStyle, string expected) =>
        AssertPlace(expected, style, around, tableStyle);

    [Theory]
    [InlineData("width:180px", "{0}", "margin:0 20px", "20,0 140x32")]
    [InlineData("width:180px", "word {0}", "margin:0 20px", "20,16 140x32")]
    [InlineData("width:180px", "<u>{0}</u>", "margin-right:40px", "0,0 140x32")]
    public void Its_Margins_Come_Off_The_Room(string style, string around, string tableStyle, string expected) =>
        AssertPlace(expected, style, around, tableStyle);

    [Theory]
    [InlineData("width:180px", "<u>word {0}</u>", "width:100%", "0,16 180x16")]
    [InlineData("width:360px", "<u>word {0}</u>", "width:50%", "40,0 180x16")]
    [InlineData("width:240px", "<u>word {0}</u>", "max-width:50%", "40,0 120x32")]
    public void Its_Percentages_Are_Of_The_Block(string style, string around, string tableStyle, string expected) =>
        AssertPlace(expected, style, around, tableStyle);

    /// <summary>Controls, which were right before, too: a table right in the block, and one that is a block of its own.</summary>
    [Theory]
    [InlineData("width:180px", "{0}", "", "0,0 152x16")]
    [InlineData("width:120px", "{0}", "", "0,0 120x32")]
    [InlineData("width:180px", "word {0}", "width:100%", "0,16 180x16")]
    [InlineData("width:120px", "{0}", "display:table", "0,0 120x32")]
    public void Control_A_Table_In_The_Block_Itself(string style, string around, string tableStyle, string expected) =>
        AssertPlace(expected, style, around, tableStyle);

    private static void AssertPlace(string expected, string style, string around, string tableStyle)
    {
        var page = new LayoutTestPage("600px");
        string table = $"<b style='display:inline-table;{tableStyle}'><div>aaaa bbbb cccc dddd</div></b>";
        var block = MarkupBoxes.Add(page.Block, $"<div style='{style}'>{string.Format(around, table)}</div>");
        page.Layout();

        var box = MarkupBoxes.Find(block, "b");
        Assert.Equal(expected, $"{LayoutTestPage.Rounded(box.Location.X - block.ClientLeft)},{LayoutTestPage.Rounded(box.Location.Y - block.ClientTop)} "
            + $"{LayoutTestPage.Rounded(box.Size.Width)}x{LayoutTestPage.Rounded(box.Size.Height)}");
    }
}
