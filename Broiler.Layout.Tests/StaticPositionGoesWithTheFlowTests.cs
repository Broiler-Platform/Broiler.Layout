using Broiler.CSS;

namespace Broiler.Layout.Tests;

/// <summary>
/// A positioned box with neither <c>top</c> nor <c>bottom</c> is where it would be in the flow (CSS 2.1 §10.6.4), a fixed one,
/// too: below the margins before it, and wherever the blocks around it get to once they are laid out. One with them stays.
/// </summary>
/// <remarks>
/// In the contents <c>*</c> is the positioned box, which is 8px wide and 16px tall. Every place is the one Chromium 159 gives the
/// same markup in a font of the same metrics, from the left and the top of the outer <c>div</c>: a character is 8px wide and a
/// line 16px tall. Every page is laid out twice, and comes out the same.
/// </remarks>
public sealed class StaticPositionGoesWithTheFlowTests
{
    /// <summary>
    /// The margins of a positioned box collapse with no others (§8.3.1): it is below those before it by the whole of its own. The
    /// larger of them counted, and the box in the first row was 21px down.
    /// </summary>
    [Theory]
    [InlineData("<div style='margin-bottom:5px'>aaaa</div>", "margin-top:4px", "0,25")]
    [InlineData("<div style='margin-bottom:5px'>aaaa</div>", "margin-top:9px;margin-left:7px", "7,30")]
    [InlineData("<div style='margin-bottom:5px'>aaaa</div>", "margin-top:-2px", "0,19")]
    [InlineData("<div style='margin-bottom:-5px'>aaaa</div>", "margin-top:9px", "0,20")]
    [InlineData("aaaa<div style='margin-top:8px'></div>", "margin-top:5px", "0,29")]
    [InlineData("<div>aaaa</div>", "margin-top:5px", "0,21")]
    public void Its_Margins_Collapse_With_No_Others(string before, string margins, string place) =>
        Assert.Equal(place, Lay($"<div style='width:200px'>{before}*</div>", margins));

    /// <summary>
    /// The content of a fieldset starts below the legend, or below the border where that is thicker, and the box is there with it.
    /// The content is moved up to there, and the box stayed: it was 1px too low in the first row, and 16px in the last.
    /// </summary>
    [Theory]
    [InlineData("1px", "<legend style='display:block;padding:0'>aaa</legend>*", "4,19")]
    [InlineData("1px", "*<legend style='display:block;padding:0'>aaa</legend>", "4,19")]
    [InlineData("1px", "<legend style='display:block;padding:0'>aaa</legend><div>bbb</div>*", "4,35")]
    [InlineData("1px", "<legend style='display:block;padding:0'>aaa</legend>bbb *cc", "4,35")]
    [InlineData("5px", "<legend style='display:block;padding:0'>aaa</legend>*", "8,19")]
    [InlineData("20px", "<legend style='display:block;padding:0'>aaa</legend>*", "23,23")]
    public void It_Is_Below_The_Legend_Of_A_Fieldset(string border, string content, string place) =>
        Assert.Equal(place, Lay(
            $"<div style='width:200px'><fieldset style='display:block;margin:0;padding:3px;border:{border} solid'>{content}</fieldset></div>"));

    /// <summary>
    /// What is in a block moves with it: to the middle of its row in a cell or a flex container, down by a margin that collapses
    /// through it, or to the right on its line. A fixed box stayed behind in a flex container and where a margin moves it: in the
    /// second row, it was at the left of the page and 16px down.
    /// </summary>
    [Theory]
    [InlineData("<section style='display:table'><p style='display:table-row'><b style='display:table-cell;vertical-align:middle'>a</b>"
        + "<b style='display:table-cell;vertical-align:middle'>bb *cc</b><b style='display:table-cell'>d<br>d<br>d</b></p></section>", "8,32")]
    [InlineData("<section style='display:flex;width:200px;height:60px;align-items:center;justify-content:center'><b style='display:block'>bb *</b></section>", "92,38")]
    [InlineData("<section style='display:flex;width:200px;height:60px;align-items:center;justify-content:center'><b style='display:block'>bb *<div>cc</div></b></section>", "92,30")]
    [InlineData("<div style='height:3px'></div><section style='display:block'><div>*<div style='margin-top:9px'>aa</div></div></section>", "0,12")]
    [InlineData("<section style='display:block;text-align:right'><b style='display:inline-block'>bb *cc</b></section>", "160,16")]
    public void It_Goes_Along_With_What_It_Is_In(string content, string place)
    {
        Assert.Equal(place, Lay($"<div style='width:200px'>{content}</div>"));
        Assert.Equal(place, Lay($"<div style='width:200px'>{content}</div>", "position:fixed"));
    }

    /// <summary>
    /// One that its insets place on the page stays there when the inline-block it is in goes to the right of its line. It was moved
    /// along where there is a block between the two, as the anonymous one around the text: in the first row, it was 165px from the
    /// left.
    /// </summary>
    [Theory]
    [InlineData("<div>bb cc*</div>", "display:inline;left:5px", "5,0")]
    [InlineData("<div>bb cc*</div>", "left:5px", "5,16")]
    [InlineData("<div>bb cc*</div>", "left:5px;top:3px", "5,3")]
    [InlineData("<div>bb cc</div><div>*</div>", "left:5px", "5,16")]
    [InlineData("bb cc*<div>ddd</div>", "display:inline;left:5px", "5,0")]
    [InlineData("bb cc*<div>ddd</div>", "left:5px", "5,16")]
    public void Where_Its_Insets_Have_It_It_Stays(string content, string style, string place)
    {
        string markup = $"<div style='width:200px;text-align:right'><b style='display:inline-block'>{content}</b></div>";

        Assert.Equal(place, Lay(markup, style));
        Assert.Equal(place, Lay(markup, style + ";position:fixed"));
    }

    /// <summary>Where the positioned box is on a page with <paramref name="markup"/>, laid out twice.</summary>
    private static string Lay(string markup, string style = "") =>
        PositionedBlockInTextTests.Lay(markup.Replace("*", $"<i style='position:absolute;display:block;{style}'>x</i>")).Places;
}
