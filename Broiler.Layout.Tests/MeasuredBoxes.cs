using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// Boxes as a browser has them for the same elements, and where they are, written so as to be compared
/// with what is measured there.
/// </summary>
internal static class MeasuredBoxes
{
    /// <summary>
    /// A block in <paramref name="parent"/>, after what it holds, with what it inherits from it and the
    /// declarations of <paramref name="style"/>, as <c>float:left;width:10px</c>. A shorthand is no
    /// declaration here. It is a <c>div</c>, or an element of the given name and attributes.
    /// </summary>
    internal static CssBox Add(CssBox parent, string style = "", string element = "div", params (string Name, string Value)[] attributes)
    {
        var tag = new HtmlTag(element, false, attributes.ToDictionary(static attribute => attribute.Name, static attribute => attribute.Value));
        var box = new CssBox(parent, tag, new Uri("file:///measured-boxes.html")) { Display = CssConstants.Block };

        box.InheritStyle(parent);
        LayoutTestPage.Style(box, style);
        return box;
    }

    /// <summary>The words of <paramref name="text"/> in <paramref name="parent"/>, after what it holds.</summary>
    internal static CssBox AddText(CssBox parent, string text)
    {
        var words = LayoutTestPage.Words(parent, text);
        words.InheritStyle(parent);
        return words;
    }

    /// <summary>Where each box starts and ends across the page, as <c>left..right</c>.</summary>
    internal static string Across(params IEnumerable<CssBox> boxes) =>
        string.Join(' ', boxes.Select(box => $"{Number(box.Location.X)}..{Number(box.ActualRight)}"));

    /// <summary>Where each box starts and ends down the page, as <c>top..bottom</c>.</summary>
    internal static string Down(params IEnumerable<CssBox> boxes) =>
        string.Join(' ', boxes.Select(box => $"{Number(box.Location.Y)}..{Number(box.ActualBottom)}"));

    /// <summary>Where each word of each box starts and ends across the page.</summary>
    internal static string WordsAcross(params IEnumerable<CssBox> boxes) =>
        string.Join(' ', boxes.SelectMany(box => box.Words).Select(word => $"{Number(word.Left)}..{Number(word.Right)}"));

    /// <summary>A length to a tenth of a pixel, and never a negative zero.</summary>
    private static string Number(double length) =>
        (Math.Round(length, 1) + 0.0).ToString("0.#", CultureInfo.InvariantCulture);
}
