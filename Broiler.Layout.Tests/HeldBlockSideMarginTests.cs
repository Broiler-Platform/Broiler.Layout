using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS2.1 §10.4: a block of <c>auto</c> width that <c>max-width</c> or <c>min-width</c> holds to another
/// width has its side margins solved for that one (§10.3.3), as if it were its <c>width</c>: the
/// <c>auto</c> ones share what it leaves of its containing block, and where there are none, or no space
/// for them, one gives way, in right-to-left text the left one.
/// </summary>
/// <remarks>
/// <para>
/// Only a block with a <c>width</c> had them solved. With <c>max-width: 600px</c> and
/// <c>margin: 0 auto</c>, as pages centre a column that may be narrower, a block stood at the left of its
/// container, and so did any held one in right-to-left text.
/// </para>
/// <para>
/// Each block is given as how far it is from the left of its container's content box, and, after a slash,
/// how wide it is, as measured in Chromium 159. The seven of a set are for the margins of
/// <see cref="Margins"/>, in that order. See <see cref="BlockSideMarginTests"/> for blocks with a width,
/// and <see cref="WidthLimitMarginTests"/> for the width the limits leave with margins.
/// </para>
/// </remarks>
public sealed class HeldBlockSideMarginTests
{
    private static readonly (string Left, string Right)[] Margins =
        [("0", "0"), ("auto", "auto"), ("auto", "0"), ("0", "auto"), ("auto", "10px"), ("10px", "auto"), ("10px", "20px")];

    /// <summary>
    /// In a container 1000px wide, a block with <c>max-width: 600px</c> and <c>margin: 0 auto</c>, and one
    /// with <c>margin: 0 20px</c>; in 300px, one with <c>min-width: 400px</c> and <c>margin: 0 20px</c>;
    /// and in 500px one that nothing holds, with <c>max-width: 600px</c> and <c>margin: 0 20px</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("block")]
    [InlineData("flex item")]
    [InlineData("column flex item")]
    [InlineData("grid item")]
    [InlineData("float")]
    [InlineData("inline-block")]
    [InlineData("table cell")]
    [InlineData("positioned")]
    public void In_Any_Container_A_Held_Block_Has_Its_Margins(string container)
    {
        Assert.Equal("200/600 20/600 20/400 20/460", Blocks("ltr"));
        Assert.Equal("200/600 380/600 -120/400 20/460", Blocks("rtl"));

        string Blocks(string direction) => string.Join(" ", new[]
        {
            ("1000px", "max-width:600px;margin-left:auto;margin-right:auto"),
            ("1000px", "max-width:600px;margin-left:20px;margin-right:20px"),
            ("300px", "min-width:400px;margin-left:20px;margin-right:20px"),
            ("500px", "max-width:600px;margin-left:20px;margin-right:20px"),
        }.Select(held =>
        {
            var page = new LayoutTestPage("1000px");
            var box = Container(page, container, direction, held.Item1);
            var block = Styled(box, $"direction:{direction};height:10px;{held.Item2}");

            page.Layout();
            return Place(block, box);
        }));
    }

    /// <summary>
    /// A block 50px wide by its maximum in 200px, and one 200px wide by its minimum in 160px, which leaves
    /// nothing for <c>auto</c> margins and overflows at the end of the text.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("200px", "max-width:50px", "0 75 150 0 140 10 10", "150 75 150 0 140 10 130")]
    [InlineData("200px", "max-width:25%", "0 75 150 0 140 10 10", "150 75 150 0 140 10 130")]
    [InlineData("200px", "max-width:calc(100% - 150px)", "0 75 150 0 140 10 10", "150 75 150 0 140 10 130")]
    [InlineData("200px", "max-width:50px;padding-left:10px;box-sizing:border-box", "0 75 150 0 140 10 10", "150 75 150 0 140 10 130")]
    [InlineData("160px", "min-width:200px", "0 0 0 0 0 10 10", "-40 -40 -40 -40 -50 -40 -60")]
    [InlineData("160px", "min-width:125%", "0 0 0 0 0 10 10", "-40 -40 -40 -40 -50 -40 -60")]
    [InlineData("160px", "min-width:200px;max-width:100px", "0 0 0 0 0 10 10", "-40 -40 -40 -40 -50 -40 -60")]
    public void Each_Pair_Of_Margins(string containerWidth, string limits, string ltr, string rtl)
    {
        string width = containerWidth == "200px" ? "50" : "200";

        Assert.Equal(Each(ltr, width), Blocks(limits, "ltr", containerWidth));
        Assert.Equal(Each(rtl, width), Blocks(limits, "rtl", containerWidth));
    }

    /// <summary>
    /// The initial <c>min-width: 0</c> holds a block, too, whose margins leave it less than nothing, and its
    /// padding is outside of that. In 400px, a block with margins of 300px was -200px wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("margin-left:300px;margin-right:300px", "300/0", "100/0")]
    [InlineData("margin-left:auto;margin-right:500px", "0/0", "-100/0")]
    [InlineData("margin-left:500px;margin-right:auto", "500/0", "400/0")]
    [InlineData("margin-left:300px;margin-right:300px;padding-left:20px;padding-right:20px", "300/40", "60/40")]
    [InlineData("margin-left:300px;margin-right:80px;padding-left:20px;padding-right:20px", "300/40", "280/40")]
    [InlineData("margin-left:auto;margin-right:auto;padding-left:40px;max-width:30px;box-sizing:border-box", "180/40", "180/40")]
    public void No_Block_Is_Narrower_Than_Its_Padding(string style, string ltr, string rtl)
    {
        foreach (string direction in (string[])["ltr", "rtl"])
        {
            var page = new LayoutTestPage("400px");
            var box = Container(page, "block", direction, "400px");
            var block = Styled(box, $"direction:{direction};height:10px;{style}");

            page.Layout();
            Assert.Equal(direction == "ltr" ? ltr : rtl, Place(block, box));
        }
    }

    /// <summary>
    /// Beside a float 100px wide and 30px tall in 600px, a block with <c>overflow: hidden</c> has its
    /// margins solved for the 500px the float leaves. Its <c>min-width</c> holds it there, too, where it was
    /// narrowed to that room: wider than it, the block goes below the float. The margin that gives way may
    /// lie under the float, and keeps no block from fitting beside it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("left", "ltr", "max-width:300px", "100/300 200/300 300/300 100/300 290/300 100/300 100/300", "")]
    [InlineData("left", "rtl", "max-width:300px", "300/300 200/300 300/300 100/300 290/300 100/300 280/300", "")]
    [InlineData("right", "ltr", "max-width:300px", "0/300 100/300 200/300 0/300 200/300 10/300 10/300", "")]
    [InlineData("right", "rtl", "max-width:300px", "200/300 100/300 200/300 0/300 200/300 10/300 200/300", "")]
    [InlineData("left", "ltr", "min-width:500px", "100/500 100/500 100/500 100/500 100/500 100/500 100/500", "")]
    [InlineData("left", "rtl", "min-width:500px", "100/500 100/500 100/500 100/500 0/590 100/500 10/570", "4 6")]
    [InlineData("right", "ltr", "min-width:500px", "0/500 0/500 0/500 0/500 0/500 10/590 10/570", "5 6")]
    [InlineData("right", "rtl", "min-width:500px", "0/500 0/500 0/500 0/500 0/500 0/500 0/500", "")]
    [InlineData("left", "ltr", "min-width:510px", "0/600 0/600 0/600 0/600 0/590 10/590 10/570", "0 1 2 3 4 5 6")]
    [InlineData("left", "rtl", "min-width:700px", "-100/700 -100/700 -100/700 -100/700 -110/700 -100/700 -120/700", "0 1 2 3 4 5 6")]
    public void Beside_A_Float(string side, string direction, string limits, string expected, string below)
    {
        var tops = new List<double>();

        Assert.Equal(expected, Blocks(limits + ";overflow:hidden", direction, "600px",
            box => Styled(box, $"direction:{direction};float:{side};width:100px;height:30px"),
            block => tops.Add(block.Location.Y - block.ParentBox!.ClientTop)));

        var isBelow = below.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet();
        Assert.Equal(Enumerable.Range(0, Margins.Length).Select(i => isBelow.Contains(i) ? 30.0 : 0), tops);
    }

    /// <summary>
    /// The same holds for a block with a <c>width</c>, which had to fit with both its margins: a 500px one
    /// with <c>margin-right: 20px</c> after a 100px left float in 600px went below the float.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Margin_That_Gives_Way_Keeps_No_Block_Below_A_Float()
    {
        var page = new LayoutTestPage("600px");
        Styled(page.Block, "float:left;width:100px;height:30px");
        var block = Styled(page.Block, "overflow:hidden;width:500px;height:10px;margin-right:20px");

        page.Layout();

        Assert.Equal("100/500", Place(block, page.Block));
        Assert.Equal(0, block.Location.Y, 1);
    }

    /// <summary>
    /// The same boxes laid out in a page 1000, 600, 160 and again 1000px wide are held in each, or not, and
    /// have their margins solved for it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "max-width:200px;margin-left:auto;margin-right:auto", "400/200 200/200 0/160 400/200")]
    [InlineData("ltr", "max-width:200px;margin-left:auto", "800/200 400/200 0/160 800/200")]
    [InlineData("rtl", "max-width:200px", "800/200 400/200 0/160 800/200")]
    [InlineData("rtl", "max-width:200px;margin-left:10px;margin-right:20px", "780/200 380/200 10/130 780/200")]
    [InlineData("rtl", "max-width:50%;margin-left:10px;margin-right:20px", "480/500 280/300 60/80 480/500")]
    [InlineData("rtl", "min-width:400px;margin-left:10px;margin-right:20px", "10/970 10/570 -260/400 10/970")]
    public void Each_Layout_Solves_Them_For_Its_Own_Width(string direction, string style, string expected)
    {
        foreach (string container in (string[])["block", "flex item", "float", "table cell"])
        {
            var page = new LayoutTestPage("1000px");
            var box = Container(page, container, direction, "100%");
            var block = Styled(box, $"direction:{direction};height:10px;{style}");

            Assert.Equal(expected, AtEach(page, () => Place(block, box), "1000px", "600px", "160px", "1000px"));
        }
    }

    /// <summary>
    /// So does each beside a float 100px wide, in right-to-left text, in a page 1000, 600, 260 and again
    /// 1000px wide.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Beside_A_Float_Each_Layout_Does_Too()
    {
        var page = new LayoutTestPage("1000px");
        page.Block.Direction = "rtl";
        Styled(page.Block, "direction:rtl;float:left;width:100px;height:30px");
        var block = Styled(page.Block, "direction:rtl;overflow:hidden;height:10px;max-width:200px");

        Assert.Equal("800/200 400/200 100/160 800/200",
            AtEach(page, () => Place(block, page.Block), "1000px", "600px", "260px", "1000px"));
    }

    /// <summary>
    /// A block is beside the floats at the height of its first line, and not at that it had in the layout
    /// before. In a page 60px wide its text is on three lines, which reach the second float, 20px down. In
    /// 400px it is on one, beside the first float alone, 50px in, and stood beside the second one, 150px in.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Beside_Floats_No_Layout_Goes_By_The_Last_Ones_Height()
    {
        var page = new LayoutTestPage("60px");
        Styled(page.Block, "float:left;width:50px;height:20px");
        Styled(page.Block, "float:left;clear:left;width:150px;height:30px");
        var block = Styled(page.Block, "overflow:hidden;max-width:120px");
        Words(block, "abcd abcd abcd");

        page.Layout();
        Assert.Equal(48, block.ActualBottom - block.Location.Y, 1);

        Assert.Equal("50/120", AtEach(page, () => Place(block, page.Block), "400px"));
        Assert.Equal(16, block.ActualBottom - block.Location.Y, 1);
    }

    /// <summary>
    /// A page of no given width is laid out in unbounded space first, to find how wide its content is, and
    /// the margins of a held block take none of that. It is 300px wide for the first block here, and the
    /// second one, 200px wide by its maximum, is then in the middle of it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Page_Of_No_Given_Width_Is_As_Wide_As_Its_Content()
    {
        var page = new LayoutTestPage("auto");
        Styled(page.Block, "width:300px;height:5px");
        var block = Styled(page.Block, "height:10px;max-width:200px;margin-left:auto;margin-right:auto");
        var environment = page.Root.LayoutEnvironment;

        page.Root.Size = new SizeF(99999, 0);
        page.Layout();
        Assert.Equal(300, environment.ActualSize.Width, 1);

        page.Root.Size = new SizeF(environment.ActualSize.Width, 0);
        page.Layout();
        Assert.Equal("50/200", Place(block, page.Block));
    }

    /// <summary>
    /// In vertical text, it is <c>max-height</c> and <c>min-height</c> that hold a block along the lines, in
    /// a flex item 200px tall, and its top and bottom margins that are solved. <c>max-width</c> lies across
    /// the lines, and held the height. The five are for no margins, <c>auto 0</c>, an <c>auto</c> top one,
    /// an <c>auto</c> bottom one, and <c>0 auto</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "max-height:40px", "0/40 80/40 160/40 0/40 0/40")]
    [InlineData("rtl", "max-height:40px", "160/40 80/40 160/40 0/40 160/40")]
    [InlineData("ltr", "min-height:240px", "0/240 0/240 0/240 0/240 0/240")]
    [InlineData("rtl", "min-height:240px", "-40/240 -40/240 -40/240 -40/240 -40/240")]
    [InlineData("ltr", "max-width:40px", "0/200 0/200 0/200 0/200 0/200")]
    [InlineData("rtl", "max-width:40px", "0/200 0/200 0/200 0/200 0/200")]
    public void In_Vertical_Text_The_Height_Is_Held(string direction, string limits, string expected)
    {
        foreach (string writingMode in (string[])["vertical-rl", "vertical-lr"])
        {
            string text = $"direction:{direction};writing-mode:{writingMode};";

            Assert.Equal(expected, string.Join(" ", new[]
            {
                "", "margin-top:auto;margin-bottom:auto", "margin-top:auto", "margin-bottom:auto", "margin-left:auto;margin-right:auto",
            }.Select(margins =>
            {
                var page = new LayoutTestPage("800px");
                var item = Styled(Styled(page.Block, "display:flex"), text + "width:300px;height:200px");
                var block = Styled(item, $"{text}{margins};{limits}");

                page.Layout();
                return $"{Round(block.Location.Y - item.Location.Y)}/{Round(block.ActualBottom - block.Location.Y)}";
            })));
        }
    }

    /// <summary>
    /// So is that of a page that is vertical as a whole, whose lines are as long as the view is high, 768px.
    /// What a limit leaves of them is nothing for the side margins of the <c>body</c>: with
    /// <c>margin: 0 auto</c> it stays at the side its lines begin at.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical-lr", "max-height:300px", 0, 300)]
    [InlineData("vertical-rl", "max-height:300px", 974, 300)]
    [InlineData("vertical-lr", "max-width:300px", 0, 768)]
    [InlineData("vertical-rl", "max-width:300px", 974, 768)]
    public void The_Height_Of_A_Vertical_Page_Is_Held(string writingMode, string limit, int left, int height)
    {
        var page = new LayoutTestPage("0");
        var body = Element(Element(page.Root, "html"), "body");
        Style(body, $"writing-mode:{writingMode};margin-left:auto;margin-right:auto;{limit}");
        Styled(body, $"writing-mode:{writingMode};width:50px;height:40px");

        page.Layout();

        Assert.Equal((left, 0, 50, height), (Round(body.Location.X), Round(body.Location.Y),
            Round(body.Size.Width), Round(body.ActualBottom - body.Location.Y)));

        static CssBox Element(CssBox parent, string name) =>
            new(parent, new HtmlTag(name, false, null), new Uri("file:///vertical-page.html")) { Display = CssConstants.Block };
    }

    /// <summary>
    /// A container of the given kind that is <paramref name="width"/> wide, whatever it holds.
    /// </summary>
    private static CssBox Container(LayoutTestPage page, string kind, string direction, string width)
    {
        return kind switch
        {
            "block" => In(page.Block, $"width:{width}"),
            "flex item" => In(In(page.Block, "display:flex"), $"width:{width}"),
            "column flex item" => In(In(page.Block, $"display:flex;flex-direction:column;width:{width}"), ""),
            "grid item" => In(In(page.Block, $"display:grid;grid-template-columns:{width}"), ""),
            "float" => In(page.Block, $"float:left;width:{width}"),
            "inline-block" => In(In(page.Block, ""), $"display:inline-block;width:{width}"),
            "table cell" => In(In(In(In(page.Block, $"display:table;table-layout:fixed;width:{width}"), "display:table-row-group"), "display:table-row"), "display:table-cell"),
            "positioned" => In(page.Block, $"position:absolute;left:0;top:0;width:{width}"),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        CssBox In(CssBox parent, string style) => Styled(parent, $"direction:{direction};{style}");
    }

    /// <summary>
    /// Where a block with the given <paramref name="style"/> is in a block <paramref name="containerWidth"/>
    /// wide with each pair of <see cref="Margins"/>, on a page of its own.
    /// </summary>
    private static string Blocks(string style, string direction, string containerWidth,
        Action<CssBox>? before = null, Action<CssBox>? check = null)
    {
        var places = new List<string>();

        foreach (var (left, right) in Margins)
        {
            var page = new LayoutTestPage("800px");
            var box = Container(page, "block", direction, containerWidth);
            before?.Invoke(box);
            var block = Styled(box, $"direction:{direction};height:10px;margin-left:{left};margin-right:{right};{style}");

            page.Layout();
            check?.Invoke(block);
            places.Add(Place(block, box));
        }

        return string.Join(" ", places);
    }

    /// <summary>Each of the <paramref name="lefts"/>, and after it a slash and <paramref name="width"/>.</summary>
    private static string Each(string lefts, string width) =>
        string.Join(" ", lefts.Split(' ').Select(left => $"{left}/{width}"));

    /// <summary>What <paramref name="place"/> finds after each of the page's layouts, at each width in turn.</summary>
    private static string AtEach(LayoutTestPage page, Func<string> place, params string[] widths) =>
        string.Join(" ", widths.Select(width =>
        {
            page.Block.Width = width;
            page.Layout();
            return place();
        }));

    private static string Place(CssBox block, CssBox container) =>
        $"{Round(block.Location.X - container.ClientLeft)}/{Round(block.Size.Width)}";

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
