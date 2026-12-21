using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// The lines of a box that establishes a block formatting context are not shortened by floats
/// outside it, also where the box lies over one.
/// </summary>
/// <remarks>
/// <para>
/// CSS2.1 §9.5: a float shortens the line boxes beside it, but only those of its own block
/// formatting context (§9.4.1). Lines were shortened by every float before their block, so the
/// text of a box over a float went beside the float or below it: that of an absolutely positioned
/// box, and that of a column pulled over the one before it by a negative margin, as in layouts
/// with two sidebars.
/// </para>
/// <para>
/// Each box here lies over a float in a block 300px wide at the page's top left, and holds words
/// 16px wide. Each place is where Chromium puts the first of them.
/// </para>
/// </remarks>
public sealed class LinesOverOuterFloatTests
{
    private readonly LayoutTestPage _page = new("300px");

    /// <summary>
    /// The text of an absolutely positioned box over a 100px float starts at the box's edge. It
    /// started 100px in, beside the float.
    /// </summary>
    [Fact]
    public void Text_Of_An_Absolutely_Positioned_Box_Starts_At_Its_Edge()
    {
        _page.Block.Position = "relative";
        Float(_page.Block, CssConstants.Left, 100, 100);

        AssertWordAtTopLeft(Box(_page.Block, box =>
        {
            box.Position = CssConstants.Absolute;
            box.Left = box.Top = "0px";
            box.Width = "250px";
        }));
    }

    /// <summary>
    /// The text of a 100px float pulled over the 300×100px one before it starts at its top, and it
    /// is one line tall. The text started below the other float, and the box was 116px tall.
    /// </summary>
    [Fact]
    public void Text_Of_A_Float_Pulled_Over_Another_Starts_At_Its_Top()
    {
        Float(_page.Block, CssConstants.Left, 300, 100);
        var column = Box(_page.Block, box =>
        {
            box.Float = CssConstants.Left;
            box.Width = "100px";
            box.MarginLeft = "-300px";
        });

        AssertWordAtTopLeft(column);
        Assert.Equal(16, column.ActualBottom - column.Location.Y, 1);
    }

    /// <summary>
    /// The text of a 100px inline-block pulled over the 100px float beside it starts at its top. It
    /// started below the float, 100px down.
    /// </summary>
    [Fact]
    public void Text_Of_An_Inline_Block_Pulled_Over_A_Float_Starts_At_Its_Top()
    {
        Float(_page.Block, CssConstants.Left, 100, 100);

        AssertWordAtTopLeft(Box(_page.Block, box =>
        {
            box.Display = CssConstants.InlineBlock;
            box.Width = "100px";
            box.MarginLeft = "-100px";
        }));
    }

    /// <summary>
    /// Control, which passes before and after: the text of a plain block, in the float's formatting
    /// context, starts beside the float.
    /// </summary>
    [Fact]
    public void Control_Text_Of_A_Plain_Block_Starts_Beside_The_Float()
    {
        Float(_page.Block, CssConstants.Left, 100, 100);

        AssertWordAt(100, 0, Box(_page.Block));
    }

    private void AssertWordAtTopLeft(CssBox box) => AssertWordAt(0, 0, box);

    /// <summary>Gives the box three words, and expects the first of them at the given place.</summary>
    private void AssertWordAt(double x, double y, CssBox box)
    {
        var word = Words(box, "aa bb cc").Words[0];
        _page.Layout();

        Assert.Equal((x, y), (word.Left, word.Top));
    }
}
