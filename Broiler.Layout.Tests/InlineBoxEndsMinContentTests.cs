namespace Broiler.Layout.Tests;

/// <summary>
/// An inline box has its margins, borders and padding at its two ends, on the line of its first word and
/// on that of its last, and that is where the min-content width of the box around it counts them.
/// </summary>
/// <remarks>
/// The padding and borders were counted on both sides of every word in the box, and the margins only after
/// the last: around two 32px words, 5px of padding on either side made 42px, where browsers make 37px.
/// Every width here is Chromium's.
/// </remarks>
public sealed class InlineBoxEndsMinContentTests
{
    private static void AssertMinContent(float width, string markup)
    {
        var page = new LayoutTestPage("400px");
        page.Add($"<div id='x' style='width:min-content'>{markup}</div>");
        page.Layout();
        Assert.Equal(width, page["x"].Size.Width, 1);
    }

    /// <summary>The start of the box is on the line of its first word, and its end on that of its last.</summary>
    [Theory]
    [InlineData("<b style='margin:0 5px'>wwww</b>", 42)]
    [InlineData("<b style='margin:0 5px'>wwww wwww</b>", 37)]
    [InlineData("<b style='padding:0 5px'>wwww wwww</b>", 37)]
    [InlineData("<b style='border-left-width:5px;border-left-style:solid'>wwww wwww</b>", 37)]
    [InlineData("<b style='margin:0 5px 0 20px'>wwww wwww</b>", 52)]
    [InlineData("<b style='margin:0 5px'><i style='margin:0 7px'>wwww wwww</i></b>", 44)]
    [InlineData("<b style='margin:0 5px'>wwww <i style='margin:0 7px'>wwww</i></b>", 51)]
    [InlineData("wwww <b style='margin:0 5px'>wwww</b> wwww", 42)]
    [InlineData("<b style='margin:0 5px 0 20px;direction:rtl'>wwww ww</b>", 37)]
    public void The_Ends_Of_An_Inline_Box_Are_Beside_Its_First_And_Last_Word(string markup, float width) =>
        AssertMinContent(width, markup);

    /// <summary>
    /// Control, which passes before and after: no line breaks at the edge of an inline box inside a word, so
    /// its ends are in the word, and "www", a box with 5px margins holding "www", and "www" make 82px.
    /// </summary>
    [Theory]
    [InlineData("www<b style='margin:0 5px'>www</b>www", 82)]
    [InlineData("www<b style='margin:0 5px'>www www</b>www", 53)]
    [InlineData("w www<b style='padding:0 5px'>w</b>", 42)]
    [InlineData("www<b style='margin:0 5px'/>www", 58)]
    [InlineData("www<b style='margin:0 5px'/>", 34)]
    [InlineData("www<wbr/>www", 24)]
    public void Control_The_Ends_Of_An_Inline_Box_In_A_Word_Are_Part_Of_It(string markup, float width) =>
        AssertMinContent(width, markup);

    /// <summary>
    /// A line breaks before the start of a box, which goes to the next line with what is in it, but a space
    /// first in the box keeps the start on the line before, unless a negative margin takes that line back.
    /// </summary>
    [Theory]
    [InlineData("wwww <b style='margin-left:20px'>ww</b>", 36)]
    [InlineData("wwww<b style='margin-left:20px'> ww</b>", 52)]
    [InlineData("wwww <b style='margin-left:20px'><canvas width='10' height='5'/></b>", 32)]
    [InlineData("wwww <b style='margin-left:20px'> <canvas width='10' height='5'/></b>", 52)]
    [InlineData("ww <b style='margin-left:-31px'> <canvas width='84' height='5'/></b>", 53)]
    [InlineData("ww <b style='margin-left:-10px'> <canvas width='84' height='5'/></b>", 84)]
    [InlineData("<canvas width='11' height='5'/><b style='margin-left:20px'> ww</b>", 36)]
    [InlineData("<canvas width='11' height='5'/><b style='margin-left:-10px'> ww</b>", 11)]
    [InlineData("<canvas width='11' height='5'/><b style='margin-left:-11px'> ww</b>", 16)]
    [InlineData("<canvas width='11' height='5'/><b style='margin-left:-23px'> <canvas width='30' height='5'/></b>", 30)]
    [InlineData("<canvas width='11' height='5'/><b style='margin-left:20px'> <canvas width='30' height='5'/></b>", 31)]
    public void The_Start_Of_An_Inline_Box_Goes_With_Its_First_Content(string markup, float width) =>
        AssertMinContent(width, markup);

    /// <summary>
    /// A negative margin can take a line back before its start, where it has no width. Its text breaks only at a
    /// word that would go past that: 999px further left, all of it is outside.
    /// </summary>
    [Theory]
    [InlineData("<b style='margin:0 17px 0 -37px'>w </b>", 0)]
    [InlineData("<b style='margin:0 17px 0 -37px'>w-</b>", 0)]
    [InlineData("<b style='margin:0 60px 0 -37px'>w </b>", 31)]
    [InlineData("<b style='margin:0 60px 0 -37px'>w w </b>", 47)]
    [InlineData("<b style='margin:0 17px 0 -37px'>w www </b>", 41)]
    [InlineData("<b style='margin-left:-37px'>w w www w</b>", 24)]
    [InlineData("<b style='margin-left:-999px'>ww www</b>", 0)]
    [InlineData("<b style='margin-left:-999px'>ww www</b> www wwww", 32)]
    public void Margins_Can_Take_A_Line_Back_Before_Its_Start(string markup, float width) =>
        AssertMinContent(width, markup);

    /// <summary>
    /// Where two boxes that wrap end one right after the other, Chromium breaks the line at a space that comes
    /// next, in whatever box: a box that begins with the space is on the next line.
    /// </summary>
    [Theory]
    [InlineData("<i><i>wwww</i></i><b style='margin-left:20px'> ww</b>", 36)]
    [InlineData("<i><i>wwww</i></i><b style='margin-left:20px;white-space:nowrap'> ww</b>", 36)]
    [InlineData("<i><i>wwww</i>w</i><b style='margin-left:20px'> ww</b>", 60)]
    [InlineData("<i><i style='margin-right:20px'>www w</i></i> ww", 28)]
    public void A_Line_Breaks_At_A_Space_After_Two_Ends(string markup, float width) =>
        AssertMinContent(width, markup);

    /// <summary>
    /// Browsers take the words of a text with nothing before it for one line as wide as the widest, and its
    /// end goes on that line; the last word is on a line of its own only if the line goes on after the text.
    /// </summary>
    [Theory]
    [InlineData("<b style='margin-right:20px'>wwww w</b>", 52)]
    [InlineData("<b style='margin-right:20px'>wwww w</b>w", 36)]
    [InlineData("<b style='margin-right:20px'>wwww w</b> w", 32)]
    [InlineData("<b style='margin-right:20px'>wwww w </b>", 52)]
    [InlineData("<b style='padding:0 5px'>wwww wwwwww wwww</b>", 53)]
    public void The_End_Of_A_Text_Is_Beside_Its_Widest_Word(string markup, float width) =>
        AssertMinContent(width, markup);

    /// <summary>A canvas or an inline-block takes its place whole, with its margins and the ends beside it.</summary>
    [Theory]
    [InlineData("<canvas width='30' height='5' style='margin:0 5px'/>", 40)]
    [InlineData("<b style='margin:0 5px'><canvas width='30' height='5'/></b>", 40)]
    [InlineData("<b style='margin:0 5px'>ww<canvas width='30' height='5'/>ww</b>", 30)]
    [InlineData("<b style='padding:0 5px'><canvas width='30' height='5'/><canvas width='30' height='5'/></b>", 35)]
    [InlineData("<div style='display:inline-block;margin:0 5px'>wwww <div style='display:inline-block;margin:0 7px'>wwww</div></div>", 56)]
    [InlineData("w<div style='display:inline-block;margin:0 -20px'>wwwwww</div>", 8)]
    public void An_Atomic_Inline_Counts_Its_Margins(string markup, float width) =>
        AssertMinContent(width, markup);

    /// <summary>
    /// A box broken around a line break or a block begins in its first part and ends in its last, though
    /// every part has all its margins: a box with 20px margins that holds "wwww", a line break and "ww" makes
    /// 52px, not 72px.
    /// </summary>
    [Theory]
    [InlineData("<_><span of='a' style='margin:0 20px'>wwww</span></_><br in='a'/><_><span of='a' style='margin:0 20px'>ww</span></_>", 52)]
    [InlineData("<_><span of='a' style='margin:0 20px'>ww</span></_><br in='a'/><_><span of='a' style='margin:0 20px'>wwww</span></_>", 52)]
    [InlineData("<_><span of='a' style='margin:0 20px'>wwww</span></_><div in='a'>ww</div><_><span of='a' style='margin:0 20px'>wwww</span></_>", 52)]
    [InlineData("<_><span of='a' style='margin:0 20px'>w</span></_><div in='a'>w</div><_><span of='a' style='margin:0 20px'>wwwwwwww</span></_><div in='a'>w</div><_><span of='a' style='margin:0 20px'>w</span></_>", 64)]
    public void A_Broken_Inline_Box_Ends_In_Its_Last_Part(string markup, float width) =>
        AssertMinContent(width, markup);

    /// <summary>
    /// A block at the end of the box leaves no part after it, and one at its start an empty part before it.
    /// The box around it goes on past the block all the same, but one that ended before that box does not.
    /// </summary>
    [Theory]
    [InlineData("<_><span of='a' style='margin:0 20px'>wwww</span></_><div in='a'>ww</div>", 52)]
    [InlineData("<_>wwww <span of='a' style='margin:0 20px 0 0'/></_><div in='a'>ww</div>", 32)]
    [InlineData("<_><span of='a' style='margin:0 20px'/></_><div in='a'>ww</div><_><span of='a' style='margin:0 20px'>wwww</span></_>", 52)]
    [InlineData("<_><b style='margin:0 20px'>wwww</b><span of='a'>w</span></_><div in='a'>ww</div>", 80)]
    public void A_Block_At_Either_End_Of_An_Inline_Box_Is_In_It(string markup, float width) =>
        AssertMinContent(width, markup);
}
