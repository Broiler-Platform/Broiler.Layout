using System;
using System.Collections.Generic;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>Breaks the inline boxes that <see cref="MarkupBoxes"/> makes around the blocks in them (CSS 2.1 §9.2.1.1).</summary>
/// <remarks>
/// It is what Broiler.HTML makes of them (its InlineBreaker), as far as these tests need. An inline element has a piece in the line before its
/// first block, even if that is empty, and in each line after a block that holds something of it. The left end of the element is on the first
/// piece, and the right end on the last one, if no block comes after that. Around each block is a box with the element's
/// position. What is in a flex or grid container or in an inline-block is not broken itself.
/// </remarks>
internal sealed class BrokenMarkup
{
    private static readonly Uri BaseUrl = new("file:///broken-markup.html");

    private readonly CssBox _block;

    /// <summary>The inline elements around what is being placed, from the outside in.</summary>
    private readonly List<Element> _around = [];

    private CssBox? _line;

    private BrokenMarkup(CssBox block) => _block = block;

    /// <summary>
    /// Puts the boxes of <paramref name="markup"/> in <paramref name="parent"/>, and breaks the inline ones around the blocks in them.
    /// </summary>
    internal static void Add(CssBox parent, string markup)
    {
        MarkupBoxes.Add(parent, markup);
        Break(parent);
    }

    private static void Break(CssBox box)
    {
        if (box.Display is not ("flex" or "inline-flex" or "grid" or "inline-grid" or CssConstants.InlineBlock)
            && box.Boxes.TrueForAll(child => child.IsInline || !IsInFlow(child)) && HoldsBlocks(box))
        {
            new BrokenMarkup(box).PlaceAll(box);
        }

        foreach (var child in box.Boxes)
            Break(child);
    }

    private static bool HoldsBlocks(CssBox box) => box.Boxes.Exists(child => IsInFlow(child) && (!child.IsInline || IsBroken(child)));

    private static bool IsBroken(CssBox box) => box.Display == CssConstants.Inline && HoldsBlocks(box);

    private static bool IsInFlow(CssBox box) => box.Float == CssConstants.None && !CssBoxHelper.IsOutOfFlowPositioned(box);

    private void PlaceAll(CssBox parent)
    {
        CssBox[] children = [.. parent.Boxes];
        parent.Boxes.Clear();

        foreach (var child in children)
        {
            if (IsInFlow(child) && !child.IsInline)
            {
                EndLine();
                PlaceBlock(child);
            }
            else if (IsInFlow(child) && IsBroken(child))
            {
                _around.Add(new Element(child));
                PlaceAll(child);
                _around.RemoveAt(_around.Count - 1);
            }
            else
            {
                child.ParentBox = InLine();
            }
        }
    }

    private void PlaceBlock(CssBox block)
    {
        var parent = _block;

        foreach (var element in _around)
        {
            parent = CopyOf(element.Box, parent, isWhole: false);
            parent.Display = CssConstants.Block;
            parent.IsBlockifiedInlineSplit = true;
        }

        block.ParentBox = parent;

        if (_around.FindLast(element => element.Box.Position == CssConstants.Relative) is { } container)
            block.SplitPositionedAncestor = container.Box;
    }

    private CssBox InLine()
    {
        var parent = _line ??= CssBoxHelper.CreateBlock(_block, BaseUrl);

        foreach (var element in _around)
        {
            if (element.InLine is null)
            {
                element.InLine = CopyOf(element.Box, parent, isWhole: true);

                if (element.HadLine)
                    CutOff(element.InLine, left: element.Box.Direction != CssConstants.Rtl);

                if (element.Box.Position == CssConstants.Relative)
                    element.Box.AddSplitFragment(element.InLine);

                element.HadLine = true;
            }

            parent = element.InLine;
        }

        return parent;
    }

    private void EndLine()
    {
        if (_around.Exists(element => !element.HadLine))
            InLine();

        _line = null;

        foreach (var element in _around)
        {
            if (element.InLine is { } piece)
                CutOff(piece, left: element.Box.Direction == CssConstants.Rtl);

            element.InLine = null;
        }
    }

    private static CssBox CopyOf(CssBox box, CssBox parent, bool isWhole)
    {
        var copy = CssBoxHelper.CreateBox(parent, BaseUrl, box.HtmlTag);
        copy.InheritStyle(box, isWhole);
        copy.Position = box.Position;
        (copy.Top, copy.Right, copy.Bottom, copy.Left) = (box.Top, box.Right, box.Bottom, box.Left);
        return copy;
    }

    private static void CutOff(CssBox piece, bool left)
    {
        if (left)
            (piece.MarginLeft, piece.PaddingLeft, piece.BorderLeftStyle) = ("0", "0", CssConstants.None);
        else
            (piece.MarginRight, piece.PaddingRight, piece.BorderRightStyle) = ("0", "0", CssConstants.None);
    }

    private sealed class Element(CssBox box)
    {
        /// <summary>The box that the element had. It is not among the boxes of its parent any more, but still has that parent.</summary>
        internal CssBox Box => box;

        internal CssBox? InLine { get; set; }

        internal bool HadLine { get; set; }
    }
}
