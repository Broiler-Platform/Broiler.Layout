using System;
using System.Collections.Generic;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>What a box is by its <c>display</c> in a ruby (CSS Ruby 1 §2.1).</summary>
internal enum RubyRole
{
    None,

    /// <summary><c>ruby</c>: the box around bases and their annotations.</summary>
    Container,

    /// <summary><c>ruby-text</c>: an annotation, if it is right in a ruby.</summary>
    Annotation,
}

/// <summary>
/// Puts what an annotation is for in a box of its own, the base (CSS Ruby 1 §2.2): in a <c>ruby</c>, all that is between two
/// annotations, or before the first one.
/// </summary>
/// <remarks>
/// An annotation without anything before it has an empty base, beside the one before. What comes after the last annotation has
/// none, and stays as it is. So does an annotation outside a ruby, which is an inline box like others, as in Chrome.
/// </remarks>
internal static class RubyBoxes
{
    /// <summary>Pairs the annotations under <paramref name="root"/> with their bases. Does nothing where that is done.</summary>
    internal static void Generate(CssBox root)
    {
        // By index, as the boxes of a ruby change while it is dealt with. The rubies in it come first: how high its own annotations
        // are depends on them.
        for (int i = 0; i < root.Boxes.Count; i++)
            Generate(root.Boxes[i]);

        if (root.RubyRole != RubyRole.Container)
            return;

        var run = new List<CssBox>();
        foreach (CssBox child in new List<CssBox>(root.Boxes))
        {
            if (child.IsRubyAnnotation || child.RubyColumn is not null)
            {
                run.Clear();
            }
            else if (child.RubyRole == RubyRole.Annotation && child.Float == CssConstants.None && !CssBoxHelper.IsOutOfFlowPositioned(child))
            {
                Pair(root, run, child);
                run.Clear();
            }
            else
            {
                run.Add(child);
            }
        }
    }

    private static void Pair(CssBox ruby, List<CssBox> run, CssBox annotation)
    {
        CssBox baseBox = CssBoxHelper.CreateBox(ruby, ruby.BaseUrl, before: run.Count > 0 ? run[0] : annotation);
        foreach (CssBox box in run)
            box.ParentBox = baseBox;

        // An inline box with nothing in it has no place on its line before all others have. One placed whole has.
        if (!run.Exists(HoldsContent))
            baseBox.Display = CssConstants.InlineBlock;

        annotation.Display = CssConstants.InlineBlock;
        annotation.IsRubyAnnotation = true;
        baseBox.RubyColumn = new RubyColumn(baseBox, annotation, LevelIn(baseBox) + 1);
    }

    private static bool HoldsContent(CssBox box) =>
        box.Display != CssConstants.None && box.Float == CssConstants.None && !CssBoxHelper.IsOutOfFlowPositioned(box)
        && (box.HtmlTag != null || box.Boxes.Count > 0 || !box.Text.Span.IsWhiteSpace());

    /// <summary>How many annotations are over one another in <paramref name="box"/>.</summary>
    private static int LevelIn(CssBox box)
    {
        int level = 0;
        foreach (CssBox child in box.Boxes)
        {
            if (child.IsRubyAnnotation)
                continue;

            level = Math.Max(level, child.RubyColumn is { } column ? column.Level : LevelIn(child));
        }

        return level;
    }
}
