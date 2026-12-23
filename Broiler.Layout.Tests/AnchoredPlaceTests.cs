using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// Where an anchor places a box on a page that is not scrolled (<see cref="CssBox.AnchoredPlace"/>): how much room it has
/// there, what it does without any, what its style can say about that, and which anchor a name means.
/// </summary>
/// <remarks>
/// The numbers are Chromium's, measured on the same boxes in a window of 1024 by 768 pixels. Where one of them is on a
/// scrolled page is for <see cref="ScrolledWindowTests"/>.
/// </remarks>
public sealed class AnchoredPlaceTests
{
    private const string Button = "margin-left:200px;width:100px;height:40px;anchor-name:--a";
    private const string Menu = "width:120px;position-anchor:--a;";

    /// <summary>
    /// A menu that goes with the page has all of that for room. A page goes to the end of what is in its flow, with the
    /// margins, and at the least to that of the window. What sticks out of that does not count, and nothing that is
    /// absolutely positioned.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(720, "height:3000px", 760)]
    [InlineData(1200, "height:3000px", 1240)]
    [InlineData(3000, "", 2940)]
    [InlineData(3000, "height:30px", 2940)]
    [InlineData(3000, "height:60px", 3040)]
    [InlineData(720, "", 660)]
    [InlineData(3000, "height:10px;margin-bottom:100px", 3040)]
    [InlineData(3000, "position:absolute;top:0;height:3300px", 2940)]
    [InlineData(3000, "position:relative;top:200px;height:10px", 2940)]
    public void A_Menu_On_The_Page_Has_All_Of_It_For_Room(int down, string after, int top)
    {
        foreach (string style in new[] { "position-area:bottom span-right", "top:anchor(bottom);left:anchor(left)" })
            Assert.Equal($"200,{top},120,60", PlaceOf(style + ";position:absolute;height:60px;position-try-fallbacks:flip-block", down, after: after));
    }

    /// <summary>
    /// In a box that scrolls it has all that this scrolls over, whichever axis that is said of. In any other it has what that
    /// is large, also when there is more in it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position:relative;overflow:hidden;height:300px", 250, "height:400px", 590)]
    [InlineData("position:relative;overflow-y:auto;height:300px", 250, "height:400px", 590)]
    [InlineData("position:relative;overflow:hidden;height:300px", 600, "", 840)]
    [InlineData("position:relative;overflow:hidden;height:300px;padding-bottom:60px", 600, "", 940)]
    [InlineData("position:relative;overflow:hidden;height:300px", 600, "position:relative;top:200px;height:10px", 840)]
    [InlineData("position:relative;overflow:clip;height:300px", 250, "height:400px", 490)]
    [InlineData("position:relative", 200, "", 440)]
    [InlineData("position:relative", 200, "height:30px", 440)]
    [InlineData("position:relative", 200, "height:60px", 540)]
    public void A_Menu_In_A_Box_Has_The_Room_Of_That(string box, int down, string after, int top) =>
        Assert.Equal($"200,{top},120,60", PlaceOf("position:absolute;height:60px;position-area:bottom span-right;position-try-fallbacks:flip-block", down, box, after, 300));

    /// <summary>
    /// One that does not fit next to its anchor is moved back into what contains it, as far as its start is still in there.
    /// Where that can be scrolled on, it sticks out at the end: on the page, in a box that scrolls, and in the window of a page
    /// that goes on.
    /// </summary>
    [Theory(Timeout = 600000)]
    // A box of 300 pixels, with the button 100 or 180 down in it.
    [InlineData("position:relative;height:300px", 180, "absolute;position-area:bottom", "60:190,320 150:190,250 900:190,100")]
    [InlineData("position:relative;height:300px", 180, "absolute;position-area:right", "60:300,270 150:300,225 900:300,100")]
    [InlineData("position:relative;height:300px", 180, "absolute;position-area:right span-bottom", "60:300,280 150:300,250 900:300,100")]
    [InlineData("position:relative;height:300px", 100, "absolute;position-area:top", "60:190,140 150:190,100")]
    [InlineData("position:relative;height:300px", 100, "absolute;position-area:right span-top", "60:300,180 150:300,100")]
    [InlineData("position:relative;height:300px;overflow:hidden", 180, "absolute;position-area:bottom", "150:190,320 900:190,320")]
    [InlineData("position:relative;height:300px;overflow:hidden", 180, "absolute;position-area:right", "500:300,100 900:300,100")]
    [InlineData("position:relative;height:400px;overflow:hidden", 280, "absolute;position-area:right", "500:300,150")]
    // The window, with the button 660 down on a page that goes on, or one that does not.
    [InlineData("", 560, "fixed;position-area:bottom", "60:190,700 150:190,700 900:190,700")]
    [InlineData("", 560, "fixed;position-area:right", "60:300,650 150:300,605 900:300,230")]
    [InlineData("", 560, "fixed;position-area:right span-bottom", "150:300,660")]
    [InlineData("", 0, "fixed;position-area:top", "60:190,40 150:190,0 900:190,0")]
    [InlineData("", 560, "fixed;position-area:bottom", "60:190,700 150:190,618 900:190,0", 0)]
    [InlineData("", 560, "fixed;position-area:right", "60:300,650 150:300,605 900:300,0", 0)]
    [InlineData("", 560, "fixed;position-area:right span-bottom", "150:300,618 900:300,0", 0)]
    [InlineData("", 560, "absolute;position-area:bottom", "150:190,700 900:190,700", 0)]
    [InlineData("", 560, "absolute;position-area:right", "900:300,230", 0)]
    // The same when it is written in a box that does not contain it. What sticks out of that makes the page no longer.
    [InlineData("position:relative;height:300px", 460, "fixed;position-area:bottom", "150:190,600 900:190,0")]
    [InlineData("position:relative;height:300px;transform:translate(0)", 180, "fixed;position-area:bottom", "150:190,250")]
    public void A_Menu_That_Does_Not_Fit_Is_Moved_Back(string box, int down, string style, string expected, int after = 3000)
    {
        Assert.Equal(expected, string.Join(' ', expected.Split(' ').Select(place => place.Split(':')[0]).Select(height =>
            $"{height}:{string.Join(',', PlaceOf($"height:{height}px;position:{style}", down, box, $"height:{after}px", 100).Split(',')[..2])}")));
    }

    /// <summary>
    /// A fixed menu has the window to be in, and all that comes after it there on a page that goes on, wherever it is written:
    /// but for a transformed box, which is what contains it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position:relative;height:200px", 690)]
    [InlineData("position:sticky;top:0;height:200px", 690)]
    [InlineData("position:relative;overflow:hidden;height:200px", 690)]
    [InlineData("position:relative;transform:translate(0);height:200px", 550)]
    public void A_Fixed_Menu_Is_In_The_Window_Wherever_It_Is_Written(string box, int top)
    {
        Assert.Equal($"190,{top},120,150", PlaceOf("position:fixed;height:150px;position-area:bottom", 150, box, above: 500, rest: "height:3000px"));
        Assert.Equal("190,500,120,150", PlaceOf("position:fixed;height:150px;position-area:bottom;position-try-fallbacks:flip-block", 150, box, above: 500, rest: "height:3000px"));
    }

    /// <summary>Across the page there is no end either for what goes with that. What is fixed is kept in the window.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("fixed;position-area:right", "904,290")]
    [InlineData("absolute;position-area:right", "1000,290")]
    [InlineData("fixed;position-area:bottom", "890,340")]
    [InlineData("fixed;left:anchor(right);top:anchor(top)", "1000,300")]
    [InlineData("fixed;position-area:right;justify-self:start;position-try-fallbacks:flip-inline", "780,290")]
    [InlineData("fixed;position-area:right;justify-self:end;position-try-fallbacks:flip-inline", "0,290")]
    public void A_Menu_At_The_Edge_Of_The_Window(string style, string expected) => Assert.Equal(
        expected, string.Join(',', PlaceOf("height:60px;position:" + style, 300, button: "margin-left:900px;width:100px;height:40px;anchor-name:--a", after: "height:3000px").Split(',')[..2]));

    /// <summary>
    /// The style can have it at the start, at the end or in the middle of its room: between two insets, or in an area. When it
    /// is too large it is moved back from there, or goes to the start if that is to be <c>safe</c>. With one inset alone it is
    /// at that.
    /// </summary>
    [Theory(Timeout = 600000)]
    // Between 120 and 390.
    [InlineData("left:anchor(right);top:20px;bottom:10px", "normal:120,120 start:120,100 center:225,100 end:330,100 self-end:330,100 flex-end:330,100 stretch:120,100 safe end:330,120 unsafe end:330,50")]
    [InlineData("left:anchor(right);top:20px", "normal:120,120 center:120,120 end:120,120")]
    // From 200 to 400.
    [InlineData("position-area:right span-bottom", "normal:200,100 start:200,100 center:270,100 end:340,100 safe end:340,200 unsafe end:340,60")]
    [InlineData("position-area:right", "normal:190,100 start:100,100 center:220,100 end:340,100")]
    [InlineData("position-area:right;top:20px", "normal:120,120 anchor-center:190,100 center:230,100 end:340,100")]
    [InlineData("position-area:right;bottom:20px", "normal:320,40 anchor-center:190,100 end:320,100")]
    public void A_Style_Says_Where_In_Its_Room_It_Is(string style, string expected)
    {
        Assert.Equal(expected, string.Join(' ', from place in expected.Split(", ").SelectMany(static all => Places(all))
                                                let alignment = place.Split(':')[0]
                                                select $"{alignment}:{TopOf(alignment, 60)},{TopOf(alignment, 340)}"));

        string TopOf(string alignment, int height) =>
            PlaceOf($"position:absolute;{style};align-self:{alignment};height:{height}px", 100, "position:relative;height:300px", "", 100).Split(',')[1];

        // An alignment can be of two words.
        static IEnumerable<string> Places(string all) => all.Replace("safe end", "safe_end").Split(' ').Select(static place => place.Replace('_', ' '));
    }

    /// <summary>An alignment changes sides with the box. A single auto margin takes up what there is, also less than nothing.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("position-area:bottom;align-self:start", 660)]
    [InlineData("position-area:bottom;align-self:end", 0)]
    [InlineData("position-area:bottom;align-self:center", 330)]
    [InlineData("top:anchor(bottom);bottom:0;left:anchor(left);align-self:start", 660)]
    [InlineData("top:anchor(bottom);bottom:0;left:anchor(left);align-self:end", 0)]
    [InlineData("top:anchor(bottom);bottom:0;left:anchor(left);margin-top:auto", 708)]
    public void An_Alignment_Changes_Sides(string style, int top) =>
        Assert.Equal(top.ToString(), PlaceOf($"position:fixed;height:60px;position-try-fallbacks:flip-block;{style}", 720, after: "height:3000px").Split(',')[1]);

    /// <summary>One between the lines of a grid is moved back into the grid, and not into its part of that.</summary>
    [Fact(Timeout = 600000)]
    public void A_Menu_In_A_Part_Of_A_Grid()
    {
        var page = new LayoutTestPage("600px");
        var grid = LayoutTestPage.Styled(page.Block, "display:grid;position:relative;grid-template-columns:200px 100px 300px;grid-template-rows:150px");
        LayoutTestPage.Styled(grid, "grid-column:2;grid-row:1;anchor-name:--a");
        var menu = LayoutTestPage.Styled(grid, Menu + "position:absolute;height:60px;grid-column:1 / 2;grid-row:1 / 2;position-area:right");

        LayOut(page);

        Assert.Equal("300,45,120,60", LayoutTestPage.Boxes(menu));
    }

    /// <summary>
    /// A name means an anchor in the same tree: each component that a host marks has buttons of its own, and what is in none
    /// does not see them. What a host names itself is there once, and is found from everywhere.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("--a", "0", "0,40")]
    [InlineData("--a", "1", "0,140")]
    [InlineData("--a", null, "0,240")]
    [InlineData("--b", null, "0,7")]
    [InlineData(CssBox.ImplicitAnchorPrefix + "1", "0", "0,140")]
    public void A_Name_Means_An_Anchor_In_The_Same_Tree(string name, string? tree, string expected)
    {
        var page = new LayoutTestPage("600px");
        Add(page.Block, "0", "height:40px;margin-bottom:60px;anchor-name:--a");
        Add(page.Block, "1", $"height:40px;margin-bottom:60px;anchor-name:--a, --b, {CssBox.ImplicitAnchorPrefix}1");
        Add(page.Block, null, "height:40px;anchor-name:--a");
        var menu = Add(page.Block, tree, $"position:absolute;width:120px;height:60px;left:0;top:anchor({name} bottom, 7px)");

        LayOut(page);

        Assert.Equal(expected + ",120,60", LayoutTestPage.Boxes(menu));

        static CssBox Add(CssBox parent, string? tree, string style)
        {
            var attributes = tree is null ? null : new Dictionary<string, string> { ["data-broiler-shadow-scope"] = tree };
            var box = new CssBox(parent, new HtmlTag("div", false, attributes), new Uri("file:///trees.html")) { Display = "block" };
            LayoutTestPage.Style(box, style);
            return box;
        }
    }

    /// <summary>
    /// A box is not shown when the anchor that it goes by is out of sight, in a box that cuts that off and not it. It is
    /// shown when it has nothing to do with the one that its <c>position-anchor</c> names, or when there is none of that name.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position-area:right", true)]
    [InlineData("top:200px;left:anchor(right)", true)]
    [InlineData("top:200px;left:anchor(--a right)", true)]
    [InlineData("align-self:anchor-center;left:300px", true)]
    [InlineData("top:200px;left:anchor(--n right)", false)]
    [InlineData("top:200px;left:300px;width:anchor-size(width)", false)]
    [InlineData("top:200px;left:anchor(--a right);position-anchor:none", false)]
    [InlineData("top:200px;left:anchor(--a right);position-anchor:--n", false)]
    [InlineData("top:200px;left:anchor(right, 300px);position-anchor:--missing", false)]
    [InlineData("position-area:right;position-anchor:--missing", false)]
    [InlineData("position-area:right;position-visibility:always", false)]
    [InlineData("position-area:right", false, "position:absolute;top:100px")]
    [InlineData("position-area:right", true, "", "position:relative")]
    public void A_Box_Is_Hidden_With_Its_Anchor(string style, bool isHidden, string aroundButton = "", string ofClip = "")
    {
        var page = new LayoutTestPage("1024px");
        var clip = LayoutTestPage.Styled(page.Block, "overflow:hidden;height:300px;" + ofClip);
        LayoutTestPage.Styled(LayoutTestPage.Styled(clip, "padding-top:400px;" + aroundButton), Button);
        LayoutTestPage.Styled(page.Block, "height:30px;anchor-name:--n");
        var menu = LayoutTestPage.Styled(ofClip.Length > 0 ? clip : page.Block, Menu + "position:fixed;height:60px;" + style);

        LayOut(page);

        Assert.Equal(isHidden, menu.PositionHidden);
    }

    /// <summary>
    /// Where a menu is, as <c>left,top,width,height</c>, next to a button that is <paramref name="down"/> pixels down in a box
    /// with a style of its own, which is <paramref name="above"/> pixels down the page.
    /// </summary>
    /// <param name="after">The style of what comes after it in the box.</param>
    /// <param name="rest">The style of what comes after the box.</param>
    private static string PlaceOf(string style, int down, string box = "", string after = "", int above = 0, string button = Button, string rest = "")
    {
        var page = new LayoutTestPage("1024px");
        page.Block.Display = "flow-root"; // As the root element is.
        if (above > 0)
            LayoutTestPage.Styled(page.Block, $"height:{above}px");
        var around = LayoutTestPage.Styled(page.Block, box);
        LayoutTestPage.Styled(around, $"height:{down}px");
        LayoutTestPage.Styled(around, button);
        var menu = LayoutTestPage.Styled(around, Menu + style);
        LayoutTestPage.Styled(menu, "height:20px");
        if (after.Length > 0)
            LayoutTestPage.Styled(around, after);
        if (rest.Length > 0)
            LayoutTestPage.Styled(page.Block, rest);

        LayOut(page);

        return LayoutTestPage.Boxes(menu);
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
