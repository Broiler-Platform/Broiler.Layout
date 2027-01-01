#nullable disable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Broiler.CSS;
using Broiler.CSS.Dom;
using Broiler.Graphics;
using Broiler.Graphics.Color;


namespace Broiler.Layout.Engine;

/// <summary>
/// Gives a box what its CSS animations make of it. A picture stands still, so it has an animation as that ends, or as it is at the
/// time that a host asks for (<see cref="AnimationTime"/>).
/// </summary>
/// <remarks>
/// It had the first frame, as the picture of a browser right after loading has it. But no page is drawn again for an animation, so
/// what fades or moves into sight was never seen: 38 of the 55 animations in animate.css 4 that end with the element in sight drew nothing.
/// </remarks>
internal static class CssAnimationResolver
{
    private static readonly ConditionalWeakTable<CssStyleSheet, IReadOnlyDictionary<string, AnimationRule>> RuleCache = [];

    private sealed record AnimationStop(double Offset, Dictionary<string, string> Properties);
    private sealed record AnimationRule(IReadOnlyList<AnimationStop> Stops, IReadOnlyList<string> Properties);

    /// <summary>Whether <paramref name="box"/> has an animation, or names one at least.</summary>
    public static bool IsAnimated(CssBox box) =>
        !string.IsNullOrEmpty(box.AnimationName) && !box.AnimationName.Equals("none", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc cref="ResolveAnimations(CssBox, CssStyleSheet, IReadOnlySet{string})"/>
    public static void ResolveAnimations(CssBox box, CssStyleSheet styleSheet) => ResolveAnimations(box, styleSheet, null);

    /// <summary>
    /// Gives <paramref name="box"/> what the animations in its <c>animation-name</c> make of it. Where two of them animate a property,
    /// the later one counts.
    /// </summary>
    /// <param name="important">
    /// The properties that an important declaration has won, or null if there are none. No animation changes them (CSS Cascade 5 §6.1). A
    /// shorthand is among them with its longhands.
    /// </param>
    public static void ResolveAnimations(CssBox box, CssStyleSheet styleSheet, IReadOnlySet<string> important)
    {
        if (!IsAnimated(box))
            return;

        var rules = RuleCache.GetValue(styleSheet, BuildAnimationRules);
        string[] names = ListOf(box.AnimationName), durations = ListOf(box.AnimationDuration), delays = ListOf(box.AnimationDelay),
            counts = ListOf(box.AnimationIterationCount), directions = ListOf(box.AnimationDirection), fillModes = ListOf(box.AnimationFillMode),
            playStates = ListOf(box.AnimationPlayState), timingFunctions = ListOf(box.AnimationTimingFunction);

        (string Property, string Value)[] kept =
            [.. (important ?? Enumerable.Empty<string>()).Select(property => (property, CssUtils.GetPropertyValue(box, property)))];

        for (int i = 0; i < names.Length; i++)
        {
            if (!rules.TryGetValue(Unquote(names[i]), out var rule))
                continue;

            var timing = new AnimationTiming(ParseTimeValue(Of(durations)), ParseTimeValue(Of(delays)), ParseIterationCount(Of(counts)),
                Of(directions), Of(fillModes), Of(playStates) == "paused");
            if (timing.PositionAt(AnimationTime.Current) is { } position)
                ApplyKeyframes(box, rule, position, Of(timingFunctions), important);

            // A list that is shorter than that of the names starts over (CSS Animations 1 §animation-name).
            string Of(string[] list) => list[i % list.Length];
        }

        // A box takes some shorthands apart by itself, such as `gap`. Where one of them has changed something important, that goes back.
        foreach (var (property, value) in kept)
        {
            if (value is not null && CssUtils.GetPropertyValue(box, property) != value)
                CssUtils.SetPropertyValue(box, property, value);
        }
    }

    private static string[] ListOf(string value) => [.. CssSyntax.SplitTopLevel(value ?? "", ',').Select(static part => part.Trim())];

    private static double ParseIterationCount(string value) =>
        value == "infinite" ? double.PositiveInfinity
        : double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double count) ? Math.Max(0, count) : 1;

    private static IReadOnlyDictionary<string, AnimationRule> BuildAnimationRules(CssStyleSheet styleSheet)
    {
        // The name of an animation is the page's own, and has the case that it is written in.
        var result = new Dictionary<string, AnimationRule>(StringComparer.Ordinal);

        foreach (var atRule in styleSheet.Rules.OfType<CssAtRule>())
        {
            if (atRule.Name is not ("keyframes" or "-webkit-keyframes") || string.IsNullOrWhiteSpace(atRule.Prelude))
                continue;

            // Two keyframes at the same place are one.
            var stops = new SortedDictionary<double, AnimationStop>();

            foreach (var styleRule in atRule.Rules.OfType<CssStyleRule>())
            {
                foreach (var selector in styleRule.Selectors.Selectors)
                {
                    if (!TryParseKeyframeOffset(selector.Text, out var offset))
                        continue;

                    if (!stops.TryGetValue(offset, out var stop))
                        stops[offset] = stop = new AnimationStop(offset, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

                    // An important one counts for nothing in a keyframe.
                    foreach (var declaration in styleRule.Declarations.Declarations.Where(static declaration => !declaration.Important))
                    {
                        foreach (var (property, value) in LonghandsOf(declaration))
                            stop.Properties[property] = value;
                    }
                }
            }

            // No keyframe animates an animation. Its timing function is for the way to the next one.
            string[] properties = [.. stops.Values.SelectMany(static stop => stop.Properties.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(static property => !property.StartsWith("animation", StringComparison.OrdinalIgnoreCase))];
            result[Unquote(atRule.Prelude.Trim())] = new AnimationRule([.. stops.Values], properties);
        }

        return result;
    }

    /// <summary>
    /// What a <paramref name="declaration"/> in a keyframe sets. The style engine does not see it, so a shorthand has its longhands from here,
    /// and a keyword its lower case, as a box has them.
    /// </summary>
    private static Dictionary<string, string> LonghandsOf(CssDeclaration declaration)
    {
        var longhands = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [declaration.Name] = CssPropertyGrammar.LowerKeywords(declaration.Name, declaration.Value.Text),
        };
        CssStyleEngine.ExpandShorthands(longhands);
        return longhands;
    }

    private static bool TryParseKeyframeOffset(string value, out double offset)
    {
        value = value.Trim();
        if (value.Equals("from", StringComparison.OrdinalIgnoreCase))
        {
            offset = 0;
            return true;
        }
        if (value.Equals("to", StringComparison.OrdinalIgnoreCase))
        {
            offset = 1;
            return true;
        }
        if (value.EndsWith('%') &&
            double.TryParse(value.AsSpan(0, value.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var percent))
        {
            offset = Math.Clamp(percent / 100d, 0, 1);
            return true;
        }

        offset = 0;
        return false;
    }

    private static string Unquote(string value) => 
        value.Length >= 2 && 
        ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\''))
            ? value[1..^1]
            : value;

    /// <summary>
    /// Parses a CSS time value (e.g. "500ms", "1.5s", "-500000s") into seconds.
    /// </summary>
    private static double ParseTimeValue(string value)
    {
        if (string.IsNullOrEmpty(value))
            return 0;

        value = value.Trim().ToLowerInvariant();

        if (value.EndsWith("ms"))
        {
            if (double.TryParse(value.AsSpan(0, value.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out double ms))
                return ms / 1000.0;
        }
        else if (value.EndsWith('s'))
        {
            if (double.TryParse(value.AsSpan(0, value.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out double s))
                return s;
        }

        return 0;
    }

    /// <summary>
    /// Applies a CSS timing function to a raw progress value.
    /// Supports: ease, linear, ease-in, ease-out, ease-in-out, cubic-bezier(...)
    /// </summary>
    internal static double ApplyTimingFunction(double progress, string timingFunction)
    {
        if (string.IsNullOrEmpty(timingFunction))
            return CubicBezier(progress, 0.25, 0.1, 0.25, 1.0); // ease

        var lower = timingFunction.Trim().ToLowerInvariant();

        return lower switch
        {
            "linear" => progress,
            "ease" => CubicBezier(progress, 0.25, 0.1, 0.25, 1.0),
            "ease-in" => CubicBezier(progress, 0.42, 0.0, 1.0, 1.0),
            "ease-out" => CubicBezier(progress, 0.0, 0.0, 0.58, 1.0),
            "ease-in-out" => CubicBezier(progress, 0.42, 0.0, 0.58, 1.0),
            _ when lower.StartsWith("cubic-bezier(") => ParseAndApplyCubicBezier(progress, lower),
            _ => LinearFallback(progress, timingFunction),
        };
    }

    /// <summary>
    /// An unsupported timing function — <c>steps()</c>, <c>linear()</c> — samples as linear, and says so
    /// to a host that asks (<see cref="Diagnostics.LayoutDiagnostics.FallbackTaken"/>).
    /// </summary>
    private static double LinearFallback(double progress, string timingFunction)
    {
        Diagnostics.LayoutDiagnostics.ReportFallback("animation-timing-function", timingFunction.Trim() + " sampled as linear");
        return progress;
    }

    /// <summary>
    /// Parses "cubic-bezier(x1,y1,x2,y2)" and evaluates the bezier curve.
    /// </summary>
    private static double ParseAndApplyCubicBezier(double progress, string value)
    {
        // Extract the parameters from "cubic-bezier(x1, y1, x2, y2)"
        int start = value.IndexOf('(');
        int end = value.LastIndexOf(')');
        
        if (start < 0 || end <= start)
            return progress;

        var paramsStr = value.Substring(start + 1, end - start - 1);
        var parts = paramsStr.Split(',', StringSplitOptions.TrimEntries);
        
        if (parts.Length != 4)
            return progress;

        if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x1) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y1) &&
            double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double x2) &&
            double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double y2))
        {
            return CubicBezier(progress, x1, y1, x2, y2);
        }

        return progress;
    }

    /// <summary>
    /// Evaluates a cubic bezier curve for the given input progress.
    /// Uses Newton-Raphson iteration to solve for the parametric t
    /// that yields the desired x value, then returns y(t).
    /// </summary>
    private static double CubicBezier(double x, double x1, double y1, double x2, double y2)
    {
        if (x <= 0) return 0;
        if (x >= 1) return 1;

        // Solve for t where bezierX(t) = x using Newton-Raphson
        double t = x; // initial guess

        for (int i = 0; i < 20; i++)
        {
            double xt = BezierComponent(t, x1, x2);
            double dx = xt - x;

            if (Math.Abs(dx) < 1e-7)
                break;

            double dxdt = BezierDerivative(t, x1, x2);

            if (Math.Abs(dxdt) < 1e-7)
                break;

            t -= dx / dxdt;
            t = Math.Clamp(t, 0, 1);
        }

        return BezierComponent(t, y1, y2);
    }

    /// <summary>
    /// Computes the value of a cubic bezier component at parametric t.
    /// B(t) = 3(1-t)²t·p1 + 3(1-t)t²·p2 + t³
    /// </summary>
    private static double BezierComponent(double t, double p1, double p2)
    {
        double omt = 1.0 - t;
        return 3.0 * omt * omt * t * p1
             + 3.0 * omt * t * t * p2
             + t * t * t;
    }

    /// <summary>
    /// Derivative of the cubic bezier component with respect to t.
    /// B'(t) = 3(1-t)²·p1 + 6(1-t)t·(p2-p1) + 3t²·(1-p2)
    /// </summary>
    private static double BezierDerivative(double t, double p1, double p2)
    {
        double omt = 1.0 - t;
        return 3.0 * omt * omt * p1
             + 6.0 * omt * t * (p2 - p1)
             + 3.0 * t * t * (1.0 - p2);
    }

    /// <summary>
    /// Gives <paramref name="box"/> what the keyframes of <paramref name="rule"/> have at <paramref name="position"/>, but for what is
    /// <paramref name="important"/>.
    /// </summary>
    private static void ApplyKeyframes(CssBox box, AnimationRule rule, double position, string timingFunction, IReadOnlySet<string> important)
    {
        foreach (string property in rule.Properties)
        {
            if (important?.Contains(property) == true)
                continue;

            var before = rule.Stops.LastOrDefault(stop => stop.Offset <= position && stop.Properties.ContainsKey(property));
            if (before?.Offset == position)
            {
                Set(ValueIn(before));
                continue;
            }

            // At an end without a keyframe for it, the property is that of the element (CSS Animations 1 §keyframes).
            var after = rule.Stops.FirstOrDefault(stop => stop.Offset > position && stop.Properties.ContainsKey(property));
            double start = before?.Offset ?? 0, end = after?.Offset ?? 1;
            if (position <= start || position >= end)
                continue;

            double progress = ApplyTimingFunction((position - start) / (end - start), before?.Properties.GetValueOrDefault("animation-timing-function") ?? timingFunction);
            Set(InterpolateValue(property, ValueIn(before), ValueIn(after), progress));

            // Without a value that is known, the box keeps what it has.
            void Set(string value)
            {
                if (value is not null)
                    CssUtils.SetPropertyValue(box, property, value);
            }

            string ValueIn(AnimationStop stop) =>
                stop is null ? CssUtils.GetPropertyValue(box, property) : ComputedValue(box, property, stop.Properties[property]);
        }
    }

    /// <summary>
    /// The <paramref name="value"/> that a keyframe has for <paramref name="property"/>, without what the style engine resolves in a style, or
    /// null if that is not known.
    /// </summary>
    private static string ComputedValue(CssBox box, string property, string value)
    {
        // What the element has without the animation.
        if (value.Equals("revert-layer", StringComparison.OrdinalIgnoreCase))
            return CssUtils.GetPropertyValue(box, property);

        value = box.ResolveCssVariables(value);
        string word = value.ToLowerInvariant();

        // The browser's own style sheet is not known here, so what goes back to that goes back to where there is none. In Chromium
        // a revert-layer does that, too, if it only comes out of a var(). Nothing is left of one without a value.
        if (word is "unset" or "revert" or "revert-layer" or "")
            word = CssComputedDefaults.InheritedProperties.Contains(property) ? "inherit" : "initial";

        return word switch
        {
            "inherit" when box.ParentBox is { } parent => CssUtils.GetPropertyValue(parent, property),
            "inherit" or "initial" => CssComputedDefaults.InitialValues.GetValueOrDefault(property),
            _ => value,
        };
    }

    /// <summary>
    /// Interpolates between two CSS property values at a given progress.
    /// Currently supports color interpolation for background-color and color properties.
    /// Falls back to discrete switching at 50% for unsupported types.
    /// </summary>
    private static string InterpolateValue(string propName, string fromValue, string toValue, double progress)
    {
        // Normalise property name for comparison
        var lower = propName.ToLowerInvariant();

        // Color properties: interpolate in RGBA space
        if (lower is "background-color" or "color" or "border-top-color" or "border-right-color"
            or "border-bottom-color" or "border-left-color" or "background"
            or "outline-color" or "text-decoration-color")
        {
            return InterpolateColor(fromValue, toValue, progress);
        }

        // Discrete: use "from" for < 50%, "to" for >= 50%
        return progress < 0.5 ? fromValue : toValue;
    }

    /// <summary>
    /// Interpolates between two CSS color values and returns an rgb() string.
    /// </summary>
    private static string InterpolateColor(string fromValue, string toValue, double progress)
    {
        if (!TryParseColor(fromValue, out var from) || !TryParseColor(toValue, out var to))
            return progress < 0.5 ? fromValue : toValue;

        int r = (int)Math.Round(from.R + (to.R - from.R) * progress);
        int g = (int)Math.Round(from.G + (to.G - from.G) * progress);
        int b = (int)Math.Round(from.B + (to.B - from.B) * progress);
        int a = (int)Math.Round(from.A + (to.A - from.A) * progress);

        r = Math.Clamp(r, 0, 255);
        g = Math.Clamp(g, 0, 255);
        b = Math.Clamp(b, 0, 255);
        a = Math.Clamp(a, 0, 255);

        if (a == 255)
            return $"rgb({r}, {g}, {b})";
        else
            return $"rgba({r}, {g}, {b}, {(a / 255.0).ToString("G4", CultureInfo.InvariantCulture)})";
    }

    /// <summary>
    /// Attempts to parse a CSS color value into a <see cref="Color"/>.
    /// Handles rgb(), rgba(), hex, and named colors.
    /// </summary>
    private static bool TryParseColor(string value, out BColor color)
    {
        color = BColor.Empty;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        value = value.Trim().ToLowerInvariant();

        if (value == "transparent")
        {
            color = BColor.FromArgb(0, 0, 0, 0);
            return true;
        }

        // Try rgb(r, g, b) / rgba(r, g, b, a)
        if (value.StartsWith("rgb"))
        {
            int paren = value.IndexOf('(');
            int end = value.IndexOf(')');

            if (paren >= 0 && end > paren)
            {
                var inner = value.Substring(paren + 1, end - paren - 1);
                // Support both comma and space separators
                var parts = inner.Split([',', ' ', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                
                if (parts.Length >= 3)
                {
                    if (int.TryParse(parts[0], out int r) &&
                        int.TryParse(parts[1], out int g) &&
                        int.TryParse(parts[2], out int b))
                    {
                        int a = 255;
                        
                        if (parts.Length >= 4)
                        {
                            if (double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double alpha))
                                a = (int)Math.Round(alpha <= 1.0 ? alpha * 255 : alpha);
                        }
                        
                        color = BColor.FromArgb(a, r, g, b);
                        return true;
                    }
                }
            }
        }

        // Try hex: #RGB, #RRGGBB, #RRGGBBAA
        if (value.StartsWith('#'))
        {
            string hex = value[1..];
            
            if (hex.Length == 3)
            {
                int r = Convert.ToInt32(new string(hex[0], 2), 16);
                int g = Convert.ToInt32(new string(hex[1], 2), 16);
                int b = Convert.ToInt32(new string(hex[2], 2), 16);
                
                color = BColor.FromArgb(255, r, g, b);
                return true;
            }
            
            if (hex.Length == 6)
            {
                int r = Convert.ToInt32(hex[..2], 16);
                int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                
                color = BColor.FromArgb(255, r, g, b);
                return true;
            }
            
            if (hex.Length == 8)
            {
                int r = Convert.ToInt32(hex[..2], 16);
                int g = Convert.ToInt32(hex.Substring(2, 2), 16);
                int b = Convert.ToInt32(hex.Substring(4, 2), 16);
                int a = Convert.ToInt32(hex.Substring(6, 2), 16);
                color = BColor.FromArgb(a, r, g, b);
                return true;
            }
        }

        // System colors (e.g. Field, FieldText) — CSS-native, no rendering deps.
        if (CssSystemColors.TryResolve(value, out CssColor sys))
        {
            color = BColor.FromArgb(sys.Alpha, sys.Red, sys.Green, sys.Blue);
            return true;
        }

        try
        {
            var named = BColor.FromName(value);

            if (!named.IsEmpty)
            {
                color = named;
                return true;
            }
        }
        catch
        {
            // Not a known color
        }

        return false;
    }
}
