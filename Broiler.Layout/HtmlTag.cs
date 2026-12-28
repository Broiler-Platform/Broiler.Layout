using System;
using System.Collections.Generic;
using Broiler.Dom;

namespace Broiler.Layout;

/// <summary>
/// Lightweight descriptor of the source HTML element a layout box was built
/// from: its tag name, self-closing flag, and attribute bag. Relocated from the
/// renderer into <c>Broiler.Layout</c> with the layout code (see
/// <c>Broiler.Layout/docs/roadmap.md</c>). The attribute bag is
/// exposed read-only; controlled mutations go through <see cref="SetAttribute"/>.
/// </summary>
/// <remarks>
/// Two names are one attribute in any ASCII case and in no other, as in the DOM (<see cref="DomNameComparer"/>).
/// </remarks>
public sealed class HtmlTag
{
    private readonly Dictionary<string, string> _attributes = new(DomNameComparer.AsciiIgnoreCase);

    public HtmlTag(string name, bool isSingle, IReadOnlyDictionary<string, string>? attributes = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        Name = name;
        IsSingle = isSingle;
        Attributes = _attributes;
        if (attributes is null)
            return;

        // One by one, since a map that tells two names apart which are one here makes a copy in one go throw.
        foreach (var (attribute, value) in attributes)
            _attributes[attribute] = value;
    }

    public string Name { get; }
    public IReadOnlyDictionary<string, string> Attributes { get; }
    public bool IsSingle { get; }
    public bool HasAttributes() => Attributes.Count > 0;
    public bool HasAttribute(string attribute) => Attributes.ContainsKey(attribute);
    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(defaultValue))]
    public string? TryGetAttribute(string attribute, string? defaultValue = null) =>
        Attributes.TryGetValue(attribute, out string? value) ? value : defaultValue;

    public void SetAttribute(string attribute, string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(attribute);
        _attributes[attribute] = value ?? string.Empty;
    }

    public override string ToString() => $"<{Name}>";
}
