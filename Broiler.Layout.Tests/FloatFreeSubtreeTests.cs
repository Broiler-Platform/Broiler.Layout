using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Layout marks the subtrees that hold no float, for the searches for floats to pass over, and
/// finds the marks anew each time the page is laid out.
/// </summary>
public sealed class FloatFreeSubtreeTests
{
    private readonly LayoutTestPage _page = new("300px");

    /// <summary>Without a float in it, the whole page is marked.</summary>
    [Fact]
    public void A_Page_Without_Floats_Is_Marked()
    {
        Words(Box(Box(_page.Block)), "aa");
        _page.Layout();

        Assert.True(_page.Root.SubtreeIsFloatFree);
    }

    /// <summary>Not marked are a float and the boxes around it; those beside it are.</summary>
    [Fact]
    public void A_Float_And_The_Boxes_Around_It_Are_Not_Marked()
    {
        var before = Box(_page.Block);
        var around = Box(_page.Block);
        var floated = Float(around, CssConstants.Left, 100, 100);
        var after = Box(_page.Block);
        _page.Layout();

        Assert.All([_page.Root, _page.Block, around, floated], box => Assert.False(box.SubtreeIsFloatFree));
        Assert.All([before, after], box => Assert.True(box.SubtreeIsFloatFree));
    }

    /// <summary>
    /// A box floated after the page was laid out is found the next time: the text after it goes
    /// beside it, and back when it no longer floats.
    /// </summary>
    [Fact]
    public void A_Box_Floated_Between_Two_Layouts_Is_Found()
    {
        var box = Box(Box(_page.Block), b => { b.Width = "100px"; b.Height = "40px"; });
        var word = Words(Box(_page.Block), "aa").Words[0];

        _page.Layout();
        Assert.Equal((0d, 40d), (word.Left, word.Top));

        box.Float = CssConstants.Left;
        _page.Layout();
        Assert.Equal((100d, 0d), (word.Left, word.Top));

        box.Float = CssConstants.None;
        _page.Layout();
        Assert.Equal((0d, 40d), (word.Left, word.Top));
    }
}
