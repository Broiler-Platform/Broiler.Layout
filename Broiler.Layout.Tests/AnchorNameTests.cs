using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>Which anchor a name means, of several that have it.</summary>
/// <remarks>The numbers are Chromium's, measured on the same boxes in a window of 1024 by 768 pixels.</remarks>
public sealed class AnchorNameTests
{
    /// <summary>
    /// A name means an anchor in the same tree: each component that a host marks has buttons of its own, and what is in none
    /// does not see them. What a host names itself is there once, and is found from everywhere.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("--a", "0", "0,40")]
    [InlineData("--a", "1", "0,140")]
    [InlineData("--a", null, "0,240")]
    [InlineData("--b", null, "0,7")]
    [InlineData("--broiler-implicit-anchor-" + "1", "0", "0,140")]
    public void A_Name_Means_An_Anchor_In_The_Same_Tree(string name, string? tree, string expected)
    {
        var page = new LayoutTestPage("600px");
        Add(page.Block, "0", "height:40px;margin-bottom:60px;anchor-name:--a");
        Add(page.Block, "1", $"height:40px;margin-bottom:60px;anchor-name:--a, --b, {"--broiler-implicit-anchor-"}1");
        Add(page.Block, null, "height:40px;anchor-name:--a");
        var menu = Add(page.Block, tree, $"position:absolute;width:120px;height:60px;left:0;top:anchor({name} bottom, 7px)");

        LayOut(page);

        Assert.Equal(expected + ",120,60", LayoutTestPage.Boxes(menu));
    }

    /// <summary>
    /// A size goes by the anchor of the same tree as well, and so does whether there is one at all (<c>anchors-valid</c>).
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("0", 40, false)]
    [InlineData("1", 80, false)]
    [InlineData("2", 0, true)]
    public void A_Size_Is_That_Of_An_Anchor_In_The_Same_Tree(string tree, int height, bool isHidden)
    {
        var page = new LayoutTestPage("600px");
        Add(page.Block, "0", "height:40px;anchor-name:--a");
        Add(page.Block, "1", "height:80px;anchor-name:--a");
        var menu = Add(page.Block, tree, "position:absolute;width:120px;height:anchor-size(--a height);position-anchor:--a;position-visibility:anchors-valid");

        LayOut(page);

        Assert.Equal((new SizeF(120, height), isHidden), (menu.Size, menu.PositionHidden));
    }

    /// <summary>Only a name with two dashes is one: the others are keywords, and there is no anchor for them.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("--a", true)]
    [InlineData("none", false)]
    [InlineData("normal", false)]
    [InlineData("match-parent", false)]
    public void A_Keyword_Is_No_Name(string positionAnchor, bool goesAlong)
    {
        var page = new LayoutTestPage("600px");
        Add(page.Block, null, $"height:40px;anchor-name:--a, {positionAnchor}");
        var menu = Add(page.Block, null, $"position:fixed;width:120px;height:60px;left:0;top:anchor(--a bottom);position-anchor:{positionAnchor}");

        LayOut(page);

        Assert.Equal((40, goesAlong), (menu.Location.Y, menu.Anchored is not null));
    }

    private static CssBox Add(CssBox parent, string? tree, string style)
    {
        var attributes = tree is null ? null : new Dictionary<string, string> { ["data-broiler-shadow-scope"] = tree };
        var box = new CssBox(parent, new HtmlTag("div", false, attributes), new Uri("file:///trees.html")) { Display = "block" };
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
