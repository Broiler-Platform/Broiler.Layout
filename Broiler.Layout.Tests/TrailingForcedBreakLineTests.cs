using System;
using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Text 3 §4.1: a forced line break at the <em>end</em> of a block generates
/// no line box of its own.
/// </summary>
/// <remarks>
/// <para>
/// The engine already applied this to a trailing <c>&lt;br&gt;</c>. It did not
/// apply it to the other spelling of the same thing — a preserved newline under
/// <c>white-space: pre</c> — because that newline is flowed as a zero-width word
/// that opens the next line and is then reported onto it, leaving a final line
/// box whose only content is the break. Every block of preserved text ending in
/// a newline was therefore laid out one whole line taller than any browser
/// renders it.
/// </para>
/// <para>
/// Found while triaging the WPT <c>css/css-overflow/line-clamp</c> reftests,
/// where it was hiding in the <em>reference</em> files rather than the tests:
/// the four <c>line-clamp-with-abspos</c>/<c>-fixed-pos</c> references state the
/// clamped result as preserved text ending in a newline, so they rendered a
/// line too tall and the tests could only pass while the clamp was equally
/// wrong.
/// </para>
/// </remarks>
public sealed class TrailingForcedBreakLineTests
{
    private static readonly Uri BaseUrl = new("file:///pre.html");

    // "Line 1\n" is one line, not two — the case every browser agrees on and
    // the engine got wrong.
    [Fact(Timeout = 600000)]
    public void A_Trailing_Newline_Adds_No_Line()
    {
        Assert.Equal(LineCount("Line 1"), LineCount("Line 1\n"));
    }

    // ...and it is still only the *trailing* one that goes.
    [Theory]
    [InlineData("Line 1", 1)]
    [InlineData("Line 1\n", 1)]
    [InlineData("Line 1\nLine 2", 2)]
    [InlineData("Line 1\nLine 2\n", 2)]
    [InlineData("Line 1\n\n", 2)]        // the interior break is content
    [InlineData("Line 1\n\nLine 3", 3)]
    [InlineData("\n", 1)]                // the break is on the line it ends
    [InlineData("\n\n", 2)]
    [InlineData("\nLine 2\n", 2)]
    public void Preserved_Newlines_Produce_The_Browser_Line_Count(string text, int expected)
    {
        Assert.Equal(expected, LineCount(text));
    }

    // A block whose entire content is one preserved newline is one line tall:
    // the break has nothing else on the line it ends, so it holds that line
    // itself and gives it its inline's line-height.
    // quirks/line-height-preserved-segment-break makes a span holding nothing
    // but a newline fill a 100px box, which is only possible if it does. The
    // block was two lines tall: the one before the break, and one after it.
    [Fact(Timeout = 600000)]
    public void A_Block_Holding_Only_A_Newline_Keeps_Its_Height()
    {
        Assert.Equal(Height("Line 1"), Height("\n"), 1);
    }

    /// <summary>
    /// So it is wherever the newline has nothing else on its line, in a line of 20px or one that a taller inline box gives it, with
    /// the heights Chromium 159 gives the same markup.
    /// </summary>
    [Theory]
    [InlineData("\n", 20)]
    [InlineData("<b>\n</b>", 20)]
    [InlineData("<b style='line-height:50px'>\n</b>", 50)]
    [InlineData("<b></b>\n", 20)]
    [InlineData("\naa\n", 40)]
    [InlineData("aa<br>\n", 40)]
    [InlineData("<div>aa</div>\n", 40)]
    [InlineData("<a style='padding-left:6px'></a>\n", 20)]
    public void The_Newline_Is_On_The_Line_It_Ends(string content, double height)
    {
        foreach (string display in new[] { "block", "inline-block" })
            Assert.Equal(height, LayOut($"display:{display}", content).Size.Height, 1);
    }

    /// <summary>
    /// An empty inline element after the newline makes the line below with its padding, and that line stays. Without any, there is
    /// no line below.
    /// </summary>
    [Theory]
    [InlineData("aa\n<a style='padding-left:6px'></a>", 40)]
    [InlineData("\n<a style='padding-left:6px'></a>", 40)]
    [InlineData("aa\n\n<a style='padding-left:6px'></a>", 60)]
    [InlineData("aa\n<a></a>", 20)]
    [InlineData("\n<a></a>", 20)]
    public void An_Empty_Element_With_Padding_Keeps_The_Line_After_The_Newline(string content, double height)
    {
        foreach (string display in new[] { "block", "inline-block" })
            Assert.Equal(height, LayOut($"display:{display}", content).Size.Height, 1);
    }

    /// <summary>It takes no room there, nor any part in the alignment of the text before it.</summary>
    [Theory]
    [InlineData("right", 184)]
    [InlineData("center", 92)]
    public void The_Text_Before_The_Newline_Is_Aligned_As_Without_It(string align, double left)
    {
        foreach (string text in new[] { "aa", "aa\n" })
            Assert.Equal(left, MarkupBoxes.WordsIn(LayOut($"text-align:{align}", text)).First().Left, 1);
    }

    /// <summary>
    /// A float or a positioned box after the newline has its place on the line below, though that is no line of the block. A float
    /// went to the top of the block instead, up beside the text before the newline.
    /// </summary>
    [Theory]
    [InlineData("\n", "float:left", 20, 30)]
    [InlineData("aa\n", "float:left", 20, 30)]
    [InlineData("aa\n\n", "float:left", 40, 50)]
    [InlineData("\n", "position:absolute", 20, 20)]
    [InlineData("aa\n", "position:absolute", 20, 20)]
    public void What_Is_Out_Of_The_Flow_Is_Below_That_Line(string text, string style, double top, double height)
    {
        var box = LayOut("display:inline-block", $"{text}<i style='{style};width:8px;height:10px'></i>");

        Assert.Equal(top, MarkupBoxes.Find(box, "i").Location.Y - box.Location.Y, 1);
        Assert.Equal(height, box.Size.Height, 1);
    }

    /// <summary>A box 200px wide with 20px lines and <c>white-space: pre</c>, on a page of its own.</summary>
    private static CssBox LayOut(string style, string content)
    {
        var page = new LayoutTestPage("800px");
        var box = MarkupBoxes.Add(page.Block, $"<div style='width:200px;line-height:20px;white-space:pre;{style}'>{content}</div>");
        page.Layout();
        return box;
    }

    /// <summary>Line boxes produced for <paramref name="text"/> under <c>white-space: pre</c>.</summary>
    private static int LineCount(string text) => Layout(text).LineBoxes.Count;

    /// <summary>Laid-out content height of a <c>white-space: pre</c> block holding <paramref name="text"/>.</summary>
    private static double Height(string text)
    {
        var block = Layout(text);
        return block.ActualBottom - block.Location.Y;
    }

    private static CssBox Layout(string text)
    {
        var root = new CssBox(null, null, BaseUrl)
        {
            Location = new PointF(0, 0),
            Size = new SizeF(400, 400),
            Display = CssConstants.Block,
            FontSize = "16px",
            WhiteSpace = CssConstants.Pre,
            LayoutEnvironment = new StubLayoutEnvironment(),
        };

        var block = new CssBox(root, null, BaseUrl)
        {
            Location = new PointF(0, 0),
            Size = new SizeF(400, 0),
            Display = CssConstants.Block,
            FontSize = "16px",
            WhiteSpace = CssConstants.Pre,
        };

        var content = new CssBox(block, null, BaseUrl)
        {
            Display = CssConstants.Inline,
            FontSize = "16px",
            WhiteSpace = CssConstants.Pre,
            Text = text.AsMemory(),
        };
        content.ParseToWords();

        root.PerformLayout(root.LayoutEnvironment);
        return block;
    }

    private sealed class StubLayoutEnvironment : ILayoutEnvironment
    {
        public Broiler.Graphics.Text.ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => new StubFont(size);
        public SizeF MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text) => new((float)(text.Length * 8), (float)font.Height);
        public void MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text, double maxWidth, out int charFit, out double charFitWidth) { charFit = text.Length; charFitWidth = text.Length * 8; }
        public double GetWhitespaceWidth(Broiler.Graphics.Text.ILayoutFont font) => 8;
        public ImageIntrinsics GetImageIntrinsics(object imageHandle) => default;
        public Broiler.Graphics.Color.BColor ParseColor(string value) => default;
        public void RequestRefresh(bool relayout) { }
        public SizeF ViewportSize => new(1000, 1000);
        public PointF RootLocation => PointF.Empty;
        public SizeF ActualSize { get; set; }
        public bool AvoidGeometryAntialias => false;
        public SizeF PageSize => new(1000, 1000);
        public int MarginTop => 0;
        public void ReportLayoutError(string message, Exception? exception = null) { }
        public bool AvoidAsyncImagesLoading => true;
        public bool AvoidImagesLateLoading => true;
        public ILayoutImageLoader CreateImageLoader(Action<object?, RectangleF, bool> onComplete) => null!;
        public string FormatListMarker(int number, string style) => string.Empty;
    }

    private sealed class StubFont(double size) : Broiler.Graphics.Text.ILayoutFont
    {
        public double Size { get; } = size;
        public double Height => Size;
        public double UnderlineOffset => 0;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }
}
