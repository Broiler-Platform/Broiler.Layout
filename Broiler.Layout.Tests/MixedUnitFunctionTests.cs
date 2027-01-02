using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A function whose units are mixed, as <c>calc(1rem + 4px)</c>, gives a length like any other. The cascade
/// computes one with a single unit, so these are the ones that layout sees.
/// </summary>
/// <remarks>
/// <para>
/// <c>font-size</c> and <c>border-spacing</c> took the first length in it that they knew, 4px here. <c>gap</c>,
/// <c>flex</c>, <c>columns</c> and <c>contain-intrinsic-size</c> split it at its spaces, and a grid with one in its
/// tracks was not laid out by them.
/// </para>
/// <para>
/// The lengths are Chromium's, in a viewport of 800×600px. <see cref="RootFontSizeTests"/> has the same properties
/// with more functions and font sizes of the root, all in <c>rem</c>, and <see cref="ReplacedImageSizingTests"/> and
/// <see cref="CompressibleImageTests"/> have images.
/// </para>
/// </remarks>
public sealed class MixedUnitFunctionTests
{
    public MixedUnitFunctionTests() => CssLengthParser.SetViewportSize(800, 600);

    // ── gap, flex, columns, contain-intrinsic-size ───────────────────────────────────────────

    /// <summary>The gap between two items of 50px, in a container of 600px.</summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", 20)]
    [InlineData("calc(1em + 4px)", 20)]
    [InlineData("calc(1vw + 4px)", 12)]
    [InlineData("calc(10% + 4px)", 64)]
    [InlineData("min(10%, 1rem)", 16)]
    [InlineData("clamp(14px, 1vw + 8px, 18px)", 16)]
    [InlineData("calc((1rem + 4px) * 2)", 40)]
    [InlineData("5px calc(1rem + 4px)", 20)]
    [InlineData("calc(1rem + 4px) 5px", 5)]
    [InlineData("calc(1rem + 4px)5px", 5)] // As minifiers write it.
    [InlineData("calc(1rem + 4px)calc(1em + 1vw)", 24)]
    [InlineData("calc(1rem - 20px)", 0)] // Below 0 counts as 0 (CSS Values 4 §10.12).
    [InlineData("10px 20px", 20)]
    [InlineData(" 10px  20px ", 20)]
    [InlineData("10px\n20px", 20)] // Any white space separates the two: this was no gap at all.
    [InlineData("10px\t20px", 20)]
    [InlineData("\r\n  calc(1rem\r\n    + 4px)\r\n  max(2rem, 4px)\r\n", 32)]
    [InlineData("10px", 10)]
    [InlineData("normal", 0)]
    public void A_Gap_Of_Columns(string gap, double expected)
    {
        foreach (var container in new[] { "display:flex", "display:grid;grid-template-columns:50px 50px" })
        {
            foreach (var property in new[] { "gap", "grid-gap" })
            {
                var page = new LayoutTestPage("600px");
                var box = Styled(page.Block, $"{container};{property}:{gap}");
                Styled(box, "width:50px;height:5px");
                var second = Styled(box, "width:50px;height:5px");
                page.Layout();

                Assert.Equal(expected, second.Location.X - 50, 2);
            }
        }
    }

    [Theory]
    [InlineData("calc(1rem + 4px)", 20)]
    [InlineData("calc(1rem + 4px) 5px", 20)]
    [InlineData("5px calc(1rem + 4px)", 5)]
    [InlineData("calc(1rem - 20px)", 0)]
    public void A_Gap_Of_Rows(string gap, double expected)
    {
        foreach (var container in new[] { "display:flex;flex-direction:column", "display:grid;grid-template-columns:50px" })
        {
            var page = new LayoutTestPage("600px");
            var box = Styled(page.Block, $"{container};gap:{gap}");
            Styled(box, "height:5px");
            var second = Styled(box, "height:5px");
            page.Layout();

            Assert.Equal(expected, second.Location.Y - 5, 2);
        }
    }

    /// <summary>
    /// The gap of a multi-column block is not below 0 either. Before <c>gap</c> took functions, it was 0 there.
    /// </summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", 20)]
    [InlineData("calc(1rem - 20px)", 0)]
    public void A_Gap_Of_A_Multi_Column_Block(string gap, double expected)
    {
        var page = new LayoutTestPage("600px");

        Assert.Equal(expected, Styled(page.Block, $"column-count:2;gap:{gap}").ResolveColumnGap(), 2);
    }

    [Theory]
    [InlineData("0 0 calc(50% - 1rem)", "0", "0", "calc(50% - 1rem)", 284)]
    [InlineData("0 calc(1em + 1vw)", "0", "1", "calc(1em + 1vw)", 24)]
    [InlineData("1 1 calc(1rem + 4px)", "1", "1", "calc(1rem + 4px)", 600)]
    [InlineData("0 0 40px", "0", "0", "40px", 40)]
    [InlineData("0 0 4", "0", "1", "auto", 0)] // Not a basis, and so no declaration.
    [InlineData("30px", "1", "1", "30px", 600)]
    [InlineData("content", "1", "1", "content", 600)]
    [InlineData("30px 0 3", "0", "3", "30px", 30)]
    public void The_Basis_In_Flex(string flex, string grow, string shrink, string basis, double width)
    {
        var page = new LayoutTestPage("600px");
        var item = Styled(Styled(page.Block, "display:flex"), $"height:5px;flex:{flex}");
        page.Layout();

        Assert.Equal((grow, shrink, basis), (item.FlexGrow, item.FlexShrink, item.FlexBasis));
        Assert.Equal(width, item.Size.Width, 2);
    }

    [Theory]
    [InlineData("calc(5rem + 4px)", "calc(5rem + 4px)", "auto")]
    [InlineData("calc(5rem + 4px) 2", "calc(5rem + 4px)", "2")]
    [InlineData("3 max(5rem, 4vw)", "max(5rem, 4vw)", "3")]
    [InlineData("2 100px", "100px", "2")]
    [InlineData("2\n\t100px", "100px", "2")]
    [InlineData("auto 100px", "100px", "auto")]
    [InlineData("calc(10% + 4px)", "auto", "auto")] // A width of columns takes no percentage.
    public void The_Width_In_Columns(string columns, string width, string count)
    {
        var box = Styled(new LayoutTestPage("600px").Block, $"columns:{columns}");

        Assert.Equal((width, count), (box.ColumnWidth, box.ColumnCount));
    }

    /// <summary>
    /// What is after the slash is the height of the columns (CSS Multi-column 2). It was taken for their width.
    /// </summary>
    [Theory]
    [InlineData("3 80px / 44px", "3", "80px", "44px")]
    [InlineData("3 80px/44px", "3", "80px", "44px")]
    [InlineData("80px 3 / 44px", "3", "80px", "44px")]
    [InlineData("auto / 40px", "auto", "auto", "40px")]
    [InlineData("3 / 40px", "3", "auto", "40px")]
    [InlineData("80px / auto", "auto", "80px", "auto")]
    [InlineData("calc(160px / 2) / calc(1rem + 4px)", "auto", "calc(160px / 2)", "calc(1rem + 4px)")]
    [InlineData("calc(160px / 2)", "auto", "calc(160px / 2)", "auto")] // This one divides.
    public void The_Height_In_Columns(string columns, string count, string width, string height)
    {
        var box = Styled(new LayoutTestPage("600px").Block, $"columns:{columns}");

        Assert.Equal((count, width, height), (box.ColumnCount, box.ColumnWidth, box.ColumnHeight));
        Assert.Equal(height, CssUtils.GetPropertyValue(box, "column-height"));
    }

    [Theory]
    [InlineData("calc(1rem + 4px)", 20, 20)]
    [InlineData("calc(1rem + 4px) 30px", 20, 30)]
    [InlineData("auto calc(1rem + 4px) auto max(2em, 1vw)", 20, 32)]
    [InlineData("auto 30px 40px", 30, 40)]
    public void The_Sizes_In_Contain_Intrinsic_Size(string value, double width, double height)
    {
        var box = Styled(new LayoutTestPage("600px").Block, $"contain:size;contain-intrinsic-size:{value}");

        Assert.Equal(width, box.ContainedIntrinsicContentWidth, 2);
        Assert.Equal(height, box.ContainedIntrinsicContentHeight, 2);
    }

    // ── grid tracks ──────────────────────────────────────────────────────────────────────────

    /// <summary>The columns of a grid of 400px, whose items are 5px tall.</summary>
    [Theory]
    [InlineData("calc(1rem + 4px) 20px", 20, 20)]
    [InlineData("max(1rem,4px) 20px", 16, 20)]
    [InlineData("calc(1em + 1vw) calc(1vh + 4px)", 24, 10)]
    [InlineData("calc(1rem + 4px)20px", 20, 20)] // As minifiers write it.
    [InlineData("[a] calc(1rem + 4px) [b] min(50%, 5rem) [c]", 20, 80)]
    [InlineData("calc(1rem - 20px) 20px", 0, 20)]
    [InlineData("calc(50% - 1rem) 1fr", 184, 216)]
    [InlineData("calc(1rem - 50%) 20px", 0, 20)]
    [InlineData("repeat(2, calc(10% + 1rem))", 56, 56)]
    [InlineData("minmax(calc(50% + 1rem), 10px) 20px", 216, 20)]
    [InlineData("minmax(calc(1rem + 4px), 1fr) 100px", 300, 100)]
    [InlineData("repeat(auto-fill, calc(6rem + 4px))", 100, 100)]
    [InlineData("repeat(auto-fill, calc(25% - 1rem))", 84, 84)]
    [InlineData("repeat(auto-fill, minmax(min(100%, 150px), 1fr))", 200, 200)]
    [InlineData("repeat(auto-fit, minmax(min(100%, 90px), 1fr))", 200, 200)] // Two of four stay, those with an item.
    [InlineData("repeat(auto-fit, calc(5rem + 10px))", 90, 90)]
    public void The_Columns_Of_A_Grid(string columns, double first, double second)
    {
        var (_, items) = LayGrid($"grid-template-columns:{columns}", items: 2);

        Assert.Equal([first, second], items.Select(item => Math.Round(item.Size.Width, 2)));
        Assert.Equal([0, first], items.Select(item => Math.Round(item.Location.X, 2)));
    }

    /// <summary>A line after a track in a function has its name, also where no white space is between the two.</summary>
    [Theory]
    [InlineData("[x] calc(1rem + 4px) [y] 30px")]
    [InlineData("[x]calc(1rem + 4px)[y]30px")]
    [InlineData("repeat(1, [x]calc(1rem + 4px)[y])30px")]
    public void The_Name_Of_A_Line_After_A_Function(string columns)
    {
        var (_, items) = LayGrid($"grid-template-columns:{columns}", items: 1, itemStyle: "grid-column:y");

        Assert.Equal((20, 30), (items[0].Location.X, items[0].Size.Width));
    }

    /// <summary>
    /// What is no length is still left to the approximation, which puts the items below each other.
    /// </summary>
    [Theory]
    [InlineData("calc(2 * 3) 20px")]
    [InlineData("round(up, 21px, 4px) 20px")]
    [InlineData("calc(1fr + 4px) 20px")]
    public void Other_Functions_Are_No_Tracks(string columns)
    {
        var (_, items) = LayGrid($"grid-template-columns:{columns}", items: 2);

        Assert.Equal([400, 400], items.Select(item => item.Size.Width));
    }

    /// <summary>
    /// A track in a function is laid out like one of a plain length or percentage, wherever that can stand. So is a
    /// percentage of a height that comes from the rows: they are <c>auto</c> for it first.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:25% 30px", "grid-template-columns:calc(25% + 0px) calc(30px + 0vw)")]
    [InlineData("grid-template-columns:minmax(20px, 25%) 1fr", "grid-template-columns:minmax(calc(20px + 0vw), calc(25% + 0px)) 1fr")]
    [InlineData("grid-template-columns:fit-content(25%) 1fr;grid-template-rows:20px", "grid-template-columns:fit-content(calc(25% + 0px)) 1fr;grid-template-rows:20px")]
    [InlineData("grid-template-columns:fit-content(60px) 1fr;grid-template-rows:20px", "grid-template-columns:fit-content(calc(60px + 0vw)) 1fr;grid-template-rows:20px")]
    [InlineData("grid-template-rows:25% 30px", "grid-template-rows:calc(25% + 0px) calc(30px + 0vw)")]
    [InlineData("grid-template-rows:150% 30px", "grid-template-rows:calc(150% + 0px) calc(30px + 0vw)")]
    [InlineData("grid-template-rows:0% 30px", "grid-template-rows:calc(10% - 50px) 30px")]
    [InlineData("grid-template-rows:minmax(1px, 50%) 30px", "grid-template-rows:minmax(calc(1px + 0vw), calc(50% + 0px)) 30px")]
    [InlineData("height:300px;grid-template-rows:25% 30px", "height:300px;grid-template-rows:calc(25% + 0px) calc(30px + 0vw)")]
    [InlineData("min-height:300px;grid-template-rows:repeat(auto-fill, 40px)", "min-height:300px;grid-template-rows:repeat(auto-fill, calc(40px + 0vw))")]
    [InlineData("grid-auto-rows:40px;grid-auto-columns:30px", "grid-auto-rows:calc(40px + 0vw);grid-auto-columns:calc(30px + 0vw)")]
    [InlineData("grid-template-areas:'p q' 'r s';grid-auto-rows:40px;grid-auto-columns:30px", "grid-template-areas:'p q' 'r s';grid-auto-rows:calc(40px + 0vw);grid-auto-columns:calc(30px + 0vw)")]
    [InlineData("display:inline-grid;width:auto;grid-template-columns:40px 30px", "display:inline-grid;width:auto;grid-template-columns:calc(40px + 0vw) max(30px, 1vw)")]
    public void A_Track_In_A_Function_Is_Like_Another(string plain, string function)
    {
        Assert.Equal(Geometry(plain), Geometry(function));

        static List<RectangleF> Geometry(string style)
        {
            var (grid, items) = LayGrid(style, items: 4, text: "aaaaaaaa aaaaaaaa");
            return [.. items.Append(grid).Select(box => new RectangleF(box.Location, new SizeF(box.Size.Width, (float)(box.ActualBottom - box.Location.Y))))];
        }
    }

    /// <summary>
    /// The <c>zoom</c> of a grid or a flex container, here 2, is in the lengths of a function in its tracks and gaps, but not in
    /// a percentage. Where the second item is from the left, and the third from the top.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:calc(1rem + 4px) max(2rem, 10px)", 40, 10)]
    [InlineData("grid-template-columns:calc(50% - 10px) calc(10% + 1rem)", 180, 10)]
    [InlineData("grid-template-columns:repeat(auto-fit, minmax(min(100%, 6rem), 1fr))", 200, 10)]
    [InlineData("grid-template-columns:50px 50px;grid-auto-rows:calc(1rem + 4px)", 100, 40)]
    [InlineData("grid-template-columns:50px 50px;gap:calc(1rem + 2px)", 136, 46)]
    [InlineData("display:flex;gap:calc(1rem + 2px)", 36, 0)]
    public void Tracks_And_Gaps_Are_Zoomed(string style, double left, double top)
    {
        bool zoomed = NativeZoom.Enabled;
        NativeZoom.Enabled = true;

        try
        {
            var (_, items) = LayGrid($"{style};width:200px;zoom:2", items: 4);

            Assert.Equal((left, top), (Math.Round(items[1].Location.X, 1), Math.Round(items[2].Location.Y, 1)));
        }
        finally
        {
            NativeZoom.Enabled = zoomed;
        }
    }

    // ── border-spacing ───────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("calc(1rem + 4px)", 20, 20)]
    [InlineData("max(1em, 1vw)", 16, 16)]
    [InlineData("calc(1vw + 4px) 3px", 12, 3)]
    [InlineData("3px calc(1vw + 4px)", 3, 12)]
    [InlineData("0 calc(1vw + 4px)", 0, 12)]
    [InlineData("calc(1rem + 4px)3px", 20, 3)] // As minifiers write it.
    [InlineData("calc(1rem - 20px)", 0, 0)]
    // Plain lengths. A 0 without a unit and these units were passed over: alone they were 0, and beside another
    // length, that counted for both.
    [InlineData("0 10px", 0, 10)]
    [InlineData("10px 0", 10, 0)]
    [InlineData("1rem", 16, 16)]
    [InlineData("0.5REM 3px", 8, 3)]
    [InlineData("3px 1rem", 3, 16)]
    [InlineData("0 1rem", 0, 16)]
    [InlineData("2vw", 16, 16)]
    [InlineData("3px 1vh", 3, 6)]
    [InlineData("1vmin 1vmax", 6, 8)]
    [InlineData("25.4Q 3px", 24, 3)]
    [InlineData("1lh 2rlh", 16, 32)] // The lines here are 16px tall.
    [InlineData("5", 5, 5)] // Valid in quirks mode.
    // These were right.
    [InlineData("0", 0, 0)]
    [InlineData("3px", 3, 3)]
    [InlineData("2px 4px", 2, 4)]
    [InlineData("2px 1em", 2, 16)]
    [InlineData("9pt 0.5in", 12, 48)]
    [InlineData("  2px\n\t4px ", 2, 4)]
    public void The_Spacing_Of_Borders(string value, double across, double down)
    {
        var page = new LayoutTestPage("600px");
        var table = Styled(page.Block, $"display:table;border-spacing:{value}");
        var cell = Styled(Styled(table, "display:table-row"), "display:table-cell;width:50px;height:20px");
        page.Layout();

        Assert.Equal(across, table.ActualBorderSpacingHorizontal, 2);
        Assert.Equal(down, table.ActualBorderSpacingVertical, 2);
        Assert.Equal(new PointF((float)across, (float)down), cell.Location);
        Assert.Equal(50 + 2 * across, table.Size.Width, 2);
    }

    // ── font-size ────────────────────────────────────────────────────────────────────────────

    /// <summary>The size of the text of a box, whose parent has that of the root, and of a box inside, which inherits it.</summary>
    [Theory]
    [InlineData("16px", "calc(1rem + 4px)", 20)]
    [InlineData("10px", "calc(1rem + 4px)", 14)]
    [InlineData("16px", "max(1rem, 4px)", 16)]
    [InlineData("10px", "max(1rem, 4px)", 10)]
    [InlineData("16px", "calc(1vw + 4px)", 12)]
    [InlineData("10px", "calc(1vw + 4px)", 12)]
    [InlineData("16px", "calc(1em + 4px)", 20)]
    [InlineData("10px", "calc(1em + 4px)", 14)]
    [InlineData("16px", "clamp(14px, 1vw + 8px, 18px)", 16)]
    [InlineData("10px", "clamp(14px, 1vw + 8px, 18px)", 16)]
    [InlineData("20px", "calc(50% + 4px)", 14)]
    [InlineData("20px", "min(2em, 3rem, 4vw)", 32)]
    [InlineData("20px", "CALC( 1EM + 1REM )", 40)]
    [InlineData("16px", "calc(1rem + 3pt)", 20)]
    [InlineData("16px", "calc(1rem - 20px)", 0)]
    // Whatever the root has its size in.
    [InlineData("62.5%", "calc(1rem + 4px)", 14)]
    [InlineData("1.25rem", "calc(1rem + 4px)", 24)]
    [InlineData("2vw", "calc(1em + 4px)", 20)]
    [InlineData("calc(8px + 0.25vw)", "calc(1em + 1rem)", 20)]
    [InlineData("medium", "calc(1em + 4px)", 20)]
    public void The_Size_Of_Text(string root, string fontSize, double expected)
    {
        var html = Html(root);
        var box = Child(Child(html), fontSize);

        AssertFontSize(expected, box);
        AssertFontSize(expected, Child(Child(box)));
    }

    /// <summary>On the root itself <c>rem</c> is the initial size. Below it is what that comes to.</summary>
    [Theory]
    [InlineData("calc(8px + 0.25vw)", 10)]
    [InlineData("calc(1rem + 4px)", 20)]
    [InlineData("calc(1em + 4px)", 20)]
    [InlineData("calc(100% + 4px)", 20)]
    [InlineData("clamp(1rem, 0.5rem + 2vw, 2rem)", 24)]
    // Not in a function, but it was applied twice as well: what inherited it was 25px.
    [InlineData("1.25rem", 20)]
    [InlineData("1.25REM", 20)]
    public void The_Size_Of_The_Root(string fontSize, double expected)
    {
        var html = Html(fontSize);
        var body = Child(html);

        AssertFontSize(expected, html);
        AssertFontSize(expected, body);
        AssertFontSize(expected, Child(body));
        AssertFontSize(2 * expected, Child(body, "2rem"));
        AssertFontSize(expected + 4, Child(body, "calc(1rem + 4px)"));
        Assert.Equal(10 * expected, body.ParseLength("10rem", 0), 2);
        Assert.Equal(expected + 4, body.ParseLength("calc(1rem + 4px)", 0), 2);
    }

    /// <summary>
    /// A function that is declared inside another one goes by what that comes to, and what is only inside does not
    /// apply it again.
    /// </summary>
    [Fact]
    public void A_Function_Inside_Another()
    {
        var list = Child(Child(Html("16px")), "calc(1em + 4px)");
        var item = Child(list);
        var inner = Child(item, "calc(1em + 4px)");
        var innermost = Child(Child(inner), "calc(50% + 1rem)");

        AssertFontSize(20, item);
        AssertFontSize(20, Child(item, "inherit"));
        AssertFontSize(24, inner);
        AssertFontSize(28, innermost);
        AssertFontSize(28, Child(innermost));
    }

    /// <summary>
    /// <c>smaller</c> and <c>larger</c> below a function and above one, in 16px text. It does not matter whether the size
    /// of the root is known when the styles are set.
    /// </summary>
    [Theory]
    [InlineData("calc(1em + 4px)", "smaller", 16.667)]
    [InlineData("calc(1em + 4px)", "larger", 24)]
    [InlineData("max(1rem, 3vw)", "smaller", 20)]
    [InlineData("1.25rem", "smaller", 16.667)]
    [InlineData("smaller", "calc(1em + 4px)", 17.333)]
    [InlineData("larger", "calc(50% + 1rem)", 25.6)]
    [InlineData("smaller", "smaller", 11.111)]
    [InlineData("larger", "larger", 23.04)]
    [InlineData("larger", "1.5rem", 24)]
    [InlineData("larger", "inherit", 19.2)]
    public void Smaller_And_Larger_With_A_Function(string outer, string inner, double expected)
    {
        foreach (string root in new[] { "16px", "calc(1rem + 0px)", "2vw", "calc(8px + 1vw)" })
        {
            var box = Child(Child(Child(Html(root)), outer), inner);

            AssertFontSize(expected, box);
            AssertFontSize(expected, Child(Child(box)));
        }
    }

    /// <summary>
    /// The renderer takes an inline box with a block in it out of the tree, before any font is looked up. What the block
    /// declares goes by that box all the same, and a <c>rem</c> by the root, to which there is no way from it any more.
    /// </summary>
    [Theory]
    [InlineData("0.8rem", 8)]
    [InlineData("calc(1rem + 4px)", 14)]
    [InlineData("1.5em", 30)]
    [InlineData("larger", 24)]
    public void A_Block_Is_Moved_Out_Of_An_Inline_Box(string fontSize, double expected)
    {
        var body = Child(Html("calc(8px + 0.25vw)"));
        var inline = Child(body, "2rem");
        var block = Child(inline, fontSize);
        var inBlock = Child(block);

        block.ParentBox = body;
        inline.ParentBox = null;

        AssertFontSize(expected, block);
        AssertFontSize(expected, inBlock);
    }

    /// <summary>
    /// The root element can be such an inline box itself. What was in it goes by the size of that box, although the page
    /// has other boxes at its top by then.
    /// </summary>
    [Fact]
    public void A_Block_Is_Moved_Out_Of_The_Root()
    {
        var html = Html("calc(8px + 0.25vw)");
        var body = Child(html, "2rem");

        body.ParentBox = html.ParentBox;
        Child(html.ParentBox!);

        AssertFontSize(20, body);
    }

    /// <summary>
    /// A host sets the styles before it knows the size of the viewport, or while that of another page is set. Sizes
    /// that go by one in a function are worked out with the right one all the same, and no box keeps a font of
    /// before. An <c>h1</c> of 2em alone made all the text of such a page 8px, that of the root without its 0.25vw.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2000)]
    public void The_Viewport_May_Be_Set_After_The_Styles(float widthBefore)
    {
        CssLengthParser.SetViewportSize(widthBefore, widthBefore);

        var html = Html("calc(8px + 0.25vw)");
        var body = Child(html);
        var expected = new Dictionary<CssBox, double>
        {
            [html] = 10,
            [body] = 10,
            [Child(body, "2em")] = 20,
            [Child(Child(body, "0.8em"), "50%")] = 4,
            [Child(Child(body, "12px"), "1.5em")] = 18,
            [Child(Child(body, "12px"), "1.6rem")] = 16,
            [Child(Child(body, "12px"), "calc(1rem + 4px)")] = 14,
            [Child(Child(body, "1.6rem"), "1.5em")] = 24,
            [Child(Child(body, "medium"), "150%")] = 24,
            [Child(Child(body, "larger"), "2em")] = 24,
            [Child(Child(body, "larger"))] = 12,
            [Child(Child(body, "smaller"), "calc(1rem + 4px)")] = 14,
            [Child(Child(body, "3vw"), "calc(1em + 1px)")] = 25,
            [Child(body, "inherit")] = 10,
        };

        CssLengthParser.SetViewportSize(800, 600);
        foreach (var (box, size) in expected)
            AssertFontSize(size, box);
    }

    /// <summary>
    /// <c>medium</c> is 13px in a monospace font. An <c>em</c> goes by that, and a size in a function stays what it is
    /// in such a font, as a length does.
    /// </summary>
    [Fact]
    public void In_A_Monospace_Font()
    {
        var code = Child(Html("medium"));
        code.FontFamily = "monospace";
        var inCode = Child(code, "calc(1em + 4px)");
        var codeInFunction = Child(Child(Html("medium"), "calc(1em + 4px)"));
        codeInFunction.FontFamily = "monospace";

        AssertFontSize(17, inCode);
        AssertFontSize(20, codeInFunction);
    }

    /// <summary>
    /// An inline box around a block is taken apart, and its copies stand in another box than it did. They keep its
    /// size, and so do the boxes that inherited it.
    /// </summary>
    [Fact]
    public void A_Copy_Of_A_Box_Keeps_Its_Size()
    {
        var html = Html("10px");
        var outer = Child(Child(html, "20px"), "calc(1em + 4px)");
        var inner = Child(outer, "calc(1em + 1rem)");
        var elsewhere = Child(html, "50px");

        var copyOfInner = Child(elsewhere);
        copyOfInner.InheritStyle(inner, everything: true);
        var copyOfOuter = Child(elsewhere);
        copyOfOuter.InheritStyle(outer, everything: true);
        inner.ParentBox = null;

        AssertFontSize(24, copyOfOuter);
        AssertFontSize(34, copyOfInner);
        AssertFontSize(34, Child(copyOfInner));
    }

    /// <summary>The marker of a list item has no parent to take a size from.</summary>
    [Theory]
    [InlineData("16px", "calc(1em + 4px)", 20)]
    [InlineData("calc(1rem + 4px)", null, 20)]
    public void A_List_Marker_Has_The_Size_Of_Its_Item(string root, string? fontSize, double expected)
    {
        var html = Html(root);
        var item = Child(Child(html), fontSize);
        item.Display = CssConstants.ListItem;
        html.ParentBox!.PerformLayout(html.LayoutEnvironment);

        AssertFontSize(expected, item);
        AssertFontSize(expected, item.ListItemMarkerBox!);
    }

    /// <summary>
    /// A document in a frame has a root of its own. That has no parent, so what is relative goes by the initial size there,
    /// and not by the 14px of the frame. What it inherits from the frame goes by the root of the page.
    /// </summary>
    [Theory]
    [InlineData("calc(1rem + 4px)", 20)]
    [InlineData("calc(1rem + 0.5vw)", 20)]
    [InlineData("calc(1em + 4px)", 20)]
    [InlineData("calc(100% + 0.5vw)", 20)]
    [InlineData("62.5%", 10)]
    [InlineData("1.5em", 24)]
    [InlineData("larger", 19.2)]
    [InlineData("smaller", 13.333)]
    [InlineData("inherit", 14)]
    public void The_Root_Of_A_Document_In_A_Frame(string fontSize, double expected)
    {
        var frame = Child(Child(Html("10px")), "calc(1rem + 0.5vw)");
        var viewport = Child(frame);
        viewport.IsNestedBrowsingContextRoot = true;
        var html = Child(viewport, fontSize);
        var body = Child(html);

        AssertFontSize(expected, html);
        AssertFontSize(expected, body);
        AssertFontSize(expected + 4, Child(body, "calc(1rem + 4px)"));
        AssertFontSize(14, Child(frame, "calc(1rem + 4px)"));

        // Paint has neither the parent nor the root at hand.
        Assert.Equal(expected, CssLengthParser.ParseLength(ComputedStyleBuilder.FromBox(html).FontSize, 0, emFactor: 0), 1);
    }

    /// <summary>
    /// A later declaration replaces a function, and one that the parser cannot evaluate gives its first length, as
    /// before.
    /// </summary>
    [Theory]
    [InlineData("12px", 12)]
    [InlineData("1.5em", 24)]
    [InlineData("50%", 8)]
    [InlineData("medium", 16)]
    [InlineData("round(up, 21px, 4px)", 21)]
    [InlineData("calc(16px * pow(1.2, 2))", 16)]
    public void Without_Such_A_Function(string fontSize, double expected)
    {
        var box = Child(Child(Html("16px")), "calc(1em + 4px)");
        box.FontSize = fontSize;

        AssertFontSize(expected, box);
        AssertFontSize(expected, Child(box));
    }

    /// <summary>Paint takes the font size from the style as a length, with neither the parent nor the root at hand.</summary>
    [Theory]
    [InlineData("calc(1em + 1rem)", "22.5pt")]
    [InlineData("1.5em", "22.5pt")]
    [InlineData("1.5rem", "11.25pt")]
    [InlineData("larger", "18.0pt")]
    [InlineData("20px", "20.0px")]
    [InlineData("large", "13.5pt")]
    [InlineData("medium", "medium")]
    public void The_Style_For_Paint_Has_What_It_Comes_To(string fontSize, string expected)
    {
        var parent = Child(Html("10px"), fontSize == "1.5em" ? "calc(1rem + 10px)" : "20px");

        Assert.Equal(expected, ComputedStyleBuilder.FromBox(Child(Child(parent, fontSize))).FontSize);
    }

    /// <summary><c>zoom</c> enlarges what a size in a function comes to, once.</summary>
    [Fact]
    public void A_Zoomed_Size()
    {
        var html = Html("10px");
        html.Zoom = "2";
        var box = Child(Child(html), "calc(1em + 4px)");
        var zoomed = Child(box, "calc(1em + 1rem)");
        zoomed.Zoom = "1.5";
        var table = Child(zoomed);
        table.BorderSpacing = "calc(1rem + 4px) 1rem";

        NativeZoom.Enabled = true;
        try
        {
            Assert.Equal(28, box.GetEmHeight(), 2);
            Assert.Equal(28, Child(box).GetEmHeight(), 2);
            Assert.Equal(72, zoomed.GetEmHeight(), 2);
            Assert.Equal(24, zoomed.ComputedFontSizePoints * CssMetrics.PtToPx, 2);
            Assert.Equal(42, table.ActualBorderSpacingHorizontal, 2);
            Assert.Equal(30, table.ActualBorderSpacingVertical, 2);
        }
        finally
        {
            NativeZoom.Enabled = false;
        }
    }

    /// <summary>A grid of 400px and its items, which are 5px tall, the first with a <paramref name="text"/>.</summary>
    private static (CssBox Grid, List<CssBox> Items) LayGrid(string style, int items, string? text = null, string itemStyle = "")
    {
        var page = new LayoutTestPage("600px");
        var grid = Styled(page.Block, $"display:grid;width:400px;{style}");
        var boxes = Enumerable.Range(0, items).Select(_ => Styled(grid, "height:5px;" + itemStyle)).ToList();
        if (text is not null)
            Words(boxes[0], text);
        page.Layout();
        return (grid, boxes);
    }

    /// <summary>
    /// The root element of a page as the host makes it, in an anonymous box, with fonts of the size that is asked for.
    /// </summary>
    private static CssBox Html(string fontSize)
    {
        var top = new CssBox(null, null, new Uri("file:///fonts.html"))
        {
            Display = CssConstants.Block,
            Size = new SizeF(800, 600),
            LayoutEnvironment = new PagedLayoutEnvironment(pageHeight: 99999, pageWidth: 800),
        };
        return Child(top, fontSize);
    }

    /// <summary>A box with the styles of the host: it inherits those of its parent before it gets its own.</summary>
    private static CssBox Child(CssBox parent, string? fontSize = null) => Box(parent, box =>
    {
        box.InheritStyle();
        if (fontSize is not null)
            CssUtils.SetPropertyValue(box, "font-size", fontSize);
    });

    private static void AssertFontSize(double expected, CssBox box)
    {
        Assert.Equal(expected, box.GetEmHeight(), 2);
        Assert.Equal(expected, box.ComputedFontSizePoints * CssMetrics.PtToPx, 2);
    }
}
