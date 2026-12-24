using System.Drawing;
using System.Globalization;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// The boxes around an absolutely or fixed positioned image, inline-blocks and links among them, are as they are without the
/// image (CSS 2.1 §9.6.1), and it is where the one that it is placed in has it (§10.1).
/// </summary>
/// <remarks>
/// <para>
/// The image was on the line that it has only its static position from, and its bottom was the line's baseline: beside one
/// 60px tall, text in 16px lines was 47px down, and the block around it 63px tall. Off the line (<see
/// cref="PositionedImageTests"/>), it no longer kept the boxes that hold nothing else where they are, and went along with
/// them.
/// </para>
/// <para>
/// A row here is a page 500px wide and what is on it, in the order of the document: each word, <c>img</c>, <c>a</c> and
/// <c>b</c>, which stands for any other box, with how far it is from the left and the top of the page, and how large it is.
/// Every page is laid out twice, to the same. A character is 8px wide, and a line 16px tall. The numbers are Chromium
/// 159's, but for a fifth of a pixel: it has the baseline 13px down such a line, and this engine has it 12.8px down.
/// </para>
/// </remarks>
public sealed class PositionedImageContainerTests
{
    /// <summary>An image that is 120px wide and 60px tall at the top left of what it is placed in, the page if nothing else.</summary>
    private const string Image = "<img src='400x200' style='position:absolute;left:0;top:0;width:120px'/>";

    private const string Fixed = "<img src='400x200' style='position:fixed;left:0;top:0;width:120px'/>";

    private const string Icon = "<img src='16x16' style='position:absolute;left:0;top:0'/>";

    /// <summary>
    /// The text beside the image is at the top of its line in a block, an inline-block, a float, a table cell and a flex item,
    /// and each of them is as tall as the text.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData($"<b style='display:block'>{Image}aaaa</b>", "b 0,0 500x16 | img 0,0 120x60 | aaaa 0,0")]
    [InlineData($"<b style='display:block'>aaaa{Image}</b>", "b 0,0 500x16 | aaaa 0,0 | img 0,0 120x60")]
    [InlineData($"<b style='display:block'>{Fixed}aaaa</b>", "b 0,0 500x16 | img 0,0 120x60 | aaaa 0,0")]
    [InlineData($"<b style='display:block'>aaaa{Fixed}</b>", "b 0,0 500x16 | aaaa 0,0 | img 0,0 120x60")]
    [InlineData($"<b style='display:inline-block;padding-left:130px'>{Image}aaaa</b>", "b 0,0 162x16 | img 0,0 120x60 | aaaa 130,0")]
    [InlineData($"<b style='float:left;padding-left:130px'>{Image}aaaa</b>", "b 0,0 162x16 | img 0,0 120x60 | aaaa 130,0")]
    [InlineData($"<div style='display:table'><div style='display:table-row'><b style='display:table-cell;padding-left:130px'>{Image}aaaa</b></div></div>",
        "b 0,0 162x16 | img 0,0 120x60 | aaaa 130,0")]
    [InlineData($"<div style='display:flex'><b style='padding-left:130px'>{Image}aaaa</b></div>", "b 0,0 162x16 | img 0,0 120x60 | aaaa 130,0")]
    [InlineData("<b style='display:inline-block'><img src='400x200' style='position:absolute;left:0;top:0'/>aaaa</b>",
        "b 0,0 32x16 | img 0,0 400x200 | aaaa 0,0")]
    public void The_Text_Beside_It_Is_At_The_Top_Of_Its_Line(string page, string shows) => AssertShows(page, shows);

    /// <summary>So it is beside several, however tall each is, and wherever in the text they are.</summary>
    [Theory(Timeout = 600000)]
    [InlineData($"<b style='display:block'>{Image}<img src='16x16' style='position:absolute;left:130px;top:0'/>aaaa</b>",
        "b 0,0 500x16 | img 0,0 120x60 | img 130,0 16x16 | aaaa 0,0")]
    [InlineData($"<b style='display:block'><img src='16x16' style='position:absolute;left:130px;top:0'/>aaaa{Image}</b>",
        "b 0,0 500x16 | img 130,0 16x16 | aaaa 0,0 | img 0,0 120x60")]
    [InlineData($"<b style='display:inline-block'>aa {Image}bb <img src='200x400' style='position:fixed;right:0;top:0'/>cc</b>",
        "b 0,0 64x16 | aa 0,0 | img 0,0 120x60 | bb 24,0 | img 824,0 200x400 | cc 48,0")]
    public void So_Is_The_Text_Beside_Several(string page, string shows) => AssertShows(page, shows);

    /// <summary>
    /// A percentage of the image's height is one of a box as tall as its text. The box was as tall as the image had made its
    /// line, and an image with <c>height: 100%</c> then as tall as that.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height:100%", "0,0 32x16")]
    [InlineData("height:50%", "0,0 16x8")]
    [InlineData("height:calc(100% - 4px)", "0,0 24x12")]
    [InlineData("max-height:100%", "0,0 32x16")]
    [InlineData("max-height:200%", "0,0 64x32")]
    [InlineData("min-height:100%;height:5px", "0,0 32x16")]
    [InlineData("width:20px;top:50%", "0,8 20x10")]
    [InlineData("width:20px;top:auto;bottom:0", "0,6 20x10")]
    public void A_Percentage_Is_One_Of_The_Height_Of_The_Text(string style, string image)
    {
        string content = $"<img src='400x200' style='position:absolute;left:0;top:0;{style}'/>aaaa";

        AssertShows($"<b style='display:block;position:relative'>{content}</b>", $"b 0,0 500x16 | img {image} | aaaa 0,0");
        AssertShows($"<b style='display:inline-block;position:relative'>{content}</b>", $"b 0,0 32x16 | img {image} | aaaa 0,0");
        AssertShows($"<b style='float:left;position:relative'>{content}</b>", $"b 0,0 32x16 | img {image} | aaaa 0,0");
        AssertShows($"<a style='position:relative'>{content}</a>", $"a 0,0 32x16 | img {image} | aaaa 0,0");
    }

    /// <summary>
    /// A link with a <c>position</c> of its own is what the icon in it is placed in, inside its border (CSS 2.1 §10.1), and is
    /// as large as its text. The border counted as a part of what the icon is placed in.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("xx <a style='position:relative'><img src='16x16' style='position:absolute;left:0;top:0'/>aaaa</a> yy",
        "xx 0,0 | a 24,0 32x16 | img 24,0 16x16 | aaaa 24,0 | yy 64,0")]
    [InlineData("xx <a style='position:relative'>aaaa<img src='400x200' style='position:absolute;left:0;top:0'/></a> yy",
        "xx 0,0 | a 24,0 32x16 | aaaa 24,0 | img 24,0 400x200 | yy 64,0")]
    [InlineData("xx <a style='position:relative;padding-left:20px'><img src='24x24' style='position:absolute;left:0;top:0'/>aaaa</a> yy",
        "xx 0,0 | a 24,0 52x16 | img 24,0 24x24 | aaaa 44,0 | yy 84,0")]
    [InlineData("xx <a style='position:relative;padding-right:20px'>aaaa<img src='24x24' style='position:absolute;right:0;bottom:0'/></a> yy",
        "xx 0,0 | a 24,0 52x16 | aaaa 24,0 | img 52,-8 24x24 | yy 84,0")]
    [InlineData("xx <a style='position:relative'><img src='50x50' style='position:absolute;left:0;top:0'/></a> yy",
        "xx 0,0 | a 24,0 0x16 | img 24,0 50x50 | yy 24,0")]
    [InlineData($"xx <a style='position:relative;border:3px solid'>{Icon}aaaa</a> yy", "xx 0,0 | a 24,-3 38x22 | img 27,0 16x16 | aaaa 27,0 | yy 70,0")]
    [InlineData("xx <a style='position:relative;border:3px solid'><img src='12x12' style='position:absolute;right:0;bottom:0'/>aaaa</a> yy",
        "xx 0,0 | a 24,-3 38x22 | img 47,4 12x12 | aaaa 27,0 | yy 70,0")]
    [InlineData($"<a style='position:relative;border:3px solid;padding-left:20px'>{Icon}</a>", "a 0,-3 26x22 | img 3,0 16x16")]
    [InlineData("<a style='position:relative;display:inline-block;padding:5px 10px 5px 30px'>"
        + "<img src='16x16' style='position:absolute;left:8px;top:50%;margin-top:-8px'/>aaaa</a>", "a 0,0 72x26 | img 8,5 16x16 | aaaa 30,5")]
    public void A_Link_Is_As_Large_As_Its_Text_Around_An_Icon(string page, string shows) => AssertShows(page, shows);

    /// <summary>
    /// A link with no text in it is as tall as its font for the icon, too, and taller around a taller image in the flow. It was
    /// as tall as what it holds, and an icon at its top beside an image 8px tall was 5px too low.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<span style='position:relative'><img src='8x8'/><img src='16x16' style='position:absolute;left:0;top:0'/></span>aaaa",
        "img 0,4.8 8x8 | img 0,0 16x16 | aaaa 8,0")]
    [InlineData("<span style='position:relative;padding:3px 0'><img src='8x8'/><img src='30x30' style='position:absolute;left:0;top:0;height:100%'/></span>aaaa",
        "img 0,4.8 8x8 | img 0,-3 22x22 | aaaa 8,0")]
    [InlineData("<span style='position:relative'><img src='40x40'/><img src='16x16' style='position:absolute;right:-4px;bottom:0'/></span>aaaa",
        "img 0,0 40x40 | img 28,27.2 16x16 | aaaa 40,27.2")]
    [InlineData("<span style='position:relative'><b style='display:inline-block'><img src='16x16' style='position:absolute;left:0;top:0'/></b></span>aaaa",
        "b 0,12.8 0x0 | img 0,0 16x16 | aaaa 0,0")]
    [InlineData($"<b style='display:block;height:40px'><span style='position:relative;padding-left:20px'>{Icon}<br></span></b>aaaa",
        "b 0,0 500x40 | img 0,0 16x16 | aaaa 0,40")]
    public void A_Link_Without_Text_Is_As_Tall_As_Its_Font_For_An_Icon(string page, string shows) => AssertShows(page, shows);

    /// <summary>
    /// A link that holds nothing but an icon is where the line has it: in the middle of a centred one, and at the end of a
    /// right-aligned or right-to-left one. It was at the start of the line, and the icon with it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("text-align:center", 250)]
    [InlineData("text-align:right", 500)]
    [InlineData("direction:rtl", 500)]
    [InlineData("", 0)]
    public void A_Link_With_Only_An_Icon_Is_Where_The_Line_Has_It(string style, int left)
    {
        AssertShows($"<b style='display:block;{style}'><a style='position:relative'>{Icon}</a></b>", $"b 0,0 500x0 | a {left},0 0x0 | img {left},0 16x16");
        AssertShows($"<b style='display:block;{style}'><a style='position:relative'><span> {Icon} </span></a></b>", $"b 0,0 500x0 | a {left},0 0x0 | img {left},0 16x16");
    }

    /// <summary>
    /// With padding, a border or a margin at its left or right, a link makes a line, whatever it holds (CSS 2.1 §9.4.2), as
    /// tall as another, and the icon is placed in its padding. The line was 0px tall, and the icon past the padding. What the
    /// link has above and below makes no line, and its margins there have no effect.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<a style='position:relative;padding-left:20px'>*</a>", "b 0,0 500x16 | a 0,0 20x16 | img 0,0 16x16")]
    [InlineData("<a style='position:relative;margin-right:20px'>*</a>", "b 0,0 500x16 | a 0,0 0x16 | img 0,0 16x16")]
    [InlineData("<a style='position:relative;padding-left:20px;vertical-align:8px'>*</a>", "b 0,0 500x24 | a 0,0 20x16 | img 0,0 16x16")]
    [InlineData("<a style='position:relative;padding-left:20px;vertical-align:top'>*</a>", "b 0,0 500x16 | a 0,0 20x16 | img 0,0 16x16")]
    [InlineData("<a style='position:relative;padding-left:20px;vertical-align:top'>*</a>aaaa", "b 0,0 500x16 | a 0,0 20x16 | img 0,0 16x16 | aaaa 20,0")]
    [InlineData("<a style='position:relative;padding-left:20px;vertical-align:bottom'>*</a><b style='display:inline-block;width:10px;height:36.8px'></b>",
        "b 0,0 500x40 | a 0,24 20x16 | img 0,24 16x16 | b 20,0 10x36.8")]
    [InlineData("<span style='padding-left:20px'><a style='position:relative'>*</a></span>", "b 0,0 500x16 | a 20,0 0x16 | img 20,0 16x16")]
    [InlineData("<a style='position:relative;padding-left:20px'>*</a><br style='height:.95em'/>aaaa", "b 0,0 500x32 | a 0,0 20x16 | img 0,0 16x16 | aaaa 0,16")]
    [InlineData("<a style='position:relative;padding-top:20px'>*</a>", "b 0,0 500x0 | a 0,0 0x0 | img 0,0 16x16")]
    [InlineData("<a style='position:relative;margin-top:6px;margin-bottom:6px'>*</a>", "b 0,0 500x0 | a 0,0 0x0 | img 0,0 16x16")]
    [InlineData("<a style='padding-left:20px'></a>", "b 0,0 500x16 | a 0,0 20x16")]
    [InlineData("<b style='display:block;line-height:0'><span style='padding-left:20px'></span></b>", "b 0,0 500x0 | b 0,0 500x0")]
    public void Padding_Makes_A_Line_Of_A_Link_With_Only_An_Icon(string content, string shows)
    {
        int height = int.Parse(shows["b 0,0 500x".Length..].Split(' ')[0], CultureInfo.InvariantCulture);

        AssertShows($"<b style='display:block'>{content.Replace("*", Icon)}</b>cc", $"{shows} | cc 0,{height}");
    }

    /// <summary>
    /// The boxes around such a link take the line for one: it is centred, and an inline-block, which still ends at its bottom
    /// margin, and a table cell are aligned by it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<b style='display:block;text-align:center'>*</b>", "b 0,0 500x16 | a 240,0 20x16 | img 240,0 16x16")]
    [InlineData("<b style='display:inline-block'>*</b>aaaa", "b 0,0 20x16 | a 0,0 20x16 | img 0,0 16x16 | aaaa 20,0")]
    [InlineData("<b style='display:block'><b style='display:inline-block;height:30px;margin-bottom:10px'>*</b></b>",
        "b 0,0 500x40 | b 0,0 20x30 | a 0,0 20x16 | img 0,0 16x16")]
    [InlineData("<div style='display:table'><div style='display:table-row'><b style='display:table-cell;vertical-align:middle'>*</b>"
        + "<b style='display:table-cell;height:36px'></b></div></div>", "b 0,0 20x36 | a 0,10 20x16 | img 0,10 16x16 | b 20,0 0x36")]
    [InlineData("<div style='display:table'><div style='display:table-row'><b style='display:table-cell;vertical-align:middle'><a style='padding-left:20px'></a></b>"
        + "<b style='display:table-cell;height:36px'></b></div></div>", "b 0,0 20x36 | a 0,10 20x16 | b 20,0 0x36")]
    public void The_Line_Of_Such_A_Link_Counts_As_Any(string page, string shows) =>
        AssertShows(page.Replace("*", $"<a style='position:relative;padding-left:20px'>{Icon}</a>"), shows);

    /// <summary>
    /// The host breaks a link around an image with <c>display: block</c> into an empty piece with its padding, the image in a
    /// block, and a piece with its text, also when the image is positioned. The empty piece is no line then, as it is before a
    /// block in the flow, and the image is placed in the link from there. It was at the top left of the page.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(Icon, 16, 0)]
    [InlineData("<img src='16x10' style='position:absolute;left:0;top:50%'/>", 16, 8)]
    [InlineData("<img src='16x10' style='position:absolute;left:0;bottom:0'/>", 16, 6)]
    [InlineData($"<div style='height:10px'>{Icon}</div>", 42, 0)]
    [InlineData("<div style='height:10px'><img src='16x10' style='position:absolute;left:0;bottom:0'/></div>", 42, 6)]
    public void A_Link_Broken_Around_An_Icon_Is_One_Line(string content, int height, int top)
    {
        const string Link = "<a style='position:relative;padding-left:20px;border:3px solid'></a>";
        var url = new Uri("file:///positioned-image-container.html");
        var page = new LayoutTestPage("500px");
        LayoutTestPage.Styled(page.Block, "height:7px");
        var block = LayoutTestPage.Styled(page.Block, "margin-left:9px");

        // The link itself is on no line, only its pieces are.
        var link = MarkupBoxes.Add(block, Link);
        block.Boxes.Clear();
        var first = MarkupBoxes.Add(CssBoxHelper.CreateBlock(block, url), Link);
        link.AddSplitFragment(first);

        var around = new CssBox(block, first.HtmlTag, url) { Display = CssConstants.Block, IsBlockifiedInlineSplit = true };
        var inner = CssBoxHelper.CreateBlock(around, url);
        inner.SplitPositionedAncestor = link;
        MarkupBoxes.Add(inner, content);
        MarkupBoxes.Add(CssBoxHelper.CreateBlock(block, url), "<a>aaaa</a>");
        page.Layout();

        Assert.Equal((height, 7 + height - 16), (block.Size.Height, MarkupBoxes.WordsIn(block).Last().Top));
        Assert.Equal(new PointF(9 + 3, 7 + top), MarkupBoxes.Find(block, "img").Location);
    }

    /// <summary>
    /// A link moves along the line that it opens on, and no other: this one opens at the end of the first line, which its
    /// <c>&lt;br&gt;</c> ends, and an empty box in it is alone on the second.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Link_Moves_With_The_Line_It_Opens_On()
    {
        var page = Lay("<b style='display:inline-block;text-align:right'>aaaaaaaa<a><br><span></span></a></b>");

        Assert.Equal((64, 64), (MarkupBoxes.Find(page.Block, "b").ActualRight, MarkupBoxes.Find(page.Block, "a").Location.X));
    }

    /// <summary>
    /// An icon in a block in an inline-block in the link is placed in the link, too, where that is once its line is aligned,
    /// unless the block has a <c>position</c> itself. It went along with the inline-block, which the line moves down to its
    /// baseline.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<a style='position:relative'><b style='display:inline-block'><div><img src='8x8' style='position:absolute;left:0;top:0'/></div></b>aa</a>",
        "a 0,0 16x16 | b 0,12.8 0x0 | img 0,0 8x8 | aa 0,0")]
    [InlineData("<a style='position:relative'><b style='display:inline-block'><img src='8x8' style='position:absolute;left:0;top:0'/><div></div></b>aa</a>"
        + "<b style='display:inline-block;width:10px;height:20px;vertical-align:10px'></b>",
        "a 0,17.2 16x16 | b 0,30 0x0 | img 0,17.2 8x8 | aa 0,17.2 | b 16,0 10x20")]
    [InlineData("<a style='position:relative'><b style='display:inline-block'><div><img src='8x8' style='position:absolute;right:0;bottom:0'/>cc</div></b>aa</a>",
        "a 0,0 32x16 | b 0,0 16x16 | img 24,8 8x8 | cc 0,0 | aa 16,0")]
    [InlineData("<a style='position:sticky'><b style='display:inline-block'><div><img src='8x8' style='position:absolute;right:0;bottom:0'/>cc</div></b>aa</a>",
        "a 0,0 32x16 | b 0,0 16x16 | img 24,8 8x8 | cc 0,0 | aa 16,0")]
    [InlineData("<a style='position:relative'><b style='display:inline-block'><div style='position:relative'><img src='8x8' style='position:absolute;left:0;top:0'/></div></b>aa</a>",
        "a 0,0 16x16 | b 0,12.8 0x0 | img 0,12.8 8x8 | aa 0,0")]
    public void So_Is_An_Icon_In_A_Block_In_The_Link(string page, string shows) => AssertShows(page, shows);

    /// <summary>
    /// A raised box that holds nothing else, alone on its line, has the image where it is raised to. The image was at the top
    /// of the line.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("vertical-align:10px", 10)]
    [InlineData("vertical-align:-4px", 24)]
    [InlineData("", 20)]
    public void It_Is_Raised_With_The_Box_It_Is_In(string style, int top) => AssertShows(
        $"<div style='height:20px'></div><div><span style='position:relative;{style}'><img src='16x16' style='position:absolute;left:0;top:0'/></span></div>",
        $"img 0,{top} 16x16");

    /// <summary>
    /// An inline-block that holds nothing else stands on the baseline with its bottom, as an empty one does. Where the line
    /// moves the inline-block for that, or with other text in it, an image in it goes along if it is placed in a box on the
    /// line, and stays if it is placed in one further out. It went along with the inline-block all the same.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<b style='display:inline-block;position:relative;width:10px;height:10px'><img src='8x8' style='position:absolute;left:0;top:0'/></b>aaaa",
        "b 0,2.8 10x10 | img 0,2.8 8x8 | aaaa 10,0")]
    [InlineData($"<b style='display:inline-block;width:10px;height:10px'>{Image}</b>aaaa", "b 0,2.8 10x10 | img 0,0 120x60 | aaaa 10,0")]
    [InlineData($"<b style='display:inline-block;width:10px;height:10px'>{Image}<div></div></b>aaaa", "b 0,2.8 10x10 | img 0,0 120x60 | aaaa 10,0")]
    [InlineData($"<b style='display:inline-block'>{Image}<div>aa</div></b><b style='display:inline-block;width:10px;height:20px;vertical-align:10px'></b>",
        "b 0,17.2 16x16 | img 0,0 120x60 | aa 0,17.2 | b 16,0 10x20")]
    [InlineData("<span style='position:relative'><b style='display:inline-block'><img src='8x8' style='position:absolute;left:0;top:0'/><div>aa</div></b></span>"
        + "<b style='display:inline-block;width:10px;height:20px;vertical-align:10px'></b>",
        "b 0,17.2 16x16 | img 0,17.2 8x8 | aa 0,17.2 | b 16,0 10x20")]
    public void An_Inline_Block_With_Nothing_Else_In_It_Is_Aligned_As_An_Empty_One(string page, string shows) => AssertShows(page, shows);

    /// <summary>
    /// A <c>&lt;br&gt;</c> makes a line, with no word on it, and an inline-block that holds nothing else stands on the baseline
    /// with the last of those, with the image and without it. It stood there with its bottom, as it does where the
    /// <c>&lt;br&gt;</c> is in a float, or in a block that is a scroll container.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("<br>", 10, 0, 0)]
    [InlineData("<br><br>", 10, 0, 16)]
    [InlineData("<span><br></span><span></span>", 10, 0, 0)]
    [InlineData("<div><br></div>", 10, 0, 0)]
    [InlineData("<div><br></div><div></div>", 10, 0, 0)]
    [InlineData("<div style='padding:4px;border:1px solid'><br><br></div>", 10, 0, 21)]
    [InlineData("<div style='height:20px'></div><br>", 10, 0, 20)]
    [InlineData("<div style='float:left'><br></div>", 10, 2.8, 0)]
    [InlineData("<div style='overflow:hidden;height:16px'><br></div>", 16, 0, 3.2)]
    public void A_Br_Makes_The_Line_It_Is_Aligned_By(string content, int height, double top, double textTop)
    {
        string box = FormattableString.Invariant($"b 0,{top} 10x{height}"), text = FormattableString.Invariant($"aaaa 10,{textTop}");

        AssertShows($"<b style='display:inline-block;width:10px;height:{height}px'>{Image}{content}</b>aaaa", $"{box} | img 0,0 120x60 | {text}");
        AssertShows($"<b style='display:inline-block;width:10px;height:{height}px'>{content}</b>aaaa", $"{box} | {text}");
    }

    private static void AssertShows(string markup, string expected)
    {
        var page = Lay(markup);
        Assert.Equal(expected, Shown(page.Block));

        page.Layout();
        Assert.Equal("again: " + expected, "again: " + Shown(page.Block));
    }

    private static LayoutTestPage Lay(string markup)
    {
        var page = new LayoutTestPage("500px");
        MarkupBoxes.Add(page.Block, $"<div>{markup}</div>");
        FlexGridItemBlockification.Generate(page.Root);
        page.Layout();
        return page;
    }

    /// <summary>The words, images, links and <c>b</c> boxes in <paramref name="box"/>, and where they are.</summary>
    private static string Shown(CssBox box)
    {
        var shown = new List<string>();
        Add(box);
        return string.Join(" | ", shown);

        void Add(CssBox shows)
        {
            if (shows.HtmlTag is { Name: "img" or "a" or "b" } tag)
            {
                var place = shows.Bounds is { Width: 0, Height: 0 } && shows.Rectangles.Count > 0
                    ? shows.Rectangles.Values.Aggregate(RectangleF.Union)
                    : shows.Bounds;
                shown.Add(string.Create(CultureInfo.InvariantCulture, $"{tag.Name} {Number(place.X)},{Number(place.Y)} {Number(place.Width)}x{Number(place.Height)}"));
            }

            foreach (var word in shows.Words)
            {
                if (!word.IsImage && !word.IsSpaces && !word.IsLineBreak)
                    shown.Add($"{word.Text} {Number(word.Left)},{Number(word.Top)}");
            }

            shows.Boxes.ForEach(Add);
        }
    }

    private static string Number(double value) => LayoutTestPage.Rounded(value);
}
