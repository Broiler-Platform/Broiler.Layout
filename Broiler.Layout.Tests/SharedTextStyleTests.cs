using Broiler.Layout.IR;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// In the fragment tree, the words of a box share one snapshot of its style, and those of another
/// box have that box's.
/// </summary>
/// <remarks>The words here are in a block 60px wide, which holds one of four letters to a line.</remarks>
public sealed class SharedTextStyleTests
{
    private readonly LayoutTestPage _page = new("60px");

    [Fact]
    public void Words_Of_A_Box_Share_A_Style_From_Line_To_Line()
    {
        Words(_page.Block, "aaaa bbbb cccc");

        var styles = StylesOfWords();

        Assert.Equal(3, styles.Count);
        Assert.All(styles, style => Assert.Same(styles[0], style));
    }

    /// <summary>
    /// A bold word on the second line, between two that are not: each has the style of its own box,
    /// the word after the bold one too.
    /// </summary>
    [Fact]
    public void Words_Of_Each_Box_Have_Its_Style()
    {
        Words(_page.Block, "aaaa b ");
        Words(_page.Block, "c").FontWeight = "bold";
        Words(_page.Block, " d");

        Assert.Equal(["normal", "normal", "bold", "normal"], StylesOfWords().Select(style => style.FontWeight));
    }

    /// <summary>A tree built after a style has changed has the new one.</summary>
    [Fact]
    public void The_Next_Tree_Has_Styles_Of_Its_Own()
    {
        var words = Words(_page.Block, "aaaa");
        Assert.Equal("normal", Assert.Single(StylesOfWords()).FontWeight);

        words.FontWeight = "bold";
        Assert.Equal("bold", Assert.Single(StylesOfWords()).FontWeight);
    }

    /// <summary>Lays the page out, and gives the style of each word in its fragment tree in turn.</summary>
    private List<ComputedStyle> StylesOfWords()
    {
        _page.Layout();
        return [.. Inlines(FragmentTreeBuilder.Build(_page.Root)).Where(inline => !string.IsNullOrWhiteSpace(inline.Text)).Select(inline => inline.Style)];
    }

    private static IEnumerable<InlineFragment> Inlines(Fragment fragment) =>
        (fragment.Lines ?? []).SelectMany(line => line.Inlines).Concat(fragment.Children.SelectMany(Inlines));
}
