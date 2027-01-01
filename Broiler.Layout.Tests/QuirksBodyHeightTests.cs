using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// In quirks mode the body ends with the viewport (https://quirks.spec.whatwg.org/, "the body element fills the html element quirk").
/// That is where its bottom margin ends, as it has collapsed with that of its last child.
/// </summary>
/// <remarks>
/// The body's own margin was taken for it, at the top and at the bottom. Each page that began and ended with a paragraph was 16px
/// longer than the viewport, however short it was. The places here are Chromium's, in a viewport of 200px.
/// </remarks>
public sealed class QuirksBodyHeightTests
{
    [Theory]
    [InlineData("margin:8px", "", 8, 184, 200)]
    [InlineData("margin:8px", "margin:30px 0", 30, 140, 200)]
    [InlineData("margin:8px", "margin:3px 0", 8, 184, 200)]
    [InlineData("margin:0", "margin:30px 0", 30, 140, 200)]
    [InlineData("margin:8px;padding:5px", "margin:30px 0", 8, 184, 200)]
    [InlineData("margin:8px", "margin-bottom:-20px", 8, 204, 200)]
    [InlineData("margin:8px", "height:500px;margin:30px 0", 30, 500, 560)]
    [InlineData("margin:8px;height:50px", "margin:30px 0", 30, 50, 200)]
    public void It_Ends_With_The_Viewport_With_Its_Margin(string body, string child, int top, int height, int document)
    {
        var page = new LayoutTestPage("400px") { View = new(400, 200) };
        try
        {
            DocumentModeContext.CurrentQuirksMode = true;
            page.Root.Boxes.Clear();
            var html = Tagged(page.Root, "html", "");
            var box = Tagged(html, "body", body);
            Styled(box, "height:20px;" + child);
            page.Layout();

            Assert.Equal((top, height, document), ((int)box.Location.Y, (int)box.Size.Height, (int)html.Size.Height));
        }
        finally
        {
            DocumentModeContext.CurrentQuirksMode = false;
        }
    }
}
