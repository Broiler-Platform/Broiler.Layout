using System;

namespace Broiler.Layout.Engine;

/// <summary>
/// How long a page has been shown when it is drawn, for a host that compares it with the picture of a browser. Animations are drawn as
/// they are at that time. Without one they are drawn as they end (<see cref="CssAnimationResolver"/>).
/// </summary>
/// <remarks>
/// It is for the WPT runner, whose pictures of Chromium are taken right after loading, or after the delay that a test asks for. Thread-static
/// and scope-restoring, like the engine's other render levers (<see cref="DocumentRoot.Current"/>).
/// </remarks>
internal static class AnimationTime
{
    /// <summary>The time for this thread's render, or <see langword="null"/> to draw animations as they end.</summary>
    [ThreadStatic]
    public static TimeSpan? Current;

    /// <summary>Sets <see cref="Current"/> for the lifetime of the returned scope, and restores the previous value when it is disposed.</summary>
    public static IDisposable Pin(TimeSpan time)
    {
        var scope = new Scope(Current);
        Current = time;
        return scope;
    }

    private sealed class Scope(TimeSpan? previous) : IDisposable
    {
        public void Dispose() => Current = previous;
    }
}
