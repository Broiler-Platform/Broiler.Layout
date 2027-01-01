using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A box shows its text as it stands, also where that looks like a character reference: a page writes <c>&amp;amp;lt;</c> to show
/// <c>&amp;lt;</c>.
/// </summary>
/// <remarks>
/// <para>
/// The parser has resolved the references of the page, and each word was decoded once more. So <c>&lt;b&gt;</c> stood where a page that
/// is about HTML said <c>&amp;lt;b&amp;gt;</c>. A string in a style sheet has no references at all, and lost what looked like one, too.
/// </para>
/// <para>
/// The markup in here is XML, whose references are resolved once, as those of a page are. The texts and the lines are those of Chromium
/// 159: a character is 8px wide, and a line 16px tall.
/// </para>
/// </remarks>
public sealed class EscapedTextTests
{
    [Theory]
    [InlineData("<p>&amp;lt;b&amp;gt;</p>", "0,0 &lt;b&gt;")]
    [InlineData("<p>&amp;copy;</p>", "0,0 &copy;")]
    [InlineData("<p>&amp;#65; &amp;#x41; &amp;amp; &amp;nbsp;</p>", "0,0 &#65; &#x41; &amp; &nbsp;")]
    [InlineData("<p>&amp;amp;lt;</p>", "0,0 &amp;lt;")]
    [InlineData("<p>a-&amp;lt;-b</p>", "0,0 a-&lt;-b")]
    [InlineData("<pre style='white-space:pre'>if (a &amp;lt; b)\n  &amp;copy;</pre>", "0,0 if (a &lt; b) | 16,16 &copy;")]
    [InlineData("<textarea style='white-space:pre-wrap'>a  &amp;lt;b&amp;gt;</textarea>", "0,0 a &lt;b&gt;")]
    [InlineData("<button style='display:inline-block'>&amp;lt;b&amp;gt;</button>", "0,0 &lt;b&gt;")]
    [InlineData("<p style='white-space:nowrap'>&amp;lt;b&amp;gt;</p>", "0,0 &lt;b&gt;")]
    [InlineData("<p style='white-space:pre-line'>&amp;lt;b&amp;gt;\n&amp;copy;</p>", "0,0 &lt;b&gt; | 0,16 &copy;")]
    [InlineData("<p style='word-break:break-all'>&amp;lt;b&amp;gt; &amp;copy;</p>", "0,0 &lt;b&gt; &copy;")]
    [InlineData("<p style='line-break:anywhere'>&amp;lt;b&amp;gt; &amp;copy;</p>", "0,0 &lt;b&gt; &copy;")]
    [InlineData("<p style='text-transform:uppercase'>&amp;lt;b&amp;gt;</p>", "0,0 &LT;B&GT;")]
    [InlineData("<p style='text-transform:uppercase;word-break:break-all'>&amp;lt;b&amp;gt;</p>", "0,0 &LT;B&GT;")]
    [InlineData("<p>&lt;b&gt; &#169; &amp;</p>", "0,0 <b> © &")] // Written once: a control.
    public void It_Is_Shown_As_It_Stands(string markup, string lines) => Assert.Equal(lines, Lines(markup, 400));

    /// <summary>It also has the room of what is shown, so a line can end before it.</summary>
    [Theory]
    [InlineData("<p>aaaa &amp;lt;b&amp;gt; b</p>", "0,0 aaaa | 0,16 &lt;b&gt; | 0,32 b")]
    [InlineData("<p style='word-break:break-all'>aaaa &amp;lt;b&amp;gt; b</p>", "0,0 aaaa &lt; | 0,16 b&gt; b")]
    public void It_Has_The_Room_Of_What_Is_Shown(string markup, string lines) => Assert.Equal(lines, Lines(markup, 72));

    /// <summary>
    /// Where a line can end after any character, each is a word. Spaces that are kept are words as well: each one if the line can
    /// end there, and all in a row if not.
    /// </summary>
    [Theory]
    [InlineData("word-break:break-all", "a|&|l|t|;|b")]
    [InlineData("line-break:anywhere", "a|&|l|t|;|b")]
    [InlineData("white-space:pre", "a|  |&lt;| |b")]
    [InlineData("white-space:pre-wrap", "a| | |&lt;| |b")]
    [InlineData("white-space:pre;word-break:break-all", "a|  |&|l|t|;| |b")]
    [InlineData("white-space:pre-wrap;word-break:break-all", "a| | |&|l|t|;| |b")]
    public void It_Is_Taken_Apart_As_Other_Text(string style, string words)
    {
        var box = MarkupBoxes.Add(new LayoutTestPage("400px").Block, $"<p style='{style}'>a  &amp;lt; b</p>");

        Assert.Equal(words, string.Join('|', MarkupBoxes.WordsIn(box).Select(static word => word.Text)));
    }

    /// <summary>The value of a field is text, be it from the page or from who fills it in.</summary>
    [Fact]
    public void A_Field_Shows_Its_Value()
    {
        var page = new LayoutTestPage("400px");
        var field = MarkupBoxes.Add(page.Block, "<input value='&amp;lt;'/>");

        field.SetGeneratedTextContent(field.HtmlTag!.TryGetAttribute("value")!);
        page.Layout();

        Assert.Equal("0,0 &lt;", MarkupBoxes.Lines(page.Block));
    }

    /// <summary>With <c>p::before { content: '&amp;lt;' }</c> in a style sheet, where that is a string of four characters.</summary>
    [Fact]
    public void Generated_Content_Is_The_String_In_The_Style_Sheet()
    {
        var page = new LayoutTestPage("400px");
        var paragraph = MarkupBoxes.Add(page.Block, "<p>x</p>");

        // Its text is in a box of its own in that of the pseudo-element.
        var before = CssBoxHelper.CreateBox(paragraph, paragraph.BaseUrl, before: paragraph.Boxes[0]);
        var text = CssBoxHelper.CreateBox(before, paragraph.BaseUrl);
        before.Display = text.Display = CssConstants.Inline;
        text.Text = "&lt;".AsMemory();
        text.ParseToWords();
        page.Layout();

        Assert.Equal("0,0 &lt;x", MarkupBoxes.Lines(page.Block));
    }

    private static string Lines(string markup, int width)
    {
        var page = new LayoutTestPage(width + "px");
        MarkupBoxes.Add(page.Block, markup);
        page.Layout();
        return MarkupBoxes.Lines(page.Block);
    }
}
