using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A keyword in an <c>@keyframes</c> rule is the same in any case, as it is elsewhere (CSS Values 4 §4.1).
/// </summary>
/// <remarks>
/// <para>
/// The style engine gives a box its keywords in lower case. It does not see these declarations, which layout takes from the
/// sheet by itself, and it had them as they are written. An element that is <c>display: BLOCK</c> in an animation was not
/// drawn, and <c>position: ABSOLUTE</c> left it where it was.
/// </para>
/// <para>The expected values are those of Chromium 159 at the end of the animation.</para>
/// </remarks>
public sealed class KeyframeKeywordTests
{
    /// <summary>Gives <paramref name="box"/> what an animation with the <paramref name="declarations"/> leaves behind.</summary>
    private static void Animate(CssBox box, string declarations)
    {
        box.AnimationName = "Fade";
        box.AnimationDuration = "9s";
        box.AnimationFillMode = "forwards";
        CssAnimationResolver.ResolveAnimations(box, new CssParser().ParseStyleSheet(
            $"@keyframes Fade {{ from {{ {declarations} }} to {{ {declarations} }} }}"));
    }

    [Theory]
    [InlineData("display", "BLOCK", "block")]
    [InlineData("display", "Inline-Block", "inline-block")]
    [InlineData("float", "RIGHT", "right")]
    [InlineData("position", "ABSOLUTE", "absolute")]
    [InlineData("text-align", "CENTER", "center")]
    [InlineData("visibility", "HIDDEN", "hidden")]
    [InlineData("vertical-align", "TOP", "top")]
    [InlineData("border-top-style", "DOTTED", "dotted")]
    [InlineData("flex-direction", "Column", "column")]
    [InlineData("box-sizing", "BORDER-BOX", "border-box")]
    [InlineData("width", "MIN-CONTENT", "min-content")]
    // What a page names itself has the case that it is written in, and so has a string.
    [InlineData("list-style-type", "Foo", "Foo")]
    [InlineData("font-family", "Arial, SERIF", "Arial, serif")]
    [InlineData("content", "\"BLOCK\"", "\"BLOCK\"")]
    [InlineData("--Main", "BLOCK", "BLOCK")]
    public void A_Keyword_Is_The_Same_In_Any_Case(string property, string value, string expected)
    {
        var box = new LayoutTestPage("200px").Block;

        Animate(box, $"{property}: {value}");

        Assert.Equal(expected, property.StartsWith("--", StringComparison.Ordinal)
            ? box.CustomProperties[property]
            : CssUtils.GetPropertyValue(box, property));
    }

    /// <summary>What comes of it on the page: where a box of 40×10px is in a block that is 200px wide, after one of 20px.</summary>
    [Theory]
    [InlineData("position: absolute; left: 50px; top: 5px", "50,5,40,10")]
    [InlineData("position: ABSOLUTE; left: 50px; top: 5px", "50,5,40,10")]
    [InlineData("float: right", "160,20,40,10")]
    [InlineData("float: RIGHT", "160,20,40,10")]
    [InlineData("margin-left: auto; margin-right: AUTO", "80,20,40,10")]
    public void It_Is_Laid_Out_The_Same(string declarations, string expected)
    {
        var page = new LayoutTestPage("200px");
        page.Block.Position = "relative";
        LayoutTestPage.Styled(page.Block, "height:20px");
        var box = LayoutTestPage.Styled(page.Block, "width:40px;height:10px");

        Animate(box, declarations);
        page.Layout();

        Assert.Equal(expected, LayoutTestPage.Boxes(box));
    }
}
