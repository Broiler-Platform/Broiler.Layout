using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// The rows and cells that a table lacks, CSS 2.1 §17.2.1: what stands next to each other in none shares an anonymous
/// one, and what is not displayed gets none.
/// </summary>
/// <remarks>
/// <para>
/// Each block in a <c>display: table</c> had a cell of its own, so two of them stood side by side. Each hidden row
/// after the first made a table a column wider, and all of them together gave it an empty row: a table of which a
/// script shows one row and hides 60 was 118px wider and 2px taller than the row. A hidden cell left its spacing.
/// </para>
/// <para>
/// What is in a table is written as in <c>head(row(cell(20) -cell(30))) 20x40</c>: rows, cells and row groups, and
/// blocks by their size, 8px tall unless they say so. A <c>~</c> makes an inline-block of a block, a <c>-</c> hides
/// what follows, <c>cell:2</c> spans two rows and <c>cell:1:2</c> two columns, and <c>_</c> is white space. A
/// <c>table( )</c> can be in one. The border spacing is 2px, and the expected sizes are Chromium 159's.
/// </para>
/// </remarks>
public sealed class MissingTableBoxesTests
{
    private static readonly Uri BaseUrl = new("file:///missing-table-boxes.html");

    /// <summary>A hidden row, cell, row group or caption takes no room, however many there are.</summary>
    [Theory]
    [InlineData("-row(cell(20)) row(cell(20))", 24, 12)]
    [InlineData("-row(cell(20)) -row(cell(20)) -row(cell(20)) -row(cell(20)) row(cell(20))", 24, 12)]
    [InlineData("body(row(cell(20)) -row(cell(20)) -row(cell(20)) row(cell(30)) -row(cell(20)))", 34, 22)]
    [InlineData("head(-row(cell(20)) -row(cell(20)) row(cell(20) cell(20))) body(row(cell(20) cell(20)))", 46, 22)]
    [InlineData("body(row(cell(20))) foot(row(cell(20)) -row(cell(20)) -row(cell(20)))", 24, 22)]
    [InlineData("-body(row(cell(20))) -body(row(cell(20))) -head(row(cell(20))) body(row(cell(20)))", 24, 12)]
    [InlineData("-caption(90) row(cell(20))", 24, 12)]
    [InlineData("row(cell(20) -cell(20) cell(20))", 46, 12)]
    [InlineData("row(-cell(20) cell(20) -cell(20) -cell(20) cell(20) -cell(20))", 46, 12)]
    [InlineData("row(cell(20) -cell(90) cell(30)) row(cell(20) -cell(90) cell(30))", 56, 22)]
    [InlineData("row(cell(20) -30 cell(20))", 46, 12)]
    // Without its cells, a row is still a row.
    [InlineData("row(cell(20)) row(-cell(20) -cell(20)) row(cell(20))", 24, 24)]
    // A hidden row is none of those that a cell spans, and a hidden cell takes no column below one.
    [InlineData("row(cell:2(20) cell(30)) -row(cell(20)) row(cell(30))", 56, 22)]
    [InlineData("row(cell:2(20) cell(30)) row(-cell(20) cell(30))", 56, 22)]
    [InlineData("row(cell(20) -cell:3(20) cell(20)) row(cell(20) cell(20))", 46, 22)]
    [InlineData("row(cell(20) cell:2(30) cell(20)) row(-cell(20) cell(40) cell(20))", 98, 22)]
    public void What_Is_Not_Displayed_Takes_No_Room(string content, int width, int height) =>
        AssertSize(content, width, height);

    /// <summary>
    /// What is in no cell shares one with what is next to it, and what is in no row a row. What is not displayed or is
    /// white space does not separate them, and does not need one.
    /// </summary>
    [Theory]
    [InlineData("20 30", 34, 20)]
    [InlineData("20 30 20", 34, 28)]
    [InlineData("body(20 30)", 34, 20)]
    [InlineData("head(20 30)", 34, 20)]
    [InlineData("foot(20 30)", 34, 20)]
    [InlineData("row(20 30)", 34, 20)]
    [InlineData("20 -90 30", 34, 20)]
    [InlineData("-90 20 30 -90", 34, 20)]
    [InlineData("_ 20 _ 30 _", 34, 20)]
    [InlineData("cell(10) cell(20)", 36, 12)]
    [InlineData("cell(10) _ cell(20) _ -90", 36, 12)]
    [InlineData("cell(10) 20 30 cell(10)", 58, 20)]
    [InlineData("20 cell(10) 30", 68, 12)]
    [InlineData("row(cell(10) 20 -90 30)", 46, 20)]
    [InlineData("_ row(_ cell(10) _) _ row(cell(20)) _", 24, 22)]
    // A row, a row group and a caption end the row that is made for what is before them.
    [InlineData("20 30 row(cell(10))", 34, 30)]
    [InlineData("20 body(row(cell(10))) 30", 34, 32)]
    [InlineData("20 caption(5) 30", 34, 30)]
    [InlineData("body(20 row(cell(10)) 30)", 34, 32)]
    [InlineData("cell(table(20 30))", 38, 24)]
    public void What_Lacks_The_Same_Parent_Shares_One(string content, int width, int height) =>
        AssertSize(content, width, height);

    [Fact]
    public void An_Inline_Table_Is_No_Different()
    {
        var root = Root(out var body);
        var table = Table(body, "20 -90 30");
        table.Display = CssConstants.InlineTable;
        Layout(root);

        Assert.Equal(new SizeF(34, 20), table.Size);
    }

    /// <summary>One stands below the other in the cell, 2px in, and both are as wide as they were.</summary>
    [Fact]
    public void Blocks_In_A_Table_Stand_Below_Each_Other()
    {
        var root = Root(out var body);
        var table = Table(body, "20 30");
        CssBox first = table.Boxes[0], second = table.Boxes[1];
        Layout(root);

        Assert.Equal(new RectangleF(2, 2, 20, 8), new RectangleF(first.Location, first.Size));
        Assert.Equal(new RectangleF(2, 10, 30, 8), new RectangleF(second.Location, second.Size));
    }

    /// <summary>
    /// Inline content shares a cell as well, also with a block. White space right in a table is dropped, as in Chromium.
    /// </summary>
    [Theory]
    [InlineData("~20 ~30", 54)]
    [InlineData("~20 _ ~30", 54)]
    [InlineData("~20 ~30 40 ~10", 54)]
    [InlineData("cell(10) ~20 ~30", 66)]
    public void Inline_Content_Shares_One_As_Well(string content, int width)
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = Table(box, content);
        Layout(root);

        Assert.Equal(width, table.Size.Width, 1);
        Assert.Equal(width, box.Size.Width, 1);
    }

    /// <summary>
    /// The anonymous row and cell inherit from the table, so a line in them is as tall as the table says: 30px. It was
    /// as tall as the font makes it.
    /// </summary>
    [Theory]
    [InlineData("~20")]
    [InlineData("row(~20)")]
    [InlineData("body(~20)")]
    public void They_Inherit_From_The_Table(string content)
    {
        var root = Root(out var body);
        var table = Table(body, "");
        table.LineHeight = "30px";
        Add(table, content);
        foreach (var part in table.Boxes)
            part.LineHeight = "30px";
        Layout(root);

        Assert.Equal(34, table.Size.Height, 1);
    }

    /// <summary>
    /// A cell spanning rows leaves a box in the rows below, and one that belongs to the table. The next layout took
    /// them for content in no cell: the table was 2px taller, and a cell of 40px over two rows of 8px made it 24px tall
    /// instead of 44px.
    /// </summary>
    [Theory]
    [InlineData("row(cell:2(20) cell(20)) row(cell(20))", 46, 22)]
    [InlineData("row(cell:2(20x40) cell(20)) row(cell(20))", 46, 44)]
    [InlineData("row(cell(20) cell:3(20) cell(20)) row(cell(20) cell(20)) row(cell(20) cell(20))", 68, 32)]
    public void Cells_Spanning_Rows_Are_The_Same_In_The_Next_Layout(string content, int width, int height) =>
        AssertSize(content, width, height);

    /// <summary>
    /// The room for a cell spanning rows keeps its column in each of them, wherever the table is: the cells after it are
    /// below those of the first row, in each layout.
    /// </summary>
    [Theory]
    [InlineData("row(cell:3(50) cell(20)) row(cell(20)) row(cell(20))", 154)]
    [InlineData("row(cell(20) cell:3(30) cell(20)) row(cell(20) cell(20)) row(cell(20) -cell(20) cell(20))", 156)]
    [InlineData("row(-cell(20) cell:3(50) cell(20)) row(cell(20) -cell(20)) -row(cell(20)) row(cell(20))", 154)]
    public void Cells_Beside_One_Spanning_Rows_Keep_Their_Column(string content, int left)
    {
        var root = Root(out var body);
        var box = Box(body, "block");
        box.MarginLeft = "100px";
        var table = Table(box, content);
        var last = table.Boxes.FindAll(static row => row.Display == CssConstants.TableRow)
            .ConvertAll(static row => row.Boxes.FindLast(static cell => cell.Display == CssConstants.TableCell)!);

        for (var i = 1; i <= 3; i++)
        {
            Layout(root);
            Assert.All(last, cell => Assert.Equal(left, cell.Location.X));
        }
    }

    /// <summary>
    /// A cell spans no more rows than there are in its row group, and a hidden one is none. In a group of which only the
    /// first row is displayed, a cell spanning them all did not make the table as tall as it is, and it took a column of
    /// the next group.
    /// </summary>
    [Theory]
    [InlineData("row(cell:3(20x40) cell(20)) -row(cell(20)) -row(cell(20))", 46, 44)]
    [InlineData("row(cell:3(20x40) cell(20)) row(cell(20)) -row(cell(20))", 46, 44)]
    [InlineData("row(cell(20)) row(cell:2(20x40))", 24, 54)]
    [InlineData("body(row(cell:3(20) cell(30)) -row(cell(30)) -row(cell(30))) body(row(cell:2(20) cell(30)) -row(cell(30)))", 56, 22)]
    [InlineData("body(row(cell:2(20) cell(30)) -row(cell(30))) body(row(cell(20) cell(30)) row(cell(20) cell(30)))", 56, 32)]
    [InlineData("head(row(cell:2(20x40) cell(20)) -row(cell(20))) body(row(cell(20) cell(20)))", 46, 54)]
    [InlineData("head(row(cell(20) cell(20))) body(row(cell:2(20x40) cell(20)) row(cell(20)))", 46, 54)]
    public void Cells_Span_The_Rows_There_Are(string content, int width, int height) =>
        AssertSize(content, width, height);

    /// <summary>
    /// Nor does a cell need another after it in the rows it spans. A row without its hidden cells may end before the
    /// cell's column, and did not grow to the height of the cell then: a table was 22px tall around one of 40px.
    /// </summary>
    [Theory]
    [InlineData("row(cell:2(20x40)) row(-cell(20)) row(cell(20))", 24, 54)]
    [InlineData("row(cell(20) cell(20) cell:2(20x40)) row(cell(20) -cell(20))", 68, 44)]
    [InlineData("row(cell(20) cell:2(20x40)) row(cell(20))", 46, 44)]
    // Below it, a cell spanning two columns takes this one as well, and there is no third.
    [InlineData("row(cell(20) cell:2(20)) row(cell:1:2(20))", 46, 22)]
    public void Rows_Grow_To_A_Cell_That_Is_The_Last_In_Them(string content, int width, int height) =>
        AssertSize(content, width, height);

    /// <summary>
    /// CSS 2.1 §17.2: a header group after the first is a row group like others, and so is a footer group. Their rows
    /// stood side by side.
    /// </summary>
    [Theory]
    [InlineData("head(row(cell(20))) head(row(cell(20)) row(cell(30))) body(row(cell(20)))", 34, 42)]
    [InlineData("foot(row(cell(20))) foot(row(cell(30)) row(cell(20))) body(row(cell(20)))", 34, 42)]
    public void Only_The_First_Header_Group_Is_One(string content, int width, int height) =>
        AssertSize(content, width, height);

    /// <summary>A hidden cell has no border that the cells beside it could share: 3px on the outside, and 3px between them.</summary>
    [Fact]
    public void Collapsed_Borders_Pass_Over_A_Hidden_Cell()
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = Table(box, "row(cell(20) -cell(20) cell(20))");
        table.BorderCollapse = CssConstants.Collapse;
        foreach (var cell in table.Boxes[0].Boxes)
        {
            cell.BorderLeftStyle = cell.BorderRightStyle = "solid";
            cell.BorderLeftWidth = cell.BorderRightWidth = "3px";
        }

        Layout(root);

        Assert.Equal(49, table.Size.Width, 1);
        Assert.Equal(49, box.Size.Width, 1);
    }

    /// <summary>
    /// With <c>table-layout: fixed</c> and 100px, a cell of 30px leaves 64px to the one after it. A hidden cell before
    /// them does not count, with a width of its own neither.
    /// </summary>
    [Fact]
    public void A_Fixed_Layout_Passes_Over_A_Hidden_Cell()
    {
        var root = Root(out var body);
        var table = Table(body, "row(-cell(20) cell(20) cell(20))");
        table.TableLayout = "fixed";
        table.Width = "100px";
        var cells = table.Boxes[0].Boxes;
        cells[0].Width = "60px";
        cells[1].Width = "30px";
        CssBox first = cells[1], second = cells[2];
        Layout(root);

        Assert.Equal(new RectangleF(2, 2, 30, 8), new RectangleF(first.Location, first.Size));
        Assert.Equal(new RectangleF(34, 2, 64, 8), new RectangleF(second.Location, second.Size));
    }

    /// <summary>A hidden cell gives its width to no column, and not to several that it spans either.</summary>
    [Theory]
    [InlineData("1")]
    [InlineData("2")]
    public void The_Width_Of_A_Hidden_Cell_Does_Not_Count(string colspan)
    {
        var root = Root(out var body);
        var table = Table(body, "row(cell(20) cell(20))");
        var hidden = Box(Box(table, CssConstants.TableRow), CssConstants.None, new() { ["colspan"] = colspan });
        hidden.Width = "200px";
        Layout(root);

        Assert.Equal(46, table.Size.Width, 1);
    }

    /// <summary>
    /// The rows share the height a table has over their own. Hidden rows and cells have no part in it, and no place or
    /// size themselves.
    /// </summary>
    [Fact]
    public void Extra_Height_Goes_To_What_Is_Displayed()
    {
        var root = Root(out var body);
        var table = Table(body, "-row(cell(20)) row(cell(20) -cell(20)) -row(cell(20)) row(cell(20))");
        table.Height = "66px";
        CssBox first = table.Boxes[1].Boxes[0], second = table.Boxes[3].Boxes[0];
        CssBox[] hidden = [table.Boxes[0], table.Boxes[1].Boxes[1], table.Boxes[2]];
        Layout(root);

        Assert.Equal(66, table.Size.Height, 1);
        Assert.Equal(new RectangleF(2, 2, 20, 30), new RectangleF(first.Location, first.Size));
        Assert.Equal(new RectangleF(2, 34, 20, 30), new RectangleF(second.Location, second.Size));
        Assert.All(hidden, static box => Assert.Equal(RectangleF.Empty, new RectangleF(box.Location, box.Size)));
    }

    [Fact]
    public void A_Hidden_Cell_Has_No_Size()
    {
        var root = Root(out var body);
        var hidden = Table(body, "row(cell(20) -cell(20x40))").Boxes[0].Boxes[1];
        Layout(root);

        Assert.Equal(RectangleF.Empty, new RectangleF(hidden.Location, hidden.Size));
    }

    /// <summary>A table with nothing to display in it has no size.</summary>
    [Theory]
    [InlineData("-row(cell(20)) -row(cell(20))")]
    [InlineData("body(-row(cell(20)))")]
    [InlineData("row(-cell(20) -cell(20))")]
    [InlineData("-20 _")]
    public void A_Table_With_Nothing_Displayed_Is_Empty(string content)
    {
        var root = Root(out var body);
        var table = Table(body, content);
        Layout(root);

        Assert.Equal(SizeF.Empty, table.Size);
    }

    /// <summary>
    /// It has no columns to make it as wide as it says, in 300px here. A percentage made it 0px wide, and a
    /// <c>max-width</c> did not limit it.
    /// </summary>
    [Theory]
    [InlineData("", "120px", "none", 120)]
    [InlineData("", "50%", "none", 150)]
    [InlineData("-row(cell(20))", "50%", "none", 150)]
    [InlineData("-row(cell(20))", "calc(100% - 40px)", "none", 260)]
    [InlineData("row(-cell(20))", "300px", "100px", 100)]
    public void But_As_Wide_As_It_Says(string content, string width, string maxWidth, int expected)
    {
        var root = Root(out var body);
        body.Width = "300px";
        var table = Table(body, content);
        table.Width = width;
        table.MaxWidth = maxWidth;
        Layout(root);

        Assert.Equal(new SizeF(expected, 0), table.Size);
    }

    /// <summary>And it goes below a float that leaves it less room than that, 0px tall as it is.</summary>
    [Theory]
    [InlineData("100%", 0, 20)]
    [InlineData("50%", 100, 0)]
    public void And_Not_Over_A_Float(string width, int left, int top)
    {
        var root = Root(out var body);
        body.Width = "300px";
        var aside = Box(body, "block");
        aside.Float = "left";
        aside.Width = "100px";
        aside.Height = "20px";
        var table = Table(body, "-row(cell(20))");
        table.Width = width;
        Layout(root);

        Assert.Equal(new PointF(left, top), table.Location);
    }

    /// <summary>The table and the inline-block around it have the expected size, in the first layout and in the two after it.</summary>
    private static void AssertSize(string content, int width, int height)
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = Table(box, content);

        for (var i = 1; i <= 3; i++)
        {
            Layout(root);
            Assert.Equal((i, width, height), (i, (int)Math.Round(table.Size.Width), (int)Math.Round(table.Size.Height)));
        }
    }

    private static CssBox Root(out CssBox body)
    {
        var root = new CssBox(null, new HtmlTag("div", false, null), BaseUrl)
        {
            Display = "block",
            Location = new PointF(0, 0),
            Size = new SizeF(1024, 768),
            LayoutEnvironment = new FakeLayoutEnvironment(),
        };

        body = Box(root, "block");
        return root;
    }

    private static CssBox Box(CssBox parent, string display, Dictionary<string, string>? attributes = null) =>
        new(parent, new HtmlTag("div", false, attributes), BaseUrl) { Display = display };

    private static CssBox Table(CssBox parent, string content)
    {
        var table = Box(parent, CssConstants.Table);
        table.BorderSpacing = "2px";
        Add(table, content);
        return table;
    }

    /// <summary>Puts into <paramref name="parent"/> what <paramref name="content"/> says (see the class remarks).</summary>
    private static void Add(CssBox parent, string content)
    {
        for (var at = 0; at < content.Length; at++)
        {
            int depth = 0, end = at;
            for (; end < content.Length && (depth > 0 || content[end] != ' '); end++)
                depth += content[end] == '(' ? 1 : content[end] == ')' ? -1 : 0;

            var item = content[at..end];
            at = end;

            if (item == "_")
            {
                new CssBox(parent, null, BaseUrl) { Display = CssConstants.Inline, Text = " ".AsMemory() }.ParseToWords();
                continue;
            }

            var isHidden = item[0] == '-';
            item = item.TrimStart('-');
            var open = item.IndexOf('(');
            var name = (open < 0 ? item : item[..open]).Split(':');
            var box = name[0] == "table" ? Table(parent, "") : Box(parent, name[0] switch
            {
                "row" => CssConstants.TableRow,
                "cell" => CssConstants.TableCell,
                "head" => CssConstants.TableHeaderGroup,
                "body" => CssConstants.TableRowGroup,
                "foot" => CssConstants.TableFooterGroup,
                "caption" => CssConstants.TableCaption,
                _ => name[0][0] == '~' ? CssConstants.InlineBlock : CssConstants.Block,
            }, name.Length > 1 ? new() { ["rowspan"] = name[1], ["colspan"] = name.ElementAtOrDefault(2) ?? "1" } : null);

            if (open < 0)
            {
                var size = name[0].TrimStart('~').Split('x');
                box.Width = size[0] + "px";
                box.Height = size.ElementAtOrDefault(1) is { } height ? height + "px" : "8px";
            }
            else
            {
                Add(box, item[(open + 1)..^1]);
            }

            if (isHidden)
                box.Display = CssConstants.None;
        }
    }

    private static void Layout(CssBox root)
    {
        FlexGridItemBlockification.Generate(root);
        root.PerformLayout(root.LayoutEnvironment);
    }

    private sealed class FakeLayoutEnvironment : ILayoutEnvironment
    {
        private static readonly Broiler.Graphics.Text.ILayoutFont TheFont = new FakeFont();
        public Broiler.Graphics.Text.ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => TheFont;
        public SizeF MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text) => new(8 * text.Length, 16);
        public void MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth) { charFit = text.Length; charFitWidth = 8 * text.Length; }
        public double GetWhitespaceWidth(Broiler.Graphics.Text.ILayoutFont font) => 4;
        public ImageIntrinsics GetImageIntrinsics(object imageHandle) => default;
        public Broiler.Graphics.Color.BColor ParseColor(string value) => default;
        public void RequestRefresh(bool relayout) { }
        public SizeF ViewportSize => new(1024, 768);
        public PointF RootLocation => PointF.Empty;
        public SizeF ActualSize { get; set; }
        public bool AvoidGeometryAntialias => false;
        public SizeF PageSize => new(1024, 768);
        public int MarginTop => 0;
        public void ReportLayoutError(string message, Exception? exception = null) { }
        public bool AvoidAsyncImagesLoading => true;
        public bool AvoidImagesLateLoading => true;
        public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => null!;
        public string FormatListMarker(int number, string style) => string.Empty;
    }

    private sealed class FakeFont : Broiler.Graphics.Text.ILayoutFont
    {
        public double Size => 16;
        public double Height => 16;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
