using System.Reflection;
using Xunit.v3;

namespace Broiler.Layout.Tests;

/// <summary>
/// Runs every test of a class in standards mode, and puts the mode of the thread back after it. For classes that lay out
/// boxes of their own; a <see cref="LayoutTestPage"/> sets the mode by itself.
/// </summary>
/// <remarks>
/// The mode is kept per thread. A test runs on a pooled one, which may be in the mode of another test's document still,
/// or in that of a document whose images were prefetched on it. In quirks mode <c>&lt;html&gt;</c> and
/// <c>&lt;body&gt;</c> fill the view, a <c>&lt;table&gt;</c> does not inherit its font, and some keywords of
/// <c>font-size</c> have other sizes in monospace, so a test that has one of these and sets no mode can fail now and then.
/// </remarks>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class StandardsModeAttribute : BeforeAfterTestAttribute
{
    // Per thread, as the mode is: the tests of a class share one attribute. A test without an await stays on its thread
    // from before its constructor until after it is disposed, with a timeout as well.
    [ThreadStatic]
    private static bool _previous;

    public override void Before(MethodInfo methodUnderTest, IXunitTest test)
    {
        _previous = DocumentModeContext.CurrentQuirksMode;
        DocumentModeContext.CurrentQuirksMode = false;
    }

    public override void After(MethodInfo methodUnderTest, IXunitTest test) =>
        DocumentModeContext.CurrentQuirksMode = _previous;
}
