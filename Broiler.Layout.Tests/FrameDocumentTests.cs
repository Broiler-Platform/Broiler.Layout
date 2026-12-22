using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The document in a frame is laid out on its own, as a page is: its margins and its floats stay in the
/// frame, and the page's floats stay out of it.
/// </summary>
/// <remarks>
/// <para>
/// It was laid out as an ordinary block of the frame. The top margin of its body, or of the first block
/// in that, collapsed through its root element (CSS2.1 §8.3.1) and through a frame without a border or
/// padding, and moved the frame, with whatever began at its top. The document was then moved back to
/// where the frame had been, which also took that much off the height of every box in it: a 2000px block
/// in a body with the 8px margin that every body has by default was 1992px tall, 8px too high, in a
/// frame 8px too low.
/// </para>
/// <para>
/// Each place is where Chromium 159 puts the box. The page's body has no margin; unless the test says
/// otherwise it holds a 100px block and then the frame, a 300×200px block 20px from the left. The body of
/// the document in the frame holds a 100×2000px block with one word in it.
/// </para>
/// </remarks>
public sealed class FrameDocumentTests
{
    private readonly LayoutTestPage _page = new("1024px");
    private readonly CssBox _body;

    public FrameDocumentTests() => _body = Styled(_page.Block, string.Empty);

    /// <summary>
    /// The margins of the document's body, on every side, and those above and below the block in it; and
    /// what comes of them: the height of the root element, and how far down it the body and the block are.
    /// </summary>
    public static TheoryData<string, int, int, int, int, int> Margins()
    {
        var margins = new TheoryData<string, int, int, int, int, int>();

        foreach (string element in new[] { "iframe", "object" })
        {
            // The body's margin, the first child's, and both.
            margins.Add(element, 8, 0, 0, 2016, 8);
            margins.Add(element, 30, 0, 0, 2060, 30);
            margins.Add(element, 0, 30, 0, 2030, 30);
            margins.Add(element, 8, 30, 0, 2038, 30);
            margins.Add(element, 30, 10, 0, 2060, 30);

            // Negative ones, which take the body above the frame.
            margins.Add(element, 8, -20, 0, 1996, -12);
            margins.Add(element, 0, -20, 0, 1980, -20);
            margins.Add(element, -10, 0, 0, 1980, -10);
            margins.Add(element, -10, 30, 0, 2010, 20);
            margins.Add(element, -10, -20, 0, 1970, -20);

            // Those at the end of the document, which the root element holds as well.
            margins.Add(element, 0, 0, 40, 2040, 0);
            margins.Add(element, 8, 0, 40, 2048, 8);
            margins.Add(element, 30, 0, 10, 2060, 30);
            margins.Add(element, 8, 0, -15, 2001, 8);
        }

        return margins;
    }

    /// <summary>
    /// The root element begins at the top of the frame and holds the margins, and the frame and the block
    /// after it are where they are with nothing in the frame.
    /// </summary>
    [Theory]
    [MemberData(nameof(Margins))]
    public void Margins_Stay_In_The_Frame(string element, int bodyMargin, int above, int below, int rootHeight, int top)
    {
        Styled(_body, "height:100px");
        var frame = Styled(_body, "margin-left:20px;width:300px;height:200px");
        var body = BodyIn(frame, element, bodyMargin);
        var block = BlockIn(body, $"margin-top:{above}px;margin-bottom:{below}px");
        var after = Styled(_body, "height:10px");
        _page.Layout();

        Assert.Equal(new RectangleF(20, 100, 300, 200), frame.Bounds);
        Assert.Equal(new RectangleF(20, 100, 300, rootHeight), body.ParentBox!.Bounds);
        Assert.Equal(new RectangleF(20 + bodyMargin, 100 + top, 300 - 2 * bodyMargin, 2000), body.Bounds);
        Assert.Equal(new RectangleF(20 + bodyMargin, 100 + top, 100, 2000), block.Bounds);
        Assert.Equal(100 + top, block.Boxes[0].Words[0].Top);
        Assert.Equal(300, after.Location.Y);
    }

    /// <summary>
    /// The same in a 200×120px frame at the start of a frame's document, whose own body has 8px margins:
    /// they stay in the outer frame, and the inner document's in the inner one.
    /// </summary>
    [Theory]
    [MemberData(nameof(Margins))]
    public void Margins_Stay_In_A_Frame_In_A_Frame(string element, int bodyMargin, int above, int below, int rootHeight, int top)
    {
        Styled(_body, "height:100px");
        var outer = Styled(_body, "margin-left:20px;width:300px;height:200px");
        var outerBody = BodyIn(outer, element, 8);
        var inner = Styled(outerBody, "width:200px;height:120px");
        var body = BodyIn(inner, element, bodyMargin);
        var block = BlockIn(body, $"margin-top:{above}px;margin-bottom:{below}px");
        _page.Layout();

        Assert.Equal(new RectangleF(20, 100, 300, 200), outer.Bounds);
        Assert.Equal(new RectangleF(20, 100, 300, 136), outerBody.ParentBox!.Bounds);
        Assert.Equal(new RectangleF(28, 108, 284, 120), outerBody.Bounds);
        Assert.Equal(new RectangleF(28, 108, 200, 120), inner.Bounds);
        Assert.Equal(new RectangleF(28, 108, 200, rootHeight), body.ParentBox!.Bounds);
        Assert.Equal(new RectangleF(28 + bodyMargin, 108 + top, 200 - 2 * bodyMargin, 2000), body.Bounds);
        Assert.Equal(new RectangleF(28 + bodyMargin, 108 + top, 100, 2000), block.Bounds);
    }

    /// <summary>
    /// A frame that the page begins with leaves the page's body at the top. The document's 30px margin
    /// collapsed on through that as well, and moved the whole page down.
    /// </summary>
    [Theory]
    [InlineData("iframe")]
    [InlineData("object")]
    public void A_Frame_The_Page_Begins_With_Does_Not_Move_The_Page(string element)
    {
        var frame = Styled(_body, "width:300px;height:200px");
        var body = BodyIn(frame, element, 30);
        BlockIn(body);
        var after = Styled(_body, "height:10px");
        _page.Layout();

        Assert.Equal(new RectangleF(0, 0, 1024, 210), _body.Bounds);
        Assert.Equal(new RectangleF(0, 0, 300, 200), frame.Bounds);
        Assert.Equal(30, body.Location.Y);
        Assert.Equal(200, after.Location.Y);
    }

    /// <summary>
    /// In a frame with a 5px border and 3px of padding, the document begins inside those. They kept its
    /// margin from moving the frame, but the block was 8px too high and 1992px tall there too.
    /// </summary>
    [Theory]
    [InlineData("iframe")]
    [InlineData("object")]
    public void The_Document_Begins_Inside_The_Frames_Border_And_Padding(string element)
    {
        Styled(_body, "height:100px");
        var frame = Styled(_body, "margin-left:20px;width:300px;height:200px");
        frame.BorderTopStyle = frame.BorderRightStyle = frame.BorderBottomStyle = frame.BorderLeftStyle = CssConstants.Solid;
        frame.BorderTopWidth = frame.BorderRightWidth = frame.BorderBottomWidth = frame.BorderLeftWidth = "5px";
        frame.PaddingTop = frame.PaddingRight = frame.PaddingBottom = frame.PaddingLeft = "3px";
        var body = BodyIn(frame, element, 8);
        var block = BlockIn(body);
        _page.Layout();

        Assert.Equal(new RectangleF(20, 100, 316, 216), frame.Bounds);
        Assert.Equal(new RectangleF(28, 108, 300, 2016), body.ParentBox!.Bounds);
        Assert.Equal(new RectangleF(36, 116, 100, 2000), block.Bounds);
    }

    /// <summary>
    /// The root element's own margin is in the frame too. It moved the frame.
    /// </summary>
    [Theory]
    [InlineData("iframe")]
    [InlineData("object")]
    public void The_Root_Elements_Margin_Stays_In_The_Frame(string element)
    {
        Styled(_body, "height:100px");
        var frame = Styled(_body, "margin-left:20px;width:300px;height:200px");
        var body = BodyIn(frame, element, 0);
        SetMargins(body.ParentBox!, 20);
        var block = BlockIn(body);
        _page.Layout();

        Assert.Equal(new RectangleF(20, 100, 300, 200), frame.Bounds);
        Assert.Equal(new RectangleF(40, 120, 260, 2000), body.ParentBox!.Bounds);
        Assert.Equal(new RectangleF(40, 120, 100, 2000), block.Bounds);
    }

    /// <summary>
    /// A float of the page that reaches into the frame is no float of the document's: a block with
    /// <c>clear: both</c> begins the document. It went below the page's float, 500px down.
    /// </summary>
    [Theory]
    [InlineData("iframe")]
    [InlineData("object")]
    public void A_Float_Of_The_Page_Does_Not_Reach_Into_The_Document(string element)
    {
        Float(_body, CssConstants.Left, 120, 500);
        var frame = Styled(_body, "width:300px;height:200px");
        var body = BodyIn(frame, element, 8);
        var block = BlockIn(body, "clear:both");
        _page.Layout();

        Assert.Equal(new RectangleF(frame.Location, new SizeF(300, 2016)), body.ParentBox!.Bounds);
        Assert.Equal(new RectangleF(frame.Location.X + 8, frame.Location.Y + 8, 100, 2000), block.Bounds);
    }

    /// <summary>
    /// Nor is a float of the document one of the page's: the page's block with <c>clear: both</c> is
    /// right below the frame. After an <c>&lt;object&gt;</c>, whose document is there as the page is laid
    /// out, it went below the float in it, 2000px down.
    /// </summary>
    [Theory]
    [InlineData("iframe")] // a control
    [InlineData("object")]
    public void A_Float_Of_The_Document_Does_Not_Reach_Into_The_Page(string element)
    {
        var frame = Styled(_body, "width:300px;height:200px");
        BlockIn(BodyIn(frame, element, 0), "float:left");
        var after = Styled(_body, "clear:both;height:10px");
        _page.Layout();

        Assert.Equal(200, after.Location.Y);
    }

    /// <summary>
    /// What an <c>&lt;object&gt;</c> holds for a browser that cannot show its data does not move the
    /// document: it is at the frame's top. It was laid out below a 30px block there and moved back up,
    /// which took those 30px and its margin off the height of the block in it.
    /// </summary>
    [Fact]
    public void What_The_Frame_Holds_Before_The_Document_Does_Not_Move_It()
    {
        Styled(_body, "height:100px");
        var frame = Styled(_body, "margin-left:20px;width:300px;height:200px");
        Styled(frame, "height:30px");
        var body = BodyIn(frame, "object", 8);
        var block = BlockIn(body);
        _page.Layout();

        Assert.Equal(new RectangleF(20, 100, 300, 2016), body.ParentBox!.Bounds);
        Assert.Equal(new RectangleF(28, 108, 100, 2000), block.Bounds);
        Assert.Equal(108, block.Boxes[0].Words[0].Top);
    }

    /// <summary>
    /// Laid out again, everything is where it was. The block in an <c>&lt;iframe&gt;</c>'s document was
    /// 30px further down and 30px taller the second time.
    /// </summary>
    [Theory]
    [InlineData("iframe")]
    [InlineData("object")]
    public void A_Second_Layout_Gives_The_Same_Places(string element)
    {
        Styled(_body, "height:100px");
        var frame = Styled(_body, "margin-left:20px;width:300px;height:200px");
        var body = BodyIn(frame, element, 30);
        var block = BlockIn(body);
        var after = Styled(_body, "height:10px");
        _page.Layout();
        _page.Layout();

        Assert.Equal(new RectangleF(20, 100, 300, 200), frame.Bounds);
        Assert.Equal(new RectangleF(20, 100, 300, 2060), body.ParentBox!.Bounds);
        Assert.Equal(new RectangleF(50, 130, 100, 2000), block.Bounds);
        Assert.Equal(300, after.Location.Y);
    }

    /// <summary>
    /// Control: padding on the document's body moves what is in it, and nothing else.
    /// </summary>
    [Theory]
    [InlineData("iframe")]
    [InlineData("object")]
    public void Control_Padding_Stays_In_The_Frame(string element)
    {
        Styled(_body, "height:100px");
        var frame = Styled(_body, "margin-left:20px;width:300px;height:200px");
        var body = BodyIn(frame, element, 0);
        body.PaddingTop = body.PaddingRight = body.PaddingBottom = body.PaddingLeft = "30px";
        var block = BlockIn(body);
        _page.Layout();

        Assert.Equal(new RectangleF(20, 100, 300, 200), frame.Bounds);
        Assert.Equal(new RectangleF(20, 100, 300, 2060), body.Bounds);
        Assert.Equal(new RectangleF(50, 130, 100, 2000), block.Bounds);
    }

    /// <summary>
    /// The body of a document put in <paramref name="frame"/> as Broiler.HTML puts one there: in a root
    /// element, in the box of the nested browsing context. While the page itself is laid out, an
    /// <c>iframe</c>'s is not displayed, and an <c>object</c>'s is.
    /// </summary>
    private static CssBox BodyIn(CssBox frame, string element, int margin)
    {
        var context = Styled(frame, element == "iframe" ? "display:none" : "display:block");
        context.IsNestedBrowsingContextRoot = true;

        var root = new CssBox(context, new HtmlTag("html", false, null), new Uri("file:///frame.html")) { Display = CssConstants.Block };
        return Box(root, body => SetMargins(body, margin));
    }

    /// <summary>The 100×2000px block with a word in it, in <paramref name="body"/>.</summary>
    private static CssBox BlockIn(CssBox body, string style = "")
    {
        var block = Styled(body, "width:100px;height:2000px;" + style);
        Words(block, "X");
        return block;
    }

    private static void SetMargins(CssBox box, int margin) =>
        box.MarginTop = box.MarginRight = box.MarginBottom = box.MarginLeft = margin + "px";
}
