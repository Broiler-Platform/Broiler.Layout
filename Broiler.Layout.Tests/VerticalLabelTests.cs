using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.BoxNotation;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A label with vertical text makes a box around it that goes by its content, a flex row for one, as wide as its lines are side by
/// side, and those are as long as what the label is in lets them be (CSS Writing Modes 4 §7.3).
/// </summary>
/// <remarks>
/// <para>
/// It was as wide as its text is long: in a flex row, "Label" took 40px, and not the 16px of its one line. And in a box with a
/// height, its lines were as long as that box is wide.
/// </para>
/// <para>
/// All sizes and places are those of Chromium 159, with a font like that of the test page, after one layout of the page and after
/// two. The boxes, and what comes of them, are given as <see cref="BoxNotation"/> has it.
/// </para>
/// <para>
/// Serialized, because the cost test takes <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(VerticalLabelTests))]
[CollectionDefinition(nameof(VerticalLabelTests), DisableParallelization = true)]
public sealed class VerticalLabelTests
{
    private const string Row = "display:flex;width:300px;";
    private const string Column = "display:flex;flex-direction:column;";
    private const string Grid = "display:grid;grid-template-columns:auto 1fr;width:300px;";

    /// <summary>What rows can be in. They are 300px wide, and as high as what is in them.</summary>
    private static readonly string[] AroundRows = ["", "display:flex", Column, "display:grid", "float:left", "float:left > display:flex"];

    /// <summary>A row makes a label as wide as its lines, and the rest is for what is beside it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical; > 'Label' | flex:1", "300x40 | 0,0 16x40 | 16,0 284x40")]
    [InlineData("vertical; > 'Label' | 9x90 | vertical; > 'x'", "300x90 | 0,0 16x90 | 16,0 9x90 | 25,0 16x90")]
    [InlineData("vertical;padding:3px 5px;border:1px solid;margin:2px 4px > 'Label' | flex:1", "300x52 | 4,2 28x48 | 36,0 264x52")]
    [InlineData("vertical;height:40px > 'some words' | flex:1", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("vertical;height:50px;padding:5px;box-sizing:border-box > 'some words' | flex:1", "300x50 | 0,0 42x50 | 42,0 258x50")]
    [InlineData("vertical;max-height:40px > 'some words' | flex:1", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("vertical;height:40px;white-space:nowrap > 'some words' | flex:1", "300x40 | 0,0 16x40 | 16,0 284x40")]
    [InlineData("vertical;height:max-content > 'some words' | flex:1", "300x80 | 0,0 16x80 | 16,0 284x80")]
    [InlineData("vertical;height:min-content > 'some words' | flex:1", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("vertical;align-self:center > 'Label' | 9x90", "300x90 | 0,25 16x40 | 16,0 9x90")]
    [InlineData("vertical;margin:auto > 'Label' | 9x90", "300x90 | 137.5,25 16x40 | 291,0 9x90")]
    // Its own box can be another.
    [InlineData("vertical; > vertical;20x30 + vertical;10x40 | flex:1", "300x40 | 0,0 30x40 | 10,0 20x30 | 0,0 10x40 | 30,0 270x40")]
    [InlineData("vertical; > vertical; > 'ab' + vertical;padding:2px > 'cd' | flex:1", "300x20 | 0,0 36x20 | 20,0 16x20 | 0,0 20x20 | 36,0 264x20")]
    [InlineData("vertical;display:flex > vertical; > 'ab' + vertical;padding:2px > 'cd' | flex:1", "300x36 | 0,0 20x36 | 0,0 20x16 | 0,16 20x20 | 20,0 280x36")]
    [InlineData("vertical;display:flex;flex-direction:column > vertical; > 'ab' + vertical;padding:2px > 'cd' | flex:1", "300x20 | 0,0 36x20 | 20,0 16x20 | 0,0 20x20 | 36,0 264x20")]
    [InlineData("vertical;display:grid;grid-template-columns:auto auto > vertical; > 'ab' + vertical;padding:2px > 'cd' | flex:1", "300x36 | 0,0 20x36 | 0,0 20x16 | 0,16 20x20 | 20,0 280x36")]
    [InlineData("vertical;display:table > vertical;display:table-cell > 'ab cd' | flex:1", "300x40 | 0,0 16x40 | 0,0 16x40 | 16,0 284x40")]
    [InlineData("vertical;display:table;max-width:9px > vertical;display:table-cell > 'ab cd' | flex:1", "300x40 | 0,0 16x40 | 0,0 16x40 | 16,0 284x40")]
    // It has a width of its own, or one by its limits.
    [InlineData("vertical;width:50px > 'Label' | flex:1", "300x40 | 0,0 50x40 | 50,0 250x40")]
    [InlineData("vertical;width:10% > 'Label' | flex:1", "300x40 | 0,0 30x40 | 30,0 270x40")]
    [InlineData("vertical;width:max-content > 'Label' | flex:1", "300x40 | 0,0 16x40 | 16,0 284x40")]
    [InlineData("vertical;min-width:20px > 'Label' | flex:1", "300x40 | 0,0 20x40 | 20,0 280x40")]
    [InlineData("vertical;max-width:10px > 'Label' | flex:1", "300x40 | 0,0 10x40 | 10,0 290x40")]
    [InlineData("vertical;width:50px;max-width:max-content > 'Label' | flex:1", "300x40 | 0,0 16x40 | 16,0 284x40")]
    [InlineData("vertical;width:9px;min-width:max-content > 'Label' | flex:1", "300x40 | 0,0 16x40 | 16,0 284x40")]
    [InlineData("vertical;width:9px;min-width:min-content;height:40px > 'some words' | flex:1", "300x40 | 0,0 32x40 | 32,0 268x40")]
    public void A_Row_Makes_It_As_Wide_As_Its_Lines(string items, string boxes)
    {
        foreach (string around in AroundRows)
        {
            AssertBoxes(boxes, around, Row, items);
            AssertBoxes(boxes, around, Row + "flex-wrap:wrap", items);
        }

        AssertBoxes(boxes, "", "display:inline-flex;width:300px", items);
    }

    /// <summary>
    /// A column lays such a row out twice, and what is in a grid only the second time. The grid is laid out whole to be measured.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical;display:grid > vertical; > 'Label' | 9x9", "300x40 | 0,0 16x40 | 0,0 16x40 | 16,0 9x9")]
    [InlineData("vertical;display:grid;align-items:center > vertical; > 'Label' | 9x9", "300x40 | 0,0 16x40 | 0,0 16x40 | 16,0 9x9")]
    public void In_A_Column_As_Well(string items, string boxes) => AssertBoxes(boxes, Column + "width:300px", "display:flex", items);

    /// <summary>It grows and shrinks from that width, and no further than its lines let it, unless it scrolls.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical;flex:1 1 auto > 'Label' | flex:1 1 auto > 34x9", "300x40 | 0,0 141x40 | 141,0 159x40 | 141,0 34x9")]
    [InlineData("vertical;flex:1 > 'Label' | flex:1", "300x40 | 0,0 150x40 | 150,0 150x40")]
    [InlineData("vertical;flex:0 0 40px > 'Label' | flex:1", "300x40 | 0,0 40x40 | 40,0 260x40")]
    [InlineData("vertical; > 'Label' | 400x9", "300x40 | 0,0 16x40 | 16,0 284x9")]
    [InlineData("vertical;width:50px > 'Label' | 400x9", "300x40 | 0,0 33.3x40 | 33.3,0 266.7x9")]
    [InlineData("vertical;width:50px;overflow:hidden > 'Label' | 450x9", "300x40 | 0,0 30x40 | 30,0 270x9")]
    [InlineData("vertical;width:50px;min-width:0 > 'Label' | 450x9", "300x40 | 0,0 30x40 | 30,0 270x9")]
    [InlineData("vertical;flex:1 1 0;max-width:max-content > 'Label' | flex:1", "300x40 | 0,0 16x40 | 16,0 284x40")]
    [InlineData("vertical;flex:1 1 0;min-width:max-content > 'Label' | flex:99", "300x40 | 0,0 16x40 | 16,0 284x40")]
    // The one line of a flex container is as wide as that, and the row of a grid, and they keep the width that is given.
    [InlineData("vertical;width:50px;display:grid > vertical; > 'Label' | 400x9", "300x40 | 0,0 50x40 | 0,0 50x40 | 50,0 250x9")]
    [InlineData("vertical;width:50px;display:flex > vertical; > 'Label' | 400x9", "300x40 | 0,0 50x40 | 0,0 50x40 | 50,0 250x9")]
    [InlineData("vertical;width:50px;display:flex;align-items:center > vertical; > 'Label' | 400x9", "300x40 | 0,0 50x40 | 17,0 16x40 | 50,0 250x9")]
    [InlineData("vertical;width:50px;display:flex;flex-wrap:wrap > vertical; > 'Label' | 400x9", "300x40 | 0,0 33.3x40 | 0,0 33.3x40 | 33.3,0 266.7x9")]
    [InlineData("vertical;width:50px;display:flex;flex-direction:column > vertical; > 'Label' | 400x9", "300x40 | 0,0 33.3x40 | 17.3,0 16x40 | 33.3,0 266.7x9")]
    // Percentages in it are of the size that it gets.
    [InlineData("vertical;flex:0 0 30px;min-width:max-content > vertical;width:150% > 'Label' | flex:1", "300x40 | 0,0 30x40 | -15,0 45x40 | 30,0 270x40")]
    [InlineData("vertical;flex:0 0 90px;max-width:max-content > vertical;width:50% > 'Label' | flex:1", "300x40 | 0,0 16x40 | 8,0 8x40 | 16,0 284x40")]
    public void It_Flexes_From_That_Width(string items, string boxes) => AssertBoxes(boxes, "", Row, items);

    /// <summary>
    /// In a row with a height, its lines are no longer than that lets them be, but for a word that is, and it is wider for more of
    /// them. They were as long as the row is wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:40px", "vertical; > 'some words' | flex:1", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("height:40px", "vertical;padding:4px 0 > 'ab c de' | flex:1", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("height:40px", "vertical;margin:4px 0 > 'ab c de' | flex:1", "300x40 | 0,4 32x32 | 32,0 268x40")]
    [InlineData("height:30px", "vertical; > 'some words' | flex:1", "300x30 | 0,0 32x30 | 32,0 268x30")]
    [InlineData("height:100px", "vertical;align-self:center > 'Label' | flex:1", "300x100 | 0,30 16x40 | 16,0 284x100")]
    [InlineData("height:100px", "vertical;align-self:flex-end > 'Label' | flex:1", "300x100 | 0,60 16x40 | 16,0 284x100")]
    [InlineData("height:100px", "vertical;margin:auto 0 > 'Label' | flex:1", "300x100 | 0,30 16x40 | 16,0 284x100")]
    [InlineData("height:40px", "vertical;align-self:center > 'some words' | flex:1", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("height:100px", "vertical;height:50% > 'some words' | flex:1", "300x100 | 0,0 32x50 | 32,0 268x100")]
    [InlineData("height:100px", "vertical;height:50%;align-self:center > 'some words' | flex:1", "300x100 | 0,25 32x50 | 32,0 268x100")]
    [InlineData("height:100px", "vertical;max-height:50% > 'some words' | flex:1", "300x100 | 0,0 32x50 | 32,0 268x100")]
    [InlineData("max-height:40px", "vertical; > 'some words' | flex:1", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("min-height:100px", "vertical; > 'some words' | flex:1", "300x100 | 0,0 16x100 | 16,0 284x100")]
    [InlineData("height:200px", "vertical;width:20% > 'Label' | 2000x9", "300x200 | 0,0 16x200 | 16,0 284x9")]
    // It fills the row, with what is in it.
    [InlineData("height:60px", "vertical;display:flex;justify-content:center > vertical; > 'Label' | flex:1", "300x60 | 0,0 16x60 | 0,10 16x40 | 16,0 284x60")]
    [InlineData("height:60px", "vertical;display:flex;align-items:center;width:40px > vertical; > 'Label' | flex:1", "300x60 | 0,0 40x60 | 12,0 16x40 | 40,0 260x60")]
    public void Its_Lines_Are_As_Long_As_A_Row_Lets_Them_Be(string style, string items, string boxes) =>
        AssertBoxes(boxes, "", Row + style, items);

    /// <summary>The same in a row that gets its height from what it is in.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex;height:40px")]
    [InlineData(Column + "height:40px > flex:1;min-height:0;display:flex")]
    [InlineData("height:80px > height:50%;display:flex")]
    [InlineData("position:relative;height:40px > position:absolute;top:0;bottom:0;display:flex")]
    public void Nor_Longer_Than_What_The_Row_Is_In(string around) =>
        AssertBoxes("300x40 | 0,0 32x40 | 32,0 268x40", around, Row, "vertical; > 'some words' | flex:1");

    /// <summary>
    /// Rows in each other have the height of the outermost, and what is in the innermost is measured with it, an image by a
    /// percentage of it, too. The rows between had none, and were as wide as a label with one line, which ran over what is beside them.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex > display:flex > vertical; > 'some words' | 9x9", "300x40 | 0,0 32x40 | 0,0 32x40 | 0,0 32x40 | 32,0 9x9")]
    [InlineData("display:flex > display:flex;margin:4px 0 > vertical; > 'ab c de' | 9x9", "300x40 | 0,0 32x40 | 0,4 32x32 | 0,4 32x32 | 32,0 9x9")]
    [InlineData("display:flex > display:inline-block > vertical; > 'some words' | 9x9", "300x40 | 0,0 32x40 | 0,0 32x40 | 0,0 32x40 | 32,0 9x9")]
    [InlineData("display:flex > display:flex > canvas;height:100% | 9x9", "300x40 | 0,0 80x40 | 0,0 80x40 | 0,0 80x40 | 80,0 9x9")]
    public void In_Rows_In_Each_Other(string items, string boxes)
    {
        AssertBoxes(boxes, "", Row + "height:40px", items);
        AssertBoxes(boxes, "display:flex;height:40px > display:flex", Row, items);
    }

    /// <summary>
    /// A row can get its height only after what is in it has been measured without one. It is measured again for that, and is wider
    /// then, or shorter.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex", "9x90 | display:flex;align-items:flex-end > vertical;max-height:50% > 'some words'", "800x90 | 0,0 9x90 | 9,0 16x90 | 9,45 32x45")]
    [InlineData("display:inline-flex;height:40px", "display:flex > vertical; > 'longer ab cde'", "48x40 | 0,0 48x40 | 0,0 48x40")]
    public void It_Is_Measured_Again_For_Another_Height(string style, string items, string boxes) => AssertBoxes(boxes, "", style, items);

    /// <summary>Whatever goes by its content is as wide as it, or as the widest of several.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical; > 'Label'", "16x40 | 0,0 16x40")]
    [InlineData("vertical;height:40px > 'some words'", "32x40 | 0,0 32x40")]
    [InlineData("vertical;width:50px;height:20px", "50x20 | 0,0 50x20")]
    [InlineData("vertical;width:5px;padding:0 4px;box-sizing:border-box > 'Label'", "8x40 | 0,0 8x40")]
    [InlineData("vertical;display:table;width:9px > vertical;display:table-cell > 'Label'", "16x40 | 0,0 16x40 | 0,0 16x40")]
    [InlineData("vertical;margin:0 3px;padding:5px;border:1px solid > 'Label'", "34x52 | 3,0 28x52")]
    [InlineData("vertical; > 'Label' | vertical;height:40px > 'some words' | 9x9", "32x89 | 0,0 16x40 | 0,40 32x40 | 0,80 9x9")]
    [InlineData("vertical;display:flex > vertical; > 'ab' + vertical;padding:2px > 'cd'", "20x36 | 0,0 20x36 | 0,0 20x16 | 0,16 20x20")]
    [InlineData("vertical;width:50px;max-width:max-content > 'Label'", "16x40 | 0,0 16x40")]
    [InlineData("vertical;width:9px;min-width:max-content > 'Label'", "16x40 | 0,0 16x40")]
    [InlineData("vertical;width:50px;max-width:20px > 'Label'", "20x40 | 0,0 20x40")]
    [InlineData("display:flex > vertical; > 'Label' + 9x9", "25x40 | 0,0 25x40 | 0,0 16x40 | 16,0 9x9")]
    [InlineData("vertical;height:100px > vertical;padding:10% > 'some words'", "36x100 | 0,0 36x100 | 0,0 36x100")]
    public void A_Box_Around_It_Is_As_Wide(string items, string boxes)
    {
        foreach (string style in new[] { "float:left", "float:right", "display:inline-block", "width:max-content", "width:min-content", "width:fit-content" })
            AssertBoxes(boxes, "width:300px", style, items);

        AssertBoxes(boxes, "position:relative;width:300px;height:200px", "position:absolute;left:0;top:0", items);
        AssertBoxes(boxes, "display:flex;width:300px;align-items:flex-start", "", items);
        AssertBoxes(boxes, Column + "width:300px;align-items:flex-start", "", items);
        AssertBoxes(boxes, "display:grid;width:300px;justify-items:start", "", items);
    }

    /// <summary>So it is around one on a line, whatever box that is, with what is beside it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical;display:inline-block;vertical-align:top > 'Label' | 'ab'", "32x40 | 0,0 16x40")]
    [InlineData("vertical;display:inline-table;vertical-align:top > vertical;display:table-cell > 'Label'", "16x40 | 0,0 16x40 | 0,0 16x40")]
    [InlineData("vertical;display:inline-flex;vertical-align:top > vertical; > 'ab' + vertical;padding:2px > 'cd'", "20x36 | 0,0 20x36 | 0,0 20x16 | 0,16 20x20")]
    [InlineData("vertical;display:inline-grid;vertical-align:top;grid-template-columns:auto auto > vertical; > 'ab' + vertical;padding:2px > 'cd'", "20x36 | 0,0 20x36 | 0,0 20x16 | 0,16 20x20")]
    public void And_Around_One_On_A_Line(string items, string boxes) => AssertBoxes(boxes, "width:300px", "float:left", items);

    /// <summary>Its margins above and below collapse with those of the boxes around it, which are not moved while it is measured.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:block > vertical;margin:5px 0 > 'Label' | 9x9", "16x59 | 0,5 16x40 | 0,5 16x40 | 0,50 9x9")]
    [InlineData("9x9;margin-bottom:3px | display:block > vertical;margin:5px 0 > 'Label' | 9x9", "16x68 | 0,0 9x9 | 0,14 16x40 | 0,14 16x40 | 0,59 9x9")]
    public void Its_Margins_Collapse_As_They_Do_For_Any_Block(string items, string boxes) => AssertBoxes(boxes, "width:300px", "float:left", items);

    /// <summary>A cell is as wide as the label in it, and the other columns have the rest.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:table;width:300px", "display:table-cell > vertical; > 'Label' | display:table-cell;width:100%", "300x40 | 0,0 16x40 | 0,0 16x40 | 16,0 284x40")]
    [InlineData("display:table", "display:table-cell;padding:0 5px > vertical; > 'Label' | display:table-cell > 9x40", "35x40 | 0,0 26x40 | 5,0 16x40 | 26,0 9x40 | 26,0 9x40")]
    public void So_Is_A_Cell(string style, string items, string boxes) => AssertBoxes(boxes, "", style, items);

    /// <summary>
    /// A column of a grid is as wide, too. The lines are as long as the rows are high, if those have a length for that, and else as
    /// long as they need to be.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "vertical; > 'Label' | ", "300x40 | 0,0 16x40 | 16,0 284x40")]
    [InlineData("", "vertical;justify-self:center > 'Label' |  | 40x9", "300x49 | 12,0 16x40 | 40,0 260x40 | 0,40 40x9")]
    [InlineData("grid-template-rows:40px", "vertical; > 'some words' | ", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("grid-template-rows:40px", "vertical;align-self:start;height:20px > 'Label' | ", "300x40 | 0,0 16x20 | 16,0 284x40")]
    [InlineData("grid-auto-rows:40px", "vertical;padding:0 3px > 'some words' | ", "300x40 | 0,0 38x40 | 38,0 262x40")]
    [InlineData("grid-template-rows:minmax(10px,40px)", "vertical; > 'some words' | ", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("grid-template-rows:20px 20px;row-gap:8px", "vertical;grid-row:1/3 > 'or not to' | ", "300x48 | 0,0 32x48 | 32,0 268x20")]
    [InlineData("grid-template-rows:40px;grid-auto-rows:9px", "vertical;grid-row:1;grid-column:1 > 'ab c de' | 9x9;grid-row:-3/-2;grid-column:2", "300x49 | 0,9 32x40 | 32,0 9x9")]
    [InlineData("height:80px;grid-template-rows:50% 50%", "vertical; > 'some words' | ", "300x80 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("height:40px", "vertical; > 'some words' | ", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("grid-template-rows:40px", "vertical;height:100% > 'some words' | ", "300x40 | 0,0 32x40 | 32,0 268x40")]
    [InlineData("", "vertical;margin:0 auto > 'Label' | ", "300x40 | 0,0 16x40 | 16,0 284x40")]
    [InlineData("", "vertical;height:100% > 'some words' | ", "300x80 | 0,0 16x80 | 16,0 284x80")]
    public void A_Grid_Has_Its_Columns_By_It(string style, string items, string boxes) => AssertBoxes(boxes, "", Grid + style, items);

    /// <summary>In a grid that a row stretches as well, where the height is that of the row.</summary>
    [Fact(Timeout = 600000)]
    public void So_Has_A_Grid_That_A_Row_Stretches() =>
        AssertBoxes("41x40 | 0,0 32x40 | 32,0 9x9", "display:flex;height:40px", "display:grid;grid-template-columns:auto auto", "vertical; > 'some words' | 9x9");

    /// <summary>
    /// The view is 768px high, which its lines are no longer than in a box without a height. In a grid without one they can be.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:300px", "300x768 | 0,0 32x768")]
    [InlineData(Row, "300x768 | 0,0 32x768")]
    [InlineData(Grid, "300x952 | 0,0 16x952")]
    public void Text_Longer_Than_The_View(string style, string boxes) =>
        AssertBoxes(boxes, "", style, $"vertical; > '{string.Join(' ', Enumerable.Repeat("words", 20))}'");

    /// <summary>A block has its lines as long as it is high. They were as long as it is wide.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:40px", "vertical; > 'some words'", "300x40 | 0,0 32x40")]
    [InlineData("height:60px", "vertical;margin:5px 0;padding:5px 0 > 'some words'", "300x60 | 0,0 32x50")]
    [InlineData("height:80px", "vertical;height:50% > 'some words'", "300x80 | 0,0 32x40")]
    [InlineData("height:80px", "vertical;max-height:50% > 'some words'", "300x80 | 0,0 32x40")]
    [InlineData("height:100px", "vertical; > 'Label'", "300x100 | 0,0 16x40")]
    [InlineData("height:100px", "vertical;min-height:50% > 'Label'", "300x100 | 0,0 16x50")]
    [InlineData("height:40px", "vertical;height:fit-content > 'some words'", "300x40 | 0,0 32x40")]
    [InlineData("height:40px", "vertical;height:fit-content;margin:4px 0 > 'ab c de'", "300x40 | 0,0 32x32")]
    [InlineData("", "vertical;height:50% > 'Label'", "300x384 | 0,0 16x384")]
    [InlineData("max-height:40px", "vertical; > 'some words'", "300x40 | 0,0 32x40")]
    [InlineData("height:40px", "vertical;display:inline-block > 'some words'", "300x40 | 0,0 32x40")]
    [InlineData("height:80px", "vertical;display:inline-block;height:50% > 'some words'", "300x80 | 0,0 32x40")]
    [InlineData("height:80px", "vertical;display:table;height:50% > vertical;display:table-cell > 'some words'", "300x80 | 0,0 32x40 | 0,0 32x40")]
    [InlineData("height:40px", "vertical;display:table;margin:4px 0 > vertical;display:table-cell > 'ab c de'", "300x40 | 0,0 32x32 | 0,0 32x32")]
    [InlineData("height:40px", "vertical;display:table > vertical;display:table-cell > 'some words'", "300x40 | 0,0 32x40 | 0,0 32x40")]
    public void In_A_Block_With_A_Height(string style, string items, string boxes) => AssertBoxes(boxes, "", "width:300px;" + style, items);

    /// <summary>A float with vertical text goes where there is room for its lines side by side, not for one of them.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical;float:left > 'Label' | vertical;float:left > 'some words'", "100x60 | 0,0 16x40 | 16,0 32x60")]
    [InlineData("vertical;float:right > 'Label' | vertical;float:right > 'some words'", "100x60 | 84,0 16x40 | 52,0 32x60")]
    [InlineData("80x20;float:left | vertical;float:left > 'Label'", "100x60 | 0,0 80x20 | 80,0 16x40")]
    [InlineData("80x20;float:left | vertical;float:right;margin:2px > 'Label'", "100x60 | 0,0 80x20 | 82,2 16x40")]
    [InlineData("90x20;float:left | vertical;float:left > 'Label'", "100x60 | 0,0 90x20 | 0,20 16x40")]
    [InlineData("vertical;float:left;height:40px > 'some words' | vertical;float:right;width:30px > 'Label' | 30x9;float:left", "100x60 | 0,0 32x40 | 70,0 30x40 | 32,0 30x9")]
    [InlineData("vertical;float:left;position:relative;left:3px;top:2px > 'Label' + vertical;5x4;position:absolute;left:1px;bottom:0 | 9x9;float:left", "100x60 | 3,2 16x40 | 4,38 5x4 | 16,0 9x9")]
    [InlineData("vertical;float:left;margin:10px 0 > 'or not to'", "100x60 | 0,10 48x40")]
    public void A_Float_With_Vertical_Text_Is_Placed_By_Its_Width(string items, string boxes) => AssertBoxes(boxes, "", "width:100px;height:60px", items);

    /// <summary>Its lines are not held to the width of the box that it is in, either.</summary>
    [Fact(Timeout = 600000)]
    public void The_Lines_Of_A_Float_Can_Be_Longer_Than_Its_Block_Is_Wide() =>
        AssertBoxes("100x0 | 0,0 16x144", "", "width:100px", "vertical;float:left > 'some words to read'");

    /// <summary>An aspect ratio makes its width of how long its lines are, and is no reason for it to be narrower than they need.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical;aspect-ratio:1 > 'Label' | flex:1", "300x40 | 0,0 40x40 | 40,0 260x40")]
    [InlineData("vertical;aspect-ratio:2 > 'Label' | flex:1", "300x40 | 0,0 80x40 | 80,0 220x40")]
    [InlineData("vertical;aspect-ratio:1/9 > 'Label' | flex:1", "300x144 | 0,0 16x144 | 16,0 284x144")]
    [InlineData("vertical;aspect-ratio:1/2;height:20px > 'to be or' | flex:1", "300x20 | 0,0 48x20 | 48,0 252x20")]
    [InlineData("vertical;aspect-ratio:1/2;height:80px;max-height:20px > 'to be or' | flex:1", "300x20 | 0,0 10x20 | 10,0 290x20")]
    [InlineData("vertical;aspect-ratio:1/2;height:20px;width:max-content > 'to be or' | flex:1", "300x20 | 0,0 10x20 | 10,0 290x20")]
    [InlineData("vertical;aspect-ratio:2;height:20px;max-width:max-content > 'to' | flex:1", "300x20 | 0,0 40x20 | 40,0 260x20")]
    [InlineData("vertical;aspect-ratio:1/2;height:20px;overflow:hidden > 'to be or' | flex:1", "300x20 | 0,0 10x20 | 10,0 290x20")]
    [InlineData("vertical;aspect-ratio:1/2;height:20px;width:5px;min-width:max-content > 'to be or' | flex:1", "300x20 | 0,0 10x20 | 10,0 290x20")]
    [InlineData("vertical;aspect-ratio:1/2;height:20px;width:50px;max-width:max-content > 'to be or' | flex:1", "300x20 | 0,0 10x20 | 10,0 290x20")]
    [InlineData("vertical;aspect-ratio:1;width:80px;padding:2px 9px > 'Label' | flex:1;min-width:260px", "300x84 | 0,0 98x84 | 98,0 260x84")]
    [InlineData("vertical;aspect-ratio:1;width:80px > 'Label' | flex:1;min-width:260px", "300x80 | 0,0 80x80 | 80,0 260x80")]
    [InlineData("vertical;aspect-ratio:1/2;width:80px;height:20px > 'Label' | flex:1;min-width:260px", "300x20 | 0,0 40x20 | 40,0 260x20")]
    public void An_Aspect_Ratio_Makes_Its_Width_Of_Its_Height(string items, string boxes)
    {
        AssertBoxes(boxes, "", Row, items);
        AssertBoxes(boxes, "width:300px", Row + "align-items:flex-start", items.Replace("flex:1", "flex:1;align-self:stretch"));
    }

    /// <summary>
    /// A percentage in a margin or a padding within it is one of how long its lines are. While they are measured, it is none, and that
    /// of the padding was one of what the box had been the last time.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Row, "vertical;height:100px > vertical;padding:10% > 'some words' | flex:1", "300x100 | 0,0 36x100 | 0,0 36x100 | 36,0 264x100")]
    [InlineData(Row, "vertical;height:100px > vertical;margin:10% > 'some words' | flex:1", "300x100 | 0,0 36x100 | 10,10 16x80 | 36,0 264x100")]
    [InlineData(Row + "height:100px", "vertical; > vertical;padding:10% > 'some words' | flex:1", "300x100 | 0,0 36x100 | 0,0 36x100 | 36,0 264x100")]
    [InlineData(Row, "vertical; > vertical;padding:10% > 'some words' | flex:1", "300x80 | 0,0 48x80 | 0,0 48x80 | 48,0 252x80")]
    [InlineData(Row, "vertical;padding:10% > 'Label' | flex:1", "300x100 | 0,0 76x100 | 76,0 224x100")]
    [InlineData("width:300px", "vertical;padding:10% > 'Label'", "300x100 | 0,0 76x100")]
    [InlineData("width:300px", "vertical;height:100px > vertical;padding:10% > 'some words'", "300x100 | 0,0 36x100 | 0,0 36x100")]
    public void Percentages_In_It_Refer_To_Its_Lines(string style, string items, string boxes) => AssertBoxes(boxes, "", style, items);

    /// <summary>What is positioned in it, or by it, and what is around it, is where it belongs after the label is measured.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("position:relative", "vertical; > 'Label' + vertical;5x4;position:absolute;right:1px;bottom:2px | 9x90", "300x90 | 0,0 16x90 | 294,84 5x4 | 16,0 9x90")]
    [InlineData("", "vertical;position:relative > 'Label' + vertical;5x4;position:absolute;right:1px;bottom:2px | 9x90", "300x90 | 0,0 16x90 | 10,84 5x4 | 16,0 9x90")]
    [InlineData("", "vertical;position:relative;left:3px;top:2px > vertical;5x4 | 9x90", "300x90 | 3,2 5x90 | 3,2 5x4 | 5,0 9x90")]
    [InlineData("", "vertical;margin:0 auto > vertical;5x4;margin:0 auto | 9x90", "300x90 | 143,0 5x90 | 143,0 5x4 | 291,0 9x90")]
    public void What_Is_In_It_Stays_In_Place(string style, string items, string boxes) => AssertBoxes(boxes, "", Row + style, items);

    /// <summary>What measures it once the page is laid out gets the width that its lines have there, and lays nothing out for that.</summary>
    [Fact(Timeout = 600000)]
    public void A_Measurement_After_The_Layout_Lays_Nothing_Out()
    {
        var page = new LayoutTestPage("800px");
        var block = Styled(page.Block, "height:40px");
        AddItems(block, "9x9 | vertical;margin:0 auto > 'to be or not'");
        page.Layout();
        Assert.Equal("800x40 | 0,0 9x9 | 376,9 48x40", Describe(block));

        double width = 0;
        long boxes = BoxesLaidOut(() => block.GetMinMaxWidth(out _, out width));

        Assert.Equal((48.0, 0), (width, boxes));
    }

    /// <summary>What a grid had found for it does not count any more once it is in another box.</summary>
    [Fact(Timeout = 600000)]
    public void It_Can_Be_In_A_Grid_No_More()
    {
        var page = new LayoutTestPage("800px");
        var block = Styled(page.Block, Grid + "grid-template-rows:40px");
        AddItems(block, "vertical; > 'some words' | ");
        page.Layout();
        Assert.Equal("300x40 | 0,0 32x40 | 32,0 268x40", Describe(block));

        block.Display = "block";
        page.Layout();

        Assert.Equal("300x80 | 0,0 16x80 | 0,80 300x0", Describe(block));
    }

    /// <summary>
    /// No page ends in its lines, which lie across the page while they are laid out: one that would, by that, made it wider. And a float
    /// is moved to its place then, and not laid out there again, which had it moved again, and so on.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex", "vertical; > 'Label' | 9x9", "25x40 | 0,0 16x40 | 16,0 9x9")]
    [InlineData("width:120px;height:60px", "80x60;float:left | vertical;float:left;height:60px > 'some words'", "120x60 | 0,0 80x60 | 80,0 32x60")]
    public void At_The_End_Of_A_Page(string style, string items, string boxes)
    {
        // The pages of the test page are 768px high.
        var page = new LayoutTestPage("800px");
        Styled(page.Block, "height:760px");
        AssertBoxes(boxes, page, Styled(page.Block, "float:left;" + style), items);
    }

    /// <summary>Nor does one in an image, which is at the same place in it there as at the top of the page.</summary>
    [Fact(Timeout = 600000)]
    public void An_Image_At_The_End_Of_A_Page()
    {
        Assert.Equal(PlaceAt("0"), PlaceAt("760px"));

        static string PlaceAt(string top)
        {
            var page = new LayoutTestPage("800px");
            Styled(page.Block, "height:" + top);
            var label = Styled(Styled(page.Block, "display:flex"), "writing-mode:vertical-rl");
            var tag = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = "16x16" });
            var image = new CssBoxImage(label, tag, new Uri("file:///vertical-label.html")) { Display = "block", WritingMode = "vertical-rl" };
            BlockLevelImageHorizontalTests.WrapBlockLevelImages(page.Root);

            page.Layout();
            return $"{SizeOf(label)} {Rounded(image.Words[0].Left - label.Location.X)}";
        }
    }

    /// <summary>A label is laid out once more to be measured, whatever it is in, and not twice as often for every box around it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex")]
    [InlineData("display:flex;flex-wrap:wrap")]
    [InlineData("display:grid")]
    [InlineData("float:left")]
    [InlineData("display:inline-block")]
    [InlineData("width:max-content")]
    [InlineData(Column)]
    [InlineData("display:flex", "display:grid")]
    [InlineData("display:flex;height:100px", "float:left")]
    [InlineData("display:flex;aspect-ratio:9", Column + "align-items:flex-start")]
    public void Nests_Do_Not_Double_The_Work_Per_Level(params string[] styles)
    {
        foreach (bool isInTheLabel in new[] { false, true })
        {
            long some = Cost(5, isInTheLabel), more = Cost(10, isInTheLabel);

            Assert.True(more <= 4.2 * some, $"{some} boxes laid out for 5 levels, and {more} for 10");
        }

        long Cost(int depth, bool isInTheLabel)
        {
            var page = new LayoutTestPage("800px");
            const string label = "display:flex;writing-mode:vertical-rl";
            var parent = isInTheLabel ? Styled(Styled(page.Block, "display:flex"), label) : page.Block;
            string mode = isInTheLabel ? ";writing-mode:vertical-rl" : "";

            for (int level = 0; level < depth * styles.Length; level++)
            {
                var around = parent;
                parent = Styled(around, styles[level % styles.Length] + mode);
                Styled(around, "width:9px;height:30px" + mode);
            }

            AddItems(parent, "vertical; > 'some words'");
            return BoxesLaidOut(page.Layout);
        }
    }

    /// <summary>What is in it is laid out once more for that, and not again for every box around it that asks for its width.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("float:left")]
    [InlineData("display:inline-block")]
    [InlineData("width:max-content")]
    public void Its_Width_Is_Found_Once(string style)
    {
        const int boxes = 50;
        long inOne = Cost(1), inTen = Cost(10);

        Assert.True(inOne <= 2 * boxes + 20 && inTen <= inOne + 40, $"{inOne} boxes laid out in one box, and {inTen} in ten");

        long Cost(int depth)
        {
            var page = new LayoutTestPage("800px");
            AddItems(Nested(page.Block, string.Join(" > ", Enumerable.Repeat(style, depth))),
                "vertical; > " + string.Join(" + ", Enumerable.Repeat("vertical;9x9", boxes)));
            return BoxesLaidOut(page.Layout);
        }
    }

    private static long BoxesLaidOut(Action layout)
    {
        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;
        try
        {
            layout();
            return LayoutWorkTrace.Counts().GetValueOrDefault(LayoutWorkTrace.Counters.BoxesLaidOut);
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }

    /// <summary>
    /// Lays a box with <paramref name="style"/> and <paramref name="items"/> out in the boxes that <paramref name="around"/> has, and
    /// compares what comes of it.
    /// </summary>
    private static void AssertBoxes(string boxes, string around, string style, string items)
    {
        var page = new LayoutTestPage("800px");
        AssertBoxes($"[{around}] {boxes}", page, Styled(Nested(page.Block, around), style), items, $"[{around}] ");
    }

    private static void AssertBoxes(string boxes, LayoutTestPage page, CssBox container, string items, string prefix = "")
    {
        AddItems(container, items);

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();

            Assert.Equal($"{layout}: {boxes}", $"{layout}: {prefix}{Describe(container)}");
            page.AssertNothingWaits($" after layout {layout}");
        }
    }
}
