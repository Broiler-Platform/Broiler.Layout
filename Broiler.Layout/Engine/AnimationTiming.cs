using System;

namespace Broiler.Layout.Engine;

/// <summary>When an animation runs, and how often and which way. The times are in seconds.</summary>
internal readonly record struct AnimationTiming(
    double Duration, double Delay, double Iterations, string Direction, string FillMode, bool IsPaused)
{
    /// <summary>
    /// Where the animation is between its first keyframe, at 0, and its last one, at 1, so long after the page has been shown, or at its
    /// end if there is no <paramref name="time"/>. Null if it has no effect: before it starts and after it ends, unless its fill mode
    /// says otherwise, and at its end if it has none (Web Animations 1 §4.5 to §4.9).
    /// </summary>
    public double? PositionAt(TimeSpan? time)
    {
        double length = Duration > 0 && Iterations > 0 ? Duration * Iterations : 0;

        // One that is paused stays where it starts.
        double now = IsPaused ? 0 : time?.TotalSeconds ?? double.PositiveInfinity;
        if (double.IsInfinity(now) && double.IsInfinity(length))
            return null;

        double elapsed = now - Delay;
        bool isBefore = elapsed < 0, isAfter = !isBefore && elapsed >= length;
        if (isBefore && FillMode is not ("backwards" or "both") || isAfter && FillMode is not ("forwards" or "both"))
            return null;

        // How many times it has run. Without a duration it has done so once, if it repeats for ever.
        double rounds = isBefore ? 0 : !isAfter ? elapsed / Duration : double.IsInfinity(Iterations) ? 1 : Iterations;
        double round = Math.Floor(rounds), position = rounds - round;

        // At the end it is at the last keyframe of its last round, and not at the first one of another.
        if (isAfter && position == 0 && round > 0)
            (round, position) = (round - 1, 1);

        bool isReversed = Direction switch
        {
            "reverse" => true,
            "alternate" => round % 2 == 1,
            "alternate-reverse" => round % 2 == 0,
            _ => false,
        };
        return isReversed ? 1 - position : position;
    }
}
