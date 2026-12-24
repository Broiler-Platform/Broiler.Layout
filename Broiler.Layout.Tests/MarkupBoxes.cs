using System.Drawing;
using System.Globalization;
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
/// any other element an inline box, but for its <c>style</c>, in longhands; an <c>img</c> is an image if it has a
/// <c>src</c>, which is not loaded unless it names a size, as <c>40x80</c>; a <c>canvas</c> has the size its <c>width</c> and
/// <c>height</c> name; a <c>br</c> is a block, too; white space beside a block is dropped; and a run of inline-level boxes
/// beside a block is in an anonymous block, with the floats, hidden boxes and positioned blocks after its first one, though
/// not in an inline-block. It does not take apart an inline box that holds a block or a <c>br</c>. The markup is XML, but a
/// <c>&lt;br&gt;</c> and a <c>&lt;wbr&gt;</c> need no end.
/// </remarks>
internal static class MarkupBoxes
{
    private static readonly Uri BaseUrl = new("file:///markup-boxes.html");

    /// <summary>Puts the boxes of <paramref name="markup"/> in <paramref name="parent"/>, and returns the first element's.</summary>
    /// <param name="parent">The box to put them in.</param>
    /// <param name="markup">The markup.</param>
    /// <param name="splitAtFloats">
    /// Whether a float ends a run, as it did in Broiler.HTML up to 0.1.0-preview.36, and white space beside it is dropped. An
    /// application can have an older Broiler.HTML than this layout.
    /// </param>
    /// <param name="splitAtPositioned">Whether an absolutely or fixed positioned block does, as in those versions, too.</param>
    internal static CssBox Add(CssBox parent, string markup, bool splitAtFloats = false, bool splitAtPositioned = false)
    {
        int first = parent.Boxes.Count;
        var element = XElement.Parse($"<markup>{Regex.Replace(markup, "<(w?br)>", "<$1/>")}</markup>", LoadOptions.PreserveWhitespace);
        AddNodes(parent, element, new Host(splitAtFloats, splitAtPositioned));
        return parent.Boxes.Skip(first).First(box => box.HtmlTag != null);
    }

    /// <summary>The first box in <paramref name="box"/> that <paramref name="tag"/> made, in document order.</summary>
    internal static CssBox Find(CssBox box, string tag) => InDocumentOrder(box).First(b => b.HtmlTag?.Name == tag);

    /// <summary>The boxes in <paramref name="box"/> that <paramref name="tag"/> made, in document order.</summary>
    internal static IEnumerable<CssBox> FindAll(CssBox box, string tag) => InDocumentOrder(box).Where(b => b.HtmlTag?.Name == tag);

    /// <summary>The words in <paramref name="box"/>, in document order.</summary>
    internal static IEnumerable<CssRect> WordsIn(CssBox box) => InDocumentOrder(box).SelectMany(b => b.Words);

    /// <summary><paramref name="box"/> and the boxes in it, in document order.</summary>
    internal static IEnumerable<CssBox> InDocumentOrder(CssBox box) => box.Boxes.SelectMany(InDocumentOrder).Prepend(box);

    /// <summary>What ends a run of inline-level boxes, besides the blocks in the flow.</summary>
    private readonly record struct Host(bool SplitsAtFloats, bool SplitsAtPositioned)
    {
        /// <summary>Whether <paramref name="box"/> is on no line, and the text before it goes on after it.</summary>
        internal bool IsAmongText(CssBox box) => IsOutOfTheLines(box)
            ? !SplitsAtFloats
            : !SplitsAtPositioned && !box.IsInline && CssBoxHelper.IsOutOfFlowPositioned(box);
    }

    private static void AddNodes(CssBox parent, XElement element, Host host)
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
                var attributes = child.Attributes().Where(a => a.Name != "style").ToDictionary(a => a.Name.LocalName, a => a.Value);
                var tag = new HtmlTag(child.Name.LocalName, false, attributes.Count > 0 ? attributes : null);
                var box = attributes.ContainsKey("src") ? new CssBoxImage(parent, tag, BaseUrl) : new CssBox(parent, tag, BaseUrl);
                box.InheritStyle();
                box.Display = tag.Name is "div" or "br" ? CssConstants.Block : CssConstants.Inline;
                box.WordSpacing = parent.WordSpacing;

                if (tag.Name == "canvas")
                {
                    float Size(string name) => float.Parse(attributes[name], CultureInfo.InvariantCulture);
                    (box.Display, box.IntrinsicReplacedSize) = (CssConstants.InlineBlock, new SizeF(Size("width"), Size("height")));
                }

                LayoutTestPage.Style(box, child.Attribute("style")?.Value ?? "");

                if (box.Float != CssConstants.None && box.Display is CssConstants.Inline or CssConstants.InlineBlock)
                    box.Display = CssConstants.Block;

                AddNodes(box, child, host);
            }
        }

        DropWhiteSpaceBesideBlocks(parent, host);

        if (parent.Display != CssConstants.InlineBlock)
            WrapInlineRuns(parent, host);
    }

    private static void DropWhiteSpaceBesideBlocks(CssBox parent, Host host)
    {
        for (int i = parent.Boxes.Count - 1; i >= 0 && parent.Boxes.Count > 1; i--)
        {
            var box = parent.Boxes[i];

            if (box.HtmlTag != null || box.Words.Count > 0)
                continue;

            bool Keeps(int step)
            {
                int neighbour = i + step;

                while (neighbour >= 0 && neighbour < parent.Boxes.Count && host.IsAmongText(parent.Boxes[neighbour]))
                    neighbour += step;

                return neighbour < 0 || neighbour == parent.Boxes.Count ? parent.IsInline : parent.Boxes[neighbour].IsInline;
            }

            if (!Keeps(-1) || !Keeps(1))
                parent.Boxes.RemoveAt(i);
        }
    }

    private static bool IsOutOfTheLines(CssBox box) => box.Float != CssConstants.None || box.Display == CssConstants.None;

    private static void WrapInlineRuns(CssBox parent, Host host)
    {
        // A positioned block is a block all the same where there is no text that it could be among.
        bool holdsText = HoldsText(parent);
        bool holdsBlock = parent.Boxes.Any(box => !box.IsInline && !IsOutOfTheLines(box) && !(holdsText && host.IsAmongText(box)));

        if (parent.IsInline || !holdsBlock || !parent.Boxes.Any(box => box.IsInline))
            return;

        for (int i = 0; i < parent.Boxes.Count; i++)
        {
            if (!parent.Boxes[i].IsInline)
                continue;

            var block = CssBoxHelper.CreateBlock(parent, BaseUrl, before: parent.Boxes[i++]);

            while (i < parent.Boxes.Count && IsInRun(parent.Boxes[i]))
                parent.Boxes[i].ParentBox = block;

            bool IsInRun(CssBox box) => box.IsInline || host.IsAmongText(box) && (IsOutOfTheLines(box) || HoldsText(block));
        }
    }

    private static bool HoldsText(CssBox parent) =>
        parent.Boxes.Any(box => box.IsInline && !IsOutOfTheLines(box) && !CssBoxHelper.IsOutOfFlowPositioned(box));
}
