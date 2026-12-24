using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>contain: inline-size</c> and <c>container-type</c> make a box as wide as one with nothing in it, where its width,
/// or that of a box around it, goes by the content (CSS Containment 3 §3.1).
/// </summary>
/// <remarks>
/// <para>
/// Layout knew neither, and measured such a box by its content. In a container that <c>@container</c> queries go by, a
/// line that does not wrap, as a title that is to end in an ellipsis, pushed what came after the container away.
/// </para>
/// <para>
/// The sizes are Chromium 159's for the same markup, in a font of the same metrics: a character is 8px wide, and a line
/// 16px tall.
/// </para>
/// </remarks>
public sealed class InlineSizeContainmentTests
{
    private const string NoWrap = "white-space:nowrap";

    /// <summary>
    /// The box has its padding, its own width or minimum, or what <c>contain-intrinsic-width</c> says in place of its
    /// content, which is 96px wide. The columns of a grid that need no content still count. Its height is that of the
    /// content, but not under <c>container-type: size</c>.
    /// </summary>
    [Theory]
    [InlineData("", 0)]
    [InlineData("padding:0 7px", 14)]
    [InlineData("contain-intrinsic-width:55px", 55)]
    [InlineData("width:70px", 70)]
    [InlineData("min-width:40px", 40)]
    [InlineData("display:flex", 0)]
    [InlineData("display:grid", 0)]
    [InlineData("display:grid;grid-template-columns:60px auto;column-gap:5px", 65)]
    [InlineData("display:grid;grid-template-columns:1fr auto;column-gap:5px", 5)]
    public void The_Content_Does_Not_Make_The_Box_Wider(string style, int width)
    {
        foreach (string containment in (string[])["contain:inline-size", "contain:layout inline-size style", "container-type:inline-size"])
            AssertSize($"{width}x16", $"display:block;{NoWrap};{style};{containment}");

        if (!style.StartsWith("display:grid;"))
            AssertSize($"{width}x0", $"display:block;{NoWrap};{style};container-type:size");
    }

    /// <summary>
    /// So it is where the width of the box itself goes by the content, by a keyword or as it is a float, positioned or an
    /// inline-block. Under size containment, all but the inline-block and the one with <c>min-content</c> were as wide as the
    /// 96px in them. What does not come of the content still counts: the columns of a grid, and what the height of a
    /// <c>&lt;canvas&gt;</c> makes of the ratio of its attributes.
    /// </summary>
    [Theory]
    [InlineData("width:max-content")]
    [InlineData("width:min-content")]
    [InlineData("width:fit-content")]
    [InlineData("float:left")]
    [InlineData("float:right;width:fit-content")]
    [InlineData("position:absolute")]
    [InlineData("position:absolute;left:10px;width:max-content")]
    [InlineData("position:absolute;left:0;right:0;justify-self:center")]
    [InlineData("display:inline-block")]
    [InlineData("display:inline-block;width:max-content")]
    public void A_Box_As_Wide_As_Its_Content_Is_As_Wide_As_An_Empty_One(string box)
    {
        void AssertWidth(int width, string markup)
        {
            var page = new LayoutTestPage("300px");
            var laidOut = MarkupBoxes.Add(page.Block, markup);
            page.Layout();
            Assert.Equal($"{markup} {width}", $"{markup} {Rounded(laidOut.Size.Width)}");
        }

        foreach (string containment in (string[])["contain:size", "contain:strict", "container-type:size", "contain:inline-size", "container-type:inline-size"])
        {
            foreach (var (style, width) in new[] { ("", 0), ("padding:0 7px", 14), ("contain-intrinsic-width:55px", 55), ("min-width:40px", 40) })
                AssertWidth(width, $"<div style='{NoWrap};{box};{containment};{style}'>aaaa bbbb cc</div>");
        }

        if (box.StartsWith("display:"))
            return;

        AssertWidth(65, $"<div style='display:grid;grid-template-columns:40px 20px;column-gap:5px;{box};contain:size'>aaaa bbbb cc</div>");
        AssertWidth(40, $"<canvas width='100' height='50' style='display:block;{box};height:20px;contain:size'></canvas>");
        AssertWidth(0, $"<canvas width='100' height='50' style='display:block;{box};contain:size'></canvas>");
    }

    /// <summary>Other values do not say that, and a box whose width is not its own takes no notice: in a line, a table or
    /// a cell.</summary>
    [Theory]
    [InlineData("display:block", "container-type:normal")]
    [InlineData("display:block", "contain:content")]
    [InlineData("display:block", "contain:layout style paint")]
    [InlineData("display:inline", "contain:inline-size")]
    [InlineData("display:inline", "container-type:size")]
    [InlineData("display:table", "contain:inline-size")]
    [InlineData("display:table", "container-type:inline-size")]
    [InlineData("display:table", "contain:size")]
    [InlineData("display:table-cell", "container-type:inline-size")]
    public void It_Does_Without_Containment(string display, string style) => AssertSize("96x16", $"{display};{NoWrap};{style}");

    /// <summary>
    /// The title of 384px is cut off in the 268px that "side" leaves in a flex row of 300px. Without containment, it
    /// pushes "side" away.
    /// </summary>
    [Theory]
    [InlineData("container-type:inline-size", "268 32")]
    [InlineData("contain:inline-size", "268 32")]
    [InlineData("container-type:size", "268 32")]
    [InlineData("", "384 32")]
    public void A_Title_In_A_Container_Is_Cut_Off_In_A_Row(string style, string widths)
    {
        var page = new LayoutTestPage("300px");
        var row = MarkupBoxes.Add(page.Block, $"<section style='display:flex'><div style='flex:1;{style}'>"
            + $"<div style='{NoWrap};overflow:hidden'>some long text that does not fit in there at all</div></div><div>side</div></section>");
        page.Layout();

        Assert.Equal(widths, string.Join(" ", row.Boxes.Select(item => Rounded(item.Size.Width))));
    }

    /// <summary>
    /// An item of a flex row that has a width counts with it in the width of the row, whatever is contained. It counted
    /// for nothing under <c>contain: size</c>.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("contain:size")]
    [InlineData("container-type:size")]
    [InlineData("container-type:inline-size")]
    public void A_Width_Of_Its_Own_Counts(string style)
    {
        var page = new LayoutTestPage("300px");
        var box = MarkupBoxes.Add(page.Block, $"<div style='float:left'><section style='display:flex'><div style='width:80px;{style}'>x</div></section></div>");
        page.Layout();

        Assert.Equal("80 80", $"{Rounded(box.Size.Width)} {Rounded(box.Boxes[0].Boxes[0].Size.Width)}");
    }

    /// <summary>
    /// The size of a box that is as wide as its content, around one with the declarations of <paramref name="style"/> and
    /// "aaaa bbbb cc", is <paramref name="size"/>, both at least and at most.
    /// </summary>
    private static void AssertSize(string size, string style)
    {
        foreach (string width in (string[])["min-content", "max-content"])
        {
            var page = new LayoutTestPage("1000px");
            string item = style.Contains("display:flex") ? "display:block" : "";
            var box = MarkupBoxes.Add(page.Block, $"<div style='width:{width}'><section style='{style}'><b style='{item}'>aaaa bbbb cc</b></section></div>");
            page.Layout();

            Assert.Equal($"{width} {size}", $"{width} {Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}");
        }
    }
}
