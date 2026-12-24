using System.Drawing;
using System.Globalization;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.Layout.Tests;

/// <summary>
/// Where <c>position: sticky</c> has a box while a host scrolls the page without another layout
/// (<see cref="StickyPosition"/>). The numbers are Chromium 159's, in a window of 1024×768px.
/// </summary>
public sealed class StickyToWindowTests
{
    private const string Header = "<div style='position:sticky;height:50px;{0}'></div>";

    private static string Tall(int height) => $"<div style='height:{height}px'></div>";

    private static CssBox LayOut(string markup, bool placed = false, bool scalesFont = false)
    {
        var page = new LayoutTestPage("1024px", scalesFont);
        MarkupBoxes.Add(page.Block, markup);
        try
        {
            NativeAnchorPlacement.Enabled = placed;
            page.Layout();
        }
        finally
        {
            NativeAnchorPlacement.Enabled = false;
        }

        return page.Root;
    }

    private static IEnumerable<CssBox> Boxes(CssBox box) => box.Boxes.SelectMany(Boxes).Prepend(box);

    private static CssBox Sticky(CssBox root) => Boxes(root).First(box => box.Position == "sticky");

    /// <summary>Where the box is in the window, on each axis, once the page is scrolled to each of <paramref name="scrolls"/>.</summary>
    private static string InWindow(StickyPosition? position, string scrolls, bool vertical = true)
    {
        Assert.NotNull(position);
        return string.Join(' ', scrolls.Split(' ').Select(scroll =>
        {
            float at = float.Parse(scroll, CultureInfo.InvariantCulture);
            var view = new RectangleF(vertical ? 0 : at, vertical ? at : 0, 1024, 768);
            var place = position.InFlow.Location + position.ShiftIn(view) - new SizeF(view.X, view.Y);
            return LayoutTestPage.Rounded(vertical ? place.Y : place.X);
        }));
    }

    /// <summary>A header, down a long page: at the top, at the bottom, and between both.</summary>
    [Theory]
    [InlineData("top:0", 300, "0 299 300 301 400 2000", "300 1 0 0 0 0")]
    [InlineData("top:20px", 300, "0 279 281 400", "300 21 20 20")]
    [InlineData("top:-20px", 300, "0 310 330 400", "300 -10 -20 -20")]
    [InlineData("bottom:0", 1500, "0 400 782 783 1000 1600", "718 718 718 717 500 -100")]
    [InlineData("bottom:15px", 1500, "0 797 798 1000", "703 703 702 500")]
    [InlineData("top:0;bottom:0", 1500, "0 400 1000 1499 1501 1700", "718 718 500 1 0 0")]
    [InlineData("top:10px;bottom:10px;height:900px", 1500, "0 400 1000 1400 1600 1700", "10 10 10 10 10 10")]
    public void It_Stays_At_The_Edge(string style, int before, string scrolls, string expected)
    {
        var root = LayOut(Tall(before) + string.Format(Header, style) + Tall(3000));

        Assert.Equal(expected, InWindow(Sticky(root).StickyPosition, scrolls));
    }

    [Theory]
    [InlineData("left:0", 300, "0 299 400 1900", "300 1 0 0")]
    [InlineData("right:10px", 1500, "0 300 566 567 900", "934 934 934 933 600")]
    public void It_Stays_At_A_Side_Of_A_Page_That_Is_Scrolled_Across(string style, int before, string scrolls, string expected)
    {
        var root = LayOut($"<div style='width:3000px;display:flex'><div style='width:{before}px;flex-shrink:0'></div>"
            + string.Format(Header, $"width:80px;flex-shrink:0;{style}") + "</div>");

        Assert.Equal(expected, InWindow(Sticky(root).StickyPosition, scrolls, vertical: false));
    }

    /// <summary>The header goes away with the end of its block, less the padding of that and its own margins.</summary>
    [Theory]
    [InlineData("", "top:0", "0 100 599 600 601 620 650", "100 0 0 0 -1 -20 -50")]
    [InlineData("padding-top:30px;padding-bottom:30px;border-top-width:10px;border-top-style:solid", "top:0;margin-top:5px;margin-bottom:15px",
        "0 200 640 650 660 700", "145 0 0 -5 -15 -55")]
    public void It_Does_Not_Leave_Its_Block(string block, string style, string scrolls, string expected)
    {
        var root = LayOut($"{Tall(100)}<div style='{block}'>{string.Format(Header, style)}{Tall(500)}</div>{Tall(3000)}");

        Assert.Equal(expected, InWindow(Sticky(root).StickyPosition, scrolls));
    }

    [Fact(Timeout = 600000)]
    public void At_The_Bottom_It_Does_Not_Leave_Its_Block_Either()
    {
        var root = LayOut($"{Tall(1000)}<div>{string.Format(Header, "bottom:0")}{Tall(1200)}</div>{Tall(3000)}");

        Assert.Equal("1000 769 718 700", InWindow(Sticky(root).StickyPosition, "0 231 282 300"));
    }

    /// <summary>
    /// The block is the one that CSS means. A block that is only there for the words next to the header, or for the header in
    /// an inline element, as custom elements are, is none: the header would go away with that at once.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Its_Block_Is_No_Anonymous_One()
    {
        // As Broiler.HTML has <section>…<app-header><div sticky></app-header>…</section>.
        var page = new LayoutTestPage("1024px");
        LayoutTestPage.Styled(page.Block, "height:300px");
        var section = LayoutTestPage.Box(page.Block);
        var anonymous = CssBoxHelper.CreateBlock(section, new Uri("file:///page.html"));
        var element = LayoutTestPage.Box(anonymous, box => box.IsBlockifiedInlineSplit = true);
        var header = LayoutTestPage.Styled(element, "position:sticky;top:0;height:50px");
        LayoutTestPage.Styled(section, "height:700px");
        page.Layout();

        Assert.Equal("300 0 0 -40", InWindow(header.StickyPosition, "0 400 960 1040"));
    }

    /// <summary>An inline element that a block in it has broken sticks as one: its parts keep to each other.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Parts_Of_A_Broken_Element_Stick_As_One(bool placed)
    {
        // As Broiler.HTML has <app-header sticky><div 50px><div 30px></app-header>: a line that is empty, and a box around each block.
        var page = new LayoutTestPage("1024px");
        LayoutTestPage.Styled(page.Block, "height:1500px");
        var element = new CssBox(null, new HtmlTag("app-header", false), new Uri("file:///page.html"));
        CssBox Part(string style)
        {
            var part = LayoutTestPage.Styled(page.Block, "position:sticky;bottom:0;" + style);
            element.AddSplitFragment(part);
            return part;
        }

        Part("display:inline");
        var first = Part("");
        LayoutTestPage.Styled(first, "height:50px");
        var second = Part("");
        LayoutTestPage.Styled(second, "height:30px");
        LayoutTestPage.Styled(page.Block, "height:3000px");

        try
        {
            NativeAnchorPlacement.Enabled = placed;
            page.Layout();
        }
        finally
        {
            NativeAnchorPlacement.Enabled = false;
        }

        Assert.Equal(new RectangleF(0, 1500, 1024, 80), first.StickyPosition!.InFlow);
        Assert.Equal(first.StickyPosition, second.StickyPosition);
        Assert.Equal(placed ? 688 : 1500, first.Location.Y);
        Assert.Equal(first.Location.Y + 50, second.Location.Y);
    }

    /// <summary>
    /// A layout that puts boxes where they stick has them there while nothing is scrolled, and says how far that is from
    /// where the flow has them.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void It_Says_How_Far_The_Layout_Has_Moved_The_Box()
    {
        var header = Sticky(LayOut(Tall(1500) + string.Format(Header, "bottom:0") + Tall(3000), placed: true));

        Assert.Equal(718, header.Location.Y);
        Assert.Equal(new SizeF(0, -782), header.StickyPosition!.LaidOutBy);
        Assert.Equal("718 718 717 500", InWindow(header.StickyPosition, "0 782 783 1000"));

        header = Sticky(LayOut(Tall(1500) + string.Format(Header, "bottom:0") + Tall(3000)));

        Assert.Equal(1500, header.Location.Y);
        Assert.Equal(SizeF.Empty, header.StickyPosition!.LaidOutBy);
        Assert.Equal("718 718 717 500", InWindow(header.StickyPosition, "0 782 783 1000"));
    }

    [Theory]
    [InlineData("top:10%", 76.8)]
    [InlineData("top:2em;font-size:20px", 40)]
    [InlineData("top:calc(10% + 5px)", 81.8)]
    public void An_Inset_Can_Be_Any_Length(string style, double expected)
    {
        var header = Sticky(LayOut(Tall(300) + string.Format(Header, style) + Tall(3000), scalesFont: true));

        Assert.Equal(expected, header.StickyPosition!.Top!.Value, 1);
        Assert.Null(header.StickyPosition.Bottom);
    }

    [Theory]
    [InlineData("position:sticky")]
    [InlineData("position:sticky;top:auto")]
    [InlineData("position:relative;top:0")]
    public void Without_An_Inset_Or_Another_Position_It_Does_Not_Stick(string style)
    {
        var root = LayOut($"{Tall(300)}<div style='height:50px;{style}'></div>{Tall(3000)}");

        Assert.All(Boxes(root), static box => Assert.Null(box.StickyPosition));
    }

    /// <summary>
    /// What scrolls the box is what it sticks to: a box around it, as soon as a script could scroll that. One that only clips
    /// what is in it is none.
    /// </summary>
    [Theory]
    [InlineData("overflow:hidden", false)]
    [InlineData("overflow:auto", false)]
    [InlineData("overflow:scroll", false)]
    [InlineData("overflow-x:hidden", false)]
    [InlineData("overflow-y:auto", false)]
    [InlineData("overflow:clip", true)]
    [InlineData("overflow-x:clip", true)]
    [InlineData("contain:paint", true)]
    [InlineData("transform:translate(30px,20px)", true)]
    [InlineData("position:absolute", true)]
    [InlineData("position:fixed", true)]
    public void It_Sticks_To_The_Window_Unless_A_Box_Around_It_Scrolls(string around, bool sticksToWindow)
    {
        var root = LayOut($"<div style='{around}'>{string.Format(Header, "top:0")}{Tall(500)}</div>{Tall(3000)}");

        Assert.Equal(sticksToWindow, Sticky(root).StickyPosition is not null);
    }

    /// <summary>The <c>overflow</c> of the root element is that of the window, and so is the one of the body, unless both have one.</summary>
    [Theory]
    [InlineData("", "overflow:auto", true)]
    [InlineData("overflow-x:hidden", "", true)]
    [InlineData("overflow-x:hidden", "overflow-x:hidden", false)]
    public void The_Overflow_Of_The_Page_Is_That_Of_The_Window(string html, string body, bool sticksToWindow)
    {
        var root = LayOut($"<html style='display:block;{html}'><body style='display:block;{body}'>{string.Format(Header, "top:0")}{Tall(500)}</body></html>");

        Assert.Equal(sticksToWindow, Sticky(root).StickyPosition is not null);
    }

    /// <summary>A box that does not contain an absolutely positioned one does not scroll what is in that, either.</summary>
    [Theory]
    [InlineData("", true)]
    [InlineData("position:relative", false)]
    public void It_Is_Scrolled_By_What_Contains_It(string scroller, bool sticksToWindow)
    {
        var root = LayOut($"<div style='overflow:hidden;{scroller}'><div style='position:absolute'>{string.Format(Header, "top:0")}{Tall(500)}</div></div>");

        Assert.Equal(sticksToWindow, Sticky(root).StickyPosition is not null);
    }

    /// <summary>A header of a table, and the row and the group of it, stay in the table. The last two have no box of their own in the layout.</summary>
    [Theory]
    [InlineData("position:sticky;top:0", "", "")]
    [InlineData("", "position:sticky;top:0", "")]
    [InlineData("", "", "position:sticky;top:0")]
    public void A_Header_Of_A_Table_Stays_In_That(string cell, string row, string group)
    {
        string body = string.Concat(Enumerable.Repeat("<div style='display:table-row'><div style='display:table-cell;height:40px'></div></div>", 10));
        var root = LayOut($"{Tall(100)}<div style='display:table;border-spacing:0'>"
            + $"<div style='display:table-header-group;{group}'><div style='display:table-row;{row}'><div style='display:table-cell;height:40px;{cell}'></div></div></div>"
            + $"<div style='display:table-row-group'>{body}</div></div>{Tall(3000)}");

        Assert.Equal("100 1 0 0 -1 -40", InWindow(Sticky(root).StickyPosition, "0 99 200 500 501 540"));
    }

    [Fact(Timeout = 600000)]
    public void Words_Stick_By_Their_Lines()
    {
        var root = LayOut($"{Tall(300)}<div><span style='position:sticky;top:0'>Sticky words</span>{Tall(700)}</div>{Tall(3000)}");
        var words = Sticky(root);

        Assert.Equal(new RectangleF(0, 300, 96, 16), words.StickyPosition!.InFlow);
        Assert.Equal("300 0 0 -16", InWindow(words.StickyPosition, "0 400 1000 1016"));
    }

    /// <summary>What is absolutely positioned in a header is placed by it. It was placed by the window, whatever the header is.</summary>
    [Fact(Timeout = 600000)]
    public void It_Contains_What_Is_Absolutely_Positioned_In_It()
    {
        var root = LayOut($"{Tall(300)}<div style='position:sticky;top:0;height:50px'>"
            + $"<div style='position:absolute;top:100%;left:20px;width:200px;height:60px'></div></div>{Tall(3000)}");

        Assert.Equal(new PointF(20, 350), Boxes(root).First(static box => box.Position == "absolute").Location);
    }

    /// <summary>The painter gets it with the fragment, which is a stacking context whatever its <c>z-index</c>.</summary>
    [Fact(Timeout = 600000)]
    public void The_Fragment_Says_How_It_Sticks()
    {
        var root = LayOut(Tall(300) + string.Format(Header, "top:0") + Tall(3000));
        var header = Fragments(FragmentTreeBuilder.Build(root)).Single(static fragment => fragment.Sticky is not null);

        Assert.Same(Sticky(root).StickyPosition, header.Sticky);
        Assert.True(header.CreatesStackingContext);
        Assert.Equal(0, header.StackLevel);

        static IEnumerable<Fragment> Fragments(Fragment fragment) => fragment.Children.SelectMany(Fragments).Prepend(fragment);
    }
}
