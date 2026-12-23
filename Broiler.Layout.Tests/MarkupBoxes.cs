using System.Text.RegularExpressions;
using System.Xml.Linq;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// The boxes of a piece of markup, to put on a <see cref="LayoutTestPage"/>, so that a test can show the markup that its
/// sizes were measured with in a browser.
/// </summary>
/// <remarks>
/// They are what Broiler.HTML makes of it (its LayoutTreeBuilder), as far as these tests need: a <c>div</c> is a block and
/// any other element an inline box, but for its <c>style</c>, in longhands; a <c>br</c> is a block, too; white space beside
/// a block or a float is dropped; and a run of inline-level boxes beside a block is in an anonymous block, though not in an
/// inline-block. It does not take apart an inline box that holds a block or a <c>br</c>. The markup is XML, but a
/// <c>&lt;br&gt;</c> and a <c>&lt;wbr&gt;</c> need no end.
/// </remarks>
internal static class MarkupBoxes
{
    private static readonly Uri BaseUrl = new("file:///markup-boxes.html");

    /// <summary>Puts the boxes of <paramref name="markup"/> in <paramref name="parent"/>, and returns the first element's.</summary>
    internal static CssBox Add(CssBox parent, string markup)
    {
        int first = parent.Boxes.Count;
        AddNodes(parent, XElement.Parse($"<markup>{Regex.Replace(markup, "<(w?br)>", "<$1/>")}</markup>", LoadOptions.PreserveWhitespace));
        return parent.Boxes.Skip(first).First(box => box.HtmlTag != null);
    }

    /// <summary>The first box in <paramref name="box"/> that <paramref name="tag"/> made, in document order.</summary>
    internal static CssBox Find(CssBox box, string tag) => InDocumentOrder(box).First(b => b.HtmlTag?.Name == tag);

    /// <summary>The words in <paramref name="box"/>, in document order.</summary>
    internal static IEnumerable<CssRect> WordsIn(CssBox box) => InDocumentOrder(box).SelectMany(b => b.Words);

    /// <summary>
    /// Where the words of <paramref name="markup"/> start and end on each line, in a block as wide as <paramref name="width"/>:
    /// <c>228-300 | 0-72</c>, in pixels from the left of the block, to a tenth. The page is laid out twice, and fails if it
    /// does not come out the same.
    /// </summary>
    internal static string Lines(string markup, string width)
    {
        var page = new LayoutTestPage(width);
        Add(page.Block, markup);

        page.Layout();
        string lines = LinesIn(page.Block);

        page.Layout();
        Assert.Equal(lines, LinesIn(page.Block));
        return lines;
    }

    private static string LinesIn(CssBox block)
    {
        string FromLeft(double x) => LayoutTestPage.Rounded(x - block.ClientLeft);

        return string.Join(" | ", WordsIn(block)
            .Where(word => !word.IsSpaces && !word.IsLineBreak)
            .GroupBy(word => word.Line)
            .Select(line => $"{FromLeft(line.Min(word => word.Left))}-{FromLeft(line.Max(word => word.Right))}"));
    }

    private static IEnumerable<CssBox> InDocumentOrder(CssBox box) => box.Boxes.SelectMany(InDocumentOrder).Prepend(box);

    private static void AddNodes(CssBox parent, XElement element)
    {
        foreach (var node in element.Nodes())
        {
            // Word spacing is inherited, too, which the box model leaves to the cascade.
            if (node is XText text)
            {
                var box = CssBoxHelper.CreateBox(parent, BaseUrl);
                box.Display = CssConstants.Inline;
                box.WordSpacing = parent.WordSpacing;
                box.Text = text.Value.AsMemory();
                box.ParseToWords();
            }
            else if (node is XElement child)
            {
                var box = CssBoxHelper.CreateBox(parent, BaseUrl, new HtmlTag(child.Name.LocalName, false, null));
                box.Display = child.Name.LocalName is "div" or "br" ? CssConstants.Block : CssConstants.Inline;
                box.WordSpacing = parent.WordSpacing;
                LayoutTestPage.Style(box, child.Attribute("style")?.Value ?? "");

                if (box.Float != CssConstants.None && box.Display is CssConstants.Inline or CssConstants.InlineBlock)
                    box.Display = CssConstants.Block;

                AddNodes(box, child);
            }
        }

        DropWhiteSpaceBesideBlocks(parent);

        if (parent.Display != CssConstants.InlineBlock)
            WrapInlineRuns(parent);
    }

    private static void DropWhiteSpaceBesideBlocks(CssBox parent)
    {
        for (int i = parent.Boxes.Count - 1; i >= 0 && parent.Boxes.Count > 1; i--)
        {
            var box = parent.Boxes[i];

            if (box.HtmlTag != null || box.Words.Count > 0)
                continue;

            bool Keeps(int neighbour) => neighbour < 0 || neighbour == parent.Boxes.Count
                ? parent.IsInline
                : parent.Boxes[neighbour].IsInline;

            if (!Keeps(i - 1) || !Keeps(i + 1))
                parent.Boxes.RemoveAt(i);
        }
    }

    private static void WrapInlineRuns(CssBox parent)
    {
        bool holdsBlock = parent.Boxes.Any(box => !box.IsInline && box.Float == CssConstants.None && box.Display != CssConstants.None);

        if (parent.IsInline || !holdsBlock || !parent.Boxes.Any(box => box.IsInline))
            return;

        for (int i = 0; i < parent.Boxes.Count; i++)
        {
            if (!parent.Boxes[i].IsInline)
                continue;

            var block = CssBoxHelper.CreateBlock(parent, BaseUrl, before: parent.Boxes[i++]);

            while (i < parent.Boxes.Count && parent.Boxes[i].IsInline)
                parent.Boxes[i].ParentBox = block;
        }
    }
}
