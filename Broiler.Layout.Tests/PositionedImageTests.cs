using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Broiler.Layout.IR;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS2.1 §9.6.1: an absolutely positioned image is out of the flow. The text around it is where it is without the
/// image, and the image is where it would be in the flow (§10.3.7), or where its insets have it.
/// </summary>
/// <remarks>
/// <para>
/// An image holds its word itself, and that was put on the line and taken off it again. It still began another line
/// where it did not fit, and counted for the baseline and the alignment of the line it was on: in a 36.5px block,
/// "bbbb" in a link after an image was 39.8px down and not 16px, and in one of 50.5px both words were 7.8px too low.
/// </para>
/// <para>
/// In the contents <c>*</c> is the image, 8px wide and 5px tall. Places are from the left and the top of the block.
/// They were measured in Chromium 159 with a font like the one here: 8px a character, in lines of 16px. Every page is
/// laid out twice, and comes out the same.
/// </para>
/// </remarks>
public sealed class PositionedImageTests
{
    /// <summary>A positioned box that holds a word of text itself, which hosts do not make, but is one like an image.</summary>
    private const string TextBox = "<u style='position:absolute'/>";

    /// <summary>
    /// "aaaa " and "bbbb", which fit on a line only in the widest block. In a link with "bbbb" the image is where that is,
    /// and goes to the next line with it. Without a link it stays on the line, unless the space before it does not fit
    /// there, as in the narrowest block.
    /// </summary>
    [Theory]
    [InlineData("36.5px", "left", "aaaa@0,0 bbbb@0,16", "0,16", "0,16")]
    [InlineData("36.5px", "center", "aaaa@2.25,0 bbbb@2.25,16", "2.25,16", "2.25,16")]
    [InlineData("36.5px", "right", "aaaa@4.5,0 bbbb@4.5,16", "4.5,16", "4.5,16")]
    [InlineData("40.5px", "left", "aaaa@0,0 bbbb@0,16", "0,16", "32,0")]
    [InlineData("40.5px", "center", "aaaa@4.25,0 bbbb@4.25,16", "4.25,16", "36.25,0")]
    [InlineData("40.5px", "right", "aaaa@8.5,0 bbbb@8.5,16", "8.5,16", "40.5,0")]
    [InlineData("44.5px", "left", "aaaa@0,0 bbbb@0,16", "0,16", "32,0")]
    [InlineData("44.5px", "center", "aaaa@6.25,0 bbbb@6.25,16", "6.25,16", "38.25,0")]
    [InlineData("44.5px", "right", "aaaa@12.5,0 bbbb@12.5,16", "12.5,16", "44.5,0")]
    [InlineData("50.5px", "left", "aaaa@0,0 bbbb@0,16", "0,16", "32,0")]
    [InlineData("50.5px", "center", "aaaa@9.25,0 bbbb@9.25,16", "9.25,16", "41.25,0")]
    [InlineData("50.5px", "right", "aaaa@18.5,0 bbbb@18.5,16", "18.5,16", "50.5,0")]
    [InlineData("80.5px", "left", "aaaa@0,0 bbbb@40,0", "40,0", "40,0")]
    [InlineData("80.5px", "center", "aaaa@4.25,0 bbbb@44.25,0", "44.25,0", "44.25,0")]
    [InlineData("80.5px", "right", "aaaa@8.5,0 bbbb@48.5,0", "48.5,0", "48.5,0")]
    public void The_Text_Is_Where_It_Is_Without_The_Image(
        string width, string align, string words, string placeInLink, string placeWithoutLink)
    {
        string style = $"width:{width};text-align:{align}";
        int lines = width == "80.5px" ? 1 : 2;

        foreach (var (content, place) in new[] { ("aaaa <a>*bbbb</a>", placeInLink), ("aaaa *bbbb", placeWithoutLink) })
        {
            foreach (string positioned in new[] { "*", TextBox, "" })
            {
                var block = Layout(content.Replace("*", positioned), style);

                Assert.Equal(words, Words(block));
                Assert.Equal(16 * lines, block.Size.Height);
                Assert.Equal(lines, block.LineBoxes.Count);

                if (positioned != "")
                    Assert.Equal(place, Place(block, Positioned(block)!));
            }
        }
    }

    /// <summary>
    /// Lines lower and higher than the font, which is 16px tall. An image stood on a baseline as far below the top of the
    /// line as in one that high, and a line of 12px was 14px high.
    /// </summary>
    [Theory]
    [InlineData("12px", "36.5px", "aaaa@0,-2 bbbb@0,10", 24, "0,12")]
    [InlineData("12px", "50.5px", "aaaa@0,-2 bbbb@0,10", 24, "0,12")]
    [InlineData("12px", "80.5px", "aaaa@0,-2 bbbb@40,-2", 12, "40,0")]
    [InlineData("14px", "80.5px", "aaaa@0,-1 bbbb@40,-1", 14, "40,0")]
    [InlineData("24px", "36.5px", "aaaa@0,4 bbbb@0,28", 48, "0,24")]
    [InlineData("24px", "50.5px", "aaaa@0,4 bbbb@0,28", 48, "0,24")]
    [InlineData("24px", "80.5px", "aaaa@0,4 bbbb@40,4", 24, "40,0")]
    public void A_Line_Is_As_High_As_Without_The_Image(string lineHeight, string width, string words, int height, string place)
    {
        var block = Layout("aaaa <a>*bbbb</a>", $"width:{width};line-height:{lineHeight}");

        Assert.Equal((words, height, place), (Words(block), block.Size.Height, Place(block, Positioned(block)!)));
    }

    /// <summary>
    /// Neither the size nor the margins, padding, border or alignment of the image move the text. The numbers are the
    /// place and the size of its border box.
    /// </summary>
    [Theory]
    [InlineData("width:20px;height:40px", "0,16", 20, 40)]
    [InlineData("width:60px;height:16px", "0,16", 60, 16)]
    [InlineData("margin-left:3px;margin-top:2px;margin-right:9px;margin-bottom:9px", "3,18", 8, 5)]
    [InlineData("padding-left:4px;padding-top:1px;padding-right:2px;padding-bottom:3px", "0,16", 14, 9)]
    [InlineData("vertical-align:top", "0,16", 8, 5)]
    [InlineData("vertical-align:middle", "0,16", 8, 5)]
    [InlineData("vertical-align:bottom", "0,16", 8, 5)]
    [InlineData("vertical-align:20px", "0,16", 8, 5)]
    [InlineData("vertical-align:-20px", "0,16", 8, 5)]
    [InlineData("position:fixed", "0,16", 8, 5)]
    public void Nothing_About_The_Image_Moves_The_Text(string image, string place, int width, int height)
    {
        foreach (string link in new[] { "a", "a style='vertical-align:4px'" })
        {
            var block = Layout($"aaaa <{link}>*bbbb</a>", "width:50.5px", image);
            var without = Layout($"aaaa <{link}>bbbb</a>", "width:50.5px");

            Assert.Equal((Words(without), without.Size.Height), (Words(block), block.Size.Height));
        }

        var page = Layout("aaaa <a>*bbbb</a>", "width:50.5px", image);
        var box = Positioned(page)!;

        Assert.Equal(("aaaa@0,0 bbbb@0,16", 32), (Words(page), page.Size.Height));
        Assert.Equal((place, width, height), (Place(page, box), box.Size.Width, box.Size.Height));
    }

    /// <summary>
    /// An image with insets is there, and its word with it, which was left behind on the line. The word is inside the
    /// padding at its sides, and as tall as the box.
    /// </summary>
    [Theory]
    [InlineData("left:3px;top:4px", "3,4", "3,4")]
    [InlineData("right:2px;bottom:1px", "40.5,26", "40.5,26")]
    [InlineData("left:3px", "3,16", "3,16")]
    [InlineData("top:4px", "0,4", "0,4")]
    [InlineData("left:3px;margin-left:2px;padding-left:4px;padding-top:6px", "5,16", "9,16")]
    public void An_Image_With_Insets_Is_Where_They_Have_It(string image, string place, string wordPlace)
    {
        var block = Layout("aaaa <a>*bbbb</a>", "width:50.5px;position:relative", image);
        var box = Positioned(block)!;
        var word = Assert.Single(box.Words);

        Assert.Equal(("aaaa@0,0 bbbb@0,16", 32), (Words(block), block.Size.Height));
        Assert.Equal((place, wordPlace), (Place(block, box), Place(block, word.Left, word.Top)));
    }

    /// <summary>
    /// The link is around its text only. It had a second rectangle, around the image's word, and its background was drawn
    /// there, too.
    /// </summary>
    [Theory]
    [InlineData("36.5px", "left", "0,16")]
    [InlineData("50.5px", "right", "18.5,16")]
    [InlineData("80.5px", "center", "44.25,0")]
    public void The_Link_Is_Around_Its_Text(string width, string align, string place)
    {
        var block = Layout("aaaa <a>*bbbb</a>", $"width:{width};text-align:{align}", "width:60px;height:40px");
        var rectangle = Assert.Single(MarkupBoxes.Find(block, "a").Rectangles.Values);

        Assert.Equal((place, 32, 16), (Place(block, rectangle.X, rectangle.Y), rectangle.Width, rectangle.Height));
    }

    /// <summary>
    /// Between two blocks and as all that is in one, the image is no line there, and the margins above and below it, 16px
    /// each, collapse (§8.3.1). They added up, as they do on both sides of a line.
    /// </summary>
    [Theory]
    [InlineData("*")]
    [InlineData("<a>*</a>")]
    [InlineData("<div style='margin-top:16px;margin-bottom:16px'>*</div>")]
    public void Margins_Collapse_Past_An_Image(string content)
    {
        const string Paragraph = "<div style='margin-top:16px;margin-bottom:16px'>";
        var block = Layout($"{Paragraph}aaaa</div>{content}{Paragraph}bbbb</div>", "width:100px");

        Assert.Equal(("aaaa@0,0 bbbb@0,32", 48), (Words(block), block.Size.Height));
        Assert.Equal("0,32", Place(block, Positioned(block)!));
    }

    /// <summary>
    /// A line that starts with the image starts with the text after it, however wide that is. An image between two words
    /// or two spaces, or at the end of a line, is not there for them. In right-to-left text it is at the left of its
    /// place, on a justified line it moves with the word it is next to, and beside a float with the text.
    /// </summary>
    [Theory]
    [InlineData("*aaaaaaaa", "width:30px", "aaaaaaaa@0,0", 16, "0,0")]
    [InlineData("<b>*</b>aaaaaaaa", "width:30px", "aaaaaaaa@0,0", 16, "0,0")]
    [InlineData("aa*bbbb cc", "width:50px", "aa@0,0 bbbb@16,0 cc@0,16", 32, "16,0")]
    [InlineData("aaaa * bbbb", "width:50.5px", "aaaa@0,0 bbbb@0,16", 32, "32,0")]
    [InlineData("aaaa bbbb*", "width:50.5px;text-align:right", "aaaa@18.5,0 bbbb@18.5,16", 32, "50.5,16")]
    [InlineData("aaaa <a>bbbb*</a>", "width:100px;text-align:right", "aaaa@28,0 bbbb@68,0", 16, "100,0")]
    [InlineData("aaaa ***bbbb", "width:50.5px;text-align:center", "aaaa@9.25,0 bbbb@9.25,16", 32, "41.25,0")]
    [InlineData("אאאא <a>*בבבב</a>", "width:80.5px;direction:rtl", "אאאא@48.5,0 בבבב@8.5,0", 16, "32.5,0")]
    [InlineData("אאאא <a>*בבבב</a>", "width:50.5px;direction:rtl", "אאאא@18.5,0 בבבב@18.5,16", 32, "42.5,16")]
    [InlineData("*אאאא בבבב", "width:80.5px;direction:rtl", "אאאא@48.5,0 בבבב@8.5,0", 16, "72.5,0")]
    [InlineData("אאאא בבבב*", "width:80.5px;direction:rtl", "אאאא@48.5,0 בבבב@8.5,0", 16, "0.5,0")]
    [InlineData("aa bb *cc dd", "width:75px;text-align:justify", "aa@0,0 bb@29.5,0 cc@59,0 dd@0,16", 32, "59,0")]
    [InlineData("aa bb* cc dd", "width:75px;text-align:justify", "aa@0,0 bb@29.5,0 cc@59,0 dd@0,16", 32, "45.5,0")]
    [InlineData("aa bb cc* dddd", "width:75px;text-align:justify", "aa@0,0 bb@29.5,0 cc@59,0 dddd@0,16", 32, "75,0")]
    [InlineData(Float + "*aaaa bbbb", "width:60px", "aaaa@20,0 bbbb@0,16", 32, "20,0")]
    [InlineData("*" + Float + "aaaa", "width:60px", "aaaa@20,0", 16, "20,0")]
    [InlineData("aaaa <a style='white-space:nowrap'>*bbbb cc</a>", "width:90px", "aaaa@0,0 bbbb@0,16 cc@40,16", 32, "0,16")]
    [InlineData("aaaa <a style='white-space:nowrap'>*bbbb cc</a>", "width:100px", "aaaa@0,0 bbbb@40,0 cc@80,0", 16, "40,0")]
    [InlineData("aaaa<a style='padding-left:5px;padding-right:5px'>*bbbb</a>", "width:100px;text-align:right", "aaaa@26,0 bbbb@63,0", 16, "63,0")]
    [InlineData("aaaa <a style='padding-left:5px;padding-right:5px'>*bbbb</a>", "width:50.5px;text-align:right", "aaaa@18.5,0 bbbb@13.5,16", 32, "13.5,16")]
    public void An_Image_Anywhere_On_A_Line_Is_Not_On_It(string content, string style, string words, int height, string place)
    {
        var block = Layout(content, style);

        Assert.Equal((words, height, place), (Words(block), block.Size.Height, Place(block, Positioned(block)!)));
    }

    /// <summary>
    /// A 60px inline-block with a block in an inline box in it, whose text is on lines of the inline-block. The image is
    /// at the top of its line there, too, where it was on the baseline, however tall it is.
    /// </summary>
    [Theory]
    [InlineData("left", "aaaa *bbbbb", "aaaa@0,0 bbbbb@0,16 zz@0,32", 48, "32,0")]
    [InlineData("left", "aaaa <i>*bbbbb</i>", "aaaa@0,0 bbbbb@0,16 zz@0,32", 48, "0,16")]
    [InlineData("left", "*aaaaaa", "aaaaaa@0,0 zz@0,16", 32, "0,0")]
    [InlineData("left", "aaaa bb*", "aaaa@0,0 bb@40,0 zz@0,16", 32, "56,0")]
    [InlineData("center", "aaaa *bbbbb", "aaaa@14,0 bbbbb@10,16 zz@22,32", 48, "46,0")]
    [InlineData("center", "aaaa <i>*bbbbb</i>", "aaaa@14,0 bbbbb@10,16 zz@22,32", 48, "10,16")]
    [InlineData("center", "*aaaaaa", "aaaaaa@6,0 zz@22,16", 32, "6,0")]
    [InlineData("center", "aaaa bb*", "aaaa@2,0 bb@42,0 zz@22,16", 32, "58,0")]
    [InlineData("right", "aaaa *bbbbb", "aaaa@28,0 bbbbb@20,16 zz@44,32", 48, "60,0")]
    [InlineData("right", "aaaa <i>*bbbbb</i>", "aaaa@28,0 bbbbb@20,16 zz@44,32", 48, "20,16")]
    [InlineData("right", "*aaaaaa", "aaaaaa@12,0 zz@44,16", 32, "12,0")]
    [InlineData("right", "aaaa bb*", "aaaa@4,0 bb@44,0 zz@44,16", 32, "60,0")]
    public void An_Image_In_A_Block_On_The_Lines_Of_Another_Is_Not_On_Them(
        string align, string content, string words, int height, string place)
    {
        foreach (var (width, tall) in new[] { (8, 5), (20, 40) })
        {
            var block = Layout(
                $"<span style='display:inline-block;width:60px;text-align:{align}'><b><div>{content}</div>zz</b></span>",
                "width:200px", $"width:{width}px;height:{tall}px");
            var box = Positioned(block)!;

            Assert.Equal((words, height, place), (Words(block), block.Size.Height, Place(block, box)));
            Assert.Equal((width, tall), (box.Size.Width, box.Size.Height));
        }
    }

    /// <summary>
    /// The image in such a block has its margins, 4px above, 2px right, 1px below and 3px left of it, and its padding. In
    /// right-to-left text it is at the left of its place.
    /// </summary>
    [Theory]
    [InlineData("ltr", "aaaa *bbbbb</div>zz", "aaaa@0,0 bbbbb@0,16 zz@0,32", "35,4")]
    [InlineData("rtl", "אאאא *בבבבב</div>גג", "אאאא@28,0 בבבבב@20,16 גג@44,32", "11,4")]
    public void An_Image_In_Such_A_Block_Has_Its_Margins(string direction, string content, string words, string place)
    {
        var block = Layout(
            $"<span style='display:inline-block;width:60px;direction:{direction}'><b><div>{content}</b></span>", "width:200px",
            "margin-top:4px;margin-right:2px;margin-bottom:1px;margin-left:3px;padding-right:1px;padding-bottom:2px;padding-left:6px");
        var box = Positioned(block)!;

        Assert.Equal((words, place), (Words(block), Place(block, box)));
        Assert.Equal((15, 7), (box.Size.Width, box.Size.Height));
    }

    /// <summary>
    /// The image in such a block has its size in vertical text, too, so that it is drawn. Its place is not turned with the
    /// lines there, as that of no positioned box is.
    /// </summary>
    [Fact]
    public void An_Image_In_Such_A_Block_Has_Its_Size_In_Vertical_Text()
    {
        const string Vertical = "writing-mode:vertical-rl";
        var box = Positioned(Layout(
            $"<span style='display:inline-block;{Vertical}'><b style='{Vertical}'><div style='{Vertical}'>aaaa *bbbb</div>zz</b></span>",
            $"height:90px;{Vertical}"))!;

        Assert.Equal((8, 5), (box.Size.Width, box.Size.Height));
    }

    /// <summary>
    /// An image that becomes positioned once it has been laid out on the line, as by a script, leaves the line, and the
    /// rectangle it had there, where it would still be drawn.
    /// </summary>
    [Theory]
    [InlineData("aaaa <a>*bbbb</a>")]
    [InlineData("<span style='display:inline-block'><b><div>aaaa *bbbb</div>zz</b></span>")]
    public void An_Image_That_Becomes_Positioned_Leaves_The_Line(string content)
    {
        var block = Layout(content, "width:100px", "position:static");
        var image = MarkupBoxes.Find(block, "img");
        Assert.Single(image.Rectangles);

        image.Position = CssConstants.Absolute;
        var root = block.ParentBox!.ParentBox!;
        root.PerformLayout(root.LayoutEnvironment);

        Assert.StartsWith("aaaa@0,0 bbbb@40,0", Words(block));
        Assert.Equal("40,0", Place(block, image));
        Assert.Empty(image.Rectangles);
    }

    /// <summary>
    /// Text that a positioned box holds itself is drawn once, where the box is: with a link that goes to the next line
    /// there, and level with the text on a line that is higher than it.
    /// </summary>
    [Theory]
    [InlineData("width:50.5px", "0,16")]
    [InlineData("width:80.5px", "40,0")]
    [InlineData("width:50.5px;line-height:24px", "0,28")]
    [InlineData("width:80.5px;line-height:24px", "40,4")]
    public void The_Text_Of_A_Positioned_Box_Is_Drawn_Once(string style, string place)
    {
        var block = Layout($"aaaa <a>{TextBox}bbbb</a>", style);
        var root = block;

        while (root.ParentBox != null)
            root = root.ParentBox;

        var drawn = Assert.Single(Drawn(FragmentTreeBuilder.Build(root)), inline => inline.Text == "x");
        Assert.Equal(place, Place(block, drawn.X, drawn.Y));
    }

    private const string Float = "<b style='float:left;width:20px;height:16px'/>";

    /// <summary>
    /// Lays out <paramref name="content"/> in a block with the declarations of <paramref name="style"/>, away from the
    /// corner of the page, and again. The image has those of <paramref name="image"/> besides its size.
    /// </summary>
    private static CssBox Layout(string content, string style, string image = "")
    {
        var page = new LayoutTestPage("800px");
        LayoutTestPage.Styled(page.Block, "height:7px");
        var block = MarkupBoxes.Add(page.Block, $"<div style='margin-left:50px;{style}'>"
            + content.Replace("*", $"<img src='i.png' style='position:absolute;width:8px;height:5px;{image}'/>") + "</div>");

        if (content.Contains(TextBox))
        {
            var box = MarkupBoxes.Find(block, "u");
            box.Text = "x".AsMemory();
            box.ParseToWords();
        }

        page.Layout();
        var first = (Words(block), block.Size, Positioned(block)?.Bounds);

        page.Layout();
        Assert.Equal(first, (Words(block), block.Size, Positioned(block)?.Bounds));
        return block;
    }

    /// <summary>The first positioned box in <paramref name="box"/>.</summary>
    private static CssBox? Positioned(CssBox box)
    {
        if (box.Position is CssConstants.Absolute or CssConstants.Fixed)
            return box;

        return box.Boxes.Select(Positioned).FirstOrDefault(found => found != null);
    }

    /// <summary>The words in the flow, and where each is in <paramref name="block"/>, as <c>aaaa@0,0 bbbb@0,16</c>.</summary>
    private static string Words(CssBox block) => string.Join(' ', MarkupBoxes.WordsIn(block)
        .Where(word => !CssLayoutEngine.IsInAbsposSubtree(word.OwnerBox, block))
        .Select(word => $"{word.Text}@{Place(block, word.Left, word.Top)}"));

    private static string Place(CssBox block, CssBox box) => Place(block, box.Location.X, box.Location.Y);

    private static string Place(CssBox block, double left, double top) =>
        string.Create(CultureInfo.InvariantCulture, $"{left - block.Location.X},{top - block.Location.Y}");

    private static IEnumerable<InlineFragment> Drawn(Fragment fragment) =>
        (fragment.Lines ?? []).SelectMany(line => line.Inlines).Concat(fragment.Children.SelectMany(Drawn));
}
