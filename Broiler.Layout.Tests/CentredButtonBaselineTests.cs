using System;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A <c>&lt;button&gt;</c> stands on the baseline of the last line in it, unless the page makes it a flex container.
/// </summary>
/// <remarks>
/// <para>
/// The renderer has what is in a button in the middle of its height with a flex container that has one anonymous item (HTML
/// §15.5.2). By CSS Flexbox §8.5 that has the baseline of its first line, and a button with a wrapped text stood on that, where
/// browsers have the last, as for an inline-block.
/// </para>
/// <para>
/// Words are 16px tall and 8px wide a letter, and stand on a baseline 12.8px below their top. The buttons have no border and no
/// padding, so the word beside one is as far down the line as the line of the button that it stands on.
/// </para>
/// </remarks>
public sealed class CentredButtonBaselineTests
{
    [Theory]
    [InlineData("One", "", 0)]
    [InlineData("One", "height:60px", 22)]
    [InlineData("Two words that wrap", "", 48)]
    [InlineData("Two words that wrap", "height:100px", 66)]
    [InlineData("Two words that wrap", "overflow:hidden", 48)]
    public void It_Stands_On_Its_Last_Line(string text, string style, double top) =>
        AssertWordBeside(top, page => Words(Centred(page, style), text));

    [Theory]
    [InlineData("inline-flex")]
    [InlineData("inline-grid")]
    public void One_That_The_Page_Makes_A_Container_Stands_On_Its_First(string display)
    {
        // The anonymous block that its text is in does not grow.
        AssertWordBeside(0, page => Words(Anonymous(Button(page, $"display:{display}"), grow: "0"), "Two words that wrap"));

        // An element in it that grows is no box of the renderer, and neither is a ::before.
        AssertWordBeside(0, page => Words(Styled(Button(page, $"display:{display}"), "flex-grow:1"), "Two words that wrap"));
        AssertWordBeside(0, page =>
        {
            var before = Anonymous(Button(page, $"display:{display}"));
            before.Content = "\"Two words that wrap\"";
            Words(before, "Two words that wrap");
        });
    }

    /// <summary>Another element with such a box in it is not the renderer's.</summary>
    [Fact]
    public void Another_Flex_Container_Stands_On_Its_First() =>
        AssertWordBeside(0, page =>
        {
            var box = Tagged(page, "span", "display:inline-flex;width:40px");
            Words(Anonymous(box), "Two words that wrap");
        });

    /// <summary>The last of the blocks in it counts.</summary>
    [Fact]
    public void It_Stands_On_The_Last_Block() =>
        AssertWordBeside(16, page =>
        {
            var content = Centred(page, "");
            Words(Styled(content, ""), "b1");
            Words(Styled(content, ""), "b2");
        });

    /// <summary>
    /// An inline-block on the last line stands on it with its own last line, and the button with it. The places are Chrome's.
    /// </summary>
    [Theory]
    [InlineData(null, "IB", "padding:5px", 5)]
    [InlineData("a", "IB", "padding:5px", 21)]
    [InlineData(null, "One two", "width:24px", 16)]
    [InlineData("a", "", "width:20px;height:20px", 23.2)]
    public void An_Inline_Block_In_It_Counts(string? before, string text, string style, double top) =>
        AssertWordBeside(top, page =>
        {
            var content = Centred(page, "");

            if (before != null)
                Words(Styled(content, ""), before);

            var box = Tagged(before == null ? content : Styled(content, ""), "span", "display:inline-block;" + style);

            if (text.Length > 0)
                Words(box, text);
        });

    /// <summary>One without a line stands on the bottom of what is in it.</summary>
    [Fact]
    public void Without_A_Line_It_Stands_On_The_Bottom_Of_Its_Content() =>
        AssertWordBeside(7.2, page => Styled(Centred(page, ""), "width:20px;height:20px"));

    private static CssBox Button(CssBox parent, string style) =>
        Tagged(parent, "button", "display:inline-flex;width:40px;" + style);

    /// <summary>The box in a button as the renderer arranges one.</summary>
    private static CssBox Centred(CssBox parent, string style) => Anonymous(Button(parent, "align-items:safe center;" + style));

    private static CssBox Anonymous(CssBox button, string grow = "1")
    {
        var item = new CssBox(button, null, new Uri("file:///button.html")) { Display = CssConstants.Block, FlexGrow = grow };
        CssUtils.SetPropertyValue(item, "min-width", "0");
        return item;
    }

    /// <summary>
    /// Asserts how far down its line a word is that stands beside what <paramref name="add"/> puts there, after one layout and
    /// after another.
    /// </summary>
    private static void AssertWordBeside(double top, Action<CssBox> add)
    {
        var page = new LayoutTestPage("320px");
        add(page.Block);
        var word = Words(page.Block, "x");

        for (int layout = 1; layout <= 2; layout++)
        {
            page.Layout();
            Assert.Equal((layout, top), (layout, Math.Round(word.Words[0].Top - page.Block.ClientTop, 1)));
        }
    }
}
