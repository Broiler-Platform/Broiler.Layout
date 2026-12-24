using System;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Overflow 3 §3.3: a non-<c>visible</c> <c>overflow</c> on the <c>&lt;body&gt;</c> is applied
/// to the <b>viewport</b>, not to the body's own box, whenever the root element leaves its own
/// <c>overflow</c> at <c>visible</c>.
/// </summary>
/// <remarks>
/// Broiler had no propagation at all, so <c>body { overflow: hidden }</c> clipped the body's own
/// box — WPT <c>css-overflow/overflow-body-propagation-009</c> renders 0.3 % of the canvas where the
/// reference renders 82 %. The rule that needs pinning is not the common case but the
/// disqualifications: only the <em>first</em> <c>&lt;body&gt;</c> propagates, only if it generates a
/// box, and never over a root element that set its own value
/// (<c>overflow-body-propagation-016</c> is a document with two of them).
/// </remarks>
public sealed class ViewportOverflowPropagationTests
{
    private static readonly Uri BaseUrl = new("file:///page.html");

    /// <summary>Builds <c>html &gt; body…</c> and runs the propagation on the body at
    /// <paramref name="bodyIndex"/>, returning that body's used overflow.</summary>
    private static (string Body, string Root) Propagate(
        string rootOverflow, string[] bodyOverflows, string[] bodyDisplays, int bodyIndex)
    {
        var root = new CssBox(null, new HtmlTag("html", false, null), BaseUrl)
        {
            Display = "block",
            Overflow = rootOverflow,
        };

        var bodies = new CssBox[bodyOverflows.Length];
        for (int i = 0; i < bodyOverflows.Length; i++)
        {
            bodies[i] = new CssBox(root, new HtmlTag("body", false, null), BaseUrl)
            {
                Display = bodyDisplays[i],
                Overflow = bodyOverflows[i],
            };
        }

        bodies[bodyIndex].ApplyViewportOverflowPropagation();
        return (bodies[bodyIndex].Overflow, root.Overflow);
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("clip")]
    [InlineData("scroll")]
    [InlineData("auto")]
    public void The_Bodys_Overflow_Goes_To_The_Viewport(string overflow)
    {
        var (body, root) = Propagate("visible", [overflow], ["block"], 0);

        Assert.Equal("visible", body);
        // The value lands on the viewport, which Broiler clips at the canvas edge — not on the root
        // element's box, whose border box is a different rectangle once the body has margins.
        Assert.Equal("visible", root);
    }

    [Fact(Timeout = 600000)]
    public void A_Root_That_Set_Its_Own_Overflow_Keeps_It_And_The_Body_Keeps_Its_Own()
    {
        var (body, root) = Propagate("scroll", ["hidden"], ["block"], 0);

        Assert.Equal("hidden", body);
        Assert.Equal("scroll", root);
    }

    [Fact(Timeout = 600000)]
    public void A_Visible_Body_Has_Nothing_To_Propagate()
    {
        Assert.Equal("visible", Propagate("visible", ["visible"], ["block"], 0).Body);
    }

    // Two <body> elements: only the first propagates, so the second keeps its own clip.
    [Fact(Timeout = 600000)]
    public void A_Second_Body_Does_Not_Propagate()
    {
        var (body, _) = Propagate("visible", ["scroll", "hidden"], ["block", "block"], 1);

        Assert.Equal("hidden", body);
    }

    // …and when the first generates no box, nothing propagates at all — the turn does not pass to
    // the second (overflow-body-propagation-016).
    [Fact(Timeout = 600000)]
    public void A_Display_None_First_Body_Does_Not_Hand_The_Turn_To_The_Second()
    {
        var (body, _) = Propagate("visible", ["scroll", "hidden"], ["none", "block"], 1);

        Assert.Equal("hidden", body);
    }

    [Fact(Timeout = 600000)]
    public void A_Display_None_First_Body_Propagates_Nothing_Itself()
    {
        var (body, _) = Propagate("visible", ["scroll", "hidden"], ["none", "block"], 0);

        Assert.Equal("scroll", body);
    }

    /// <summary>A box with margins, one that is wider than the page, and a float at the end of it.</summary>
    private const string Content = "<div style='margin:20px 0;height:30px'></div><div style='width:2000px;height:20px'></div>"
        + "<div style='float:left;width:60px;height:90px'></div>";

    /// <summary>
    /// Lays out a page in a window of 1024x768px, and says where the root element, the body and what is in it are, and what
    /// <c>overflow</c> the root element and the body are painted with.
    /// </summary>
    private static (string Places, string Html, string Body) LayOut(string html, string body, string content)
    {
        var page = new LayoutTestPage("0");
        page.Root.Boxes.Remove(page.Block);
        MarkupBoxes.Add(page.Root, $"<html style='display:block;{html}'><body style='display:block;margin:8px;{body}'>{content}</body></html>");
        page.Layout();

        var painted = FragmentTreeBuilder.Build(page.Root).Children[0];
        return (LayoutTestPage.PlacesOnThePage(page.Root), painted.Style.Overflow, painted.Children[0].Style.Overflow);
    }

    /// <summary>
    /// The <c>overflow</c> of the root element is the viewport's, and so is that of the body if the root element has none. So it
    /// changes nothing on the page, whichever axis it is for: every box is where Chromium 159 has it without any, and all of it
    /// shows. The root element holds the float with each of them, where it did only with a shorthand of its own.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "")]
    [InlineData("overflow-x:hidden", "")]
    [InlineData("overflow-y:scroll", "")]
    [InlineData("overflow-x:clip", "")]
    [InlineData("overflow:hidden", "")]
    [InlineData("overflow:hidden auto", "")]
    [InlineData("overflow:clip", "")]
    [InlineData("", "overflow-x:hidden")]
    [InlineData("", "overflow-y:auto")]
    [InlineData("", "overflow-x:clip")]
    [InlineData("", "overflow:hidden")]
    [InlineData("", "overflow:hidden auto")]
    [InlineData("", "overflow:clip")]
    public void The_Overflow_Of_One_Of_Them_Leaves_The_Page_As_It_Is(string html, string body) =>
        Assert.Equal(("0,0 1024x180(8,20 1008x70(8,20 1008x30 8,70 2000x20 8,90 60x90))", "visible", "visible"), LayOut(html, body, Content));

    /// <summary>
    /// Where both have one, the body keeps its own. It scrolls, and so it holds its margins and floats, and cuts off what goes
    /// over its edges. The places are Chromium 159's.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("overflow-x:hidden", "overflow-x:hidden", "hidden")]
    [InlineData("overflow-y:scroll", "overflow-x:hidden", "hidden")]
    [InlineData("overflow-x:clip", "overflow-x:hidden", "hidden")]
    [InlineData("overflow-x:hidden", "overflow-y:auto", "auto")]
    [InlineData("overflow:hidden", "overflow:hidden", "hidden")]
    public void The_Body_Keeps_Its_Own_Beside_That_Of_The_Root_Element(string html, string body, string painted) =>
        Assert.Equal(("0,0 1024x196(8,8 1008x180(8,28 1008x30 8,78 2000x20 8,98 60x90))", "visible", painted), LayOut(html, body, Content));

    /// <summary>
    /// A body with a height of its own and <c>overflow-x: hidden</c> scrolls in place of the window, if the root element has an
    /// <c>overflow</c>, too. A browser scrolls it to what is below the first view. That is not cut off here, where nothing
    /// scrolls it, and the page would end.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:100%;overflow-x:hidden", "height:100%;overflow-x:hidden", "visible")]
    [InlineData("overflow-y:scroll", "height:300px;overflow-x:hidden", "visible")]
    [InlineData("overflow-x:hidden", "max-height:300px;overflow-x:hidden", "visible")]
    // A percentage of the height of a root element that has none is none, so the body is as tall as what is in it.
    [InlineData("overflow-x:hidden", "height:100%;overflow-x:hidden", "hidden")]
    // One that is to scroll down, or not at all, is a box like any other.
    [InlineData("height:100%;overflow-x:hidden", "height:100%;overflow-x:hidden;overflow-y:auto", "hidden")]
    [InlineData("height:100%;overflow:hidden", "height:100%;overflow:hidden", "hidden")]
    public void A_Body_That_Scrolls_In_Place_Of_The_Window_Does_Not_End_The_Page(string html, string body, string painted)
    {
        var page = LayOut(html, body, "<div style='height:2000px'></div>");

        Assert.Equal(("visible", painted), (page.Html, page.Body));
    }

    /// <summary>Once a host has scrolled it, it cuts off what it has been scrolled past.</summary>
    [Fact(Timeout = 600000)]
    public void A_Body_That_Has_Been_Scrolled_Cuts_Off_What_Is_Above_It()
    {
        const string Style = "height:100%;overflow-x:hidden";

        Assert.Equal("hidden", LayOut(Style, Style + "' data-broiler-scroll-top='100", "<div style='height:2000px'></div>").Body);
    }

    /// <summary>
    /// On paper, a scroll container moves to the next page if it does not fit on what is left of one. The body does not, as it
    /// is what the pages are cut from: 765px tall and 8px down one of 768px, it left the first page empty.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("overflow-x:hidden")]
    [InlineData("overflow:hidden")]
    public void The_Body_Stays_On_The_First_Page(string overflow) =>
        Assert.Equal("0,0 1024x781(8,8 1008x765(8,8 1008x765))", LayOut(overflow, overflow, "<div style='height:765px'></div>").Places);
}
