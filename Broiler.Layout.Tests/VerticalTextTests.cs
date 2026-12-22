using System.Drawing;
using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.Layout.Tests;

/// <summary>
/// The characters of vertical lines. Ideographs and kana stand upright there, and letters lie on their side in runs. All
/// of them lay on their side, one by one, each with the same share of its word.
/// </summary>
/// <remarks>
/// A character is 8px wide on the test page and an em 16px, so upright ones show that they take an em of their line.
/// </remarks>
public sealed class VerticalTextTests
{
    private readonly LayoutTestPage _page = new("400px");

    [Theory]
    [InlineData("mixed", "縦@0+16 |Ab|@16+16 書@32+16 |2026|@48+32 年@80+16 「|@96+8 か@104+16 。@120+16")]
    [InlineData("upright", "縦@0+16 A@16+16 b@32+16 書@48+16 2@64+16 0@80+16 2@96+16 6@112+16 年@128+16 「|@144+8 か@152+16 。@168+16")]
    [InlineData("sideways", "|縦|@0+8 |Ab書|@8+24 |2026年|@32+40 |「か。|@72+24")]
    public void Characters_Stand_As_Text_Orientation_Says(string orientation, string expected)
    {
        CssBox text = Vertical("縦Ab書2026年「か。", box => box.TextOrientation = orientation);

        Assert.Equal(expected, Describe(text));
    }

    [Theory]
    [InlineData("vertical-rl", "|Ab|@0+16 縦@16+16", 90)]
    [InlineData("vertical-lr", "|Ab|@0+16 縦@16+16", 90)]
    [InlineData("sideways-rl", "|Ab縦|@0+24", 90)]
    [InlineData("sideways-lr", "|Ab縦|@176+24", -90)]
    public void Everything_Lies_On_Its_Side_In_A_Sideways_Mode(string mode, string expected, float rotation)
    {
        CssBox text = Vertical("Ab縦", box => box.WritingMode = mode);

        Assert.Equal(expected, Describe(text));
        Assert.Equal(rotation, text.Words[0].Vertical?.RotationDeg);
    }

    /// <summary>A line that runs upwards starts at the bottom of its block, with the rectangles behind its text as well.</summary>
    [Fact]
    public void Everything_Starts_At_The_Bottom_Where_Lines_Run_Upwards()
    {
        CssBox text = Vertical("Ab cd", box => box.WritingMode = "sideways-lr");

        Assert.Equal("|Ab|@184+16 |cd|@160+16", Describe(text));
        Assert.Equal(new RectangleF(0, 160, 16, 40), Assert.Single(text.Rectangles.Values));

        // The square that a run is turned in, 16px wide, is at the bottom of its place as well.
        Assert.Equal(new PointF(0, 0), Offset(text.Words[0]));
        Assert.Equal(new PointF(0, 40), Offset(Vertical("Letters", box => box.WritingMode = "sideways-lr").Words[0]));
    }

    [Fact]
    public void Text_Orientation_Is_A_Property_Of_The_Page()
    {
        CssBox text = Vertical("Ab", box => CssUtils.SetPropertyValue(box, "text-orientation", "upright"));

        Assert.Equal("A@0+16 b@16+16", Describe(text));
        Assert.Equal("upright", CssUtils.GetPropertyValue(text, "text-orientation"));
    }

    /// <summary>
    /// The place of a word is on the page, 16px wide as the font is high. Its characters are drawn from an offset in it: a
    /// letter 8px wide in the middle, with the baseline 0.88em below its top as in the square of an ideograph.
    /// </summary>
    [Fact]
    public void Characters_Are_In_The_Middle_Of_The_Line()
    {
        CssBox text = Vertical("縦Ab「");

        Assert.All(text.Words, word => Assert.Equal((0, 16), (word.Left, word.Width)));
        Assert.Equal(new PointF(4, 1.28f), Offset(text.Words[0]));
        Assert.Equal(new PointF(0, 0), Offset(text.Words[1]));
        Assert.Equal(new PointF(-1.28f, 0), Offset(text.Words[2]));
    }

    /// <summary>What a horizontal line has at the bottom left of its square, 3px to the left and 4px below the middle, is at the top right.</summary>
    [Fact]
    public void Punctuation_Goes_To_The_Top_Right_Of_Its_Square()
    {
        _page.Ink = static _ => new RectangleF(0, -3.08f, 2, 2);
        CssBox text = Vertical("。書！");

        Assert.Equal(new PointF(4, 1.28f), Offset(text.Words[1]));
        Assert.Equal(new PointF(4 + 4 + 3, -5.72f), Offset(text.Words[0]));
        Assert.Equal(Offset(text.Words[0]), Offset(text.Words[2]));
    }

    [Theory]
    [InlineData("𠮷")]
    [InlineData("か\u3099")]
    [InlineData("❤\uFE0F")]
    public void What_Is_One_Character_Stays_Whole(string character)
    {
        CssBox text = Vertical("A" + character + "B");

        Assert.Equal(["A", character, "B"], text.Words.Select(word => word.Text));
        Assert.Equal(16, text.Words[1].Height);
    }

    /// <summary>Lines broke between any two letters once a page had been laid out a second time, as when its window is resized.</summary>
    [Fact]
    public void A_Second_Layout_Breaks_Lines_Between_The_Same_Words()
    {
        CssBox text = Vertical("Hello 日本 world", box => box.Height = "64px");
        CssRect[] first = [.. text.Words];
        string expected = Describe(text);
        Assert.Equal("|Hello|@0+40 日@48+16 本@0+16 |world|@24+40", expected);

        _page.Layout();
        Assert.Equal(expected, Describe(text));
        Assert.Equal(first, text.Words);

        text.ParentBox!.Height = "120px";
        _page.Layout();
        Assert.Equal("|Hello|@0+40 日@48+16 本@64+16 |world|@0+40", Describe(text));
    }

    [Fact]
    public void Pieces_Keep_The_Spaces_Around_Their_Word()
    {
        CssBox text = Vertical("a 縦b c");

        Assert.Equal([(false, true), (false, false), (false, true), (false, false)], text.Words.Select(word => (word.HasSpaceBefore, word.HasSpaceAfter)));
    }

    [Fact]
    public void A_Word_Longer_Than_The_Line_Breaks_Where_It_Fills_It()
    {
        CssBox text = Vertical("かなABCDかな", box =>
        {
            box.Height = "56px";
            box.OverflowWrap = "anywhere";
        });

        Assert.Equal("か@0+16 な@16+16 |ABC|@32+24 |D|@0+8 か@8+16 な@24+16", Describe(text));

        text.ParentBox!.Height = "200px";
        _page.Layout();
        Assert.Equal("か@0+16 な@16+16 |ABCD|@32+32 か@64+16 な@80+16", Describe(text));
    }

    [Fact]
    public void A_New_Text_Takes_The_Place_Of_The_Old_One()
    {
        CssBox text = Vertical("古 い");

        text.WhiteSpace = CssConstants.Pre;
        text.ParseToWords();
        _page.Layout();
        Assert.Equal(["古", " ", "い"], text.Words.Select(word => word.Text));

        text.Text = "新A".AsMemory();
        text.ParseToWords();
        _page.Layout();
        Assert.Equal(["新", "A"], text.Words.Select(word => word.Text));

        text.Text = ReadOnlyMemory<char>.Empty;
        _page.Layout();
        Assert.Empty(text.Words);
    }

    [Fact]
    public void The_Marker_Of_A_List_Item_Is_Above_It()
    {
        CssBox text = Vertical("項目", box =>
        {
            box.Display = CssConstants.ListItem;
            box.ListStyleType = "decimal";
            box.MarginTop = "40px";
        });

        CssRect marker = Assert.Single(text.ParentBox!.ListItemMarkerBox!.Words);
        Assert.Equal(("1.", 90f), (marker.Text, marker.Vertical?.RotationDeg));
        Assert.Equal(new RectangleF(0, 40 - 5 - 16, 16, 16), marker.Rectangle);

        _page.Layout();
        Assert.Equal(new RectangleF(0, 40 - 5 - 16, 16, 16), marker.Rectangle);
    }

    [Fact]
    public void Fragments_Say_How_Their_Text_Stands()
    {
        CssBox text = Vertical("縦A");
        LayoutTestPage.Words(_page.Block, "x");
        _page.Layout();

        InlineFragment[] inlines = [.. Inlines(FragmentTreeBuilder.Build(_page.Root))];
        Assert.Equal(["x", "縦", "A"], inlines.Select(inline => inline.Text));
        Assert.Equal([(false, 0f, default), (true, 0f, Offset(text.Words[0])), (true, 90f, default)],
            inlines.Select(inline => (inline.IsVertical, inline.GlyphRotationDeg, inline.GlyphOffset)));
        Assert.Equal([(8f, 16f), (16f, 16f), (16f, 8f)], inlines.Select(inline => (inline.Width, inline.Height)));
    }

    /// <summary>A text in a vertical block, one line wide and 200px high unless the style says otherwise, laid out.</summary>
    private CssBox Vertical(string text, Action<CssBox>? style = null)
    {
        CssBox block = LayoutTestPage.Box(_page.Root, box =>
        {
            box.WritingMode = "vertical-rl";
            box.Width = "16px";
            box.Height = "200px";
            style?.Invoke(box);
        });

        CssBox words = LayoutTestPage.Words(block, text);
        words.InheritStyle();
        words.Display = CssConstants.Inline;
        words.ParseToWords();
        _page.Layout();
        return words;
    }

    /// <summary>The pieces of a text, "|" on both sides of a run and after a single character that lie on their side, with start and length on their line.</summary>
    private static string Describe(CssBox text) => string.Join(' ', text.Words.Select(static word => string.Create(CultureInfo.InvariantCulture,
        $"{(word.Vertical?.RotationDeg == 0 || word.Text == "「" ? "" : "|")}{word.Text}{(word.Vertical?.RotationDeg == 0 ? "" : "|")}@{word.Top}+{word.Height}")));

    private static PointF Offset(CssRect word) => new(
        MathF.Round(word.Vertical!.Value.GlyphOffset.X, 3), MathF.Round(word.Vertical.Value.GlyphOffset.Y, 3));

    private static IEnumerable<InlineFragment> Inlines(Fragment fragment) =>
        (fragment.Lines ?? []).SelectMany(static line => line.Inlines).Concat(fragment.Children.SelectMany(Inlines));
}
