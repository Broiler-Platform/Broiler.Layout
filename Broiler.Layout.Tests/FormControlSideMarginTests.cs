using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A block of <c>auto</c> width that does not fill its container has its side margins solved, too (CSS2.1
/// §10.3.3): a form control or a fieldset's legend, which are as wide as their content, and a replaced
/// block, which has its natural width (§10.3.4).
/// </summary>
/// <remarks>
/// <para>
/// None had: a <c>display: block</c> button with <c>margin: 0 auto</c> stood at the left of its container.
/// </para>
/// <para>
/// Each number is how far the box is from the left of a container 200px wide, measured in Chromium 159. The
/// seven of a set are for the margins of <see cref="Margins"/>, in that order. The button and the legend
/// hold one word, 48px wide, and the canvas is as wide.
/// </para>
/// </remarks>
public sealed class FormControlSideMarginTests
{
    private static readonly Uri BaseUrl = new("file:///form-control-side-margins.html");

    private static readonly (string Left, string Right)[] Margins =
        [("0", "0"), ("auto", "auto"), ("auto", "0"), ("0", "auto"), ("auto", "10px"), ("10px", "auto"), ("10px", "20px")];

    [Theory(Timeout = 600000)]
    [InlineData("button")]
    [InlineData("legend")]
    [InlineData("canvas")]
    public void A_Block_As_Wide_As_Its_Content_Has_Its_Margins(string tag)
    {
        Assert.Equal("0 76 152 0 142 10 10", Lefts(tag, "ltr", 48));
        Assert.Equal("152 76 152 0 142 10 132", Lefts(tag, "rtl", 48));
    }

    /// <summary>
    /// A <c>max-width</c> holds the button to 40px, with its padding under <c>box-sizing: border-box</c>,
    /// which browsers give a button. It was 50px wide.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void So_Has_One_Held_To_A_Maximum()
    {
        const string Style = "max-width:40px;box-sizing:border-box;padding-left:5px;padding-right:5px";

        Assert.Equal("0 80 160 0 150 10 10", Lefts("button", "ltr", 40, Style));
        Assert.Equal("160 80 160 0 150 10 140", Lefts("button", "rtl", 40, Style));
    }

    /// <summary>
    /// The margins of a button come off the room it has for its text, and not off its <c>max-width</c>:
    /// 312px of text with <c>max-width: 100px</c> make it 100px wide in 200px with <c>margin: 0 20px</c>. It
    /// had 60px for them, and was as wide as its longest word, 72px.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void The_Margins_Come_Off_The_Container_And_Not_Off_The_Maximum()
    {
        var page = new LayoutTestPage("200px");
        var button = Control(page.Block, "button", "margin-left:20px;margin-right:20px;max-width:100px",
            "abcdefghi abcdefghi abcdefghi abcdefghi");

        page.Layout();

        Assert.Equal(20, button.Location.X, 1);
        Assert.Equal(100, button.Size.Width, 1);
    }

    /// <summary>
    /// CSS2.1 §9.5: beside a float 60px wide, they are solved for the 140px it leaves. A button, and a
    /// canvas, whose border box may lie under no float either, stood over one at the left.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("left", "60 106 152 60 142 60 60", "152 106 152 60 142 60 132")]
    [InlineData("right", "0 46 92 0 92 10 10", "92 46 92 0 92 10 92")]
    public void Beside_A_Float_They_Are_Solved_For_What_It_Leaves(string side, string ltr, string rtl)
    {
        foreach (string tag in (string[])["button", "canvas"])
        {
            Assert.Equal(ltr, Lefts(tag, "ltr", 48, floatSide: side));
            Assert.Equal(rtl, Lefts(tag, "rtl", 48, floatSide: side));
        }
    }

    /// <summary>
    /// Beside a float a button has its text wrap, down to its longest word, 72px wide. Where the float
    /// leaves less, the button goes below it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(60, 60, 0, 140)]
    [InlineData(120, 120, 0, 80)]
    [InlineData(130, 0, 30, 152)]
    public void Beside_A_Float_A_Button_Narrows_To_Its_Longest_Word(int floatWidth, int left, int top, int width)
    {
        var page = new LayoutTestPage("200px");
        Float(page.Block, CssConstants.Left, floatWidth, 30);
        var button = Control(page.Block, "button", "", "abcdefghi abcdefghi");

        page.Layout();

        Assert.Equal(left, button.Location.X, 1);
        Assert.Equal(top, button.Location.Y, 1);
        Assert.Equal(width, button.Size.Width, 1);
    }

    /// <summary>
    /// Laid out again in a page of another width, 200, 100 and again 200px, they are solved for that.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("button")]
    [InlineData("legend")]
    [InlineData("canvas")]
    public void Each_Layout_Solves_Them_For_Its_Own_Width(string tag)
    {
        var page = new LayoutTestPage("200px");
        var container = tag == "legend" ? Tagged(page.Block, "fieldset") : page.Block;
        var box = Control(container, tag, "margin-left:auto;margin-right:auto");
        var lefts = new List<double>();

        foreach (string width in (string[])["200px", "100px", "200px"])
        {
            page.Block.Width = width;
            page.Layout();
            lefts.Add(box.Location.X);
        }

        Assert.Equal([76, 26, 76], lefts);
    }

    /// <summary>
    /// How far the control is from the left of its container with each pair of <see cref="Margins"/>, on a
    /// page of its own, <paramref name="width"/> wide each time.
    /// </summary>
    private static string Lefts(string tag, string direction, int width, string style = "", string? floatSide = null)
    {
        var lefts = new List<int>();

        foreach (var (left, right) in Margins)
        {
            var page = new LayoutTestPage("200px");
            page.Block.Direction = direction;
            var container = tag == "legend" ? Tagged(page.Block, "fieldset") : page.Block;
            container.Direction = direction;

            if (floatSide != null)
                Float(container, floatSide, 60, 30);

            var box = Control(container, tag, $"direction:{direction};margin-left:{left};margin-right:{right};{style}");

            page.Layout();
            Assert.Equal(width, box.Size.Width, 1);
            Assert.Equal(0, box.Location.Y, 1);
            lefts.Add((int)Math.Round(box.Location.X, MidpointRounding.AwayFromZero));
        }

        return string.Join(" ", lefts);
    }

    private static CssBox Control(CssBox parent, string tag, string style, string text = "abcdef")
    {
        var box = Tagged(parent, tag);
        Style(box, style);

        if (tag == "canvas")
            box.IntrinsicReplacedSize = new SizeF(48, 10);
        else
            Words(box, text);

        return box;
    }

    private static CssBox Tagged(CssBox parent, string tag) =>
        new(parent, new HtmlTag(tag, false, null), BaseUrl) { Display = CssConstants.Block };
}
