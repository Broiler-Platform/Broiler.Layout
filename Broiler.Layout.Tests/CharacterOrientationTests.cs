using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>Which characters stand upright in a vertical line (UAX #50).</summary>
public sealed class CharacterOrientationTests
{
    [Theory]
    [InlineData("日語あア々〆한ㄅ㈱①★☎♥§©×１Ａｚ＋・", CharacterOrientation.Upright)]
    [InlineData("、。，．！？ぁっゃゅょァッャュョヵㇰ㌀㌔゛", CharacterOrientation.UprightShifted)]
    [InlineData("「」『』（）【】〈〉［］｛｝ー〜～：；＿", CharacterOrientation.Turned)]
    [InlineData("AZaz09.,:;!?()[]-–—…“”‘’éΩЖאسกनｱ→√ \u00A0", CharacterOrientation.Sideways)]
    public void Characters_Have_The_Orientation_Of_Unicode(string characters, object orientation) =>
        Assert.All(characters, character => Assert.Equal(orientation, CharacterOrientations.Of(character)));

    /// <summary>The first and the last characters of a few ranges, and their neighbours.</summary>
    [Theory]
    [InlineData(0x2E7F, 0x2E80, CharacterOrientation.Sideways, CharacterOrientation.Upright)]
    [InlineData(0x3000, 0x3001, CharacterOrientation.Upright, CharacterOrientation.UprightShifted)]
    [InlineData(0x3007, 0x3008, CharacterOrientation.Upright, CharacterOrientation.Turned)]
    [InlineData(0xA4CF, 0xA4D0, CharacterOrientation.Upright, CharacterOrientation.Sideways)]
    [InlineData(0xFF60, 0xFF61, CharacterOrientation.Turned, CharacterOrientation.Sideways)]
    [InlineData(0x1EFFF, 0x1F000, CharacterOrientation.Sideways, CharacterOrientation.Upright)]
    [InlineData(0x1FFFF, 0x20000, CharacterOrientation.Sideways, CharacterOrientation.Upright)]
    [InlineData(0x10FFFD, 0x10FFFE, CharacterOrientation.Upright, CharacterOrientation.Sideways)]
    public void Ranges_End_Where_They_Should(int last, int first, object before, object after)
    {
        Assert.Equal(before, CharacterOrientations.Of(last));
        Assert.Equal(after, CharacterOrientations.Of(first));
    }
}
