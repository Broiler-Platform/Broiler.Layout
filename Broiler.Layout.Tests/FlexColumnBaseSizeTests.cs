using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §9.2: an item of a column flexes from its <c>flex-basis</c>, from its <c>height</c> where that is
/// <c>auto</c>, and from the height of its content where it has neither. Its <c>min-height</c> and
/// <c>max-height</c> hold it to them after that (§9.7).
/// </summary>
/// <remarks>
/// <para>
/// It flexed from the height it had been laid out at, within its own limits already: in a 100px column, an
/// empty item with <c>flex-grow: 1; min-height: 34px</c> was 56px tall beside one with <c>flex-grow: 2</c>,
/// where browsers have 34 and 66px. And a column that had neither a height nor limits took no notice of a
/// <c>flex-basis</c>.
/// </para>
/// <para>
/// Each column is 200px wide, and laid out by <c>flex</c> and by <c>inline-flex</c>, as a <c>column</c> and as a
/// <c>column-reverse</c>. The tests give how far each item is from its top and how tall it is, with what is in
/// the item in brackets (<see cref="LayoutTestPage.Heights"/>). All numbers are measured in Chromium 159.
/// </para>
/// </remarks>
public sealed class FlexColumnBaseSizeTests
{
    private const string Column = "display:flex;flex-direction:column;";

    /// <summary>
    /// Of two empty items that grow in 100px, one stops at its <c>min-height</c> where its share is smaller than
    /// that, and the other has the rest. A share came on top of it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex-grow:2", "flex-grow:1;min-height:34px", "0+66 66+34", "34+66 0+34")]
    [InlineData("flex-grow:1", "flex-grow:1;min-height:67px", "0+33 33+67", "67+33 0+67")]
    [InlineData("flex-grow:1", "flex-grow:1;min-height:40px", "0+50 50+50", "50+50 0+50")]
    public void An_Empty_Item_Grows_From_Nothing(string first, string second, string column, string reversed)
    {
        foreach (string height in (string[])["height:100px", "min-height:100px"])
            AssertItems(column, reversed, height, Item(first), Item(second));
    }

    /// <summary>
    /// With 10px in it, an item with <c>min-height: 40px</c> beside an empty one grows by half of the 90px that
    /// leaves in 100, to 55px, whatever it is, and 10px of padding are not content that takes part.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void An_Item_Grows_From_The_Height_Of_Its_Content()
    {
        AssertGrows("55(0+10)", 45, "", Item("height:10px"));
        AssertGrows("58", 42, "", parent => Words(parent, "ab"));
        AssertGrows("60(0+10)", 40, "box-sizing:border-box;padding-top:10px", Item("height:10px"));
        AssertGrows("55(0+10)", 45, Column, Item("height:10px"));
        AssertGrows("60(0+10 15+5)", 40, Column + "row-gap:5px", Item("height:10px"), Item("height:5px"));
        AssertGrows("55(45+10)", 45, "display:flex;flex-direction:column-reverse", Item("height:10px"));
        AssertGrows("55(0+10)", 45, "display:flex", Item("height:10px"));
        AssertGrows("55(22.5+10)", 45, "display:flex;align-items:center", Item("height:10px"));
    }

    /// <summary>
    /// The rows of a grid stretch to its <c>min-height</c>, and it does grow from those 40px, to 70: not where
    /// <c>align-content</c> places them, where they have heights of their own or share them out, nor without any.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Grid_Grows_From_The_Height_Of_Its_Rows()
    {
        AssertGrows("70(0+10)", 30, "display:grid", Item("height:10px"));
        AssertGrows("70(0+10 10+10)", 30, "display:grid;grid-template-rows:auto 1fr", Item("height:10px"), Item("height:10px"));
        AssertGrows("55(0+10)", 45, "display:grid;align-content:start", Item("height:10px"));
        AssertGrows("55(0+10)", 45, "display:grid;grid-template-rows:10px", Item("height:10px"));
        AssertGrows("55(0+10)", 45, "display:grid;grid-template-rows:1fr", Item("height:10px"));
        AssertGrows("50", 50, "display:grid");
    }

    /// <summary>
    /// Two items shrink into 60px from 80px each, one by its <c>height</c> and one by its content, although its
    /// <c>max-height</c> lets it be no more than 40px. It shrank from those, to 20px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("")]
    [InlineData(Column)]
    [InlineData("display:flex")]
    [InlineData("display:grid")]
    public void An_Item_Shrinks_From_The_Height_Of_Its_Content(string item)
    {
        foreach (string height in (string[])["height:60px", "max-height:60px"])
        {
            AssertItems("0+30(0+80) 30+30", "30+30(0+80) 0+30", height,
                Item($"max-height:40px;min-height:0;{item}", Item("height:80px;flex-shrink:0")), Item("height:80px;min-height:0"));
        }
    }

    /// <summary>
    /// An item with an <c>aspect-ratio</c> flexes from the height its width gives it: 40px for 200px stretched
    /// across the column with a ratio of 5, and 20px for <c>width: 20px</c> with one of 1, both with a
    /// <c>min-height</c> of 100. That does count for one that is as wide as its content, as it makes it wider:
    /// 100px, from which it grows by half of the 100px it leaves in 200.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("align-self:stretch;aspect-ratio:5 / 1", "200x120")]
    [InlineData("aspect-ratio:1 / 1;width:20px", "20x110")]
    [InlineData("aspect-ratio:1 / 1", "150x150")]
    public void An_Item_With_An_Aspect_Ratio_Flexes_From_The_Height_Of_Its_Width(string style, string size)
    {
        foreach (string content in (string[])["", "width:20px;height:5px"])
        {
            var (page, column) = Lay("display:flex;height:200px;align-items:flex-start",
                Item($"flex-grow:1;min-height:100px;{style}", content.Length == 0 ? [] : [Item(content)]), Item("flex-grow:1"));

            page.Layout();

            Assert.Equal(size, $"{Rounded(column.Boxes[0].Size.Width)}x{Rounded(column.Boxes[0].Size.Height)}");
        }
    }

    /// <summary>
    /// So does an image of 50px by 40px, from 40px at that width and from 160 at the 200px of the column. One of 50
    /// by 80 shrinks from 80px beside an item as tall, into the 100px that both have.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:300px", "align-self:flex-start;flex-grow:1;min-height:100px", 40, "flex-grow:1", "212.5x170")]
    [InlineData("height:300px", "align-self:flex-start;flex-grow:1;min-height:20px", 40, "flex-grow:1", "212.5x170")]
    [InlineData("height:600px", "flex-grow:1;min-height:200px", 40, "flex-grow:1", "200x380")]
    [InlineData("height:100px", "align-self:flex-start;max-height:60px;min-height:0", 80, "height:80px;min-height:0", "31.3x50")]
    public void An_Image_Flexes_From_The_Height_Of_Its_Width(string column, string image, int height, string beside, string size)
    {
        var (page, box) = Lay("display:flex;" + column, Item(image), Item(beside));
        box.Boxes[0].IntrinsicReplacedSize = new SizeF(50, height);

        page.Layout();

        Assert.Equal(size, $"{Rounded(box.Boxes[0].Size.Width)}x{Rounded(box.Boxes[0].Size.Height)}");
    }

    /// <summary>
    /// <c>flex-basis: content</c> is the height of the content, 10px, whatever the <c>height</c>, 40px here, which
    /// it flexed from.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Flex_Basis_Of_Content_Is_Not_The_Height()
    {
        const string item = "flex-basis:content;height:40px";

        AssertItems("0+55(0+10) 55+45", "45+55(0+10) 0+45", "height:100px",
            Item(item + ";flex-grow:1", Item("height:10px")), Item("flex-grow:1"));
        AssertItems("0+10(0+10) 10+90", "90+10(0+10) 0+90", "height:100px",
            Item(item, Item("height:10px")), Item("flex-grow:1"));
    }

    /// <summary>
    /// A <c>flex-basis</c> counts in a column without a height, too, which is as tall as its items come to by it:
    /// 40px, or the 20px of the content where it is 0 or <c>content</c>, and 10px. A <c>height</c> was all there
    /// was to an item there, and the first, empty, was 0px tall.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Flex_Basis_Counts_Without_A_Height()
    {
        AssertItems("0+40 40+10", "10+40 0+10", "", Item("flex-basis:40px"), Item("height:10px"));
        AssertItems("0+40(0+20) 40+10", "10+40(0+20) 0+10", "",
            Item("flex-basis:40px;flex-grow:1", Item("height:50%")), Item("height:10px"));

        foreach (string basis in (string[])["0px", "content"])
        {
            AssertItems("0+20(0+20) 20+10", "10+20(0+20) 0+10", "",
                Item($"flex-basis:{basis};height:40px", Item("height:20px")), Item("height:10px"));
        }

        foreach (string flexDirection in (string[])["column", "column-reverse"])
        {
            var (page, column) = Lay($"display:flex;flex-direction:{flexDirection}", Item("flex-basis:40px"), Item("height:10px"));
            page.Layout();
            Assert.Equal(50, column.Size.Height, 1);
        }
    }

    /// <summary>
    /// And where a column that wraps breaks its lines: two items with a <c>flex-basis</c> of 60px do not fit on
    /// one of 100px, and two of 30px by their content do, whatever their <c>height</c>.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Lines_Are_Broken_By_The_Flex_Basis()
    {
        AssertItems("0+60 0+60", "40+60 40+60", "height:100px;flex-wrap:wrap",
            Item("flex-basis:60px;width:20px"), Item("flex-basis:60px;width:30px"));
        AssertItems("0+30(0+30) 30+30(0+30)", "70+30(0+30) 40+30(0+30)", "height:100px;flex-wrap:wrap",
            Item("flex-basis:content;height:80px;width:20px", Item("height:30px")),
            Item("flex-basis:content;height:80px;width:30px", Item("height:30px")));
    }

    /// <summary>
    /// No item is flexed from less than its padding, 20px here, on top of which both have 40, nor to less than
    /// that.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void An_Item_Is_As_Tall_As_Its_Padding_At_Least()
    {
        const string padded = "box-sizing:border-box;padding-top:20px;min-height:0;flex-basis:0px";

        AssertItems("0+60 60+40", "40+60 0+40", "height:100px", Item(padded + ";flex-grow:1"), Item("flex-grow:1"));
        AssertItems("0+20 20+0", "-10+20 -10+0", "height:10px", Item(padded), Item(""));
    }

    /// <summary>
    /// A table is not flexed to less than its rows take (CSS2.1 §17.5.3), 50px, and leaves an item of 50px beside
    /// it 10 of the 60.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:60px")]
    [InlineData("max-height:60px")]
    public void A_Table_Is_As_Tall_As_Its_Rows_At_Least(string style)
    {
        var cell = Item("display:table-row", Item("display:table-cell", Item("height:50px")));
        var (page, column) = Lay("display:flex;" + style, Item("display:table;min-height:0", cell), Item("height:50px;min-height:0"));

        page.Layout();

        Assert.Equal([50f, 10f], column.Boxes.Select(item => item.Size.Height));
        Assert.Equal(50, column.Boxes[1].Location.Y - column.ClientTop, 1);
    }

    /// <summary>
    /// An item with <c>flex-shrink: 0.2</c> alone takes up a fifth of the 40px it is too tall. An empty one beside
    /// it cannot shrink, but its <c>flex-shrink: 1</c> makes the factors add up to more than 1, and the first
    /// takes up all of it; or half with one of 0.3.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:60px")]
    [InlineData("max-height:60px")]
    public void An_Empty_Item_Counts_By_Its_Flex_Shrink(string style)
    {
        var item = Item("height:100px;flex-shrink:0.2");

        AssertItems("0+92", "-32+92", style, item);
        AssertItems("0+60 60+0", "0+60 0+0", style, item, Item(""));
        AssertItems("0+80 80+0", "-20+80 -20+0", style, item, Item("flex-shrink:0.3"));
    }

    /// <summary>
    /// 30% of a column with <c>height: 50%</c> are 30px of its 100, and not of what its items came to as they
    /// were stacked in it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Percentage_Limit_Is_Of_The_Column()
    {
        AssertItems("0+100(0+10 10+30(0+5) 40+60)", "100+100(0+10 10+30(0+5) 40+60)", "height:200px",
            Item(Column + "height:50%;flex-shrink:0",
                Item("height:10px"), Item("flex-grow:1;max-height:30%", Item("height:5px")), Item("flex-grow:1")));
    }

    /// <summary>
    /// In a 100px column, an item with <c>min-height: 40px</c> and the given style and content grows beside an
    /// empty one to <paramref name="item"/>, and that to <paramref name="other"/>.
    /// </summary>
    private static void AssertGrows(string item, int other, string style, params Action<CssBox>[] content) =>
        AssertItems($"0+{item} {100 - other}+{other}", $"{other}+{item} 0+{other}", "height:100px",
            Item("flex-grow:1;min-height:40px;" + style, content), Item("flex-grow:1"));

    /// <summary>
    /// Compares where the items of a column are with <paramref name="column"/> or, for a <c>column-reverse</c>,
    /// with <paramref name="reversed"/>.
    /// </summary>
    private static void AssertItems(string column, string reversed, string style, params Action<CssBox>[] items)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            foreach (var (flexDirection, expected) in new[] { ("column", column), ("column-reverse", reversed) })
            {
                var (page, box) = Lay($"display:{display};flex-direction:{flexDirection};{style}", items);

                page.Layout();

                Assert.Equal($"{display} {flexDirection}: {expected}", $"{display} {flexDirection}: {Heights(box)}");
            }
        }
    }

    /// <summary>A page with a 200px wide column on it that has the given style and items.</summary>
    private static (LayoutTestPage Page, CssBox Column) Lay(string style, params Action<CssBox>[] items)
    {
        var page = new LayoutTestPage("200px");
        var column = Styled(page.Block, $"flex-direction:column;width:200px;{style}");
        foreach (var add in items)
            add(column);

        return (page, column);
    }
}
