using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>A picture stands still, so it has an animation as that ends.</summary>
/// <remarks>
/// <para>
/// It had the first frame, whatever the animation said about its repetitions, its direction and what it leaves behind. So what fades or
/// moves into sight was never seen, and what a page only hides until then stayed hidden.
/// </para>
/// <para>Every expected value is that of Chromium 159, with its animations finished or at the time that a test asks for.</para>
/// </remarks>
public sealed class CssAnimationTests
{
    /// <summary>
    /// A box with the <paramref name="style"/>, after its animations. Those it can name are in <paramref name="sheet"/>. It is in a
    /// block that is 200px wide, with its text in the middle.
    /// </summary>
    private static CssBox Animate(string sheet, string style)
    {
        var parent = new LayoutTestPage("200px").Block;
        parent.TextAlign = "center";
        var box = LayoutTestPage.Styled(parent, style);
        CssAnimationResolver.ResolveAnimations(box, new CssParser().ParseStyleSheet(sheet));
        return box;
    }

    /// <summary>
    /// Where an animation stands with this <c>animation-duration</c>, <c>-delay</c>, <c>-iteration-count</c>, <c>-direction</c>,
    /// <c>-fill-mode</c> and <c>-play-state</c>: 0 is at its first keyframe and 1 at its last one. Null is without an effect.
    /// </summary>
    private static double? PositionOf(string timing)
    {
        string[] values = timing.Split(' ');
        string color = Animate("@keyframes k{from{color:rgb(0,0,0)}to{color:rgb(200,200,200)}}",
            "color:red;animation-name:k;animation-timing-function:linear;" +
            $"animation-duration:{values[0]};animation-delay:{values[1]};animation-iteration-count:{values[2]};" +
            $"animation-direction:{values[3]};animation-fill-mode:{values[4]};animation-play-state:{values[5]}").Color;
        return color == "red" ? null : int.Parse(color.Split('(', ',')[1], CultureInfo.InvariantCulture) / 200d;
    }

    [Theory]
    // Over, it leaves only behind what it is told to.
    [InlineData("1s 0s 1 normal none running", null)]
    [InlineData("1s 0s 1 normal forwards running", 1.0)]
    [InlineData("1s 0s 1 normal backwards running", null)]
    [InlineData("1s 0s 1 normal both running", 1.0)]
    [InlineData("1s 5s 1 normal forwards running", 1.0)]
    [InlineData("1s 5s 1 normal backwards running", null)]
    // Which way it went in its last round decides where it ends.
    [InlineData("1s 0s 1 reverse forwards running", 0.0)]
    [InlineData("1s 0s 2 alternate forwards running", 0.0)]
    [InlineData("1s 0s 3 alternate forwards running", 1.0)]
    [InlineData("1s 0s 2 alternate-reverse forwards running", 1.0)]
    [InlineData("1s 0s 0.25 normal forwards running", 0.25)]
    [InlineData("1s 0s 1.25 alternate forwards running", 0.75)]
    [InlineData("1s 0s 0 normal forwards running", 0.0)]
    [InlineData("0s 0s 1 normal forwards running", 1.0)]
    [InlineData("0s 0s 1 normal none running", null)]
    // One that goes on for ever has no end.
    [InlineData("1s 0s infinite normal both running", null)]
    [InlineData("1s -0.25s infinite normal both running", null)]
    [InlineData("0s 0s infinite reverse forwards running", 0.0)]
    // One that is paused stays where it starts.
    [InlineData("1s 0s 1 normal none paused", 0.0)]
    [InlineData("1s -0.25s 1 normal none paused", 0.25)]
    [InlineData("1s -0.25s infinite reverse none paused", 0.75)]
    [InlineData("1s -1.25s infinite alternate none paused", 0.75)]
    [InlineData("1s 5s 1 normal none paused", null)]
    [InlineData("1s 5s 1 normal backwards paused", 0.0)]
    [InlineData("1s -5s 1 normal none paused", null)]
    public void It_Is_As_It_Ends(string timing, double? expected) => Assert.Equal(expected, PositionOf(timing));

    /// <summary>A host that compares a page with the picture of a browser has it as it is at the time of that.</summary>
    [Theory]
    [InlineData("1s 0s 1 normal none running", 250, 0.25)]
    [InlineData("1s 0s 1 normal none running", 1250, null)]
    [InlineData("1s 0s 1 normal forwards running", 1250, 1.0)]
    [InlineData("1s 0s infinite alternate none running", 1250, 0.75)]
    [InlineData("1s 0s 1 reverse none running", 250, 0.75)]
    [InlineData("1s 0.5s 1 normal none running", 250, null)]
    [InlineData("1s 0.5s 1 normal backwards running", 250, 0.0)]
    [InlineData("1s -0.5s 1 normal none running", 250, 0.75)]
    [InlineData("1s 0s 1 normal none paused", 250, 0.0)]
    public void Or_As_It_Is_At_A_Time(string timing, int milliseconds, double? expected)
    {
        using (AnimationTime.Pin(TimeSpan.FromMilliseconds(milliseconds)))
            Assert.Equal(expected, PositionOf(timing));

        Assert.Null(AnimationTime.Current);
    }

    [Theory]
    [InlineData("from{opacity:0}to{opacity:1}", "opacity:0", "opacity", "1")]
    // At an end without a keyframe for it, a property is that of the element.
    [InlineData("from{opacity:0}", "opacity:1", "opacity", "1")]
    [InlineData("50%{width:90px}", "width:50px", "width", "50px")]
    [InlineData("from{width:90px}to{height:9px}", "width:50px", "width", "50px")]
    // Two keyframes at the same place are one.
    [InlineData("to{width:90px}to{width:50px}", "", "width", "50px")]
    [InlineData("from,to{width:50px;height:5px}100%{height:9px}", "", "width", "50px")]
    // A keyframe can say what a style can.
    [InlineData("to{margin:1px 2px 3px 4px}", "", "margin-left", "4px")]
    [InlineData("to{margin-left:9px;margin:4px}", "", "margin-left", "4px")]
    [InlineData("to{background:rgb(1, 2, 3)}", "", "background-color", "rgb(1, 2, 3)")]
    [InlineData("to{width:var(--wide)}", "--wide:50px", "width", "50px")]
    [InlineData("to{width:var(--none, 50px)}", "", "width", "50px")]
    [InlineData("to{max-width:initial}", "max-width:50px", "max-width", "none")]
    [InlineData("to{width:INHERIT}", "width:50px", "width", "200px")]
    [InlineData("to{width:UNSET}", "width:50px", "width", "auto")]
    [InlineData("to{text-align:unset}", "text-align:right", "text-align", "center")]
    [InlineData("to{width:revert}", "width:50px", "width", "auto")]
    [InlineData("to{text-align:revert}", "text-align:right", "text-align", "center")]
    [InlineData("to{width:revert-layer}", "width:50px", "width", "50px")]
    [InlineData("from{width:50px}to{width:var(--none, revert-layer)}", "width:90px", "width", "90px")]
    // An important declaration counts for nothing in one.
    [InlineData("to{width:90px !important}", "width:50px", "width", "50px")]
    public void A_Property_Is_That_Of_The_Last_Keyframe(string keyframes, string style, string property, string expected) => Assert.Equal(expected, CssUtils.GetPropertyValue(
        Animate($"@keyframes k{{{keyframes}}}", $"{style};animation-name:k;animation-duration:1s;animation-fill-mode:forwards"), property));

    [Fact]
    public void No_Keyframe_Animates_An_Animation() => Assert.Equal("0s",
        Animate("@keyframes k{to{animation-delay:5s}}", "animation-name:k;animation-duration:1s;animation-fill-mode:forwards").AnimationDelay);

    /// <summary>The later one counts, as far as it leaves something behind. A list that is shorter than that of the names starts over.</summary>
    [Theory]
    [InlineData("a, b", "forwards", "90px", "5px")]
    [InlineData("b, a", "forwards", "50px", "5px")]
    [InlineData("a, b", "forwards, none", "50px", "5px")]
    [InlineData("a, b", "none, forwards", "90px", "1px")]
    [InlineData("b, a, b", "forwards, none", "90px", "1px")]
    [InlineData("none, a", "forwards", "50px", "5px")]
    [InlineData("missing, b", "forwards", "90px", "1px")]
    public void Several_Go_On_Top_Of_Each_Other(string names, string fillModes, string width, string height)
    {
        var box = Animate("@keyframes a{to{width:50px;height:5px}}@keyframes b{to{width:90px}}",
            $"width:10px;height:1px;animation-name:{names};animation-duration:1s;animation-fill-mode:{fillModes}");

        Assert.Equal((width, height), (box.Width, box.Height));
    }

    /// <summary>The name of an animation is the page's own, and another one in another case.</summary>
    [Theory]
    [InlineData("Fade", "90px")]
    [InlineData("\"Fade\"", "90px")]
    [InlineData("fade", "50px")]
    public void A_Name_Has_Its_Case(string name, string expected) => Assert.Equal(expected,
        Animate("@keyframes Fade{to{width:90px}}", $"width:50px;animation-name:{name};animation-duration:1s;animation-fill-mode:forwards").Width);

    /// <summary>The timing function is for the way from each keyframe to the next one, which can have its own.</summary>
    [Theory]
    [InlineData("0%{color:rgb(0,0,0)}50%{color:rgb(200,200,200)}100%{color:rgb(0,0,0)}", "linear", "-2.5s", "rgb(100, 100, 100)")]
    [InlineData("0%{color:rgb(0,0,0)}50%{color:rgb(200,200,200)}100%{color:rgb(0,0,0)}", "ease-in", "-2.5s", "rgb(63, 63, 63)")]
    [InlineData("0%{color:rgb(0,0,0);animation-timing-function:linear}50%{color:rgb(200,200,200)}100%{color:rgb(0,0,0)}", "ease-in", "-2.5s", "rgb(100, 100, 100)")]
    [InlineData("from{color:rgb(0,0,0)}", "linear", "-5s", "rgb(100, 100, 100)")]
    [InlineData("50%{color:rgb(0,0,0)}", "linear", "-2.5s", "rgb(100, 100, 100)")]
    public void Between_Two_Keyframes_It_Goes_By_The_Timing_Function(string keyframes, string timingFunction, string delay, string expected) => Assert.Equal(expected,
        Animate($"@keyframes k{{{keyframes}}}", $"color:rgb(200, 200, 200);animation-name:k;animation-duration:10s;animation-play-state:paused;animation-timing-function:{timingFunction};animation-delay:{delay}").Color);
}
