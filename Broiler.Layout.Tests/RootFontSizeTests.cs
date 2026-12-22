using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A length in <c>rem</c> goes by the font size of the root element (CSS Values 4 §6.1.1), whatever it is for and
/// also in a math function.
/// </summary>
/// <remarks>
/// <para>
/// On a page with <c>html { font-size: 62.5% }</c>, where 1rem is 10px, only a plain <c>10rem</c> was 100px, and
/// only for a <c>width</c>, a padding and a few more. In a function, and anywhere else, a <c>rem</c> was 16px.
/// </para>
/// <para>
/// The font of <see cref="LayoutTestPage"/> is 16px for every box, so that a length that goes by the font size of
/// its box, or by the default one, is a wrong one here.
/// </para>
/// </remarks>
public sealed class RootFontSizeTests
{
    /// <summary>What a page uses a length for, and the pixels that makes of it.</summary>
    private static readonly Dictionary<string, Func<LayoutTestPage, string, double>> Uses = new()
    {
        ["width"] = (page, length) => Lay(page, box => box.Width = length).Size.Width,
        ["min-width"] = (page, length) => Lay(page, box => { box.Width = "1px"; box.MinWidth = length; }).Size.Width,
        ["max-width"] = (page, length) => Lay(page, box => box.MaxWidth = length).Size.Width,
        ["height"] = (page, length) => Height(Lay(page, box => box.Height = length)),
        ["min-height"] = (page, length) => Height(Lay(page, box => { box.Height = "1px"; box.MinHeight = length; })),
        ["max-height"] = (page, length) => Height(Lay(page, box => { box.Height = "500px"; box.MaxHeight = length; })),

        ["padding"] = (page, length) => Lay(page, box => box.PaddingLeft = length).ActualPaddingLeft,
        ["margin"] = (page, length) => Lay(page, box => box.MarginTop = length).ActualMarginTop,
        ["text-indent"] = (page, length) => Lay(page, box => box.TextIndent = length).ActualTextIndent,
        ["line-height"] = (page, length) => Lay(page, box => box.LineHeight = length).ActualLineHeight,
        ["border-top-width"] = (page, length) => Lay(page, box => { box.BorderTopStyle = "solid"; box.BorderTopWidth = length; }).ActualBorderTopWidth,
        ["border-right-width"] = (page, length) => Lay(page, box => { box.BorderRightStyle = "solid"; box.BorderRightWidth = length; }).ActualBorderRightWidth,
        ["border-bottom-width"] = (page, length) => Lay(page, box => { box.BorderBottomStyle = "solid"; box.BorderBottomWidth = length; }).ActualBorderBottomWidth,
        ["border-left-width"] = (page, length) => Lay(page, box => { box.BorderLeftStyle = "solid"; box.BorderLeftWidth = length; }).ActualBorderLeftWidth,
        ["outline-width"] = (page, length) => Lay(page, box => { box.OutlineStyle = "solid"; box.OutlineWidth = length; }).ActualOutlineWidth,
        ["outline-offset"] = (page, length) => Lay(page, box => box.OutlineOffset = length).ActualOutlineOffset,

        ["left"] = (page, length) => LayPositioned(page, box => box.Left = length).Location.X,
        ["top"] = (page, length) => LayPositioned(page, box => box.Top = length).Location.Y,
        ["right"] = (page, length) => 600 - LayPositioned(page, box => box.Right = length).ActualRight,
        ["bottom"] = (page, length) => 600 - LayPositioned(page, box => box.Bottom = length).ActualBottom,
        ["position: relative"] = (page, length) => Lay(page, box => { box.Position = "relative"; box.Left = length; }).Location.X,
        ["position: fixed, left"] = (page, length) => Fixed(page, left: length, top: "0").X,
        ["position: fixed, top"] = (page, length) => Fixed(page, left: "0", top: length).Y,
        ["max-height between insets"] = (page, length) => Height(LayPositioned(page, box => { box.Height = "auto"; box.Top = box.Bottom = "0"; box.MaxHeight = length; })),
        ["top beside auto margins"] = (page, length) => (2 * LayCentred(page, top: length, bottom: "0").Location.Y) - 500,
        ["bottom beside auto margins"] = (page, length) => 500 - (2 * LayCentred(page, top: "0", bottom: length).Location.Y),

        ["what a percentage height is of"] = (page, length) => Height(LayIn(Box(page.Block, box => box.Height = length), page, box => box.Height = "100%")),
        ["what a percentage height is of, positioned"] = (page, length) => LayIn(Box(page.Block, box => { box.Position = "relative"; box.Height = length; }), page, box => { box.Position = "absolute"; box.Bottom = "0"; }).ActualBottom,
        ["what a percentage height is of, between insets"] = (page, length) =>
        {
            CssBox? inside = null;
            LayPositioned(page, box =>
            {
                box.Height = "auto";
                box.Top = box.Bottom = "0";
                box.MaxHeight = length;
                inside = Box(box, child => child.Height = "100%");
            });
            return Height(inside!);
        },
        ["what a percentage height is of, inline"] = (page, length) => Height(LayIn(Box(page.Block, box => box.Height = length), page, box => { box.Display = CssConstants.InlineBlock; box.Height = "100%"; })),
        ["contain-intrinsic-height"] = (page, length) => Height(Lay(page, box => { box.Height = "auto"; box.Contain = "size"; box.ContainIntrinsicHeight = length; })),
        ["contain-intrinsic-size"] = (page, length) => Height(Lay(page, box => Style(box, $"height:auto;contain:size;contain-intrinsic-size:auto 1px auto {length}"))),

        ["inline-block width"] = (page, length) => LayInline(page, box => box.Width = length).Size.Width,
        ["inline-block min-width"] = (page, length) => LayInline(page, box => { box.Width = "1px"; box.MinWidth = length; }).Size.Width,
        ["inline-block max-width"] = (page, length) => LayInline(page, box => { box.Width = "500px"; box.MaxWidth = length; }).Size.Width,
        ["inline-block height"] = (page, length) => Height(LayInline(page, box => box.Height = length)),
        ["inline-block height with a percentage"] = (page, length) =>
        {
            page.Block.Height = "600px";
            return 600 - Height(LayInline(page, box => box.Height = $"calc(100% - {length})"));
        },
        ["vertical-align"] = (page, length) =>
        {
            var baseline = InlineBlock(page.Block);
            var raised = InlineBlock(page.Block, box => box.VerticalAlign = length);
            page.Layout();
            return baseline.Location.Y - raised.Location.Y;
        },

        ["a block in an inline-block"] = (page, length) => LayAround(page, box => box.Width = length).Size.Width,
        ["a float in an inline-block"] = (page, length) => LayAround(page, box => { box.Float = "left"; box.Width = length; }).Size.Width,
        ["an inline-block in an inline-block"] = (page, length) => LayAround(page, box => { box.Display = CssConstants.InlineBlock; box.MinWidth = length; }).Size.Width,

        ["flex-basis"] = (page, length) => LayIn(Flex(page), page, box => { box.FlexShrink = "0"; box.FlexBasis = length; }).Size.Width,
        ["flex"] = (page, length) => LayIn(Flex(page), page, box => Style(box, $"flex:0 0 {length}")).Size.Width,
        ["flex container height"] = (page, length) => Height(LayIn(Flex(page, box => box.Height = length), page, box => box.Height = "auto")),
        ["flex column height"] = (page, length) => Height(LayIn(Flex(page, box => { box.FlexDirection = "column"; box.Height = length; }), page, box => box.FlexGrow = "1")),
        ["flex column min-height"] = (page, length) => Height(LayIn(Flex(page, box => { box.FlexDirection = "column"; box.Height = "1px"; box.MinHeight = length; }), page, box => box.FlexGrow = "1")),
        ["flex column max-height"] = (page, length) => Height(LayIn(Flex(page, box => { box.FlexDirection = "column"; box.Height = "500px"; box.MaxHeight = length; }), page, box => box.FlexGrow = "1")),
        ["max-height of a flex container between insets"] = (page, length) =>
        {
            var flex = Flex(page, box => { box.Position = "absolute"; box.Top = box.Bottom = "0"; box.MaxHeight = length; });
            page.Block.Position = "relative";
            page.Block.Height = "600px";
            return Height(LayIn(flex, page, box => box.Height = "auto"));
        },
        ["grid height"] = (page, length) => Height(LayIn(Grid(page, "100px", box => { box.Height = length; box.GridTemplateRows = "1fr"; }), page, box => box.Height = "auto")),
        ["column-gap"] = (page, length) => LayColumns(page, length) * 2 - 600,
        ["flex column-gap"] = (page, length) => LaySecond(Flex(page, box => box.ColumnGap = length), page).Location.X - 100,
        ["grid column-gap"] = (page, length) => LaySecond(Grid(page, "100px 100px", box => box.ColumnGap = length), page).Location.X - 100,
        ["flex gap"] = (page, length) => LaySecond(Flex(page, box => Style(box, $"gap:{length}")), page).Location.X - 100,
        ["flex gap, the columns"] = (page, length) => LaySecond(Flex(page, box => Style(box, $"gap:1px {length}")), page).Location.X - 100,
        ["flex gap, the rows"] = (page, length) => LaySecond(Flex(page, box => Style(box, $"flex-direction:column;gap:{length} 1px")), page).Location.Y - 20,
        ["grid gap"] = (page, length) => LaySecond(Grid(page, "100px 100px", box => Style(box, $"gap:{length}")), page).Location.X - 100,
        ["grid-gap, the rows"] = (page, length) => LaySecond(Grid(page, "100px", box => Style(box, $"grid-gap:{length} 1px;grid-auto-rows:20px")), page).Location.Y - 20,

        ["grid-template-columns"] = (page, length) => LaySecond(Grid(page, $"{length} 1fr"), page).Location.X,
        ["grid-template-columns: minmax()"] = (page, length) => LaySecond(Grid(page, $"minmax({length}, {length}) 1fr"), page).Location.X,
        ["grid-template-columns: fit-content()"] = (page, length) => LaySecond(Grid(page, $"fit-content({length}) 1fr", box => box.GridTemplateRows = "20px"), page, first => Words(first, "aaaaaaaaaa aaaaaaaaaa aaaaaaaaaa")).Location.X,
        ["grid-template-columns: repeat(auto-fill)"] = (page, length) => LaySecond(Grid(page, $"repeat(auto-fill, {length})"), page).Location.X,
        ["grid-auto-columns"] = (page, length) => LaySecond(Grid(page, "100px", box => { box.GridAutoColumns = length; }), page, second: box => box.GridColumn = "2").Size.Width,
        ["grid-template-rows"] = (page, length) => LaySecond(Grid(page, "100px", box => box.GridTemplateRows = length), page).Location.Y,
        ["grid-auto-rows"] = (page, length) => LaySecond(Grid(page, "100px", box => box.GridAutoRows = length), page).Location.Y,
        ["grid-template"] = (page, length) => LaySecond(Grid(page, "none", box => Style(box, $"grid-template:20px / {length} 1fr")), page).Location.X,
        ["left in a grid area"] = (page, length) => LayInGridArea(page, box => box.Left = length).Location.X,
        ["width in a grid area"] = (page, length) => LayInGridArea(page, box => box.Width = length).Size.Width,
        ["width of an inline grid"] = (page, length) =>
        {
            var grid = Grid(page, $"{length} 30px", box => box.Display = "inline-grid");
            Box(grid, box => box.Height = "20px");
            page.Layout();
            return grid.Size.Width - 30;
        },

        ["table width"] = (page, length) => LayTable(page, table => table.Width = length).Table.Size.Width,
        ["width of a table with wider cells"] = (page, length) => LayTable(page, table => table.Width = length, cell => cell.Width = "300px").Table.Size.Width,
        ["table max-width"] = (page, length) => LayTable(page, table => { table.Width = "500px"; table.MaxWidth = length; }).Table.Size.Width,
        ["table height"] = (page, length) => Height(LayTable(page, table => table.Height = length).Table),
        ["cell height in a table with one"] = (page, length) => Height(LayTable(page, table => table.Height = length).Cell),
        ["table min-height"] = (page, length) => Height(LayTable(page, table => table.MinHeight = length).Table),
        ["cell width"] = (page, length) => LayTable(page, cell: cell => cell.Width = length).Cell.Size.Width,
        ["cell width in an inline-block"] = (page, length) =>
        {
            var around = InlineBlock(page.Block, box => box.Width = box.Height = "auto");
            AddTable(around, cell: cell => cell.Width = length);
            page.Layout();
            return around.Size.Width;
        },
        ["cell width in a fixed table"] = (page, length) => LayTable(page, table => { table.TableLayout = "fixed"; table.Width = "500px"; }, cell => cell.Width = length, cells: 2).Cell.Size.Width,
        ["row height"] = (page, length) => Height(LayTable(page, row: row => row.Height = length).Cell),
        ["border-spacing"] = (page, length) => LayTable(page, table => table.BorderSpacing = length).Cell.Location.X,
        ["border-spacing, down"] = (page, length) => LayTable(page, table => table.BorderSpacing = $"1px {length}").Cell.Location.Y,
        ["border-spacing, across"] = (page, length) => LayTable(page, table => table.BorderSpacing = $"{length} 1px").Cell.Location.X,

        ["canvas width"] = (page, length) => LayCanvas(page, box => box.Width = length).Size.Width,
        ["canvas height"] = (page, length) => Height(LayCanvas(page, box => box.Height = length)),
        ["canvas min-width"] = (page, length) => LayCanvas(page, box => { box.Width = "1px"; box.MinWidth = length; }).Size.Width,
        ["canvas max-width"] = (page, length) => LayCanvas(page, box => { box.Width = "500px"; box.MaxWidth = length; }).Size.Width,
        ["hr width"] = (page, length) =>
        {
            var hr = new CssBoxHr(page.Block, new HtmlTag("hr", false, null), new Uri("file:///hr.html")) { Display = CssConstants.Block, Width = length };
            page.Layout();
            return hr.Size.Width;
        },

        ["border-radius"] = (page, length) => Lay(page, box => box.CornerRadius = length).ActualCornerSe,
        ["border-top-left-radius"] = (page, length) => Lay(page, box => box.CornerNwRadius = length).ActualCornerNw,

        ["an image's size"] = (page, length) =>
            CssLayoutEngine.TryResolveDefiniteImageLength(page.Block, length, out double pixels) ? pixels : double.NaN,
    };

    /// <summary>What takes a length by itself, but at any font size of the root no function of more than one unit.</summary>
    private static readonly Dictionary<string, Func<LayoutTestPage, string, double>> UsesOfPlainLengths = new()
    {
        ["overflow-clip-margin"] = (page, length) => Lay(page, box => box.OverflowClipMargin = length).ActualOverflowClipMargin,
        ["clip"] = (page, length) => ClipOf(page, $"rect({length}, auto, auto, auto)"),
    };

    private static readonly (string Length, double Pixels)[] Plain = [("10rem", 100)];

    private static readonly (string Length, double Pixels)[] Functions =
    [
        ("calc(10rem + 4px)", 104),
        ("calc(4PX + 10REM)", 104),
        ("max(10rem, 4px)", 100),
        ("min(10rem, 500px)", 100),
        ("clamp(4px, 10rem, 500px)", 100),
    ];

    public static TheoryData<string, string, double> LengthsInRem()
    {
        var data = new TheoryData<string, string, double>();
        foreach (var use in Uses.Keys)
        {
            foreach (var (length, pixels) in Plain.Concat(Functions))
                data.Add(use, length, pixels);
        }

        foreach (var use in UsesOfPlainLengths.Keys)
        {
            foreach (var (length, pixels) in Plain)
                data.Add(use, length, pixels);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(LengthsInRem))]
    public void Rem_Is_The_Font_Size_Of_The_Root(string use, string length, double pixels)
    {
        Assert.Equal(pixels, Measure(use, length, "10px"), 1);
        Assert.Equal(pixels, Measure(use, length, "62.5%"), 1);
    }

    /// <summary>
    /// A page that leaves the font size alone, or sets the default one, has the lengths it had: 6px longer for each
    /// rem, and the same as in pixels.
    /// </summary>
    [Theory]
    [MemberData(nameof(LengthsInRem))]
    public void At_16px_It_Is_What_It_Was(string use, string length, double pixels)
    {
        Assert.Equal(pixels + 60, Measure(use, length, "16px"), 1);
        Assert.Equal(pixels + 60, Measure(use, length, "medium"), 1);
        Assert.Equal(pixels + 60, Measure(use, $"{pixels + 60}px", "16px"), 1);
    }

    /// <summary>
    /// The least height of a grid is a whole number of rows then: two of 50px for 10rem, where it took four.
    /// </summary>
    [Theory]
    [InlineData("10px", 50)]
    [InlineData("16px", 150)]
    public void A_Min_Height_Repeats_The_Rows_Of_A_Grid(string rootFontSize, double topOfLastRow)
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = rootFontSize;
        var grid = Grid(page, "100px", box => { box.GridTemplateRows = "repeat(auto-fill, 50px)"; box.MinHeight = "10rem"; });

        Assert.Equal(topOfLastRow, LayIn(grid, page, box => box.GridRow = "-2").Location.Y, 1);
    }

    [Theory]
    [InlineData("10px", 18)]
    [InlineData("16px", 24)]
    public void The_Spaces_Between_Words(string rootFontSize, double expected)
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = rootFontSize;

        Assert.Equal(expected, Lay(page, box => box.WordSpacing = "1rem").ActualWordSpacing, 1);
    }

    /// <summary>The words of an inline box that is positioned are moved by its insets on their line.</summary>
    [Theory]
    [InlineData("10px", 100, 104)]
    [InlineData("16px", 160, 164)]
    public void The_Words_Of_A_Positioned_Inline_Box(string rootFontSize, double x, double y)
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = rootFontSize;
        page.Block.Position = "relative";
        var around = new CssBox(page.Block, new HtmlTag("span", false, null), new Uri("file:///words.html")) { Display = CssConstants.Inline };
        var box = new CssBox(around, new HtmlTag("b", false, null), new Uri("file:///words.html"))
        {
            Display = CssConstants.Inline,
            Position = "absolute",
            Left = "10rem",
            Top = "calc(10rem + 4px)",
        };
        var word = Words(box, "aaa").Words[0];
        page.Layout();

        Assert.Equal(x, word.Left, 1);
        Assert.Equal(y, word.Top, 1);
    }

    /// <summary>
    /// In vertical text a box is laid out as if it were turned by 90 degrees, with its border-left at its top, and
    /// what is positioned in it goes by its width as it is.
    /// </summary>
    [Theory]
    [InlineData("10px", 104)]
    [InlineData("16px", 164)]
    public void Vertical_Text(string rootFontSize, double expected)
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = rootFontSize;
        var bordered = Box(page.Block, box => { box.WritingMode = "vertical-lr"; box.Height = "50px"; box.BorderLeftStyle = "solid"; box.BorderLeftWidth = "calc(10rem + 4px)"; });
        var inBordered = Box(bordered, box => box.WritingMode = "vertical-lr");
        var wide = Box(page.Block, box => { box.WritingMode = "vertical-lr"; box.Height = "50px"; box.Width = "calc(10rem + 4px)"; box.Position = "relative"; });
        var inWide = Box(wide, box => { box.Position = "absolute"; box.Right = "0"; box.Width = box.Height = "20px"; });
        page.Layout();

        Assert.Equal(expected, inBordered.Location.X, 1);
        Assert.Equal(expected, inWide.ActualRight, 1);
    }

    private static double Measure(string use, string length, string rootFontSize)
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = rootFontSize;
        return (Uses.GetValueOrDefault(use) ?? UsesOfPlainLengths[use])(page, length);
    }

    /// <summary>Text is sized by the root's font size too, and by the initial one on the root itself.</summary>
    [Theory]
    [InlineData("10px", "1.6rem", 16)]
    [InlineData("62.5%", "1.6rem", 16)]
    [InlineData("10px", "calc(1rem + 1vw)", 20)]
    [InlineData("10px", "clamp(1rem, 1.5vw, 3rem)", 15)]
    [InlineData("16px", "1.6rem", 25.6)]
    [InlineData("2rem", "1.5rem", 48)]
    [InlineData("calc(.5rem + .2vw)", "1.5rem", 15)]
    [InlineData("large", "1rem", 56.0 / 3)]
    [InlineData("0", "1rem", 0)]
    public void Text_Goes_By_The_Root_Too(string rootFontSize, string fontSize, double expected)
    {
        var (root, body) = PageWithFonts();
        root.FontSize = rootFontSize;
        body.FontSize = fontSize;

        CssLengthParser.SetViewportSize(1000, 1000);
        Assert.Equal(expected, body.GetEmHeight(), 2);
        Assert.Equal(expected, body.ComputedFontSizePoints * CssMetrics.PtToPx, 2);
    }

    /// <summary><c>html { font-family: monospace }</c> alone makes its rem 13px, as it is in browsers.</summary>
    [Fact]
    public void A_Monospace_Root_Is_13px()
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontFamily = "monospace";

        Assert.Equal(134, Lay(page, box => box.Width = "calc(10rem + 4px)").Size.Width, 1);
    }

    /// <summary>
    /// A line height in <c>rem</c> goes by the root's font size, and on the root by its own one. A length in
    /// <c>rlh</c> follows.
    /// </summary>
    [Theory]
    [InlineData("2rem", 20)]
    [InlineData("calc(2rem + 4px)", 24)]
    public void The_Line_Height_Of_The_Root(string lineHeight, double expected)
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = "10px";
        page.Root.LineHeight = lineHeight;

        Assert.Equal(3 * expected, Height(Lay(page, box => box.Height = "3rlh")), 1);
        Assert.Equal(expected, page.Root.ActualLineHeight, 1);
    }

    /// <summary>
    /// <c>rem</c> gets the zoom of its box, once. That of the root is in it already, and with a font size like
    /// <c>medium</c> was in the font size of the root too, which made a plain 10rem 640px.
    /// </summary>
    [Theory]
    [InlineData("medium", "10rem", 320)]
    [InlineData("medium", "calc(10rem + 4px)", 328)]
    [InlineData("10px", "10rem", 200)]
    [InlineData("10px", "calc(10rem + 4px)", 208)]
    [InlineData("10px", "max(10rem, 4px)", 200)]
    public void The_Zoom_Of_The_Root_Counts_Once(string rootFontSize, string length, double expected)
    {
        var (root, body) = PageWithFonts();
        root.FontSize = rootFontSize;
        root.Zoom = "2";
        body.PaddingLeft = length;
        body.CornerRadius = length;
        body.LineHeight = length;
        body.BorderLeftStyle = body.OutlineStyle = "solid";
        body.BorderLeftWidth = body.OutlineWidth = body.OutlineOffset = length;

        NativeZoom.Enabled = true;
        try
        {
            Assert.Equal(expected, body.ActualPaddingLeft, 3);
            Assert.Equal(expected, body.ActualCornerNw, 3);
            Assert.Equal(expected, body.ActualLineHeight, 3);
            Assert.Equal(expected, body.ActualBorderLeftWidth, 3);
            Assert.Equal(expected, body.ActualOutlineWidth, 3);
            Assert.Equal(expected, body.ActualOutlineOffset, 3);
        }
        finally
        {
            NativeZoom.Enabled = false;
        }
    }

    /// <summary>
    /// A document in a frame has a root of its own, with the initial font size if it declares none, although its
    /// box inherits that of the frame. A length in <c>rem</c> went by the root of the page around it, or 16px.
    /// </summary>
    [Theory]
    [InlineData(null, 16)]
    [InlineData("14px", 14)] // Like that of the frame, but declared.
    [InlineData("20px", 20)]
    [InlineData("62.5%", 10)]
    public void A_Document_In_A_Frame_Has_Its_Own_Root(string? innerFontSize, double rem)
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = "10px";
        page.Block.FontSize = innerFontSize == "62.5%" ? "medium" : "14px";
        var (viewport, html) = Frame(page.Block);
        if (innerFontSize is not null)
            html.FontSize = innerFontSize;

        var inside = Box(html);
        var width = $"calc({inside.ParseLength("10rem", 0)}px + {inside.ParseLength("calc(1rem + 4px)", 0)}px)";

        Assert.Equal((11 * rem) + 4, inside.ParseLength(width, 0), 2);
        Assert.Equal(rem, inside.GetRootEmHeight(), 2);
        Assert.Equal(rem, html.GetRootEmHeight(), 2);

        // What the frame is in, and the viewport it gives the document, are parts of the page.
        Assert.Equal(10, viewport.GetRootEmHeight(), 2);
        Assert.Equal(10, page.Block.GetRootEmHeight(), 2);
    }

    /// <summary>
    /// The document inherits the line height of the frame in the box tree, too. That goes by the root of the page,
    /// and must not ask the root of the document for its own line height, which is asking for this one.
    /// </summary>
    [Fact]
    public void A_Line_Height_On_The_Way_Into_A_Frame_Comes_To_An_End()
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = "10px";
        page.Block.LineHeight = "calc(2rem + 4px)";
        var (_, html) = Frame(page.Block);
        var inside = Box(html);
        inside.InheritStyle();

        Assert.Equal(36, inside.ActualLineHeight, 2);
        Assert.Equal(24, page.Block.ActualLineHeight, 2);
    }

    /// <summary>
    /// A sub-document that has no element for its root stands in the frame's viewport itself.
    /// </summary>
    [Fact]
    public void A_Frame_Without_A_Root_Element_Has_The_Initial_Size()
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = "10px";
        page.Block.FontSize = "14px";
        var (viewport, first) = Frame(page.Block);
        Box(viewport);

        Assert.Equal(16, first.GetRootEmHeight(), 2);
    }

    /// <summary>
    /// The marker of a list item has no parent, and took itself for the root: a bullet did not have the size of
    /// the text beside it.
    /// </summary>
    [Theory]
    [InlineData("calc(1rem + 1vw)", 20)]
    [InlineData("1.6rem", 16)]
    public void A_List_Marker_Is_As_Large_As_Its_Item(string fontSize, double expected)
    {
        var (root, body) = PageWithFonts();
        root.FontSize = "10px";
        var item = Box(body, box => { box.Display = CssConstants.ListItem; box.FontSize = fontSize; });

        CssLengthParser.SetViewportSize(1000, 1000);
        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(expected, item.GetEmHeight(), 2);
        Assert.Equal(expected, item.ListItemMarkerBox!.GetEmHeight(), 2);
        Assert.Equal(10, item.ListItemMarkerBox.GetRootEmHeight(), 2);
    }

    /// <summary>
    /// Every style of the paint tree has the root's font size, as paint resolves some lengths itself: those of
    /// boxes, of the text in them, of a list marker, and in a frame that of the document there.
    /// </summary>
    [Fact]
    public void Paint_Gets_The_Root_Font_Size()
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = "10px";
        Words(page.Block, "aaa");
        Words(Box(page.Block, box => { box.Display = CssConstants.ListItem; box.ListStyleType = CssConstants.Decimal; }), "bbb");
        var (viewport, html) = Frame(Box(page.Block));
        Words(Box(html), "ccc");
        page.Layout();

        var styles = Styles(FragmentTreeBuilder.Build(page.Root)).ToList();

        Assert.Contains(styles, style => style.Text == "1.");
        Assert.All(styles, style => Assert.Equal(style.Text == "ccc" || style.InFrame ? 16 : 10, style.Style.RootFontSize, 2));
        Assert.Equal(["1.", "aaa", "bbb", "ccc"], styles.Select(style => style.Text).OfType<string>().Order());
        Assert.Equal(10, ComputedStyleBuilder.FromBox(viewport).RootFontSize, 2);
        Assert.Equal(16, ComputedStyleBuilder.FromBox(html).RootFontSize, 2);
        Assert.Equal(16, new ComputedStyle().RootFontSize);
    }

    [Theory]
    [InlineData("1rem 2rem", 10, 20)]
    [InlineData("1rem", 10, 30)]
    [InlineData("right 1rem bottom calc(1rem + 4px)", 70, 46)]
    [InlineData("1em 1rem", 16, 10)]
    public void A_Position_Goes_By_The_Root_It_Is_Given(string position, float x, float y)
    {
        var offset = CssPositionValue.Resolve(position, new SizeF(100, 100), new SizeF(20, 40), emSize: 16, rootEmSize: 10);
        var placement = ObjectFitPlacement.Resolve(
            new RectangleF(0, 0, 100, 100), new SizeF(20, 40), 0.5f, "none", position, emSize: 16, rootEmSize: 10);

        Assert.Equal(new PointF(x, y), offset);
        Assert.Equal(new RectangleF(x, y, 20, 40), placement.Dest);
    }

    /// <summary>Broiler.HTML was compiled with these two before they took the root's font size.</summary>
    [Fact]
    public void A_Position_Without_A_Root_Goes_By_The_Default_Size()
    {
        Assert.Equal(new PointF(16, 32), CssPositionValue.Resolve("1rem 2rem", new SizeF(100, 100), new SizeF(20, 40), emSize: 10));
        Assert.Equal(new RectangleF(16, 32, 20, 40), ObjectFitPlacement.Resolve(
            new RectangleF(0, 0, 100, 100), new SizeF(20, 40), 0.5f, "none", "1rem 2rem", emSize: 10).Dest);
    }

    /// <summary>
    /// The <c>sizes</c> of an image go by the initial font size, like a media query. Chromium takes 10rem for 160px
    /// there with a root of 10px, too.
    /// </summary>
    [Theory]
    [InlineData("10rem")]
    [InlineData("calc(9.75rem + 4px)")]
    public void The_Sizes_Of_An_Image_Do_Not_Go_By_The_Root(string sizes)
    {
        var page = new LayoutTestPage("600px");
        page.Root.FontSize = "10px";
        var image = new CssBox(page.Block, new HtmlTag("img", true, new Dictionary<string, string>
        {
            ["srcset"] = "a.png 100w, b.png 160w, c.png 320w",
            ["sizes"] = sizes,
        }), new Uri("file:///sizes.html"));

        Assert.Equal("b.png", ResponsiveImageSourceSet.Select(image)?.Url);
    }

    private static CssBox Lay(LayoutTestPage page, Action<CssBox> style) => LayIn(page.Block, page, style);

    private static CssBox LayIn(CssBox parent, LayoutTestPage page, Action<CssBox> style)
    {
        var box = Box(parent, box => { box.Height = "20px"; style(box); });
        page.Layout();
        return box;
    }

    /// <summary>A box of 20px in a corner of a containing block of 600px.</summary>
    private static CssBox LayPositioned(LayoutTestPage page, Action<CssBox> style)
    {
        page.Block.Position = "relative";
        page.Block.Height = "600px";
        return Lay(page, box => { box.Position = "absolute"; box.Width = "20px"; style(box); });
    }

    /// <summary>A box of 100px between two insets in 600px, and in the middle of what they leave.</summary>
    private static CssBox LayCentred(LayoutTestPage page, string top, string bottom) =>
        LayPositioned(page, box =>
        {
            box.Top = top;
            box.Bottom = bottom;
            box.Height = "fit-content";
            box.MarginTop = box.MarginBottom = "auto";
            Box(box, child => child.Height = "100px");
        });

    private static PointF Fixed(LayoutTestPage page, string left, string top) =>
        new CssBox(page.Block, null, new Uri("file:///fixed.html")) { Position = "fixed", Left = left, Top = top }.Location;

    /// <summary>A positioned box in the area of a grid, beside an item that makes the grid one.</summary>
    private static CssBox LayInGridArea(LayoutTestPage page, Action<CssBox> style)
    {
        var grid = Grid(page, "500px", box => { box.Position = "relative"; box.GridTemplateRows = "500px"; });
        Box(grid, box => box.Height = "20px");
        return LayIn(grid, page, box => { box.Position = "absolute"; box.GridColumn = box.GridRow = "1 / 2"; style(box); });
    }

    private static CssBox InlineBlock(CssBox parent, Action<CssBox>? style = null) =>
        Box(parent, box => { box.Display = CssConstants.InlineBlock; box.Width = box.Height = "20px"; style?.Invoke(box); });

    private static CssBox LayInline(LayoutTestPage page, Action<CssBox> style)
    {
        var box = InlineBlock(page.Block, style);
        page.Layout();
        return box;
    }

    /// <summary>An inline-block around a box, which is as wide as the box.</summary>
    private static CssBox LayAround(LayoutTestPage page, Action<CssBox> style)
    {
        var around = InlineBlock(page.Block, box => box.Width = box.Height = "auto");
        Box(around, box => { box.Height = "20px"; style(box); });
        page.Layout();
        return around;
    }

    private static CssBox Flex(LayoutTestPage page, Action<CssBox>? style = null) =>
        Box(page.Block, box => { box.Display = "flex"; style?.Invoke(box); });

    private static CssBox Grid(LayoutTestPage page, string columns, Action<CssBox>? style = null) =>
        Box(page.Block, box => { box.Display = "grid"; box.GridTemplateColumns = columns; style?.Invoke(box); });

    /// <summary>The second of two items, the first being 100px wide if nothing else sizes it.</summary>
    private static CssBox LaySecond(
        CssBox container, LayoutTestPage page, Action<CssBox>? first = null, Action<CssBox>? second = null)
    {
        Box(container, box =>
        {
            if (container.Display == "flex")
                box.Width = "100px";
            box.Height = "20px";
            first?.Invoke(box);
        });
        return LayIn(container, page, box => second?.Invoke(box));
    }

    /// <summary>Where the second of two columns starts, in 600px.</summary>
    private static double LayColumns(LayoutTestPage page, string gap)
    {
        var columns = Box(page.Block, box => { box.Height = "20px"; box.ColumnCount = "2"; box.ColumnGap = gap; });
        Box(columns, box => box.Height = "20px");
        var second = Box(columns, box => box.Height = "20px");
        page.Layout();
        return second.Location.X;
    }

    private static (CssBox Table, CssBox Cell) LayTable(
        LayoutTestPage page, Action<CssBox>? table = null, Action<CssBox>? cell = null, Action<CssBox>? row = null, int cells = 1)
    {
        var boxes = AddTable(page.Block, table, cell, row, cells);
        page.Layout();
        return boxes;
    }

    private static (CssBox Table, CssBox Cell) AddTable(
        CssBox parent, Action<CssBox>? table = null, Action<CssBox>? cell = null, Action<CssBox>? row = null, int cells = 1)
    {
        var tableBox = Box(parent, box => { box.Display = CssConstants.Table; box.BorderSpacing = "0"; table?.Invoke(box); });
        var rowBox = Box(tableBox, box => { box.Display = CssConstants.TableRow; row?.Invoke(box); });
        var first = Box(rowBox, box => { box.Display = CssConstants.TableCell; cell?.Invoke(box); });
        Words(first, "x");
        for (int i = 1; i < cells; i++)
            Words(Box(rowBox, box => box.Display = CssConstants.TableCell), "x");

        return (tableBox, first);
    }

    private static CssBox LayCanvas(LayoutTestPage page, Action<CssBox> style) =>
        LayInline(page, box => { box.Height = "auto"; box.Width = "auto"; box.IntrinsicReplacedSize = new SizeF(300, 150); style(box); });

    /// <summary>How far from the top the <c>clip</c> of a positioned box starts.</summary>
    private static double ClipOf(LayoutTestPage page, string clip)
    {
        var box = LayPositioned(page, box => { box.Clip = clip; });
        var top = ClipRect.EffectiveClipPath(box).Split('(', ' ')[1];
        return CssLengthParser.ParseLength(top, 0, 0);
    }

    /// <summary>What the host makes of a document in a frame: a viewport in the frame's box, and the root in that.</summary>
    private static (CssBox Viewport, CssBox Html) Frame(CssBox frame)
    {
        var viewport = new CssBox(frame, new HtmlTag("#subdoc-root", false, null), new Uri("file:///frame.html"))
        {
            Display = CssConstants.Block,
            IsNestedBrowsingContextRoot = true,
        };
        viewport.InheritStyle();
        var html = Box(viewport);
        html.InheritStyle();
        return (viewport, html);
    }

    /// <summary>A page like the host's, with a root element in an anonymous box, whose fonts have the size asked for.</summary>
    private static (CssBox Root, CssBox Body) PageWithFonts()
    {
        var top = new CssBox(null, null, new Uri("file:///fonts.html"))
        {
            Display = CssConstants.Block,
            Size = new SizeF(1000, 1000),
            LayoutEnvironment = new PagedLayoutEnvironment(pageHeight: 99999, pageWidth: 1000),
        };
        var root = Box(top);
        return (root, Box(root));
    }

    private static double Height(CssBox box) => box.ActualBottom - box.Location.Y;

    private static IEnumerable<(ComputedStyle Style, string? Text, bool InFrame)> Styles(Fragment fragment, bool inFrame = false)
    {
        yield return (fragment.Style, null, inFrame);

        foreach (var inline in fragment.Lines?.SelectMany(line => line.Inlines) ?? [])
            yield return (inline.Style, inline.Text, inFrame);

        foreach (var child in fragment.Children)
        {
            foreach (var style in Styles(child, inFrame || fragment.Style.TagName == "#subdoc-root"))
                yield return style;
        }
    }
}
