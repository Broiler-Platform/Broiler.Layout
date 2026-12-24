using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Sizing 3 §5.1: a width can go by the content of the box. <c>max-content</c> is as wide as it is if nothing wraps,
/// <c>min-content</c> as wide as its widest part, and <c>fit-content</c> the first, or as wide as there is room, but no narrower
/// than the second. These are the places that <see cref="WidthLimitsByContentTests"/> leaves out: tables, the items of a row, and lines.
/// </summary>
/// <remarks>
/// <para>
/// A table took <c>max-content</c> and <c>min-content</c> for <c>auto</c>. An item of a row with <c>flex-basis: max-content</c> was as
/// narrow as its content can be, and one with <c>width: fit-content</c> ran out of the row.
/// </para>
/// <para>
/// The content here is two boxes on a line that are 60px wide each, so it is 120px wide, or 60px. There are 200px of room for the box,
/// then 100px, and then 200px again. The widths are Chromium 159's.
/// </para>
/// </remarks>
public sealed class WidthKeywordTests
{
    /// <summary>The styles of boxes in one another, down to the one with the content. The box with the width is the one with a star.</summary>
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
    [InlineData("width:min-content;padding:0 10px", 80, 80)]
    public void A_Table_Is_As_Wide_As_Its_Width_Says(string style, double in200, double in100) =>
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
    [InlineData("flex-shrink:0;flex-basis:max-content", 120, 120)]
    [InlineData("flex-shrink:0;flex-basis:min-content", 60, 60)]
    [InlineData("flex-shrink:0;flex-basis:fit-content", 120, 100)]
    [InlineData("flex-shrink:0;flex-basis:fit-content;margin:0 0 0 10px", 120, 90)]
    [InlineData("flex-shrink:0;flex-basis:max-content;padding:0 10px", 140, 140)]
    [InlineData("flex-shrink:0;flex-basis:max-content;width:20px", 120, 120)]
    [InlineData("flex-shrink:0;width:fit-content", 120, 100)]
    [InlineData("flex-shrink:0;width:fit-content;margin:0 0 0 10px", 120, 90)]
    [InlineData("flex-grow:1;flex-basis:max-content", 200, 100)]
    public void An_Item_Of_A_Row_Flexes_From_It(string style, double in200, double in100) =>
        AssertInEach(new() { ["a row"] = ["display:flex", "*"] }, style, in200, in100);

    /// <summary>
    /// Both limits of an item of a grid hold it where one of them is a percentage of its column, too: a minimum of 30px wins over a
    /// maximum of 20px. The box in it was held to the maximum all the same. In vertical text, that goes for its height. The numbers are
    /// the width of the item and of the box, or the height of both, in an area of 60px by 60px.
    /// </summary>
    [Theory]
    [InlineData("", "min-width:50%;max-width:20px", "30 30")]
    [InlineData("", "min-width:40px;max-width:50%", "40 40")]
    [InlineData("writing-mode:vertical-rl;", "min-height:50%;max-height:20px", "30 30")]
    public void Both_Limits_Hold_An_Item_In_Its_Area(string mode, string style, string expected)
    {
        var page = new LayoutTestPage("200px");
        var grid = Styled(page.Block, mode + "display:grid;grid-template-columns:60px;grid-template-rows:60px");
        var item = Styled(grid, mode + style);
        var box = Styled(item, mode);
        page.Layout();

        Assert.Equal(expected, mode == ""
            ? $"{Rounded(item.Size.Width)} {Rounded(box.Size.Width)}"
            : $"{Rounded(item.Size.Height)} {Rounded(box.Size.Height)}");
    }

    /// <summary>
    /// The room for an inline-block is that of the block around the line, and not what is left of the line, here 90px. It goes to the
    /// next line if it is wider.
    /// </summary>
    [Theory]
    [InlineData("width:auto", "0 120")]
    [InlineData("width:fit-content", "0 120")]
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
    /// A keyword that is no size of a box, or one that is not known, is as if it was not there, and does not make the box 0px wide.
    /// </summary>
    [Theory]
    [InlineData("max-width:auto")]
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
