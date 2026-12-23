using System.Drawing;
using System.Text;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box that goes by its content is as wide as the columns of a table in it, which are as wide as the widest of their cells,
/// and with <c>table-layout: fixed</c> do not go by the content of the cells at all.
/// </summary>
/// <remarks>
/// <para>
/// A table was measured by the widest of its rows. With the widest cell of each column in another row, the box around it was too
/// narrow, and what came next covered the table: a flex item around the table of <see cref="Unbroken"/> was 104px wide and the
/// table 192px. And a line that does not wrap made a table wider whose cells are to cut it off.
/// </para>
/// <para>
/// The tables here are written as their text: <c>|</c> comes between the cells of a row and <c>/</c> between the rows,
/// and a cell can begin with a style of its own or an attribute, as <c>{width:60px}a</c> or <c>{colspan=2}a</c>. All
/// widths are Chromium 159's for the same markup, in a font of the same metrics: a character is 8px wide, and a line 16px
/// tall.
/// </para>
/// </remarks>
public sealed class MeasuredTableWidthTests
{
    /// <summary>Two columns whose widest cells are in different rows, 96px each on one line.</summary>
    private const string Columns = "aaaa aaaa aa|b/a|bbbb bbbb bb";

    private const string NoWrap = "white-space:nowrap";

    private const string Fixed = "table-layout:fixed;width:100%";

    private static readonly string Unbroken = Table(Columns, cells: NoWrap);

    /// <summary>Boxes around a table, <c>{0}</c>. The <c>div</c>s are what the tests look at.</summary>
    private static string Around(string kind) => kind switch
    {
        "float" => "<div style='float:left'>{0}</div>",
        "inline-block" => "<div style='display:inline-block'>{0}</div>",
        "positioned" => "<section style='display:block;position:relative'><div style='position:absolute'>{0}</div></section>",
        "flex item" => "<section style='display:flex'><div>{0}</div></section>",
        "cell" => "<section style='display:table'><section style='display:table-row'><div style='display:table-cell'>{0}</div></section></section>",
        "float in a cell" => "<section style='display:table'><section style='display:table-row'><section style='display:table-cell'><div style='float:left'>{0}</div></section></section></section>",
        "grid item" => "<section style='display:grid;justify-items:start'><div>{0}</div></section>",
        _ => $"<div style='width:{kind}'>{{0}}</div>",
    };

    /// <summary>The box is as wide as both columns, also where there is less room, and what comes next begins after
    /// them.</summary>
    [Theory]
    [InlineData("60px", "float")]
    [InlineData("60px", "inline-block")]
    [InlineData("60px", "positioned")]
    [InlineData("60px", "flex item")]
    [InlineData("60px", "cell")]
    [InlineData("60px", "fit-content")]
    [InlineData("500px", "min-content")]
    [InlineData("500px", "max-content")]
    [InlineData("500px", "float")]
    public void A_Box_Is_As_Wide_As_The_Columns_Of_The_Table_In_It(string room, string kind) =>
        Assert.Equal("0+192", Lay(room, Around(kind), Unbroken));

    /// <summary>What comes next begins after the table. It covered the second column.</summary>
    [Theory]
    [InlineData("<section style='display:flex'><div>{0}</div><div>side text that wraps</div></section>")]
    [InlineData("<section style='display:grid;grid-template-columns:auto 1fr'><div>{0}</div><div>side text that wraps</div></section>")]
    [InlineData("<section style='display:table'><section style='display:table-row'><div style='display:table-cell'>{0}</div><div style='display:table-cell'>side text that wraps</div></section></section>")]
    public void What_Comes_Next_Begins_After_The_Table(string around) =>
        Assert.Equal("0+192 192+108", Lay("300px", around, Unbroken));

    /// <summary>
    /// The least and the greatest width of a table: a column has those of the widest of its cells, or its length, and the
    /// spacing, the borders and the padding are around that.
    /// </summary>
    [Theory]
    [InlineData(Columns, "", "", 64, 192)]
    [InlineData(Columns, "", NoWrap, 192, 192)]
    [InlineData("aaaa aa", "", "", 32, 56)]
    [InlineData("aaaa aa|bb/cccccc|d/e|ffff gg", "", "", 80, 112)]
    [InlineData("{width:60px}a|b/c|{width:80px}d", "", "", 16, 140)]
    [InlineData("{width:60px}aaaaaaaaaa|b", "", "", 88, 88)]
    [InlineData("a|b/ccccc c|d", "border-spacing:4px", "", 60, 76)]
    [InlineData("a|b/ccccc c|d", "border-spacing:4px;padding:0 7px;border:3px solid", "", 80, 96)]
    [InlineData("a|b/ccccc c|d", "border-collapse:collapse", "border:4px solid", 60, 76)]
    [InlineData("a|b/ccccc c|d", "", "padding:0 5px", 68, 84)]
    [InlineData("{max-width:0}aaaaaaaa|b/cccc|d", "", "", 40, 40)]
    [InlineData("{min-width:50px}a|b/cccc|d", "", NoWrap, 58, 58)]
    [InlineData("a a|b/c|{min-width:50px}d", "", "", 58, 74)]
    [InlineData("{colspan=2}aaaa bbbb cccc|d/e|f|gg gg", "", "", 48, 152)]
    [InlineData("{colspan=2}aaaaaaaaaa/b|c", "", "", 80, 80)]
    [InlineData("{rowspan=2}aaaa aa|b/cccc cc", "", "", 64, 112)]
    [InlineData("{rowspan=2}aaaa aa|b/cccc cc|ddd", "", "", 88, 136)]
    [InlineData("{colspan=3}aa aa/b|{colspan=2}cccc cccc", "", "", 40, 80)]
    public void A_Column_Is_As_Wide_As_The_Widest_Of_Its_Cells(string rows, string table, string cells, int least, int greatest) =>
        AssertWidths(least, greatest, Table(rows, table, cells));

    /// <summary>
    /// A percentage for a column makes the table so wide that it holds the content of the column, or as wide as there is room,
    /// but not where a cell, a flex container or a grid is around it, however far.
    /// </summary>
    [Theory]
    [InlineData("{width:10%}ab", 160, 16)]
    [InlineData("{width:10%}ab|c", 160, 24)]
    [InlineData("{width:50%}ab|{width:25%}cd|efg", 96, 56)]
    [InlineData("{width:100%}ab|c", 900, 24)]
    public void A_Percentage_Widens_A_Table_Unless_It_Is_In_A_Cell_Or_An_Item(string rows, int width, int widthInAnItem)
    {
        foreach (string kind in (string[])["float", "inline-block", "positioned", "fit-content"])
            Assert.Equal($"{kind} 0+{width}", $"{kind} {Lay("900px", Around(kind), Table(rows))}");

        foreach (string kind in (string[])["flex item", "cell", "float in a cell", "grid item", "min-content"])
            Assert.Equal($"{kind} 0+{widthInAnItem}", $"{kind} {Lay("900px", Around(kind), Table(rows))}");
    }

    /// <summary>
    /// Columns of 60 and 80px share 100px of room, in a box as wide as its content as in a block. They kept their lengths
    /// there, as the box was measured by the widest row and could leave them less than browsers do.
    /// </summary>
    [Theory]
    [InlineData("float")]
    [InlineData("inline-block")]
    [InlineData("flex item")]
    [InlineData("cell")]
    [InlineData("100px")]
    public void Lengths_Of_Columns_Give_Way_In_Little_Room(string kind)
    {
        var block = Page("100px", Around(kind), Table("{width:60px}a|{width:80px}b"));

        Assert.Equal("100", Rounded(MarkupBoxes.Find(block, "u").Size.Width));
        Assert.Equal("43.2 56.8", string.Join(" ", InOrder(block, "b").Select(cell => Rounded(cell.Size.Width))));
    }

    /// <summary>
    /// A table with <c>table-layout: fixed</c> and a percentage for its width goes from the lengths of its columns up to
    /// all the room there is, or its <c>max-width</c>, whatever is in it. Its columns have those lengths from the first
    /// row alone.
    /// </summary>
    [Theory]
    [InlineData("aaaa bbbb cc|dd eee", Fixed, NoWrap, 0, null)]
    [InlineData("aaaa bbbb cc|dd eee", "table-layout:fixed;width:50%", NoWrap, 0, null)]
    [InlineData("aaaa bbbb cc|dd eee", "table-layout:fixed;width:calc(100% - 10px)", NoWrap, 0, null)]
    [InlineData("{width:60px}aaaa bbbb cc|dd", Fixed, NoWrap, 60, null)]
    [InlineData("{width:60px}aaaa bbbb cc|dd", Fixed, NoWrap + ";padding:0 9px", 78, null)]
    [InlineData("{width:30%}aaaa bbbb cc|{width:calc(50% + 20px)}dd", Fixed, NoWrap, 0, null)]
    [InlineData("a|b/{width:90px}c|d", Fixed, "", 0, null)]
    [InlineData("{min-width:70px}a|b", Fixed, "", 0, null)]
    [InlineData("aaaa bbbb cc|dd eee", Fixed + ";border-spacing:4px", NoWrap, 12, null)]
    [InlineData("aaaa bbbb cc|dd eee", Fixed + ";border:3px solid;padding:0 7px", NoWrap, 20, null)]
    [InlineData("aaaa bbbb cc|dd eee", Fixed + ";border-collapse:collapse", NoWrap + ";border:4px solid", 4, null)]
    [InlineData("aaaa bbbb cc|dd eee", Fixed + ";max-width:50%", NoWrap, 0, null)]
    [InlineData("aaaa bbbb cc|dd eee", Fixed + ";max-width:150px", NoWrap, 0, 150)]
    // Controls: under any other width, and without `table-layout`, the content counts or the width does.
    [InlineData("aaaa bbbb cc|dd eee", "table-layout:fixed", NoWrap, 144, 144)]
    [InlineData("aaaa bbbb cc|dd eee", "width:100%", NoWrap, 144, 144)]
    [InlineData("aaaa bbbb cc|dd eee", "table-layout:fixed;width:200px", NoWrap, 200, 200)]
    public void The_Content_Of_A_Fixed_Table_Does_Not_Count(string rows, string table, string cells, int least, int? greatest) =>
        AssertWidths(least, greatest, Table(rows, table, cells));

    /// <summary>A column element gives a fixed table its length as well, and a caption counts as one does in any table.</summary>
    [Theory]
    [InlineData("<s style='display:table-column;width:80px'></s><s style='display:table-column'></s>", 80)]
    [InlineData("<s style='display:table-caption;white-space:nowrap'>a caption that is long</s>", 176)]
    public void Column_Elements_And_Captions_Of_A_Fixed_Table_Do(string first, int least) =>
        AssertWidths(least, null, Table("aaaa bbbb cc|dd eee", Fixed, NoWrap, first));

    /// <summary>
    /// So a line that is cut off in such a table does not make the box around it any wider, nor does a short one leave it
    /// narrower: the box takes what "side" leaves of 300px. In the item of a flex row, the line pushed "side" to 392px.
    /// </summary>
    [Theory]
    [InlineData("<section style='display:flex'><div style='flex:1'>{0}</div><div>side</div></section>", "0+268 268+32")]
    [InlineData("<section style='display:flex'><div style='width:100%'>{0}</div><div style='flex:none'>side</div></section>", "0+268 268+32")]
    [InlineData("<section style='display:flex'><div>{0}</div><div>side</div></section>", "0+268 268+32")]
    [InlineData("<section style='display:table;width:100%'><section style='display:table-row'><div style='display:table-cell'>{0}</div><div style='display:table-cell'>side</div></section></section>", "0+268 268+32")]
    [InlineData("<section style='display:grid;grid-template-columns:1fr auto'><div>{0}</div><div>side</div></section>", "0+268 268+32")]
    [InlineData("<div style='float:left'>{0}</div>", "0+300")]
    [InlineData("<div style='display:inline-block'>{0}</div>", "0+300")]
    [InlineData("<div style='width:fit-content'>{0}</div>", "0+300")]
    [InlineData("<div style='float:left;max-width:200px'>{0}</div>", "0+200")]
    public void A_Fixed_Table_Takes_The_Room_That_Is_Left(string around, string widths)
    {
        Assert.Equal(widths, Lay("300px", around, Table("{overflow:hidden}some long text that does not fit in there at all|{width:50px}x", Fixed, NoWrap)));
        Assert.Equal(widths, Lay("300px", around, Table("ab|cd", Fixed)));
    }

    /// <summary>
    /// With a length for its width, such a table can be an item of a flex row itself, and shrinks where there is too little room
    /// for that: below the lines in its cells, down to the lengths of its columns. Here it is beside an item of 280px in 300px.
    /// </summary>
    [Theory]
    [InlineData("table-layout:fixed;width:200px", "aaaa bbbb cc dd ee", "175+125")]
    [InlineData("table-layout:fixed;width:80px", "aaaa bbbb cc", "233.3+66.7")]
    [InlineData("table-layout:fixed;width:calc(100px + 100px)", "aaaa bbbb cc dd ee", "175+125")]
    [InlineData("table-layout:fixed;width:200px", "{width:40px}aaaa bbbb cc|dd eee", "175+125")]
    [InlineData("table-layout:fixed;width:200px", "{width:150px}aaaa bbbb cc|dd eee", "150+150")]
    [InlineData("table-layout:fixed;width:200px;border-spacing:4px", "{width:150px}aaaa bbbb cc|dd eee", "138+162")]
    // Controls: without `table-layout` or without a width, the lines count.
    [InlineData("width:200px", "aaaa bbbb cc dd ee", "156+144")]
    [InlineData("table-layout:fixed", "aaaa bbbb cc dd ee", "156+144")]
    public void A_Fixed_Table_Of_A_Length_Shrinks_In_A_Flex_Row(string table, string rows, string place)
    {
        var block = Page("300px", "<section style='display:flex'><div style='width:280px'></div>{0}</section>", Table(rows, table, NoWrap));

        Assert.Equal(place, Place(block, MarkupBoxes.Find(block, "u")));
    }

    /// <summary>
    /// In a page without a width, which is laid out in 99,999px first, there is no end to the room, and a table goes by
    /// its content: one around a fixed one would be as wide as the page.
    /// </summary>
    [Theory]
    [InlineData("table-layout:fixed;width:100%", "ab|cd")]
    [InlineData("", "{width:100%}ab|cd")]
    public void In_A_Page_Without_A_Width_The_Content_Counts(string style, string rows)
    {
        var page = new LayoutTestPage("auto");
        page.Root.Size = new SizeF(99999, 0);
        MarkupBoxes.Add(page.Block, Around("cell").Replace("{0}", Table(rows, style)));
        page.Layout();

        Assert.Equal("32", Rounded(InOrder(page.Block, "div").First().Size.Width));
    }

    private static string Table(string rows, string style = "", string cells = "", string first = "")
    {
        var markup = new StringBuilder($"<u style='display:table;{style}'>{first}");

        foreach (string row in rows.Split('/'))
        {
            markup.Append("<i style='display:table-row'>");

            foreach (string cell in row.Split('|'))
            {
                string own = cell.StartsWith('{') ? cell[1..cell.IndexOf('}')] : "", text = own.Length > 0 ? cell[(own.Length + 2)..] : cell;
                string attribute = own.Contains('=') ? own.Replace("=", "='") + "'" : "";

                markup.Append($"<b {attribute} style='display:table-cell;{cells};{(attribute.Length > 0 ? "" : own)}'>{text}</b>");
            }

            markup.Append("</i>");
        }

        return markup.Append("</u>").ToString();
    }

    /// <summary>A box around the table is <paramref name="least"/> wide at least and <paramref name="greatest"/> at most,
    /// or as wide as its room.</summary>
    private static void AssertWidths(int least, int? greatest, string table)
    {
        Assert.Equal($"0+{least}", Lay("1000px", Around("min-content"), table));
        Assert.Equal($"0+{least}", Lay("0px", Around("float"), table));
        Assert.Equal($"0+{greatest ?? 1000}", Lay("1000px", Around("float"), table));
    }

    /// <summary>How far each <c>div</c> is from the left of the block, <paramref name="room"/> wide, and how wide it is,
    /// as <c>192+108</c>.</summary>
    private static string Lay(string room, string around, string table)
    {
        var block = Page(room, around, table);

        return string.Join(" ", InOrder(block, "div").Skip(1).Select(box => Place(block, box)));
    }

    private static string Place(CssBox block, CssBox box) => $"{Rounded(box.Location.X - block.ClientLeft)}+{Rounded(box.Size.Width)}";

    private static CssBox Page(string room, string around, string table)
    {
        var page = new LayoutTestPage(room);
        MarkupBoxes.Add(page.Block, around.Replace("{0}", table));
        page.Layout();
        return page.Block;
    }

    private static IEnumerable<CssBox> InOrder(CssBox box, string tag) =>
        MarkupBoxes.InDocumentOrder(box).Where(inner => inner.HtmlTag?.Name == tag);
}
