using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The vertical margins of a box placed on a line whole, an inline-block or an image, are part of the line, and
/// <c>vertical-align</c> aligns the box with them.
/// </summary>
/// <remarks>
/// <para>
/// CSS 2.1 §10.8 and §10.8.1: the line box holds the margin box of an inline-block or a replaced element, and
/// <c>vertical-align</c> aligns that. The border box stood for it: in 16px/20px text a 24px inline-block with
/// <c>margin: 10px</c> made a 24px line with every alignment but <c>baseline</c>, where browsers make it 44px, and
/// with text in it, on the baseline, the margin below it was left out.
/// </para>
/// <para>
/// Each page has a 20px line height, and is laid out twice. <c>5.2px</c> is how far the strut reaches below the baseline,
/// and <c>2px</c> how far it reaches beyond its glyphs on either side. The heights and places are Chrome 159's, but for the
/// pixel or less that its font's ascent and descent are different by.
/// </para>
/// </remarks>
public sealed class InlineBlockMarginLineTests
{
    /// <summary>How tall the line is, and how far down it the box is, with a 24px box with 10px margins.</summary>
    [Theory]
    [InlineData("top", 44, 10)]
    [InlineData("bottom", 44, 10)]
    [InlineData("middle", 44, 10)]
    [InlineData("text-top", 46, 12)]
    [InlineData("text-bottom", 46, 10)]
    [InlineData("6px", 55.2, 10)]
    [InlineData("-6px", 44, 10)]
    public void An_Empty_Box_Is_Aligned_With_Its_Margins(string align, double height, double top) =>
        AssertLine($"x <i style='display:inline-block;width:40px;height:24px;{Margin("10px", "10px")};vertical-align:{align}'></i> y", height, top);

    /// <summary>One with text in it stands on the baseline of that, and the margin below it counts there, too.</summary>
    [Theory]
    [InlineData("inline-block", "baseline")]
    [InlineData("inline-block", "top")]
    [InlineData("inline-block", "middle")]
    [InlineData("inline-flex", "baseline")]
    [InlineData("inline-flex", "bottom")]
    public void A_Box_With_Text_Counts_With_The_Margin_Below_It(string display, string align) =>
        AssertLine($"<i style='display:{display};width:42px;height:24px;{Margin("2px", "20px")};vertical-align:{align}'>01</i>", 46, 2);

    /// <summary>With negative margins the line is as much shorter than the box, which reaches out of it.</summary>
    [Theory]
    [InlineData("top")]
    [InlineData("bottom")]
    [InlineData("middle")]
    public void Negative_Margins_Make_The_Line_Shorter(string align) =>
        AssertLine($"x <i style='display:inline-block;width:40px;height:40px;{Margin("-6px", "-8px")};vertical-align:{align}'></i> y", 26, -6);

    /// <summary>An image is aligned with its margins, which are different here.</summary>
    [Theory]
    [InlineData("baseline", 47.2, 3)]
    [InlineData("top", 42, 3)]
    [InlineData("bottom", 42, 3)]
    [InlineData("middle", 42, 3)]
    [InlineData("text-top", 44, 5)]
    [InlineData("text-bottom", 44, 3)]
    public void An_Image_Is_Aligned_With_Its_Margins(string align, double height, double top) =>
        AssertLine($"x <img src='20x24' style='{Margin("3px", "15px")};vertical-align:{align}'/> y", height, top, "img");

    /// <summary>The next line starts below the margin, and every box is its own margin down its line.</summary>
    [Fact]
    public void Lines_Of_Such_Boxes_Are_Stacked_By_Their_Margins()
    {
        string box = $"<i style='display:inline-block;width:90px;height:24px;{Margin("2px", "20px")}'>t</i>";
        AssertLine(box + box + box, 92, 2, "i", 2, 48);

        string aligned = $"<i style='display:inline-block;width:90px;height:24px;{Margin("5px", "5px")};vertical-align:middle'>t</i>";
        AssertLine(aligned + aligned + aligned, 68, 5, "i", 5, 39);
    }

    /// <summary>The line holds the tallest margin box, and each box aligned <c>top</c> is its own margin down it.</summary>
    [Fact]
    public void Boxes_Aligned_Top_And_Bottom_Are_Aligned_By_Their_Margins() =>
        AssertLine(
            $"<i style='display:inline-block;width:40px;height:24px;{Margin("10px", "10px")};vertical-align:top'></i>"
                + $"<i style='display:inline-block;width:40px;height:60px;{Margin("4px", "4px")};vertical-align:bottom'></i>"
                + $"<i style='display:inline-block;width:40px;height:20px;{Margin("4px", "6px")};vertical-align:bottom'></i>",
            68, 10, "i", 4, 42);

    /// <summary>
    /// The margin below the last box in a block is in the block once, and not below it as well, whatever inline-level
    /// <c>display</c> the box has. One of <c>inline-flex</c>, as a form field is, was taken for a block there.
    /// </summary>
    [Theory]
    [InlineData("inline-block")]
    [InlineData("inline-flex")]
    [InlineData("inline-grid")]
    [InlineData("inline-table")]
    public void The_Margin_Is_Not_Below_The_Block_As_Well(string display)
    {
        var page = new LayoutTestPage("200px");
        var block = MarkupBoxes.Add(page.Block, "<div style='line-height:20px'>x "
            + $"<i style='display:{display};width:40px;height:24px;{Margin("10px", "30px")};vertical-align:top'></i></div>"
            + "<p style='display:block;height:5px'></p>");
        var next = MarkupBoxes.Find(page.Block, "p");

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();
            Assert.Equal((layout, "64 64"), (layout, $"{Rounded(block.Size.Height)} {Rounded(next.Location.Y - block.Location.Y)}"));
        }
    }

    private static string Margin(string top, string bottom) => $"margin-top:{top};margin-bottom:{bottom}";

    private static void AssertLine(string markup, double height, double top, string tag = "i", params double[] nextTops)
    {
        var page = new LayoutTestPage("200px");
        var block = MarkupBoxes.Add(page.Block, $"<div style='line-height:20px'>{markup}</div>");
        string expected = string.Join(' ', nextTops.Prepend(top).Prepend(height).Select(Rounded));

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();

            var tops = MarkupBoxes.FindAll(block, tag).Select(box => box.Bounds.Y - block.ClientTop);
            Assert.Equal((layout, expected), (layout, string.Join(' ', tops.Prepend(block.Size.Height).Select(value => Rounded(value)))));
        }
    }
}
