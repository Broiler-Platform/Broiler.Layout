using System;
using System.Collections.Generic;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// How much further down the lines of a block have to start for the annotations over and under them.
/// </summary>
/// <remarks>
/// As in Chrome, an annotation that is higher than its line takes the room that is free there: what the line before has below its
/// text, and before the first line the padding of the block and the margins above it. Under the last line it takes the padding. Only
/// what it needs beyond that moves its line down. Nothing
/// is above the first line of a page, and it does not move. The box that a formatting context begins with keeps its annotations in.
/// A <c>&lt;br&gt;</c> divides the lines of a block over anonymous ones, which go on from one another here.
/// </remarks>
internal struct RubySpace
{
    // Where the difference is no more than that, Chrome has none: it has its text on whole pixels.
    private const double Tolerance = 0.5;

    private double _free;

    /// <summary>The room above the first line of <paramref name="block"/>.</summary>
    internal static RubySpace Above(CssBox block)
    {
        if (block.ParentBox is { } parent && CssBoxHelper.IsAnonymousBlock(block))
        {
            if (Beside(block, after: false) is not { } before)
                return Above(parent);

            if (before.LineBoxes.Count > 0 && before.LineBoxes[^1] is { SettledBottom: { } end } line)
            {
                var space = default(RubySpace);
                space.Pass(line, end);
                return space;
            }
        }

        double room = block.ActualPaddingTop;
        for (CssBox box = block; ; box = box.ParentBox!)
        {
            if (box != block && box.ActualPaddingTop > 0 || box.ActualBorderTopWidth > 0)
                break;

            if (box.ParentBox is null || CssBoxHelper.IsRootElement(box))
                return new RubySpace { _free = double.PositiveInfinity };

            if (CssBoxHelper.EstablishesBfc(box))
                break;

            CssBox? previous = LayoutBoxUtils.GetPreviousInFlowSibling(box);
            if (previous is { IsBrElement: true } && previous.ActualBottom <= previous.Location.Y)
                previous = LayoutBoxUtils.GetPreviousInFlowSibling(previous);

            if (previous is not null)
            {
                room += Math.Max(0, box.Location.Y - previous.ActualBottom) + Below(previous);
                break;
            }
        }

        return new RubySpace { _free = room };
    }

    /// <summary>How far annotations under the last line can reach out of it.</summary>
    internal static double After(CssBox block)
    {
        if (block.ParentBox is { } parent && CssBoxHelper.IsAnonymousBlock(block))
            return Beside(block, after: true) is null ? parent.ActualPaddingBottom : double.PositiveInfinity;

        return block.ActualPaddingBottom;
    }

    /// <summary>The next box in the flow beside an anonymous block, other than the breaks between them.</summary>
    private static CssBox? Beside(CssBox block, bool after)
    {
        List<CssBox> boxes = block.ParentBox!.Boxes;
        int step = after ? 1 : -1;
        for (int i = boxes.IndexOf(block) + step; i >= 0 && i < boxes.Count; i += step)
        {
            CssBox box = boxes[i];
            if (box.Display != CssConstants.None && box.Float == CssConstants.None && !CssBoxHelper.IsOutOfFlowPositioned(box) && !box.IsBrElement)
                return box;
        }

        return null;
    }

    /// <summary>The room that <paramref name="box"/> has below its last line.</summary>
    private static double Below(CssBox box)
    {
        double room = box.ActualPaddingBottom;
        while (box.ActualBorderBottomWidth <= 0 && !CssBoxHelper.EstablishesBfc(box) && box.HasAutoHeight)
        {
            if (box.LineBoxes.Count > 0)
            {
                CssLineBox last = box.LineBoxes[^1];
                if (last.Baseline + last.BelowBaseline is { } bottom && RubyLine.ExtentOf(last) is { } text)
                    room += Math.Max(0, bottom - text.Bottom);

                return room;
            }

            CssBox? child = box.Boxes.FindLast(static child => child.IsBlock && !CssBoxHelper.IsOutOfFlowPositioned(child));
            if (child is not { ActualPaddingBottom: 0 })
                return room;

            box = child;
        }

        return box.ActualBorderBottomWidth > 0 ? 0 : room;
    }

    /// <summary>How far <paramref name="line"/>, which starts at <paramref name="top"/>, has to move down.</summary>
    internal readonly double ShiftOf(CssLineBox line, double top)
    {
        double highest = line.Ruby is { Top: < double.MaxValue } ruby ? ruby.Top
            : RubyLine.ExtentOf(line) is { } text ? Math.Max(top, text.Top) : top;

        double shift = top - highest - _free;
        return shift > Tolerance ? shift : 0;
    }

    /// <summary>Goes on after <paramref name="line"/>, which ends at <paramref name="bottom"/>.</summary>
    internal void Pass(CssLineBox line, double bottom)
    {
        double text = RubyLine.ExtentOf(line)?.Bottom ?? bottom;
        _free = Math.Max(0, bottom - text);

        if (line.Ruby is { Bottom: > double.MinValue } ruby)
            _free = Math.Min(_free, bottom - ruby.Bottom);
    }
}
