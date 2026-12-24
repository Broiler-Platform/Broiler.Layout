using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A flex row that is as wide as its content counts an item with a length for its <c>flex-basis</c> as wide as that makes
/// it, where the item cannot flex from there to the width it asks for (CSS Flexbox §9.9.1).
/// </summary>
/// <remarks>
/// <para>
/// It counted what the item asks for, by its <c>width</c> or else by its content, whatever the basis. The items were laid
/// out by the basis all the same, and ran out of the row and of the box around it, or left some of it empty.
/// </para>
/// <para>
/// A character is 8px wide, and a line 16px tall. The row has two items, the one a test gives and one with the text "aaaa",
/// 32px wide, unless the test says otherwise. A content like <c>40x20</c> is not a text, but makes the item an image of that
/// natural size. All widths are Chromium 159's.
/// </para>
/// </remarks>
public sealed class FlexRowBasisWidthTests
{
    /// <summary>
    /// What is around the row, from the outside in, and at last the row itself. The first box is as wide as its content in
    /// each, and the row as wide as that.
    /// </summary>
    private static readonly string[] Places =
    [
        "float:left > display:flex",
        "float:right;display:flex",
        "display:inline-block > display:flex",
        "display:inline-flex",
        "position:absolute > display:flex",
        "position:absolute;display:flex",
        "display:table > display:table-row > display:table-cell > display:flex",
        "display:inline-table > display:table-row > display:table-cell > display:flex",
        "display:inline-grid > display:flex",
        "width:max-content > display:flex",
        "width:min-content;display:flex",
        "width:fit-content;display:flex",
        "display:inline-flex > display:flex",
        "display:inline-flex;flex-direction:column > display:flex",
    ];

    /// <summary>
    /// An item that cannot shrink from its basis to what it asks for, or grow to it, counts as wide as the basis makes it. The
    /// first five made the row 40, 48, 48, 58 and 52px wide, and the sixth 64px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 50px", "a", 82)]
    [InlineData("flex:1 0 100px", "aa", 132)]
    [InlineData("flex:none;flex-basis:100px", "aa", 132)]
    [InlineData("flex:0 0 100px;padding:0 5px", "aa", 142)]
    [InlineData("width:20px;flex:0 0 100px", "aa", 132)]
    [InlineData("flex:0 0 10px;min-width:0", "aaaa", 42)]
    [InlineData("flex:0 1 10px;min-width:0", "aaaa", 42)]
    [InlineData("flex:0 0 0;min-width:0", "aaaa", 32)]
    [InlineData("width:100px;flex:0 0 20px;min-width:0", "aaaa", 52)]
    [InlineData("flex:0.5 0 100px", "aa", 132)]
    [InlineData("flex:0 0 5em", "aa", 112)]
    [InlineData("flex:0 0 calc(10px + 2em)", "a", 74)]
    public void An_Item_That_Cannot_Flex_To_Its_Content_Counts_By_Its_Basis(string item, string content, double width) =>
        AssertWidth(width, item, content);

    /// <summary>The basis measures the box that <c>box-sizing</c> names, and the margins come on top of it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 100px;padding:0 5px;box-sizing:border-box", "aa", 132)]
    [InlineData("flex:0 0 8px;padding:0 5px;box-sizing:border-box;min-width:0", "aaaa", 42)]
    [InlineData("flex:0 0 100px;border:3px solid", "aa", 138)]
    [InlineData("flex:0 0 100px;margin:0 7px", "aa", 146)]
    [InlineData("flex:0 0 100px;margin:0 -7px", "aa", 118)]
    [InlineData("flex:0 0 100px;margin:0 auto", "aa", 132)]
    public void The_Padding_Borders_And_Margins_Of_The_Item_Count(string item, string content, double width) =>
        AssertWidth(width, item, content);

    /// <summary>
    /// The item is held to its limits, as where the row is laid out: with an <c>auto</c> minimum it is as wide as its longest
    /// word at the least, or as its own <c>width</c>, unless it scrolls.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 100px;max-width:70px", "aa", 102)]
    [InlineData("flex:0 0 10px;min-width:20px", "aaaa", 52)]
    [InlineData("flex:0 0 10px;overflow:hidden", "aaaa", 42)]
    [InlineData("width:100px;flex:0 0 20px", "aaaa", 64)]
    [InlineData("width:max-content;flex:0 0 20px", "aaaa aa", 64)]
    [InlineData("width:max-content;flex:0 0 50px", "aaaa aa", 82)]
    public void The_Limits_Of_The_Item_Hold_The_Width_Of_Its_Basis(string item, string content, double width) =>
        AssertWidth(width, item, content);

    /// <summary>
    /// Control, which passes before and after: an item counts by its <c>width</c> or its content where it can flex to that,
    /// by any factor, and where its basis is no length. In the others, its limits leave it no other width.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("", "aa", 48)]
    [InlineData("width:50px;flex-shrink:0", "aa", 82)]
    [InlineData("flex:none", "aa", 48)]
    [InlineData("flex:1", "aa", 48)]
    [InlineData("flex:1 1 100px", "aa", 48)]
    [InlineData("flex:0 1 100px", "aa", 48)]
    [InlineData("flex:0 0.5 100px", "aa", 48)]
    [InlineData("width:20px;flex:0 1 100px", "aa", 52)]
    [InlineData("flex:1 0 10px;min-width:0", "aaaa", 64)]
    [InlineData("width:100px;flex:0 0 content", "aa", 132)]
    [InlineData("flex:0 0 10px", "aaaa", 64)]
    [InlineData("flex:0 0 10px;min-width:max-content", "aaaa", 64)]
    [InlineData("flex:0 0 100px;max-width:max-content", "aa", 48)]
    [InlineData("flex:0 0 10px;min-width:45px", "aaaa", 77)]
    [InlineData("flex:0 0 100px;min-width:120px;max-width:80px", "aa", 152)]
    public void Control_An_Item_That_Can_Flex_To_Its_Content_Counts_By_That(string item, string content, double width) =>
        AssertWidth(width, item, content);

    /// <summary>A gap between the two adds to the row, but one in percent is nothing while the row is measured.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("gap:10px", "flex:0 0 50px", "a", 92)]
    [InlineData("gap:10px", "flex:0 0 10px;min-width:0", "aaaa", 52)]
    [InlineData("column-gap:1em", "flex:0 0 50px", "a", 98)]
    [InlineData("gap:10%", "flex:0 0 50px", "a", 82)]
    [InlineData("padding:0 9px;border:1px solid", "flex:0 0 50px", "a", 102)]
    public void A_Gap_And_The_Padding_Of_The_Row_Add_To_It(string row, string item, string content, double width) =>
        AssertWidth(width, item, content, row);

    /// <summary>
    /// A percentage is one of the width being measured. In a <c>width</c> it counts as <c>auto</c>, in a <c>max-width</c> as
    /// <c>none</c>, and in a <c>min-width</c>, a margin or a padding as nothing, and the basis counts as before.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:50%;flex:0 0 100px", "aa", 132)]
    [InlineData("flex:0 0 100px;max-width:50%", "aa", 132)]
    [InlineData("flex:0 0 100px;max-width:calc(50% + 10px)", "aa", 132)]
    [InlineData("flex:0 0 10px;min-width:50%", "aaaa", 42)]
    [InlineData("flex:0 0 100px;margin:0 10%", "aa", 132)]
    [InlineData("flex:0 0 100px;padding:0 10%", "aa", 132)]
    public void A_Percentage_Beside_The_Basis_Holds_Nothing(string item, string content, double width) =>
        AssertWidth(width, item, content);

    /// <summary>
    /// Control, which passes before and after: a percentage in the basis counts as <c>auto</c>, and the item by its
    /// <c>width</c> or its content. In the last, that is less than the pixels in the <c>min-width</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 50%", "aa", 48)]
    [InlineData("flex:1 0 100%", "aa", 48)]
    [InlineData("flex:none;flex-basis:100%", "aa", 48)]
    [InlineData("flex:0 0 100%;padding:0 5px", "aa", 58)]
    [InlineData("width:20px;flex:0 0 100%", "aa", 52)]
    [InlineData("width:100px;flex:0 0 10%", "aa", 132)]
    [InlineData("flex:0 0 10%;min-width:0", "aaaa", 64)]
    [InlineData("flex:0 0 calc(50% + 10px)", "aa", 48)]
    [InlineData("flex:0 0 min(100px, 50%)", "aa", 48)]
    [InlineData("flex:0 0 10px;min-width:calc(10% + 60px)", "aaaa", 92)]
    public void Control_A_Percentage_In_The_Basis_Counts_As_Auto(string item, string content, double width) =>
        AssertWidth(width, item, content);

    /// <summary>
    /// Images count by their basis, too. Their automatic minimum is their natural width, or where they have a height, the
    /// width that gives them by their ratio.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 50px", 82)]
    [InlineData("flex:1 0 100px", 132)]
    [InlineData("flex:none;flex-basis:100px", 132)]
    [InlineData("flex:0 0 100px;padding:0 5px", 142)]
    [InlineData("flex:0 0 100px;padding:0 5px;box-sizing:border-box", 132)]
    [InlineData("width:20px;flex:0 0 100px", 132)]
    [InlineData("width:50%;flex:0 0 100px", 132)]
    [InlineData("height:10px;flex:0 0 100px", 132)]
    [InlineData("max-width:100%;flex:0 0 100px", 132)]
    [InlineData("flex:0 0 10px;min-width:0", 42)]
    [InlineData("flex:0 0 10px;overflow:hidden", 42)]
    [InlineData("width:100px;flex:0 0 10px", 72)]
    [InlineData("width:100px;height:40px;flex:0 0 10px", 112)]
    public void An_Image_Counts_By_Its_Basis(string item, double width) => AssertWidth(width, item, "40x20");

    /// <summary>
    /// Control, which passes before and after: these count by their natural width, or by their height or their ratio, as they
    /// can flex to that or have it for their minimum, or by their limits.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:1", 72)]
    [InlineData("flex:1 1 100px", 72)]
    [InlineData("flex:0 1 100px", 72)]
    [InlineData("flex:0 0 50%", 72)]
    [InlineData("flex:0 0 10px", 72)]
    [InlineData("height:10px;flex:0 0 5px", 52)]
    [InlineData("height:40px;flex:0 0 10px", 112)]
    [InlineData("height:40px;flex:0 0 60px", 112)]
    [InlineData("min-height:40px;flex:0 0 5px", 112)]
    [InlineData("max-height:10px;flex:0 0 5px", 52)]
    [InlineData("aspect-ratio:1;flex:0 0 10px", 72)]
    [InlineData("max-width:30px;flex:0 0 100px", 62)]
    [InlineData("min-width:50px;flex:0 0 10px", 82)]
    public void Control_An_Image_That_Has_Its_Own_Width_Counts_By_That(string item, double width) =>
        AssertWidth(width, item, "40x20");

    /// <summary>
    /// A percentage for the width of an image counts as <c>auto</c>, too, with a basis and without one. With one there or in
    /// its <c>max-width</c>, the image can be as narrow as the row makes it, and adds nothing to it at min-content, unless it
    /// cannot shrink from its basis or its <c>width</c>. It counted by what the percentage came to in the room of the row, in
    /// 500px 250px for <c>width: 50%</c>, and at min-content not less than with its natural width. The last four rows are
    /// controls, which pass before and after.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:50%", 72, 32, 60)]
    [InlineData("width:100%", 72, 32, 60)]
    [InlineData("width:50%;height:40px", 112, 32, 60)]
    [InlineData("width:50%;padding:0 5px", 82, 42, 60)]
    [InlineData("width:50%;flex:0 1 100px", 72, 32, 60)]
    [InlineData("width:100%;flex:1 0 0", 72, 32, 60)]
    [InlineData("width:50%;flex:0 0 10px", 72, 72, 72)]
    [InlineData("max-width:100%", 72, 32, 60)]
    [InlineData("max-width:100%;flex:0 1 100px", 72, 32, 60)]
    [InlineData("width:100px;max-width:100%", 132, 32, 60)]
    [InlineData("width:50%;min-width:max-content", 72, 72, 72)]
    [InlineData("width:100%;min-width:min-content;flex:0 1 100px", 72, 72, 72)]
    [InlineData("width:100px;max-width:100%;flex:none", 132, 132, 132)]
    [InlineData("min-width:max-content;max-width:100%", 72, 72, 72)]
    [InlineData("height:40px;max-width:80px", 112, 112, 112)]
    [InlineData("width:100px", 132, 132, 132)]
    public void An_Image_With_A_Percentage_Gives_Way_To_The_Row(string item, double maxContent, double minContent, double in60) =>
        AssertWidths([maxContent, minContent, in60], item, "40x20");

    /// <summary>So it does in a table cell with 60px of room, which was as wide as the image and the text, 132px.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("max-width:100%")]
    [InlineData("max-width:100%;flex:0 1 200px")]
    [InlineData("width:100px;max-width:100%")]
    public void So_It_Does_In_A_Table_Cell(string item)
    {
        var table = Lay("display:table > display:table-row > display:table-cell > display:flex", "60px", "",
            (item, "100x50"), ("", "aaaa"));

        Assert.Equal(60, table.Size.Width, 1);
    }

    /// <summary>Beside an image it is the same as beside a text.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 50px", "a", "", 90)]
    [InlineData("flex:0 0 10px;min-width:0", "aaaa", "", 50)]
    [InlineData("flex:0 0 100px", "40x20", "flex:0 0 10px;min-width:0", 110)]
    public void An_Item_Counts_By_Its_Basis_Beside_An_Image(string item, string content, string image, double width) =>
        AssertWidth(width, item, content, second: (image, "40x20"));

    /// <summary>
    /// Control, which passes before and after: an <c>&lt;iframe&gt;</c> is 300px wide by itself, by the default style of
    /// Broiler.HTML, and that is its automatic minimum, though there is nothing in it to measure.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("width:300px;flex:0 0 100px", 332)]
    [InlineData("width:300px;flex:none", 332)]
    public void Control_An_Iframe_Counts_By_Its_Own_Width(string item, double width) => AssertWidth(width, item, "iframe");

    /// <summary>
    /// An item can be narrower than what is in it, and a table cell around the row, or a column of a grid, is no wider for
    /// that. The cell takes the longest word in it for its minimum, 80px here, and the image, and the column a line that does
    /// not wrap, 96px, but not those in such an item.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 10px;min-width:0", "aaaaaaaaaa", 42)]
    [InlineData("flex:0 0 10px;overflow:hidden", "aaaaaaaaaa", 42)]
    [InlineData("flex:0 0 10px;min-width:0", "100x50", 42)]
    [InlineData("flex:0 0 40px;min-width:0;white-space:nowrap", "aaaa bb aaaa", 72)]
    public void An_Item_Narrower_Than_Its_Content_Counts_By_Its_Basis(string item, string content, double width) =>
        AssertWidth(width, item, content);

    /// <summary>
    /// An item with a line that does not wrap, 56px here, asks for that at the least, and not only for its longest word, and so
    /// does its automatic minimum. The last row is a control, which passes before and after: there it is the item's
    /// <c>width</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 100px;white-space:nowrap", 132)]
    [InlineData("flex:0 1 100px;white-space:nowrap", 88)]
    [InlineData("flex:0 0 10px;white-space:nowrap", 88)]
    [InlineData("flex:0 0 10px;white-space:pre", 88)]
    [InlineData("width:50px;flex:0 0 10px;white-space:nowrap", 82)]
    public void A_Line_That_Does_Not_Wrap_Is_The_Least_An_Item_Counts(string item, double width) =>
        AssertWidth(width, item, "aaaa bb");

    /// <summary>
    /// Text that can wrap asks for 56px on one line, and for 32px at the least. What the item can flex to is taken for each of
    /// the two by itself, so the row can count by its basis in one and not in the other. In 60px of room, it is as wide as at
    /// its min-content where that is more.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 40px", 72, 72)]
    [InlineData("flex:0 1 40px", 72, 64)]
    [InlineData("flex:1 0 40px", 88, 72)]
    [InlineData("flex:0 0 100px", 132, 132)]
    [InlineData("flex:1 0 100px", 132, 132)]
    [InlineData("flex:0 0 10px", 64, 64)]
    [InlineData("flex:0 1 40px;min-width:0", 72, 64)]
    [InlineData("width:100px;flex:0 0 40px", 72, 72)]
    [InlineData("width:100px;flex:0 1 40px", 72, 72)]
    [InlineData("width:20px;flex:0 0 10px;min-width:max-content", 88, 88)]
    [InlineData("width:20px;flex:0 0 100px;max-width:max-content", 88, 88)]
    [InlineData("flex:0 0 100px;max-width:min-content", 64, 64)]
    public void The_Basis_Counts_At_Min_Content_And_At_Max_Content(string item, double maxContent, double minContent) =>
        AssertWidths([maxContent, minContent, minContent], item, "aaaa bb");

    /// <summary>
    /// Control, which passes before and after: the text of these items counts, also at min-content, where the specification
    /// would hold those that cannot shrink to all of it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("")]
    [InlineData("flex:none")]
    [InlineData("flex:1")]
    [InlineData("flex:1 1 40px")]
    [InlineData("flex:0 1 100px")]
    [InlineData("flex:1 0 10px")]
    [InlineData("flex:0 0 content")]
    [InlineData("flex:0 0 max-content")]
    [InlineData("flex:0 0 50%")]
    public void Control_Any_Other_Item_Counts_By_Its_Text(string item) => AssertWidths([88, 64, 64], item, "aaaa bb");

    /// <summary>
    /// A row that wraps is as wide as its widest item at min-content, whatever their bases, and no narrower at max-content. In
    /// 60px of room it takes those. The third row is a control, which passes before and after.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 100px", "", 132, 32, 60)]
    [InlineData("flex:1 0 100px", "", 132, 32, 60)]
    [InlineData("flex:0 1 100px", "", 88, 32, 60)]
    [InlineData("flex:0 0 10px;min-width:0", "", 42, 32, 42)]
    [InlineData("flex:0 0 10px;min-width:0", "margin-left:-60px", 32, 32, 32)]
    public void A_Row_That_Wraps_Counts_The_Basis_At_Max_Content_Alone(
        string item, string second, double maxContent, double minContent, double in60) =>
        AssertWidths([maxContent, minContent, in60], item, "aaaa bb", "flex-wrap:wrap", (second, "aaaa"));

    /// <summary>
    /// The items are as wide as before, and side by side in the row. The second one stuck out of it by 42px, or left 22px of
    /// it empty.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 50px", "a", 50)]
    [InlineData("flex:0 0 10px;min-width:0", "aaaa", 10)]
    [InlineData("flex:0 0 100px", "40x20", 100)]
    public void The_Items_Fill_The_Row(string item, string content, double width)
    {
        foreach (string place in Places)
        {
            var row = Row(Lay(place, "60px", "", (item, content), ("", "aaaa")));

            Assert.Equal((0, width), Place(row, row.Boxes[0]));
            Assert.Equal((width, 32), Place(row, row.Boxes[1]));
            Assert.Equal(width + 32, row.Size.Width, 1);
        }
    }

    /// <summary>
    /// The layout of the row gives an item the width it counts with. It took <c>calc(10px</c> for the basis of the first two,
    /// and 0 for the maximum of the next two, which were as wide as their longest word, 8px and 32px, and the images shrank to
    /// their natural width, 40px, which is not the one that their height gives them.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("200px", "flex:0 0 calc(10px + 2em)", "a", 42)]
    [InlineData("200px", "flex:0 0 calc(50% - 10px)", "a", 90)]
    [InlineData("200px", "flex:0 0 100px;max-width:max-content", "aaaa bb", 56)]
    [InlineData("200px", "flex:0 0 100px;max-width:fit-content", "aaaa bb", 56)]
    [InlineData("200px", "height:40px;flex:0 0 10px", "40x20", 80)]
    [InlineData("200px", "width:100px;height:40px;flex:0 0 10px", "40x20", 80)]
    [InlineData("200px", "min-height:40px;flex:0 0 5px", "40x20", 80)]
    [InlineData("10px", "height:40px", "40x20", 80)]
    [InlineData("10px", "min-height:40px", "40x20", 80)]
    [InlineData("10px", "width:50px;height:40px", "40x20", 50)]
    public void An_Item_Is_As_Wide_As_It_Counts(string rowWidth, string item, string content, double width)
    {
        var row = Lay($"display:flex;width:{rowWidth}", "500px", "", (item, content), ("flex:none", "aaaa"));

        Assert.Equal((0, width), Place(row, row.Boxes[0]));
        Assert.Equal((width, 32), Place(row, row.Boxes[1]));
    }

    /// <summary>
    /// A row in an item of another adds up in the same way, and is the least that item can be, whatever its own basis, but
    /// not with <c>min-width: 0</c>. The items in it are 50 and 16px wide. The outer row was 56px wide.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:flex", 66)]
    [InlineData("display:flex;flex:0 0 40px", 66)]
    [InlineData("display:flex;flex:0 0 100px", 100)]
    [InlineData("display:flex;flex:0 0 40px;min-width:0", 40)]
    public void A_Row_In_An_Item_Adds_Up_In_The_Same_Way(string item, double width)
    {
        var page = new LayoutTestPage("500px");
        var row = MarkupBoxes.Add(page.Block,
            $"<div style='display:inline-flex'><div style='{item}'><div style='flex:0 0 50px'>a</div><div>aa</div></div><div>aaaa</div></div>");
        page.Layout();

        Assert.Equal((0, width), Place(row, row.Boxes[0]));
        Assert.Equal(width + 32, row.Size.Width, 1);
    }

    /// <summary>
    /// A table is as wide as its cells need at the least, 32px, also with <c>min-width: 0</c>, and a grid as wide as its
    /// columns, 70px, whatever runs out of those. The second and third rows are controls, which pass before and after.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("display:table;flex:0 0 10px;min-width:0", "<div style='display:table-row'><div style='display:table-cell'>aaaa bb</div></div>", 64)]
    [InlineData("display:grid;grid-template-columns:30px 40px;flex:0 0 10px", "", 102)]
    [InlineData("display:grid;grid-template-columns:30px 40px;flex:0 0 10px;white-space:nowrap", "<div>aaaa aaaa aaaa</div>", 102)]
    [InlineData("display:grid;grid-template-columns:30px 40px;flex:0 0 100px", "", 132)]
    public void A_Table_And_A_Grid_Count_With_Their_Columns(string item, string content, double width)
    {
        var page = new LayoutTestPage("500px");
        var row = MarkupBoxes.Add(page.Block,
            $"<div style='display:inline-flex'><div style='{item}'>{content}</div><div>aaaa</div></div>");
        page.Layout();

        Assert.Equal(width, row.Size.Width, 1);
    }

    /// <summary>
    /// The items of a row with vertical text are below one another, and the basis is a height of theirs. The last row is a
    /// control, which passes before and after.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex:0 0 50px", "a", 82)]
    [InlineData("flex:1 0 100px", "aa", 132)]
    [InlineData("height:20px;flex:0 0 100px", "aa", 132)]
    [InlineData("flex:0 0 10px;min-height:0", "aaaa", 42)]
    [InlineData("flex:0 1 100px", "aa", 48)]
    public void The_Basis_Counts_In_The_Height_Of_A_Row_With_Vertical_Text(string item, string content, double height)
    {
        const string vertical = "writing-mode:vertical-rl;";

        foreach (string row in (string[])["display:inline-flex", "display:flex", "float:left;display:flex"])
        {
            var laidOut = Lay(vertical + row, "500px", "", (vertical + item, content), (vertical, "aaaa"));

            Assert.Equal($"{row}: 16x{height}", $"{row}: {Rounded(laidOut.Size.Width)}x{Rounded(laidOut.ActualBottom - laidOut.Location.Y)}");
        }
    }

    /// <summary>
    /// The basis is zoomed with the item, as its content is, and counts so. The last two rows are controls, which pass before
    /// and after, by the zoomed content.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("zoom:2", "flex:0 0 50px", "a", 164)]
    [InlineData("", "flex:0 0 50px;zoom:2", "a", 132)]
    [InlineData("", "flex:0 0 3em;zoom:2", "a", 128)]
    [InlineData("", "flex:0 0 10px;min-width:0;zoom:2", "aaaa", 52)]
    [InlineData("", "flex:0 0 10px;zoom:2", "aaaa", 96)]
    [InlineData("", "flex:0 0 10px;zoom:2", "40x20", 112)]
    public void The_Basis_Is_Zoomed(string row, string item, string content, double width)
    {
        bool before = NativeZoom.Enabled;
        NativeZoom.Enabled = true;

        try
        {
            var laidOut = Lay("display:inline-flex", "500px", row, scalesFont: true, (item, content), ("", "aaaa"));
            Assert.Equal(width, laidOut.Size.Width, 1);
        }
        finally
        {
            NativeZoom.Enabled = before;
        }
    }

    /// <summary>
    /// Asserts how wide the first box is in each of the places, in 500px and in 60px of room, where what is in the row can
    /// not wrap and it is as wide in both.
    /// </summary>
    private static void AssertWidth(
        double expected, string item, string content, string row = "", (string Style, string Content)? second = null)
    {
        foreach (string place in Places)
        {
            foreach (string room in (string[])["500px", "60px"])
            {
                var box = Lay(place, room, row, (item, content), second ?? ("", "aaaa"));
                Assert.Equal($"{place} in {room}: {Rounded(expected)}", $"{place} in {room}: {Rounded(box.Size.Width)}");
            }
        }
    }

    /// <summary>Asserts how wide the row is at max-content, at min-content, and as a float in 60px of room.</summary>
    private static void AssertWidths(
        double[] expected, string item, string content, string row = "", (string Style, string Content)? second = null)
    {
        (string Place, string Room)[] rows = [("width:max-content", "500px"), ("width:min-content", "500px"), ("float:left", "60px")];

        Assert.Equal(expected, rows.Select(box =>
            Math.Round(Lay($"{box.Place};display:flex", box.Room, row, (item, content), second ?? ("", "aaaa")).Size.Width, 1)));
    }

    /// <summary>Lays out a row with these items in a place, and returns the first box of that.</summary>
    private static CssBox Lay(string place, string room, string row, params (string Style, string Content)[] items) =>
        Lay(place, room, row, scalesFont: false, items);

    private static CssBox Lay(
        string place, string room, string row, bool scalesFont, params (string Style, string Content)[] items)
    {
        var page = new LayoutTestPage(room, scalesFont);
        var box = page.Block;

        foreach (string style in place.Split(" > "))
            box = Styled(box, style);

        Style(box, row);

        foreach (var (style, content) in items)
            Add(box, style, content);

        // As the host prepares the page.
        FlexGridItemBlockification.Generate(page.Root);
        page.Layout();

        return page.Block.Boxes[0];
    }

    /// <summary>The row in <paramref name="box"/>, or that itself.</summary>
    private static CssBox Row(CssBox box) => box.Boxes.Count == 1 ? Row(box.Boxes[0]) : box;

    /// <summary>
    /// Adds an item to <paramref name="row"/>: a block with a text, or if its content is the size of one, an image, which is
    /// block-level as an item, or an empty <c>iframe</c>.
    /// </summary>
    private static void Add(CssBox row, string style, string content)
    {
        if (content == "iframe")
        {
            Tagged(row, content, style);
            return;
        }

        if (!content.Contains('x'))
        {
            MarkupBoxes.Add(row, $"<div style='{style}'>{content}</div>");
            return;
        }

        var tag = new HtmlTag("img", true, new Dictionary<string, string> { ["src"] = content });
        var image = new CssBoxImage(row, tag, new Uri("file:///flex-row-basis.html")) { Display = CssConstants.Block };
        Style(image, style);
    }
}
