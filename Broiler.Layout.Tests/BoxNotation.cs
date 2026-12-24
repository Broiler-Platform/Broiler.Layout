using System.Drawing;
using System.Text.RegularExpressions;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A short way to write down the boxes in a container, and what comes of their layout, for tests with many small pages.
/// </summary>
/// <remarks>
/// Boxes stand with <c> | </c> between them, each by its size, as <c>30x10</c>, by declarations, or by both, and with what is in it
/// after <c> &gt; </c>, where several have a <c> + </c> between them: <c>30x10 | width:20px &gt; 5x5 + 5x9</c>. A <c>canvas;</c>
/// at the start makes a box one with a natural size of 20px by 10px, and a <c>vertical;</c> one with vertical text. Text stands in
/// quotes, <c>'some words'</c>, in place of a box. What comes of the boxes is written alike: <c>80x100 | 0,45 30x10</c> is the size
/// of the container, and then the place of each box from the top left of the container's content box, and its size.
/// </remarks>
internal static class BoxNotation
{
    /// <summary>The innermost of the boxes in each other that <paramref name="styles"/> has with <c> &gt; </c> between them.</summary>
    internal static CssBox Nested(CssBox parent, string styles) => styles.Split(" > ").Aggregate(parent, Styled);

    /// <summary>Puts <paramref name="items"/> in <paramref name="container"/>.</summary>
    internal static void AddItems(CssBox container, string items) => Add(container, items, " | ");

    private static void Add(CssBox parent, string items, string separator)
    {
        foreach (string item in items.Split(separator))
        {
            if (item.StartsWith('\''))
            {
                AddText(parent, item.Trim('\''));
                continue;
            }

            string[] parts = item.Split(" > ", 2);
            string style = parts[0].Replace("canvas;", "").Replace("vertical;", "");
            var box = Styled(parent, Regex.Replace(style, @"^(\d+)x(\d+)", "width:$1px;height:$2px"));

            if (parts[0].StartsWith("vertical;"))
                box.WritingMode = "vertical-rl";

            if (parts[0].StartsWith("canvas;"))
                box.IntrinsicReplacedSize = new SizeF(20, 10);

            if (parts.Length > 1)
                Add(box, parts[1], " + ");
        }
    }

    private static void AddText(CssBox parent, string text)
    {
        var words = Words(parent, text);

        // Boxes do not inherit here, but text goes by the box that it is in.
        (words.WritingMode, words.WhiteSpace) = (parent.WritingMode, parent.WhiteSpace);
        words.ParseToWords();
    }

    /// <summary>
    /// The size of <paramref name="container"/>, and the place and size of each box in it. What an anonymous box holds stands in its
    /// place.
    /// </summary>
    internal static string Describe(CssBox container)
    {
        var boxes = new List<string> { SizeOf(container) };
        Add(container);
        return string.Join(" | ", boxes);

        void Add(CssBox parent)
        {
            foreach (var box in parent.Boxes)
            {
                if (box.HtmlTag is not null)
                    boxes.Add($"{PlaceOf(box, container)} {SizeOf(box)}");

                Add(box);
            }
        }
    }

    /// <summary>Where <paramref name="box"/> is, from the top left of the content box of <paramref name="container"/>.</summary>
    internal static string PlaceOf(CssBox box, CssBox container) =>
        $"{Rounded(box.Location.X - container.ClientLeft)},{Rounded(box.Location.Y - container.ClientTop)}";

    /// <summary>How large the border box of <paramref name="box"/> is.</summary>
    internal static string SizeOf(CssBox box) => $"{Rounded(box.Size.Width)}x{Rounded(box.Size.Height)}";
}
