using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using Broiler.Graphics.Text;

namespace Broiler.Layout.Engine;

/// <summary>How a piece of a word stands in a vertical line.</summary>
/// <param name="RotationDeg">
/// How far it is turned to the right: 90, or -90 in a line that runs upwards (<c>sideways-lr</c>), and 0 if it is upright.
/// </param>
/// <param name="GlyphOffset">
/// Where it is drawn, from the top left corner of its place on the page. It is drawn there as in a horizontal line, and
/// then turned about the middle of the square that is as wide as its font is high.
/// </param>
internal readonly record struct VerticalPlacement(float RotationDeg, PointF GlyphOffset);

/// <summary>
/// Cuts the words of vertical lines into pieces that are drawn as a whole: runs of letters that lie on their side, and
/// single characters that stand upright or are turned on their own (CSS Writing Modes 4 §5.1, <c>text-orientation</c>).
/// </summary>
/// <remarks>
/// A line is laid out as a horizontal one and turned afterwards (<see cref="CssBox.ApplyVerticalWritingModeFlow"/>), so a
/// word has to be as wide there as its pieces are long. An upright character takes one em of its line, whatever its width.
/// </remarks>
internal static class VerticalText
{
    /// <summary>
    /// How far above the baseline the middle of the square is that an ideograph fills, in em. Fonts have it from 0.12em
    /// below the baseline to 0.88em above it.
    /// </summary>
    private const double SquareMiddle = 0.38;

    /// <summary>
    /// Cuts a word into its pieces (<see cref="CssRectWord.VerticalPieces"/>), and gives how much of its line they take.
    /// </summary>
    internal static double Cut(ILayoutEnvironment environment, CssRectWord word)
    {
        CssBox box = word.OwnerBox;
        bool isUpwards = Is(box.WritingMode, "sideways-lr");
        bool isAllOnItsSide = isUpwards || Is(box.WritingMode, "sideways-rl") || Is(box.TextOrientation, "sideways");
        bool isAllUpright = Is(box.TextOrientation, "upright");

        string text = word.DrawnText;
        if (box.ActualLetterSpacing != 0)
            return CutIntoLetters();

        var pieces = new List<CssRectWord>();
        double length = 0;
        int sideways = 0;
        for (int start = isAllOnItsSide ? text.Length : 0; start < text.Length;)
        {
            int end = start + StringInfo.GetNextTextElementLength(text, start);
            CharacterOrientation orientation = OrientationAt(start);
            if (orientation != CharacterOrientation.Sideways)
            {
                Add(sideways, start, CharacterOrientation.Sideways);
                Add(start, end, orientation);
                sideways = end;
            }

            start = end;
        }

        Add(sideways, text.Length, CharacterOrientation.Sideways);
        word.VerticalPieces = [.. pieces];
        return length;

        void Add(int start, int end, CharacterOrientation orientation)
        {
            if (start == end)
                return;

            CssRectWord piece = Place(environment, box.ActualFont, orientation, isUpwards,
                new CssRectWord(box, text[start..end], start == 0 && word.HasSpaceBefore, end == text.Length && word.HasSpaceAfter));
            length += piece.Height;
            pieces.Add(piece);
        }

        // With a letter-spacing, each letter is a piece that has its space as well.
        double CutIntoLetters()
        {
            List<SpacedLetter> letters = SpacedLetters.DrawnLettersOf(environment, word);
            word.VerticalPieces = [.. letters.Select((letter, at) =>
            {
                CssRectWord piece = Place(environment, box.ActualFont, OrientationAt(letter.Start), isUpwards,
                    new CssRectWord(box, text.Substring(letter.Start, letter.Length), at == 0 && word.HasSpaceBefore, at == letters.Count - 1 && word.HasSpaceAfter));
                piece.Height += letter.Spacing;

                // The space is above the letter in a line that runs upwards.
                if (isUpwards && piece.Vertical is { } place)
                    piece.Vertical = place with { GlyphOffset = place.GlyphOffset + new SizeF(0, (float)letter.Spacing) };

                return piece;
            })];
            return word.VerticalPieces.Sum(piece => piece.Height);
        }

        CharacterOrientation OrientationAt(int start)
        {
            if (isAllOnItsSide)
                return CharacterOrientation.Sideways;

            Rune.DecodeFromUtf16(text.AsSpan(start), out Rune character, out _);
            CharacterOrientation orientation = CharacterOrientations.Of(character.Value);
            return orientation == CharacterOrientation.Sideways && isAllUpright ? CharacterOrientation.Upright : orientation;
        }
    }

    /// <summary>Gives a piece its size on the page, as wide as its font is high, and the place of its characters in it.</summary>
    private static CssRectWord Place(ILayoutEnvironment environment, ILayoutFont font, CharacterOrientation orientation, bool isUpwards, CssRectWord piece)
    {
        double em = font.Size * 96 / 72;
        double width = environment.MeasureText(font, piece.Text).Width;

        // How far below the top of the run the middle of the square is, in a horizontal line.
        double middle = font.Height * CssLayoutEngine.TypicalAscentRatio - em * SquareMiddle;

        double length = width;
        double x = 0;
        double y = 0;
        switch (orientation)
        {
            case CharacterOrientation.Sideways:
                y = isUpwards ? width - font.Height : 0;
                break;

            case CharacterOrientation.Turned:
                x = middle - font.Height / 2;
                break;

            default:
                length = em;
                x = (font.Height - width) / 2;
                y = em / 2 - middle;
                if (orientation == CharacterOrientation.UprightShifted && environment.MeasureInk(font, piece.Text) is { IsEmpty: false } ink)
                {
                    // What is below the middle of the square goes to the right of it, and what is to the left of it goes
                    // above it. A font that has vertical forms has them there, give or take a few hundredths of an em.
                    double right = ink.X + ink.Width / 2 - width / 2;
                    double below = ink.Y + ink.Height / 2 + em * SquareMiddle;
                    x += below - right;
                    y += right - below;
                }

                break;
        }

        piece.Width = font.Height;
        piece.Height = length;
        piece.Vertical = new VerticalPlacement(
            orientation is CharacterOrientation.Sideways or CharacterOrientation.Turned ? isUpwards ? -90 : 90 : 0,
            new PointF((float)x, (float)y));
        return piece;
    }

    private static bool Is(string? value, string keyword) => value is not null && value.AsSpan().Trim().Equals(keyword, StringComparison.OrdinalIgnoreCase);
}
