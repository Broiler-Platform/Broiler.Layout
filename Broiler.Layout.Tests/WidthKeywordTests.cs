using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Sizing 3 §5.1: a <c>width</c>, <c>min-width</c>, <c>max-width</c> or <c>flex-basis</c> can go by the content of the box:
/// <c>max-content</c> is as wide as it is if nothing wraps, <c>min-content</c> as wide as its widest part, and <c>fit-content</c>
/// the first, or as wide as there is room, but no narrower than the second.
/// </summary>
/// <remarks>
/// <para>
/// In most places they were read as lengths, and are 0px there. A block with <c>max-width: max-content</c> was 0px wide, and so was an
/// inline-block with <c>width: fit-content</c>; a <c>min-width</c> did nothing but in the items of a row, and an item with
/// <c>flex-basis: max-content</c> was as narrow as its content can be. A table took <c>max-content</c> and <c>min-content</c>
/// for <c>auto</c>.
/// </para>
/// <para>
/// The content here is two boxes on a line that are 60px wide each, so it is 120px wide, or 60px. There are 200px of room for the box,
/// then 100px, and then 200px again. The widths are Chromium 159's.
/// </para>
/// </remarks>
public sealed class WidthKeywordTests
{
    /// <summary>The styles of boxes in one another, down to the one with the content. The box with the width is the one with a star.</summary>
    private static readonly Dictionary<string, string[]> Places = new()
    {
        ["a block"] = ["*"],
        ["a float"] = ["float:left;*"],
        ["an inline-block"] = ["display:inline-block;*"],
        ["an inline-flex"] = ["display:inline-flex;*", ""],
        ["an inline-grid"] = ["display:inline-grid;*", ""],
        ["a positioned box"] = ["position:absolute;*"],
        ["an item of a column"] = ["display:flex;flex-direction:column;align-items:flex-start", "*"],
        ["a stretched item of a column"] = ["display:flex;flex-direction:column", "*"],
        ["an item of a grid"] = ["display:grid;justify-items:start", "*"],
        ["a stretched item of a grid"] = ["display:grid", "*"],
    };

    private static readonly Dictionary<string, string[]> Tables = new()
    {
        ["a table"] = ["display:table;*", "display:table-row", "display:table-cell"],
        ["a table on a line"] = ["display:inline-table;*", "display:table-row", "display:table-cell"],
        ["a table that floats"] = ["display:table;float:left;*", "display:table-row", "display:table-cell"],
        ["a positioned table"] = ["display:table;position:absolute;*", "display:table-row", "display:table-cell"],
    };

    [Theory]
    [InlineData("width:max-content", 120, 120)]
    [InlineData("width:min-content", 60, 60)]
    [InlineData("width:fit-content", 120, 100)]
    [InlineData("width:max-content;padding:0 10px", 140, 140)]
    [InlineData("width:min-content;padding:0 10px;box-sizing:border-box", 80, 80)]
    [InlineData("width:max-content;max-width:90px", 90, 90)]
    [InlineData("width:min-content;min-width:70px", 70, 70)]
    public void A_Box_Is_As_Wide_As_Its_Width_Says(string style, double in200, double in100) =>
        AssertInEach(Places, style, in200, in100);

    [Theory]
    [InlineData("width:max-content", 120, 120)]
    [InlineData("width:min-content", 60, 60)]
    [InlineData("width:fit-content", 120, 100)]
    [InlineData("width:max-content;padding:0 10px", 140, 140)]
    [InlineData("width:min-content;padding:0 10px", 80, 80)]
    public void So_Is_A_Table(string style, double in200, double in100) =>
        AssertInEach(Tables, style, in200, in100);

    /// <summary>
    /// By <c>max-content</c>, a table is as wide as its cells are together, here 40px and 60px. Percentages of theirs would ask for
    /// more, and with <c>width: auto</c> they do.
    /// </summary>
    [Theory]
    [InlineData("width:50%", "", 100)]
    [InlineData("width:50%", "width:30%", 100)]
    [InlineData("width:100%", "", 100)]
    [InlineData("width:70px", "", 130)]
    public void By_Max_Content_A_Table_Goes_By_Its_Cells_And_Not_By_Their_Percentages(string first, string second, double expected)
    {
        foreach (string box in new[] { "", "float:left", "width:40px" })
        {
            var page = new LayoutTestPage("300px");
            var table = Styled(Styled(page.Block, box), "display:table;width:max-content");
            var row = Styled(table, "display:table-row");
            Styled(Styled(row, "display:table-cell;" + first), "width:40px;height:8px");
            Styled(Styled(row, "display:table-cell;" + second), "width:60px;height:8px");
            page.Layout();

            Assert.Equal((box, expected), (box, Math.Round(table.Size.Width, 1)));
        }
    }

    [Theory]
    [InlineData("max-width:max-content", 120, 100)]
    [InlineData("max-width:min-content", 60, 60)]
    [InlineData("max-width:fit-content", 120, 100)]
    public void A_Box_Is_No_Wider_Than_Its_Max_Width_Says(string style, double in200, double in100) =>
        AssertInEach(Places, style, in200, in100);

    /// <summary>A minimum wins over a maximum (CSS2.1 §10.4), whichever of the two goes by the content.</summary>
    [Theory]
    [InlineData("min-width:max-content;width:20px", 120, 120)]
    [InlineData("min-width:min-content;width:20px", 60, 60)]
    [InlineData("min-width:fit-content;width:20px", 120, 100)]
    [InlineData("min-width:max-content;width:20px;padding:0 10px", 140, 140)]
    [InlineData("min-width:fit-content;width:20px;padding:0 10px;box-sizing:border-box", 140, 100)]
    [InlineData("min-width:max-content;max-width:min-content", 120, 120)]
    [InlineData("min-width:max-content;max-width:30px", 120, 120)]
    [InlineData("min-width:80px;max-width:min-content", 80, 80)]
    public void A_Box_Is_No_Narrower_Than_Its_Min_Width_Says(string style, double in200, double in100) =>
        AssertInEach(Places, style, in200, in100);

    [Theory]
    [InlineData("flex-shrink:0;flex-basis:max-content", 120, 120)]
    [InlineData("flex-shrink:0;flex-basis:min-content", 60, 60)]
    [InlineData("flex-shrink:0;flex-basis:fit-content", 120, 100)]
    [InlineData("flex-shrink:0;flex-basis:fit-content;margin:0 0 0 10px", 120, 90)]
    [InlineData("flex-shrink:0;flex-basis:max-content;padding:0 10px", 140, 140)]
    [InlineData("flex-shrink:0;flex-basis:max-content;width:20px", 120, 120)]
    [InlineData("flex-shrink:0;width:fit-content", 120, 100)]
    [InlineData("flex-shrink:0;width:fit-content;margin:0 0 0 10px", 120, 90)]
    [InlineData("flex-grow:1;flex-basis:max-content", 200, 100)]
    [InlineData("flex-grow:1;flex-basis:0;max-width:max-content", 120, 100)]
    [InlineData("flex-grow:1;flex-basis:0;max-width:min-content", 60, 60)]
    [InlineData("flex-grow:1;flex-basis:0;max-width:fit-content", 120, 100)]
    public void An_Item_Of_A_Row_Flexes_From_Its_Basis_And_To_Its_Limits(string style, double in200, double in100) =>
        AssertInEach(new() { ["a row"] = ["display:flex", "*"] }, style, in200, in100);

    /// <summary>
    /// In a grid, the room is the item's column, and the keywords count for how wide that is. Of the two items in a 200px grid,
    /// the first has the style, and the numbers are its width, that of the block in it, and where the second one is.
    /// </summary>
    [Theory]
    [InlineData("1fr 1fr", "min-width:max-content", "120 120 120")]
    [InlineData("1fr 1fr", "min-width:fit-content", "100 100 100")]
    [InlineData("1fr 1fr", "min-width:fit-content;width:20px", "100 100 100")]
    [InlineData("1fr 1fr", "max-width:min-content", "60 60 100")]
    [InlineData("min-content auto", "min-width:max-content", "120 120 120")]
    [InlineData("max-content auto", "max-width:min-content", "60 60 60")]
    [InlineData("auto auto", "max-width:min-content", "60 60 130")]
    [InlineData("60px 1fr", "min-width:max-content", "120 120 60")]
    [InlineData("60px 1fr", "max-width:max-content", "60 60 60")]
    [InlineData("60px 1fr", "min-width:max-content;max-width:30px", "120 120 60")]
    [InlineData("60px 1fr", "min-width:50%;max-width:20px", "30 30 60")]
    [InlineData("max-content auto", "width:180px;max-width:min-content", "60 60 60")]
    [InlineData("min-content auto", "width:20px;min-width:fit-content", "60 60 60")]
    [InlineData("max-content auto", "width:20px;min-width:fit-content", "120 120 120")]
    public void In_A_Grid_The_Room_Is_Its_Column(string columns, string style, string expected)
    {
        var page = new LayoutTestPage("200px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:" + columns);
        var item = Styled(grid, style);
        var block = Styled(item, "");
        Fill(block);
        var second = Styled(grid, "height:10px");
        page.Layout();

        Assert.Equal(expected, $"{Rounded(item.Size.Width)} {Rounded(block.Size.Width)} {Rounded(second.Location.X)}");
    }

    /// <summary>
    /// The room for an inline-block is that of the block around the line, and not what is left of the line, here 90px. It goes to the
    /// next line if it is wider.
    /// </summary>
    [Theory]
    [InlineData("width:auto", "0 120")]
    [InlineData("width:fit-content", "0 120")]
    [InlineData("width:max-content", "0 120")]
    [InlineData("width:min-content", "60 60")]
    public void On_A_Line_The_Room_Is_All_Of_It(string style, string expected)
    {
        var page = new LayoutTestPage("150px");
        Styled(page.Block, "display:inline-block;vertical-align:top;width:60px;height:10px");
        var box = Styled(page.Block, "display:inline-block;vertical-align:top;" + style);
        Fill(box);
        page.Layout();

        Assert.Equal(expected, $"{Rounded(box.Location.X)} {Rounded(box.Size.Width)}");
    }

    /// <summary>
    /// A box with a formatting context of its own is beside a float (CSS2.1 §9.5), here of 80px by 20px, and <c>fit-content</c> is the room it
    /// has there. It goes below the float where its content needs more. The numbers are <c>left,top,width</c>.
    /// </summary>
    [Theory]
    [InlineData("300px", "min-width:fit-content", "80,0,220")]
    [InlineData("180px", "min-width:fit-content", "80,0,100")]
    [InlineData("130px", "min-width:fit-content", "0,20,130")]
    [InlineData("300px", "max-width:50px;min-width:fit-content", "80,0,120")]
    [InlineData("180px", "max-width:50px;min-width:fit-content", "80,0,100")]
    [InlineData("130px", "max-width:50px;min-width:fit-content", "0,20,120")]
    [InlineData("180px", "min-width:max-content", "0,20,180")]
    public void Beside_A_Float_The_Room_Is_What_That_Leaves(string room, string style, string expected)
    {
        var page = new LayoutTestPage(room);
        Styled(page.Block, "float:left;width:80px;height:20px");
        var box = Styled(page.Block, "overflow:hidden;" + style);
        Fill(box);
        page.Layout();

        Assert.Equal(expected, $"{Rounded(box.Location.X)},{Rounded(box.Location.Y)},{Rounded(box.Size.Width)}");
    }

    /// <summary>
    /// A box as wide as its content is measured with the width of the box in it. A limit there goes by the content also beside a
    /// <c>width</c>.
    /// </summary>
    [Theory]
    [InlineData("width:max-content", 120, 120)]
    [InlineData("width:min-content", 60, 60)]
    [InlineData("width:fit-content", 120, 100)]
    [InlineData("max-width:min-content", 60, 60)]
    [InlineData("max-width:max-content", 120, 100)]
    [InlineData("min-width:max-content", 120, 120)]
    [InlineData("min-width:max-content;max-width:30px", 120, 120)]
    [InlineData("min-width:fit-content;max-width:30px", 120, 100)]
    [InlineData("min-width:fit-content;max-width:min-content", 120, 100)]
    [InlineData("width:180px;max-width:min-content", 60, 60)]
    [InlineData("width:180px;max-width:max-content", 120, 120)]
    [InlineData("width:180px;max-width:fit-content", 120, 100)]
    [InlineData("width:20px;min-width:min-content", 60, 60)]
    [InlineData("width:20px;min-width:max-content", 120, 120)]
    public void The_Box_Around_It_Is_As_Wide(string style, double in200, double in100)
    {
        foreach (string around in new[] { "float:left", "display:inline-block", "display:table-cell", "position:absolute", "display:inline-flex" })
        {
            foreach (var (room, expected) in new[] { ("200px", in200), ("100px", in100) })
            {
                var page = new LayoutTestPage(room);
                Style(page.Block, "position:relative");
                var parent = around == "display:table-cell"
                    ? Styled(Styled(page.Block, "display:table"), "display:table-row") : page.Block;
                var box = Styled(parent, around);
                Fill(Styled(box, style));
                page.Layout();

                Assert.Equal((around, room, expected), (around, room, Math.Round(box.Size.Width, 1)));
            }
        }
    }

    /// <summary>
    /// An item of a row that cannot flex from its <c>width</c> to what its limits ask for counts as those make it there (CSS Flexbox
    /// §9.9.1). Nothing says yet how much room it has, so <c>fit-content</c> is no maximum, and for a minimum the least width.
    /// </summary>
    [Theory]
    [InlineData("width:20px;min-width:fit-content", 60)]
    [InlineData("width:180px;max-width:fit-content;flex-shrink:0", 120)]
    [InlineData("width:180px;max-width:min-content;min-width:fit-content;flex-shrink:0", 60)]
    [InlineData("width:max-content;flex:0 0 10px", 60)]
    public void A_Row_Counts_An_Item_That_Cannot_Flex_By_Its_Width(string style, double expected)
    {
        foreach (string room in new[] { "200px", "100px" })
        {
            var page = new LayoutTestPage(room);
            var row = Styled(page.Block, "display:inline-flex");
            var item = Styled(row, style);
            Fill(item);
            page.Layout();

            Assert.Equal((room, expected, expected), (room, Math.Round(row.Size.Width, 1), Math.Round(item.Size.Width, 1)));
        }
    }

    /// <summary>
    /// The lines of vertical text go down the page. The keywords of its height go by how long they are, as those of the width do in
    /// horizontal text: 120px here, or 60px. There are 100px of room. A box as high as its content has that height, too.
    /// </summary>
    [Theory]
    [InlineData("min-height:max-content;height:20px", 120)]
    [InlineData("min-height:min-content;height:20px", 60)]
    [InlineData("min-height:fit-content;height:20px", 100)]
    [InlineData("min-height:max-content;max-height:30px", 120)]
    [InlineData("max-height:min-content", 60)]
    [InlineData("max-height:fit-content", 100)]
    [InlineData("height:180px;max-height:min-content", 60)]
    public void The_Height_Of_Vertical_Text_Goes_By_Its_Lines(string style, double expected)
    {
        const string Line = "<div style='display:inline-block;vertical-align:top;width:10px;height:60px'></div>";

        foreach (string boxes in new[]
        {
            "<div style='height:100px'><div style='writing-mode:vertical-rl;*'>",
            "<div style='height:100px'><div style='writing-mode:vertical-rl;float:left;*'>",
            "<div style='height:100px'><div style='writing-mode:vertical-rl;display:inline-block;*'>",
            "<div style='height:100px;writing-mode:vertical-rl'><div style='*'>",
            "<div style='height:100px;writing-mode:vertical-rl'><div style='float:left;*'>",
            "<div style='height:100px;writing-mode:vertical-rl'><div style='display:inline-block;*'>",
            "<div style='height:100px;writing-mode:vertical-rl'><div style='float:left'><div style='*'>",
        })
        {
            var page = new LayoutTestPage("300px");
            string ends = string.Concat(Enumerable.Repeat("</div>", boxes.Split("<div").Length - 1));
            var box = MarkupBoxes.Add(page.Block, boxes.Replace("*", style) + Line + Line + ends).Boxes[0];
            page.Layout();

            Assert.Equal((boxes, expected), (boxes, Math.Round(box.ActualBottom - box.Location.Y, 1)));
        }
    }

    /// <summary>
    /// A keyword that is no size of a box, or one that is not known, is as if it was not there, and does not make the box 0px wide.
    /// </summary>
    [Theory]
    [InlineData("max-width:auto")]
    [InlineData("max-width:fit-content(50px)")]
    [InlineData("min-width:none")]
    public void Any_Other_Keyword_Is_No_Limit(string style)
    {
        AssertInEach(new() { ["a block"] = ["*"] }, style, 200, 100);
        AssertInEach(new() { ["an inline-block"] = ["display:inline-block;*"], ["an item of a row"] = ["display:flex", "*"] }, style, 120, 100);
    }

    private static void AssertInEach(Dictionary<string, string[]> places, string style, double in200, double in100)
    {
        var wrong = new List<string>();

        foreach (var (place, boxes) in places)
        {
            var page = new LayoutTestPage("200px");
            Style(page.Block, "position:relative");
            CssBox inner = page.Block, sized = page.Block;

            foreach (string box in boxes)
            {
                inner = Styled(inner, box.Replace("*", style));

                if (box.Contains('*'))
                    sized = inner;
            }

            Fill(inner);

            foreach (var (room, expected) in new[] { ("200px", in200), ("100px", in100), ("200px", in200) })
            {
                page.Block.Width = room;
                page.Layout();

                if (Math.Round(sized.Size.Width, 1) != expected)
                    wrong.Add($"{place} in {room}: {sized.Size.Width}, not {expected}");
            }
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }

    private static void Fill(CssBox box)
    {
        for (int i = 0; i < 2; i++)
            Styled(box, "display:inline-block;vertical-align:top;width:60px;height:10px");
    }
}
