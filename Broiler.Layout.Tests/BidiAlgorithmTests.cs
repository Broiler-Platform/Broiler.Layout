using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// The embedding levels that the Unicode Bidirectional Algorithm gives to text (UAX #9), an even one for what runs from left
/// to right and an odd one for what runs from right to left.
/// </summary>
public sealed class BidiAlgorithmTests
{
    private const string Hebrew = "אבג", Arabic = "بجد";

    /// <summary>Capitals A to C are Arabic letters and X to Z Hebrew ones.</summary>
    [Theory]
    [InlineData("I1", "ab 12", false, "00000")]
    [InlineData("I2", "ab 12", true, "22222")]
    [InlineData("I2", "ab. ", true, "2211")]
    [InlineData("W2, a number after Arabic", "a AB 12 b", false, "001112200")]
    [InlineData("W4, a separator between two numbers", "X 1,2", true, "11222")]
    [InlineData("W4, one after Arabic", "A 1-2", true, "11212")]
    [InlineData("W5, signs beside a number", "X 5%", true, "1122")]
    [InlineData("W7, a number after Latin", "X a 1", true, "11222")]
    [InlineData("N0, brackets around the direction of the paragraph", "a (X b) Y", false, "000100001")]
    [InlineData("N0, brackets after the other direction", "a X (Y) b", false, "001111100")]
    [InlineData("N0, a mark after a bracket", "a X (Y)\u0301 b", false, "0011111100")]
    [InlineData("N1, between two of one direction", "X - Y", false, "11111")]
    [InlineData("N2, between two of different ones", "X - b", false, "10000")]
    [InlineData("X4, an override", "\u202Eab 1\u202C", false, "1111")]
    [InlineData("X2, an embedding", "\u202Aa X\u202C", true, "223")]
    [InlineData("X5a, an isolate", "X \u2066a\u2069 1", false, "1112112")]
    [InlineData("X9, no isolate without its end", "\u2067a", false, "02")]
    public void Characters_Have_The_Level_Of_The_Rule(string rule, string text, bool isRightToLeft, string expected)
    {
        text = string.Concat(text.Select(c => c is >= 'A' and <= 'C' ? Arabic[c - 'A'] : c is >= 'X' and <= 'Z' ? Hebrew[c - 'X'] : c));
        var levels = new byte[text.Length];
        BidiAlgorithm.Resolve(text, isRightToLeft, levels);

        // The characters that X9 removes have none.
        Assert.Equal((rule, expected), (rule, string.Concat(levels.Where((_, i) => text[i] is not (>= '\u202A' and <= '\u202E')))));
    }

    [Theory]
    [InlineData("12 ab אב", false)]
    [InlineData("12 אב ab", true)]
    [InlineData("\u2067אב\u2069 ab", false)]
    [InlineData("12 !", null)]
    public void The_First_Letter_Says_Which_Way_Text_Runs(string text, bool? isRightToLeft) =>
        Assert.Equal(isRightToLeft, BidiAlgorithm.IsRightToLeft(text));
}
