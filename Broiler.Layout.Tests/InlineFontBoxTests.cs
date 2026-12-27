using System.Drawing;
using System.Globalization;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// An inline box is as tall as its own font, whatever it holds (CSS 2.1 §10.6.1). That is the box script is told of, and the containing
/// block of what is positioned in it. Its rectangle on the line, which its background is painted in, is around what it holds.
/// </summary>
/// <remarks>
/// The font is 16px tall, 12.8px of that above the baseline, and the lines are 20px. An inline-block of 80px that stands on the baseline is
/// at the top of its line, so the font begins 67.2px down. Browsers have the same, but for the ascent of their font.
/// </remarks>
public sealed class InlineFontBoxTests
{
    private const string Box = "<u style='display:inline-block;width:40px;height:80px'> </u>";

    private const string Marks = "<i style='position:absolute;left:0;top:0;width:1px;height:1px'> </i><s style='position:absolute;right:0;bottom:0;width:1px;height:1px'> </s>";

    /// <param name="content">What is in the block, with a <c>b</c> that has the marks in it at the place of the <c>*</c>.</param>
    /// <param name="expected">The left, top, width and height of the border box.</param>
    [Theory]
    [InlineData("<b>BOX*</b>", "0 67.2 40 16")]
    [InlineData("<b>aBOX*</b>", "0 67.2 48 16")]
    [InlineData("<b>a*</b>BOX", "0 67.2 8 16")]
    [InlineData("<b><u style='display:inline-block;width:4px;height:4px'> </u>*</b>", "0 2 4 16")]
    [InlineData("<b><em>BOX</em>*</b>", "0 67.2 40 16")]
    [InlineData("<b><em style='padding:10px;border:3px solid'>BOX</em>*</b>", "0 67.2 66 16")]
    [InlineData("<b style='padding:3px 5px 7px 9px;border:2px solid'>BOX*</b>", "0 62.2 58 30")]
    [InlineData("<b style='top:11px;left:7px'>BOX*</b>", "7 78.2 40 16")]
    [InlineData("<em style='position:relative;top:5px'>a<b style='top:4px'>BOX*</b></em>", "8 76.2 40 16")]
    [InlineData("<b style='vertical-align:top'>BOX*</b>", "0 67.2 40 16")]
    [InlineData("<b style='vertical-align:bottom'>BOX*</b>", "0 67.2 40 16")]
    [InlineData("<b>a<u style='display:inline-block;width:40px;height:80px;vertical-align:top'> </u>*</b>", "0 2 48 16")]
    [InlineData("<b><u style='display:inline-block'>BOX</u>*</b>", "0 67.2 40 16")]
    public void It_Is_As_Tall_As_The_Font(string content, string expected)
    {
        var block = Laid(content);
        var inline = block.Element("b");

        InlineTestBlock.AssertNear(expected, Text(block, inline.BorderBox));
        Assert.Equal(inline.BorderBox, inline.BoxAroundItsLines);
        AssertHoldsMarks(block, inline.InlinePaddingBoxOn(Assert.Single(inline.Rectangles).Key));
    }

    /// <summary>Over several lines, it is from the top of the font on the first one to its bottom on the last one.</summary>
    [Fact]
    public void Over_Lines_It_Goes_From_Font_To_Font()
    {
        const string wide = "<u style='display:inline-block;width:100px;height:80px'> </u>";
        var block = Laid($"<b>{wide}{wide}*</b>");
        var inline = block.Element("b");
        var boxes = inline.Rectangles.Keys.Select(inline.InlineBorderBoxOn).OrderBy(static box => box.Top).ToArray();

        Assert.Equal(2, boxes.Length);
        Assert.All(boxes, static box => Assert.Equal(16, box.Height, 0.1));
        Assert.Equal(RectangleF.Union(boxes[0], boxes[1]), inline.BoxAroundItsLines);
        AssertHoldsMarks(block, RectangleF.Union(boxes[0], boxes[1]));
    }

    /// <summary>What is painted as its background goes on being around what it holds.</summary>
    [Fact]
    public void Its_Rectangle_Is_Around_What_It_Holds()
    {
        var block = Laid("<b>BOX*</b>");
        var rectangle = Assert.Single(block.Element("b").Rectangles).Value;

        Assert.Equal(block.Block.ClientTop, rectangle.Top, 0.1);
        Assert.Equal(block.Block.ClientTop + 80, rectangle.Bottom, 0.1);
    }

    /// <summary>A line of vertical text has its top at the right, or at the left.</summary>
    [Theory]
    [InlineData("vertical-rl")]
    [InlineData("vertical-lr")]
    public void It_Turns_With_The_Line(string writingMode)
    {
        var block = Laid("<b>BOX</b>", $"height:300px;writing-mode:{writingMode}");
        var inline = block.Element("b");
        var (line, rectangle) = Assert.Single(inline.Rectangles);
        var box = inline.InlineBorderBoxOn(line);

        Assert.True(line.FontBoxes.ContainsKey(inline));
        Assert.Equal(16, box.Width, 0.1);
        Assert.Equal((rectangle.Top, rectangle.Height), (box.Top, box.Height));
        Assert.Equal(12.8, writingMode == "vertical-rl" ? box.Right - rectangle.Left : rectangle.Right - box.Left, 0.1);
    }

    /// <summary>An image is no such box, and all of its rectangle.</summary>
    [Fact]
    public void An_Image_Is_Its_Rectangle()
    {
        var block = Laid("<b><img style='width:40px;height:80px'/></b>");

        InlineTestBlock.AssertNear("0 0 40 80", Text(block, block.Element("img").BorderBox));
        InlineTestBlock.AssertNear("0 67.2 40 16", Text(block, block.Element("b").BorderBox));
    }

    /// <summary>Nor is an item of a flex container, which stands on its line whole.</summary>
    [Fact]
    public void An_Item_Of_A_Flex_Container_Is_Its_Rectangle()
    {
        var block = Laid("<b><em>a</em>BOX</b>", "display:flex");
        var item = block.Element("b");

        Assert.All(block.Block.LineBoxes, line => Assert.False(line.FontBoxes.ContainsKey(item)));
    }

    private static InlineTestBlock Laid(string content, string style = "") => new(
        content.Replace("BOX", Box).Replace("*", Marks).Replace("<b>", "<b style=''>").Replace("<b style='", "<b style='position:relative;"), style);

    private static void AssertHoldsMarks(InlineTestBlock block, RectangleF box)
    {
        var (first, last) = (block.Element("i").Location, block.Element("s").Location);

        Assert.Equal(box.Left, first.X, 0.1);
        Assert.Equal(box.Top, first.Y, 0.1);
        Assert.Equal(box.Right - 1, last.X, 0.1);
        Assert.Equal(box.Bottom - 1, last.Y, 0.1);
    }

    private static string Text(InlineTestBlock block, RectangleF box) => string.Join(' ',
        new[] { box.X - block.Block.ClientLeft, box.Y - block.Block.ClientTop, box.Width, box.Height }.Select(static value => value.ToString("0.##", CultureInfo.InvariantCulture)));
}
