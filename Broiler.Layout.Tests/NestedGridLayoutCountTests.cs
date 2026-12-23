using System.Globalization;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// Nested grids do not multiply the number of layouts: a grid lays an item out for its height and then, where
/// the row makes it taller, once more, and what is nested in it is laid out as often as that and no more.
/// </summary>
/// <remarks>
/// <para>
/// Were each of an item's two layouts to lay the items of a grid in it out twice, the innermost of twelve
/// nested grids would be laid out 4,096 times. Some grids did that: twelve that sized both their axes, each in
/// a flex container in the one around it, took 30,716 layouts for 51 boxes, and twelve with no template, each
/// in a block, 20,478.
/// </para>
/// <para>
/// Each box of a nest holds another before the next, 8px wider at each level than at the one in it, so that
/// no item is as wide as its content. A <c>{0}</c> in a style is 20 more at each level, so that none is as tall.
/// In a grid with set rows, it is the other box that takes the first, 4px tall.
/// </para>
/// <para>
/// Serialized, because the counts are <see cref="LayoutWorkTrace"/>'s, which is one for the process.
/// </para>
/// </remarks>
[Collection(nameof(NestedGridLayoutCountTests))]
[CollectionDefinition(nameof(NestedGridLayoutCountTests), DisableParallelization = true)]
public sealed class NestedGridLayoutCountTests
{
    /// <summary>
    /// Twice as many levels take twice as many layouts, at most two of each box. The styles are those of the
    /// boxes of one level, each in the one before it.
    /// </summary>
    [Theory]
    [InlineData("display:grid")]
    [InlineData("display:grid;grid-template-columns:1fr")]
    [InlineData("display:grid;grid-template-columns:1fr 1fr")]
    [InlineData("display:grid;grid-template-columns:1fr;grid-template-rows:auto auto")]
    [InlineData("display:grid;height:100%")]
    [InlineData("display:grid", "")]
    [InlineData("display:grid", "display:flex")]
    [InlineData("display:grid", "display:flex;flex-direction:column")]
    [InlineData("display:grid;grid-template-columns:1fr;grid-template-rows:4px 90px", "display:flex")]
    [InlineData("display:grid", "", "float:left")]
    [InlineData("display:grid;grid-template-columns:repeat(auto-fit,minmax(50px,1fr))")]
    [InlineData("display:grid;grid-template-columns:repeat(auto-fit,minmax(50px,1fr))", "display:flex;flex-direction:column")]
    [InlineData("display:grid;grid-template-areas:\"a b\" \"c b\"", "grid-area:b")]
    [InlineData("writing-mode:vertical-rl;display:grid")]
    [InlineData("writing-mode:vertical-rl;display:grid", "writing-mode:vertical-rl")]
    [InlineData("writing-mode:vertical-rl;display:grid", "writing-mode:vertical-rl;display:flex")]
    [InlineData("writing-mode:vertical-rl;display:grid;grid-template-columns:300px 1fr", "writing-mode:vertical-rl")]
    public void A_Box_Is_Laid_Out_Twice_At_Most(params string[] level)
    {
        foreach (int depth in (int[])[12, 24])
        {
            var (layouts, boxes) = Count(depth, level);
            Assert.True(layouts <= 2 * boxes, $"{layouts} layouts of {boxes} boxes at {depth} levels");
        }
    }

    /// <summary>
    /// An item is laid out once, with what is in it, where its row leaves it the height that it has by its content
    /// or by its own <c>height</c>, or has a height of its own and takes none from the item.
    /// </summary>
    [Theory]
    [InlineData("display:grid", "")]
    [InlineData("display:grid", "display:flex")]
    [InlineData("display:grid", "display:flex;flex-direction:column", "flex:1")]
    [InlineData("display:flex;flex-direction:column", "flex:1", "display:grid;grid-template-columns:1fr;grid-template-rows:4px 30px", "display:flex")]
    [InlineData("display:grid", "height:30px", "height:50%")]
    [InlineData("display:grid;grid-template-columns:1fr;grid-template-rows:4px 30px", "display:flex")]
    public void An_Item_Is_Laid_Out_Once_If_Its_Row_Does_Not_Change_It(params string[] level)
    {
        var (layouts, boxes) = Count(1, level);
        Assert.True(layouts <= boxes, $"{layouts} layouts of {boxes} boxes");
    }

    /// <summary>
    /// Boxes that are laid out twice themselves, before and after they have their width or the height they go
    /// by, do not double what is in them either: the items of a column that wraps, has a height or has vertical
    /// text, and a box positioned by the bottom of the box around it. Were each of the two layouts to finish the grids in the
    /// box, twelve levels would take over 30,000 layouts. The heights that the first of them finds are for widths
    /// that depend on how deep in the nest it starts, so these nests take a few times as many as they have boxes
    /// for each level.
    /// </summary>
    [Theory]
    [InlineData("display:grid", "display:flex;flex-direction:column;flex-wrap:wrap", "")]
    [InlineData("display:grid", "display:flex;flex-direction:column-reverse;height:300px", "")]
    [InlineData("display:grid", "position:relative", "position:absolute;bottom:1px")]
    [InlineData("display:grid", "", "position:relative", "position:absolute;bottom:1px")]
    [InlineData("position:relative;display:grid;grid-template-columns:1fr 1fr", "position:absolute;grid-column:1 / 3;width:90%;display:grid")]
    [InlineData("display:grid", "display:flex;flex-direction:column;flex-wrap:wrap;height:{0}px", "flex:1")]
    [InlineData("display:grid", "display:flex;flex-direction:column-reverse", "height:7px")]
    [InlineData("writing-mode:vertical-rl;display:grid", "writing-mode:vertical-rl;display:flex;flex-direction:column")]
    public void Boxes_Laid_Out_Twice_Do_Not_Double_The_Grids_In_Them(params string[] level)
    {
        foreach (int depth in (int[])[12, 24])
        {
            var (layouts, boxes) = Count(depth, level);
            Assert.True(layouts <= 1.5 * depth * boxes, $"{layouts} layouts of {boxes} boxes at {depth} levels");
        }
    }

    /// <summary>
    /// Nor does a column that flexes its items: it lays each out as wide as its content, as wide as its line and
    /// as tall as it is flexed. The last two finished the grids in the item, and at six levels the first of these
    /// nests took 146,188 layouts for its 39 boxes, and the sixth, with a grid for the item, 48,436.
    /// </summary>
    [Theory]
    [InlineData("display:grid;grid-template-columns:1fr;grid-template-rows:4px {0}px", "display:flex;flex-direction:column", "flex:1")]
    [InlineData("display:grid", "display:flex;flex-direction:column", "flex:0 0 {0}px")]
    [InlineData("display:grid", "display:flex;flex-direction:column;height:{0}px", "flex:1")]
    [InlineData("display:grid", "display:flex;flex-direction:column;height:{0}px;align-items:flex-start", "flex:1")]
    [InlineData("display:grid", "display:flex;flex-direction:column-reverse;height:{0}px;align-items:flex-start", "flex:1")]
    [InlineData("display:flex;flex-direction:column;height:{0}px", "display:grid;flex:1", "")]
    [InlineData("display:grid", "display:flex;flex-direction:column;height:{0}px", "flex:1;height:7px")]
    [InlineData("display:grid", "display:flex;flex-direction:column;height:{0}px", "flex:1 1 auto")]
    [InlineData("display:grid", "display:flex;flex-direction:column;height:{0}px", "flex:none;height:7px")]
    [InlineData("display:grid", "display:flex;flex-direction:column;height:9px", "overflow:hidden")]
    public void Columns_That_Flex_Their_Items_Do_Not_Double_The_Grids_In_Them(params string[] level)
    {
        foreach (int depth in (int[])[12, 24])
        {
            var (layouts, boxes) = Count(depth, level);
            Assert.True(layouts <= 5 * boxes, $"{layouts} layouts of {boxes} boxes at {depth} levels");
        }
    }

    /// <summary>
    /// Nor do the widths that the columns are sized from, for which a grid measures the ones in it: twice as many
    /// levels take four times as many measurements, not the 8,000 times as many of doubling with each.
    /// </summary>
    [Theory]
    [InlineData("display:grid;grid-template-columns:auto auto", "")]
    [InlineData("display:grid;grid-template-columns:auto auto;white-space:nowrap", "white-space:nowrap")]
    [InlineData("display:grid;white-space:nowrap", "display:flex;white-space:nowrap")]
    [InlineData("display:grid;grid-template-areas:\"a b\" \"c b\"", "grid-area:b")]
    [InlineData("writing-mode:vertical-rl;display:grid;grid-template-columns:auto auto", "writing-mode:vertical-rl")]
    public void Nested_Grids_Do_Not_Double_What_Is_Measured(params string[] level)
    {
        var twelve = Count(12, level, LayoutWorkTrace.Counters.IntrinsicVisits).Count;
        var twentyFour = Count(24, level, LayoutWorkTrace.Counters.IntrinsicVisits).Count;

        Assert.True(twentyFour <= 5 * twelve, $"{twelve} at 12 levels, {twentyFour} at 24");
    }

    /// <summary>Nor do tables, which measure the ones in their cells for the widths of their columns.</summary>
    [Theory]
    [InlineData("display:table", "display:table-row", "display:table-cell")]
    [InlineData("display:table;border-collapse:collapse", "display:table-row", "display:table-cell;border:1px solid")]
    [InlineData("display:table;width:100%", "display:table-row", "display:table-cell;width:10%;white-space:nowrap")]
    [InlineData("display:table;table-layout:fixed;width:100%", "display:table-row", "display:table-cell")]
    [InlineData("float:left", "display:table", "display:table-row", "display:table-cell")]
    [InlineData("display:flex", "display:table;width:max-content", "display:table-row", "display:table-cell")]
    public void Nor_Do_Nested_Tables(params string[] level)
    {
        var six = Count(6, level, LayoutWorkTrace.Counters.IntrinsicVisits).Count;
        var twelve = Count(12, level, LayoutWorkTrace.Counters.IntrinsicVisits).Count;

        Assert.True(twelve <= 8 * six, $"{six} at 6 levels, {twelve} at 12");
    }

    /// <summary>
    /// Nor do widths and limits that go by the content, in grids or not. The content of a box with both is measured for
    /// one and once more for the other, and 24 levels of the fourth would have taken 25 seconds.
    /// </summary>
    [Theory]
    [InlineData("max-width:max-content")]
    [InlineData("width:300px;min-width:min-content;max-width:max-content")]
    [InlineData("float:left;max-width:fit-content")]
    [InlineData("width:min-content;min-width:max-content")]
    [InlineData("display:inline-block;width:min-content;min-width:fit-content")]
    [InlineData("display:flex;width:min-content;min-width:max-content")]
    [InlineData("display:flex;flex-direction:column;max-width:max-content")]
    [InlineData("display:grid;width:min-content;min-width:max-content")]
    [InlineData("width:max-content")]
    [InlineData("float:left;width:max-content;max-width:min-content")]
    [InlineData("display:flex;width:max-content")]
    [InlineData("display:grid;width:max-content;max-width:fit-content")]
    [InlineData("float:left;white-space:nowrap", "display:inline-block;width:max-content")]
    public void Nor_Do_Limits_That_Go_By_The_Content(params string[] level)
    {
        var twelve = Count(12, level, LayoutWorkTrace.Counters.IntrinsicVisits).Count;
        var twentyFour = Count(24, level, LayoutWorkTrace.Counters.IntrinsicVisits).Count;

        Assert.True(twentyFour <= 8 * twelve, $"{twelve} at 12 levels, {twentyFour} at 24");
    }

    /// <summary>
    /// Nor do nested flex rows, whose items count by their <c>flex-basis</c> and are held to their minimum and maximum widths
    /// for that. Were an item measured once more for its automatic minimum, or for a keyword, the work would double with
    /// each level.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "flex:0 0 5px")]
    [InlineData("display:flex", "width:900px;flex:0 0 5px")]
    [InlineData("display:flex;flex:0 0 5px")]
    [InlineData("display:flex;flex-wrap:wrap", "flex:0 0 5px")]
    [InlineData("display:flex", "flex:0 0 900px;max-width:max-content")]
    [InlineData("display:flex", "flex:0 0 5px;min-width:min-content")]
    [InlineData("display:flex;white-space:nowrap", "flex:0 0 5px;white-space:nowrap")]
    [InlineData("display:grid;grid-template-columns:auto auto", "display:flex;white-space:nowrap", "flex:0 0 5px;white-space:nowrap")]
    public void Nested_Rows_Do_Not_Double_What_Is_Measured(params string[] level)
    {
        var twelve = Count(12, level, LayoutWorkTrace.Counters.IntrinsicVisits).Count;
        var twentyFour = Count(24, level, LayoutWorkTrace.Counters.IntrinsicVisits).Count;

        Assert.True(twentyFour <= 9 * twelve, $"{twelve} at 12 levels, {twentyFour} at 24");
    }

    /// <summary>
    /// Nor do tables with a <c>width</c> and limits, whose columns are measured for these, and for a box around the table: it is
    /// never narrower than they need.
    /// </summary>
    [Theory]
    [InlineData("display:table;min-width:200px", "display:table-row", "display:table-cell")]
    [InlineData("display:table;width:300px;max-width:100px", "display:table-row", "display:table-cell")]
    [InlineData("float:left", "display:table;width:300px;max-width:100px", "display:table-row", "display:table-cell")]
    [InlineData("display:table;float:left;max-width:300px;min-width:200px", "display:table-row", "display:table-cell")]
    [InlineData("float:left", "display:table;table-layout:fixed;width:300px;max-width:200px", "display:table-row", "display:table-cell")]
    [InlineData("float:left", "display:table;width:300px;max-width:max-content", "display:table-row", "display:table-cell")]
    [InlineData("float:left", "display:table;table-layout:fixed;width:0;min-width:max-content", "display:table-row", "display:table-cell")]
    [InlineData("float:left", "display:table;width:min-content;min-width:max-content", "display:table-row", "display:table-cell")]
    [InlineData("display:flex", "display:table;width:0;min-width:200px", "display:table-row", "display:table-cell")]
    [InlineData("display:grid", "display:table;max-width:200px", "display:table-row", "display:table-cell")]
    [InlineData("display:grid;grid-template-columns:auto;grid-template-rows:auto auto", "display:table;max-width:80%", "display:table-row", "display:table-cell")]
    public void Nested_Tables_With_Limits_Do_Not_Double_The_Work(params string[] level)
    {
        foreach (string counter in (string[])[LayoutWorkTrace.Counters.IntrinsicVisits, LayoutWorkTrace.Counters.BoxesLaidOut])
        {
            long twelve = Count(12, level, counter).Count, twentyFour = Count(24, level, counter).Count;
            Assert.True(twentyFour <= 8 * twelve, $"{counter}: {twelve} at 12 levels, {twentyFour} at 24");
        }
    }

    /// <summary>
    /// How many layouts a page takes, or how often it does what <paramref name="counter"/> counts, and with how
    /// many boxes, with <paramref name="depth"/> levels nested in one another, each of a box in each of
    /// <paramref name="level"/>'s styles in the one before it, and with a word in the innermost.
    /// </summary>
    private static (long Count, int Boxes) Count(
        int depth, string[] level, string counter = LayoutWorkTrace.Counters.BoxesLaidOut)
    {
        var page = new LayoutTestPage("900px");
        var inner = page.Block;
        int boxes = 3;

        for (int i = depth; i > 0; i--)
        {
            foreach (string style in level)
            {
                inner = Styled(inner, string.Format(CultureInfo.InvariantCulture, style, 20 * i));
                Styled(inner, $"width:{8 * (i + 1)}px;height:4px");
                boxes += 2;
            }
        }

        Words(Styled(inner, ""), "x");
        LayoutWorkTrace.Enabled = true;

        try
        {
            LayoutWorkTrace.Reset();
            page.Layout();
            return (LayoutWorkTrace.Counts()[counter], boxes);
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }
}
