namespace Broiler.Layout.Tests;

/// <summary>
/// <see cref="StandardsModeAttribute"/> itself, on a thread that is in quirks mode before the test, and has to be after it.
/// </summary>
[StandardsMode]
public sealed class StandardsModeAttributeTests : IDisposable
{
    private readonly bool _previous = DocumentModeContext.CurrentQuirksMode;

    public StandardsModeAttributeTests() => DocumentModeContext.CurrentQuirksMode = true;

    [Fact]
    public void A_Test_Is_In_Standards_Mode() => Assert.False(DocumentModeContext.CurrentQuirksMode);

    [Fact(Timeout = 600000)]
    public void A_Test_With_A_Timeout_Is_In_Standards_Mode() => Assert.False(DocumentModeContext.CurrentQuirksMode);

    public void Dispose()
    {
        bool after = DocumentModeContext.CurrentQuirksMode;
        DocumentModeContext.CurrentQuirksMode = _previous;
        Assert.True(after);
    }
}
