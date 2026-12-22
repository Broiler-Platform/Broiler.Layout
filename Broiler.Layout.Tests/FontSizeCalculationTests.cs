using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A font size can be a calculation with more than one unit. Each goes by what it does by itself: <c>em</c> and
/// percent by the font size of the parent, <c>rem</c> by that of the root, and <c>vw</c> by the viewport.
/// </summary>
/// <remarks>
/// <para>
/// The first length in the value that an expression knew was taken for all of it, and it knew neither <c>rem</c> nor
/// <c>vw</c>: <c>calc(1rem + 4px)</c> was 4px, and <c>html { font-size: calc(8px + 0.25vw) }</c> 8px, with every
/// <c>rem</c> of the page. A calculation with a single unit, such as <c>calc(10px * 2)</c>, arrives here as the
/// length it comes to: Broiler.CSS sees to that.
/// </para>
/// <para>
/// The boxes get their styles before a viewport is set, as in Broiler.HTML, and are asked for their font size after
/// that. It is 800px wide. The sizes are Chromium's.
/// </para>
/// </remarks>
public sealed class FontSizeCalculationTests
{
    [Theory]
    [InlineData("calc(1rem + 4px)", 20, 14)]
    [InlineData("max(1rem, 4px)", 16, 10)]
    [InlineData("calc(1vw + 4px)", 12, 12)]
    [InlineData("calc(1em + 4px)", 20, 20)]
    [InlineData("clamp(14px, 1vw + 8px, 18px)", 16, 16)]
    [InlineData("clamp(1rem, .9rem + .5vw, 1.25rem)", 18.4, 12.5)]
    [InlineData("calc(100% + 4px)", 20, 20)]
    [InlineData("calc(50% + .5rem)", 16, 13)]
    [InlineData("min(2em, 3rem)", 32, 30)]
    [InlineData("calc((1rem + 4px) * 2)", 40, 28)]
    [InlineData("calc(1rem + max(1vw, 4px))", 24, 18)]
    [InlineData("  CALC( 1REM  +  4PX )  ", 20, 14)]
    [InlineData("calc(1rem - 20px)", 0, 0)] // Below 0, which counts as 0 (CSS Values 4 §10.12).
    public void It_Is_Read_Whole(string fontSize, double at16, double at10)
    {
        foreach (var (rootFontSize, expected) in new[] { ("16px", at16), ("10px", at10) })
        {
            var box = Styled(Styled(Root(rootFontSize), "16px"), fontSize);

            AssertFontSize(expected, box);
        }
    }

    /// <summary>
    /// One in <c>vw</c>, <c>em</c> or percent on the root sizes the <c>rem</c> of the page. Its own <c>rem</c>, and
    /// what it has of a parent's size, are the initial one, 16px.
    /// </summary>
    [Theory]
    [InlineData("calc(8px + 0.25vw)", 10)]
    [InlineData("clamp(8px, 1vw + 2px, 12px)", 10)]
    [InlineData("calc(1rem + 4px)", 20)]
    [InlineData("calc(.5rem + .25vw)", 10)]
    [InlineData("calc(1em + 4px)", 20)]
    [InlineData("calc(100% + 4px)", 20)]
    [InlineData("calc(1rem + 1em)", 32)]
    // Without a calculation. One in rem was copied by the boxes inside, for which it is one of the root: 25px here.
    [InlineData("1.25rem", 20)]
    [InlineData("1.25em", 20)]
    [InlineData("125%", 20)]
    public void On_The_Root_It_Sizes_The_Page(string fontSize, double rem)
    {
        var root = Root(fontSize);
        var body = Styled(root);
        var small = Styled(body, ".5rem");
        var large = Styled(body, "calc(1rem + 1em)");

        AssertFontSize(rem, root);
        AssertFontSize(rem, body);
        AssertFontSize(rem / 2, small);
        AssertFontSize(rem * 2, large);
        Assert.Equal(rem, body.GetRootEmHeight(), 2);
        Assert.Equal(10 * rem, body.ParseLength("10rem", 0), 1);
    }

    /// <summary>
    /// A size in <c>em</c> or percent used to be taken at once, by the size the parent had then. With no viewport,
    /// that is 8px here, and an <c>h1</c> was 16px.
    /// </summary>
    [Theory]
    [InlineData("2em", 20)]
    [InlineData("200%", 20)]
    [InlineData("calc(2em + 4px)", 24)]
    [InlineData("2rem", 20)]
    public void What_Goes_By_One_Waits_For_The_Viewport_As_Well(string fontSize, double expected)
    {
        var body = Styled(Root("calc(8px + 0.25vw)"));
        var heading = Styled(body, fontSize);
        var half = Styled(Styled(heading), "50%");
        var ofHalf = Styled(Styled(half, "1em"), "calc(1em + 1vw)");

        AssertFontSize(expected / 2, half);
        AssertFontSize((expected / 2) + 8, ofHalf);
        AssertFontSize(expected, heading);
    }

    /// <summary>
    /// A size that is known in between is that of what is inside, which takes its size at once then. That must not
    /// leave the boxes around it with the font they would have without a viewport.
    /// </summary>
    [Theory]
    [InlineData("20px", 10)]
    [InlineData("medium", 8)]
    public void What_Has_A_Known_Size_Between_Does_Not_Wait(string fontSize, double expected)
    {
        var body = Styled(Root("calc(8px + 0.25vw)"));
        var known = Styled(body, fontSize);
        var half = Styled(known, "50%");

        Assert.EndsWith("pt", half.FontSize);
        AssertFontSize(expected, half);
        AssertFontSize(2 * expected, known);
        AssertFontSize(10, body);
    }

    /// <summary>What a box inherits is the size, and not the calculation, which would add 4px at every level.</summary>
    [Theory]
    [InlineData("calc(1em + 4px)")]
    [InlineData("calc(100% + 4px)")]
    [InlineData("calc(1rem + 4px)")]
    [InlineData("calc(1vw + 12px)")]
    public void Boxes_Inside_Inherit_The_Size(string fontSize)
    {
        var box = Styled(Styled(Root("16px")), fontSize);
        var inside = Styled(box);
        var declared = Styled(inside, "inherit");
        var deep = Styled(Styled(declared));

        foreach (var each in new[] { deep, declared, inside, box })
            AssertFontSize(20, each);

        AssertFontSize(24, Styled(deep, "calc(1em + 4px)"));
        AssertFontSize(10, Styled(deep, ".5em"));
    }

    /// <summary>
    /// The tree is rearranged after the boxes got their styles: a block in an inline box moves out of it, and one
    /// with <c>display: contents</c> leaves the tree. The size is that of the parent the box had.
    /// </summary>
    [Fact]
    public void A_Box_That_Moves_Keeps_Its_Size()
    {
        var root = Root("16px");
        var parent = Styled(root, "calc(1em + 4px)");
        var inherits = Styled(parent);
        var relative = Styled(parent, "2em");
        var calculated = Styled(parent, "calc(1em + 1vw)");
        var elsewhere = Styled(root, "40px");

        foreach (var box in new[] { inherits, relative, calculated })
            box.ParentBox = elsewhere;

        AssertFontSize(20, inherits);
        AssertFontSize(40, relative);
        AssertFontSize(28, calculated);
        AssertFontSize(20, Styled(inherits));
    }

    /// <summary>
    /// Where a block splits an inline box, each part is a box with all of its style, as the box itself is, and may
    /// have another of the parts around it.
    /// </summary>
    [Fact]
    public void A_Part_Of_A_Box_Has_The_Size_Of_The_Box()
    {
        var body = Styled(Root("16px"));
        var whole = Styled(body, "calc(1em + 4px)");
        var part = Box(whole);
        part.InheritStyle(whole, everything: true);
        var inherited = Styled(whole);
        var partOfInherited = Box(part);
        partOfInherited.InheritStyle(inherited, everything: true);

        AssertFontSize(20, part);
        AssertFontSize(20, partOfInherited);
        AssertFontSize(20, Styled(part));
        AssertFontSize(20, whole);
    }

    /// <summary>The marker is in no box, and has the size of its item.</summary>
    [Theory]
    [InlineData("calc(1em + 4px)", 20)]
    [InlineData("calc(1rem + 1vw)", 24)]
    [InlineData("150%", 24)]
    public void A_List_Marker_Is_As_Large_As_Its_Item(string fontSize, double expected)
    {
        var root = Root("calc(12px + 0.5vw)");
        var item = Styled(root, fontSize);
        item.Display = CssConstants.ListItem;
        SetViewport();
        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(expected, item.GetEmHeight(), 2);
        Assert.Equal(expected, item.ListItemMarkerBox!.GetEmHeight(), 2);
    }

    /// <summary>The root of a document in a frame goes by the initial size, and not by that of the frame.</summary>
    [Theory]
    [InlineData("calc(1em + 4px)", 20)]
    [InlineData("calc(100% + 1vw)", 24)]
    [InlineData("calc(1rem + 4px)", 20)]
    public void The_Root_Of_A_Frame_Goes_By_The_Initial_Size(string fontSize, double expected)
    {
        var frame = Styled(Root("calc(8px + 0.25vw)"), "calc(1em + 20px)");
        var viewport = Styled(frame);
        viewport.IsNestedBrowsingContextRoot = true;
        var html = Styled(viewport, fontSize);
        var inside = Styled(html, "1.5rem");

        AssertFontSize(expected, html);
        AssertFontSize(expected * 1.5, inside);
        AssertFontSize(30, frame);
    }

    /// <summary>A size set anew counts for the boxes inside, too: those that inherit it get their styles again.</summary>
    [Fact]
    public void Another_Size_Later_Counts_For_What_Is_Inside()
    {
        var body = Styled(Root("16px"), "calc(1rem + 4px)");
        var twice = Styled(body, "2em");
        AssertFontSize(40, twice);

        body.FontSize = "calc(1rem + 1vw)";

        AssertFontSize(48, twice);
        AssertFontSize(24, body);
    }

    /// <summary><c>zoom</c> scales the font, and not the size that those inside go by, which have it in theirs.</summary>
    [Fact]
    public void The_Zoom_Counts_Once()
    {
        var root = Root("calc(8px + 0.25vw)");
        var box = Styled(root, "calc(1rem + 4px)");
        box.Zoom = "2";
        var inside = Styled(box, "calc(1em + 1px)");

        NativeZoom.Enabled = true;
        try
        {
            SetViewport();
            Assert.Equal(10, root.GetEmHeight(), 2);
            Assert.Equal(28, box.GetEmHeight(), 2);
            Assert.Equal(30, inside.GetEmHeight(), 2);
        }
        finally
        {
            NativeZoom.Enabled = false;
        }
    }

    /// <summary>
    /// Paint has no box to ask for the sizes that a calculation goes by, and is given what it comes to. It gets
    /// other sizes as they are declared.
    /// </summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", "14px")]
    [InlineData("calc(1em + 1vw)", "28px")]
    [InlineData("1.5em", "30px")]
    [InlineData("12.5px", "12.5px")]
    [InlineData("medium", "medium")]
    public void Paint_Gets_Pixels(string fontSize, string expected)
    {
        var box = Styled(Styled(Root("calc(8px + 0.25vw)"), "calc(1rem + 10px)"), fontSize);
        SetViewport();

        Assert.Equal(expected, ComputedStyleBuilder.FromBox(box).FontSize);
    }

    /// <summary>
    /// The length parser does not know <c>cqw</c>. Of a calculation with one, the first length that it does know is
    /// taken, as before, and not the 20px and 24px of Chromium.
    /// </summary>
    [Theory]
    [InlineData("calc(1cqw + 12px)", 12)]
    [InlineData("calc(1em + 1cqw)", 16)]
    public void One_That_Cannot_Be_Evaluated_Is_Read_As_Before(string fontSize, double expected)
    {
        AssertFontSize(expected, Styled(Styled(Root("16px")), fontSize));
    }

    /// <summary>The root element of a page whose fonts have the size asked for, with no viewport set yet.</summary>
    private static CssBox Root(string fontSize)
    {
        CssLengthParser.SetViewportSize(0, 0);
        var top = new CssBox(null, null, new Uri("file:///font-size-calculation.html"))
        {
            Display = CssConstants.Block,
            Size = new SizeF(800, 600),
            LayoutEnvironment = new PagedLayoutEnvironment(pageHeight: 99999, pageWidth: 800),
        };
        return Styled(top, fontSize);
    }

    /// <summary>A box that gets its style like those of a document: first what it inherits, and then what it declares.</summary>
    private static CssBox Styled(CssBox parent, string? fontSize = null)
    {
        var box = Box(parent);
        box.InheritStyle();
        if (fontSize is not null)
            CssUtils.SetPropertyValue(box, "font-size", fontSize);
        return box;
    }

    private static void SetViewport() => CssLengthParser.SetViewportSize(800, 600);

    /// <summary>The size of the font of <paramref name="box"/>, and the one that sizes in it go by, in pixels.</summary>
    private static void AssertFontSize(double expected, CssBox box)
    {
        SetViewport();
        Assert.Equal(expected, box.GetEmHeight(), 2);
        Assert.Equal(expected, box.ComputedFontSizePoints * CssMetrics.PtToPx, 2);
    }
}
