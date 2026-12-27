using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Broiler.Layout.IR;

namespace Broiler.Layout.Engine;

/// <summary>A part of a word that is drawn as a whole where the text has a <c>letter-spacing</c>, and the room that it takes.</summary>
/// <param name="Start">Where it is in the text.</param>
/// <param name="Length">How long it is there. A character with its accents is one, and so are letters that are joined.</param>
/// <param name="Width">How wide it is drawn.</param>
/// <param name="Spacing">The space at its right, whichever way the text runs.</param>
internal readonly record struct SpacedLetter(int Start, int Length, double Width, double Spacing)
{
    internal double Advance => Width + Spacing;
}

/// <summary>
/// Where the letters of a word are that has a <c>letter-spacing</c> (CSS Text 3 §8.2).
/// </summary>
/// <remarks>
/// As in Chrome, the space is at the right of each character, the last one as well, also where the text runs from right to left. Characters without a width have none, and neither have
/// those of scripts that join their letters: they would come apart.
/// </remarks>
internal static class SpacedLetters
{
    /// <summary>The letters of <paramref name="text"/>, in its order.</summary>
    /// <param name="environment">The environment to measure in.</param>
    /// <param name="box">The box that the text is in.</param>
    /// <param name="text">The text.</param>
    /// <param name="spread">See <see cref="CssRectWord.Spread"/>.</param>
    internal static List<SpacedLetter> LettersOf(ILayoutEnvironment environment, CssBox box, string text, double spread = 0)
    {
        var letters = new List<SpacedLetter>();
        for (int start = 0; start < text.Length;)
        {
            int end = start + StringInfo.GetNextTextElementLength(text, start);
            bool isJoined = IsJoined(text, start);
            while (isJoined && end < text.Length && IsJoined(text, end))
                end += StringInfo.GetNextTextElementLength(text, end);

            letters.Add(new SpacedLetter(start, end - start, environment.MeasureText(box.ActualFont, text[start..end]).Width,
                (isJoined || !HasWidth(text, start) ? 0 : box.ActualLetterSpacing)
                    + (spread != 0 && end < text.Length && RubyWord.MayMoveApart(text, end) ? spread : 0)));
            start = end;
        }

        return letters;
    }

    /// <summary>The letters of what is drawn of <paramref name="word"/>, from left to right.</summary>
    internal static List<SpacedLetter> DrawnLettersOf(ILayoutEnvironment environment, CssRectWord word)
    {
        List<SpacedLetter> letters = LettersOf(environment, word.OwnerBox, word.DrawnText, word.Spread);

        // Hebrew letters are drawn from their text, which starts at the right.
        if (word.StartsAtRight)
            letters.Reverse();

        return letters;
    }

    /// <summary>How wide <paramref name="text"/> is with the space after each of its letters.</summary>
    internal static double Measure(ILayoutEnvironment environment, CssBox box, string text)
    {
        if (box.ActualLetterSpacing == 0)
            return environment.MeasureText(box.ActualFont, text).Width;

        double width = 0;
        foreach (SpacedLetter letter in LettersOf(environment, box, text))
            width += letter.Advance;

        return width;
    }

    /// <summary>
    /// What is drawn of <paramref name="word"/>, letter by letter, and where in it. Null if it is drawn as a whole.
    /// </summary>
    internal static List<LetterFragment>? FragmentsOf(CssRectWord word)
    {
        CssBox box = word.OwnerBox;
        if (box.ActualLetterSpacing == 0 && word.Spread == 0 || word.Vertical is not null || word.IsSpaces)
            return null;

        string text = word.DrawnText;
        List<SpacedLetter> letters = DrawnLettersOf(box.LayoutEnvironment, word);
        if (letters is [{ Spacing: 0 }])
            return null;

        var fragments = new List<LetterFragment>(letters.Count);
        double left = 0;
        foreach (SpacedLetter letter in letters)
        {
            fragments.Add(new LetterFragment(text.Substring(letter.Start, letter.Length), (float)left, (float)letter.Width));
            left += letter.Advance;
        }

        return fragments;
    }

    /// <summary>Whether the character there is of a script that joins its letters.</summary>
    private static bool IsJoined(string text, int at)
    {
        Rune.DecodeFromUtf16(text.AsSpan(at), out Rune character, out _);
        return character.Value is >= 0x0600 and <= 0x07FF and not (>= 0x0780 and <= 0x07BF) // Arabic, Syriac, N'Ko, but not Thaana
            or >= 0x0840 and <= 0x08FF // Mandaic, Syriac and Arabic
            or >= 0x1800 and <= 0x18AF // Mongolian
            or >= 0xA840 and <= 0xA87F // Phags-pa
            or >= 0xFB50 and <= 0xFDFF or >= 0xFE70 and <= 0xFEFC // Arabic
            or >= 0x10D00 and <= 0x10D3F // Hanifi Rohingya
            or >= 0x11660 and <= 0x1167F; // Mongolian
    }

    /// <summary>Whether the character there takes room: it is no control, no mark without a letter, and nothing that is never seen.</summary>
    private static bool HasWidth(string text, int at)
    {
        Rune.DecodeFromUtf16(text.AsSpan(at), out Rune character, out _);
        return Rune.GetUnicodeCategory(character) is not (UnicodeCategory.Control or UnicodeCategory.Format
            or UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark);
    }
}
