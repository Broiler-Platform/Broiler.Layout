using Broiler.Layout.Engine;
using Broiler.Layout.IR;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>overflow-x</c> and <c>overflow-y</c>: a box that scrolls along one axis does along the other, too (CSS Overflow 3
/// §3.1), so that it is laid out and painted as one with <c>overflow: auto</c>.
/// </summary>
/// <remarks>
/// <para>
/// Layout went by the shorthand alone. A box with one of these counted as <c>visible</c>, and a pane with
/// <c>flex: 1; overflow-y: auto</c> was as tall as what is in it, and pushed its column open instead of scrolling.
/// </para>
/// <para>
/// All sizes and places are Chromium 159's.
/// </para>
/// </remarks>
public sealed class OverflowAxisTests
{
    /// <summary>What makes a scroll container of a box. The shorthands with one value are controls, which pass before and after.</summary>
    private static readonly string[] Scrolling =
    [
        "overflow:auto", "overflow:hidden", "overflow:hidden auto", "overflow-x:hidden", "overflow-x:auto", "overflow-x:scroll",
        "overflow-y:hidden", "overflow-y:auto", "overflow-y:scroll", "overflow-x:hidden;overflow-y:auto",
    ];

    /// <summary>What makes none of it. That goes for <c>clip</c>, too, along one axis or both.</summary>
    private static readonly string[] NotScrolling =
        ["", "overflow:clip", "overflow-x:clip", "overflow-y:clip", "overflow-y:auto;overflow:visible"];

    private const string InAColumn =
        "<div style='display:flex;flex-direction:column;width:200px;height:100px'><div style='flex:none;height:20px'></div>"
        + "<div style='flex:1;{0}'><div style='height:300px'></div></div></div>";

    private const string InARow =
        "<div style='display:flex;width:100px'><div style='flex:1;{0}'><div style='width:300px;height:30px'></div></div></div>";

    private const string InAColumnOfAGrid =
        "<div style='display:grid;width:100px;grid-template-columns:1fr'><div style='{0}'><div style='width:300px;height:30px'></div></div></div>";

    private const string InARowOfAGrid =
        "<div style='display:grid;width:200px;height:100px;grid-template-rows:1fr'><div style='{0}'><div style='height:300px'></div></div></div>";

    private static string Places(string markup, string style)
    {
        var page = new LayoutTestPage("800px");
        MarkupBoxes.Add(page.Block, string.Format(markup, style));
        page.Layout();
        return $"{style}: {PlacesOnThePage(page.Block)}";
    }

    /// <summary>
    /// An item can be smaller than its content, and any scroll container keeps its margins and floats to itself and those
    /// around it out.
    /// </summary>
    /// <param name="markup">What the box is in. It has the style <c>{0}</c>.</param>
    /// <param name="scrolling">The places if the box scrolls.</param>
    /// <param name="other">The places if it does not.</param>
    [Theory(Timeout = 600000)]
    [InlineData(InAColumn, "0,0 200x100(0,0 200x20 0,20 200x80(0,20 200x300))", "0,0 200x100(0,0 200x20 0,20 200x300(0,20 200x300))")]
    [InlineData(InARow, "0,0 100x30(0,0 100x30(0,0 300x30))", "0,0 100x30(0,0 300x30(0,0 300x30))")]
    [InlineData(InAColumnOfAGrid, "0,0 100x30(0,0 100x30(0,0 300x30))", "0,0 100x30(0,0 300x30(0,0 300x30))")]
    [InlineData(InARowOfAGrid, "0,0 200x100(0,0 200x100(0,0 200x300))", "0,0 200x100(0,0 200x300(0,0 200x300))")]
    // Around a float.
    [InlineData("<div style='width:200px;{0}'><div style='float:left;width:30px;height:40px'></div></div>",
        "0,0 200x40(0,0 30x40)", "0,0 200x0(0,0 30x40)")]
    // After a float.
    [InlineData("<div style='width:200px'><div style='float:left;width:50px;height:50px'></div><div style='{0}'><div style='height:20px'></div></div></div>",
        "0,0 200x20(0,0 50x50 50,0 150x20(50,0 150x20))", "0,0 200x20(0,0 50x50 0,0 200x20(0,0 200x20))")]
    // Around a float, and before a box that clears those before it.
    [InlineData("<div style='width:200px'><div style='height:10px;{0}'><div style='float:left;width:50px;height:60px'></div></div><div style='clear:both;height:10px'></div></div>",
        "0,0 200x20(0,0 200x10(0,0 50x60) 0,10 200x10)", "0,0 200x70(0,0 200x10(0,0 50x60) 0,60 200x10)")]
    // Around a box with margins.
    [InlineData("<div style='width:200px;{0}'><div style='margin:20px 0;height:10px'></div></div>",
        "0,0 200x50(0,20 200x10)", "0,20 200x10(0,20 200x10)")]
    // Around nothing, with margins of its own.
    [InlineData("<div style='width:200px'><div style='margin:10px 0 20px;{0}'></div><div style='height:10px'></div></div>",
        "0,10 200x30(0,10 200x0 0,30 200x10)", "0,20 200x10(0,20 200x0 0,20 200x10)")]
    public void A_Box_That_Scrolls_Along_One_Axis_Does_Along_Both(string markup, string scrolling, string other)
    {
        Assert.All(Scrolling, style => Assert.Equal($"{style}: {scrolling}", Places(markup, style)));
        Assert.All(NotScrolling, style => Assert.Equal($"{style}: {other}", Places(markup, style)));
    }

    /// <summary>
    /// <c>clip</c> beside an axis that scrolls stays <c>clip</c> in browsers, where the specification has it <c>hidden</c>. An
    /// item is no smaller than its content along that axis then.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(InAColumn, "overflow:clip hidden", "0,0 200x100(0,0 200x20 0,20 200x80(0,20 200x300))")]
    [InlineData(InAColumn, "overflow:hidden clip", "0,0 200x100(0,0 200x20 0,20 200x300(0,20 200x300))")]
    [InlineData(InARow, "overflow:hidden clip", "0,0 100x30(0,0 100x30(0,0 300x30))")]
    [InlineData(InARow, "overflow:clip hidden", "0,0 100x30(0,0 300x30(0,0 300x30))")]
    [InlineData(InAColumnOfAGrid, "overflow:hidden clip", "0,0 100x30(0,0 100x30(0,0 300x30))")]
    [InlineData(InAColumnOfAGrid, "overflow:clip hidden", "0,0 100x30(0,0 300x30(0,0 300x30))")]
    [InlineData(InARowOfAGrid, "overflow:clip hidden", "0,0 200x100(0,0 200x100(0,0 200x300))")]
    [InlineData(InARowOfAGrid, "overflow:hidden clip", "0,0 200x100(0,0 200x300(0,0 200x300))")]
    public void An_Item_Has_Its_Content_For_A_Minimum_Along_An_Axis_With_Clip(string markup, string style, string expected) =>
        Assert.Equal($"{style}: {expected}", Places(markup, style));

    /// <summary>
    /// An axis has what is declared for it last, by its own name or by the shorthand, and <c>visible</c> beside one that
    /// scrolls is <c>auto</c>. A table does not scroll: it is <c>hidden</c> along both axes, or <c>visible</c>. That is so
    /// whichever is set first, the <c>overflow</c> or the <c>display</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "visible")]
    [InlineData("overflow-x:hidden", "hidden auto")]
    [InlineData("overflow-y:hidden", "auto hidden")]
    [InlineData("overflow-y:auto", "auto")]
    [InlineData("overflow-y:scroll", "auto scroll")]
    [InlineData("overflow-x:clip", "clip visible")]
    [InlineData("overflow:hidden clip", "hidden clip")]
    [InlineData("overflow:hidden hidden", "hidden")]
    [InlineData("overflow:HIDDEN;overflow-y:Scroll", "hidden scroll")]
    [InlineData("overflow:hidden;overflow-x:visible", "auto hidden")]
    [InlineData("overflow-x:visible;overflow:hidden", "hidden")]
    [InlineData("overflow-y:auto;overflow:visible", "visible")]
    [InlineData("overflow:visible;overflow-y:auto", "auto")]
    [InlineData("overflow-x:none", "visible")]
    [InlineData("display:table;overflow:hidden", "hidden")]
    [InlineData("display:table;overflow-x:hidden", "visible")]
    [InlineData("overflow-x:auto;display:table", "visible")]
    [InlineData("display:inline-table;overflow:auto", "visible")]
    [InlineData("display:table;overflow-x:clip", "clip visible")]
    public void The_Axes_Are_Computed_Together(string style, string expected)
    {
        var box = Styled(new LayoutTestPage("200px").Block, style);

        Assert.Equal(expected, CssUtils.GetPropertyValue(box, "overflow"));
        Assert.Equal(expected.Split(' ')[0], CssUtils.GetPropertyValue(box, "overflow-x"));
        Assert.Equal(expected.Split(' ')[^1], CssUtils.GetPropertyValue(box, "overflow-y"));
    }

    /// <summary>
    /// The painter goes by one keyword for both axes, and cuts off along both unless it is <c>visible</c>. That was the
    /// shorthand as it is written, so that nothing was cut off by <c>overflow-y: auto</c>, nor by <c>overflow: hidden auto</c>.
    /// With <c>clip</c> along one axis alone, what goes over the other edges is to show, and it all does.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "visible")]
    [InlineData("overflow:hidden", "hidden")]
    [InlineData("overflow-x:hidden", "hidden")]
    [InlineData("overflow-y:hidden", "hidden")]
    [InlineData("overflow-y:auto", "auto")]
    [InlineData("overflow-y:scroll", "scroll")]
    [InlineData("overflow:hidden auto", "hidden")]
    [InlineData("overflow:auto scroll", "scroll")]
    [InlineData("overflow:clip", "clip")]
    [InlineData("overflow:hidden clip", "hidden")]
    [InlineData("overflow:clip auto", "auto")]
    [InlineData("overflow-x:clip", "visible")]
    [InlineData("overflow-y:clip", "visible")]
    [InlineData("display:table;overflow-x:auto", "visible")]
    public void The_Painter_Cuts_Off_Along_Both_Axes(string style, string expected)
    {
        var page = new LayoutTestPage("200px");
        Styled(Styled(page.Block, "width:100px;height:50px;" + style), "width:300px;height:300px");
        page.Layout();

        Assert.Equal(expected, FragmentTreeBuilder.Build(page.Root).Children[0].Children[0].Style.Overflow);
    }

    /// <summary>
    /// With <c>position-visibility: anchor-valid</c>, a box is hidden if there is no anchor of the name that it has. The words
    /// of this property were in the plural once.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("anchor-valid", true)]
    [InlineData("anchors-valid", true)]
    [InlineData("anchor-valid no-overflow", true)]
    [InlineData("always", false)]
    public void A_Box_Is_Hidden_Without_Its_Anchor(string visibility, bool isHidden)
    {
        Assert.Equal((isHidden, false), (IsHidden("--other"), IsHidden("--a")));

        bool IsHidden(string anchor)
        {
            var page = new LayoutTestPage("800px");
            var around = MarkupBoxes.Add(page.Block, "<div style='position:relative'><div style='height:20px;anchor-name:--a'></div>"
                + "<div style='position:absolute;width:50px;height:50px'></div></div>");
            var box = around.Boxes[1];
            (box.Top, box.PositionVisibility) = ($"anchor({anchor} bottom)", visibility);

            try
            {
                NativeAnchorPlacement.Enabled = true;
                page.Layout();
            }
            finally
            {
                NativeAnchorPlacement.Enabled = false;
            }

            return box.PositionHidden;
        }
    }

    /// <summary>
    /// With <c>position-visibility: anchors-visible</c>, a box is hidden with its anchor, which a box cuts off that is
    /// 100px tall, if it is 200px down in there, and not if it is 20px down. For browsers, <c>clip</c> does so along either
    /// axis, too.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", false)]
    [InlineData("overflow:scroll", true)]
    [InlineData("overflow:hidden auto", true)]
    [InlineData("overflow-y:scroll", true)]
    [InlineData("overflow-x:hidden", true)]
    [InlineData("overflow-x:clip", true)]
    public void A_Box_Is_Hidden_With_An_Anchor_That_Is_Cut_Off(string style, bool cutsOff)
    {
        Assert.Equal((cutsOff, false), (IsHidden(200), IsHidden(20)));

        bool IsHidden(int down)
        {
            var page = new LayoutTestPage("800px");
            var around = MarkupBoxes.Add(page.Block, $"<div style='position:relative'><div style='height:100px;{style}'><div style='height:{down}px'></div>"
                + "<div style='height:20px;anchor-name:--a'></div></div><div style='position:absolute;top:anchor(bottom);width:50px;height:50px;"
                + "position-anchor:--a;position-visibility:anchors-visible'></div></div>");

            try
            {
                NativeAnchorPlacement.Enabled = true;
                page.Layout();
            }
            finally
            {
                NativeAnchorPlacement.Enabled = false;
            }

            return around.Boxes[1].PositionHidden;
        }
    }

    /// <summary>
    /// <c>overflow</c> does not apply to an inline box, so it lets the floats in it out to the lines after it. With
    /// <c>overflow: hidden</c>, those began at the left of the block and ran over the float.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("")]
    [InlineData("overflow:hidden")]
    [InlineData("overflow-y:auto")]
    public void An_Inline_Box_Does_Not_Scroll(string style)
    {
        var page = new LayoutTestPage("200px");
        MarkupBoxes.Add(page.Block,
            $"<div><span style='{style}'><div style='float:left;width:50px;height:60px'></div>one</span></div><div>two</div>");
        page.Layout();

        Assert.Equal([50, 50], MarkupBoxes.WordsIn(page.Block).Select(static word => word.Left));
    }
}
