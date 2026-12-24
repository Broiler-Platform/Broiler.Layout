using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A checkbox or a radio button that the browser draws stands on the line with its bottom border edge,
/// and its bottom margin is below that.
/// </summary>
/// <remarks>
/// <para>
/// CSS 2.1 §10.8.1 gives an inline-block with no line in it its bottom margin edge for a baseline, and
/// leaves open how form controls are laid out (§3.2). Browsers stand these two on their border edge. The
/// engine stood them on the margin edge: a checkbox, which has a margin of 3px by default, was 3px higher
/// than its label, and its line 3px taller.
/// </para>
/// <para>
/// The font is 20px tall here, 16px of that above the baseline, and so is the line. The numbers are those
/// of Chromium with such a font.
/// </para>
/// </remarks>
public sealed class CheckboxBaselineTests
{
    private const string Checkbox = "margin:3px 3px 3px 4px;";
    private const string Radio = "margin:3px 3px 0 5px;";
    private const string Font = "font-size:20px;line-height:20px";

    /// <summary>
    /// Between "a" and "b", the box ends where the text's baseline is, 16px down the text, whatever its margins and size. With
    /// the default margins of a checkbox the line was 23px tall, and with a bottom margin of 12px it was 32px.
    /// </summary>
    [Theory]
    [InlineData("checkbox", Checkbox, "line 20, text 0-20, box 3-16")]
    [InlineData("checkbox", Checkbox + "margin-bottom:12px", "line 28, text 0-20, box 3-16")]
    [InlineData("checkbox", Checkbox + "margin-bottom:-4px", "line 20, text 0-20, box 3-16")]
    [InlineData("checkbox", Checkbox + "margin-bottom:0", "line 20, text 0-20, box 3-16")]
    [InlineData("checkbox", Checkbox + "margin-top:9px", "line 26, text 6-26, box 9-22")]
    [InlineData("checkbox", Checkbox + "width:30px;height:30px", "line 37, text 17-37, box 3-33")]
    [InlineData("checkbox", Checkbox + "overflow:hidden", "line 20, text 0-20, box 3-16")]
    [InlineData("checkbox", Checkbox + "display:inline-flex", "line 20, text 0-20, box 3-16")]
    [InlineData("checkbox", Checkbox + "display:inline-grid", "line 20, text 0-20, box 3-16")]
    [InlineData("checkbox", Checkbox + "appearance:auto", "line 20, text 0-20, box 3-16")]
    [InlineData("radio", Radio, "line 20, text 0-20, box 3-16")]
    [InlineData("radio", Radio + "margin-bottom:12px", "line 28, text 0-20, box 3-16")]
    [InlineData("radio", Radio + "margin-bottom:-4px", "line 20, text 0-20, box 3-16")]
    public void It_Stands_On_The_Baseline_With_Its_Border_Edge(string type, string style, string expected) =>
        Assert.Equal(expected, Line(type, style));

    /// <summary>
    /// One with <c>appearance: none</c>, which the page draws, stands on its bottom margin edge, as any other empty
    /// inline-block does. This passes before and after.
    /// </summary>
    [Theory]
    [InlineData("checkbox", Checkbox + "appearance:none", "line 23, text 3-23, box 3-16")]
    [InlineData("checkbox", Checkbox + "appearance: None ;margin-bottom:12px", "line 32, text 12-32, box 3-16")]
    [InlineData("radio", Radio + "appearance:none", "line 20, text 0-20, box 3-16")]
    [InlineData("radio", Radio + "-webkit-appearance:none;margin-bottom:12px", "line 32, text 12-32, box 3-16")]
    public void One_That_The_Page_Draws_Stands_On_Its_Margin_Edge(string type, string style, string expected) =>
        Assert.Equal(expected, Line(type, style));

    /// <summary>
    /// One aligned to the top or the bottom of the line does not stand on the baseline, and its margin makes the line no
    /// taller. This passes before and after.
    /// </summary>
    [Theory]
    [InlineData("top")]
    [InlineData("bottom")]
    public void One_Aligned_To_The_Line_Makes_It_No_Taller(string alignment) =>
        Assert.StartsWith("line 20, text 0-20,", Line("checkbox", Checkbox + "vertical-align:" + alignment));

    /// <summary>
    /// The element says whether the box is a checkbox: an <c>&lt;input&gt;</c> with that type, in capitals or not (HTML
    /// §2.3.3). Any other keeps its margin above the baseline.
    /// </summary>
    [Theory]
    [InlineData("input", "CHECKBOX", 20)]
    [InlineData("INPUT", "Radio", 20)]
    [InlineData("input", "checkbox ", 23)]
    [InlineData("input", "text", 23)]
    [InlineData("input", null, 23)]
    [InlineData("button", "checkbox", 23)]
    [InlineData("div", "radio", 23)]
    public void Only_A_Checkbox_Or_A_Radio_Button_Does(string tag, string? type, double lineHeight)
    {
        var (page, _) = Page("320px");
        Control(page.Block, type, "margin:3px", tag);
        page.Layout();

        Assert.Equal(lineHeight, page.Block.Size.Height, 1);
    }

    /// <summary>
    /// On one line, a checkbox, one of 20px with a bottom margin of 8px, and a radio button end level with each other and with
    /// the text's baseline. Each stood higher than that by its own margin.
    /// </summary>
    [Fact]
    public void Several_End_Level_With_Each_Other()
    {
        var (page, text) = Page("320px");
        Control(page.Block, "checkbox", Checkbox);
        Control(page.Block, "checkbox", Checkbox + "width:20px;height:20px;margin-bottom:8px");
        Control(page.Block, "radio", Radio);

        Assert.Equal("line 31, text 7-27, box 10-23 3-23 10-23", Measure(page, text));
    }

    /// <summary>
    /// An empty inline-block beside a checkbox stands on the same line with its margin edge, and ends 6px above the
    /// checkbox.
    /// </summary>
    [Fact]
    public void An_Empty_Inline_Block_Beside_It_Keeps_Its_Margin_Above_The_Baseline()
    {
        var (page, text) = Page("320px");
        Control(page.Block, "checkbox", Checkbox);
        Control(page.Block, null, "margin:0 0 6px", "b");

        Assert.Equal("line 23, text 3-23, box 6-19 0-13", Measure(page, text));
    }

    /// <summary>
    /// Three checkboxes fit on each line of a 60px wide block. The next line starts below the descent of the line's font, and
    /// below the margin where that reaches further down. It started 3px and 4px lower.
    /// </summary>
    [Theory]
    [InlineData(Checkbox, "line 60, box 3-16 3-16 3-16 23-36 23-36 23-36 43-56")]
    [InlineData(Checkbox + "margin-bottom:12px", "line 84, box 3-16 3-16 3-16 31-44 31-44 31-44 59-72")]
    public void The_Next_Line_Starts_Below_The_Margin(string style, string expected)
    {
        var (page, _) = Page("60px", hasText: false);

        for (int i = 0; i < 7; i++)
            Control(page.Block, "checkbox", style);

        Assert.Equal(expected, Measure(page, null));
    }

    /// <summary>
    /// The line holds the margin below the baseline whatever block it is in, as a list item, and not only where the block has no
    /// kind of its own.
    /// </summary>
    [Theory]
    [InlineData(BoxKind.Anonymous)]
    [InlineData(BoxKind.Block)]
    [InlineData(BoxKind.ListItem)]
    [InlineData(BoxKind.TableCell)]
    public void Its_Margin_Is_In_The_Line_In_Any_Block(BoxKind kind)
    {
        var (page, text) = Page("320px");
        page.Block.Kind = kind;
        Control(page.Block, "checkbox", Checkbox + "margin-bottom:12px");

        Assert.Equal("line 28, text 0-20, box 3-16", Measure(page, text));
    }

    /// <summary>A label around the checkbox and its text, which is an inline box, makes no difference.</summary>
    [Fact]
    public void It_Stands_On_The_Baseline_In_A_Label()
    {
        var (page, _) = Page("320px", hasText: false);
        var label = LayoutTestPage.Tagged(page.Block, "label", "display:inline");
        Control(label, "checkbox", Checkbox);
        var text = Text(label, "a");

        Assert.Equal("line 20, text 0-20, box 3-16", Measure(page, text, label));
    }

    /// <summary>
    /// Lays out "a", the control and "b", and says how tall their line is, and from where to where on it "a" and the control
    /// are.
    /// </summary>
    private static string Line(string type, string style)
    {
        var (page, text) = Page("320px");
        Control(page.Block, type, style);
        Text(page.Block, "b");
        return Measure(page, text);
    }

    private static (LayoutTestPage Page, CssBox? Text) Page(string width, bool hasText = true)
    {
        var page = new LayoutTestPage(width, scalesFont: true);
        LayoutTestPage.Style(page.Block, Font);
        return (page, hasText ? Text(page.Block, "a") : null);
    }

    private static CssBox Text(CssBox parent, string text)
    {
        var box = LayoutTestPage.Words(parent, text);
        LayoutTestPage.Style(box, Font);
        return box;
    }

    /// <summary>
    /// A <paramref name="tag"/> element with that <paramref name="type"/>, if any: an empty inline-block of 13px, as the
    /// renderer makes one for a checkbox.
    /// </summary>
    private static void Control(CssBox parent, string? type, string style, string tag = "input")
    {
        var attributes = type is null ? null : new Dictionary<string, string> { ["type"] = type };
        var box = new CssBox(parent, new HtmlTag(tag, isSingle: true, attributes), new Uri("file:///checkbox-baseline.html"));
        LayoutTestPage.Style(box, "display:inline-block;width:13px;height:13px;" + style);
    }

    /// <summary>Lays the page out, and again, which must change nothing, and says where everything is.</summary>
    private static string Measure(LayoutTestPage page, CssBox? text, CssBox? parent = null)
    {
        string Places()
        {
            page.Layout();
            double top = page.Block.Location.Y;
            string Range(double from, double height) =>
                $"{LayoutTestPage.Rounded(from - top)}-{LayoutTestPage.Rounded(from - top + height)}";

            var boxes = (parent ?? page.Block).Boxes.Where(static box =>
                box.Display != CssConstants.Inline && box.HtmlTag is not null);

            return $"line {LayoutTestPage.Rounded(page.Block.Size.Height)}, "
                + (text is null ? "" : $"text {Range(text.Words[0].Top, text.Words[0].Height)}, ")
                + $"box {string.Join(" ", boxes.Select(box => Range(box.Location.Y, box.Size.Height)))}";
        }

        string places = Places();
        Assert.Equal(places, Places());
        return places;
    }
}
