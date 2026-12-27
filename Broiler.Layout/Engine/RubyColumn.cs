using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Broiler.CSS;

namespace Broiler.Layout.Engine;

/// <summary>
/// A base in a ruby and the annotation over it, or under it: how wide the two are, and what goes beside the narrower one.
/// </summary>
/// <remarks>
/// <para>
/// Where the annotation is the wider one, its base has the room that is missing as margins. So a line breaks where the annotation
/// has no room either, and a box that is as wide as its content has room for it. <c>ruby-align</c> says where the room goes
/// (CSS Ruby 1 §4.3). What goes between the characters of the base is in its right margin until the line is laid out
/// (<see cref="Spread"/>).
/// </para>
/// <para>
/// Beside other text, the annotation reaches over that by up to half its font size, as in Chrome, but no farther than over the
/// room beside its base.
/// </para>
/// </remarks>
internal sealed class RubyColumn(CssBox baseBox, CssBox annotation, int level)
{
    // The room beside the base and between its characters, how far the annotation reaches over what is beside it, and how much of
    // the room between the characters is in the words by now.
    private double _left, _right, _between;
    private double _overLeft, _overRight;
    private double _inWords;
    private bool _isSpread;

    internal CssBox Base { get; } = baseBox;

    internal CssBox Annotation { get; } = annotation;

    /// <summary>1 for a base without a ruby in it, and one more for each of those around one another.</summary>
    internal int Level { get; } = level;

    internal bool IsUnder => Base.RubyPosition.StartsWith("under", StringComparison.OrdinalIgnoreCase);

    internal double MarginLeft => _left - _overLeft;

    internal double MarginRight => _right + (_isSpread ? 0 : _between - _inWords) - _overRight;

    /// <summary>How far the annotation reaches out of its base at the left, where it is the wider one.</summary>
    internal double Left => _left;

    /// <summary>How far the annotation would reach over what is before it, if that is on its line.</summary>
    internal double OverhangBefore(bool isRightToLeft) => isRightToLeft ? _overRight : _overLeft;

    /// <summary>
    /// Measures the two, whenever the words of the base are: before each layout, and for the width of the content.
    /// </summary>
    internal void Measure(ILayoutEnvironment g)
    {
        (_left, _right, _between, _overLeft, _overRight, _isSpread) = (0, 0, _inWords, 0, 0, false);

        double baseWidth = WidthOf(g, Base) - _inWords;
        double annotationWidth = WidthOf(g, Annotation) + Annotation.ActualMarginLeft + Annotation.ActualMarginRight;
        double room = annotationWidth - baseWidth;
        if (room <= 0)
        {
            _between = 0;
            SetUnbroken(Base, false);
            return;
        }

        (_left, double gap, _right) = Share(room, RubyWord.Of(Base), Base);
        _between = room - _left - _right;

        // The base does not go on two lines where its annotation cannot, and that is the wider one.
        SetUnbroken(Base, Opportunities(RubyWord.Of(Annotation)) == 0);

        // Around what is in the middle, Chrome takes what it would with space around each character.
        double most = Annotation.GetEmHeight() / 2;
        if (Base.RubyAlign.Equals("center", StringComparison.OrdinalIgnoreCase))
            most = Math.Min(most, room / (Opportunities(RubyWord.Of(Base)) + 1) / 2);

        bool isRightToLeft = Base.Direction == CssConstants.Rtl;
        bool isAfterText = IsBesideText(isAfter: false), isBeforeText = IsBesideText(isAfter: true);

        if (isRightToLeft ? isBeforeText : isAfterText)
            _overLeft = Math.Min(most, _left);
        if (isRightToLeft ? isAfterText : isBeforeText)
            _overRight = Math.Min(most, _right);
    }

    private static void SetUnbroken(CssBox box, bool isUnbroken)
    {
        box.IsUnbrokenRubyBase = isUnbroken;
        foreach (CssBox child in box.Boxes)
        {
            if (child.RubyColumn is null && SoftWrapOpportunities.SharesLines(child))
                SetUnbroken(child, isUnbroken);
        }
    }

    /// <summary>The base comes to a line again: its words are as wide as they are by themselves.</summary>
    internal void BeginLayout()
    {
        _inWords = 0;
        foreach (RubyWord word in RubyWord.Of(Base))
            word.Word.SetSpread(0, 0);
        foreach (RubyWord word in RubyWord.Of(Annotation))
            word.Word.SetSpread(0, 0);
    }

    /// <summary>Puts the room between the characters of the base there, on the line where all of it is.</summary>
    internal void Spread()
    {
        if (_between <= 0 || _isSpread)
            return;

        List<RubyWord> words = RubyWord.Of(Base);
        if (words.Count == 0 || words.Exists(word => word.Word.Line != words[0].Word.Line))
            return;

        _inWords = Spread(words, _between / Opportunities(words));
        _isSpread = true;
    }

    /// <summary>
    /// Moves <paramref name="words"/> apart, with <paramref name="gap"/> wherever a character may move away from the one before, and
    /// returns how much of that is in the words.
    /// </summary>
    internal static double Spread(List<RubyWord> words, double gap)
    {
        if (gap == 0 || words.Count == 0)
            return 0;

        double moved = 0, inWords = 0;
        bool startsAtRight = words[0].Word.Left > words[^1].Word.Left;
        for (int i = 0; i < words.Count; i++)
        {
            RubyWord word = words[startsAtRight ? words.Count - 1 - i : i];
            if (i > 0 && (startsAtRight ? words[words.Count - i] : word).IsSetOff)
                moved += gap;

            word.Word.Left += moved;
            word.Word.SetSpread(gap, word.Gaps);
            moved += gap * word.Gaps;
            inWords += gap * word.Gaps;
        }

        return inWords;
    }

    /// <summary>
    /// How <c>ruby-align</c> of <paramref name="box"/> shares <paramref name="room"/> out: at the left of
    /// <paramref name="words"/>, wherever they can move apart, and at the right.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="words">The words, or none for what moves as a whole.</param>
    /// <param name="box">The box that they are in.</param>
    /// <param name="most">What <c>space-around</c> puts beside them at most, if there is room between them.</param>
    internal static (double Left, double Between, double Right) Share(
        double room, List<RubyWord> words, CssBox box, double most = double.PositiveInfinity)
    {
        int gaps = Opportunities(words);
        switch (box.RubyAlign.ToLowerInvariant())
        {
            case "start":
                return box.Direction == CssConstants.Rtl ? (room, 0, 0) : (0, 0, room);
            case "center":
                return (room / 2, 0, room / 2);
            case "space-between":
                return gaps == 0 ? (room / 2, 0, room / 2) : (0, room / gaps, 0);
            default:
                if (gaps == 0)
                    return (room / 2, 0, room / 2);

                double beside = Math.Min(room / (gaps + 1) / 2, most);
                return (beside, (room - 2 * beside) / gaps, beside);
        }
    }

    private static int Opportunities(List<RubyWord> words)
    {
        int count = 0;
        for (int i = 0; i < words.Count; i++)
            count += words[i].Gaps + (i > 0 && words[i].IsSetOff ? 1 : 0);

        return count;
    }

    /// <summary>How wide <paramref name="box"/> is on one line.</summary>
    private static double WidthOf(ILayoutEnvironment g, CssBox box)
    {
        foreach (CssBox child in box.Boxes)
            CssLayoutEngine.MeasureDescendantWords(g, child);

        box.GetMinMaxWidth(out _, out double width);
        return double.IsNaN(width) ? 0 : width;
    }

    /// <summary>Whether the text around the ruby goes on right before the base, or right after it.</summary>
    private bool IsBesideText(bool isAfter)
    {
        for (CssBox box = Base; box.ParentBox is { } parent && SoftWrapOpportunities.SharesLines(box); box = parent)
        {
            for (int i = box.SiblingIndex + (isAfter ? 1 : -1); i >= 0 && i < parent.Boxes.Count; i += isAfter ? 1 : -1)
            {
                if (HoldsText(parent.Boxes[i], isAfter) is { } holdsText)
                    return holdsText;
            }
        }

        return false;
    }

    /// <summary>Whether <paramref name="box"/> begins with text, or ends with it. Null if there is nothing in it.</summary>
    private static bool? HoldsText(CssBox box, bool isAfter)
    {
        if (box.Display == CssConstants.None || CssBoxHelper.IsOffTheLines(box))
            return null;

        // Two annotations would run into one another.
        if (!SoftWrapOpportunities.SharesLines(box) || box.IsBrElement || box.IsReplaced || box.RubyColumn is not null)
            return false;

        if (box.Words.Count > 0)
            return !box.IsImage && !box.Words[isAfter ? 0 : ^1].IsLineBreak;

        if (box.Boxes.Count == 0)
            return box.HtmlTag == null && !box.Text.IsEmpty ? true : null;

        for (int i = 0; i < box.Boxes.Count; i++)
        {
            if (HoldsText(box.Boxes[isAfter ? i : box.Boxes.Count - 1 - i], isAfter) is { } holdsText)
                return holdsText;
        }

        return null;
    }
}

/// <summary>A word of a base or an annotation.</summary>
/// <param name="Word">The word.</param>
/// <param name="Gaps">How often its characters can move apart: Chinese and Japanese ones can.</param>
/// <param name="IsSetOff">Whether it can move away from the word before: there is a space, or such a character.</param>
internal readonly record struct RubyWord(CssRectWord Word, int Gaps, bool IsSetOff)
{
    /// <summary>The words of <paramref name="box"/>, or none where there is something else in it as well, which moves as a whole.</summary>
    internal static List<RubyWord> Of(CssBox box)
    {
        var words = new List<RubyWord>();
        bool isAfterSpace = false;
        if (!Add(box, words, ref isAfterSpace))
            words.Clear();

        return words;
    }

    private static bool Add(CssBox box, List<RubyWord> words, ref bool isAfterSpace)
    {
        foreach (CssRect rect in box.Words)
        {
            if (rect is not CssRectWord word || word.Vertical is not null || word.IsLineBreak)
                return false;

            bool isSetOff = isAfterSpace || word.HasSpaceBefore || word.IsSpaces
                || words.Count > 0 && (MovesApart(LastOf(words[^1].Word.Text)) || MovesApart(FirstOf(word.Text)));
            words.Add(new RubyWord(word, GapsIn(word.Text), isSetOff));
            isAfterSpace = word.HasSpaceAfter;
        }

        if (box.Words.Count == 0 && box.Boxes.Count == 0 && !box.Text.IsEmpty)
            isAfterSpace = true;

        foreach (CssBox child in box.Boxes)
        {
            if (child.Display == CssConstants.None || CssBoxHelper.IsOffTheLines(child))
                continue;

            if (child.RubyColumn is not null || !SoftWrapOpportunities.SharesLines(child) || child.IsReplaced || !Add(child, words, ref isAfterSpace))
                return false;
        }

        return true;
    }

    private static int GapsIn(string text)
    {
        int gaps = 0;
        for (int at = StringInfo.GetNextTextElementLength(text); at < text.Length; at += StringInfo.GetNextTextElementLength(text, at))
        {
            if (MayMoveApart(text, at))
                gaps++;
        }

        return gaps;
    }

    /// <summary>Whether the characters before and after <paramref name="at"/> may move apart.</summary>
    internal static bool MayMoveApart(string text, int at) => MovesApart(LastOf(text.AsSpan(0, at))) || MovesApart(FirstOf(text.AsSpan(at)));

    private static int FirstOf(ReadOnlySpan<char> text) => Rune.DecodeFromUtf16(text, out Rune character, out _) == default ? character.Value : 0;

    private static int LastOf(ReadOnlySpan<char> text) => Rune.DecodeLastFromUtf16(text, out Rune character, out _) == default ? character.Value : 0;

    /// <summary>Whether the character is a Chinese or Japanese one, or a sign that goes with them.</summary>
    private static bool MovesApart(int character) => character is >= 0x2E80 and <= 0x312F or >= 0x3190 and <= 0x9FFF
        or >= 0xF900 and <= 0xFAFF or >= 0xFE30 and <= 0xFE4F or >= 0xFF00 and <= 0xFF9F or >= 0x20000 and <= 0x3FFFF;
}
