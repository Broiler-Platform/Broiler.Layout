using System;
using System.Linq;
using System.Text.RegularExpressions;
using Broiler.CSS;
using Broiler.Layout.Engine;
using Xunit;

namespace Broiler.Layout.Tests;

/// <summary>
/// A badge in a card in a link is placed by the link, also where an older host broke that around the card, and took its box out of the
/// tree (<see cref="BrokenInlineBoxes"/>). The badge was not laid out, or the whole page was not.
/// </summary>
/// <remarks>
/// <para>
/// Each test has the markup, and the lines and blocks that Broiler.HTML 0.1.0-preview.36 makes of it, in its order, with <c>|</c>
/// between them. A number is a box so wide on a line, 20px tall. <c>D</c> is a card with the badge in it, 40px tall, and <c>E</c> one
/// without, 15px tall. <c>a</c> is a piece of the link, and <c>span</c> one of an element in that, with what they hold in brackets.
/// </para>
/// <para>
/// The badge is 10px wide and tall, at <c>left: 4px; top: 3px</c>. It is where Chromium 159 has it for the markup, in a block 400px
/// wide, whose content starts 30px along and 7px down the page, with <c>font-size: 0; line-height: 0</c>.
/// </para>
/// </remarks>
public sealed class BrokenInlineBoxesTests
{
    private static readonly Uri BaseUrl = new("file:///broken-inline-boxes.html");

    /// <summary>
    /// The badge goes by the start of the link, at the end of what is before that on the line, also if it is in the second card. The host
    /// leaves no piece of the link where all that is in it is in another inline element. The badge goes by the card then.
    /// </summary>
    [Theory]
    [InlineData("<a>D</a>70", "a | 70 | D", "34,10")]
    [InlineData("40<a>D</a>70", "40 a | 70 | D", "74,30")]
    [InlineData("<a>DE</a>70", "a | D | a | 70 | E", "34,10")]
    [InlineData("40<a>ED</a>70", "40 a | E | a | 70 | D", "74,30")]
    [InlineData("<a><span>D60</span></a>70", "span | D | span(60) 70", "34,10")]
    public void A_Badge_Is_Placed_By_The_Link_Around_Its_Card(string markup, string boxes, string place)
    {
        var page = Page(out var block);
        var badge = Add(block, boxes);

        for (int layout = 1; layout <= 3; layout++)
        {
            page.Layout();
            Assert.Equal($"{markup}: {place},10,10", $"{markup}: {LayoutTestPage.Boxes(badge)}");
        }
    }

    /// <summary>What is in the link after the card is laid out after the badge, and does not say where the link starts.</summary>
    [Fact]
    public void A_Badge_Is_Not_Placed_By_What_Comes_After_Its_Card()
    {
        // 40<a>D60</a>
        var page = Page(out var block);
        var badge = Add(block, "40 a | D | a(60)");
        page.Layout();

        Assert.Equal("74,30,10,10", LayoutTestPage.Boxes(badge));
    }

    /// <summary>
    /// The padding of the badge can be a percentage. That is of the width of the link, which is 0 with nothing but the card in it. Reading it
    /// threw an exception, also after layout, where the host reads it for what it paints.
    /// </summary>
    [Fact]
    public void The_Padding_Of_A_Badge_Can_Be_A_Percentage()
    {
        // <a>D</a>70
        var page = Page(out var block);
        var badge = Add(block, "a | 70 | D");
        LayoutTestPage.Style(badge, "padding:5%");
        page.Layout();

        Assert.Equal(("34,10,10,10", 0), (LayoutTestPage.Boxes(badge), badge.ActualPaddingTop));
    }

    /// <summary>
    /// A box around the link takes the badge along when it is moved: here to the middle of a flex container, 400px wide and 100px tall.
    /// </summary>
    [Fact]
    public void A_Badge_Moves_With_The_Box_Around_The_Link()
    {
        // <div><a>D</a>70</div>
        var page = Page(out var block);
        LayoutTestPage.Style(block, "display:flex;height:100px;align-items:center;justify-content:center");
        var badge = Add(LayoutTestPage.Styled(block, "font-size:0;line-height:0"), "a | 70 | D");
        page.Layout();

        Assert.Equal("199,30,10,10", LayoutTestPage.Boxes(badge));
    }

    /// <summary>A control: the root of the page has no parent either, and gets none, if a block in it refers to it as to such a link.</summary>
    [Fact]
    public void Control_The_Root_Gets_No_Parent()
    {
        var page = Page(out var block);
        page.Root.Position = CssConstants.Relative;
        block.SplitPositionedAncestor = page.Root;
        page.Layout();

        Assert.Null(page.Root.ParentBox);
    }

    private static LayoutTestPage Page(out CssBox block)
    {
        var page = new LayoutTestPage("400px", scalesFont: true);
        block = page.Block;
        LayoutTestPage.Style(block, "padding:7px 0 0 30px;font-size:0;line-height:0");
        return page;
    }

    /// <summary>Adds the lines and blocks in <paramref name="boxes"/> to <paramref name="block"/>, and returns the badge.</summary>
    private static CssBox Add(CssBox block, string boxes)
    {
        var link = new HtmlTag("a", false, null);
        CssBox? broken = null, badge = null;

        foreach (string child in boxes.Split(" | "))
        {
            if (child is not ("D" or "E"))
            {
                var line = CssBoxHelper.CreateBlock(block, BaseUrl);

                foreach (Match box in Regex.Matches(child, @"(a|span)?\(?(\d+)?\)?"))
                {
                    if (box.Length > 0)
                        AddToLine(line, box.Groups[1].Value, box.Groups[2].Value);
                }

                continue;
            }

            // The link's box is in the tree no more. It has the piece after the card as a fragment, and that is broken again if there is
            // another card in it.
            var element = new CssBox(null, link, BaseUrl) { Display = CssConstants.Inline, Position = CssConstants.Relative };
            broken?.AddSplitFragment(element);
            broken = element;

            var card = LayoutTestPage.Styled(block, child == "D" ? "height:40px" : "height:15px");
            card.SplitPositionedAncestor = element;

            if (child == "D")
                badge = LayoutTestPage.Styled(card, "position:absolute;left:4px;top:3px;width:10px;height:10px");
        }

        return badge!;

        void AddToLine(CssBox line, string piece, string width)
        {
            var parent = line;

            if (piece.Length > 0)
            {
                parent = CssBoxHelper.CreateBox(line, BaseUrl, piece == "a" ? link : new HtmlTag(piece, false, null));
                parent.Display = CssConstants.Inline;

                if (piece == "a")
                {
                    parent.Position = CssConstants.Relative;

                    // The host does not register an empty piece.
                    if (width.Length > 0)
                        broken?.AddSplitFragment(parent);
                }
            }

            if (width.Length > 0)
                LayoutTestPage.Styled(parent, $"display:inline-block;width:{width}px;height:20px");
        }
    }
}
