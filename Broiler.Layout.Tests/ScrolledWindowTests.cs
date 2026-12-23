using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// Where the boxes of a page are in the window once it is scrolled, by what the layout says of them and without another
/// layout: what sticks to the window (<see cref="CssBox.SticksToWindow"/>), and what an anchor places in it
/// (<see cref="CssBox.Anchored"/>).
/// </summary>
/// <remarks>
/// The numbers are Chromium's, measured on pages with these boxes in a window of 1024 by 768 pixels. What a host scrolled
/// went away with the page, and a menu stayed where it was, as far down the window as it is laid out down the page.
/// </remarks>
public sealed class ScrolledWindowTests
{
    private static readonly Uri BaseUrl = new("file:///scrolled-window.html");

    // ── What sticks ──────────────────────────────────────────────────────────

    /// <summary>
    /// A header 300 pixels down the page goes up with that to the edge of the window, and stays there until its block comes
    /// to an end.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("0px", 2350, "0:300 100:200 299:1 301:0 400:0 2290:0 2700:-400")]
    [InlineData("10px", 2350, "0:300 289:11 291:10 400:10 2290:10 2300:0 2700:-400")]
    [InlineData("10%", 2350, "0:300 200:100 301:76.8 2200:76.8 2240:60")]
    [InlineData("-20px", 2350, "0:300 299:1 310:-10 400:-20 2290:-20")]
    [InlineData("0px", 800, "0:300 400:0 740:0 760:-10 790:-40")]
    [InlineData(null, 2350, "0:300 400:-100")]
    public void A_Header_Sticks_Until_The_End_Of_Its_Block(string? top, int end, string expected)
    {
        var page = Page();
        var header = Box(Box(page, 0, 300, 1024, end - 300), 0, 300, 1024, 50);
        header.Position = "sticky";
        header.Top = top!;

        Assert.Equal(expected, Tops(page, header, expected));
    }

    /// <summary>At the bottom of the window it is there from the beginning, and goes up with the page once that has come to where the box is.</summary>
    [Fact(Timeout = 600000)]
    public void A_Footer_Sticks_To_The_Bottom()
    {
        const string Expected = "0:718 400:718 1581:718 1583:717 1700:600 2300:0 2700:-400";
        var page = Page();
        var footer = Box(Box(page, 0, 300, 1024, 2550), 0, 2300, 1024, 50);
        footer.Position = "sticky";
        footer.Bottom = "0";

        Assert.Equal(Expected, Tops(page, footer, Expected));
    }

    /// <summary>Both sides hold it, and where a box is taller than the window the top wins.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(1300, 50, 2350, "0:718 540:718 600:700 1290:10 1310:0 2290:0 2320:-20")]
    [InlineData(300, 900, 3200, "0:300 100:200 400:0 2320:-20")]
    public void Both_Sides_Hold_A_Box(int top, int height, int end, string expected)
    {
        var page = Page();
        var box = Box(Box(page, 0, 300, 1024, end - 300), 0, top, 1024, height);
        (box.Position, box.Top, box.Bottom) = ("sticky", "0", "0");

        Assert.Equal(expected, Tops(page, box, expected));
    }

    /// <summary>One that sticks in another one is taken along by that, and sticks further within it.</summary>
    [Fact(Timeout = 600000)]
    public void One_Sticks_In_Another()
    {
        const string OfOuter = "0:300 290:10 310:0 1290:0 1310:-10 1500:-200 1640:-340 1690:-390";
        const string OfInner = "0:300 290:20 310:20 1290:20 1310:20 1500:20 1640:10 1690:-40";
        var page = Page();
        var outer = Box(Box(page, 0, 300, 1024, 1400), 0, 300, 1024, 400);
        (outer.Position, outer.Top) = ("sticky", "0");
        var inner = Box(outer, 0, 300, 1024, 50);
        (inner.Position, inner.Top) = ("sticky", "20px");

        Assert.Equal(OfOuter, Tops(page, outer, OfOuter));
        Assert.Equal(OfInner, Tops(page, inner, OfInner, takenAlongBy: outer));
    }

    /// <summary>A margin holds nothing at the edge of the window, but the box does not leave the room that its block has within its margins.</summary>
    [Fact(Timeout = 600000)]
    public void Its_Margins_Stay_In_The_Block()
    {
        const string Expected = "0:320 299:21 400:0 2290:0 2700:-380";
        var page = Page();
        var header = Box(Box(page, 0, 300, 1024, 2100), 0, 320, 1024, 50);
        (header.Position, header.Top, header.MarginTop, header.MarginBottom) = ("sticky", "0", "20px", "30px");

        Assert.Equal(Expected, Tops(page, header, Expected));
    }

    /// <summary>Across the page it goes by the other two insets, and by them alone.</summary>
    [Fact(Timeout = 600000)]
    public void A_Box_Sticks_Across_The_Page()
    {
        var page = Page();
        var block = Box(page, 0, 100, 3000, 2000);
        var left = Box(block, 300, 200, 200, 50);
        (left.Position, left.Left, left.Top) = ("sticky", "10px", "20px");
        var right = Box(block, 2000, 100, 200, 50);
        (right.Position, right.Right) = ("sticky", "0");
        CssBox.RunStickyPositioning(page);

        Assert.Equal(new PointF(300, 200), PlaceOf(left, 0, 0));
        Assert.Equal(new PointF(200, 100), PlaceOf(left, 100, 100));
        Assert.Equal(new PointF(10, 150), PlaceOf(left, 400, 50));
        Assert.Equal(new PointF(10, 20), PlaceOf(left, 400, 400));
        Assert.Equal(new PointF(10, -10), PlaceOf(left, 1976, 2060));
        Assert.Equal([824f, 824f, 824f, 24f], new[] { 0, 100, 1100, 1976 }.Select(x => PlaceOf(right, x, 0).X).ToArray());
    }

    /// <summary>
    /// Only a box that sticks to the window is moved with that. One in a box or a frame that scrolls is where that has it,
    /// and one in a box that is fixed stays with this. What the page's own elements have for their <c>overflow</c> is the
    /// window's, unless both have one. A box that cuts off what is too wide for it scrolls down as well.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "", "", "static", true)]
    [InlineData("", "", "overflow: clip", "static", true)]
    [InlineData("", "", "overflow-x: clip", "static", true)]
    [InlineData("", "", "overflow: hidden", "static", false)]
    [InlineData("", "", "overflow: auto", "static", false)]
    [InlineData("", "", "overflow-x: hidden", "static", false)]
    [InlineData("", "", "overflow-y: scroll", "static", false)]
    [InlineData("", "", "", "absolute", true)]
    [InlineData("", "", "", "fixed", false)]
    [InlineData("overflow: hidden", "", "", "static", true)]
    [InlineData("", "overflow: auto", "", "static", true)]
    [InlineData("", "overflow-x: hidden", "", "static", true)]
    [InlineData("overflow: hidden", "overflow: hidden", "", "static", false)]
    [InlineData("overflow-x: hidden", "overflow-x: hidden", "", "static", false)]
    public void Only_What_Sticks_To_The_Window_Is_Moved_With_It(string ofRoot, string ofBody, string overflow, string position, bool sticks)
    {
        var page = Page();
        var html = With(Box(page, 0, 0, 1024, 3000, "html"), ofRoot);
        var body = With(Box(html, 0, 0, 1024, 3000, "body"), ofBody);
        var around = With(Box(body, 0, 300, 1024, 2000), overflow);
        around.Position = position;
        var header = Box(around, 0, 300, 1024, 50);
        (header.Position, header.Top) = ("sticky", "0");

        CssBox.RunStickyPositioning(page);

        Assert.Equal(sticks, header.SticksToWindow is not null);
        header.Position = "relative";
        CssBox.RunStickyPositioning(page);
        Assert.Null(header.SticksToWindow);

        static CssBox With(CssBox box, string declaration)
        {
            if (declaration.Split(": ") is [var property, var value])
                CssUtils.SetPropertyValue(box, property, value);
            return box;
        }
    }

    /// <summary>
    /// The heading of a table sticks as a group of rows, as a row and as a cell, until the table comes to an end. Rows and groups
    /// have no box of their own, and stick by where the table has them.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("table-header-group")]
    [InlineData("table-row")]
    [InlineData("table-cell")]
    public void The_Heading_Of_A_Table_Sticks(string display)
    {
        const string Expected = "0:300 299:1 301:0 1300:0 1310:-10 1400:-100";
        var page = new LayoutTestPage("1024px");
        LayoutTestPage.Styled(page.Block, "height:300px");
        var table = LayoutTestPage.Styled(page.Block, "display:table;width:600px;border-spacing:0");
        var cell = AddRow("table-header-group", 40);
        AddRow("table-row-group", 1000);
        LayoutTestPage.Styled(page.Block, "height:3000px");
        var sticky = cell;
        while (sticky.Display != display)
            sticky = sticky.ParentBox!;
        (sticky.Position, sticky.Top) = ("sticky", "0");
        page.Layout();
        CssBox.RunStickyPositioning(page.Root);

        Assert.Equal(Expected, Each(Expected, scroll =>
            FormattableString.Invariant($"{cell.Location.Y + sticky.SticksToWindow!.Value.MoveIn(new PointF(0, scroll), default).Height - scroll}")));

        CssBox AddRow(string group, int height) => LayoutTestPage.Styled(
            LayoutTestPage.Styled(LayoutTestPage.Styled(table, "display:" + group), "display:table-row"), $"display:table-cell;padding:0;height:{height}px");
    }

    /// <summary>What is absolute in a box that sticks is placed by that, as a menu below a header is, and not by the page.</summary>
    [Fact(Timeout = 600000)]
    public void A_Box_That_Sticks_Holds_Absolute_Boxes()
    {
        var page = Page();
        var header = Box(page, 0, 300, 1024, 50);
        header.Position = "sticky";
        Box(header, 200, 310, 50, 20).AnchorName = "--button";
        var menu = Box(header, 0, 0, 100, 80);
        (menu.Position, menu.PositionAnchor, menu.Left, menu.Top) = ("absolute", "--button", "anchor(right)", "100%");

        Place(page);

        Assert.Equal(new PointF(250, 350), menu.Location);
    }

    // ── What an anchor places ────────────────────────────────────────────────

    /// <summary>
    /// The menu of a button goes with that when the page is scrolled, on all sides of it. Beside the button it is in the
    /// middle of that, as far as the window lets it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("bottom", 600, "0:290,640 100:290,540 400:290,240 645:290,-5 700:290,-60")]
    [InlineData("bottom span-right", 600, "0:300,640 400:300,240 645:300,-5")]
    [InlineData("top", 600, "0:290,540 400:290,140 639:290,-39 645:290,-45")]
    [InlineData("right", 600, "400:400,190 580:400,10 600:400,0 620:400,-20 639:400,-39 700:400,-100")]
    [InlineData("right span-top", 600, "400:400,180 560:400,20 580:400,0 600:400,0 620:400,-20 700:400,-100")]
    [InlineData("center", 600, "400:290,190 580:290,10 600:290,0 620:290,-20 700:290,-100")]
    [InlineData("right", 720, "0:400,708 5:400,705 10:400,700 60:400,650")]
    [InlineData("right", 1500, "0:400,1480 700:400,780 760:400,720 790:400,700 1400:400,90 1500:400,0 1545:400,-45")]
    public void A_Menu_Goes_With_Its_Button(string area, int down, string expected)
    {
        var (page, _, menu) = Menu(down);
        menu.PositionArea = area;

        Place(page);

        Assert.Equal(expected, Places(menu, expected));
    }

    /// <summary>With <c>anchor()</c> it does on the axes that this is for. On the other one it is where the window has it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("anchor(bottom)", null, "100px", "0:100,640 400:100,240 645:100,-5")]
    [InlineData("calc(anchor(bottom) + 8px)", null, "anchor(left)", "0:300,648 400:300,248")]
    [InlineData(null, "anchor(top)", "anchor(right)", "0:400,540 400:400,140 645:400,-105")]
    [InlineData("100px", null, "anchor(right)", "0:400,100 400:400,100 645:400,100")]
    public void A_Function_Holds_One_Axis(string? top, string? bottom, string left, string expected)
    {
        var (page, _, menu) = Menu(600);
        (menu.Top, menu.Bottom, menu.Left) = (top ?? "auto", bottom ?? "auto", left);

        Place(page);

        Assert.Equal(expected, Places(menu, expected));
    }

    /// <summary>
    /// It is its <c>position-anchor</c> that a box goes with. Without one it stays in the window, where a function with a name
    /// has put it, and so does one next to an anchor that is fixed there itself.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(null, "static", "0:300,640 400:300,640")]
    [InlineData("--other", "static", "0:300,640 400:300,240")]
    [InlineData("--button", "fixed", "0:300,640 400:300,640")]
    public void A_Box_Without_An_Anchor_On_The_Page_Stays_In_The_Window(string? anchor, string position, string expected)
    {
        var (page, button, menu) = Menu(600);
        Box(page, 0, 100, 100, 40).AnchorName = "--other";
        button.Position = position;
        menu.PositionAnchor = anchor!;
        (menu.Top, menu.Left) = ("anchor(--button bottom)", "anchor(--button left)");

        Place(page);

        Assert.Equal(expected, Places(menu, expected, isAnchorOnPage: position != "fixed"));
    }

    /// <summary>
    /// A menu changes sides when it does not fit where it is, and stays there for as long as it fits: also when the page is
    /// scrolled back.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("bottom span-right", "flip-block")]
    [InlineData("bottom span-right", "top span-right")]
    [InlineData("bottom span-right", "--missing, --above")]
    [InlineData(null, "flip-block")]
    [InlineData(null, "--above-by-function")]
    public void A_Menu_Changes_Sides(string? area, string fallbacks)
    {
        const string Expected = "0:300,660 20:300,640 60:300,600 400:300,260 700:300,60 725:300,35 400:300,360 40:300,620 0:300,660";
        var (page, _, menu) = Menu(720);
        if (area is not null)
            menu.PositionArea = area;
        else
            (menu.Top, menu.Left) = ("anchor(bottom)", "anchor(left)");
        menu.PositionTryFallbacks = fallbacks;

        Place(page);

        Assert.Equal(Expected, Places(menu, Expected));
    }

    /// <summary>One that fits on no side stays where it is. Its margin changes sides with it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("bottom", "flip-block", 500, "0px", "0:290,220 200:290,20 300:290,0 400:290,0 500:290,260 700:290,60 600:290,160 400:290,360 300:290,460 200:290,20")]
    [InlineData("bottom", "flip-block", 60, "8px", "0:290,652 60:290,592 700:290,68 720:290,48")]
    [InlineData("bottom right", "flip-block, flip-inline, flip-block flip-inline", 60, "0px", "0:400,660 100:400,560 700:400,60")]
    public void A_Menu_That_Fits_Nowhere_Stays(string area, string fallbacks, int height, string margin, string expected)
    {
        var (page, _, menu) = Menu(720, height);
        (menu.PositionArea, menu.PositionTryFallbacks, menu.MarginTop) = (area, fallbacks, margin);

        Place(page);

        Assert.Equal(expected, Places(menu, expected));
    }

    /// <summary>A host that has new markup says which side the menu was on.</summary>
    [Fact(Timeout = 600000)]
    public void The_Side_In_Use_Can_Be_Given()
    {
        var (page, _, menu) = Menu(720, attributes: new() { [CssBox.PositionOptionAttr] = "1" });
        (menu.PositionArea, menu.PositionTryFallbacks) = ("top", "bottom");

        Place(page);

        // Below the button there is room as well now, and it was there.
        Assert.Equal("400:290,360 700:290,60", Places(menu, "400:290,360 700:290,60"));
        Assert.Equal(1, menu.Anchored!.OptionInUse);
    }

    /// <summary>
    /// A size that a style gives is that also where the page is laid out with no room for it: next to a button below the
    /// window. A box without content was as low as what was left there, which was nothing.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Size_Is_Kept_Without_Any_Room()
    {
        var (page, _, menu) = Menu(1500, hasContent: false);
        (menu.PositionArea, menu.Width, menu.Height) = ("bottom", "120px", "60px");

        Place(page);

        Assert.Equal(new RectangleF(290, 1540, 120, 60), menu.Bounds);
        Assert.Equal("1400:290,140", Places(menu, "1400:290,140"));
    }

    /// <summary>
    /// What a style says for when there is no such anchor holds also when there is none at all, and what would be in the
    /// middle of one is between its insets.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Page_Without_Anchors()
    {
        var page = Page();
        var menu = Box(page, 0, 0, 120, 60);
        (menu.Position, menu.Top, menu.JustifySelf, menu.Left, menu.Right) = ("fixed", "anchor(--menu bottom, 33px)", "anchor-center", "0", "0");
        Box(menu, 0, 0, 50, 20);

        Place(page);

        Assert.Equal(new PointF(452, 33), menu.Location);
        Assert.Equal("400:452,33", Places(menu, "400:452,33", isAnchorOnPage: false));
    }

    /// <summary>
    /// A box that a transformed one holds is not in the window, and goes with the page. The layout has nothing to say of it. One
    /// on the page itself goes with that as well, unless its anchor goes another way.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("absolute", "none", false)]
    [InlineData("fixed", "translate(0)", null)]
    [InlineData("fixed", "none", true)]
    public void Only_What_Is_In_The_Window_Is_Placed_Anew(string position, string transform, bool? isInWindow)
    {
        var page = Page();
        var around = Box(page, 0, 0, 1024, 3000);
        around.Transform = transform;
        var button = Box(around, 300, 600, 100, 40);
        button.AnchorName = "--button";
        var menu = Box(around, 0, 0, 120, 60);
        (menu.Position, menu.PositionAnchor, menu.PositionArea) = (position, "--button", "bottom");
        Box(menu, 0, 0, 50, 20);

        Place(page);

        Assert.Equal(new PointF(290, 640), menu.Location);
        Assert.Equal(isInWindow, menu.Anchored?.IsInWindow);
    }

    /// <summary>
    /// The menu of a button in a header that sticks goes with that also when it is on the page, on the axes that the button has
    /// it on, and only by a <c>position-anchor</c>. It does so in the block of the header as well, at the end of which it can
    /// change sides, and is there then also after a new layout.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("position-area:bottom span-right", "0:340 299:41 400:40 700:40 2280:40 400:40 0:340")]
    [InlineData("top:anchor(bottom);left:20px", "0:340 299:41 400:40 700:40 2280:40 400:40 0:340")]
    [InlineData("top:360px;left:anchor(right)", "0:360 299:61 400:-40 700:-340")]
    [InlineData("top:anchor(--button bottom);left:20px;position-anchor:none", "0:340 299:41 400:-60 700:-360")]
    [InlineData("position-area:bottom span-right", "0:340 400:40 2280:40 2320:20 2340:0 400:40", true)]
    [InlineData("position-area:bottom span-right;position-try-fallbacks:flip-block", "0:340 400:40 700:40 2280:-60 400:-60 0:340", true)]
    [InlineData("position-area:bottom span-right;position-try-fallbacks:flip-block", "2280:-60 400:-60 0:340 400:40", true, "1")]
    public void A_Menu_On_The_Page_Goes_With_A_Header_That_Sticks(string style, string expected, bool isInBlock = false, string optionInUse = "0")
    {
        var page = Page();
        var block = Box(page, 0, 300, 1024, 2050);
        block.Position = isInBlock ? "relative" : "static";
        var header = Box(block, 0, 300, 1024, 50);
        (header.Position, header.Top) = ("sticky", "0");
        Box(header, 200, 300, 100, 40).AnchorName = "--button";
        var menu = Box(isInBlock ? block : page, 0, 0, 120, 60, attributes: new() { [CssBox.PositionOptionAttr] = optionInUse });
        LayoutTestPage.Style(menu, "position:absolute;position-anchor:--button;" + style);
        Box(menu, 0, 0, 50, 20);

        Place(page);

        Assert.Equal(expected, Each(expected, scroll =>
        {
            var (corner, moved) = (new PointF(0, scroll), header.SticksToWindow!.Value.MoveIn(new PointF(0, scroll), default));
            menu.Anchored!.ScrollTo(corner, moved);
            return FormattableString.Invariant($"{menu.Location.Y + menu.Anchored.MoveIn(corner, moved).Height - scroll}");
        }));
    }

    // ── The pages ────────────────────────────────────────────────────────────

    /// <summary>A page with a button of 100 by 40 pixels, 300 pixels to the right, and its menu, which is 120 pixels wide.</summary>
    private static (CssBox Page, CssBox Button, CssBox Menu) Menu(int down, int height = 60, bool hasContent = true, Dictionary<string, string>? attributes = null)
    {
        var page = Page();
        var button = Box(Box(page, 0, 0, 1024, 5000), 300, down, 100, 40);
        button.AnchorName = "--button";
        var menu = Box(page, 0, 0, 120, height, attributes: attributes);
        (menu.Position, menu.PositionAnchor) = ("fixed", "--button");
        if (hasContent)
            Box(menu, 0, 0, 50, 20);
        return (page, button, menu);
    }

    private static CssBox Page()
    {
        var page = new CssBox(null!, null, BaseUrl) { LayoutEnvironment = new Window(), Display = "block", Size = new SizeF(1024, 5000) };
        return page;
    }

    private static CssBox Box(CssBox parent, float x, float y, float width, float height, string tag = "div", Dictionary<string, string>? attributes = null) =>
        new(parent, new HtmlTag(tag, false, attributes), BaseUrl) { Location = new PointF(x, y), Size = new SizeF(width, height), Display = "block" };

    private static void Place(CssBox page)
    {
        try
        {
            NativeAnchorPlacement.Enabled = true;
            NativeAnchorPlacement.PositionTryRules = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["--above"] = new Dictionary<string, string> { ["position-area"] = "top span-right" },
                ["--above-by-function"] = new Dictionary<string, string> { ["top"] = "auto", ["bottom"] = "anchor(top)" },
            };
            CssBox.RunStickyPositioning(page);
            CssBox.RunNativeAnchorPlacement(page);
        }
        finally
        {
            (NativeAnchorPlacement.Enabled, NativeAnchorPlacement.PositionTryRules) = (false, null);
        }
    }

    /// <summary>How far down the window <paramref name="box"/> is wherever <paramref name="places"/> has the page scrolled to: "0:300 400:0".</summary>
    private static string Tops(CssBox page, CssBox box, string places, CssBox? takenAlongBy = null)
    {
        CssBox.RunStickyPositioning(page);
        return Each(places, scroll =>
        {
            var along = takenAlongBy?.SticksToWindow?.MoveIn(new PointF(0, scroll), default) ?? default;
            float top = box.Location.Y + (along + (box.SticksToWindow?.MoveIn(new PointF(0, scroll), along) ?? default)).Height - scroll;
            return FormattableString.Invariant($"{Math.Round(top, 2)}");
        });
    }

    private static PointF PlaceOf(CssBox box, float x, float y)
    {
        var move = box.SticksToWindow!.Value.MoveIn(new PointF(x, y), default);
        return new PointF(box.Location.X + move.Width - x, box.Location.Y + move.Height - y);
    }

    /// <summary>The same for a menu, with how far it is across the window, each place after the one before it.</summary>
    /// <param name="isAnchorOnPage">Whether its anchor goes with the page, and does not stay in the window.</param>
    private static string Places(CssBox menu, string places, bool isAnchorOnPage = true) => Each(places, scroll =>
    {
        var (corner, moved) = (new PointF(0, scroll), isAnchorOnPage ? default : new SizeF(0, scroll));
        menu.Anchored!.ScrollTo(corner, moved);
        var move = menu.Anchored.MoveIn(corner, moved);
        return FormattableString.Invariant($"{menu.Location.X + move.Width},{menu.Location.Y + move.Height - scroll}");
    });

    private static string Each(string places, Func<float, string> placeAt) =>
        string.Join(' ', places.Split(' ').Select(place => place.Split(':')[0]).Select(scroll => $"{scroll}:{placeAt(float.Parse(scroll))}"));

    /// <summary>A window of 1024 by 768 pixels. The boxes have no text.</summary>
    private sealed class Window : ILayoutEnvironment
    {
        private static readonly Broiler.Graphics.Text.ILayoutFont TheFont = new Font();
        public Broiler.Graphics.Text.ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => TheFont;
        public SizeF MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text) => SizeF.Empty;
        public void MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth) => (charFit, charFitWidth) = (0, 0);
        public double GetWhitespaceWidth(Broiler.Graphics.Text.ILayoutFont font) => 0;
        public ImageIntrinsics GetImageIntrinsics(object imageHandle) => default;
        public Broiler.Graphics.Color.BColor ParseColor(string value) => default;
        public void RequestRefresh(bool relayout) { }
        public SizeF ViewportSize => new(1024, 768);
        public PointF RootLocation => PointF.Empty;
        public SizeF ActualSize { get; set; }
        public bool AvoidGeometryAntialias => false;
        public SizeF PageSize => new(99999, 99999);
        public int MarginTop => 0;
        public void ReportLayoutError(string message, Exception? exception = null) { }
        public bool AvoidAsyncImagesLoading => true;
        public bool AvoidImagesLateLoading => true;
        public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => null!;
        public string FormatListMarker(int number, string style) => string.Empty;
    }

    private sealed class Font : Broiler.Graphics.Text.ILayoutFont
    {
        public double Size => 12;
        public double Height => 16;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
