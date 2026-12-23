using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The text in a form field does not wrap where the box around it does not, but it scrolls in the field, and does not make the
/// field or the box around it any wider at least.
/// </summary>
/// <remarks>
/// <para>
/// A field inherits <c>white-space: nowrap</c> from a toolbar or a table cell. Since a line that does not wrap counts
/// whole in the least width of a box, all of its text did: in 300px, an <c>&lt;input&gt;</c> with <c>width: 100%</c> and
/// the text here made the item of a flex row 384px wide, where browsers make it 268px wide, beside one of 32px.
/// </para>
/// <para>
/// The widths are Chromium 159's for fields without borders and padding, where nothing else is said. A character is 8px wide.
/// </para>
/// </remarks>
public sealed class FormFieldWidthTests
{
    /// <summary>It is 384px wide on one line, and 40px by its longest word.</summary>
    private const string Text = "some long text that does not fit in there at all";

    /// <summary>
    /// With a percentage for its width, a field can be as narrow as what is around it leaves it (CSS Sizing 3 §5.2.2).
    /// The text of a button counts whatever its width is.
    /// </summary>
    [Theory]
    [InlineData("input", "width:100%", 0)]
    [InlineData("input", "width:50%", 0)]
    [InlineData("input", "width:calc(100% - 10px)", 0)]
    [InlineData("input type='password'", "width:100%", 0)]
    [InlineData("input", "width:120px", 120)]
    [InlineData("textarea", "width:100%", 0)]
    [InlineData("textarea", "width:120px", 120)]
    [InlineData("select", "width:100%", 0)]
    [InlineData("select", "width:50%", 0)]
    [InlineData("select", "width:120px", 120)]
    [InlineData("select", "max-width:100%", 384)]
    [InlineData("select", "", 384)]
    [InlineData("button", "width:100%", 384)]
    [InlineData("button", "", 384)]
    [InlineData("input type='submit'", "width:100%", 384)]
    [InlineData("input type='button'", "", 384)]
    public void The_Text_In_A_Field_Does_Not_Hold_It_Open(string tag, string style, int least)
    {
        foreach (string display in (string[])["inline-block", "block"])
        {
            string field = Field(tag, $"display:{display};{style}");

            Assert.Equal($"{display} {least}", $"{display} {Lay("1000px", $"<div style='width:min-content;white-space:nowrap'>{field}</div>")}");
            Assert.Equal($"{display} {least}", $"{display} {Lay("0px", $"<div style='float:left;white-space:nowrap'>{field}</div>")}");
        }
    }

    /// <summary>
    /// Without a width, browsers go by the <c>size</c> or the <c>cols</c> of a text field, 160 and 175px here. Its
    /// longest word stands for that, whether the text wraps or not.
    /// </summary>
    [Theory]
    [InlineData("input", "white-space:nowrap")]
    [InlineData("input", "white-space:pre")]
    [InlineData("input", "white-space:normal")]
    [InlineData("textarea", "white-space:nowrap")]
    [InlineData("textarea", "white-space:pre-wrap")]
    public void Without_A_Width_The_Longest_Word_Counts(string tag, string style) =>
        Assert.Equal("40", Lay("1000px", $"<div style='width:min-content'>{Field(tag, "display:inline-block;" + style)}</div>"));

    /// <summary>
    /// A field with blocks in it is as wide as those. Broiler.HTML gives it one that is as wide as its <c>size</c> or its
    /// <c>cols</c> ask for, 40px here, and puts the text in one that adds nothing to that. A long word in it, such as an
    /// address, made the field as wide as itself.
    /// </summary>
    [Theory]
    [InlineData("input", "", 40)]
    [InlineData("input", "width:100%", 0)]
    [InlineData("input", "width:120px", 120)]
    [InlineData("textarea", "", 40)]
    [InlineData("textarea", "width:100%", 0)]
    [InlineData("textarea", "width:120px", 120)]
    public void The_Blocks_In_A_Field_Say_How_Wide_It_Is(string tag, string style, int least)
    {
        const string Width = "<div style='width:40px;height:0'></div>", Address = "<div style='width:1px;min-width:100%;white-space:pre;overflow:hidden'>https://example.test/some/long/address</div>";
        string field = tag == "input"
            ? $"<input style='display:inline-flex;align-items:center;{style}'><div style='flex-grow:1;min-width:0'>{Width}{Address}</div></input>"
            : $"<textarea style='display:inline-block;{style}'>{Width}<div style='float:left;width:0;height:32px'></div>{Address}</textarea>";

        Assert.Equal($"{least}", Lay("1000px", $"<div style='width:min-content'>{field}</div>"));
        Assert.Equal($"{least}", Lay("0px", $"<div style='float:left'>{field}</div>"));
    }

    /// <summary>So the field takes what "side" leaves in a row that does not wrap, and "side" is next to it. It was
    /// pushed to 384px.</summary>
    [Theory]
    [InlineData("input", "width:100%", "268 268 32")]
    [InlineData("textarea", "width:100%", "268 268 32")]
    [InlineData("select", "width:100%", "268 268 32")]
    // A control: what is as wide as its text pushes "side" away in browsers, too.
    [InlineData("button", "width:100%", "384 384 32")]
    public void A_Field_Takes_The_Room_That_Is_Left_In_A_Row(string tag, string style, string widths)
    {
        var page = new LayoutTestPage("300px");
        var row = MarkupBoxes.Add(page.Block, $"<section style='display:flex;white-space:nowrap'><div style='flex:1'>{Field(tag, "display:inline-block;" + style)}</div><div>side</div></section>");
        page.Layout();

        var item = row.Boxes[0];
        Assert.Equal(widths, $"{Rounded(item.Size.Width)} {Rounded(MarkupBoxes.Find(item, tag).Size.Width)} {Rounded(row.Boxes[1].Size.Width)}");
        Assert.Equal(Rounded(item.Size.Width), Rounded(row.Boxes[1].Location.X - page.Block.ClientLeft));
    }

    /// <summary>A field with nothing to show, as a checkbox, is as wide as it was: a control.</summary>
    [Fact]
    public void Control_A_Field_Without_Text_Has_The_Width_It_Is_Given() =>
        Assert.Equal("13", Lay("1000px", "<div style='width:min-content'><input type='checkbox' style='display:inline-block;width:13px'></input></div>"));

    private static string Field(string tag, string style) => $"<{tag} style='{style}'>{Text}</{tag.Split(' ')[0]}>";

    /// <summary>The width of the first box of <paramref name="markup"/> in a block <paramref name="room"/> wide.</summary>
    private static string Lay(string room, string markup)
    {
        var page = new LayoutTestPage(room);
        CssBox box = MarkupBoxes.Add(page.Block, markup);
        page.Layout();
        return Rounded(box.Size.Width);
    }
}
