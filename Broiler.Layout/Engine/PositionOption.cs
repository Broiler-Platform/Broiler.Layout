using System;
using System.Collections.Generic;
using System.Linq;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// One way to place a box by its anchor: as its style says, which is the default, or as one of its
/// <c>position-try-fallbacks</c> changes that (CSS Anchor Positioning 1 §6).
/// </summary>
/// <param name="Rule">What the <c>@position-try</c> rule declares that the fallback names.</param>
/// <param name="Area">The <c>position-area</c> that the fallback is.</param>
/// <param name="FlipsDown">Whether top and bottom change places (<c>flip-block</c>).</param>
/// <param name="FlipsAcross">Whether left and right do (<c>flip-inline</c>).</param>
internal readonly record struct PositionOption(
    IReadOnlyDictionary<string, string>? Rule = null, string? Area = null, bool FlipsDown = false, bool FlipsAcross = false)
{
    // In the order of the shorthands.
    public const int Top = 0, Right = 1, Bottom = 2, Left = 3;

    private static readonly string[] Sides = ["top", "right", "bottom", "left"];

    /// <summary>Reads a fallback. There is none if it names no rule, or asks for something that is not supported.</summary>
    public static PositionOption? Parse(string fallback, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? rules)
    {
        var option = default(PositionOption);
        var area = new List<string>();
        foreach (string word in fallback.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            switch (word.ToLowerInvariant())
            {
                case "flip-block" or "flip-y":
                    option = option with { FlipsDown = true };
                    break;
                case "flip-inline" or "flip-x":
                    option = option with { FlipsAcross = true };
                    break;
                // Of the shorthand: the order to try them in.
                case "normal" or "most-width" or "most-height" or "most-block-size" or "most-inline-size":
                    break;
                case var _ when word.StartsWith("--", StringComparison.Ordinal):
                    if (rules is null || !rules.TryGetValue(word, out var rule))
                        return null;
                    option = option with { Rule = rule };
                    break;
                case "top" or "bottom" or "left" or "right" or "center" or "start" or "end" or "block-start" or "block-end" or "inline-start" or "inline-end"
                    or "span-top" or "span-bottom" or "span-left" or "span-right" or "span-start" or "span-end" or "span-all":
                    area.Add(word);
                    break;
                default:
                    return null;
            }
        }

        if (area.Count > 0)
            option = option with { Area = string.Join(' ', area) };
        return option == default ? null : option;
    }

    /// <summary>Which side of the style is on <paramref name="side"/>.</summary>
    public int SideFor(int side) => (side % 2 == 0 ? FlipsDown : FlipsAcross) ? (side + 2) % 4 : side;

    /// <summary>Which side of an anchor stands for <paramref name="side"/> in an inset on an axis.</summary>
    public AnchorSide SideFor(AnchorSide side, bool vertical) => side switch
    {
        AnchorSide.Top when FlipsDown => AnchorSide.Bottom,
        AnchorSide.Bottom when FlipsDown => AnchorSide.Top,
        AnchorSide.Left when FlipsAcross => AnchorSide.Right,
        AnchorSide.Right when FlipsAcross => AnchorSide.Left,
        AnchorSide.Start when (vertical ? FlipsDown : FlipsAcross) => AnchorSide.End,
        AnchorSide.End when (vertical ? FlipsDown : FlipsAcross) => AnchorSide.Start,
        _ => side,
    };

    /// <summary>Which part of the grid the box is in on an axis.</summary>
    public PositionAreaSpan SpanFor(PositionAreaSpan span, bool vertical) => !(vertical ? FlipsDown : FlipsAcross) ? span : span switch
    {
        PositionAreaSpan.Start => PositionAreaSpan.End,
        PositionAreaSpan.End => PositionAreaSpan.Start,
        PositionAreaSpan.SpanStart => PositionAreaSpan.SpanEnd,
        PositionAreaSpan.SpanEnd => PositionAreaSpan.SpanStart,
        _ => span,
    };

    /// <summary>What the rule declares for a property, or else <paramref name="own"/>, what the style of the box has.</summary>
    public string? Of(string property, string? own) => Rule is not null && Rule.TryGetValue(property, out string? value) ? value : own;

    /// <summary>The same for one side of <c>inset</c> or <c>margin</c>. The rule may have it in the shorthand.</summary>
    public string? OfSide(string shorthand, int side, string? own)
    {
        if (Rule is null)
            return own;

        if (Rule.TryGetValue(shorthand, out string? all) && CssUtils.SplitShorthandComponents(all) is { Count: > 0 } values)
        {
            var (top, right, bottom, left) = CssBoxShorthand.SelectTrbl(values);
            own = side switch { Top => top, Right => right, Bottom => bottom, _ => left };
        }

        return Of(shorthand == "inset" ? Sides[side] : shorthand + "-" + Sides[side], own);
    }
}
