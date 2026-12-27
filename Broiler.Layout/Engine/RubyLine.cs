using System;
using System.Collections.Generic;
using System.Drawing;

namespace Broiler.Layout.Engine;

/// <summary>
/// The annotations over and under the text of a line (CSS Ruby 1 §3): where they are, and how high and low they reach.
/// </summary>
/// <remarks>
/// They are laid out by themselves, when the flow comes to their bases, and are put in place once the line is aligned. An annotation
/// is right on the em box of its base, and all of a line are on one baseline, as far out as the farthest has to be. Annotations
/// around a ruby that has some itself are over those, on a baseline of their own. The line gets taller only by what reaches out of it.
/// </remarks>
internal sealed class RubyLine
{
    // How much of the em box is above the baseline.
    private const double AscentInEm = 0.776;

    private readonly List<(CssBox Box, List<CssRect>? Words)> _placed = [];

    internal double Top { get; private set; } = double.MaxValue;

    internal double Bottom { get; private set; } = double.MinValue;

    /// <summary>What a base has on the line, and how high and low that reaches with the annotations in it.</summary>
    private sealed class Part(RubyColumn column)
    {
        internal RubyColumn Column { get; } = column;
        internal double Left = double.MaxValue, Right = double.MinValue, Top = double.MaxValue, Bottom = double.MinValue;

        internal void Add(double left, double top, double right, double bottom) =>
            (Left, Top, Right, Bottom) = (Math.Min(Left, left), Math.Min(Top, top), Math.Max(Right, right), Math.Max(Bottom, bottom));

        internal double Width => Right - Left;
    }

    /// <summary>Moves the characters of the bases on <paramref name="line"/> apart, once their words are where they belong.</summary>
    internal static void SpreadBases(CssLineBox line)
    {
        foreach (Part part in PartsOf(line))
            part.Column.Spread();
    }

    /// <summary>Puts the annotations of <paramref name="line"/> where they belong. Null if it has none.</summary>
    internal static RubyLine? Place(CssLineBox line)
    {
        List<Part> parts = PartsOf(line);
        if (parts.Count == 0)
            return null;

        var ruby = new RubyLine();
        parts.Sort((one, other) => one.Column.Level.CompareTo(other.Column.Level));

        for (int from = 0, to; from < parts.Count; from = to)
        {
            for (to = from + 1; to < parts.Count && parts[to].Column.Level == parts[from].Column.Level;)
                to++;

            ruby.PlaceLevel(line, parts.GetRange(from, to - from));

            // Those of the next level are around these.
            for (int i = from; i < to; i++)
            {
                Part inner = parts[i];
                foreach (Part outer in parts.GetRange(to, parts.Count - to))
                {
                    if (CssLayoutEngine.IsInside(inner.Column.Base, outer.Column.Base))
                        outer.Add(inner.Left, inner.Top, inner.Right, inner.Bottom);
                }
            }
        }

        return ruby;
    }

    /// <summary>The line moved down by <paramref name="shift"/>.</summary>
    internal void Shift(double shift)
    {
        foreach (var (box, words) in _placed)
        {
            if (words is null)
                box.OffsetTopInFlow(shift);
            else
                words.ForEach(word => word.Top += shift);
        }

        (Top, Bottom) = (Top + shift, Bottom + shift);
    }

    /// <summary>How high and low the text of <paramref name="line"/> reaches, without annotations. Null for one with nothing on it.</summary>
    internal static (double Top, double Bottom)? ExtentOf(CssLineBox line)
    {
        double top = double.MaxValue, bottom = double.MinValue;
        foreach (CssRect word in line.Words)
        {
            if (word.IsLineBreak || CssLayoutEngine.IsInAbsposSubtree(word.OwnerBox, line.OwnerBox))
                continue;

            var (wordTop, wordBottom) = ExtentOf(word);
            (top, bottom) = (Math.Min(top, wordTop), Math.Max(bottom, wordBottom));
        }

        foreach (var (box, rect) in line.Rectangles)
        {
            if (!box.IsInlineNonReplaced && box.Words.Count == 0 && box.RubyColumn is null)
                (top, bottom) = (Math.Min(top, rect.Top), Math.Max(bottom, rect.Bottom));
        }

        return top <= bottom ? (top, bottom) : null;
    }

    /// <summary>The em box of a word, or all of an image.</summary>
    private static (double Top, double Bottom) ExtentOf(CssRect word)
    {
        if (word.IsImage)
            return (word.Top, word.Bottom);

        double baseline = word.Top + word.OwnerBox.ActualFont.Height * CssLayoutEngine.TypicalAscentRatio;
        double em = word.OwnerBox.GetEmHeight();
        return (baseline - AscentInEm * em, baseline + (1 - AscentInEm) * em);
    }

    private static List<Part> PartsOf(CssLineBox line)
    {
        var parts = new List<Part>();
        foreach (CssRect word in line.Words)
        {
            var (top, bottom) = ExtentOf(word);
            for (CssBox? box = word.OwnerBox; box is not null && box != line.OwnerBox; box = box.ParentBox)
                PartOf(box)?.Add(word.Left, top, word.Right, bottom);
        }

        foreach (var (placed, rect) in line.Rectangles)
        {
            if (placed.IsInlineNonReplaced || placed.Words.Count > 0)
                continue;

            for (CssBox? box = placed; box is not null && box != line.OwnerBox; box = box.ParentBox)
            {
                // An empty base is as high as its text would be.
                double baseline = line.Baseline ?? rect.Bottom;
                double em = box.GetEmHeight();
                if (box != placed)
                    PartOf(box)?.Add(rect.Left, rect.Top, rect.Right, rect.Bottom);
                else
                    PartOf(box)?.Add(rect.Left, baseline - AscentInEm * em, rect.Right, baseline + (1 - AscentInEm) * em);
            }
        }

        return parts;

        Part? PartOf(CssBox box)
        {
            if (box.RubyColumn is not { } column)
                return null;

            if (parts.Find(part => part.Column == column) is { } known)
                return known;

            var added = new Part(column);
            parts.Add(added);
            return added;
        }
    }

    private void PlaceLevel(CssLineBox line, List<Part> parts)
    {
        var over = new List<Annotation>();
        var under = new List<Annotation>();
        foreach (Part part in parts)
        {
            if (Annotation.For(part, line) is { } annotation)
                (part.Column.IsUnder ? under : over).Add(annotation);
        }

        double baseline = double.MaxValue;
        foreach (Annotation annotation in over)
            baseline = Math.Min(baseline, annotation.Part.Top - annotation.Below);
        over.ForEach(annotation => Put(annotation, baseline));

        baseline = double.MinValue;
        foreach (Annotation annotation in under)
            baseline = Math.Max(baseline, annotation.Part.Bottom + annotation.Above);
        under.ForEach(annotation => Put(annotation, baseline));
    }

    private void Put(Annotation annotation, double baseline)
    {
        annotation.MoveTo(baseline);
        _placed.Add((annotation.Box, annotation.IsGoingOn ? annotation.Words.ConvertAll(static word => (CssRect)word.Word) : null));

        // The baseline that annotations over the text share is that of their last line.
        double top = baseline - annotation.Above, bottom = baseline + annotation.Below;
        annotation.Part.Add(annotation.Left, top, annotation.Right, bottom);
        (Top, Bottom) = (Math.Min(Top, top), Math.Max(Bottom, bottom));
    }

    /// <summary>An annotation, or what of it is on this line where its base goes over several.</summary>
    private sealed class Annotation
    {
        private double _baseline;

        internal required Part Part { get; init; }
        internal required CssBox Box { get; init; }
        internal required List<RubyWord> Words { get; init; }

        /// <summary>Whether it began on a line before.</summary>
        internal required bool IsGoingOn { get; init; }

        internal double Left { get; private set; }
        internal double Right { get; private set; }

        /// <summary>How far it reaches above its baseline, and below it, with its margins, borders and padding.</summary>
        internal double Above { get; private set; }
        internal double Below { get; private set; }

        internal static Annotation? For(Part part, CssLineBox line)
        {
            RubyColumn column = part.Column;
            CssBox box = column.Annotation;
            List<RubyWord> words = RubyWord.Of(box);
            List<CssLineBox> lines = LinesOf(column.Base, line);
            bool isDivided = lines.Count > 1 && words.Count > 0;
            int index = lines.IndexOf(line);

            if (isDivided)
                words = Divide(words, lines, index, column.Base);
            else if (index > 0)
                return null;

            if (isDivided && words.Count == 0 && index > 0)
                return null;

            var annotation = new Annotation { Part = part, Box = box, Words = words, IsGoingOn = isDivided && index > 0 };
            annotation.LayOut(isDivided);
            return annotation;
        }

        /// <summary>The lines that <paramref name="baseBox"/> has words on, in their order.</summary>
        private static List<CssLineBox> LinesOf(CssBox baseBox, CssLineBox line)
        {
            var lines = new List<CssLineBox>();
            foreach (CssLineBox other in line.OwnerBox.LineBoxes)
            {
                if (other == line || other.Words.Exists(word => CssLayoutEngine.IsInside(word.OwnerBox, baseBox) || word.OwnerBox == baseBox))
                    lines.Add(other);
            }

            return lines;
        }

        /// <summary>
        /// The words that are on the line at <paramref name="index"/> of <paramref name="lines"/>: each has as much of the
        /// annotation as it has of the base, as far as that goes by whole words. The first has one at least, and the last has the
        /// rest.
        /// </summary>
        private static List<RubyWord> Divide(List<RubyWord> words, List<CssLineBox> lines, int index, CssBox baseBox)
        {
            var ends = new double[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                ends[i] = i > 0 ? ends[i - 1] : 0;
                foreach (CssRect word in lines[i].Words)
                {
                    if (word.OwnerBox == baseBox || CssLayoutEngine.IsInside(word.OwnerBox, baseBox))
                        ends[i] += word.Width;
                }
            }

            double total = 0;
            words.ForEach(word => total += word.Word.Width);

            var on = new List<RubyWord>();
            double end = 0;
            int line = 0;
            for (int i = 0; i < words.Count; i++)
            {
                end += words[i].Word.Width;
                while (i > 0 && line < lines.Count - 1 && end * ends[^1] > (ends[line] + 0.01) * total)
                    line++;

                if (line == index)
                    on.Add(words[i]);
            }

            return on;
        }

        private void LayOut(bool isDivided)
        {
            double edgesLeft = Box.ActualMarginLeft + Box.ActualBorderLeftWidth + Box.ActualPaddingLeft;
            double edgesRight = Box.ActualMarginRight + Box.ActualBorderRightWidth + Box.ActualPaddingRight;

            Measure();

            double width = ContentWidth() + edgesLeft + edgesRight;
            double room = Math.Max(0, Part.Width - width);
            Left = isDivided || width <= Part.Width ? Part.Left : Part.Left - Part.Column.Left;
            Right = Left + Math.Max(width, Part.Width);

            if (!IsGoingOn)
            {
                Box.OffsetLeftInFlow(Left + Box.ActualMarginLeft - Box.Location.X);
                Box.Size = new SizeF((float)(Right - Left - Box.ActualMarginLeft - Box.ActualMarginRight), Box.Size.Height);
            }

            if (Words.Count == 0)
            {
                // What is not only text moves as a whole.
                double move = RubyColumn.Share(room, Words, Box).Left;
                foreach (CssBox child in Box.Boxes)
                    child.OffsetLeftInFlow(move);
                foreach (CssLineBox own in Box.LineBoxes)
                    Move(own, move);
                return;
            }

            var (left, between, _) = RubyColumn.Share(room, Words, Box, most: Box.GetEmHeight());
            double start = double.MaxValue;
            foreach (RubyWord word in Words)
                start = Math.Min(start, word.Word.Left);

            var places = new List<(double Left, double Right, int Index)>();
            foreach (RubyWord word in Words)
            {
                places.Add((word.Word.Left, word.Word.Right, places.Count));
                word.Word.Left += Left + edgesLeft + left - start;
            }

            RubyColumn.Spread(Words, between);
            FitRectangles(places);
        }

        /// <summary>The inline boxes in the annotation go along with the words in them.</summary>
        private void FitRectangles(List<(double Left, double Right, int Index)> places)
        {
            CssLineBox line = Words[0].Word.Line!;
            foreach (var (box, rect) in new List<KeyValuePair<CssBox, RectangleF>>(line.Rectangles))
            {
                double left = double.MaxValue, right = double.MinValue;
                double beforeLeft = double.MaxValue, beforeRight = double.MinValue;
                foreach (var (oldLeft, oldRight, index) in places)
                {
                    CssRectWord word = Words[index].Word;
                    if (word.OwnerBox != box && !CssLayoutEngine.IsInside(word.OwnerBox, box))
                        continue;

                    (left, right) = (Math.Min(left, word.Left), Math.Max(right, word.Right));
                    (beforeLeft, beforeRight) = (Math.Min(beforeLeft, oldLeft), Math.Max(beforeRight, oldRight));
                }

                if (left > right)
                    continue;

                double newLeft = left - (beforeLeft - rect.Left);
                line.Rectangles[box] = new RectangleF((float)newLeft, rect.Y, (float)(right + rect.Right - beforeRight - newLeft), rect.Height);
            }

            line.AssignRectanglesToBoxes();
        }

        private static void Move(CssLineBox line, double amount)
        {
            foreach (CssRect word in line.Words)
                word.Left += amount;

            foreach (CssBox box in new List<CssBox>(line.Rectangles.Keys))
            {
                RectangleF rect = line.Rectangles[box];
                line.Rectangles[box] = rect with { X = (float)(rect.X + amount) };
            }

            line.AssignRectanglesToBoxes();
        }

        private double ContentWidth()
        {
            if (Words.Count == 0)
                return Box.Size.Width - Box.ActualBorderLeftWidth - Box.ActualPaddingLeft - Box.ActualPaddingRight - Box.ActualBorderRightWidth;

            double left = double.MaxValue, right = double.MinValue;
            foreach (RubyWord word in Words)
                (left, right) = (Math.Min(left, word.Word.Left), Math.Max(right, word.Word.Right));

            return right - left;
        }

        /// <summary>Finds the baseline, and how far the annotation reaches from there.</summary>
        private void Measure()
        {
            double em = Box.GetEmHeight();
            double first = CssLayoutEngine.FirstLineBaseline(Box) ?? Box.ActualBottom, last = CssLayoutEngine.LastLineBaseline(Box) ?? first;
            double top = first - AscentInEm * em, bottom = last + (1 - AscentInEm) * em;

            foreach (CssLineBox line in Box.LineBoxes)
            {
                foreach (CssRect word in line.Words)
                {
                    var (wordTop, wordBottom) = ExtentOf(word);
                    (top, bottom) = (Math.Min(top, wordTop), Math.Max(bottom, wordBottom));
                }
            }

            // Those over the text stand with their last line on it, and those under it hang by their first.
            _baseline = Part.Column.IsUnder ? first : last;
            Above = _baseline - top + Box.ActualPaddingTop + Box.ActualBorderTopWidth + Box.ActualMarginTop;
            Below = bottom - _baseline + Box.ActualPaddingBottom + Box.ActualBorderBottomWidth + Box.ActualMarginBottom;
        }

        internal void MoveTo(double baseline)
        {
            if (!IsGoingOn)
            {
                Box.OffsetTopInFlow(baseline - _baseline);
                return;
            }

            // They are on a line of their own from here on.
            var line = new CssLineBox(Box) { Baseline = baseline };
            foreach (RubyWord word in Words)
            {
                word.Word.Line?.Words.Remove(word.Word);
                word.Word.Top += baseline - _baseline;
                line.ReportExistanceOf(word.Word);

                var rect = new RectangleF((float)word.Word.Left, (float)word.Word.Top, (float)word.Word.Width, (float)word.Word.Height);
                line.Rectangles[word.Word.OwnerBox] = line.Rectangles.TryGetValue(word.Word.OwnerBox, out RectangleF known)
                    ? RectangleF.Union(known, rect) : rect;
            }

            line.AssignRectanglesToBoxes();
        }
    }
}
