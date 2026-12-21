using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A line holds each word put on it once, and a word knows the line it was last put on.
/// </summary>
public sealed class LineWordsTests
{
    private readonly LayoutTestPage _page = new("60px");

    [Fact]
    public void A_Word_Put_On_A_Line_Twice_Is_On_It_Once()
    {
        var words = Words(_page.Block, "aa bb").Words;
        var line = new CssLineBox(_page.Block);

        foreach (var word in words.Concat(words))
            line.ReportExistanceOf(word);

        Assert.Equal(words, line.Words);
    }

    /// <summary>
    /// Three words of four letters, a line each, laid out twice: the second time the words go on new
    /// lines, though each is on one from the first.
    /// </summary>
    [Fact]
    public void Words_Go_On_The_New_Lines_When_Laid_Out_Again()
    {
        var words = Words(_page.Block, "aaaa bbbb cccc").Words;

        for (int pass = 1; pass <= 2; pass++)
        {
            _page.Layout();

            Assert.Equal(words.Select(word => new[] { word }), _page.Block.LineBoxes.Select(line => line.Words.ToArray()));
            Assert.Equal(words.Select(word => word.Line), _page.Block.LineBoxes);
        }
    }
}
