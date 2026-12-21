using Broiler.CSS;
using Broiler.Layout.Engine;
using static Broiler.Layout.Tests.LayoutTestPage;

namespace Broiler.Layout.Tests;

/// <summary>
/// A float goes beside the floats before it where its margin box fits, and otherwise below the one
/// of them that ends first, as far down as it takes.
/// </summary>
/// <remarks>
/// <para>
/// CSS2.1 §9.5.1 states where a float goes by <em>outer</em> edges, those of its margin box. The
/// placement compared border boxes, so a float's margins took no room from the floats after it, and
/// its own did not count when it was fitted beside them. A float that did not fit went below the
/// lowest float it overlapped, past places further up that it fits. One with <c>clear</c> looked
/// for its place beside the floats it clears, and kept that place sideways when it moved down.
/// </para>
/// <para>
/// The floats here are in a block 200px wide at the page's top left. Each place is where Chromium
/// puts the float.
/// </para>
/// </remarks>
public sealed class FloatPlacementTests
{
    private readonly LayoutTestPage _page = new("200px");

    /// <summary>
    /// After a 100×100px and a 100×50px float, a third goes below the second, 50px down beside the
    /// first. It went below both, 100px down.
    /// </summary>
    [Theory]
    [InlineData(CssConstants.Left, 100)]
    [InlineData(CssConstants.Right, 0)]
    public void A_Float_That_Does_Not_Fit_Goes_Below_The_One_That_Ends_First(string side, float x)
    {
        Float(_page.Block, side, 100, 100);
        Float(_page.Block, side, 100, 50);

        AssertAt(x, 50, Float(_page.Block, side, 100, 50));
    }

    /// <summary>
    /// A 100×50px float with a 20px bottom margin ends 70px down, below the 60px tall one beside
    /// it, and a third goes below that one. It went below the first and its margin, 70px down.
    /// </summary>
    [Theory]
    [InlineData(CssConstants.Left, 100)]
    [InlineData(CssConstants.Right, 0)]
    public void The_Bottom_Margin_Of_A_Float_Takes_Room(string side, float x)
    {
        Float(_page.Block, side, 100, 50, box => box.MarginBottom = "20px");
        Float(_page.Block, side, 100, 60);

        AssertAt(x, 60, Float(_page.Block, side, 100, 50));
    }

    /// <summary>
    /// A float may start no higher than the one before it, by their outer edges: after one with a
    /// 20px top margin, one without starts at the top. It started 20px down.
    /// </summary>
    [Theory]
    [InlineData(CssConstants.Left, 60)]
    [InlineData(CssConstants.Right, 140)]
    public void The_Top_Margin_Of_A_Float_Does_Not_Push_The_Next_One_Down(string side, float x)
    {
        Float(_page.Block, CssConstants.Left, 60, 60, box => box.MarginTop = "20px");

        AssertAt(x, 0, Float(_page.Block, side, 60, 30));
    }

    /// <summary>
    /// A 110px float with a 10px margin on the side of the 90px float before it does not fit in the
    /// 110px beside it, and goes below. It went beside it, its margin under the other float.
    /// </summary>
    [Theory]
    [InlineData(CssConstants.Left, CssConstants.Right, 0)]
    [InlineData(CssConstants.Right, CssConstants.Left, 90)]
    public void The_Margin_Of_A_Float_Towards_The_Others_Takes_Room(string side, string otherSide, float x)
    {
        Float(_page.Block, otherSide, 90, 40);

        AssertAt(x, 40, Float(_page.Block, side, 110, 20, box =>
        {
            if (side == CssConstants.Left)
                box.MarginRight = "10px";
            else
                box.MarginLeft = "10px";
        }));
    }

    /// <summary>
    /// A float that clears the 30×50px float before it goes below it, against the block's edge. It
    /// went as far down, but stayed as far in as beside the other.
    /// </summary>
    [Theory]
    [InlineData(CssConstants.Left, 0)]
    [InlineData(CssConstants.Right, 60)]
    public void A_Float_With_Clear_Finds_Its_Place_Below_The_Floats_It_Clears(string side, float x)
    {
        Float(_page.Block, side, 30, 50);

        AssertAt(x, 50, Float(_page.Block, side, 140, 90, box => box.Clear = side));
    }

    /// <summary>
    /// The outer top of a float with <c>clear</c> goes below the float it clears: with a 10px top
    /// margin, it starts 10px below it, beside the float on the other side. It started right below,
    /// 30px in.
    /// </summary>
    [Fact]
    public void A_Float_With_Clear_Keeps_Its_Top_Margin()
    {
        Float(_page.Block, CssConstants.Left, 30, 50);
        Float(_page.Block, CssConstants.Right, 50, 80);

        AssertAt(0, 60, Float(_page.Block, CssConstants.Left, 100, 20, box =>
        {
            box.Clear = CssConstants.Left;
            box.MarginTop = "10px";
        }));
    }

    /// <summary>
    /// A float that its negative margin leaves no width takes no room: one after it goes below the
    /// 100px tall float before it, though the one without room is 150px tall. It went below both.
    /// </summary>
    [Fact]
    public void A_Float_Its_Margins_Leave_No_Width_Takes_No_Room()
    {
        Float(_page.Block, CssConstants.Left, 160, 100);
        Float(_page.Block, CssConstants.Left, 20, 150, box => box.MarginRight = "-20px");

        AssertAt(0, 100, Float(_page.Block, CssConstants.Left, 100, 50));
    }

    /// <summary>
    /// A box as wide as the block goes below a row of 150 floats, each a pixel shorter than the one
    /// before, however many it has to pass: a float, and a box with <c>overflow: hidden</c>, which
    /// stopped after passing a hundred, on top of the rest.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Box_Goes_Below_However_Many_Floats_It_Takes(bool floated)
    {
        for (int height = 150; height > 0; height--)
            Float(_page.Block, CssConstants.Left, 1, height);

        AssertAt(0, 150, floated
            ? Float(_page.Block, CssConstants.Left, 200, 10)
            : Box(_page.Block, box => { box.Overflow = CssConstants.Hidden; box.Width = "200px"; box.Height = "10px"; }));
    }

    /// <summary>
    /// 500px above the top of the page, floats go the same way. One that clears goes below the 50px
    /// tall float before it, at the block's edge, and stays at the block's top with none before it.
    /// </summary>
    [Theory]
    [InlineData(true, -450)]
    [InlineData(false, -500)]
    public void A_Float_With_Clear_Goes_The_Same_Way_Above_The_Page(bool afterFloat, float y)
    {
        MovePageBlockTo(-500);

        if (afterFloat)
            Float(_page.Block, CssConstants.Left, 30, 50);

        AssertAt(0, y, Float(_page.Block, CssConstants.Left, 140, 90, box => box.Clear = CssConstants.Left));
    }

    /// <summary>
    /// A float that layout has given no place, here as it was left inline-level, stands at the page's
    /// origin, and does not hold the next one down there. The next one went to the top of the page.
    /// </summary>
    [Fact]
    public void A_Float_Without_A_Place_Does_Not_Hold_The_Next_One_Down()
    {
        MovePageBlockTo(-500);
        Box(_page.Block, box => { box.Display = CssConstants.Inline; box.Float = CssConstants.Left; });

        AssertAt(0, -500, Float(_page.Block, CssConstants.Left, 60, 30));
    }

    /// <summary>
    /// Controls, which pass before and after: floats go side by side while they fit, one that fills
    /// the rest exactly included, and one's own top margin moves it down.
    /// </summary>
    [Fact]
    public void Control_Floats_Go_Side_By_Side_While_They_Fit()
    {
        var first = Float(_page.Block, CssConstants.Left, 60, 60);
        var second = Float(_page.Block, CssConstants.Left, 60, 30, box => box.MarginTop = "20px");
        var third = Float(_page.Block, CssConstants.Right, 80, 40, box => box.MarginTop = "20px");

        AssertAt(0, 0, first);
        AssertAt(60, 20, second);
        AssertAt(120, 20, third);
    }

    private void MovePageBlockTo(int top)
    {
        _page.Block.Position = CssConstants.Absolute;
        _page.Block.Left = "0px";
        _page.Block.Top = top + "px";
    }

    /// <summary>Lays the page out, twice, and expects the float at the same place both times.</summary>
    private void AssertAt(float x, float y, CssBox box)
    {
        for (int pass = 1; pass <= 2; pass++)
        {
            _page.Layout();
            Assert.Equal((x, y), (box.Location.X, box.Location.Y));
        }
    }
}
