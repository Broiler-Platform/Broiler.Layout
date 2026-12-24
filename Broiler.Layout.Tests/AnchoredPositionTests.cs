using System.Drawing;
using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.Layout.Tests;

/// <summary>
/// Where a menu is that an anchor places, while a host scrolls the page without another layout
/// (<see cref="AnchoredPosition"/>). The numbers are Chromium 159's, in a window of 1024×768px. The menu is 200×60px, and
/// fixed in the window; its button is 120×40px, and on the page.
/// </summary>
public sealed class AnchoredPositionTests
{
    private const string Content = "<div style='height:20px'></div>";

    private static string Tall(int height) => $"<div style='height:{height}px'></div>";

    private static string Button(string style = "margin-left:100px") => $"<div style='width:120px;height:40px;anchor-name:--b;{style}'></div>";

    private static string Menu(string style, string content = Content) =>
        $"<div id='m' style='position:fixed;position-anchor:--b;width:200px;height:60px;{style}'>{content}</div>";

    private static CssBox LayOut(string markup, string rules = "", bool placed = true) =>
        Boxes(Page(markup, rules, placed)).First(static box => box.PositionAnchor != "auto" || box.PositionTryFallbacks != "none");

    private static CssBox Page(string markup, string rules = "", bool placed = true)
    {
        var page = new LayoutTestPage("1024px");
        MarkupBoxes.Add(page.Block, markup);
        try
        {
            NativeAnchorPlacement.Enabled = placed;
            NativeAnchorPlacement.PositionTryRules = PositionTryRule.Parse(rules);
            page.Layout();
        }
        finally
        {
            NativeAnchorPlacement.Enabled = false;
            NativeAnchorPlacement.PositionTryRules = null;
        }

        return page.Root;
    }

    private static IEnumerable<CssBox> Boxes(CssBox box) => box.Boxes.SelectMany(Boxes).Prepend(box);

    /// <summary>Where the menu is in the window, on one axis, as the page is scrolled to one of <paramref name="scrolls"/> after the other.</summary>
    private static string InWindow(CssBox menu, string scrolls, bool vertical = true)
    {
        Assert.NotNull(menu.Anchored);
        int? place = null;
        return string.Join(' ', scrolls.Split(' ').Select(scroll =>
        {
            float at = float.Parse(scroll, CultureInfo.InvariantCulture);
            var shift = menu.Anchored.ShiftWith(vertical ? new SizeF(0, -at) : new SizeF(-at, 0), ref place);
            return LayoutTestPage.Rounded(vertical ? menu.Location.Y + shift.Height : menu.Location.X + shift.Width);
        }));
    }

    /// <summary>
    /// A menu next to its button goes along with that. One that is centred on it is kept in the window, as far as the button
    /// is in that, and so is one before it, which needs room there.
    /// </summary>
    [Theory]
    [InlineData("position-area:bottom span-right", 600, "0 200 400 700", "640 440 240 -60")]
    [InlineData("position-area:bottom span-right", 1200, "420 480 540", "820 760 700")]
    [InlineData("position-area:top span-right", 600, "0 530 540 550 600 620 660", "540 10 0 0 0 -20 -60")]
    [InlineData("position-area:right span-bottom", 1200, "420 480 540", "780 720 660")]
    [InlineData("position-area:right span-top", 600, "0 570 580 590 610 650", "580 10 0 0 -10 -50")]
    [InlineData("position-area:right", 600, "0 570 590 600 610 620 660", "590 20 0 0 -10 -20 -60")]
    [InlineData("position-area:right", 1200, "400 430 460 470 480 490 500", "780 750 720 710 708 700 690")]
    [InlineData("position-area:center", 600, "0 570 590 600 620 640", "590 20 0 0 -20 -40")]
    [InlineData("position-area:span-all", 600, "0 590 610 640", "590 0 -10 -40")]
    [InlineData("position-area:right;height:900px", 600, "0 300 600 900", "170 0 0 -300")]
    public void In_An_Area(string style, int before, string scrolls, string expected) =>
        Assert.Equal(expected, InWindow(LayOut(Tall(before) + Button() + Menu(style) + Tall(3000)), scrolls));

    [Theory]
    [InlineData("position-area:bottom span-right;margin-top:8px", "0 400", "648 248")]
    [InlineData("position-area:top span-right;margin-bottom:8px", "0 400", "532 132")]
    [InlineData("position-area:bottom span-right;top:10px;left:5px", "0 400", "650 250")]
    [InlineData("position-area:top span-right;bottom:10px;left:5px", "0 400 540 580", "530 130 -10 -50")]
    [InlineData("position-area:right;top:30px;bottom:50px;left:5px", "0 560 580 600 620", "590 30 30 30 10")]
    [InlineData("position-area:bottom span-right;margin-top:auto;margin-bottom:auto;top:0;bottom:0", "0 400 660", "640 240 -20")]
    public void In_An_Area_With_Margins_And_Insets(string style, string scrolls, string expected) =>
        Assert.Equal(expected, InWindow(LayOut(Tall(600) + Button() + Menu(style) + Tall(3000)), scrolls));

    /// <summary>On a page that is scrolled across.</summary>
    [Theory]
    [InlineData("position-area:bottom", 500, "0 400 455 465 480 500 540 600 640", "460 60 5 0 0 0 -40 -100 -140")]
    [InlineData("position-area:bottom", 1200, "0 200 250 300 340 400", "1120 920 870 824 820 760")]
    [InlineData("position-area:bottom span-left", 500, "0 400 440 480 560 640", "420 20 0 0 -60 -140")]
    [InlineData("top:30px;left:anchor(left)", 500, "0 400", "500 100")]
    [InlineData("top:anchor(bottom);left:40px", 500, "0 400", "40 40")]
    [InlineData("top:30px;justify-self:anchor-center", 500, "0 400 500", "460 60 0")]
    public void Across(string style, int before, string scrolls, string expected)
    {
        var menu = LayOut($"<div style='width:3000px'>{Tall(100)}{Button($"margin-left:{before}px")}{Menu(style)}{Tall(3000)}</div>");

        Assert.Equal(expected, InWindow(menu, scrolls, vertical: false));
    }

    /// <summary>With insets, the menu goes along on the axes that the anchor gives it one on.</summary>
    [Theory]
    [InlineData("top:anchor(bottom);left:anchor(left)", 600, "0 200 400", "640 440 240")]
    [InlineData("top:calc(anchor(bottom) + 8px);left:anchor(left)", 600, "0 200 400", "648 448 248")]
    [InlineData("top:anchor(--b bottom);left:anchor(--b left)", 600, "0 400", "640 240")]
    [InlineData("top:30px;left:anchor(left)", 600, "0 400", "30 30")]
    [InlineData("bottom:anchor(top);left:anchor(left)", 600, "0 530 550 580 600 660", "540 10 -10 -40 -60 -120")]
    [InlineData("bottom:anchor(top);left:anchor(left)", 1200, "0 380 420 440 480", "1140 760 720 700 660")]
    [InlineData("align-self:anchor-center;left:anchor(right)", 600, "0 580 590 600 610 640 660", "590 10 0 0 0 0 0")]
    [InlineData("align-self:anchor-center;left:anchor(right)", 1200, "400 440 470 480 500", "708 708 708 708 690")]
    [InlineData("top:anchor(bottom);right:0;bottom:0;left:0;margin-top:auto;margin-bottom:auto", 600, "0 100 400", "674 624 474")]
    public void By_Insets(string style, int before, string scrolls, string expected) =>
        Assert.Equal(expected, InWindow(LayOut(Tall(before) + Button() + Menu(style) + Tall(3000)), scrolls));

    /// <summary>
    /// <c>align-self</c> has the menu at the start, at the end or in the middle of its room while that changes. When there is too
    /// little it is moved back into the window, and to the start of its room only if it is to be <c>safe</c>.
    /// </summary>
    [Theory]
    [InlineData("position-area:right span-bottom;align-self:end", "708 708 708 708 708 708")]
    [InlineData("position-area:right span-bottom;align-self:end;height:400px", "368 368 368 368 368 368")]
    [InlineData("position-area:right span-bottom;align-self:safe end;height:400px", "600 400 368 368 368 368")]
    [InlineData("position-area:right span-bottom;align-self:center", "654 554 454 374 364 304")]
    [InlineData("position-area:right span-top;align-self:start", "0 0 0 0 0 -100")]
    [InlineData("position-area:right center;align-self:end", "580 380 180 20 0 -100")]
    [InlineData("top:anchor(bottom);bottom:10px;left:anchor(left);align-self:end", "698 698 698 698 698 698")]
    [InlineData("top:anchor(bottom);bottom:10px;left:anchor(left);align-self:center", "669 569 469 389 379 319")]
    [InlineData("top:10px;bottom:anchor(top);left:anchor(left);align-self:end", "540 340 140 0 0 0")]
    [InlineData("top:10px;bottom:anchor(top);left:anchor(left);align-self:start", "10 10 10 10 10 10")]
    [InlineData("top:anchor(bottom);bottom:10px;left:anchor(left);margin-top:auto", "698 698 698 698 698 698")]
    public void Aligned_In_Its_Room(string style, string expected) =>
        Assert.Equal(expected, InWindow(LayOut(Tall(600) + Button() + Menu(style) + Tall(3000)), "0 200 400 560 580 700"));

    [Theory]
    [InlineData("position-area:bottom span-right;justify-self:end", "824 824 824")]
    [InlineData("position-area:bottom span-right;justify-self:center", "662 562 437")]
    [InlineData("position-area:bottom span-left;justify-self:start", "0 0 0")]
    [InlineData("top:30px;left:anchor(right);right:20px;justify-self:end", "804 804 804")]
    public void Aligned_Across_The_Page(string style, string expected)
    {
        var menu = LayOut($"<div style='width:3000px'>{Tall(100)}{Button("margin-left:500px")}{Menu(style)}{Tall(3000)}</div>");

        Assert.Equal(expected, InWindow(menu, "0 200 450", vertical: false));
    }

    /// <summary>The start is on the right where text runs from right to left, and there a menu that is too wide stays.</summary>
    [Theory]
    [InlineData("justify-self:start", 600, 200)]
    [InlineData("justify-self:end", 200, 600)]
    [InlineData("justify-self:self-start", 200, 200)]
    [InlineData("justify-self:left", 200, 200)]
    [InlineData("justify-self:start;width:1500px", -700, 200)]
    [InlineData("justify-self:center;width:1500px", -700, 200)]
    public void The_Start_Is_Where_Text_Begins(string style, float fromRight, float fromLeft)
    {
        Assert.Equal((fromRight, fromLeft), (LeftOf("rtl"), LeftOf("ltr")));

        float LeftOf(string direction) => LayOut($"<div style='position:relative;direction:{direction};width:600px;height:300px;margin-left:200px'>{Tall(100)}{Button()}"
            + $"{Menu($"position:absolute;direction:ltr;position-area:bottom span-all;{style}")}</div>{Tall(3000)}").Location.X;
    }

    /// <summary>
    /// In a box that scrolls it can go over the end, which is on the left where text runs from right to left. In any other, and
    /// at the start, it is moved back.
    /// </summary>
    [Theory]
    [InlineData("position-area:left", 50, "ltr", 200, 200)]
    [InlineData("position-area:left", 50, "rtl", 200, 50)]
    [InlineData("position-area:bottom span-left", 50, "rtl", 200, 170)]
    [InlineData("position-area:bottom center", 0, "rtl", 200, 160)]
    [InlineData("position-area:right", 430, "ltr", 600, 750)]
    [InlineData("position-area:right", 430, "rtl", 600, 600)]
    public void In_A_Box_That_Scrolls_It_Can_Go_Over_The_End(string style, int before, string direction, float inBox, float inScroller)
    {
        Assert.Equal((inBox, inScroller), (LeftOf("visible"), LeftOf("auto")));

        float LeftOf(string overflow) => LayOut($"<div style='position:relative;overflow:{overflow};direction:{direction};width:600px;height:300px;margin-left:200px'>{Tall(100)}"
            + $"<div style='direction:ltr'>{Button($"margin-left:{before}px")}</div>{Menu($"position:absolute;direction:ltr;{style}")}</div>{Tall(3000)}").Location.X;
    }

    /// <summary>Without content or a height it fills the room between two insets, unless it is to be somewhere in that.</summary>
    [Theory]
    [InlineData("normal", 640, 118)]
    [InlineData("stretch", 640, 118)]
    [InlineData("start", 640, 0)]
    [InlineData("center", 699, 0)]
    [InlineData("end", 758, 0)]
    public void An_Empty_Box_Fills_Its_Room_If_It_Is_Not_Aligned_In_It(string alignment, float top, float height)
    {
        var menu = LayOut(Tall(600) + Button() + Menu($"top:anchor(bottom);bottom:10px;left:anchor(left);height:auto;align-self:{alignment}", "") + Tall(3000));

        Assert.Equal(new RectangleF(100, top, 200, height), menu.Bounds);
    }

    /// <summary>A rule can align it another way, for both axes at once as well, and what is flipped is so the other way round.</summary>
    [Theory]
    [InlineData("--other", "position-area: top span-right; place-self: start", "0 0 0", 100)]
    [InlineData("--other", "position-area: top; place-self: safe start end", "0 0 0", 824)]
    [InlineData("--other", "position-area: top span-right; align-self: center", "320 270 170", 100)]
    [InlineData("--other flip-block", "position-area: bottom span-right; align-self: end", "0 0 0", 100)]
    public void A_Rule_Can_Align_It(string fallback, string rule, string expected, float left)
    {
        var menu = LayOut(
            Tall(700) + Button() + Menu($"position-area:bottom span-right;position-try-fallbacks:{fallback}") + Tall(3000), $"@position-try --other {{ {rule} }}");

        Assert.Equal((expected, left), (InWindow(menu, "0 100 300"), menu.Location.X));
    }

    /// <summary>
    /// A menu that does not fit where it is has the first of its places that it fits in, and keeps that for as long as it
    /// does: on the way back it is not where it was on the way there.
    /// </summary>
    [Theory]
    [InlineData("position-area:bottom span-right;position-try-fallbacks:flip-block", 700, "0 100 640 700 100 0", "640 540 0 40 640 640")]
    [InlineData("position-area:bottom span-right;margin-top:8px;position-try-fallbacks:flip-block", 690,
        "0 20 28 40 400 660 700 40 20", "622 602 594 582 222 78 38 698 602")]
    [InlineData("position-area:bottom;position-try-fallbacks:flip-block", 700, "0 100 650 700 100 0", "640 540 90 40 640 640")]
    [InlineData("position-area:top span-right;position-try-fallbacks:flip-block", 600, "0 400 530 560 640 500 0", "540 140 10 80 0 140 640")]
    [InlineData("position-area:bottom span-right;position-try-fallbacks:top span-right, right", 700, "0 30 100 640 650 700 0", "640 610 540 0 90 40 640")]
    [InlineData("position-area:bottom span-right;height:300px;position-try-fallbacks:top span-right, right", 700,
        "0 200 400 450 500 400 100", "400 200 0 290 240 340 300")]
    [InlineData("position-area:right span-bottom;height:200px;position-try-fallbacks:right span-top, bottom span-right, top span-right", 700,
        "0 100 200 600 640 680 200 0", "540 440 340 100 60 20 500 540")]
    [InlineData("top:anchor(bottom);left:anchor(left);position-try-fallbacks:flip-block", 700, "0 30 40 100 400 700 100 30", "640 610 600 540 240 40 640 610")]
    [InlineData("top:calc(anchor(bottom) + 10px);left:anchor(left);position-try-fallbacks:flip-block", 700, "0 40 50 400", "630 590 580 230")]
    [InlineData("top:anchor(bottom);justify-self:anchor-center;position-try-fallbacks:flip-block", 700, "0 100 700 100 0", "640 540 40 640 640")]
    [InlineData("position-area:bottom span-right;position-try:flip-block", 700, "0 100 0", "640 540 640")]
    public void It_Falls_Back_Where_It_Does_Not_Fit(string style, int before, string scrolls, string expected) =>
        Assert.Equal(expected, InWindow(LayOut(Tall(before) + Button() + Menu(style) + Tall(3000)), scrolls));

    [Theory]
    [InlineData("position-area:bottom span-right;height:500px;position-try-fallbacks:flip-block", 600, "0 100 150 200 340 200 100 0", "100 0 0 0 0 0 0 100")]
    [InlineData("position-area:bottom span-right;height:800px;position-try-fallbacks:flip-block", 600, "0 100 600 700 0", "640 540 40 -60 640")]
    [InlineData("position-area:bottom center;position-try-fallbacks:flip-block", 700, "0 100 700 0", "740 640 40 740")]
    public void It_Stays_Where_It_Is_While_It_Fits_Nowhere(string style, int before, string scrolls, string expected) =>
        Assert.Equal(expected, InWindow(LayOut(Tall(before) + Button() + Menu(style) + Tall(3000)), scrolls));

    [Theory]
    [InlineData("position-area:bottom span-right;position-try-fallbacks:flip-inline",
        "0 50 100 300 700 820 860 900 960 300 60 0", "820 770 720 520 120 0 40 0 -60 600 760 820")]
    [InlineData("top:anchor(bottom);left:anchor(left);position-try-fallbacks:flip-inline", "0 60 76 80 200 0", "820 760 744 740 620 820")]
    public void It_Falls_Back_On_A_Page_That_Is_Scrolled_Across(string style, string scrolls, string expected)
    {
        var menu = LayOut($"<div style='width:3000px'>{Tall(100)}{Button("margin-left:900px")}{Menu(style)}{Tall(3000)}</div>");

        Assert.Equal(expected, InWindow(menu, scrolls, vertical: false));
    }

    [Theory]
    [InlineData("top:anchor(bottom);left:anchor(left)", "inset: auto; bottom: anchor(top); left: anchor(left)", "0 30 100 400 700 100 0", "640 610 540 240 40 640 640")]
    [InlineData("position-area:bottom span-right", "position-area: top span-right", "0 30 100 400 700 100 0", "640 610 540 240 40 640 640")]
    [InlineData("position-area:bottom span-right;margin-top:8px", "position-area: top span-right; margin: 0 0 8px", "0 30 100 0", "632 602 532 632")]
    [InlineData("top:anchor(bottom);left:anchor(left)", "inset: auto; right: 10px; bottom: 10px", "0 30 100 400 700 760 0", "698 698 698 698 698 698 698")]
    [InlineData("position-area:bottom span-right", "position-area: none; inset: auto auto 5px 5px", "0 100 0", "703 703 703")]
    public void It_Falls_Back_To_A_Rule(string style, string rule, string scrolls, string expected)
    {
        var menu = LayOut(Tall(700) + Button() + Menu(style + ";position-try-fallbacks:--other") + Tall(3000), $"@position-try --other {{ {rule} }}");

        Assert.Equal(expected, InWindow(menu, scrolls));
    }

    /// <summary>A rule can be flipped, too; and one that is not there is passed over, but still counts.</summary>
    [Fact(Timeout = 600000)]
    public void A_Rule_Can_Be_Flipped()
    {
        var menu = LayOut(
            Tall(700) + Button() + Menu("position-area:bottom span-right;position-try-fallbacks:--missing, --side flip-block") + Tall(3000),
            "@position-try --side { position-area: bottom span-left }");

        Assert.Equal("640 540 640", InWindow(menu, "0 100 0"));
        Assert.Equal(20, menu.Location.X);

        int? place = null;
        menu.Anchored!.ShiftWith(SizeF.Empty, ref place);
        Assert.Equal(2, place);
    }

    /// <summary>What is flipped on one axis is left alone on the other.</summary>
    [Theory]
    [InlineData("top:anchor(bottom);left:anchor(left)", "flip-block", 100, 640)]
    [InlineData("top:anchor(bottom);left:anchor(left)", "flip-block flip-inline", 20, 640)]
    [InlineData("top:anchor(bottom);left:anchor(right);margin-top:8px;margin-left:5px", "flip-block", 225, 632)]
    [InlineData("top:anchor(bottom);right:anchor(left);margin-right:5px", "flip-block flip-inline", 225, 640)]
    [InlineData("position-area:bottom span-right;margin-top:8px;margin-left:5px", "flip-block", 105, 632)]
    [InlineData("position-area:bottom span-right;margin-top:8px;margin-left:5px", "flip-block flip-inline", 15, 632)]
    public void Each_Axis_Is_Flipped_By_Itself(string style, string tactics, float x, float y)
    {
        var menu = LayOut(Tall(700) + Button() + Menu($"{style};position-try-fallbacks:{tactics}") + Tall(3000));

        Assert.Equal(new PointF(x, y), menu.Location);
    }

    /// <summary>The middle of an anchor is that on the axis of the inset.</summary>
    [Fact(Timeout = 600000)]
    public void It_Can_Start_At_The_Middle_Of_Its_Anchor()
    {
        var menu = LayOut(Tall(600) + Button() + Menu("top:anchor(center);left:anchor(center)") + Tall(3000));

        Assert.Equal(new PointF(160, 620), menu.Location);
    }

    /// <summary>What is fixed in the window has that to fit in, and not what it stands in, unless that is transformed.</summary>
    [Theory]
    [InlineData("position:relative", "740 340")]
    [InlineData("position:sticky;top:0", "740 700")]
    public void In_The_Window_It_Does_Not_Matter_Where_It_Stands(string around, string expected)
    {
        var menu = LayOut($"{Tall(700)}<div style='height:40px;{around}'>{Button()}{Menu("position-area:bottom span-right")}</div>{Tall(3000)}");

        Assert.Equal(expected, InWindow(menu, around.Contains("sticky") ? "0 40" : "0 400"));
    }

    /// <summary>A menu can have the anchor of the next one in it, which goes to where that is then.</summary>
    [Fact(Timeout = 600000)]
    public void A_Menu_Can_Have_Its_Anchor_In_Another()
    {
        var page = new LayoutTestPage("1024px");
        MarkupBoxes.Add(page.Block, Tall(600) + Button()
            + Menu("position-area:bottom span-right", "<div style='height:30px;anchor-name:--item'></div>" + Menu("position-anchor:--item;position-area:right span-bottom"))
            + Tall(3000));
        try
        {
            NativeAnchorPlacement.Enabled = true;
            page.Layout();
        }
        finally
        {
            NativeAnchorPlacement.Enabled = false;
        }

        Assert.Equal([new PointF(100, 640), new PointF(300, 640)], Boxes(page.Root).Where(static box => box.Position == "fixed").Select(static box => box.Location));
    }

    /// <summary><c>flip-start</c> has the menu beside its button instead of below it, and its height for its width.</summary>
    [Theory]
    [InlineData("position-area:bottom span-right;width:auto;height:auto", 420, "690 680 590 -10 590")]
    [InlineData("top:anchor(bottom);left:anchor(left);width:auto;height:auto;margin-top:8px", 428, "690 680 590 -10 590")]
    [InlineData("position-area:bottom span-right", 300, "730 720 630 30 630")]
    public void It_Can_Be_Turned(string style, int left, string expected)
    {
        var menu = LayOut(Tall(690) + Button("margin-left:300px")
            + Menu(style + ";position-try-fallbacks:flip-start", "<div style='width:200px;height:60px'></div>") + Tall(3000));

        Assert.Equal(left, menu.Location.X);
        Assert.Equal(expected, InWindow(menu, "0 10 100 700 100"));
    }

    /// <summary>The place with the most room comes first with <c>position-try-order</c>.</summary>
    [Theory]
    [InlineData("position-try:most-height flip-block")]
    [InlineData("position-try-fallbacks:flip-block;position-try-order:most-height")]
    public void The_Place_With_The_Most_Room_Can_Come_First(string style)
    {
        var menu = LayOut(Tall(500) + Button() + Menu("position-area:bottom span-right;" + style) + Tall(3000));

        Assert.Equal("440 340 240 40 440", InWindow(menu, "0 100 200 400 0"));
    }

    /// <summary>
    /// A box without content has the size that a rule gives it. While the page is scrolled it can only have the places that
    /// it has this size in.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Rule_Can_Give_An_Empty_Box_Another_Size()
    {
        var menu = LayOut(
            Tall(700) + Button() + Menu("position-area:bottom span-right;position-try-fallbacks:--small, flip-block", "") + Tall(3000),
            "@position-try --small { height: 20px }");

        Assert.Equal(new RectangleF(100, 740, 200, 20), menu.Bounds);
        Assert.Equal("740 710 640", InWindow(menu, "0 30 100"));
    }

    /// <summary>However little room there is, a box without content is as large as it is to be: there is more once the page is scrolled.</summary>
    [Fact(Timeout = 600000)]
    public void An_Empty_Box_Is_Not_Cut_To_Its_Area()
    {
        var menu = LayOut(Tall(700) + Button() + Menu("position-area:bottom span-right", "") + Tall(3000));

        Assert.Equal(new RectangleF(100, 740, 200, 60), menu.Bounds);
        Assert.Equal("740 340", InWindow(menu, "0 400"));
    }

    /// <summary>
    /// What is not fixed has the whole page to fit in, or all that can be scrolled to in its block. So it stays below its
    /// anchor, at the end of the window as well.
    /// </summary>
    [Theory]
    [InlineData("position-area:bottom span-right", 740)]
    [InlineData("top:anchor(bottom);left:anchor(left)", 740)]
    public void On_The_Page_It_Has_All_Of_That_To_Fit_In(string style, float expected)
    {
        string menu = Menu(style + ";position:absolute;position-try-fallbacks:flip-block");

        Assert.Equal(expected, LayOut(Tall(700) + Button() + menu + Tall(3000)).Location.Y);
        Assert.Equal(640, LayOut(Tall(700) + Button() + menu).Location.Y);
        Assert.Equal(260, LayOut($"{Tall(100)}<div style='position:relative;height:300px'>{Tall(220)}{Button()}{menu}</div>{Tall(3000)}").Location.Y);
        Assert.Equal(360, LayOut($"{Tall(100)}<div style='position:relative;height:300px;overflow:auto'>{Tall(220)}{Button()}{Tall(500)}{menu}</div>{Tall(3000)}").Location.Y);
    }

    /// <summary>In a block that cannot be scrolled a menu covers its anchor rather than leave that, where there is no other room.</summary>
    [Theory]
    [InlineData("position-area:bottom span-right", 240, 300, "", 340)]
    [InlineData("position-area:right span-bottom", 260, 300, "", 340)]
    [InlineData("position-area:top span-right", 0, 300, "", 100)]
    [InlineData("position-area:bottom span-right;height:160px", 0, 100, "", 100)]
    [InlineData("position-area:bottom span-right;top:5px", 240, 300, "", 385)]
    [InlineData("position-area:bottom span-right", 240, 300, ";overflow:auto", 380)]
    [InlineData("position-area:bottom span-right;position:fixed", 240, 300, ";transform:translate(0px,0px)", 340)]
    public void In_A_Block_It_Stays_Inside(string style, int before, int height, string block, float expected)
    {
        string content = $"{(before > 0 ? Tall(before) : "")}{Button()}{Menu("position:absolute;" + style)}";
        var menu = LayOut($"{Tall(100)}<div style='position:relative;width:600px;height:{height}px{block}'>{content}</div>{Tall(3000)}");

        Assert.Equal(expected, menu.Location.Y);
    }

    /// <summary>The place that the markup says a box has had last is kept, as long as the box fits there.</summary>
    [Theory]
    [InlineData("1", "0 100 640 650", "640 540 0 90")]
    [InlineData("0", "100 0", "640 640")]
    [InlineData("7", "100", "640")]
    public void The_Markup_Can_Say_Which_Place_It_Had(string last, string scrolls, string expected)
    {
        var page = new LayoutTestPage("1024px");
        LayoutTestPage.Styled(page.Block, "height:700px");
        LayoutTestPage.Styled(page.Block, "width:120px;height:40px;margin-left:100px;anchor-name:--b");
        var tag = new HtmlTag("div", false, new Dictionary<string, string> { [CssBox.AnchoredPlaceAttr] = last });
        var menu = new CssBox(page.Block, tag, new Uri("file:///page.html")) { Display = "block" };
        LayoutTestPage.Style(menu, "position:fixed;position-anchor:--b;width:200px;height:60px;position-area:bottom span-right;position-try-fallbacks:flip-block");
        try
        {
            NativeAnchorPlacement.Enabled = true;
            page.Layout();
        }
        finally
        {
            NativeAnchorPlacement.Enabled = false;
        }

        int? place = menu.AnchoredPlace!.Value;
        Assert.Equal(expected, string.Join(' ', scrolls.Split(' ').Select(scroll =>
            LayoutTestPage.Rounded(menu.Location.Y + menu.Anchored!.ShiftWith(new SizeF(0, -float.Parse(scroll)), ref place).Height))));
    }

    /// <summary>
    /// Only the anchor that <c>position-anchor</c> names takes a box along. Another one counts as long as the same thing
    /// scrolls both.
    /// </summary>
    [Theory]
    [InlineData("top:anchor(--c bottom);left:anchor(left)", "", "140 -260")]
    [InlineData("top:anchor(--c bottom);left:anchor(left)", "position:fixed;top:0", "40 40")]
    public void Another_Anchor_Does_Not_Take_It_Along(string style, string other, string expected)
    {
        var menu = LayOut($"{Tall(100)}<div style='height:40px;anchor-name:--c;{other}'></div>{Tall(460)}{Button()}{Menu(style)}{Tall(3000)}");

        Assert.Equal(expected, InWindow(menu, "0 400"));
    }

    [Theory]
    [InlineData("top:30px;left:30px")]
    [InlineData("position-anchor:auto;top:anchor(--b bottom);left:anchor(--b left)")]
    public void Without_Such_An_Anchor_It_Stays_In_The_Window(string style) =>
        Assert.All(Boxes(Page(Tall(600) + Button() + Menu(style) + Tall(3000))), static box => Assert.Null(box.Anchored));

    /// <summary>Without any anchor on the page a box has what its style says for that: a fallback, or the middle of its room.</summary>
    [Theory]
    [InlineData("top:anchor(bottom, 33px);left:anchor(left, 44px)", 44, 33)]
    [InlineData("top:20px;left:0;right:0;justify-self:anchor-center", 412, 20)]
    public void Without_Any_Anchor_It_Has_What_Is_Said_For_That(string style, float left, float top) =>
        Assert.Equal(new PointF(left, top), Boxes(Page(Tall(600) + Menu("position-anchor:normal;" + style) + Tall(3000))).Single(static box => box.Position == "fixed").Location);

    /// <summary>
    /// So such an anchor counts where it is in a list that is not scrolled, unless that scrolls the box as well. Here the
    /// markup says that a list is scrolled by 50px, and the one that it is in by 30px.
    /// </summary>
    /// <param name="isInList">Whether the box is in the outer list, too.</param>
    [Theory]
    [InlineData("position:fixed;top:anchor(--c bottom);left:anchor(--c right)", false, 110, 330)]
    [InlineData("position:absolute;top:anchor(--c bottom);left:anchor(--c right)", false, 110, 330)]
    [InlineData("position:fixed;position-anchor:--p;top:anchor(--c bottom);left:anchor(right)", false, 760, 330)]
    [InlineData("position:fixed;position-anchor:--c;top:anchor(--p bottom);left:anchor(right)", false, 110, 330)]
    [InlineData("position:fixed;position-anchor:--c;top:anchor(--d bottom);left:anchor(right)", false, 110, 310)]
    [InlineData("position:fixed;position-anchor:--c;top:anchor(bottom);left:anchor(right)", false, 110, 250)]
    [InlineData("position:absolute;top:anchor(--c bottom);left:anchor(--c right)", true, 110, 300)]
    [InlineData("position:absolute;position-anchor:--c;top:anchor(bottom);left:anchor(right)", true, 110, 250)]
    public void Another_Anchor_In_A_List_Counts_As_Not_Scrolled(string style, bool isInList, float left, float top)
    {
        static string At(int left, int top, int width, int height) => $"position:absolute;left:{left}px;top:{top}px;width:{width}px;height:{height}px";
        string box = $"<div id='m' style='width:50px;height:20px;{style}'></div>";
        var page = Page($"<div style='{At(700, 300, 60, 30)};anchor-name:--p'></div>"
            + $"<div data-broiler-scroll-top='30' style='{At(20, 100, 300, 300)};overflow:auto'>{Tall(900)}"
            + $"<div data-broiler-scroll-top='50' style='{At(20, 80, 200, 200)};overflow:auto'>{Tall(900)}"
            + $"<div style='{At(10, 120, 60, 30)};anchor-name:--c'></div><div style='{At(100, 180, 60, 30)};anchor-name:--d'></div></div>"
            + (isInList ? $"{box}</div>" : $"</div>{box}"));

        Assert.Equal(new PointF(left, top), Boxes(page).Single(static box => box.HtmlTag?.TryGetAttribute("id") == "m").Location);
    }

    /// <summary>A box that a host has placed itself goes along on the axes that it says.</summary>
    [Theory]
    [InlineData("x y", "640 240", "100 -200")]
    [InlineData("y", "640 240", "100 100")]
    [InlineData("x", "640 640", "100 -200")]
    public void A_Host_Can_Say_That_It_Goes_Along(string axes, string down, string across)
    {
        var page = new LayoutTestPage("1024px");
        LayoutTestPage.Styled(page.Block, "height:600px");
        LayoutTestPage.Styled(page.Block, "width:120px;height:40px;margin-left:100px;anchor-name:--b");
        var tag = new HtmlTag("div", false, new Dictionary<string, string> { [CssBox.AnchoredAttr] = axes });
        var menu = new CssBox(page.Block, tag, new Uri("file:///page.html")) { Display = "block" };
        LayoutTestPage.Style(menu, "position:fixed;position-anchor:--b;width:200px;height:60px;top:640px;left:100px");
        try
        {
            NativeAnchorPlacement.Enabled = true;
            page.Layout();
        }
        finally
        {
            NativeAnchorPlacement.Enabled = false;
        }

        Assert.Equal(down, InWindow(menu, "0 400"));
        Assert.Equal(across, InWindow(menu, "0 300", vertical: false));
    }

    /// <summary>An anchor that is an inline element is where its words are. It was taken to be at the top of the page.</summary>
    [Fact(Timeout = 600000)]
    public void Words_Can_Be_An_Anchor()
    {
        var menu = LayOut($"{Tall(600)}<div>Some <span style='anchor-name:--b'>words</span></div>{Menu("position-area:bottom span-right")}{Tall(3000)}");

        Assert.Equal(new PointF(40, 616), menu.Location);
    }

    /// <summary>A layout view of somebody else can say the same of a box.</summary>
    [Fact(Timeout = 600000)]
    public void It_Can_Be_Made_Of_Areas()
    {
        var position = AnchoredPosition.InAreas(
            new RectangleF(100, 740, 200, 60), new RectangleF(100, 700, 120, 40), new RectangleF(0, 0, 1024, 768),
            PositionAreaValue.Parse("bottom span-right"), PositionAreaValue.Parse("top span-right"));

        int? place = null;
        Assert.True(position.HasFallbacks);
        Assert.Equal(new SizeF(0, -100), position.ShiftWith(SizeF.Empty, ref place));
        Assert.Equal(1, place);
        Assert.Equal(new SizeF(0, -700), position.ShiftWith(new SizeF(0, -700), ref place));
        Assert.Equal(0, place);
        Assert.False(LayOut(Tall(600) + Button() + Menu("position-area:bottom span-right")).Anchored!.HasFallbacks);
    }

    /// <summary>A layout that does not put boxes at their anchors says nothing of them, and the fragment only what the layout does.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Fragment_Says_Where_It_Goes(bool placed)
    {
        var page = new LayoutTestPage("1024px");
        MarkupBoxes.Add(page.Block, Tall(600) + Button() + Menu("position-area:bottom span-right") + Tall(3000));
        try
        {
            NativeAnchorPlacement.Enabled = true;
            page.Layout();
            NativeAnchorPlacement.Enabled = placed;
            page.Layout();
        }
        finally
        {
            NativeAnchorPlacement.Enabled = false;
        }

        var menu = Boxes(page.Root).First(static box => box.Position == "fixed");
        var fragment = Fragments(FragmentTreeBuilder.Build(page.Root)).First(static fragment => fragment.Style.Position == "fixed");
        Assert.Same(menu.Anchored, fragment.Anchored);
        Assert.Equal(placed, fragment.Anchored is not null);
        Assert.Equal(placed, menu.DefaultAnchor is not null);

        static IEnumerable<Fragment> Fragments(Fragment fragment) => fragment.Children.SelectMany(Fragments).Prepend(fragment);
    }
}
