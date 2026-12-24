using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Sizing 3 §5.1: an item of a flex column with <c>fit-content</c>, <c>max-content</c> or <c>min-content</c> for its
/// <c>width</c> is as wide as its content, where the column stacks it and where it flexes it.
/// </summary>
/// <remarks>
/// <para>
/// A column stacks its items as inline-blocks, and the keyword was read as a length there, and came to 0: the text in such an
/// item wrapped after every word, and what was in it ran out of it. One that the column flexes is laid out again, as a block,
/// and has to come out as wide. <see cref="InlineBlockContentSizeTests"/> has the widths of both kinds of boxes in more or less
/// room, with padding, borders and limits.
/// </para>
/// <para>
/// Each column is 300px wide, and laid out four times: by <c>flex</c> and by <c>inline-flex</c>, as a <c>column</c> and as a
/// <c>column-reverse</c>. The tests give how far each item is from the left and the top of the column and how large it is, with
/// its lines of text or the boxes in it after that, as <c>0,0 32x32 ab/abcd</c>. "ab abcd" is 56px wide on one line, and
/// "abcd" 32px. All numbers are measured in Chromium 159.
/// </para>
/// </remarks>
public sealed class FlexColumnContentWidthTests
{
    private const string Text = "ab abcd";

    private const string Box = "<div style='width:30px;height:10px'></div>";

    /// <summary>Each keyword, with how wide it makes a box around <see cref="Text"/>, and the lines in that.</summary>
    private static readonly (string Keyword, int Width, string Lines)[] Widths =
        [("fit-content", 56, "ab abcd"), ("max-content", 56, "ab abcd"), ("min-content", 32, "ab/abcd")];

    /// <summary>An item of 10px that does not shrink, to come after the one that is tested.</summary>
    private static string Next => Item("height:10px;flex-shrink:0");

    [Fact]
    public void An_Item_Is_As_Wide_As_The_Text_In_It()
    {
        AssertItems("0,0 56x16 ab abcd, 0,16 300x10", "0,10 56x16 ab abcd, 0,0 300x10", "", Item("width:fit-content", Text), Next);
        AssertItems("0,0 56x16 ab abcd, 0,16 300x10", "0,10 56x16 ab abcd, 0,0 300x10", "", Item("width:max-content", Text), Next);
        AssertItems("0,0 32x32 ab/abcd, 0,32 300x10", "0,10 32x32 ab/abcd, 0,0 300x10", "", Item("width:min-content", Text), Next);
    }

    [Fact]
    public void An_Item_Is_As_Wide_As_The_Box_In_It()
    {
        foreach (var (keyword, _, _) in Widths)
            AssertItems("0,0 30x10(0,0 30x10), 0,10 300x10", "0,10 30x10(0,0 30x10), 0,0 300x10", "", Item($"width:{keyword}", Box), Next);
    }

    /// <summary>The column aligns it by that width. It was centred at 150px, as if it was 0px wide.</summary>
    [Theory]
    [InlineData("align-items:center", "", "122,0 56x16 ab abcd, 150,16 0x10", "134,0 32x32 ab/abcd, 150,32 0x10")]
    [InlineData("align-items:flex-end", "", "244,0 56x16 ab abcd, 300,16 0x10", "268,0 32x32 ab/abcd, 300,32 0x10")]
    [InlineData("", "align-self:center", "122,0 56x16 ab abcd, 0,16 300x10", "134,0 32x32 ab/abcd, 0,32 300x10")]
    public void The_Column_Aligns_It_By_That_Width(string column, string item, string onOneLine, string onTwo)
    {
        foreach (var (keyword, _, lines) in Widths)
        {
            foreach (string display in (string[])["flex", "inline-flex"])
            {
                AssertContent(lines == Text ? onOneLine : onTwo, $"display:{display};flex-direction:column;width:300px;{column}",
                    Item($"width:{keyword};{item}", Text), Next);
            }
        }
    }

    /// <summary>
    /// A column that is as wide as its content is as wide as such an item, and stretches the others to that. It was as wide
    /// before, by the text, with the item 0px wide in it.
    /// </summary>
    [Fact]
    public void The_Column_Is_As_Wide_As_It()
    {
        foreach (string column in (string[])["display:inline-flex", "display:flex;float:left", "display:flex;width:max-content"])
        {
            foreach (var (keyword, width, lines) in Widths)
            {
                int height = lines == Text ? 16 : 32;

                AssertContent($"0,0 {width}x{height} {lines}, 0,{height} {width}x10", $"flex-direction:column;{column}",
                    Item($"width:{keyword}", Text), Next);
            }

            AssertContent("0,0 30x10(0,0 30x10), 0,10 30x10", $"flex-direction:column;{column}", Item("width:fit-content", Box), Next);
        }
    }

    /// <summary>
    /// The column lays an item out again at the height it flexes it to, and the item keeps its width: where it grows into a
    /// <c>height</c> or a <c>min-height</c>, shrinks into a <c>max-height</c>, or has a <c>flex-basis</c>. Nor does
    /// <c>stretch</c> widen it, as its <c>width</c> is not <c>auto</c>.
    /// </summary>
    [Theory]
    [InlineData("height:100px", "flex-grow:1", 90)]
    [InlineData("height:100px", "flex-grow:1;align-self:stretch", 90)]
    [InlineData("height:100px", "flex-grow:1;flex-basis:0%;overflow:hidden", 90)]
    [InlineData("height:100px", "flex-grow:1;height:50%", 90)]
    [InlineData("min-height:100px", "flex-grow:1", 90)]
    [InlineData("max-height:20px", "min-height:0", 10)]
    [InlineData("height:20px", "overflow:hidden", 10)]
    [InlineData("", "flex-basis:40px", 40)]
    [InlineData("", "height:40px", 40)]
    [InlineData("", "min-height:40px", 40)]
    public void It_Keeps_Its_Width_Where_The_Column_Flexes_It(string column, string item, int height)
    {
        foreach (var (keyword, width, lines) in Widths)
        {
            AssertItems($"0,0 {width}x{height} {lines}, 0,{height} 300x10", $"0,10 {width}x{height} {lines}, 0,0 300x10", column,
                Item($"width:{keyword};{item}", Text), Next);
        }
    }

    /// <summary>
    /// So does one in a column that is stretched itself, by the row it is in, or that another column flexes: both lay the
    /// column out before they know its height.
    /// </summary>
    [Theory]
    [InlineData("display:flex;height:100px", "width:300px")]
    [InlineData("display:flex;flex-direction:column;height:100px", "flex-grow:1")]
    public void It_Keeps_Its_Width_In_A_Nested_Column(string container, string column)
    {
        foreach (var (keyword, width, lines) in Widths)
        {
            AssertContent($"0,0 300x100(0,0 {width}x90 {lines}, 0,90 300x10)", container,
                Item($"display:flex;flex-direction:column;{column}", Item($"width:{keyword};flex-grow:1", Text), Next));
        }
    }

    /// <summary>
    /// The limits of an item can be such keywords, too. They hold it at the height it has by its content, and at the one the
    /// column flexes it to.
    /// </summary>
    [Theory]
    [InlineData("width:10px;min-width:max-content", 56, "ab abcd")]
    [InlineData("width:10px;min-width:fit-content", 56, "ab abcd")]
    [InlineData("width:10px;min-width:min-content", 32, "ab/abcd")]
    [InlineData("width:200px;max-width:max-content", 56, "ab abcd")]
    [InlineData("width:200px;max-width:min-content", 32, "ab/abcd")]
    [InlineData("max-width:fit-content", 56, "ab abcd")]
    [InlineData("min-width:fit-content", 300, "ab abcd")]
    [InlineData("width:max-content;max-width:40px", 40, "ab/abcd")]
    [InlineData("width:min-content;min-width:50%", 150, "ab abcd")]
    [InlineData("width:min-content;min-width:max-content", 56, "ab abcd")]
    public void Its_Limits_Hold_It_At_Any_Height(string item, int width, string lines)
    {
        int height = lines == Text ? 16 : 32;

        AssertItems($"0,0 {width}x{height} {lines}", $"0,0 {width}x{height} {lines}", "", Item(item, Text));
        AssertItems($"0,0 {width}x90 {lines}, 0,90 300x10", $"0,10 {width}x90 {lines}, 0,0 300x10", "height:100px",
            Item(item + ";flex-grow:1", Text), Next);
    }

    /// <summary>
    /// Under size containment, the content of an item counts for nothing in its width (CSS Containment 2 §3.2), and it stays
    /// as wide as an empty one where the column flexes it. It was as wide as its text then: 56px, and 0px before.
    /// </summary>
    [Theory]
    [InlineData("contain:size", 0, "ab/abcd")]
    [InlineData("contain:strict", 0, "ab/abcd")]
    [InlineData("container-type:size", 0, "ab/abcd")]
    [InlineData("contain:size;padding:0 10px", 20, "ab/abcd")]
    [InlineData("contain:size;contain-intrinsic-width:45px", 45, "ab/abcd")]
    [InlineData("contain:size;contain-intrinsic-width:60px", 60, "ab abcd")]
    [InlineData("contain:size;min-width:50%", 150, "ab abcd")]
    public void An_Item_That_Contains_Its_Size_Keeps_Its_Width(string containment, int width, string lines)
    {
        foreach (var (keyword, _, _) in Widths)
        {
            string item = $"width:{keyword};{containment}";

            AssertItems($"0,0 {width}x0 {lines}, 0,0 300x10", $"0,10 {width}x0 {lines}, 0,0 300x10", "", Item(item, Text), Next);
            AssertItems($"0,0 {width}x90 {lines}, 0,90 300x10", $"0,10 {width}x90 {lines}, 0,0 300x10", "height:100px",
                Item(item + ";flex-grow:1", Text), Next);
            AssertItems($"0,0 {width}x40 {lines}, 0,40 300x10", $"0,10 {width}x40 {lines}, 0,0 300x10", "",
                Item(item + ";flex-basis:40px", Text), Next);
        }
    }

    private static string Item(string style, params string[] content) => $"<div style='{style}'>{string.Concat(content)}</div>";

    /// <summary>
    /// Lays out a column that is 300px wide unless <paramref name="style"/> says otherwise, by <c>flex</c> and by
    /// <c>inline-flex</c>, and compares its items with <paramref name="column"/> or, for a <c>column-reverse</c>, with
    /// <paramref name="reversed"/>.
    /// </summary>
    private static void AssertItems(string column, string reversed, string style, params string[] items)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            AssertContent(column, $"display:{display};flex-direction:column;width:300px;{style}", items);
            AssertContent(reversed, $"display:{display};flex-direction:column-reverse;width:300px;{style}", items);
        }
    }

    private static void AssertContent(string expected, string style, params string[] items) =>
        Assert.Equal($"{style}: {expected}", $"{style}: {Content(Lay(style, string.Concat(items)))}");

    /// <summary>
    /// Lays out a box around <paramref name="content"/>, in a block that is 300px wide. A second layout leaves everything as the
    /// first has it.
    /// </summary>
    private static CssBox Lay(string style, string content)
    {
        var page = new LayoutTestPage("300px");
        var box = MarkupBoxes.Add(page.Block, $"<div style='{style}'>{content}</div>");
        FlexGridItemBlockification.Generate(page.Root);

        page.Layout();
        string first = Content(box);
        page.Layout();
        Assert.Equal(first, Content(box));

        return box;
    }

    /// <summary>
    /// The boxes in <paramref name="container"/>, each with how far it is from the left and the top of its content box, how large
    /// it is, and its lines of text or the same for the boxes in it. A line has to start at the left of the box it is in.
    /// </summary>
    private static string Content(CssBox container) => string.Join(", ", Elements(container).Select(box =>
    {
        string place = $"{Rounded(box.Location.X - container.ClientLeft)},{Rounded(box.Location.Y - container.ClientTop)} "
            + $"{Rounded(box.Size.Width)}x{Rounded(box.ActualBottom - box.Location.Y)}";

        if (Elements(box).Any())
            return $"{place}({Content(box)})";

        var lines = MarkupBoxes.WordsIn(box).Where(word => !word.IsSpaces).GroupBy(word => word.Top).ToArray();
        Assert.All(lines, line => Assert.Equal(box.ClientLeft, line.First().Left, 1));
        return $"{place} {string.Join("/", lines.Select(line => string.Join(" ", line.Select(word => word.Text))))}".TrimEnd();
    }));

    /// <summary>The boxes of the elements in <paramref name="box"/>, also those that are in an anonymous one.</summary>
    private static IEnumerable<CssBox> Elements(CssBox box) =>
        box.Boxes.SelectMany(child => child.HtmlTag is null ? Elements(child) : [child]);
}
