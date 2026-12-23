using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS2.1 §9.5.2: a box with <c>clear</c> starts below the bottom outer edge of the floats before it, wherever their
/// layout has that.
/// </summary>
/// <remarks>
/// <para>
/// For a float with a <c>height</c> it was that with the float's padding and borders added, and not the height the float
/// has: under <c>border-box</c>, those counted twice, and a <c>max-height</c> did not count.
/// </para>
/// <para>
/// All places are measured in Chromium 159.
/// </para>
/// </remarks>
public sealed class ClearanceFloatHeightTests
{
    /// <summary>What clears a float around a 40px tall box starts where the float ends, with its bottom margin.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 40)]
    [InlineData("height:10px", 10)]
    [InlineData("height:50px;border:3px solid;padding:4px", 64)]
    [InlineData("height:50px;border:3px solid;padding:4px;box-sizing:border-box", 50)]
    [InlineData("height:5px;border:3px solid;padding:4px;box-sizing:border-box", 14)]
    [InlineData("height:50px;margin-bottom:9px", 59)]
    [InlineData("height:50px;margin-bottom:-6px", 44)]
    [InlineData("height:50px;max-height:30px", 30)]
    [InlineData("height:10px;min-height:20px", 20)]
    [InlineData("height:fit-content", 40)]
    [InlineData("height:50%", 100)]
    public void A_Cleared_Box_Starts_Where_The_Float_Ends(string style, int bottom)
    {
        foreach (string clear in (string[])["clear:both", "clear:left", "float:left;clear:left"])
        {
            var page = new LayoutTestPage("800px");
            var block = Styled(page.Block, "height:200px");
            Item("float:left;width:50px;" + style, Item("width:30px;height:40px"))(block);
            var cleared = Styled(block, "width:10px;height:3px;" + clear);

            for (int pass = 0; pass < 2; pass++)
            {
                page.Layout();
                Assert.Equal($"{clear}: {bottom}", $"{clear}: {Rounded(cleared.Location.Y)}");
            }
        }
    }
}
