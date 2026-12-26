using System;
using System.Drawing;
using Broiler.CSS;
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
/// Words are 8px wide and 16px tall.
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

    private static (CssBox Root, CssBox Item) Item(string listStyleType)
    {
        var root = new CssBox(null, new HtmlTag("html", false, null), BaseUrl)
        {
            Display = CssConstants.Block,
            Location = new PointF(0, 0),
            Size = new SizeF(1024, 768),
            LayoutEnvironment = FixedFontLayoutEnvironment.FixedTextWidth(),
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
        };
        return (root, item);
    }

    private static void Text(CssBox parent, string text)
    {
        var box = new CssBox(parent, null, BaseUrl) { Display = "inline", Text = text.AsMemory() };
        box.ParseToWords();
    }

    // Minimal ILayoutEnvironment: every word 8px wide and 16px tall, a space 4px, a 1024×768 viewport.
}
