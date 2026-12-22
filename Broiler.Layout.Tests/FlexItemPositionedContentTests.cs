using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A flex container moves an item to its place with what it holds, but not an absolutely positioned
/// box in it that is placed against something outside the item (CSS2.1 §10.3.7, §10.6.4).
/// </summary>
/// <remarks>
/// <para>
/// An item is laid out at its container's left edge first, and then moved, and every box in it went
/// along: a menu with <c>left: 0</c> in the second item of a bar, placed against the bar, stood as far
/// from the bar's left as the item. The first item of a left-to-right row is not moved, but every
/// item of a right-to-left one is.
/// </para>
/// <para>
/// The container is 200px wide between 11px and 7px of padding, and the numbers are how far a box is
/// from the left and the top of its content box, measured in Chromium 159.
/// </para>
/// </remarks>
public sealed class FlexItemPositionedContentTests
{
    /// <summary>
    /// In a 60px item, after a 40px one, of a 50px tall container that is positioned, a 10×8px box
    /// with <c>left: 0; top: 0</c> stays in the container's top left corner, and one with
    /// <c>right: 0; bottom: 0</c> in its bottom right one.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "row", 40)]
    [InlineData("ltr", "row-reverse", 100)]
    [InlineData("rtl", "row", 100)]
    [InlineData("rtl", "row-reverse", 40)]
    [InlineData("rtl", "column", 140)]
    public void A_Box_Placed_Against_The_Container_Stays_There(string direction, string flexDirection, double itemLeft)
    {
        var (page, container) = Container(direction, flexDirection);
        container.Height = "50px";
        Item(container, 40);
        var item = Item(container, 60);
        var topLeft = Positioned(item, box => (box.Left, box.Top) = ("0", "0"));
        var bottomRight = Positioned(item, box => (box.Right, box.Bottom) = ("0", "0"));

        page.Layout();

        Assert.Equal(itemLeft, item.Location.X - container.ClientLeft, 1);
        AssertAt(-11, 0, topLeft, container);
        AssertAt(197, 42, bottomRight, container);
    }

    /// <summary>A box placed against the item itself moves with it.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", 40)]
    [InlineData("rtl", 100)]
    public void A_Box_Placed_Against_The_Item_Moves_With_It(string direction, double left)
    {
        var (page, container) = Container(direction, "row");
        Item(container, 40);
        var item = Item(container, 60);
        item.Position = CssConstants.Relative;
        var box = Positioned(item, box => (box.Left, box.Top) = ("0", "0"));

        page.Layout();

        AssertAt(left, 0, box, container);
    }

    /// <summary>
    /// A box with a <c>bottom</c> and no <c>left</c> or <c>right</c> is at the bottom of the container,
    /// which is as tall as its items, and beside the 16px of text before it, wherever the item is. It is
    /// laid out again once the container has its height, and that put it where the item was before the
    /// container moved it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("ltr", "row", 76)]
    [InlineData("ltr", "row-reverse", 76)]
    [InlineData("rtl", "row", 76)]
    [InlineData("rtl", "row-reverse", 76)]
    [InlineData("rtl", "column", 136)]
    public void A_Box_At_Its_Place_In_The_Text_Moves_With_It(string direction, string flexDirection, double left)
    {
        var (page, container) = Container(direction, flexDirection);
        Item(container, 60);
        var item = Item(container, 80);
        (item.Height, item.Direction) = ("30px", "ltr");
        LayoutTestPage.Words(item, "ab");
        var box = Positioned(item, box => (box.Display, box.Bottom) = (CssConstants.Inline, "0"));

        page.Layout();

        AssertAt(left, flexDirection == "column" ? 42 : 22, box, container);
    }

    /// <summary>
    /// A box that aligns itself moves away from its place in the text, and leaves the place where it is.
    /// In an inline-block whose lines have no height, an 8px tall box is 8px above its place with
    /// <c>align-self: end</c>. The place moved with the box, and the next layout moved it 8px more.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("auto", 0)]
    [InlineData("center", -4)]
    [InlineData("end", -8)]
    public void A_Box_That_Aligns_Itself_Moves_Once(string alignSelf, double top)
    {
        var (page, container) = Container("ltr", "row");
        var block = LayoutTestPage.Box(Item(container, 100), box =>
        {
            (box.Display, box.Width, box.Height) = (CssConstants.InlineBlock, "80px", "60px");
            (box.Position, box.LineHeight) = (CssConstants.Relative, "0");
        });
        LayoutTestPage.Words(block, "ab");
        var box = Positioned(block, box => (box.Display, box.AlignSelf) = (CssConstants.Inline, alignSelf));

        page.Layout();

        AssertAt(16, top, box, block);
    }

    private static (LayoutTestPage Page, CssBox Container) Container(string direction, string flexDirection)
    {
        var page = new LayoutTestPage("800px");
        var container = LayoutTestPage.Box(page.Block, box =>
        {
            (box.Display, box.Direction, box.FlexDirection) = ("flex", direction, flexDirection);
            (box.Width, box.PaddingLeft, box.PaddingRight) = ("200px", "11px", "7px");
            box.Position = CssConstants.Relative;
        });
        return (page, container);
    }

    /// <summary>A 20px tall item that neither grows nor shrinks.</summary>
    private static CssBox Item(CssBox container, int width) =>
        LayoutTestPage.Box(container, box =>
            (box.Width, box.Height, box.FlexShrink) = (width + "px", "20px", "0"));

    /// <summary>An absolutely positioned box, 10px wide and 8px tall.</summary>
    private static CssBox Positioned(CssBox parent, Action<CssBox> style) =>
        LayoutTestPage.Box(parent, box =>
        {
            (box.Position, box.Width, box.Height) = (CssConstants.Absolute, "10px", "8px");
            style(box);
        });

    private static void AssertAt(double left, double top, CssBox box, CssBox container)
    {
        Assert.Equal(left, box.Location.X - container.ClientLeft, 1);
        Assert.Equal(top, box.Location.Y - container.ClientTop, 1);
    }
}
