using System;
using System.Collections.Generic;
using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A layout pass that starts while another one is still running over the same box tree
/// must not fail the outer pass.
/// </summary>
/// <remarks>
/// <para>
/// Layout calls back into the host while it flows — text measurement is the call it makes
/// for every word, and an image load can complete on the same stack — and a host that
/// re-enters <c>PerformLayout</c> from one of those callbacks lands inside an in-flight
/// <c>CreateLineBoxes</c>. That is not hypothetical: it is the reported crash, an
/// <c>ArgumentException</c> ("An item with the same key has already been added") from
/// <c>CssLineBox.AssignRectanglesToBoxes</c>, seen in the browser on pages such as
/// html5test.com and not in a single-shot capture, which never re-enters.
/// </para>
/// <para>
/// The sequence is a consequence of <c>CreateLineBoxes</c> emptying
/// <c>CssBox.LineBoxes</c> when it starts. The outer pass clears the list and begins
/// flowing; the inner pass clears it again — dropping the line the outer pass is still
/// filling — builds its own lines and assigns them to the boxes; the outer pass then
/// resumes and walks what is now the inner pass's list, so the first line it assigns has
/// already been assigned. <c>PerformLayout</c> catches the exception as a layout error, so
/// the failure is silent and the block simply loses the rest of its lines.
/// </para>
/// <para>
/// The tests drive it through <c>MeasureText</c> because that is a real callback made from
/// inside <c>FlowBox</c>, which is where the reported stack sits.
/// </para>
/// </remarks>
public sealed class LineBoxReentrantLayoutTests
{
    private static readonly Uri BaseUrl = new("file:///reentrant.html");

    // The crash itself: nothing is reported, so the outer pass ran to the end.
    [Fact(Timeout = 600000)]
    public void A_Layout_Re_Entered_From_A_Host_Callback_Reports_No_Error()
    {
        var environment = new ReentrantLayoutEnvironment { ReenterOn = "beta" };
        var (root, _) = Paragraph(environment);
        environment.Reenter = () => root.PerformLayout(environment);

        root.PerformLayout(environment);

        Assert.True(environment.ReenterFired, "the callback never re-entered, so nothing was tested");
        Assert.Empty(environment.Errors);
    }

    // ...and the pass that finished last is the one the boxes agree with, which is what the
    // paint walker and FragmentTreeBuilder read back out of CssBox.Rectangles.
    [Fact(Timeout = 600000)]
    public void The_Boxes_Carry_The_Rectangles_Of_The_Lines_They_Are_On()
    {
        var environment = new ReentrantLayoutEnvironment { ReenterOn = "beta" };
        var (root, paragraph) = Paragraph(environment);
        environment.Reenter = () => root.PerformLayout(environment);

        root.PerformLayout(environment);

        Assert.NotEmpty(paragraph.LineBoxes);

        foreach (var line in paragraph.LineBoxes)
        {
            foreach (var (box, rectangle) in line.Rectangles)
            {
                Assert.True(
                    box.Rectangles.TryGetValue(line, out var assigned),
                    "a box named by a line box did not receive that line's rectangle");
                Assert.Equal(rectangle, assigned);
            }
        }
    }

    // A line the outer pass walks again is justified from where the flow put its words. The inner pass
    // has moved them all apart, and the outer one put those from "cc" on back: stretched from there, "bb"
    // would be moved twice.
    [Fact(Timeout = 600000)]
    public void A_Justified_Line_Re_Entered_Is_Stretched_Once()
    {
        var environment = new ReentrantLayoutEnvironment { ReenterOn = "cc" };
        var (root, paragraph) = Paragraph(environment, "aa ", "bb ", "cc ", "dd ", "eeeeee ", "ff");
        paragraph.Width = "151px";
        paragraph.TextAlign = CssConstants.Justify;
        environment.Reenter = () => root.PerformLayout(environment);

        root.PerformLayout(environment);

        Assert.True(environment.ReenterFired, "the callback never re-entered, so nothing was tested");
        Assert.Equal([0, 25.75, 51.5, 77.25, 103], paragraph.LineBoxes[0].Words.Select(word => word.Left));
    }

    // The last line of the text is still the last where the outer pass puts another after it, with the words
    // that were yet to come. Taken for one that the text wraps from, it was stretched, and "gg" 135px along.
    [Fact(Timeout = 600000)]
    public void The_Last_Line_Of_A_Justified_Block_Re_Entered_Is_Not_Stretched()
    {
        var environment = new ReentrantLayoutEnvironment { ReenterOn = "ff" };
        var (root, paragraph) = Paragraph(environment, "aa ", "bb ", "cc ", "dd ", "eeeeee ", "ff ", "gg");
        paragraph.Width = "151px";
        paragraph.TextAlign = CssConstants.Justify;
        environment.Reenter = () => root.PerformLayout(environment);

        root.PerformLayout(environment);

        Assert.True(environment.ReenterFired, "the callback never re-entered, so nothing was tested");
        Assert.Equal([0, 24], paragraph.LineBoxes[1].Words.Select(word => word.Left));
    }

    // ...and so is the place of a positioned box beside one of them, here "bb".
    [Fact(Timeout = 600000)]
    public void A_Positioned_Box_On_A_Justified_Line_Re_Entered_Is_Moved_Once()
    {
        var environment = new ReentrantLayoutEnvironment { ReenterOn = "cc" };
        var (root, paragraph) = Paragraph(environment, "aa ", "", "bb ", "cc ", "dd ", "eeeeee ", "ff");
        paragraph.Width = "151px";
        paragraph.TextAlign = CssConstants.Justify;
        paragraph.Boxes[1].Position = CssConstants.Absolute;
        environment.Reenter = () => root.PerformLayout(environment);

        root.PerformLayout(environment);

        Assert.True(environment.ReenterFired, "the callback never re-entered, so nothing was tested");
        Assert.Equal(25.75, paragraph.Boxes[1].InlineStaticPosition?.X);
    }

    // The guard against fixing it by making the pass tolerant of anything: an ordinary
    // layout, with nothing re-entering, still projects every rectangle exactly once.
    [Fact(Timeout = 600000)]
    public void An_Ordinary_Layout_Still_Assigns_Every_Rectangle()
    {
        var environment = new ReentrantLayoutEnvironment();
        var (root, paragraph) = Paragraph(environment);

        root.PerformLayout(environment);

        Assert.Empty(environment.Errors);

        var line = Assert.Single(paragraph.LineBoxes);
        Assert.NotEmpty(line.Rectangles);

        foreach (var (box, rectangle) in line.Rectangles)
            Assert.Equal(rectangle, box.Rectangles[line]);
    }

    // The line the reported exception named had no words: the message renders the key with
    // CssLineBox.ToString(), which joins the line's words, so it printed as empty. A line box
    // holds rectangles as well as words — an atomic inline is on the line as a rectangle and
    // puts no word there — so a wordless line is assigned like any other, and duplicates the
    // same way when a forced break moves the text that follows onto the next line.
    [Fact(Timeout = 600000)]
    public void A_Line_With_No_Words_Is_Re_Entered_The_Same_Way()
    {
        var environment = new ReentrantLayoutEnvironment { ReenterOn = "beta" };
        var (root, paragraph) = AtomicInlineThenBrokenText(environment);
        environment.Reenter = () => root.PerformLayout(environment);

        root.PerformLayout(environment);

        Assert.True(environment.ReenterFired, "the callback never re-entered, so nothing was tested");
        Assert.Empty(environment.Errors);

        var first = paragraph.LineBoxes[0];
        Assert.Empty(first.Words);
        Assert.NotEmpty(first.Rectangles);
    }

    // ...and the reason a wordless line cannot collide with another one: the map is keyed by
    // the line box itself, not by its text. Two empty lines both render as "" in the
    // exception message and are still separate keys. Giving CssLineBox value equality — or a
    // GetHashCode over its words — would make that message literally true and turn the
    // duplicate into a real one, so this is what says it must not gain either.
    [Fact(Timeout = 600000)]
    public void Line_Boxes_Are_Keyed_By_Identity_Rather_Than_By_Their_Text()
    {
        var (_, paragraph) = Paragraph(new ReentrantLayoutEnvironment());
        var box = paragraph.Boxes[0];

        var first = new CssLineBox(paragraph);
        var second = new CssLineBox(paragraph);

        Assert.Equal(string.Empty, first.ToString());
        Assert.Equal(first.ToString(), second.ToString());

        box.Rectangles[first] = new RectangleF(0, 0, 10, 10);
        box.Rectangles[second] = new RectangleF(0, 10, 10, 10);

        Assert.Equal(2, box.Rectangles.Count);
        Assert.Equal(new RectangleF(0, 0, 10, 10), box.Rectangles[first]);
        Assert.Equal(new RectangleF(0, 10, 10, 10), box.Rectangles[second]);
    }

    /// <summary>
    /// A block whose children are three inline boxes with words — the shape the reported
    /// stack was flowing (a paragraph of inline links) and the smallest one that has a
    /// word measured after the flow has begun — or boxes with the words given.
    /// </summary>
    private static (CssBox Root, CssBox Paragraph) Paragraph(ILayoutEnvironment environment, params string[] words)
    {
        var root = new CssBox(null, null, BaseUrl)
        {
            Location = new PointF(0, 0),
            Size = new SizeF(400, 400),
            Display = CssConstants.Block,
            FontSize = "16px",
            LayoutEnvironment = environment,
        };

        var paragraph = new CssBox(root, null, BaseUrl)
        {
            Location = new PointF(0, 0),
            Size = new SizeF(400, 0),
            Display = CssConstants.Block,
            FontSize = "16px",
        };

        foreach (var word in words is [] ? ["alpha", "beta", "gamma"] : words)
        {
            var inline = new CssBox(paragraph, null, BaseUrl)
            {
                Display = CssConstants.Inline,
                FontSize = "16px",
                Text = word.AsMemory(),
            };

            inline.ParseToWords();
        }

        return (root, paragraph);
    }

    /// <summary>
    /// A block holding an inline-block, then preserved text that opens with a newline. An
    /// atomic inline is on its parent's line as a rectangle and puts no word there — its own
    /// text belongs to its own line boxes — and the forced break moves the text that follows
    /// onto a second line. The first line is therefore left carrying a rectangle and nothing
    /// else, which is the wordless line the reported exception named.
    /// </summary>
    /// <remarks>
    /// A soft wrap would not produce it (CSS Text §5.1 forbids breaking a line before its
    /// first inline content, so the word joins the rectangle-only line instead), and an empty
    /// plain inline would not either — <c>FlowBox</c> deliberately records those on
    /// <c>Location</c> rather than as a line rectangle, to keep the line invisible.
    /// </remarks>
    private static (CssBox Root, CssBox Paragraph) AtomicInlineThenBrokenText(ILayoutEnvironment environment)
    {
        var root = new CssBox(null, null, BaseUrl)
        {
            Location = new PointF(0, 0),
            Size = new SizeF(400, 400),
            Display = CssConstants.Block,
            FontSize = "16px",
            WhiteSpace = CssConstants.Pre,
            LayoutEnvironment = environment,
        };

        var paragraph = new CssBox(root, null, BaseUrl)
        {
            Location = new PointF(0, 0),
            Size = new SizeF(400, 0),
            Display = CssConstants.Block,
            FontSize = "16px",
            WhiteSpace = CssConstants.Pre,
        };

        var atomic = new CssBox(paragraph, null, BaseUrl)
        {
            Display = CssConstants.InlineBlock,
            FontSize = "16px",
            WhiteSpace = CssConstants.Pre,
        };

        var inside = new CssBox(atomic, null, BaseUrl)
        {
            Display = CssConstants.Inline,
            FontSize = "16px",
            WhiteSpace = CssConstants.Pre,
            Text = "inside".AsMemory(),
        };

        inside.ParseToWords();

        var text = new CssBox(paragraph, null, BaseUrl)
        {
            Display = CssConstants.Inline,
            FontSize = "16px",
            WhiteSpace = CssConstants.Pre,
            Text = "\nbeta".AsMemory(),
        };

        text.ParseToWords();

        return (root, paragraph);
    }

    /// <summary>
    /// A host that re-enters layout once, from the text measurement of
    /// <see cref="ReenterOn"/> — a callback layout makes from inside <c>FlowBox</c>.
    /// </summary>
    private sealed class ReentrantLayoutEnvironment : ILayoutEnvironment
    {
        public string? ReenterOn { get; init; }

        public Action? Reenter { get; set; }

        public bool ReenterFired { get; private set; }

        public List<Exception> Errors { get; } = [];

        public SizeF MeasureText(Broiler.Graphics.Text.ILayoutFont font, string text)
        {
            if (!ReenterFired && Reenter != null && text == ReenterOn)
            {
                ReenterFired = true;
                Reenter();
            }

            return new((float)(text.Length * 8), (float)font.Height);
        }

        public void ReportLayoutError(string message, Exception? exception = null)
        {
            if (exception != null)
                Errors.Add(exception);
        }

        public Broiler.Graphics.Text.ILayoutFont GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures = null) => new StubFont(size);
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
