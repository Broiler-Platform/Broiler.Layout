using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box that takes its width from a table in it is as wide as the table, the border spacing between
/// and around the table's cells counted.
/// </summary>
/// <remarks>
/// <para>
/// The spacing was left out for each column of a table with a row group, as every one in HTML has. A
/// cell around a table of five columns was 10px too narrow with the default <c>border-spacing: 2px</c>,
/// and the inner table ran over the border into the next cell.
/// </para>
/// <para>
/// The tables here are written as the widths of their cells in px: <c>20 30:2 / 20</c> is a row with a
/// 20px cell and a 30px one spanning two columns, and a second row. A <c>|</c> begins another row group,
/// which <c>head</c> or <c>foot</c> can name. The expected widths are Chromium 159's.
/// </para>
/// </remarks>
public sealed class MeasuredTableSpacingTests
{
    private static readonly Uri BaseUrl = new("file:///measured-table-spacing.html");

    /// <summary>With the default spacing of 2px, the inline-block and the table in it are equally wide.</summary>
    [Theory]
    [InlineData("20", 24)]
    [InlineData("20 30 20", 78)]
    [InlineData("20 / 20 30 / 20", 56)]
    [InlineData("20 | 20 30", 56)]
    [InlineData("head 20 20 20", 68)]
    [InlineData("foot 20 20", 46)]
    [InlineData("head 20 20 20 | 20", 68)]
    // A cell spanning columns covers the spacing between them: only what is around it counts.
    [InlineData("60:3", 64)]
    [InlineData("200:3 / 20 20 20", 204)]
    [InlineData("head 200:4 | 20 20 20 20", 204)]
    [InlineData("100:2 20 / 20 20 20", 126)]
    [InlineData("head 20 20 20 | 10:3", 68)]
    public void An_Inline_Block_Is_As_Wide_As_The_Table_In_It(string cells, double expected)
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = Table(box, cells);
        Layout(root);

        Assert.Equal(expected, table.Size.Width, 1);
        Assert.Equal(expected, box.Size.Width, 1);
    }

    /// <summary>The same goes for the other boxes that are as wide as what is in them.</summary>
    [Theory]
    [InlineData("float")]
    [InlineData("table-cell")]
    [InlineData("position")]
    [InlineData("flex")]
    [InlineData("min-content")]
    public void So_Is_Every_Box_That_Fits_Its_Content(string kind)
    {
        var root = Root(out var body);
        var parent = kind switch
        {
            "flex" => Box(body, "flex"),
            "table-cell" => Box(Table(body, ""), CssConstants.TableRow),
            _ => body,
        };
        var box = Box(parent, kind == "table-cell" ? kind : "block");
        if (kind == "float")
            box.Float = CssConstants.Left;
        else if (kind == "position")
            box.Position = CssConstants.Absolute;
        else if (kind == "min-content")
            box.Width = kind;

        Table(box, "20 30 20");
        Layout(root);

        Assert.Equal(78, box.Size.Width, 1);
    }

    /// <summary>A long table counts like a short one. Only the first 30 rows did.</summary>
    [Fact]
    public void Every_Row_Counts()
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        Table(box, string.Join(" / ", Enumerable.Repeat("20", 40)) + " / 20 20");
        Layout(root);

        Assert.Equal(46, box.Size.Width, 1);
    }

    /// <summary>The spacing is the horizontal one, and there is none where the borders are collapsed.</summary>
    [Theory]
    [InlineData("0", "separate", 40)]
    [InlineData("7px 3px", "separate", 61)]
    [InlineData("7px 3px", "collapse", 40)]
    public void It_Is_The_Spacing_The_Table_Has(string spacing, string collapse, double expected)
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = Table(box, "20 20");
        table.BorderSpacing = spacing;
        table.BorderCollapse = collapse;
        Layout(root);

        Assert.Equal(expected, box.Size.Width, 1);
    }

    /// <summary>An inline table is measured with its spacing, too. It had none at all.</summary>
    [Fact]
    public void An_Inline_Table_Has_It_As_Well()
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        Table(box, "20 20").Display = CssConstants.InlineTable;
        Layout(root);

        Assert.Equal(46, box.Size.Width, 1);
    }

    /// <summary>
    /// A table can be measured before it has given its cells a row, or its content a cell. What is next to
    /// each other in a row and in no cell shares one, and there is no spacing in it. The spacing is 10px,
    /// and there are inline-blocks of 20px in the cells and beside them.
    /// </summary>
    [Theory]
    [InlineData("cell cell cell", 100)]
    [InlineData("group(cell cell)", 70)]
    [InlineData("caption cell cell", 70)]
    [InlineData("box", 40)]
    [InlineData("row(box box)", 60)]
    [InlineData("row(cell box box cell)", 120)]
    public void Cells_Need_No_Row_And_Content_No_Cell(string content, double expected)
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        CssTable(box, content);
        Layout(root);

        Assert.Equal(expected, box.Size.Width, 1);
    }

    /// <summary>
    /// In a table that has rows, these have the spacing between their cells. Two more cells in no row, with
    /// 5px in each, do not make the box wider than the two of 20px and the spacing around them.
    /// </summary>
    [Fact]
    public void Cells_Beside_The_Rows_Do_Not_Make_Them_Wider()
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = Table(box, "20 20");
        for (var i = 0; i < 2; i++)
            Block(Box(table, CssConstants.TableCell), "5px");
        Layout(root);

        Assert.Equal(46, box.Size.Width, 1);
    }

    /// <summary>
    /// The layout also gives cells to what is not displayed, and each box in no row one of its own. Browsers
    /// do neither. The box fits the table that this makes all the same, in the first layout and after it.
    /// </summary>
    [Theory]
    [InlineData("row(cell hidden cell)")]
    [InlineData("row(cell hidden hidden hidden cell)")]
    [InlineData("row(hidden cell cell)")]
    [InlineData("cell hidden cell")]
    [InlineData("group(cell hidden hidden)")]
    [InlineData("box box box")]
    public void The_Box_Fits_The_Table_However_That_Is_Laid_Out(string content)
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = CssTable(box, content);

        for (var i = 0; i < 3; i++)
        {
            Layout(root);
            Assert.Equal(table.Size.Width, box.Size.Width, 1);
        }
    }

    /// <summary>A cell spanning rows leaves a box in the rows below. The next layout does not count it as a cell.</summary>
    [Fact]
    public void A_Cell_Spanning_Rows_Does_Not_Make_The_Box_Wider_In_The_Next_Layout()
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var row = Box(Table(box, ""), CssConstants.TableRow);
        Block(Box(row, CssConstants.TableCell, "td", new() { ["rowspan"] = "2" }), "5px");
        Block(Box(row, CssConstants.TableCell), "5px");
        Block(Box(Box(row.ParentBox!, CssConstants.TableRow), CssConstants.TableCell), "50px");
        Layout(root);
        var width = box.Size.Width;
        Layout(root);

        Assert.Equal(width, box.Size.Width, 1);
    }

    /// <summary>
    /// A caption stands outside the table's border (CSS 2.1 §17.4), so one that is wider than the table
    /// makes the box as wide as itself: 100px. The box was 112px wide around the bordered table.
    /// </summary>
    [Theory]
    [InlineData("0", "0")]
    [InlineData("5px", "0")]
    [InlineData("5px", "3px")]
    public void A_Caption_Is_Outside_The_Spacing_The_Border_And_The_Padding(string border, string padding)
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = Table(box, "20");
        table.BorderLeftWidth = table.BorderRightWidth = border;
        table.BorderLeftStyle = table.BorderRightStyle = "solid";
        table.PaddingLeft = table.PaddingRight = padding;
        Block(Box(table, CssConstants.TableCaption), "100px");
        Layout(root);

        Assert.Equal(100, table.Size.Width, 1);
        Assert.Equal(100, box.Size.Width, 1);
    }

    /// <summary>What comes after a caption is inside them again: 100px in a cell, 4px of spacing and 10px of border.</summary>
    [Fact]
    public void The_Rows_After_A_Caption_Are_Inside_Them()
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = Table(box, "");
        table.BorderLeftWidth = table.BorderRightWidth = "5px";
        table.BorderLeftStyle = table.BorderRightStyle = "solid";
        Block(Box(table, CssConstants.TableCaption), "10px");
        Rows(table, "100");
        Layout(root);

        Assert.Equal(114, table.Size.Width, 1);
        Assert.Equal(114, box.Size.Width, 1);
    }

    /// <summary>A column element with a width is in the spacing. This was right before.</summary>
    [Fact]
    public void Control_A_Column_Element_Is_Inside_The_Spacing()
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = Table(box, "");
        Box(table, CssConstants.TableColumn, "col").Width = "100px";
        Rows(table, "20");
        Layout(root);

        Assert.Equal(104, box.Size.Width, 1);
    }

    /// <summary>Chromium makes room for the spacing around a table without cells, though that has none.</summary>
    [Fact]
    public void A_Table_Without_Cells_Is_Measured_With_The_Spacing_Around_It()
    {
        var root = Root(out var body);
        var box = Box(body, CssConstants.InlineBlock);
        var table = Table(box, "");
        Layout(root);

        Assert.Equal(0, table.Size.Width, 1);
        Assert.Equal(4, box.Size.Width, 1);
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

    private static CssBox Box(CssBox parent, string display, string tag = "div", Dictionary<string, string>? attributes = null) =>
        new(parent, new HtmlTag(tag, false, attributes), BaseUrl) { Display = display };

    private static void Block(CssBox parent, string width, string display = "block")
    {
        var block = Box(parent, display);
        block.Width = width;
        block.Height = "8px";
    }

    private static CssBox Table(CssBox parent, string cells)
    {
        var table = Box(parent, CssConstants.Table, "table");
        table.BorderSpacing = "2px";
        if (cells.Length > 0)
            Rows(table, cells);
        return table;
    }

    /// <summary>
    /// A table with a spacing of 10px and the <paramref name="content"/> as it says, in a <c>row( )</c>, in a
    /// <c>group( )</c> or in the table itself. There is a 20px inline-block for each <c>box</c>, in each
    /// <c>cell</c> or <c>caption</c>, and in each cell that is <c>hidden</c>.
    /// </summary>
    private static CssBox CssTable(CssBox parent, string content)
    {
        var table = Table(parent, "");
        table.BorderSpacing = "10px";
        var at = table;

        foreach (var part in content.Replace("(", "( ").Replace(")", " )").Split(' '))
        {
            if (part == ")")
                at = table;
            else if (part.EndsWith('('))
                at = Box(table, part == "row(" ? CssConstants.TableRow : CssConstants.TableRowGroup);
            else
                Block(part switch
                {
                    "box" => at,
                    "cell" => Box(at, CssConstants.TableCell),
                    "caption" => Box(at, CssConstants.TableCaption),
                    _ => Box(at, CssConstants.None),
                }, "20px", CssConstants.InlineBlock);
        }

        return table;
    }

    /// <summary>Gives <paramref name="table"/> the rows that <paramref name="cells"/> says (see the class remarks).</summary>
    private static void Rows(CssBox table, string cells)
    {
        foreach (var part in cells.Split(" | "))
        {
            var group = Box(table, part[0] switch
            {
                'h' => CssConstants.TableHeaderGroup,
                'f' => CssConstants.TableFooterGroup,
                _ => CssConstants.TableRowGroup,
            });

            foreach (var line in part.Replace("head ", "").Replace("foot ", "").Split(" / "))
            {
                var row = Box(group, CssConstants.TableRow, "tr");

                foreach (var text in line.Split(' '))
                {
                    var width = text.Split(':');
                    var cell = Box(row, CssConstants.TableCell, "td", width.Length > 1 ? new() { ["colspan"] = width[1] } : null);
                    Block(cell, width[0] + "px");
                }
            }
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
