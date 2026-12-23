using System.Globalization;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The columns and rows of a grid, sized from what is in them (CSS Grid §11), and where an item stands in
/// the area they make (§10).
/// </summary>
/// <remarks>
/// <para>
/// A grid with columns and no rows, as <c>grid-template-columns: 1fr 1fr</c> alone, had its columns only
/// where every item was a plain box that its column did not make narrower than its content. With a flex
/// container, a nested grid or a longer text in it, it was laid out as one column with an item to a row.
/// </para>
/// <para>
/// A box is given as <c>left,top,width,height</c>, from the top left of the page, where the grid is, and
/// every number is Chromium 159's.
/// </para>
/// </remarks>
public sealed class GridContentTracksTests
{
    private const string TwoColumns = "display:grid;width:200px;grid-template-columns:1fr 1fr";

    /// <summary>
    /// Two flex containers stand side by side in columns of <c>1fr 1fr</c>, 100px each, both as tall as the
    /// taller. The second was below the first, and both 200px wide.
    /// </summary>
    [Fact]
    public void Flex_Containers_Stand_Side_By_Side()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, TwoColumns);
        var first = Styled(grid, "display:flex;justify-content:flex-end");
        var second = Styled(grid, "display:flex;justify-content:flex-end");
        var short_ = Styled(first, "width:40px;height:10px");
        var tall = Styled(second, "width:30px;height:20px");
        page.Layout();

        Assert.Equal("0,0,100,20 60,0,40,10 100,0,100,20 170,0,30,20", Boxes(first, short_, second, tall));
    }

    /// <summary>
    /// Four words of 48px in a 100px column take four lines, and the item in the other column is as tall as
    /// they are. They took two, 200px wide, and the other item stood below them.
    /// </summary>
    [Fact]
    public void Text_Wraps_In_Its_Column()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, TwoColumns);
        var text = Styled(grid, "");
        Words(text, "aaaaaa bbbbbb cccccc dddddd");
        var other = Styled(grid, "");
        Words(other, "aa");
        page.Layout();

        Assert.Equal("0,0,100,64 100,0,100,64", Boxes(text, other));
    }

    /// <summary>
    /// An empty item takes its column like any other, a box that scrolls and a flex or grid container too, and
    /// the item beside it stays there. With one of those, the other was below it, and both 200px wide.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("overflow:auto")]
    [InlineData("display:flex")]
    [InlineData("display:grid")]
    public void An_Empty_Item_Has_A_Column(string style)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, TwoColumns);
        var empty = Styled(grid, style);
        var item = Styled(grid, "");
        Styled(item, "width:30px;height:10px");
        page.Layout();

        Assert.Equal("0,0,100,10 100,0,100,10", Boxes(empty, item));
    }

    /// <summary>
    /// A column of <c>auto</c> beside one of <c>1fr</c> is as wide as its text, 32px.
    /// </summary>
    [Fact]
    public void A_Column_Is_As_Wide_As_Its_Text()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:auto 1fr");
        var label = Styled(grid, "");
        Words(label, "aaaa");
        var rest = Styled(grid, "");
        Words(rest, "bb");
        page.Layout();

        Assert.Equal("0,0,32,16 32,0,168,16", Boxes(label, rest));
    }

    /// <summary>
    /// A column of <c>auto</c> is as wide as an item with three words, 112px, or as the item's width and limits
    /// make it, and the other column has the rest of the 200px. A percentage of the column counts for nothing
    /// in it, and the item's content is laid out by the width the item has there in the end.
    /// </summary>
    [Theory]
    [InlineData("", "0,0,112,16 0,0,112,16 112,0,88,16")]
    [InlineData("width:min-content", "0,0,32,48 0,0,32,48 32,0,168,48")]
    [InlineData("width:max-content;max-width:60px", "0,0,60,48 0,0,60,48 60,0,140,48")]
    [InlineData("max-width:60px", "0,0,60,48 0,0,60,48 60,0,140,48")]
    [InlineData("min-width:130px", "0,0,130,16 0,0,130,16 130,0,70,16")]
    [InlineData("min-width:100%", "0,0,112,16 0,0,112,16 112,0,88,16")]
    [InlineData("max-width:50%", "0,0,56,48 0,0,56,48 112,0,88,48")]
    public void A_Column_Is_As_Wide_As_Its_Item_Can_Be(string style, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:auto 1fr");
        var item = Styled(grid, style);
        var text = Styled(item, "");
        Words(text, "aaaa bbbb cccc");
        var other = Styled(grid, "");
        Words(other, "x");
        page.Layout();

        Assert.Equal(expected, Boxes(item, text, other));
    }

    /// <summary>
    /// The least of a column of <c>1fr</c> or <c>min-content</c> is all of an item with
    /// <c>width: max-content</c>. The item was 0px wide.
    /// </summary>
    [Theory]
    [InlineData("1fr 1fr")]
    [InlineData("min-content 1fr")]
    public void A_Column_Holds_An_Item_As_Wide_As_Its_Text(string columns)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:" + columns);
        var item = Styled(grid, "width:max-content");
        Words(Styled(item, ""), "aaaa bbbb cccc");
        var other = Styled(grid, "");
        Words(other, "x");
        page.Layout();

        Assert.Equal("0,0,112,16 112,0,88,16", Boxes(item, other));
    }

    /// <summary>
    /// A line that <c>white-space: nowrap</c> keeps from wrapping, 152px here, counts whole in the least width
    /// of its column, and the other item begins after it. In a column that may be less wide than its content
    /// the line runs out of it. All of these grids but the first were taken for one column of 120px.
    /// </summary>
    [Theory]
    [InlineData("auto auto", 152, 16)]
    [InlineData("1fr 1fr", 152, 16)]
    [InlineData("min-content 1fr", 152, 16)]
    [InlineData("minmax(0,1fr) 1fr", 60, 60)]
    public void A_Line_That_Does_Not_Wrap_Counts_Whole(string columns, int first, int second)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:120px;grid-template-columns:" + columns);
        var item = Styled(grid, "white-space:nowrap");
        Style(Words(item, "aaaa bbbb cccc dddd"), "white-space:nowrap");
        var other = Styled(grid, "");
        Words(other, "zz");
        page.Layout();

        Assert.Equal($"0,0,{first},16 {first},0,{second},16", Boxes(item, other));
    }

    /// <summary>
    /// So it does in a box in the item, with the 3px of padding the item has on each side, but not where a box
    /// around it has a width. In a flex container the lines add up.
    /// </summary>
    [Theory]
    [InlineData("padding-left:3px;padding-right:3px", "", 158, 16)]
    [InlineData("display:flex", "", 152, 16)]
    [InlineData("", "width:40px", 60, 60)]
    [InlineData("", "max-width:40px", 60, 60)]
    public void A_Line_In_A_Box_In_The_Item_Counts_Whole(string style, string inner, int first, int second)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:120px;grid-template-columns:1fr 1fr");
        var item = Styled(grid, style);
        Style(Words(Styled(item, "white-space:nowrap;" + inner), "aaaa bbbb cccc dddd"), "white-space:nowrap");
        var other = Styled(grid, "");
        Words(other, "zz");
        page.Layout();

        Assert.Equal($"0,0,{first},16 {first},0,{second},16", Boxes(item, other));
    }

    /// <summary>
    /// One in a grid in the item counts as far as the column it is in goes by it: whole with <c>auto</c>, and not
    /// at all in one of 40px, which it runs out of.
    /// </summary>
    [Theory]
    [InlineData("auto", 152, 16)]
    [InlineData("40px", 60, 60)]
    public void A_Line_In_A_Nested_Grid_Counts_As_Its_Column_Does(string columns, int first, int second)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:120px;grid-template-columns:1fr 1fr");
        var item = Styled(grid, "");
        var nested = Styled(item, "display:grid;grid-template-columns:" + columns);
        Style(Words(Styled(nested, "white-space:nowrap"), "aaaa bbbb cccc dddd"), "white-space:nowrap");
        var other = Styled(grid, "");
        Words(other, "zz");
        page.Layout();

        Assert.Equal($"0,0,{first},16 {first},0,{second},16", Boxes(item, other));
    }

    /// <summary>
    /// The lines of two boxes add up where a flex container has them side by side, and below one another the
    /// wider of the two counts, unless what holds them has a width.
    /// </summary>
    [Theory]
    [InlineData("display:flex", "aaaa bbbb", "cccc dddd", 144, 16)]
    [InlineData("", "aaaa bbbb", "cccc dddd eeee", 112, 16)]
    [InlineData("width:40px", "aaaa bbbb", "cccc dddd", 60, 60)]
    public void The_Lines_Of_Several_Boxes_Count_Together(string style, string text, string otherText, int first, int second)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:120px;grid-template-columns:1fr 1fr");
        var item = Styled(grid, "");
        var box = Styled(item, style);
        foreach (string words in new[] { text, otherText })
            Style(Words(Styled(box, "white-space:nowrap"), words), "white-space:nowrap");
        var other = Styled(grid, "");
        Words(other, "zz");
        page.Layout();

        Assert.Equal((first, first, second), (item.Size.Width, other.Location.X, other.Size.Width));
    }

    /// <summary>
    /// CSS Grid §11.5 step 4: an item over a flexible column asks no other for room, so one of
    /// <c>fit-content(40px)</c> with nothing else in it is empty, and the flexible one has all the 50px.
    /// </summary>
    [Fact]
    public void An_Item_Over_A_Flexible_Column_Grows_No_Other()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:50px;grid-template-columns:1fr fit-content(40px)");
        var first = Styled(grid, "");
        Words(first, "aaaa bbbb cc");
        var over = Styled(grid, "grid-column:span 2");
        Words(over, "aaaa bbbb cccc dddd");
        page.Layout();

        Assert.Equal("0,0,50,48 0,48,50,64", Boxes(first, over));
    }

    /// <summary>
    /// CSS Grid §6.6: in a grid that is too low for its rows, one gives way to the other where its item has a
    /// <c>min-height</c>, of which a percentage counts for nothing, or scrolls what it holds: to the 10px that
    /// the other row leaves of 30px. It was 20px tall, as its content, or as its <c>min-height</c> of the grid.
    /// </summary>
    [Theory]
    [InlineData("", 20)]
    [InlineData("min-height:0", 10)]
    [InlineData("min-height:5px", 10)]
    [InlineData("min-height:100%", 10)]
    [InlineData("overflow:hidden", 10)]
    public void A_Row_Gives_Way_As_Far_As_Its_Item_Lets_It(string style, int height)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;height:30px");
        var item = Styled(grid, style);
        Styled(item, "height:20px");
        var other = Styled(grid, "");
        Styled(other, "height:20px");
        page.Layout();

        Assert.Equal($"0,0,200,{height} 0,{height},200,20", Boxes(item, other));
    }

    /// <summary>
    /// A percentage <c>min-height</c> refers to the item's row, 42px here of the 80px the grid is tall, and
    /// counts for nothing while the row is sized. It was 80px, and the next item stood below the grid.
    /// </summary>
    [Theory]
    [InlineData("min-height:100%", 42)]
    [InlineData("max-height:50%", 21)]
    public void A_Percentage_Limit_Refers_To_The_Row(string style, int height)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;height:80px");
        var item = Styled(grid, style);
        Styled(item, "width:20px;height:20px");
        var next = Styled(grid, "");
        Words(next, "x");
        page.Layout();

        Assert.Equal($"0,0,200,{height} 0,42,200,38", Boxes(item, next));
    }

    /// <summary>
    /// CSS Grid §11.6: a column grows to its content as far as there is room, so 272px of text wraps at the
    /// 200px the grid is wide. With no template the item was 272px wide, and the text on one line.
    /// </summary>
    [Theory]
    [InlineData("display:grid;width:200px")]
    [InlineData("display:grid;width:200px;grid-template-columns:auto")]
    [InlineData("display:grid;width:200px;grid-auto-rows:auto")]
    public void Text_Wraps_At_The_Edge_Of_The_Grid(string style)
    {
        var page = new LayoutTestPage("800px");
        var text = Styled(Styled(page.Block, style), "");
        Words(text, "aaaaaa bbbbbb cccccc dddddd eeeeee");
        page.Layout();

        Assert.Equal("0,0,200,32", Boxes(text));
    }

    /// <summary>
    /// CSS Grid §11.7.1: a column of <c>1fr</c> is as wide as what it holds, 130px, and leaves the other the
    /// rest, unless its minimum is 0 or the item scrolls what it holds (§6.6): then both are 100px wide.
    /// </summary>
    [Theory]
    [InlineData("1fr 1fr", "", "0,0,130,10 130,0,70,10 180,0,20,10")]
    [InlineData("minmax(0,1fr) 1fr", "", "0,0,100,10 100,0,100,10 180,0,20,10")]
    [InlineData("1fr 1fr", "overflow:hidden", "0,0,100,10 100,0,100,10 180,0,20,10")]
    public void A_Flexible_Column_Holds_Its_Content(string columns, string style, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:" + columns);
        var wide = Styled(grid, style);
        Styled(wide, "width:130px;height:10px");
        var other = Styled(grid, "display:flex;justify-content:flex-end");
        var box = Styled(other, "width:20px;height:10px");
        page.Layout();

        Assert.Equal(expected, Boxes(wide, other, box));
    }

    /// <summary>
    /// An item over a flexible column and another asks for no more than they have (§6.6): one of 150px over
    /// columns of <c>auto 1fr</c> in a 100px grid leaves them 30 and 70px wide, for the items below it. They
    /// were 150 and 62px wide.
    /// </summary>
    [Fact]
    public void An_Item_Over_A_Flexible_Column_Does_Not_Widen_It()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:100px;grid-template-columns:auto 1fr");
        Styled(Styled(grid, "grid-column:span 2"), "width:150px;height:10px");
        var first = Styled(grid, "");
        Styled(first, "width:30px;height:10px");
        var second = Styled(grid, "");
        Styled(second, "width:5px;height:10px");
        page.Layout();

        Assert.Equal("0,10,30,10 30,10,70,10", Boxes(first, second));
    }

    /// <summary>
    /// So it is with rows: an item of 60px over two in a grid 40px tall is as tall as the grid, and what is in it
    /// runs out at the bottom. The rows were 36, 60, 36 and 10px tall there, and 36px without a height. Its 60px
    /// are shared out only where the grid has no height, by both rows alike and not by what the other item,
    /// 12px tall, leaves.
    /// </summary>
    [Theory]
    [InlineData("grid-template-rows:1fr 1fr;height:40px", 40, 20)]
    [InlineData("grid-template-rows:auto 1fr;height:40px", 40, 12)]
    [InlineData("grid-template-rows:1fr auto;height:40px", 40, 40)]
    [InlineData("grid-template-rows:10px 1fr;height:40px", 40, 10)]
    [InlineData("grid-template-rows:1fr 1fr", 60, 30)]
    public void Nor_Does_One_Over_A_Flexible_Row_Make_It_Taller(string style, int over, int first)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:1fr 1fr;" + style);
        var item = Styled(grid, "grid-row:span 2");
        Styled(item, "width:30px;height:60px");
        var other = Styled(grid, "grid-column:2;grid-row:1");
        Styled(other, "height:12px");
        page.Layout();

        Assert.Equal($"0,0,100,{over} 100,0,100,{first}", Boxes(item, other));
    }

    /// <summary>
    /// CSS Grid §11.5.1: an item over several rows makes each as tall as its own content first, and they share
    /// what is then still missing. Beside a 100px and a 50px card, one of 140px makes the rows no taller, and one
    /// of 300px gives each 75px more, whether the cards could be less tall, as with <c>overflow: hidden</c>, or
    /// not. A row with no card has all that is missing beside a 20px one: that was made 40px tall.
    /// </summary>
    [Theory]
    [InlineData("", 300, "0,0,100,300 100,0,100,175 100,175,100,125")]
    [InlineData("overflow:hidden", 300, "0,0,100,300 100,0,100,175 100,175,100,125")]
    [InlineData("overflow:hidden", 140, "0,0,100,150 100,0,100,100 100,100,100,50")]
    [InlineData(null, 60, "0,0,100,60 100,0,100,20")]
    public void An_Item_Over_Two_Rows_Adds_What_They_Lack(string? card, int height, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, TwoColumns + ";grid-template-rows:auto auto");
        List<CssBox> items = [Styled(grid, "grid-row:1 / span 2")];
        Styled(items[0], $"height:{height}px");

        foreach (int content in card == null ? [20] : (int[])[100, 50])
        {
            items.Add(Styled(grid, "grid-column:2;" + card));
            Styled(items[^1], $"height:{content}px");
        }

        page.Layout();

        Assert.Equal(expected, Boxes([.. items]));
    }

    /// <summary>
    /// So it is with columns: beside one that holds 30px, one that holds nothing else is given the 120px that a
    /// 150px item over both still lacks. The first was 90px wide.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("overflow:hidden")]
    public void An_Item_Over_Two_Columns_Grows_The_Empty_One(string style)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:auto auto;justify-content:start");
        var both = Styled(grid, "grid-column:span 2;" + style);
        Styled(both, "width:150px;height:10px");
        var first = Styled(grid, "");
        Styled(first, "width:30px;height:10px");
        page.Layout();

        Assert.Equal("0,0,150,10 0,10,30,10", Boxes(both, first));
    }

    /// <summary>
    /// What items over several columns add to them (§11.5), and what they do not: an item is given as its first
    /// column and how many it is over, its content, which is a box so many pixels wide or two words of 32px, and
    /// a style. The items over the fewest columns come first, a column with a maximum in pixels grows to it and
    /// no further, <c>fit-content()</c> and a <c>1fr</c> beside a <c>3fr</c> do as they say, and what an item
    /// that scrolls can do without counts where the least of a column is its content.
    /// </summary>
    [Theory]
    [InlineData("auto auto auto", 300, "70 70 10", "1/3 150", "1/2 120")]
    [InlineData("auto auto", 300, "60 90", "1/1 30 overflow:hidden", "2/1 60 overflow:hidden", "1/2 150")]
    [InlineData("50px auto", 300, "50 70", "2/1 10", "1/2 120")]
    [InlineData("minmax(auto,30px) auto", 300, "30 70", "1/1 10", "2/1 10", "1/2 100")]
    [InlineData("minmax(50px,auto) auto", 300, "50 150", "1/1 20", "2/1 30", "1/2 200")]
    [InlineData("fit-content(40px) auto", 300, "40 10", "1/1 70 overflow:hidden", "2/1 10")]
    [InlineData("minmax(auto,1fr) minmax(auto,3fr)", 40, "25 75", "1/2 0 min-width:100px")]
    [InlineData("min-content min-content", 10, "24 24", "1/2 48 overflow:hidden")]
    [InlineData("max-content max-content", 10, "36 36", "1/2 words")]
    public void Items_Over_Several_Columns_Size_Them(string columns, int width, string expected, params string[] items)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, $"display:grid;width:{width}px;justify-content:start;grid-template-columns:{columns}");

        foreach (string item in items)
        {
            string[] parts = item.Split([' ', '/'], 4);
            var box = Styled(grid, $"grid-column:{parts[0]} / span {parts[1]};{parts.ElementAtOrDefault(3)}");

            if (parts[2] == "words")
                Words(box, "aaaa bbbb");
            else
                Styled(box, $"width:{parts[2]}px;height:10px");
        }

        // One in each column, with nothing in it, is as wide as that.
        CssBox[] all = [.. expected.Split(' ').Select((_, column) => Styled(grid, $"grid-row:9;grid-column:{column + 1}"))];
        page.Layout();

        Assert.Equal(expected, string.Join(" ", all.Select(box => box.Size.Width)));
    }

    /// <summary>
    /// A percentage margin is one of the area and counts for nothing in the width of the column (§6.6): one of
    /// 10% takes 3 of a 30px column, whose item is 27px wide, in the first layout and in those after it. The
    /// column was 33px wide.
    /// </summary>
    [Fact]
    public void A_Percentage_Margin_Does_Not_Widen_Its_Column()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:300px;grid-template-columns:auto auto;justify-content:start");
        Styled(Styled(grid, ""), "width:40px;height:10px");
        var item = Styled(grid, "margin-left:10%");
        Styled(item, "width:30px;height:10px");

        for (int layout = 0; layout < 3; layout++)
        {
            page.Layout();
            Assert.Equal("43,0,27,10", Boxes(item));
        }
    }

    /// <summary>
    /// CSS Grid §11.7: in a grid with no height, <c>1fr</c> is what the row that asks for the most makes it,
    /// 30px of 30px, or 15px where that is a row of <c>2fr</c>. The rows were 10 and 30px tall.
    /// </summary>
    [Theory]
    [InlineData("1fr 1fr", "0,0,200,30 0,30,200,30")]
    [InlineData("1fr 2fr", "0,0,200,15 0,15,200,30")]
    public void Flexible_Rows_Share_What_Their_Content_Asks_For(string rows, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-rows:" + rows);
        var first = Styled(grid, "");
        Styled(first, "height:10px");
        var second = Styled(grid, "");
        Styled(second, "height:30px");
        page.Layout();

        Assert.Equal(expected, Boxes(first, second));
    }

    /// <summary>
    /// CSS Grid §7.2.1: rows of a percentage in a grid with no height are first as tall as their content, 10 and
    /// 30px, and the grid with them. That is what they are a percentage of then: two of 50% are 20px each, and
    /// two of 75% are 30px each and reach out of the grid, which stays 40px tall. It was 60px tall.
    /// </summary>
    [Theory]
    [InlineData("50% 50%", "0,0,200,40 0,0,200,20 0,20,200,20")]
    [InlineData("75% 75%", "0,0,200,40 0,0,200,30 0,30,200,30")]
    public void Percentage_Rows_Leave_The_Grid_As_Tall_As_Its_Content(string rows, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-rows:" + rows);
        var first = Styled(grid, "");
        Styled(first, "height:10px");
        var second = Styled(grid, "");
        Styled(second, "height:30px");
        page.Layout();

        Assert.Equal(expected, Boxes(grid, first, second));
    }

    /// <summary>
    /// A percentage of an item is one of its area: <c>width: 50%</c> in a 100px column is 50px, where it was
    /// 100px, half of the grid, and <c>height: 100%</c> in a row 40px tall is 40px.
    /// </summary>
    [Fact]
    public void Percentages_Refer_To_The_Area()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, TwoColumns);
        var half = Styled(grid, "width:50%");
        Styled(half, "height:40px");
        var full = Styled(grid, "height:100%;display:flex;align-items:flex-end");
        var box = Styled(full, "width:20px;height:10px");
        page.Layout();

        Assert.Equal("0,0,50,40 100,0,100,40 100,30,20,10", Boxes(half, full, box));
    }

    /// <summary>
    /// Two rows share the 60px of a grid, 30px each, and an item in the second fills it with
    /// <c>height: 100%</c>, and with 50% half of it. With 100% it was as tall as the grid, and began where the
    /// content of the first row ended.
    /// </summary>
    [Theory]
    [InlineData("height:100%", 30)]
    [InlineData("height:50%", 15)]
    public void A_Percentage_Height_Is_One_Of_The_Row(string style, int height)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;height:60px");
        var first = Styled(grid, "");
        Styled(first, "width:40px;height:10px");
        var second = Styled(grid, style);
        Styled(second, "width:30px;height:10px");
        page.Layout();

        Assert.Equal($"0,0,200,30 0,30,200,{height}", Boxes(first, second));
    }

    /// <summary>
    /// CSS Grid §6.2: an item is held to its <c>min-width</c>, <c>max-width</c>, <c>min-height</c> and
    /// <c>max-height</c> in its area, 100 by 20px here, and one that they keep from filling it is at its start:
    /// at its left, or at its right in a grid whose text runs that way. The item filled its area, or was held to
    /// a percentage of the grid.
    /// </summary>
    [Theory]
    [InlineData("max-width:50px", "0,0,50,20", "150,0,50,20")]
    [InlineData("min-width:120px", "0,0,120,20", "80,0,120,20")]
    [InlineData("max-height:5px", "0,0,100,5", "100,0,100,5")]
    [InlineData("min-height:40px", "0,0,100,40", "100,0,100,40")]
    [InlineData("height:50%;min-height:15px", "0,0,100,15", "100,0,100,15")]
    [InlineData("max-width:50%", "0,0,50,20", "150,0,50,20")]
    [InlineData("width:20px;min-width:80%", "0,0,80,20", "120,0,80,20")]
    [InlineData("max-height:25%", "0,0,100,5", "100,0,100,5")]
    [InlineData("height:2px;min-height:75%", "0,0,100,15", "100,0,100,15")]
    public void An_Item_Is_Held_To_Its_Limits(string style, string ltr, string rtl)
    {
        foreach (var (direction, expected) in new[] { ("ltr", ltr), ("rtl", rtl) })
        {
            var page = new LayoutTestPage("800px");
            var grid = Styled(page.Block, $"{TwoColumns};grid-template-rows:20px;direction:{direction}");
            var item = Styled(grid, $"direction:{direction};{style}");
            Styled(item, "width:10px;height:10px");
            page.Layout();

            Assert.Equal((direction, expected), (direction, Boxes(item)));
        }
    }

    /// <summary>
    /// CSS Box Alignment §4.4: an item wider than its 60px column reaches out of it on the side its alignment
    /// leaves, or on both, 5px each, when it is centred, and with <c>safe</c> on none but the far one. The one
    /// beside it is 20px wide. A single column held both, and was as wide as the grid.
    /// </summary>
    [Theory]
    [InlineData("start", 0, 60)]
    [InlineData("left", 0, 60)]
    [InlineData("center", -5, 80)]
    [InlineData("end", -10, 100)]
    [InlineData("right", -10, 100)]
    [InlineData("safe end", 0, 100)]
    public void An_Item_Too_Wide_For_Its_Column_Reaches_Out_Of_It(string alignment, int left, int leftOfTheOther)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:120px;grid-template-columns:60px 60px;justify-items:" + alignment);
        var wide = Styled(grid, "display:flex");
        var inWide = Styled(wide, "width:70px;height:10px;flex:none");
        var other = Styled(grid, "");
        var inOther = Styled(other, "width:20px;height:10px");
        page.Layout();

        Assert.Equal($"{left},0,70,10 {left},0,70,10 {leftOfTheOther},0,20,10 {leftOfTheOther},0,20,10",
            Boxes(wide, inWide, other, inOther));
    }

    /// <summary>
    /// CSS Grid §10.2: with an <c>auto</c> margin beside it, such an item reaches out at the end of its column
    /// whatever its alignment, its left one in a grid whose text starts at the right.
    /// </summary>
    [Theory]
    [InlineData("margin-left:auto;margin-right:auto")]
    [InlineData("margin-left:auto")]
    [InlineData("margin-left:auto;justify-self:end")]
    [InlineData("margin-right:auto;justify-self:center")]
    public void An_Item_Too_Wide_For_Its_Auto_Margins_Is_At_The_Start(string style)
    {
        foreach (var (direction, left) in new[] { ("ltr", 0), ("rtl", 50) })
        {
            var page = new LayoutTestPage("800px");
            var grid = Styled(page.Block, $"display:grid;width:120px;grid-template-columns:60px 60px;direction:{direction}");
            var item = Styled(grid, $"direction:{direction};{style}");
            Styled(item, "width:70px;height:10px");
            page.Layout();

            Assert.Equal((direction, $"{left},0,70,10"), (direction, Boxes(item)));
        }
    }

    /// <summary>
    /// A fold that is closed by <c>grid-template-rows: 0fr</c>, and a side column by <c>0px 1fr</c>, hides the item
    /// in it with <c>overflow: hidden</c>: the item is as tall as the row, 0px, or as wide as the column. In the
    /// row it was 16px tall, with its line, and so was the row.
    /// </summary>
    [Theory]
    [InlineData("grid-template-rows:0fr", "0,0,200,0")]
    [InlineData("grid-template-rows:0px", "0,0,200,0")]
    [InlineData("grid-template-columns:0px 1fr", "0,0,0,32")]
    [InlineData("grid-template-columns:0fr 1fr", "0,0,0,32")]
    public void An_Item_Fills_An_Area_Of_No_Size(string tracks, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;" + tracks);
        var item = Styled(grid, "overflow:hidden");
        Words(Styled(item, ""), "aaa bbb");
        page.Layout();

        Assert.Equal(expected, Boxes(item));
    }

    /// <summary>
    /// The engine does not support <c>grid-template-areas</c>, and items placed by the names of areas would each
    /// go to the next free cell, a header to the column of a sidebar. So a grid with a flex container among them,
    /// or with text its column makes narrower, keeps them below one another. With names its templates give their
    /// lines, it has them where they belong.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:50px 1fr", "0,0,200,16 0,16,200,16 0,32,200,16")]
    [InlineData("grid-template-columns:120px 1fr", "0,0,200,16 0,16,200,16 0,32,200,16")]
    [InlineData("grid-template-columns:50px 1fr;grid-template-rows:auto auto", "0,0,200,16 0,16,200,16 0,32,200,16")]
    [InlineData("grid-template-columns:[header side] 50px [main] 1fr", "0,0,50,48 0,48,50,16 50,48,150,16")]
    public void Items_Placed_By_Unknown_Names_Stay_Below_One_Another(string tracks, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;" + tracks);
        var header = Styled(grid, "display:flex;grid-column:header");
        Words(Styled(header, ""), "aaaa bbbb cccc");
        var side = Styled(grid, "grid-column:side");
        Words(side, "aa");
        var main = Styled(grid, "grid-column:main");
        Words(main, "bb");
        page.Layout();

        Assert.Equal(expected, Boxes(header, side, main));
    }

    /// <summary>
    /// An item is as wide and as tall as its padding at least, 20px each way in an area of 5px.
    /// </summary>
    [Fact]
    public void An_Item_Has_Room_For_Its_Padding()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-columns:5px;grid-template-rows:5px");
        var item = Styled(grid, "padding-left:10px;padding-right:10px;padding-top:10px;padding-bottom:10px");
        page.Layout();

        Assert.Equal("0,0,20,20", Boxes(item));
    }

    /// <summary>
    /// So does an item 30px tall in a row of 20px. It was at the row's top, whatever its alignment.
    /// </summary>
    [Theory]
    [InlineData("start", 0)]
    [InlineData("center", -5)]
    [InlineData("end", -10)]
    [InlineData("safe center", 0)]
    public void An_Item_Too_Tall_For_Its_Row_Reaches_Out_Of_It(string alignment, int top)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:120px;grid-template-rows:20px;align-items:" + alignment);
        var item = Styled(grid, "");
        var child = Styled(item, "width:20px;height:30px");
        page.Layout();

        Assert.Equal($"0,{top},120,30 0,{top},20,30", Boxes(item, child));
    }

    /// <summary>
    /// CSS Grid §10.2: <c>auto</c> margins above and below an item take what its content leaves of its row,
    /// 20 of 30px, and it is not stretched. It filled the row.
    /// </summary>
    [Theory]
    [InlineData("margin-top:auto", 20)]
    [InlineData("margin-bottom:auto", 0)]
    [InlineData("margin-top:auto;margin-bottom:auto", 10)]
    public void Auto_Margins_Take_What_Is_Left_Of_The_Row(string margins, int top)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;grid-template-rows:30px");
        var item = Styled(grid, margins);
        var child = Styled(item, "width:20px;height:10px");
        page.Layout();

        Assert.Equal($"0,{top},200,10 0,{top},20,10", Boxes(item, child));
    }

    /// <summary>
    /// A grid whose tracks the engine does not size, as with <c>auto-fit</c>, with items on a common baseline or
    /// with a table in it, has its items in one column, and there they stand by their margins and alignment as
    /// in any other. Those placed there by <c>grid-area: 1 / 1</c>, as here, were at its left, and filled it with
    /// their <c>auto</c> margins.
    /// </summary>
    [Theory]
    [InlineData("margin-left:auto;margin-right:auto", "80,0,40,20")]
    [InlineData("margin-left:auto", "160,0,40,20")]
    [InlineData("margin-right:auto", "0,0,40,20")]
    [InlineData("justify-self:center", "80,0,40,20")]
    [InlineData("justify-self:end;margin-right:10px", "150,0,40,20")]
    public void An_Item_Is_Aligned_In_A_Column_That_Is_Not_Sized(string style, string expected)
    {
        foreach (string grid in (string[])["grid-template-columns:repeat(auto-fit,minmax(200px,1fr))", "align-items:baseline", "table"])
        {
            var page = new LayoutTestPage("800px");
            var gridBox = Styled(page.Block, "display:grid;width:200px;" + (grid == "table" ? "" : grid));
            var item = Styled(gridBox, "grid-area:1 / 1;" + style);
            Styled(item, "width:40px;height:20px");

            if (grid == "table")
                Style(Table(gridBox), "grid-area:1 / 1");

            page.Layout();
            Assert.Equal((grid, expected), (grid, Boxes(item)));
        }
    }

    /// <summary>
    /// <c>justify-items: legacy</c> says what <c>normal</c> does: the items fill their columns. They were as wide
    /// as their content in a grid whose columns are sized.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:none")]
    [InlineData("grid-template-columns:repeat(auto-fit,minmax(200px,1fr))")]
    public void Legacy_Alignment_Stretches_The_Items(string columns)
    {
        var page = new LayoutTestPage("800px");
        var item = Styled(Styled(page.Block, "display:grid;width:200px;justify-items:legacy;" + columns), "");
        Styled(item, "width:40px;height:10px");
        page.Layout();

        Assert.Equal("0,0,200,10", Boxes(item));
    }

    /// <summary>
    /// A template of one <c>auto</c> track changes nothing, in a grid with vertical text either: its two rows
    /// share the 90px the grid is wide. They were as wide as their lines, 16px.
    /// </summary>
    [Theory]
    [InlineData("grid-template-columns:none")]
    [InlineData("grid-template-columns:auto")]
    [InlineData("grid-template-rows:auto")]
    public void An_Auto_Template_Is_Like_None_In_A_Vertical_Grid(string template)
    {
        const string Vertical = "writing-mode:vertical-lr;";
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, Vertical + "display:grid;width:90px;height:50px;" + template);
        var first = Styled(grid, Vertical);
        Words(first, "aa");
        var second = Styled(grid, Vertical);
        Words(second, "bb");
        page.Layout();

        Assert.Equal("0,0,45,50 45,0,45,50", Boxes(first, second));
    }

    /// <summary>
    /// CSS Grid §5.2: a grid that is as wide as its content is as wide as its columns together, 40 and 30px,
    /// and the 5px between them. It was 40px wide, as its widest item, and what followed it in a flex row was
    /// drawn over its second column.
    /// </summary>
    [Theory]
    [InlineData("display:block", "float:left")]
    [InlineData("display:flex", "")]
    [InlineData("display:block;position:relative", "position:absolute")]
    [InlineData("display:block", "width:max-content")]
    [InlineData("display:block", "width:min-content")]
    public void A_Grid_Is_As_Wide_As_Its_Columns_Together(string container, string style)
    {
        var page = new LayoutTestPage("800px");
        var outer = Styled(page.Block, "width:300px;" + container);
        var grid = Styled(outer, "display:grid;grid-template-columns:auto auto;column-gap:5px;" + style);
        var first = Styled(grid, "");
        Styled(first, "width:40px;height:10px");
        var second = Styled(grid, "");
        Styled(second, "width:30px;height:10px");
        var after = Styled(outer, "width:10px;height:10px");
        page.Layout();

        Assert.Equal("0,0,75,10 0,0,40,10 45,0,30,10", Boxes(grid, first, second));

        if (container == "display:flex")
            Assert.Equal("75,0,10,10", Boxes(after));
    }

    /// <summary>
    /// A grid measures the columns its items add beside its template, too: with 56 and 16px of text beside a
    /// column of 50px it is 122px wide, and with <c>min-content</c> 98px. It was 50px wide, as its template, and
    /// the items reached out of it.
    /// </summary>
    [Theory]
    [InlineData("max-content", "", "0,0,122,16 0,0,50,16 50,0,56,16 106,0,16,16")]
    [InlineData("max-content", "grid-template-rows:auto", "0,0,122,16 0,0,50,16 50,0,56,16 106,0,16,16")]
    [InlineData("min-content", "", "0,0,98,32 0,0,50,32 50,0,32,32 82,0,16,32")]
    [InlineData("max-content", "grid-auto-columns:30px", "0,0,110,32 0,0,50,32 50,0,30,32 80,0,30,32")]
    public void A_Grid_Measures_Its_Implicit_Columns(string width, string style, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, $"display:grid;grid-template-columns:50px;grid-auto-flow:column;width:{width};{style}");
        List<CssBox> boxes = [grid];

        foreach (string text in (string[])["aa", "bbbb cc", "dd"])
        {
            boxes.Add(Styled(grid, ""));
            Words(boxes[^1], text);
        }

        page.Layout();

        Assert.Equal(expected, Boxes([.. boxes]));
    }

    /// <summary>
    /// A grid measures its text at its narrowest and at its widest: with words of 32 and 48px in one column
    /// and of 16px in the other, it is 64px wide with <c>min-content</c> and 104px with <c>max-content</c>.
    /// </summary>
    [Theory]
    [InlineData("min-content", "0,0,64,32 0,0,48,32 48,0,16,32")]
    [InlineData("max-content", "0,0,104,16 0,0,88,16 88,0,16,16")]
    public void A_Grid_Measures_The_Text_In_Its_Columns(string width, string expected)
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;grid-template-columns:auto auto;width:" + width);
        var first = Styled(grid, "");
        Words(first, "aaaa bbbbbb");
        var second = Styled(grid, "");
        Words(second, "cc");
        page.Layout();

        Assert.Equal(expected, Boxes(grid, first, second));
    }

    /// <summary>
    /// A table 20px tall is centred in a grid 60px tall, or at its bottom, and stays that tall. It was 40px
    /// tall, or 60px, by the distance it was moved.
    /// </summary>
    [Theory]
    [InlineData("start", 0)]
    [InlineData("center", 20)]
    [InlineData("end", 40)]
    public void A_Table_Moved_To_Its_Place_Keeps_Its_Height(string alignment, int top)
    {
        var page = new LayoutTestPage("800px");
        var table = Table(Styled(page.Block, "display:grid;width:200px;height:60px;align-items:" + alignment));
        page.Layout();

        Assert.Equal((top, 20), (table.Location.Y, table.ActualBottom - table.Location.Y));
    }

    /// <summary>
    /// A table is centred in its grid in each layout, where the grid is wide enough for the table's text to be
    /// sized with it, and where it is not and the text wraps. After the first of these, the second was not.
    /// </summary>
    [Fact]
    public void A_Table_Is_Centred_At_Each_Width()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;height:80px;align-items:center;grid-template-columns:1fr;grid-template-rows:1fr");
        var table = Styled(grid, "display:table");
        Words(Styled(Styled(table, "display:table-row"), "display:table-cell"), "aaa bbb");
        var tops = new List<string>();

        foreach (string width in (string[])["200px", "40px", "200px"])
        {
            grid.Width = width;
            page.Layout();
            tops.Add($"{table.Location.Y},{table.Size.Height}");
        }

        Assert.Equal(["32,16", "24,32", "32,16"], tops);
    }

    /// <summary>
    /// Two tables in a grid stand below one another. Centred, both were 40px down. A grid with tables in it
    /// does not make its rows share its height, or browsers would have these 15 and 65px down.
    /// </summary>
    [Fact]
    public void Tables_Stand_Below_One_Another()
    {
        var page = new LayoutTestPage("800px");
        var grid = Styled(page.Block, "display:grid;width:200px;height:100px;align-items:center");
        CssBox first = Table(grid), second = Table(grid);
        page.Layout();

        Assert.Equal((0, 20), (first.Location.Y, second.Location.Y));
    }

    /// <summary>A table in <paramref name="parent"/>, of one cell that holds a box of 20 by 20px.</summary>
    private static CssBox Table(CssBox parent)
    {
        var table = Styled(parent, "display:table");
        Styled(Styled(Styled(table, "display:table-row"), "display:table-cell"), "width:20px;height:20px");
        return table;
    }
}
