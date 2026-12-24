using System.Linq;

namespace Broiler.Layout.Engine;

/// <summary>
/// Gives the boxes of positioned inline elements, which an older host took out of the tree when it broke them around the blocks in
/// them (CSS 2.1 §9.2.1.1), their parent and their fragments back.
/// </summary>
/// <remarks>
/// <para>
/// What is positioned in such a block is still placed by the element, whose box the block refers to
/// (<see cref="CssBox.SplitPositionedAncestor"/>). That box needs its parent for this: the layout environment comes from there, which
/// has the font that its padding is resolved with. Broiler.HTML up to 0.1.0-preview.36 leaves it none. A badge in a card that is a
/// link, with something beside the link, was not laid out, and if its own padding was a percentage, the whole page was not.
/// </para>
/// <para>
/// Those versions do not name all fragments of the element either (<see cref="CssBox.SplitFragments"/>). They leave out the empty one
/// before the first block, which is where the element starts, and name one that they broke again around the next block, and took out
/// of the tree as well. The ones in the tree have the tag of the element.
/// </para>
/// </remarks>
internal static class BrokenInlineBoxes
{
    /// <summary>
    /// Gives each inline element that was broken around a child of <paramref name="parent"/>, and has no parent, that one. It
    /// is not among the boxes of its parent then, as with a newer host.
    /// </summary>
    internal static void ReturnToTree(CssBox parent)
    {
        ILookup<HtmlTag?, CssBox>? onLines = null;

        foreach (var block in parent.Boxes)
        {
            // The root has no parent either.
            if (block.SplitPositionedAncestor is not { ParentBox: null } element || CssLayoutEngine.IsInside(block, element))
                continue;

            onLines ??= parent.Boxes.Where(line => line.HtmlTag == null).SelectMany(line => line.Boxes).ToLookup(box => box.HtmlTag);
            element.ReturnToTree(parent, element.HtmlTag == null ? [] : onLines[element.HtmlTag]);
        }
    }
}
