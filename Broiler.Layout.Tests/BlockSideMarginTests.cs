using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS2.1 §10.3.3: the side margins of a block with a width of its own take what it leaves of its
/// containing block. The <c>auto</c> ones share it. Where there are none, or no space for them, one
/// margin gives way, and in right-to-left text it is the left one, which puts the block at the right.
/// </summary>
/// <remarks>
/// <para>
/// They did so only in a box that is laid out without being measured for its content first, as flex
/// items, floats and inline-blocks of <c>auto</c> width and all table cells are. Measuring a box reads
/// the margins of the blocks in it, which made an <c>auto</c> one zero for good, and kept a
/// right-to-left block at its left margin: every block in such a box stood at its left.
/// </para>
/// <para>
/// Each number is how far the block is from the left of its container's content box, or in vertical
/// text from the top, measured in Chromium 159. The seven of a set are for the margins of
/// <see cref="Margins"/>, in that order.
/// </para>
/// </remarks>
public sealed class BlockSideMarginTests
{
    private static readonly (string Left, string Right)[] Margins =
        [("0", "0"), ("auto", "auto"), ("auto", "0"), ("0", "auto"), ("auto", "10px"), ("10px", "auto"), ("10px", "20px")];

    /// <summary>A 50px block in a container 200px wide, which holds a 200px block, too.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex item")]
    [InlineData("column flex item")]
    [InlineData("grid item")]
    [InlineData("float")]
    [InlineData("inline-block")]
    [InlineData("table cell")]
    [InlineData("positioned")]
    [InlineData("fit-content")]
    [InlineData("blocks in a float")]
    public void In_A_Box_Measured_First_They_Take_What_The_Block_Leaves(string container)
    {
        Assert.Equal("0 75 150 0 140 10 10", Lefts(page => Container(page, container, "ltr"), "50px"));
        Assert.Equal("150 75 150 0 140 10 130", Lefts(page => Container(page, container, "rtl"), "50px"));
    }

    /// <summary>
    /// Control, which passes before and after: a block 200px wide, which is not measured.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Control_In_A_Block_With_A_Width_They_Take_What_The_Block_Leaves()
    {
        Assert.Equal("0 75 150 0 140 10 10", Lefts(page => Container(page, "block", "ltr"), "50px"));
        Assert.Equal("150 75 150 0 140 10 130", Lefts(page => Container(page, "block", "rtl"), "50px"));
    }

    /// <summary>
    /// A block as wide as its content, two inline-blocks 20 and 30px wide, is measured itself, and so
    /// lost its margins in any container. It is no narrower for them: <c>fit-content</c> takes the
    /// specified margins off the space it has, an <c>auto</c> one as nothing, and not what they come to.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("fit-content")]
    [InlineData("max-content")]
    public void A_Block_As_Wide_As_Its_Content_Has_Them_Too(string width)
    {
        Assert.Equal("0 75 150 0 140 10 10", Lefts(page => Container(page, "block", "ltr"), width, AddContent));
        Assert.Equal("150 75 150 0 140 10 130", Lefts(page => Container(page, "block", "rtl"), width, AddContent));

        static void AddContent(CssBox block)
        {
            foreach (string inlineBlock in (string[])["20px", "30px"])
                LayoutTestPage.Box(block, box => (box.Display, box.Width, box.Height) = ("inline-block", inlineBlock, "10px"));
        }
    }

    /// <summary>
    /// A 200px block in a container 160px wide leaves nothing for <c>auto</c> margins. In right-to-left
    /// text it ends at the container's right, less its right margin, and begins outside its left. It
    /// began at its left margin, even where the container was not measured.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("block")]
    [InlineData("float")]
    [InlineData("inline-block")]
    [InlineData("positioned")]
    public void A_Block_Too_Wide_For_Its_Container_Overflows_At_The_End_Of_The_Text(string container)
    {
        Assert.Equal("0 0 0 0 0 10 10", Lefts(page => Container(page, container, "ltr", "160px"), "200px"));
        Assert.Equal("-40 -40 -40 -40 -50 -40 -60", Lefts(page => Container(page, container, "rtl", "160px"), "200px"));
    }

    /// <summary>
    /// In a positioned container with a width of its own, which is not measured, right-to-left text
    /// put no block at the right.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void In_A_Positioned_Container_A_Right_To_Left_Block_Is_At_The_Right() =>
        Assert.Equal("150 75 150 0 140 10 130", Lefts(page => Container(page, "positioned", "rtl", "200px"), "50px"));

    /// <summary>
    /// A 300px block with <c>overflow: hidden</c> beside a float 100px wide in a 600px container goes
    /// by its margins into the 500px the float leaves. In right-to-left text one before a right float
    /// went below it, unless it had an <c>auto</c> margin.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("block", "left", "100 200 300 100 290 100 100", "300 200 300 100 290 100 280")]
    [InlineData("block", "right", "0 100 200 0 200 10 10", "200 100 200 0 200 10 200")]
    [InlineData("table cell", "left", "100 200 300 100 290 100 100", "300 200 300 100 290 100 280")]
    [InlineData("table cell", "right", "0 100 200 0 200 10 10", "200 100 200 0 200 10 200")]
    public void Beside_A_Float_They_Take_What_The_Float_Leaves(string container, string side, string ltr, string rtl)
    {
        foreach (string direction in (string[])["ltr", "rtl"])
        {
            string lefts = Lefts(page =>
            {
                var box = Container(page, container, direction, "600px");
                LayoutTestPage.Float(box, side, 100, 30);
                return box;
            }, "300px", block => block.Overflow = "hidden", block => Assert.Equal(0, block.Location.Y - block.ParentBox!.ClientTop, 1));

            Assert.Equal(direction == "ltr" ? ltr : rtl, lefts);
        }
    }

    /// <summary>
    /// One 700px wide fits beside no float in 600px and goes below it, 30px down, and there overflows
    /// at the end of the text, too.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("left")]
    [InlineData("right")]
    public void Below_A_Float_A_Block_Too_Wide_Overflows_At_The_End_Of_The_Text(string side)
    {
        Assert.Equal("0 0 0 0 0 10 10", Below("ltr"));
        Assert.Equal("-100 -100 -100 -100 -110 -100 -120", Below("rtl"));

        string Below(string direction) => Lefts(page => Beside(page, side, direction), "700px",
            block => block.Overflow = "hidden", block => Assert.Equal(30, block.Location.Y - block.ParentBox!.ClientTop, 1));
    }

    /// <summary>
    /// Control, which passes before and after: a block of <c>auto</c> width fills the space the float
    /// leaves but for its margins, and neither gives way.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "left", "100 100 100 100 100 100 100", "500 500 500 500 490 500 480")]
    [InlineData("rtl", "left", "100 100 100 100 100 100 100", "500 500 500 500 490 500 480")]
    [InlineData("ltr", "right", "0 0 0 0 0 10 10", "500 500 500 500 500 490 490")]
    [InlineData("rtl", "right", "0 0 0 0 0 10 10", "500 500 500 500 500 490 490")]
    public void Control_Beside_A_Float_A_Block_Of_Auto_Width_Keeps_Its_Margins(string direction, string side, string lefts, string widths)
    {
        var found = new List<double>();

        Assert.Equal(lefts, Lefts(page => Beside(page, side, direction), "auto",
            block => block.Overflow = "hidden", block => found.Add(block.Size.Width)));
        Assert.Equal(widths, Join(found));
    }

    /// <summary>
    /// A <c>justify-self</c> that aligns the block does it by the margins the block has, in either
    /// direction, and not by what one gives way to in right-to-left text. An <c>auto</c> margin takes
    /// the space before it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr")]
    [InlineData("rtl")]
    public void Justify_Self_Aligns_The_Block_In_What_They_Leave(string direction) =>
        Assert.Equal("75 75 150 0 140 10 70",
            Lefts(page => Container(page, "flex item", direction), "50px", block => block.JustifySelf = "center"));

    /// <summary>
    /// In vertical text, the margins along the lines are the top and bottom ones: a 40px tall block in
    /// a flex item 200px tall is in the middle with <c>margin: auto 0</c>, and
    /// <c>margin: 0 auto</c> moves it nowhere. The six are for no margins, <c>0 auto</c>,
    /// <c>auto 0</c>, an <c>auto</c> top one, an <c>auto</c> bottom one, and <c>auto</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical-lr", "ltr", "0 0 80 160 0 80")]
    [InlineData("vertical-rl", "ltr", "0 0 80 160 0 80")]
    [InlineData("vertical-lr", "rtl", "160 160 80 160 0 80")]
    [InlineData("vertical-rl", "rtl", "160 160 80 160 0 80")]
    public void In_Vertical_Text_The_Top_And_Bottom_Ones_Take_It(string writingMode, string direction, string expected)
    {
        var tops = new List<double>();

        foreach (var (top, right, bottom, left) in ((string, string, string, string)[])
            [("0", "0", "0", "0"), ("0", "auto", "0", "auto"), ("auto", "0", "auto", "0"), ("auto", "0", "0", "0"), ("0", "0", "auto", "0"), ("auto", "auto", "auto", "auto")])
        {
            var page = new LayoutTestPage("800px");
            var row = LayoutTestPage.Box(page.Block, box => box.Display = "flex");
            var item = LayoutTestPage.Box(row, box =>
                (box.WritingMode, box.Direction, box.Width, box.Height) = (writingMode, direction, "300px", "200px"));
            var block = LayoutTestPage.Box(item, box =>
            {
                (box.WritingMode, box.Direction, box.Width, box.Height) = (writingMode, direction, "50px", "40px");
                (box.MarginTop, box.MarginRight, box.MarginBottom, box.MarginLeft) = (top, right, bottom, left);
            });

            page.Layout();
            tops.Add(block.Location.Y - item.Location.Y);
        }

        Assert.Equal(expected, Join(tops));
    }

    /// <summary>
    /// A flex item's margins are its container's to solve (CSS Flexbox §8.1). Solved for the width of
    /// the whole container, as a block's are, they put the second of two items outside it. They were
    /// for a percentage in right-to-left text; the others pass before, too.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "auto", "auto")]
    [InlineData("ltr", "auto", "0")]
    [InlineData("rtl", "0", "0")]
    [InlineData("rtl", "10%", "0")]
    public void A_Flex_Container_Keeps_Its_Items_Side_By_Side(string direction, string marginLeft, string marginRight)
    {
        var page = new LayoutTestPage("800px");
        var row = LayoutTestPage.Box(page.Block, box => (box.Display, box.Direction, box.Width) = ("flex", direction, "300px"));

        foreach (string width in (string[])["40px", "30px"])
        {
            LayoutTestPage.Box(row, box =>
                (box.Direction, box.Width, box.Height, box.MarginLeft, box.MarginRight) = (direction, width, "10px", marginLeft, marginRight));
        }

        page.Layout();

        var inOrder = row.Boxes.OrderBy(item => item.Location.X).ToArray();
        Assert.InRange(inOrder[0].Location.X, row.ClientLeft, inOrder[1].Location.X - inOrder[0].Size.Width + 0.1);
        Assert.InRange(inOrder[1].ActualRight, row.ClientLeft, row.ClientRight + 0.1);
    }

    /// <summary>
    /// The used margins are what the block leaves, 75px each of 200px around 50px, and in a box of
    /// twice the size by <c>zoom</c>, where they come to 50px each of 200px around 100px, they are not
    /// zoomed again.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void The_Used_Margins_Are_What_The_Block_Leaves()
    {
        AssertMargins(75, zoom: "1");

        NativeZoom.Enabled = true;
        try
        {
            AssertMargins(50, zoom: "2");
        }
        finally
        {
            NativeZoom.Enabled = false;
        }

        static void AssertMargins(double expected, string zoom)
        {
            var page = new LayoutTestPage("800px");
            var container = Container(page, "flex item", "ltr");
            var block = LayoutTestPage.Box(container, box =>
                (box.Width, box.Height, box.MarginLeft, box.MarginRight, box.Zoom) = ("50px", "10px", "auto", "auto", zoom));

            page.Layout();

            Assert.Equal(expected, block.ActualMarginLeft, 1);
            Assert.Equal(expected, block.ActualMarginRight, 1);
            Assert.Equal(expected, block.Location.X - container.ClientLeft, 1);
        }
    }

    /// <summary>A 600px wide block that begins with a float 100px wide and 30px tall.</summary>
    private static CssBox Beside(LayoutTestPage page, string side, string direction)
    {
        var box = Container(page, "block", direction, "600px");
        LayoutTestPage.Float(box, side, 100, 30);
        return box;
    }

    /// <summary>
    /// A container of the given kind on <paramref name="page"/>: <paramref name="width"/> wide, or, in
    /// the kinds that are measured, as wide as a 200px block it holds.
    /// </summary>
    private static CssBox Container(LayoutTestPage page, string kind, string direction, string? width = null)
    {
        var container = kind switch
        {
            "block" => Box(page.Block, box => box.Width = width ?? "200px"),
            "flex item" => Box(Box(page.Block, box => (box.Display, box.Width) = ("flex", "300px")), box => box.Width = "200px"),
            "column flex item" => Box(Box(page.Block, box => (box.Display, box.FlexDirection, box.Width) = ("flex", "column", "200px"))),
            "grid item" => Box(Box(page.Block, box => (box.Display, box.Width) = ("grid", "200px"))),
            "float" => Box(page.Block, box => (box.Float, box.Width) = ("left", width ?? "auto")),
            "inline-block" => Box(page.Block, box => (box.Display, box.Width) = ("inline-block", width ?? "auto")),
            "table cell" => Cell(Box(page.Block, box => (box.Display, box.Width) = ("table", width ?? "auto"))),
            "positioned" => Box(page.Block, box => (box.Position, box.Left, box.Top, box.Width) = (CssConstants.Absolute, "0", "0", width ?? "auto")),
            "fit-content" => Box(page.Block, box => box.Width = "fit-content"),
            "blocks in a float" => Box(Box(Box(page.Block, box => box.Float = "left"))),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

        if (width == null)
            Box(container, box => (box.Width, box.Height) = ("200px", "5px"));

        return container;

        CssBox Box(CssBox parent, Action<CssBox>? style = null) =>
            LayoutTestPage.Box(parent, box =>
            {
                box.Direction = direction;
                style?.Invoke(box);
            });

        CssBox Cell(CssBox table)
        {
            var rows = Box(table, box => box.Display = "table-row-group");
            return Box(Box(rows, box => box.Display = "table-row"), box => box.Display = "table-cell");
        }
    }

    /// <summary>
    /// How far a block <paramref name="width"/> wide is from the left of its container with each pair
    /// of <see cref="Margins"/>, on a page of its own.
    /// </summary>
    private static string Lefts(Func<LayoutTestPage, CssBox> container, string width,
        Action<CssBox>? style = null, Action<CssBox>? check = null)
    {
        var lefts = new List<double>();

        foreach (var (left, right) in Margins)
        {
            var page = new LayoutTestPage("800px");
            var box = container(page);
            var block = LayoutTestPage.Box(box, block =>
                (block.Width, block.Height, block.MarginLeft, block.MarginRight) = (width, "10px", left, right));
            style?.Invoke(block);

            page.Layout();
            check?.Invoke(block);
            lefts.Add(block.Location.X - box.ClientLeft);
        }

        return Join(lefts);
    }

    private static string Join(IEnumerable<double> values) =>
        string.Join(" ", values.Select(value => (int)Math.Round(value, MidpointRounding.AwayFromZero)));
}
