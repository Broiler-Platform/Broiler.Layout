using System;

namespace Broiler.Layout.Engine;

/// <summary>
/// Feature gate for vertical writing-mode flow (logical layout + post-layout
/// coordinate transform).
///
/// Enabled by default; set the environment variable <c>BROILER_VERTICAL_FLOW</c>
/// to <c>0</c> to fall back to the legacy dimension-swap-only path (which does
/// not rotate content flow). When enabled, it lays vertical-lr / vertical-rl
/// subtrees out in a logical horizontal frame and rotates box/line/word
/// positions into physical space (Stage 1), sets the characters upright or on
/// their side (Stages 2 and 3, <see cref="VerticalText"/>), and keeps multi-column
/// content as a single logical block run so the rotation places it along the block
/// axis (Stage 4b). All gating is behind <see cref="CssBoxProperties.IsVerticalWritingMode"/>
/// checks, so horizontal-tb rendering is unaffected either way.
///
/// Known limitations: the margins of the boxes inside are taken for those of the
/// logical frame, so <c>margin-top</c> is the space before a paragraph there, as the
/// user-agent sheet of Broiler.HTML relies on; positioned boxes are not turned;
/// baseline / vertical-align in a vertical context; genuine multi-column
/// fragmentation in vertical mode (content flows as a single block run).
/// </summary>
internal static class VerticalFlowPrototype
{
    private static readonly bool _enabled =
        Environment.GetEnvironmentVariable("BROILER_VERTICAL_FLOW") != "0";

    public static bool Enabled => _enabled;
}
