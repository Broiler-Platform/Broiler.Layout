using System;
using System.Drawing;
using System.Linq;
using Broiler.CSS;
using Broiler.Dom;
using Broiler.Graphics.Text;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A list item's marker: the counter style's symbol, standing on the item's first line box, its
/// baseline on that line's, wherever the line is — in a heading the item starts with, too — as
/// browsers draw it.
/// </summary>
/// <remarks>
/// The marker stood at the top of the item, so beside the larger text of a heading the item
/// started with the bullet sat level with the heading's cap height: reCAPTCHA's demo index lists
/// its sections as <c>&lt;li&gt;&lt;h2&gt;</c>. Circle was drawn as a letter "o" and square as a spade.
/// Characters are 8px wide and 16px tall.
/// </remarks>
[StandardsMode]
public sealed class ListMarkerTests
{
    private static readonly Uri BaseUrl = new("file:///list.html");

    /// <summary>
    /// An item that starts with a heading whose text is 8px down puts its marker 8px down with it.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void The_Marker_Stands_On_The_First_Line_Of_A_Heading_The_Item_Starts_With()
    {
        var (root, item) = Item("disc");
        var heading = new CssBox(item, new HtmlTag("h2", false, null), BaseUrl)
        {
            Display = CssConstants.Block,
            PaddingTop = "8px",
        };
        Text(heading, "Heading");

        root.PerformLayout(root.LayoutEnvironment);

        var marker = item.ListItemMarkerBox!;
        Assert.Equal(heading.Boxes[0].Words[0].Top, marker.Words[0].Top, 1);
        Assert.Equal(item.Location.Y + 8, marker.Words[0].Top, 1);
    }

    /// <summary>
    /// An empty line at the start of an item, which a <c>&lt;br&gt;</c> makes, is its first line. The marker stood beside the
    /// text further down.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("li")]
    [InlineData("div")]
    public void The_Marker_Stands_On_An_Empty_First_Line(string around)
    {
        var (root, item) = Item("disc");
        var block = around == "li" ? item : new CssBox(item, new HtmlTag(around, false, null), BaseUrl) { Display = CssConstants.Block };

        for (int i = 0; i < 2; i++)
            new CssBox(block, new HtmlTag("br", true, null), BaseUrl) { Display = CssConstants.Block, LineHeight = "20px" };

        Text(CssBoxHelper.CreateBlock(block, BaseUrl), "Item");

        root.PerformLayout(root.LayoutEnvironment);

        var words = block.Boxes[2].Boxes[0].Words;
        Assert.Equal((40, 2), (words[0].Top - item.Location.Y, item.ListItemMarkerBox!.Words[0].Top - item.Location.Y));
    }

    /// <summary>An item with nothing on a line keeps its marker at its top.</summary>
    [Fact(Timeout = 600000)]
    public void An_Item_Without_A_Line_Keeps_Its_Marker_At_Its_Top()
    {
        var (root, item) = Item("disc");
        new CssBox(item, new HtmlTag("div", false, null), BaseUrl) { Display = CssConstants.Block, Height = "30px" };

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(item.Location.Y, item.ListItemMarkerBox!.Words[0].Top, 1);
    }

    [Theory(Timeout = 600000)]
    [InlineData("disc", "•")]
    [InlineData("circle", "◦")]
    [InlineData("square", "▪")]
    public void The_Marker_Is_The_Counter_Styles_Symbol(string style, string symbol)
    {
        var (root, item) = Item(style);
        Text(item, "Item");

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(symbol, item.ListItemMarkerBox!.Words[0].Text);
    }

    /// <summary>A string is the marker as it stands, and what ends it is all the space before the item.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("\"x \"", "x ")]
    [InlineData("'a\"b'", "a\"b")]
    [InlineData("\"\\2192  \"", "\u2192 ")]
    [InlineData("\"-\\\"-\"", "-\"-")]
    [InlineData("\"\\D800\"", "\uFFFD")]
    public void A_String_Is_The_Marker(string style, string text)
    {
        var (root, item) = Item(style);
        Text(item, "Item");

        root.PerformLayout(root.LayoutEnvironment);

        var word = Assert.Single(item.ListItemMarkerBox!.Words);
        Assert.Equal(text, word.Text);
        Assert.Equal(item.Location.X, word.Right, 1);
    }

    [Theory(Timeout = 600000)]
    [InlineData("outside")]
    [InlineData("inside")]
    public void An_Empty_String_Is_No_Marker(string position)
    {
        var (root, item) = Item("\"\"", position);
        Text(item, "Item");

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Null(item.ListItemMarkerBox);
        Assert.Equal(item.Location.X, Assert.Single(item.Boxes).Words[0].Left, 1);
    }

    /// <summary>A host that knows no more than the number of a style gets a full stop and a space after it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("decimal", 1, "1. ")]
    [InlineData("decimal-leading-zero", 1, "01. ")]
    [InlineData("decimal-leading-zero", 10, "10. ")]
    [InlineData("decimal-leading-zero", -1, "-1. ")]
    [InlineData("lower-roman", 4, "lower-roman4. ")]
    public void A_Number_Has_A_Full_Stop_And_A_Space(string style, int number, string text)
    {
        var (root, item) = Item(style);
        root.LayoutEnvironment = new NumbersOnly();
        item.ListValue = number;
        Text(item, "Item");

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(text, Assert.Single(item.ListItemMarkerBox!.Words).Text);
    }

    /// <summary>
    /// A host that knows the <c>@counter-style</c> rules of the page has the whole say, and is told which document the item is in.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("outside")]
    [InlineData("inside")]
    public void The_Host_Can_Give_The_Whole_Marker(string position)
    {
        var document = new DomDocument();
        var environment = new WholeMarkers();
        var (root, item) = Item("own", position);
        root.LayoutEnvironment = environment;
        item.ParentBox!.SourceElement = document.CreateElement("ul");
        Text(item, "Item");

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal("(1/own) ", string.Concat((item.ListItemMarkerBox ?? item.Boxes[0]).Words.Select(word => word.Text)));
        Assert.Same(document, environment.Document);
    }

    /// <summary>The <c>value</c> of an item is its number, and those after it count on from there (HTML §4.4.8).</summary>
    [Theory(Timeout = 600000)]
    [InlineData(false, null, "1. 7. 8. ")]
    [InlineData(false, 3, "3. 7. 8. ")]
    [InlineData(true, null, "3. 7. 6. ")]
    public void An_Item_Can_Have_A_Number_Of_Its_Own(bool reversed, int? start, string markers)
    {
        var (root, first) = Item("decimal");
        var list = first.ParentBox!;
        (list.ListReversed, list.ListStart) = (reversed, start);
        CssBox[] items = [first, .. Enumerable.Range(0, 2).Select(_ => new CssBox(list, new HtmlTag("li", false, null), BaseUrl) { Display = CssConstants.ListItem, ListStyleType = "decimal" })];
        items[1].ListValue = 7;
        foreach (var item in items)
            Text(item, "Item");

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(markers, string.Concat(items.Select(item => item.ListItemMarkerBox!.Words[0].Text)));
    }

    /// <summary>A marker inside is the first text on the first line, and the item's own comes after it.</summary>
    [Fact(Timeout = 600000)]
    public void A_Marker_Inside_Is_On_The_First_Line()
    {
        var (root, item) = Item("decimal", "inside");
        Text(item, "Item");

        for (int i = 0; i < 2; i++)
        {
            root.PerformLayout(root.LayoutEnvironment);

            Assert.Null(item.ListItemMarkerBox);
            Assert.Equal(2, item.Boxes.Count);
            Assert.Equal("1. ", string.Concat(item.Boxes[0].Words.Select(word => word.Text)));
            Assert.Equal(item.Location.X, item.Boxes[0].Words[0].Left, 1);
            Assert.Equal(item.Location.X + (3 * 8), item.Boxes[1].Words[0].Left, 1);
            Assert.Equal(item.Boxes[0].Words[0].Top, item.Boxes[1].Words[0].Top, 1);
            Assert.Single(item.LineBoxes);
        }
    }

    /// <summary>The text of the item can be in an anonymous block already, as beside a block after it.</summary>
    [Fact(Timeout = 600000)]
    public void A_Marker_Inside_Is_In_The_Anonymous_Block_That_Is_First()
    {
        var (root, item) = Item("decimal", "inside");
        var line = CssBoxHelper.CreateBlock(item, BaseUrl);
        Text(line, "Item");
        Text(new CssBox(item, new HtmlTag("div", false, null), BaseUrl) { Display = CssConstants.Block }, "Block");

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal([line, item.Boxes[1]], item.Boxes);
        Assert.Equal(line.Boxes[0].Words[0].Top, line.Boxes[1].Words[0].Top, 1);
        Assert.Equal(item.Location.X + (3 * 8), line.Boxes[1].Words[0].Left, 1);
    }

    /// <summary>A marker inside is on a line of its own before a block, as Chromium has it, and in an item that has nothing in it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Marker_Inside_Has_A_Line_Without_Text_Beside_It(bool hasBlock)
    {
        var (root, item) = Item("decimal", "inside");
        item.LineHeight = "20px";
        CssBox? block = null;
        if (hasBlock)
        {
            block = new CssBox(item, new HtmlTag("div", false, null), BaseUrl) { Display = CssConstants.Block, LineHeight = "20px" };
            Text(block, "Block");
        }

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(hasBlock ? 40 : 20, item.ActualBottom - item.Location.Y, 1);
        if (block != null)
            Assert.Equal((item.Location.X, item.Location.Y + 20), (block.Location.X, block.Location.Y));
    }

    /// <summary>
    /// Chromium gives a bullet inside the font size and a bit more than a third of its ascent. In Arial that is 22px at 16px, and 43px at 32px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("disc", 12, 22)]
    [InlineData("circle", 12, 22)]
    [InlineData("square", 24, 43)]
    [InlineData("disc", 48, 84)]
    [InlineData("disc", 15, 27)]
    public void A_Bullet_Inside_Has_Its_Own_Space_After_It(string style, double points, double room)
    {
        var (root, item) = Item(style, "inside");
        root.LayoutEnvironment = new OtherSize(points);
        Text(item, "Item");

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal(item.Location.X + room, item.Boxes[^1].Words[0].Left, 1);
    }

    /// <summary>What an element does to its text does not go for the marker, which browsers give a style of its own.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("outside")]
    [InlineData("inside")]
    public void The_Marker_Keeps_Its_Case(string position)
    {
        var (root, item) = Item("\"x \"", position);
        item.TextTransform = "uppercase";
        Text(item, "Item");

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal("x ", string.Concat((item.ListItemMarkerBox ?? item.Boxes[0]).Words.Select(word => word.Text)));
    }

    /// <summary>
    /// A marker says whose it is, and no other box does. One inside is among the boxes of the page, or in an anonymous block with
    /// the text of the item, and nothing told a host that writes the page down that it is no text of the page.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("outside", false)]
    [InlineData("inside", false)]
    [InlineData("inside", true)]
    public void A_Marker_Says_Whose_It_Is(string position, bool hasBlock)
    {
        var (root, item) = Item("decimal", position);
        var line = hasBlock ? CssBoxHelper.CreateBlock(item, BaseUrl) : item;
        Text(line, "Item");
        if (hasBlock)
            Text(new CssBox(item, new HtmlTag("div", false, null), BaseUrl) { Display = CssConstants.Block }, "Block");

        root.PerformLayout(root.LayoutEnvironment);

        var marker = item.ListItemMarkerBox ?? line.Boxes[0];
        Assert.Equal("1. ", string.Concat(marker.Words.Select(word => word.Text)));
        Assert.Same(item, marker.MarkerOf);
        Assert.All(MarkupBoxes.InDocumentOrder(root).Where(box => box != marker), static box => Assert.Null(box.MarkerOf));
    }

    /// <summary>A string in a style sheet has no character references. One was decoded inside of the item, and not outside.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("outside")]
    [InlineData("inside")]
    public void The_Marker_Is_The_String_In_The_Style_Sheet(string position)
    {
        var (root, item) = Item("\"&lt; \"", position);
        Text(item, "Item");

        root.PerformLayout(root.LayoutEnvironment);

        Assert.Equal("&lt; ", string.Concat((item.ListItemMarkerBox ?? item.Boxes[0]).Words.Select(word => word.Text)));
    }

    private sealed class NumbersOnly() : FixedFontLayoutEnvironment(measurePerCharacter: true)
    {
        public override string FormatListMarker(int number, string style) => style + number;
    }

    private sealed class WholeMarkers() : FixedFontLayoutEnvironment(measurePerCharacter: true), ILayoutEnvironment
    {
        public DomDocument? Document { get; private set; }

        public string FormatListMarkerText(int number, string style, DomDocument? document)
        {
            Document = document;
            return $"({number}/{style}) ";
        }
    }

    /// <summary>A font of another size, given in points.</summary>
    private sealed class OtherSize(double points) : FixedFontLayoutEnvironment(measurePerCharacter: false), ILayoutEnvironment
    {
        ILayoutFont ILayoutEnvironment.GetFont(string family, double size, LayoutFontStyle style, string? fontFeatures) => new SizedFont(points);

        private sealed class SizedFont(double points) : ILayoutFont
        {
            public double Size => points;
            public double Height => points * 4 / 3;
            public double Ascent => Math.Round(Height * 0.905);
            public double UnderlineOffset => 0;
            public double LeftPadding => 0;
            public string? FontFeatures => null;
        }
    }

    private static (CssBox Root, CssBox Item) Item(string listStyleType, string position = "outside")
    {
        var root = new CssBox(null, new HtmlTag("html", false, null), BaseUrl)
        {
            Display = CssConstants.Block,
            Location = new PointF(0, 0),
            Size = new SizeF(1024, 768),
            LayoutEnvironment = FixedFontLayoutEnvironment.WidthPerCharacter(),
        };
        var list = new CssBox(root, new HtmlTag("ul", false, null), BaseUrl)
        {
            Display = CssConstants.Block,
            PaddingLeft = "40px",
        };
        var item = new CssBox(list, new HtmlTag("li", false, null), BaseUrl)
        {
            Display = CssConstants.ListItem,
            ListStyleType = listStyleType,
            ListStylePosition = position,
        };
        return (root, item);
    }

    private static void Text(CssBox parent, string text)
    {
        var box = new CssBox(parent, null, BaseUrl) { Display = "inline", Text = text.AsMemory() };
        box.ParseToWords();
    }

    // Minimal ILayoutEnvironment: every character 8px wide and 16px tall, a space 4px, a 1024×768 viewport.
}
