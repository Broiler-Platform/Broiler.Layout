using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// Text that is loose in a flex or grid container is an item (CSS Flexbox §4, CSS Grid §6), and a <c>&lt;br&gt;</c> in it breaks
/// its lines, as in any other text.
/// </summary>
/// <remarks>
/// <para>
/// The <c>&lt;br&gt;</c> was an item, and the text before and after it two more: <c>Hello&lt;br&gt;World</c>, centred in a hero
/// section or a button, was "Hello World", side by side.
/// </para>
/// <para>
/// The places are how far each word is from the top left of the container, as Chromium 159 has it with the same markup in a font of
/// the same metrics: a character is 8px wide, and a line 16px tall. The containers are 200px wide. Each page is laid out twice, to
/// the same places.
/// </para>
/// </remarks>
public sealed class FlexLooseLineBreakTests
{
    [Theory]
    [InlineData("display:flex", "aa 0,0, bb 0,16")]
    [InlineData("display:flex;flex-direction:column", "aa 0,0, bb 0,16")]
    [InlineData("display:grid", "aa 0,0, bb 0,16")]
    [InlineData("display:inline-flex", "aa 0,0, bb 0,16")]
    [InlineData("display:flex;align-items:center;justify-content:center;height:80px", "aa 92,24, bb 92,40")]
    [InlineData("display:flex;flex-direction:column;align-items:center", "aa 92,0, bb 92,16")]
    [InlineData("display:grid;align-items:center;justify-items:center;height:80px", "aa 92,24, bb 92,40")]
    [InlineData("display:flex;justify-content:space-between", "aa 0,0, bb 0,16")]
    [InlineData("display:flex;flex-direction:row-reverse", "aa 184,0, bb 184,16")]
    public void The_Text_Around_It_Is_One_Item(string style, string words) => AssertWords(style, "aa<br>bb", words);

    /// <summary>At the start of an item it makes an empty line, also after another item that ends with text.</summary>
    [Theory]
    [InlineData("aa<br><br>bb", "aa 0,0, bb 0,32")]
    [InlineData("<b>aa</b>bb<br>cc<b>dd</b>", "aa 0,0, bb 16,0, cc 16,16, dd 32,0")]
    [InlineData("<b>aa</b><br>bb", "aa 0,0, bb 16,16")]
    [InlineData("aa<i style='position:absolute;top:99px'>x</i><br>bb", "aa 0,0, bb 16,16")]
    [InlineData("<b>aa</b><br><b>bb</b>", "aa 0,0, bb 16,0")]
    public void In_A_Row_It_Breaks_Only_The_Text_It_Is_In(string content, string words) => AssertWords("display:flex", content, words);

    /// <summary>
    /// Between two elements it is an item one line tall, which people space the items of a column with. Two are two lines of one item.
    /// </summary>
    [Theory]
    [InlineData("", "<b>aa</b><br><b>bb</b>", "aa 0,0, bb 0,32")]
    [InlineData("", "<b>aa</b><br><br><b>bb</b>", "aa 0,0, bb 0,48")]
    [InlineData("align-items:center", "<b>aa</b><br><b>bb</b>", "aa 92,0, bb 92,32")]
    [InlineData("align-items:center", "<b>aa</b><br><br><b>bb</b>", "aa 92,0, bb 92,48")]
    [InlineData("align-items:flex-start", "aa<br><br><b>bb</b>", "aa 0,0, bb 0,32")]
    [InlineData("row-gap:10px", "<b>aa</b><br><br><b>bb</b>", "aa 0,0, bb 0,68")]
    public void In_A_Column_It_Is_As_Tall_As_A_Line(string style, string content, string words) =>
        AssertWords("display:flex;flex-direction:column;" + style, content, words);

    /// <summary>What is not displayed leaves the text one item. It lost the space there, or its halves were two rows of a column.</summary>
    [Theory]
    [InlineData("display:flex", "aa <br style='display:none'/>bb", "aa 0,0, bb 24,0")]
    [InlineData("display:flex;flex-direction:column", "aa<i style='display:none'>x</i> bb", "aa 0,0, bb 24,0")]
    [InlineData("display:grid", "aa<wbr>bb", "aa 0,0, bb 16,0")]
    public void What_Is_No_Box_Does_Not_End_The_Text(string style, string content, string words) => AssertWords(style, content, words);

    private static void AssertWords(string style, string content, string words)
    {
        var page = new LayoutTestPage("200px");

        // As Broiler.HTML does, this puts nothing in anonymous blocks, and leaves that to the blockification of the items.
        var container = MarkupBoxes.Add(page.Block, $"<div style='display:inline-block'>{content}</div>");
        LayoutTestPage.Style(container, style);
        FlexGridItemBlockification.Generate(page.Root);

        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal(words, string.Join(", ", MarkupBoxes.WordsIn(container).Where(word => word is { IsSpaces: false, Text: not "x" }).Select(word =>
                $"{word.Text} {LayoutTestPage.Rounded(word.Left - container.ClientLeft)},{LayoutTestPage.Rounded(word.Top - container.ClientTop)}")));
        }
    }
}
