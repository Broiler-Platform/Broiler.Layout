using System.Text.RegularExpressions;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The lines of a block with <c>white-space: pre-wrap</c> or <c>pre-line</c>. An image without room goes to the next one, as a word
/// does, and what comes first on one stays on it, also after a line feed that is kept (CSS Text 3 §5.1).
/// </summary>
/// <remarks>
/// <para>
/// The flow took an image for spaces, which stay on their line and hang at its end (§4.1.3). In a message, as chats show them with
/// <c>pre-wrap</c>, an emoji that is an image ran out of the message. And it took a line feed for something on the line it starts,
/// so that a long link after one was a line lower, below an empty one.
/// </para>
/// <para>
/// The blocks are 80px wide. Each number is how far the left of a word or an image is from theirs, lines apart by a bar, as in
/// Chromium 159 on the same markup in a font of the same metrics: a character is 8px wide, and a line 16px tall. <c>{48}</c> is an
/// image 48px wide that fills its line. Each page is laid out twice, to the same places.
/// </para>
/// </remarks>
public sealed class WrapWithKeptSpacesTests
{
    /// <summary>The images were beside what is before them in all of these but the last three, which are controls.</summary>
    [Theory]
    [InlineData("aaaaaa {48}", "0 | 0")]
    [InlineData("aaaaaa{48}", "0 | 0")]
    [InlineData("{48}{48}", "0 | 0")]
    [InlineData("{48} {48}", "0 | 0")]
    [InlineData("aaaaaa {48} bb", "0 | 0 56")]
    [InlineData("aa {100} bb", "0 | 0 | 0")] // Wider than the block.
    [InlineData("aaa bbbbb {20} cc {20}{20} dddd", "0 32 | 0 28 52 | 0 28")]
    [InlineData("aaaaaa <a style='padding-left:5px'>{48}</a>", "0 | 5")]
    [InlineData("אאאאאא {48}", "32 | 32", "direction:rtl")]
    [InlineData("אאאאאא {48} בב", "32 | 32 8", "direction:rtl")]
    [InlineData("אאא בבבבב {20} גג {20}{20} דדדד", "56 8 | 60 36 8 | 60 20", "direction:rtl")]
    [InlineData("אא {100} בב", "64 | -20 | 64", "direction:rtl")]
    [InlineData("aaaaaa {48} bb", "0 | 0 56", "overflow-wrap:break-word")]
    [InlineData("aa {100} bb", "0 | 0 | 0", "overflow-wrap:break-word")] // Breaks no image.
    [InlineData("aaa {48}", "0 32")] // Has room.
    [InlineData("aaaaaa\n{48}", "0 | 0")] // Is on the second line already.
    [InlineData("aaaaaa <b style='white-space:nowrap'>{48} bb</b>", "0 | 0 56")] // Went there with its text.
    public void An_Image_Without_Room_Goes_To_The_Next_Line(string content, string lefts, string style = "") =>
        AssertLeftsWithBoth(lefts, content, style);

    /// <summary>
    /// What is wider than the block stays on the line that the line feed starts, and overflows it. It was a line lower, below an
    /// empty one, but for the last four, which are controls. An empty line that two line feeds make stays, and no other comes
    /// with it.
    /// </summary>
    [Theory]
    [InlineData("ccccc\naaaaaaaaaaa", "0 | 0")]
    [InlineData("ccccc\naaaaaaaaaaa bb", "0 | 0 | 0")]
    [InlineData("ccccc\n<b>aaaaaaaaaaa</b>", "0 | 0")]
    [InlineData("ccccc\n<b style='white-space:normal'>{90}</b>", "0 | 0")]
    [InlineData("ccccc\n\naaaaaaaaaaa", "0 |  | 0")]
    [InlineData("\naaaaaaaaaaa", " | 0")]
    [InlineData("גגגגג\nאאאאאאאאאאא", "40 | -8", "direction:rtl")]
    [InlineData("ccccc\naaaaaaaaaaaaa bb", "0 | 0 | 0 32", "overflow-wrap:break-word")] // Breaks after ten characters.
    [InlineData("גגגגג\nאאאאאאאאאאאאא בב", "40 | 0 | 56 32", "overflow-wrap:break-word;direction:rtl")]
    [InlineData("ccccc\n{90}", "0 | 0")]
    [InlineData("ccccc\n<b style='white-space:nowrap'>aaaaaa aaaaa</b>", "0 | 0 56")]
    [InlineData("ccccc\n<b style='white-space:pre'>aaaaaa aaaaa</b>", "0 | 0 56")]
    [InlineData("גגגגג\n<b style='white-space:nowrap'>אאאאאא אאאאא</b>", "40 | 32 -16", "direction:rtl")]
    public void What_Comes_First_After_A_Line_Feed_Stays_On_Its_Line(string content, string lefts, string style = "") =>
        AssertLeftsWithBoth(lefts, content, style);

    /// <summary>
    /// A box as wide as its content needs at the least is as wide as the image, which counted on a line of its own there already.
    /// </summary>
    [Fact]
    public void An_Image_Stays_In_A_Box_That_Is_As_Wide_As_It() =>
        AssertLeftsWithBoth("0 | 0 | 0", "aaa {48} bb", "float:left;width:min-content", width: 48);

    private static void AssertLeftsWithBoth(string expected, string content, string style = "", double width = 80)
    {
        foreach (string whiteSpace in new[] { "pre-wrap", "pre-line" })
        {
            var page = new LayoutTestPage("80px");
            string markup = Regex.Replace(content, @"\{(\d+)\}", "<img src='$1x16' style='vertical-align:top'/>");
            var block = MarkupBoxes.Add(page.Block, $"<div style='white-space:{whiteSpace};{style}'>{markup}</div>");

            for (int layout = 0; layout < 2; layout++)
            {
                page.Layout();

                Assert.Equal(expected, string.Join(" | ", block.LineBoxes.Select(line => string.Join(' ', line.Words
                    .Where(word => !word.IsSpaces || word.IsImage).Select(word => Rounded(word.Left - block.ClientLeft))))));
                Assert.Equal(width, block.Size.Width, 1);
                Assert.Equal(16 * expected.Split('|').Length, block.Size.Height, 1);
            }
        }
    }
}
