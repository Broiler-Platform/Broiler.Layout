namespace Broiler.Layout.Tests;

/// <summary><see cref="LayoutTestPage"/> itself.</summary>
public sealed class LayoutTestPageTests
{
    /// <summary>
    /// A page is in standards mode, whatever the thread did before. The image prefetch leaves the mode of its document
    /// on the pooled threads it uses, and a test of a vertical page that ran on one after a document in quirks mode
    /// failed.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Page_Is_In_Standards_Mode()
    {
        bool before = DocumentModeContext.CurrentQuirksMode;
        try
        {
            DocumentModeContext.CurrentQuirksMode = true;
            _ = new LayoutTestPage("100px");
            Assert.False(DocumentModeContext.CurrentQuirksMode);
        }
        finally
        {
            DocumentModeContext.CurrentQuirksMode = before;
        }
    }
}
