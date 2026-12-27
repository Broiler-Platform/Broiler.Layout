using System.Globalization;
using Broiler.CSS;
using Broiler.Graphics.Text;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A font stands on the baseline with its own ascent above that (CSS 2.1 §10.8.1), and not with 0.8 of its height, which
/// is what a usual font has.
/// </summary>
/// <remarks>
/// Vazirmatn has 0.66 of its height above the baseline, so its text was 4px too low at 22px. All numbers are measured in
/// Chromium with that font.
/// </remarks>
public sealed class FontAscentTests
{
    /// <param name="lineHeight">The line height of a block of 22px text.</param>
    /// <param name="content">What is in the block.</param>
    /// <param name="words">How far each word is below the top of the block.</param>
    /// <param name="box">How far the box beside them is.</param>
    /// <param name="height">The height of the block.</param>
    [Theory]
    [InlineData("40px", "aa <i style='display:inline-block;width:10px;height:10px'></i>", "2", "15", 40)]
    [InlineData("40px", "aa <i style='display:inline-block;width:10px;height:60px'></i>", "37", "0", 75)]
    [InlineData("40px", "aa <b style='font-size:32px'>bb</b>", "5 -5", null, 43)]
    [InlineData("40px", "aa <b style='font-size:12px'>bb</b>", "2 13", null, 42)]
    [InlineData("40px", "aa <i style='display:inline-block;width:10px;height:10px;vertical-align:text-top'></i>", "2", "2", 40)]
    [InlineData("40px", "aa <i style='display:inline-block;width:10px;height:10px;vertical-align:text-bottom'></i>", "2", "27", 40)]
    [InlineData("40px", "aa <b style='font-size:12px;line-height:14px;vertical-align:text-top'>bb</b>", "2 0", null, 40)]
    [InlineData("40px", "aa <b style='font-size:12px;line-height:14px;vertical-align:text-bottom'>bb</b>", "2 21", null, 40)]
    [InlineData("40px", "aa <i style='display:inline-block;font-size:12px;line-height:20px'>bb</i>", "2 13", "12", 40)]
    [InlineData("40px", "aa <b style='line-height:20px'>bb</b>", "2 2", null, 40)]
    [InlineData("40px", "aa <b style='line-height:80px'>bb</b>", "22 22", null, 80)]
    [InlineData("40px", "aa<br/><br/>bb", "2 82", null, 120)]
    [InlineData("40px", "aa <i style='display:inline-block;width:10px;height:60px;vertical-align:bottom'></i>", "22", "0", 60)]
    [InlineData("normal", "aa <i style='display:inline-block;width:10px;height:10px'></i>", "0", "13", 35)]
    [InlineData("normal", "aa <i style='display:inline-block;width:10px;height:60px'></i>", "37", "0", 72)]
    [InlineData("normal", "aa <b style='font-size:32px'>bb</b>", "10 0", null, 50)]
    [InlineData("normal", "aa <b style='font-size:12px'>bb</b>", "0 11", null, 35)]
    [InlineData("normal", "aa <i style='display:inline-block;width:10px;height:10px;vertical-align:text-top'></i>", "0", "0", 35)]
    [InlineData("normal", "aa <i style='display:inline-block;width:10px;height:10px;vertical-align:text-bottom'></i>", "0", "25", 35)]
    [InlineData("normal", "aa <b style='font-size:12px;line-height:14px;vertical-align:text-top'>bb</b>", "0 -2", null, 35)]
    [InlineData("normal", "aa <b style='font-size:12px;line-height:14px;vertical-align:text-bottom'>bb</b>", "0 19", null, 35)]
    [InlineData("normal", "aa <i style='display:inline-block;font-size:12px;line-height:20px'>bb</i>", "0 11", "10", 35)]
    [InlineData("normal", "aa <b style='line-height:20px'>bb</b>", "0 0", null, 35)]
    [InlineData("normal", "aa <b style='line-height:80px'>bb</b>", "22 22", null, 80)]
    [InlineData("normal", "aa<br/><br/>bb", "0 70", null, 105)]
    [InlineData("normal", "aa <i style='display:inline-block;width:10px;height:60px;vertical-align:bottom'></i>", "25", "0", 60)]
    [InlineData("20px", "aa <i style='display:inline-block;width:10px;height:10px'></i>", "-8", "5", 20)]
    [InlineData("20px", "aa <i style='display:inline-block;width:10px;height:60px'></i>", "37", "0", 65)]
    [InlineData("20px", "aa <b style='font-size:32px'>bb</b>", "-5 -15", null, 23)]
    [InlineData("20px", "aa <b style='font-size:12px'>bb</b>", "-8 3", null, 22)]
    [InlineData("20px", "aa <i style='display:inline-block;width:10px;height:10px;vertical-align:text-top'></i>", "0", "0", 28)]
    [InlineData("20px", "aa <i style='display:inline-block;width:10px;height:10px;vertical-align:text-bottom'></i>", "-8", "17", 27)]
    [InlineData("20px", "aa <b style='font-size:12px;line-height:14px;vertical-align:text-top'>bb</b>", "0 -2", null, 28)]
    [InlineData("20px", "aa <b style='font-size:12px;line-height:14px;vertical-align:text-bottom'>bb</b>", "-8 11", null, 27)]
    [InlineData("20px", "aa <i style='display:inline-block;font-size:12px;line-height:20px'>bb</i>", "-8 3", "2", 22)]
    [InlineData("20px", "aa <b style='line-height:20px'>bb</b>", "-8 -8", null, 20)]
    [InlineData("20px", "aa <b style='line-height:80px'>bb</b>", "22 22", null, 80)]
    [InlineData("20px", "aa<br/><br/>bb", "-8 32", null, 60)]
    [InlineData("20px", "aa <i style='display:inline-block;width:10px;height:60px;vertical-align:bottom'></i>", "32", "0", 60)]
    public void Text_And_Boxes_Stand_By_The_Ascent(string lineHeight, string content, string words, string? box, double height)
    {
        var block = new InlineTestBlock(content, $"font-size:22px;line-height:{lineHeight}", width: 600, BlockBrs, fontOf: static size => new Vazirmatn(size));

        InlineTestBlock.AssertNear(words, block.Tops);
        if (box != null)
            Assert.Equal(double.Parse(box, CultureInfo.InvariantCulture), block.Element("i").Location.Y - block.Block.ClientTop, 1);
        Assert.Equal(height, block.Block.ActualBottom - block.Block.Location.Y, 1);
    }

    /// <summary>A normal line has the gap that the font wants between lines, and the glyph area does not.</summary>
    [Fact]
    public void A_Normal_Line_Has_The_Gap_Of_The_Font()
    {
        var block = new InlineTestBlock("aa<br/>bb", "font-size:16px;line-height:normal", prepare: BlockBrs, fontOf: static size => new Arial(size));

        InlineTestBlock.AssertNear("0 18", block.Tops);
        Assert.Equal(36, block.Block.ActualBottom - block.Block.Location.Y, 1);
        Assert.Equal(17, block.Block.LineBoxes.Concat(block.Block.Boxes.SelectMany(static box => box.LineBoxes)).First().Words[0].Height, 1);
    }

    /// <summary>A font that does not know its ascent has the usual one.</summary>
    [Fact]
    public void The_Usual_Ascent_Is_Four_Fifths()
    {
        ILayoutFont font = FixedFontLayoutEnvironment.WidthPerCharacter().GetFont("", 12, LayoutFontStyle.Regular);

        Assert.Equal(font.Height * 0.8, font.Ascent, 3);
        Assert.Equal(font.Height, font.LineSpacing, 3);
    }

    /// <summary>Has every line break stand between two lines, as Broiler.HTML does.</summary>
    private static void BlockBrs(InlineTestBlock page)
    {
        foreach (var br in MarkupBoxes.InDocumentOrder(page.Block).Where(static box => box.IsBrElement))
            br.Display = CssConstants.Block;
    }

    /// <summary>A font whose ascent, descent and line gap are given in parts of its size, and rounded as browsers do.</summary>
    private abstract class Font(double size, double ascent, double descent, double gap) : ILayoutFont
    {
        private double Pixels(double part) => Math.Round(size * 4 / 3 * part, MidpointRounding.AwayFromZero);

        public double Size => size;
        public double Ascent => Pixels(ascent);
        public double Height => Ascent + Pixels(descent);
        public double LineSpacing => Height + Pixels(gap);
        public double UnderlineOffset => Ascent;
        public double LeftPadding => 0;
        public string? FontFeatures => null;
    }

    private sealed class Vazirmatn(double size) : Font(size, 2100 / 2048.0, 1100 / 2048.0, 0);

    private sealed class Arial(double size) : Font(size, 1854 / 2048.0, 434 / 2048.0, 67 / 2048.0);
}
