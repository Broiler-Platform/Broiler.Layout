using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// <c>fit-content</c>, <c>min-content</c> and <c>max-content</c> are the height of what is in a box, all three alike, as
/// its <c>height</c>, its <c>min-height</c> or its <c>max-height</c> (CSS Sizing 3 §5.1). Where the box has an
/// <c>aspect-ratio</c>, they are the height that this makes of its width.
/// </summary>
/// <remarks>
/// <para>
/// The layout of a box on a line, which the items of a flex column come through first, read such a height as a length, and
/// that came to 0: an inline-block and an item that its column does not stretch were 0px tall, and what came next was drawn
/// over them. As a limit, they held nothing, but for an item of a column with a height.
/// </para>
/// <para>
/// All sizes are those of Chromium 159. Unless a test says otherwise, a box holds one of 30px by 40px, in a block 400px
/// wide. Each test writes <c>fit-content</c>, and is run with the other two in its place as well.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(HeightByContentTests))]
[CollectionDefinition(nameof(HeightByContentTests), DisableParallelization = true)]
public sealed class HeightByContentTests
{
    private const string Column = "display:flex;flex-direction:column;";
    private const string UnstretchedColumn = Column + "align-items:flex-start;";
    private const string Row = "display:flex;align-items:flex-start;";

    private static readonly string[] Keywords = ["fit-content", "min-content", "max-content"];

    /// <summary>What can be in a container, and what the box there says about itself.</summary>
    private static readonly (string Container, string Box)[] Places =
    [
        (UnstretchedColumn, ""), (Column, ""), (Column, "width:50px;"), (UnstretchedColumn + "height:300px;", ""),
        ("", "display:inline-block;"), ("", "display:inline-flex;align-items:flex-start;"),
        ("", "display:inline-grid;align-content:start;"), ("", ""), ("", "float:left;"), (Row, ""),
        ("position:relative;", "position:absolute;"),
    ];

    /// <summary>An item that its column does not stretch, and a box on a line, is as tall as what is in it.</summary>
    [Theory]
    [InlineData(UnstretchedColumn, "", "30x40")]
    [InlineData(Column, "width:50px", "50x40")]
    [InlineData(Column, "align-self:center", "30x40")]
    [InlineData(Column, "margin-left:auto", "30x40")]
    [InlineData(UnstretchedColumn + "flex-wrap:wrap", "", "30x40")]
    [InlineData("display:inline-flex;flex-direction:column;align-items:flex-start", "", "30x40")]
    [InlineData(UnstretchedColumn, "display:flex", "30x40")]
    [InlineData(UnstretchedColumn, "display:grid", "30x40")]
    [InlineData(UnstretchedColumn, "padding:5px;border:3px solid", "46x56")]
    [InlineData(UnstretchedColumn, "padding:5px;border:3px solid;box-sizing:border-box", "46x56")]
    [InlineData("", "display:inline-block", "30x40")]
    [InlineData("", "display:inline-block;width:50px", "50x40")]
    [InlineData("", "display:inline-block;padding:5px;border:3px solid;box-sizing:border-box", "46x56")]
    [InlineData("", "display:inline-flex", "30x40")]
    [InlineData("", "display:inline-flex;flex-direction:column", "30x40")]
    [InlineData("", "display:inline-grid", "30x40")]
    public void A_Height_By_The_Content_Is_That_Of_The_Content(string container, string box, string size) =>
        AssertSize(size, container, box + ";height:fit-content");

    /// <summary>Controls, which pass before and after: other boxes.</summary>
    [Theory]
    [InlineData(Column, "", "400x40")]
    [InlineData(UnstretchedColumn + "height:300px", "", "30x40")]
    [InlineData(UnstretchedColumn + "min-height:300px", "", "30x40")]
    [InlineData(UnstretchedColumn + "height:20px", "", "30x40")]
    [InlineData("display:flex", "", "30x40")]
    [InlineData("display:grid", "", "400x40")]
    [InlineData("", "", "400x40")]
    [InlineData("", "float:left", "30x40")]
    [InlineData("position:relative", "position:absolute", "30x40")]
    public void Control_Other_Boxes_Keep_Their_Sizes(string container, string box, string size) =>
        AssertSize(size, container, box + ";height:fit-content");

    /// <summary>
    /// 50px wide, an item of a column is as tall as its ratio makes it, whatever its content needs. Any other box is no
    /// shorter than its content, unless it has a <c>min-height</c> or scrolls, as with <c>height: auto</c>.
    /// </summary>
    [Theory]
    [InlineData("aspect-ratio:5", "50x10", "50x40")]
    [InlineData("aspect-ratio:2", "50x25", "50x40")]
    [InlineData("aspect-ratio:1/2", "50x100", "50x100")]
    [InlineData("aspect-ratio:5;min-height:0", "50x10", "50x10")]
    [InlineData("aspect-ratio:5;min-height:20px", "50x20", "50x20")]
    [InlineData("aspect-ratio:5;overflow:hidden", "50x10", "50x10")]
    [InlineData("aspect-ratio:1/2;max-height:60px", "50x60", "50x60")]
    [InlineData("aspect-ratio:1/2;padding:5px", "60x110", "60x110")]
    [InlineData("aspect-ratio:1/2;padding:5px;box-sizing:border-box", "50x100", "50x100")]
    public void With_A_Ratio_It_Is_What_That_Makes_Of_The_Width(string style, string item, string other)
    {
        foreach (string column in (string[])[Column, UnstretchedColumn, Column + "height:300px"])
            AssertSize(item, column, $"width:50px;{style};height:fit-content");

        foreach (var (container, box) in ((string, string)[])
            [("", "display:inline-block;"), ("", "display:inline-flex;"), ("", ""), ("", "float:left;"), (Row, ""),
             ("display:grid;align-items:start;justify-items:start", "")])
        {
            AssertSize(other, container, $"{box}width:50px;{style};height:fit-content");
        }
    }

    /// <summary>The same without a width: the box has that of its content, or of its column, and its ratio goes by that.</summary>
    [Theory]
    [InlineData(UnstretchedColumn, "aspect-ratio:2", "30x15")]
    [InlineData(UnstretchedColumn, "aspect-ratio:1/2", "30x60")]
    [InlineData(Column, "aspect-ratio:2", "400x200")]
    [InlineData(Column, "aspect-ratio:50", "400x8")]
    [InlineData("", "display:inline-block;aspect-ratio:2", "30x40")]
    [InlineData("", "display:inline-block;aspect-ratio:1/2", "30x60")]
    [InlineData("", "display:inline-flex;aspect-ratio:1/2", "30x60")]
    [InlineData(Row, "aspect-ratio:2", "30x40")]
    [InlineData(Row, "aspect-ratio:1/2", "30x60")]
    public void So_It_Is_Without_A_Width(string container, string box, string size) =>
        AssertSize(size, container, box + ";height:fit-content");

    /// <summary>
    /// As a <c>min-height</c>, a keyword makes any box at least as tall as its content, and as a <c>max-height</c> at the most.
    /// The minimum wins over the maximum, whichever of the two it is, and the padding and borders are on top.
    /// </summary>
    [Theory]
    [InlineData("height:10px;min-height:fit-content", 40)]
    [InlineData("height:100px;max-height:fit-content", 40)]
    [InlineData("height:100px;min-height:fit-content", 100)]
    [InlineData("height:10px;max-height:fit-content", 10)]
    [InlineData("max-height:10px;min-height:fit-content", 40)]
    [InlineData("min-height:100px;max-height:fit-content", 100)]
    [InlineData("height:100px;min-height:60px;max-height:fit-content", 60)]
    [InlineData("height:10px;min-height:fit-content;padding:5px;border:3px solid", 56)]
    [InlineData("height:10px;min-height:fit-content;padding:5px;border:3px solid;box-sizing:border-box", 56)]
    [InlineData("height:100px;max-height:fit-content;padding:5px;border:3px solid;box-sizing:border-box", 56)]
    public void A_Limit_By_The_Content_Holds_A_Box_To_That(string style, double height)
    {
        foreach (var (container, box) in Places)
            AssertHeight(height, container, box + style);
    }

    /// <summary>
    /// So it does where the height is a percentage, or that between <c>top</c> and <c>bottom</c>. A box with a percentage is
    /// laid out in the height that comes to, and was no shorter by its content.
    /// </summary>
    [Theory]
    [InlineData("height:100px;", "height:100%;max-height:fit-content", 40)]
    [InlineData("height:100px;", "height:50%;max-height:fit-content", 40)]
    [InlineData("height:100px;", "height:100%;min-height:fit-content", 100)]
    [InlineData("height:20px;", "height:100%;min-height:fit-content", 40)]
    [InlineData("height:20px;", "height:50%;min-height:fit-content", 40)]
    public void It_Holds_A_Percentage(string containerHeight, string style, double height)
    {
        foreach (var (container, box) in Places)
        {
            // An item of a column shrinks to its content anyway.
            if (!container.StartsWith(Column, StringComparison.Ordinal))
                AssertHeight(height, container + containerHeight, box + style);
        }

        if (style.StartsWith("height:100%;", StringComparison.Ordinal))
        {
            AssertHeight(height, "position:relative;" + containerHeight,
                style.Replace("height:100%;", "position:absolute;top:0;bottom:0;"));
        }
    }

    /// <summary>
    /// With a ratio, a limit is what that makes of the width. Without a width, a box has one from its height, or from a
    /// <c>max-height</c>, and its ratio makes it as tall as that again. Only in a column does it have that of its content.
    /// </summary>
    [Theory]
    [InlineData("width:50px;aspect-ratio:1;height:10px;min-height:fit-content", 50, 50)]
    [InlineData("width:50px;aspect-ratio:5;height:100px;max-height:fit-content", 10, 10)]
    [InlineData("width:50px;aspect-ratio:2;max-height:10px;min-height:fit-content", 25, 25)]
    [InlineData("aspect-ratio:2;height:100px;max-height:fit-content", 15, 100)]
    [InlineData("aspect-ratio:2;max-height:10px;min-height:fit-content", 10, 10)]
    public void With_A_Ratio_A_Limit_Is_What_That_Makes_Of_The_Width(string style, double item, double other)
    {
        AssertHeight(item, UnstretchedColumn, style);

        foreach (var (container, box) in ((string, string)[])[("", "display:inline-block;"), ("", ""), (Row, "")])
            AssertHeight(other, container, box + style);

        // A grid holds its items to a length after that, whatever they say besides.
        if (!style.Contains("max-height:10px"))
            AssertHeight(other, "display:grid;align-items:start;justify-items:start", style);
    }

    /// <summary>
    /// A flex container or a grid that such a limit makes taller or shorter has its items flexed and aligned in the height it
    /// ends up with. It holds <paramref name="item"/>, around a box of 30px by 40px, and then one of 10px by 10px.
    /// </summary>
    [Theory]
    [InlineData(Column + "height:10px;min-height:fit-content", "height:40px", "0+50(0+40(0+40) 40+10)")]
    [InlineData(Column + "max-height:10px;min-height:fit-content", "height:40px", "0+50(0+40(0+40) 40+10)")]
    [InlineData(Column + "height:100px;max-height:fit-content", "flex-grow:1", "0+50(0+40(0+40) 40+10)")]
    [InlineData(Column + "height:100px;max-height:fit-content;justify-content:flex-end", "", "0+50(0+40(0+40) 40+10)")]
    [InlineData("display:flex;flex-direction:column-reverse;height:10px;min-height:fit-content", "", "0+50(10+40(0+40) 0+10)")]
    [InlineData("display:flex;flex-direction:column-reverse;height:100px;max-height:fit-content", "", "0+50(10+40(0+40) 0+10)")]
    [InlineData(Column + "flex-wrap:wrap;height:10px;min-height:fit-content", "", "0+40(0+40(0+40) 0+10)")]
    [InlineData("display:flex;align-items:center;height:100px;max-height:fit-content", "", "0+40(0+40(0+40) 15+10)")]
    [InlineData("display:flex;align-items:flex-end;height:10px;min-height:fit-content", "", "0+40(0+40(0+40) 30+10)")]
    [InlineData("display:flex;max-height:10px;min-height:fit-content", "", "0+40(0+40(0+40) 0+10)")]
    [InlineData("display:flex;flex-wrap:wrap;height:100px;max-height:fit-content", "", "0+40(0+40(0+40) 0+10)")]
    [InlineData("display:grid;height:10px;min-height:fit-content", "", "0+50(0+40(0+40) 40+10)")]
    // An item that is stretched to the height of the container counts as tall as that.
    [InlineData("display:flex;height:100px;max-height:fit-content", "", "0+100(0+100(0+40) 0+10)")]
    [InlineData("display:flex;height:10px;min-height:fit-content", "", "0+10(0+10(0+40) 0+10)")]
    // A control: there is room to grow into.
    [InlineData(Column + "height:100px;min-height:fit-content", "flex-grow:1", "0+100(0+90(0+40) 90+10)")]
    public void Items_Are_Laid_Out_In_The_Height_Their_Container_Ends_Up_With(string container, string item, string expected)
    {
        foreach (string keyword in Keywords)
        {
            var page = new LayoutTestPage("400px");
            Item(With(keyword, container), Item(item, Item("width:30px;height:40px")), Item("width:10px;height:10px"))(page.Block);

            AssertHeights($"{keyword} {expected}", page, keyword);
        }
    }

    /// <summary>
    /// A block that its row would stretch, or make shorter than its content, is held, too, here beside one of 100px or in a row
    /// of 20px. A grid is as tall as its row: its own rows stretch with it.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "max-height:fit-content", 40)]
    [InlineData("display:flex", "max-height:fit-content;padding:5px", 50)]
    [InlineData("display:flex", "max-height:fit-content;width:50px;aspect-ratio:1", 50)]
    [InlineData("display:flex", "min-height:fit-content", 100)]
    [InlineData("display:flex", "max-height:fit-content;display:grid", 100)]
    [InlineData("display:flex;height:20px", "min-height:fit-content", 40)]
    public void A_Block_Stretched_By_Its_Row_Is_Held(string row, string item, double height) =>
        AssertHeight(height, row, item, next: row.Contains("height") ? null : "width:10px;height:100px");

    /// <summary>What comes next is below the box, whether it is an item of a column, on a line or a float that is cleared.</summary>
    [Theory]
    [InlineData("height:fit-content")]
    [InlineData("height:10px;min-height:fit-content")]
    [InlineData("height:100px;max-height:fit-content")]
    public void What_Comes_Next_Is_Below_It(string style)
    {
        foreach (string keyword in Keywords)
        {
            var content = Item("width:30px;height:40px");
            string box = With(keyword, style);

            foreach (var (place, add) in ((string, Action<CssBox>)[])
            [
                ("column", Item(UnstretchedColumn, Item(box, content), Item("width:10px;height:10px"))),
                ("line", parent =>
                {
                    Item("", Item("display:inline-block;vertical-align:top;" + box, content))(parent);
                    Item("height:10px")(parent);
                }),
                ("float", parent =>
                {
                    Item("float:left;" + box, content)(parent);
                    Item("clear:both;height:10px")(parent);
                }),
            ])
            {
                var page = new LayoutTestPage("400px");
                add(page.Block);
                page.Layout();

                var next = (place == "column" ? page.Block.Boxes[0] : page.Block).Boxes[1];
                Assert.Equal($"{place} {keyword} 40", $"{place} {keyword} {Rounded(next.Location.Y - page.Block.ClientTop)}");
            }
        }
    }

    /// <summary>
    /// A percentage in the box is one of nothing, as its height comes of its content, but where a ratio makes that: then it is
    /// one of the ratio's height. A box at its bottom stands there.
    /// </summary>
    [Theory]
    [InlineData(UnstretchedColumn, "", "", "0+0 0+40 35+5")]
    [InlineData(UnstretchedColumn, "", "aspect-ratio:1;", "0+25 25+40 45+5")]
    [InlineData(UnstretchedColumn, "", "aspect-ratio:5;", "0+5 5+40 5+5")]
    [InlineData("", "display:inline-block;vertical-align:top;", "", "0+0 0+40 35+5")]
    [InlineData("", "display:inline-block;vertical-align:top;", "aspect-ratio:1;", "0+25 25+40 60+5")]
    [InlineData("", "", "aspect-ratio:1;", "0+25 25+40 60+5")]
    public void What_Is_In_It_Goes_By_Its_Height(string container, string box, string ratio, string expected)
    {
        foreach (string keyword in Keywords)
        {
            var page = new LayoutTestPage("400px");
            Item(container, Item(With(keyword, $"{box}position:relative;width:50px;{ratio}height:fit-content"),
                Item("width:10px;height:50%"), Item("width:30px;height:40px"),
                Item("position:absolute;bottom:0;left:0;width:5px;height:5px")))(page.Block);

            page.Layout();

            Assert.Equal($"{keyword} {expected}", $"{keyword} {Heights(page.Block.Boxes[0].Boxes[0])}");
        }
    }

    /// <summary>A box that scrolls has the height of all of its lines, here two of 16px.</summary>
    [Theory]
    [InlineData("height:fit-content")]
    [InlineData("height:10px;min-height:fit-content")]
    [InlineData("height:100px;max-height:fit-content")]
    public void So_It_Is_For_A_Box_That_Scrolls(string style)
    {
        foreach (string keyword in Keywords)
        {
            foreach (var (container, own) in Places)
            {
                var page = new LayoutTestPage("400px");
                var box = Styled(Styled(page.Block, container), With(keyword, $"{own}width:30px;overflow:hidden;{style}"));
                Words(box, "xxx xxx");

                page.Layout();

                // A flex container and a grid have their text in a box of its own, which the test page does not make.
                if (box.Display is CssConstants.Block or CssConstants.InlineBlock)
                    Assert.Equal($"{container} {own} {keyword} 32", $"{container} {own} {keyword} {Rounded(box.Size.Height)}");
            }
        }
    }

    /// <summary>
    /// Vertical text is laid out on its side, and its width is the height of that. An inline-block with
    /// <c>width: fit-content</c> was 0px wide.
    /// </summary>
    [Theory]
    [InlineData("width:fit-content")]
    [InlineData("width:10px;min-width:fit-content")]
    [InlineData("width:100px;max-width:fit-content")]
    public void Vertical_Text_Has_Such_A_Width(string style)
    {
        foreach (string mode in (string[])["writing-mode:vertical-rl", "writing-mode:vertical-lr"])
        {
            foreach (string keyword in Keywords)
            {
                var page = new LayoutTestPage("400px");
                var box = Styled(Styled(page.Block, ""), With(keyword, $"display:inline-block;{mode};{style}"));
                Styled(box, $"{mode};width:30px;height:40px");

                page.Layout();

                Assert.Equal($"{mode} {keyword} 30x40", $"{mode} {keyword} {Size(box)}");
            }
        }
    }

    /// <summary>
    /// Such a limit holds nothing for a frame, whose content layout does not see, nor for a field, which browsers hold to its
    /// lines, and layout knows only the text in it. Both are empty here, and would be gone if it did.
    /// </summary>
    [Theory]
    [InlineData("iframe")]
    [InlineData("video")]
    [InlineData("textarea")]
    [InlineData("input")]
    public void Frames_And_Fields_Keep_Their_Height(string tag)
    {
        foreach (string keyword in Keywords)
        {
            foreach (string display in (string[])["display:inline-block", "display:block"])
            {
                var page = new LayoutTestPage("400px");
                var box = Tagged(Styled(page.Block, ""), tag, With(keyword, display + ";width:60px;height:30px;max-height:fit-content"));

                page.Layout();

                Assert.Equal($"{display} {keyword} 60x30", $"{display} {keyword} {Size(box)}");
            }
        }
    }

    /// <summary>
    /// Ten columns, each in an item of the one around it, lay out 100 boxes at the most, as with <c>height: auto</c>. Growing
    /// items in a column with a <c>min-height</c> took 3,532, as each was laid out once more to find the height of its content.
    /// </summary>
    [Theory]
    [InlineData("height:500px", "flex-grow:1;height:fit-content")]
    [InlineData("min-height:500px", "flex-grow:1;height:fit-content")]
    [InlineData("height:500px;display:inline-flex", "flex-grow:1;height:fit-content")]
    [InlineData("height:500px;align-items:flex-start", "height:fit-content")]
    [InlineData("align-items:flex-start", "height:fit-content;aspect-ratio:2")]
    [InlineData("display:inline-flex", "height:fit-content;aspect-ratio:2")]
    [InlineData("height:500px", "height:fit-content;aspect-ratio:1/2;width:500px")]
    [InlineData("height:500px;min-height:fit-content", "flex-grow:1")]
    [InlineData("height:500px;max-height:fit-content", "flex-grow:1")]
    [InlineData("height:500px", "flex-grow:1;height:20px;min-height:fit-content")]
    public void Nested_Boxes_Do_Not_Double_The_Work_Per_Level(string column, string item)
    {
        foreach (string keyword in Keywords)
        {
            var page = new LayoutTestPage("800px");
            var parent = page.Block;

            for (int level = 0; level < 10; level++)
                parent = Styled(Styled(parent, With(keyword, Column + column)), With(keyword, item));

            Styled(parent, "width:30px;height:40px");

            LayoutWorkTrace.Reset();
            LayoutWorkTrace.Enabled = true;
            long laidOut;
            try
            {
                page.Layout();
                laidOut = LayoutWorkTrace.Counts().GetValueOrDefault(LayoutWorkTrace.Counters.BoxesLaidOut);
            }
            finally
            {
                LayoutWorkTrace.Enabled = false;
                LayoutWorkTrace.Reset();
            }

            Assert.True(laidOut <= 100, $"{keyword}: {laidOut} boxes laid out for 10 nested columns");
            page.AssertNothingWaits();
        }
    }

    private static string With(string keyword, string style) => style.Replace("fit-content", keyword);

    private static void AssertSize(string size, string container, string style) => AssertBox(size, container, style, Size);

    private static void AssertHeight(double height, string container, string style, string? next = null) =>
        AssertBox(Rounded(height), container, style, box => Rounded(box.Size.Height), next);

    /// <summary>
    /// Lays out a box with <paramref name="style"/>, around one of 30px by 40px, with each keyword, and compares what
    /// <paramref name="measure"/> says of it, after one layout of the page and after two.
    /// </summary>
    private static void AssertBox(
        string expected, string container, string style, Func<CssBox, string> measure, string? next = null)
    {
        foreach (string keyword in Keywords)
        {
            var page = new LayoutTestPage("400px");
            var parent = Styled(page.Block, container);
            var box = Styled(parent, With(keyword, style));
            Styled(box, "width:30px;height:40px");

            if (next is not null)
                Styled(parent, next);

            string where = $"[{container}] [{With(keyword, style)}]";

            for (int layout = 0; layout < 2; layout++)
            {
                page.Layout();
                Assert.Equal($"{where} {expected}", $"{where} {measure(box)}");
                page.AssertNothingWaits();
            }
        }
    }

    private static void AssertHeights(string expected, LayoutTestPage page, string keyword)
    {
        for (int layout = 0; layout < 2; layout++)
        {
            page.Layout();
            Assert.Equal(expected, $"{keyword} {Heights(page.Block)}");
            page.AssertNothingWaits();
        }
    }

    private static string Size(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.Size.Height)}";
}
