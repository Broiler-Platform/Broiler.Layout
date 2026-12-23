using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// What an anchor counts for that is in a box that is scrolled, by <c>data-broiler-scroll-top</c> and
/// <c>data-broiler-scroll-left</c> (<see cref="CssBox.AnchoredPlace"/>).
/// </summary>
/// <remarks>The numbers are Chromium's, measured on the same boxes in a window of 1024 by 768 pixels.</remarks>
public sealed class AnchorsInScrolledBoxesTests
{
    /// <summary>
    /// The anchor that <c>position-anchor</c> names counts for where it is scrolled to, and so does every other one that is
    /// scrolled by the same box. Any other counts for where the flow has it, and on an axis that it alone has a say on the menu
    /// stays in the window when the page is scrolled. Without a <c>position-anchor</c> that goes for all.
    /// </summary>
    /// <param name="along">How far a menu on the page goes when its anchor goes on by <c>-7,-30</c>.</param>
    [Theory(Timeout = 600000)]
    [InlineData("none", "top:anchor(--a bottom);left:anchor(--a left)", "70,180", "70,180", "0,0")]
    [InlineData("--a", "top:anchor(--a bottom);left:anchor(--a left)", "40,110", "40,10", "-7,-30")]
    [InlineData("--a", "top:anchor(bottom);left:anchor(--c right)", "290,110", "290,10", "-7,-30")]
    [InlineData("--a", "top:anchor(--c bottom);left:10px", "10,180", "10,80", "0,-30")]
    [InlineData("--a", "top:anchor(--d bottom);left:anchor(right)", "140,480", "140,480", "-7,0")]
    [InlineData("--a", "top:anchor(--d bottom);left:10px", "10,480", "10,480", "0,0")]
    [InlineData("--d", "top:anchor(--a bottom);left:anchor(--c left)", "220,180", "220,180", "0,0")]
    // The two are in something that sticks in the box.
    [InlineData("none", "top:anchor(--a bottom);left:anchor(--a left)", "70,80", "70,80", "0,0", true)]
    [InlineData("--a", "top:anchor(--a bottom);left:anchor(--a left)", "70,70", "70,-30", "-7,-30", true)]
    [InlineData("--a", "top:anchor(bottom);left:anchor(--c right)", "320,70", "320,-30", "-7,-30", true)]
    [InlineData("--d", "top:anchor(--a bottom);left:anchor(--c left)", "220,80", "220,80", "0,0", true)]
    public void An_Anchor_Counts_By_What_Scrolls_It(
        string own, string style, string expected, string onScrolledPage, string along, bool isInSticky = false)
    {
        // Wherever the menu is written, and also one that is not fixed.
        foreach (string position in new[] { "fixed", "absolute" })
        {
            foreach (bool isInBox in new[] { false, true })
            {
                var page = new LayoutTestPage("1024px");
                page.Block.Display = "flow-root";
                var box = Scrolled(page.Block, "overflow:hidden;width:400px;height:300px;margin:20px 0 0 20px", isInSticky ? 0 : 30, 70);
                if (isInSticky)
                {
                    LayoutTestPage.Styled(box, "height:20px");
                    var header = LayoutTestPage.Styled(box, "position:sticky;top:10px;height:60px");
                    LayoutTestPage.Styled(header, "width:100px;height:40px;margin-left:50px;anchor-name:--a");
                    LayoutTestPage.Styled(header, "width:100px;height:40px;margin:-30px 0 0 200px;anchor-name:--c");
                }
                else
                {
                    LayoutTestPage.Styled(box, "height:120px");
                    LayoutTestPage.Styled(box, "width:100px;height:40px;margin-left:50px;anchor-name:--a");
                    LayoutTestPage.Styled(box, "height:30px");
                    LayoutTestPage.Styled(box, "width:100px;height:40px;margin-left:200px;anchor-name:--c");
                }

                LayoutTestPage.Styled(box, "height:1000px");
                var other = Scrolled(page.Block, "overflow:hidden;width:400px;height:300px;margin:20px 0 0 20px", 10, 40);
                LayoutTestPage.Styled(other, "height:100px");
                LayoutTestPage.Styled(other, "width:100px;height:40px;margin-left:80px;anchor-name:--d");
                LayoutTestPage.Styled(other, "height:1000px");
                var menu = LayoutTestPage.Styled(isInBox ? box : page.Block, $"position:{position};width:120px;height:60px;position-anchor:{own};{style}");
                LayoutTestPage.Styled(page.Block, "height:3000px");

                LayOut(page);

                Assert.Equal(expected, FormattableString.Invariant($"{menu.Location.X},{menu.Location.Y}"));
                if (position == "fixed")
                {
                    var window = new PointF(0, 100);
                    var at = menu.Location + menu.Anchored!.MoveIn(window, default) - new SizeF(window);
                    Assert.Equal(onScrolledPage, FormattableString.Invariant($"{at.X},{at.Y}"));
                }
                else
                {
                    var move = menu.Anchored!.MoveIn(default, new SizeF(-7, -30));
                    Assert.Equal(along, FormattableString.Invariant($"{move.Width},{move.Height}"));
                }
            }
        }
    }

    /// <summary>What sticks to the end of a box from the start has another anchor in it count for where the flow has that.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("--a", 0, 300)]
    [InlineData("--a", 70, 300)]
    [InlineData("--a", 300, 160)]
    [InlineData("none", 0, 460)]
    [InlineData("none", 70, 460)]
    [InlineData("--p", 300, 460)]
    [InlineData("--a", 0, 320, true)]
    [InlineData("--a", 300, 180, true)]
    [InlineData("none", 0, 480, true)]
    [InlineData("--p", 300, 480, true)]
    public void What_Sticks_Does_Not_Count_For_Another_Box(string own, int scrolled, int top, bool isAnchorItself = false)
    {
        var page = new LayoutTestPage("1024px");
        page.Block.Display = "flow-root";
        var box = Scrolled(page.Block, "overflow:hidden;width:400px;height:300px;margin:20px 0 0 20px", 0, scrolled);
        LayoutTestPage.Styled(box, "height:400px");
        var header = LayoutTestPage.Styled(box, "position:sticky;bottom:0;height:60px");
        LayoutTestPage.Style(isAnchorItself ? header : LayoutTestPage.Styled(header, "height:40px"), "anchor-name:--a");
        LayoutTestPage.Styled(box, "height:1000px");
        var menu = LayoutTestPage.Styled(page.Block, $"position:fixed;width:120px;height:60px;position-anchor:{own};top:anchor(--a bottom);left:0");
        LayoutTestPage.Styled(page.Block, "height:100px;anchor-name:--p");

        LayOut(page);

        Assert.Equal(top, menu.Location.Y);
    }

    /// <summary>
    /// What is fixed in the window is scrolled by nothing. It takes no menu along that has its anchor on the page, and a menu
    /// that has it there is not taken along by an anchor on the page.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("--a", "top:anchor(--f bottom);left:anchor(right)", 340)]
    [InlineData("--f", "top:anchor(--a bottom);left:anchor(right)", 340)]
    [InlineData("--f", "top:anchor(bottom);left:0", 340)]
    [InlineData("--a", "top:anchor(bottom);left:0", 240)]
    public void An_Anchor_That_Is_Fixed_Is_Scrolled_By_Nothing(string own, string style, int topOnScrolledPage)
    {
        var page = new LayoutTestPage("1024px");
        page.Block.Display = "flow-root";
        LayoutTestPage.Styled(page.Block, "height:300px");
        LayoutTestPage.Styled(page.Block, "width:100px;height:40px;margin-left:50px;anchor-name:--a");
        LayoutTestPage.Styled(page.Block, "position:fixed;left:700px;top:300px;width:100px;height:40px;anchor-name:--f");
        var menu = LayoutTestPage.Styled(page.Block, $"position:fixed;width:120px;height:60px;position-anchor:{own};{style}");
        LayoutTestPage.Styled(page.Block, "height:3000px");

        LayOut(page);

        var window = new PointF(0, 100);
        Assert.Equal(340, menu.Location.Y);
        Assert.Equal(topOnScrolledPage, menu.Location.Y + menu.Anchored!.MoveIn(window, own == "--f" ? new SizeF(window) : default).Height - window.Y);
    }

    /// <summary>A frame has its scroll position on its root element, and what is fixed in it is in the window of that.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("--a", 240)]
    [InlineData("none", 340)]
    public void A_Frame_Is_Scrolled_As_A_Box_Is(string own, int top)
    {
        var page = new LayoutTestPage("1024px");
        var root = Scrolled(page.Root, "", 0, 100, "html");
        LayoutTestPage.Styled(root, "height:300px");
        LayoutTestPage.Styled(root, "height:40px;anchor-name:--a");
        var menu = LayoutTestPage.Styled(root, $"position:fixed;width:120px;height:60px;position-anchor:{own};top:anchor(--a bottom);left:0");
        LayoutTestPage.Styled(root, "height:3000px");

        LayOut(page);

        Assert.Equal(top, menu.Location.Y);
    }

    /// <summary>
    /// A page is drawn as its boxes are scrolled, and a menu on it that has no room next to its button is moved back into
    /// what contains it there. A layout that has nothing scrolled says the same of it, when it is told how far the button had
    /// gone: a host's scripts and the presses of its user go by such a one.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position-area:right;height:160px", 250, 200, "120,200", "120,190")]
    [InlineData("position-area:right;height:160px", 250, 60, "120,330", "120,330")]
    [InlineData("position-area:right;height:160px", 400, 380, "120,200", "120,160")]
    [InlineData("position-area:right span-bottom;height:160px", 250, 60, "120,340", "120,390")]
    [InlineData("position-area:top;height:60px", 250, 200, "10,200", "10,190")]
    [InlineData("position-area:bottom;height:60px", 250, 200, "10,290", "10,290")]
    [InlineData("position-area:bottom span-right;height:120px;position-try-fallbacks:flip-block", 250, 60, "20,270", "20,430")]
    [InlineData("top:0;bottom:0;align-self:anchor-center;left:320px;height:160px", 100, 90, "320,200", "320,150")]
    public void A_Menu_Is_Where_The_Page_Was_Drawn(string style, int down, int scrolled, string inBox, string onPage)
    {
        foreach (bool isInBox in new[] { true, false })
        {
            string expected = isInBox ? inBox : onPage;
            var drawn = Page(isInBox, down, scrolled, style);
            Assert.Equal(expected, FormattableString.Invariant($"{drawn.Location.X},{drawn.Location.Y}"));

            var place = Page(isInBox, down, 0, style);
            var gone = new SizeF(-20, -scrolled);
            place.Anchored!.ScrollTo(default, gone, gone);
            var at = place.Location + place.Anchored.MoveIn(default, gone, gone);
            Assert.Equal(expected, FormattableString.Invariant($"{at.X},{at.Y}"));

            // It goes on from there with its button, and is not moved back again.
            at = place.Location + place.Anchored.MoveIn(default, gone + new SizeF(0, -30), gone);
            Assert.Equal(new PointF(0, drawn.Location.Y - 30), at with { X = 0 });
        }
    }

    /// <summary>
    /// One that the page was drawn with below its button stays there when the button goes on to where neither side has room, and
    /// goes along with it. It is not moved back, as it would be if it were placed there anew.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Menu_Goes_On_From_The_Side_That_It_Was_Drawn_On()
    {
        const string Style = "position-area:top span-right;height:140px;position-try-fallbacks:flip-block";
        var (gone, goneOn) = (new SizeF(-20, -140), new SizeF(-20, -120));
        var place = Page(isInBox: true, down: 250, scrolled: 0, Style, optionInUse: "1");

        place.Anchored!.ScrollTo(default, goneOn, gone);

        Assert.Equal(1, place.Anchored.OptionInUse);
        Assert.Equal(370, place.Location.Y + place.Anchored.MoveIn(default, goneOn, gone).Height);
    }

    /// <summary>
    /// How large a menu is that two insets have between them is for whoever lays out what is in it: down to the end of the box
    /// that contains it, or to that of the page.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("top:anchor(bottom);bottom:0;left:anchor(right)", 250, 200, 210, 3170)]
    [InlineData("top:anchor(bottom);bottom:10px;left:anchor(right);margin-bottom:5px", 250, 200, 195, 3155)]
    [InlineData("top:0;bottom:anchor(top);left:anchor(right)", 250, 200, 50, 250)]
    [InlineData("top:anchor(bottom);bottom:0;left:anchor(right);align-self:start", 250, 200, null, null)]
    [InlineData("top:anchor(bottom);left:anchor(right)", 250, 200, null, null)]
    [InlineData("position-area:right;top:0;bottom:0", 250, 200, null, null)]
    public void Two_Insets_Say_How_Large_A_Menu_Is(string style, int down, int scrolled, int? inBox, int? onPage)
    {
        foreach (bool isInBox in new[] { true, false })
        {
            var gone = new SizeF(-20, -scrolled);
            Assert.Equal(isInBox ? inBox : onPage, Page(isInBox, down, scrolled, style).Anchored!.SizeBetweenInsets(default, default, vertical: true));
            Assert.Equal(isInBox ? inBox : onPage, Page(isInBox, down, 0, style).Anchored!.SizeBetweenInsets(default, gone, vertical: true));
        }
    }

    // A menu that is absolutely positioned, after a list that is scrolled with its button in it, 200 pixels down the page: in a
    // box of 300 pixels that contains it, or on the page itself.
    private static CssBox Page(bool isInBox, int down, int scrolled, string style, string optionInUse = "0")
    {
        var page = new LayoutTestPage("1024px");
        page.Block.Display = "flow-root";
        LayoutTestPage.Styled(page.Block, "height:200px");
        var around = isInBox ? LayoutTestPage.Styled(page.Block, "position:relative;width:600px;height:300px") : page.Block;
        var list = Scrolled(around, "overflow:hidden;width:300px;height:260px", scrolled == 0 ? 0 : 20, scrolled);
        LayoutTestPage.Styled(list, $"width:900px;height:{down}px");
        LayoutTestPage.Styled(list, "width:100px;height:40px;margin-left:40px;anchor-name:--a");
        LayoutTestPage.Styled(list, "height:1000px");
        var menu = Marked(around, "position:absolute;width:120px;position-anchor:--a;" + style, new() { [CssBox.PositionOptionAttr] = optionInUse });
        LayoutTestPage.Styled(menu, "height:20px");
        LayoutTestPage.Styled(page.Block, "height:3000px");

        LayOut(page);
        return menu;
    }

    private static CssBox Scrolled(CssBox parent, string style, int left, int top, string tag = "div") =>
        Marked(parent, style, new() { ["data-broiler-scroll-left"] = left.ToString(), ["data-broiler-scroll-top"] = top.ToString() }, tag);

    private static CssBox Marked(CssBox parent, string style, Dictionary<string, string> attributes, string tag = "div")
    {
        var box = new CssBox(parent, new HtmlTag(tag, false, attributes), new Uri("file:///scrolled-boxes.html")) { Display = "block" };
        LayoutTestPage.Style(box, style);
        return box;
    }

    private static void LayOut(LayoutTestPage page)
    {
        try
        {
            NativeAnchorPlacement.Enabled = true;
            page.Layout();
        }
        finally
        {
            NativeAnchorPlacement.Enabled = false;
        }
    }
}
