using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §8.1 and §8.2 down a column: its items' <c>auto</c> margins take the free space they
/// leave, and <c>justify-content</c> aligns them in what those leave.
/// </summary>
/// <remarks>
/// <para>
/// A column that neither wraps nor is reversed stacked its items from its top whatever either said. One
/// that wraps or is reversed followed <c>justify-content</c>, but in a <c>height</c> alone, and had no auto
/// margins.
/// </para>
/// <para>
/// Each column is 200px wide and 100px tall between 11px and 7px of padding, on a page of its own, and
/// comes to its height in each of the ways <see cref="Column"/> knows. Each number is how far an item is
/// from the top of the column's content box. All of them are measured in Chromium 159, which has the
/// same ones for each way.
/// </para>
/// </remarks>
public sealed class FlexColumnAlignmentTests
{
    /// <summary>The ways in which a column has room left, by a height or a minimum of its own or its row's.</summary>
    private static readonly string[] Roomy = ["height", "min-height", "row", "row min-height", "row sibling"];

    /// <summary>The ways in which a column can be shorter than its items.</summary>
    private static readonly string[] Tight = ["height", "max-height", "row", "row max-height"];

    /// <summary>
    /// Items 10, 20 and 30px tall leave 40px. <c>left</c> and <c>right</c> name no end of a column, and
    /// are its start.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("normal", "0 10 30")]
    [InlineData("stretch", "0 10 30")]
    [InlineData("flex-start", "0 10 30")]
    [InlineData("flex-end", "40 50 70")]
    [InlineData("start", "0 10 30")]
    [InlineData("end", "40 50 70")]
    [InlineData("left", "0 10 30")]
    [InlineData("right", "0 10 30")]
    [InlineData("center", "20 30 50")]
    [InlineData("space-between", "0 30 70")]
    [InlineData("space-around", "7 30 63")]
    [InlineData("space-evenly", "10 30 60")]
    [InlineData("safe center", "20 30 50")]
    [InlineData("safe flex-end", "40 50 70")]
    [InlineData("unsafe center", "20 30 50")]
    [InlineData("unsafe flex-end", "40 50 70")]
    public void Justify_Content_Aligns_The_Items(string justifyContent, string tops) =>
        AssertTops(tops, Roomy, [10, 20, 30], column => column.JustifyContent = justifyContent);

    /// <summary>
    /// CSS Box Alignment 3 §4.4 and §5.3: items taller than their column, 150px in 100px here, overflow
    /// it on the side their alignment leaves open, and on both when centred. What is <c>safe</c>, as the
    /// distributed values are then, stays at the top.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("normal", "0 40 90")]
    [InlineData("stretch", "0 40 90")]
    [InlineData("flex-start", "0 40 90")]
    [InlineData("flex-end", "-50 -10 40")]
    [InlineData("start", "0 40 90")]
    [InlineData("end", "-50 -10 40")]
    [InlineData("left", "0 40 90")]
    [InlineData("right", "0 40 90")]
    [InlineData("center", "-25 15 65")]
    [InlineData("space-between", "0 40 90")]
    [InlineData("space-around", "0 40 90")]
    [InlineData("space-evenly", "0 40 90")]
    [InlineData("safe center", "0 40 90")]
    [InlineData("safe flex-end", "0 40 90")]
    [InlineData("unsafe center", "-25 15 65")]
    [InlineData("unsafe flex-end", "-50 -10 40")]
    public void Items_Taller_Than_Their_Column_Overflow_It(string justifyContent, string tops) =>
        AssertTops(tops, Tight, [40, 50, 60], column => column.JustifyContent = justifyContent);

    /// <summary>
    /// In a reversed column the first item is lowest. <c>flex-start</c> is its bottom, and <c>start</c>
    /// the page's top, still.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("normal", "90 70 40", "60 10 -50")]
    [InlineData("flex-start", "90 70 40", "60 10 -50")]
    [InlineData("flex-end", "50 30 0", "110 60 0")]
    [InlineData("start", "50 30 0", "110 60 0")]
    [InlineData("end", "90 70 40", "60 10 -50")]
    [InlineData("left", "50 30 0", "110 60 0")]
    [InlineData("right", "50 30 0", "110 60 0")]
    [InlineData("center", "70 50 20", "85 35 -25")]
    [InlineData("space-between", "90 50 0", "60 10 -50")]
    [InlineData("space-around", "83 50 7", "110 60 0")]
    [InlineData("space-evenly", "80 50 10", "110 60 0")]
    [InlineData("safe center", "70 50 20", "110 60 0")]
    [InlineData("safe flex-end", "50 30 0", "110 60 0")]
    public void A_Reversed_Column_Goes_From_The_Bottom(string justifyContent, string roomy, string tight)
    {
        void Style(CssBox column) => (column.FlexDirection, column.JustifyContent) = ("column-reverse", justifyContent);

        AssertTops(roomy, Roomy, [10, 20, 30], Style);
        AssertTops(tight, Tight, [40, 50, 60], Style);
    }

    /// <summary>A lone item has nothing to be spaced from: it is at the top or in the middle.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("space-between", "0")]
    [InlineData("space-around", "45")]
    [InlineData("space-evenly", "45")]
    public void A_Lone_Item_Is_Not_Spaced(string justifyContent, string top) =>
        AssertTops(top, Roomy, [10], column => column.JustifyContent = justifyContent);

    /// <summary>
    /// Items 10, 20 and 30px tall with 5px between them leave 30px, which the auto margins share,
    /// whatever <c>justify-content</c> says. An <c>a</c> in the first place makes an item's top margin
    /// auto, in the second its bottom one.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("a- -- --", "30 45 70", "90 35 0")]
    [InlineData("-- a- --", "0 45 70", "90 65 0")]
    [InlineData("-- -- a-", "0 15 70", "90 65 30")]
    [InlineData("-- -a --", "0 15 70", "90 35 0")]
    [InlineData("aa -- --", "15 45 70", "75 35 0")]
    [InlineData("-- aa --", "0 30 70", "90 50 0")]
    [InlineData("a- -- -a", "15 30 55", "90 50 0")]
    [InlineData("-a -- a-", "0 30 70", "75 50 15")]
    public void Auto_Margins_Share_The_Free_Space(string margins, string tops, string reversed)
    {
        string[] sides = margins.Split(' ');

        foreach (string justifyContent in (string[])["normal", "center", "flex-end", "space-between"])
        {
            foreach (var (flexDirection, expected) in new[] { ("column", tops), ("column-reverse", reversed) })
            {
                AssertTops(expected, Roomy, [10, 20, 30], column =>
                {
                    (column.FlexDirection, column.JustifyContent, column.RowGap) = (flexDirection, justifyContent, "5px");
                    for (int i = 0; i < sides.Length; i++)
                        AutoMargins(column.Boxes[i], sides[i]);
                });
            }
        }
    }

    /// <summary>
    /// With no space to share, for 150px of items in 100px, they are nothing, and
    /// <c>justify-content</c> aligns the items.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Without_Free_Space_Auto_Margins_Are_Nothing() =>
        AssertTops("-50 -10 40", Tight, [40, 50, 60], column =>
        {
            column.JustifyContent = "flex-end";
            AutoMargins(column.Boxes[1], "aa");
        });

    /// <summary>
    /// Each line of a wrapping column has its own: 40 and 30px items leave 30px on the first, 50 and
    /// 20px ones 30px on the second.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Auto_Margins_Share_The_Free_Space_Of_Their_Line() =>
        AssertTops("0 70 15 80", ["height", "row"], [40, 30, 50, 20], column =>
        {
            column.FlexWrap = "wrap";
            foreach (var item in column.Boxes)
                item.Width = "30px";
            AutoMargins(column.Boxes[1], "a-");
            AutoMargins(column.Boxes[2], "aa");
        });

    /// <summary>
    /// Margins of 5 and 3px on the first item, -4px above the second and 7px below the third, and 6px
    /// gaps, are not free space, and are kept between the items.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("center", "14 29 55")]
    [InlineData("space-between", "5 29 63")]
    [InlineData("flex-end", "22 37 63")]
    public void Margins_And_Gaps_Are_Kept(string justifyContent, string tops) =>
        AssertTops(tops, Roomy, [10, 20, 30], column =>
        {
            (column.JustifyContent, column.RowGap) = (justifyContent, "6px");
            (column.Boxes[0].MarginTop, column.Boxes[0].MarginBottom) = ("5px", "3px");
            (column.Boxes[1].MarginTop, column.Boxes[2].MarginBottom) = ("-4px", "7px");
        });

    /// <summary>
    /// The items are flexed first, and aligned in what that leaves: nothing where the second takes it
    /// all, half of it with <c>flex-grow: 0.5</c>, and 25px where its <c>max-height</c> stops it at 35px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("1", "none", "center", "0 10 70")]
    [InlineData("0.5", "none", "center", "10 20 60")]
    [InlineData("1", "35px", "flex-end", "25 35 70")]
    public void Items_Are_Aligned_In_What_Flexing_Leaves(string flexGrow, string maxHeight, string justifyContent, string tops) =>
        AssertTops(tops, ["height", "row", "row min-height", "row sibling"], [10, 20, 30], column =>
        {
            column.JustifyContent = justifyContent;
            (column.Boxes[1].FlexGrow, column.Boxes[1].MaxHeight) = (flexGrow, maxHeight);
        });

    /// <summary>
    /// Browsers flex the items into a <c>min-height</c> or a <c>max-height</c> alone, too, and this
    /// engine does not. What the items would take of it is not there to align them in, so they stay at
    /// the top, where the first of them belongs.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Items_That_Would_Flex_Are_Not_Aligned_In_The_Space_They_Would_Take()
    {
        AssertTops("0 10 30", ["min-height"], [10, 20, 30], column =>
            (column.JustifyContent, column.Boxes[1].FlexGrow) = ("center", "1"));

        AssertTops("0 80", ["max-height"], [80, 80], column =>
        {
            column.JustifyContent = "center";
            foreach (var item in column.Boxes)
                item.FlexShrink = "1";
        });
    }

    /// <summary>
    /// Nor does this engine break the items of a column that wraps into lines at a <c>max-height</c>, as
    /// browsers do, with the second of these beside the first and nothing that overflows the column.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Items_That_Would_Wrap_Are_Not_Aligned_By_How_They_Overflow() =>
        AssertTops("0 80", ["max-height"], [80, 80], column =>
            (column.FlexWrap, column.JustifyContent) = ("wrap", "center"));

    /// <summary>
    /// Text cannot shrink: three lines of it, 48px, overflow a column with <c>max-height: 40px</c> by
    /// 4px at both ends when centred.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Text_Overflows_A_Maximum_Height()
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            var page = new LayoutTestPage("800px");
            var column = Column(page, display, "max-height");
            (column.MaxHeight, column.JustifyContent) = ("40px", "center");
            foreach (string text in (string[])["ab", "cd", "ef"])
                LayoutTestPage.Words(LayoutTestPage.Box(column), text);

            page.Layout();

            Assert.Equal("-4 12 28", Tops(column));
            Assert.Equal(40, column.Size.Height - 18, 1);
        }
    }

    /// <summary>A column as tall as its items has no room, by a smaller <c>min-height</c> or by none.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("0")]
    [InlineData("50px")]
    public void A_Column_As_Tall_As_Its_Items_Has_No_Room(string minHeight)
    {
        AssertTops("0 10 30", ["min-height"], [10, 20, 30], column =>
        {
            (column.MinHeight, column.JustifyContent) = (minHeight, "flex-end");
            AutoMargins(column.Boxes[1], "aa");
        }, column => Assert.Equal(60, column.Size.Height - 18, 1));
    }

    /// <summary>
    /// <c>height: 0</c> is a height, too, and all of the items overflow it; and a <c>min-height</c> larger
    /// than the <c>max-height</c> is the one that counts.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void The_Height_The_Column_Ends_Up_With_Counts()
    {
        AssertTops("-15 -5", ["height"], [10, 20], column =>
            (column.Height, column.JustifyContent) = ("0", "center"));

        AssertTops("70 80", ["height"], [10, 20], column =>
        {
            (column.Height, column.MaxHeight, column.JustifyContent) = ("10px", "40px", "flex-end");
            (column.MinHeight, column.IsMinHeightSpecified) = ("100px", true);
        });
    }

    /// <summary>Padding and a border are inside a <c>border-box</c> height, and the items inside them.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("height")]
    [InlineData("min-height")]
    public void Padding_And_Borders_Are_Not_Room(string way) =>
        AssertTops("50 60", [way], [10, 20], column =>
        {
            (column.BoxSizing, column.JustifyContent) = ("border-box", "flex-end");
            (column.BorderTopStyle, column.BorderTopWidth) = ("solid", "2px");
        });

    /// <summary>
    /// Aligning the items down the column leaves them where they are across it, and as wide: 40 and 60px
    /// ones, and between them one as wide as its 32px of text, which grows to 70px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("center", "80 84 70", 32)]
    [InlineData("flex-end", "160 168 140", 32)]
    [InlineData("stretch", "0 0 0", 200)]
    public void Items_Keep_Their_Place_And_Width_Across_The_Column(string alignItems, string lefts, double growingWidth)
    {
        foreach (string way in (string[])["height", "row", "row min-height", "row sibling"])
        {
            var page = new LayoutTestPage("800px");
            var column = Column(page, "flex", way);
            (column.AlignItems, column.JustifyContent) = (alignItems, "center");
            Item(column, 10).Width = "40px";
            var growing = LayoutTestPage.Box(column, box => box.FlexGrow = "1");
            LayoutTestPage.Words(growing, "abcd");
            Item(column, 20).Width = "60px";

            page.Layout();

            Assert.Equal("0 10 80", Tops(column));
            Assert.Equal(lefts, string.Join(" ", column.Boxes.Select(item => Rounded(item.Location.X - column.ClientLeft))));
            Assert.Equal([40, growingWidth, 60], column.Boxes.Select(item => (double)item.Size.Width));
            Assert.Equal(70, growing.Size.Height, 1);
        }
    }

    /// <summary>
    /// An item is painted at the rectangle line layout put it on its line with, which moves down the column
    /// with it. <c>justify-content</c> moves neither across it, nor does <c>text-align</c>.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("center", "left")]
    [InlineData("flex-end", "left")]
    [InlineData("normal", "center")]
    [InlineData("center", "right")]
    public void Items_Are_Painted_Where_They_Are(string justifyContent, string textAlign)
    {
        foreach (string way in (string[])[.. Roomy, "max-height"])
        {
            var page = new LayoutTestPage("800px");
            var column = Column(page, "flex", way);
            (column.JustifyContent, column.TextAlign) = (justifyContent, textAlign);
            foreach (int height in (int[])[10, 20])
                Item(column, height).Width = "40px";

            page.Layout();

            foreach (var item in column.Boxes)
            {
                Assert.Equal(column.ClientLeft, item.Location.X, 1);
                Assert.All(item.Rectangles.Values, painted =>
                {
                    Assert.Equal(item.Location.X, painted.X, 1);
                    Assert.Equal(item.Location.Y, painted.Y, 1);
                });
            }
        }
    }

    /// <summary><c>top: 3px</c> shifts the second item 3px down from its place, and the third not at all.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("column", "20 33 50")]
    [InlineData("column-reverse", "70 53 20")]
    public void A_Relative_Offset_Is_From_The_Items_Place(string flexDirection, string tops) =>
        AssertTops(tops, Roomy, [10, 20, 30], column =>
        {
            (column.FlexDirection, column.JustifyContent) = (flexDirection, "center");
            (column.Boxes[1].Position, column.Boxes[1].Top) = (CssConstants.Relative, "3px");
        });

    /// <summary>What is in an item moves with it, boxes and text.</summary>
    [Fact(Timeout = 600000)]
    public void An_Item_Moves_With_What_It_Holds()
    {
        foreach (string way in Roomy)
        {
            var page = new LayoutTestPage("800px");
            var column = Column(page, "flex", way);
            column.JustifyContent = "flex-end";
            var item = Item(column, 30);
            var held = LayoutTestPage.Box(item, box => box.Height = "10px");
            var words = LayoutTestPage.Words(LayoutTestPage.Box(item), "ab");

            page.Layout();

            Assert.Equal(column.ClientTop + 70, item.Location.Y, 1);
            Assert.Equal(column.ClientTop + 70, held.Location.Y, 1);
            Assert.Equal(column.ClientTop + 80, words.Words[0].Top, 1);
        }
    }

    /// <summary>
    /// But not a 10×8px box in it that is placed against the container. In the second item of one 209px
    /// wide and 111px tall with its padding, <c>left: 0; top: 0</c> is the container's top left corner,
    /// and <c>right: 0; bottom: 0</c> its bottom right one, wherever the item is put.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("row", 49, 91)]
    [InlineData("column", 149, 91)]
    [InlineData("column-reverse", 149, 11)]
    public void A_Box_Placed_Against_The_Container_Does_Not_Move_With_An_Item(string flexDirection, double left, double top)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            var page = new LayoutTestPage("800px");
            var container = AlignedAtItsEnd(page, display, flexDirection);
            container.Height = "100px";
            Item(container, 20).Width = "40px";
            var item = Item(container, 20);
            item.Width = "60px";
            var topLeft = Positioned(item, box => (box.Left, box.Top) = ("0", "0"));
            var bottomRight = Positioned(item, box => (box.Right, box.Bottom) = ("0", "0"));

            page.Layout();

            AssertAt(left, top, item, container);
            AssertAt(0, 0, topLeft, container);
            AssertAt(199, 103, bottomRight, container);
        }
    }

    /// <summary>
    /// A box with a <c>bottom</c> or a <c>right</c> alone is placed against the container by that, and
    /// goes with the item by the other axis: at the item's left, 149px along, or below its line of text.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("column", 111)]
    [InlineData("column-reverse", 27)]
    public void A_Box_At_Its_Place_In_The_Text_Moves_With_An_Item(string flexDirection, double belowTheText)
    {
        var page = new LayoutTestPage("800px");
        var container = AlignedAtItsEnd(page, "flex", flexDirection);
        (container.MinHeight, container.IsMinHeightSpecified) = ("100px", true);
        Item(container, 20).Width = "40px";
        var item = LayoutTestPage.Box(container, box => box.Width = "60px");
        LayoutTestPage.Words(item, "ab");
        var atTheBottom = Positioned(item, box => box.Bottom = "0");
        var atTheRight = Positioned(item, box => box.Right = "0");

        page.Layout();

        AssertAt(149, 103, atTheBottom, container);
        AssertAt(199, belowTheText, atTheRight, container);
    }

    /// <summary>A second layout of the same boxes puts them where the first did.</summary>
    [Fact(Timeout = 600000)]
    public void Laying_A_Column_Out_Again_Changes_Nothing()
    {
        foreach (string way in Roomy)
        {
            var page = new LayoutTestPage("800px");
            var column = Column(page, "flex", way);
            foreach (int height in (int[])[10, 20, 30])
                Item(column, height);
            column.Boxes[1].MarginTop = CssConstants.Auto;

            page.Layout();
            string first = Tops(column);
            page.Layout();

            Assert.Equal("0 50 70", first);
            Assert.Equal(first, Tops(column));
        }
    }

    /// <summary>
    /// Lays out a column of items of the given heights that comes to its height in each of
    /// <paramref name="ways"/>, by <c>flex</c> and by <c>inline-flex</c>, and compares where they are.
    /// </summary>
    private static void AssertTops(
        string tops, string[] ways, int[] heights, Action<CssBox> style, Action<CssBox>? check = null)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            foreach (string way in ways)
            {
                var page = new LayoutTestPage("800px");
                var column = Column(page, display, way);
                foreach (int height in heights)
                    Item(column, height);
                style(column);

                page.Layout();

                Assert.Equal($"{display}, {way}: {tops}", $"{display}, {way}: {Tops(column)}");
                check?.Invoke(column);
            }
        }
    }

    /// <summary>
    /// An empty column whose content box is 100px tall by its own <c>height</c>, <c>min-height</c> or
    /// <c>max-height</c>, or by its row's, which stretches it, or by a taller item beside it in the row.
    /// <paramref name="display"/> is that of the column or of its row, whose items are block-level.
    /// </summary>
    private static CssBox Column(LayoutTestPage page, string display, string way)
    {
        bool inRow = way.StartsWith("row", StringComparison.Ordinal);
        var row = inRow
            ? LayoutTestPage.Box(page.Block, box => (box.Display, box.Width) = (display, "300px"))
            : page.Block;
        var column = LayoutTestPage.Box(row, box =>
        {
            (box.Display, box.FlexDirection, box.Width) = (inRow ? "flex" : display, "column", "200px");
            (box.PaddingTop, box.PaddingBottom) = ("11px", "7px");
        });

        var sized = inRow ? row : column;
        string height = inRow ? "118px" : "100px";

        switch (way.Replace("row", "").Trim())
        {
            case "" or "height":
                sized.Height = height;
                break;
            case "min-height":
                (sized.MinHeight, sized.IsMinHeightSpecified) = (height, true);
                break;
            case "max-height":
                sized.MaxHeight = height;
                break;
            case "sibling":
                LayoutTestPage.Box(row, box => (box.Width, box.Height) = ("20px", height));
                break;
        }

        return column;
    }

    /// <summary>An item of the given height that neither grows nor shrinks.</summary>
    private static CssBox Item(CssBox column, int height) =>
        LayoutTestPage.Box(column, box => (box.Height, box.FlexShrink) = (height + "px", "0"));

    /// <summary>
    /// A container with a 200px wide content box, 9px from its left and 11px from its top, that puts its
    /// items at its right and its bottom, or the top where it is reversed.
    /// </summary>
    private static CssBox AlignedAtItsEnd(LayoutTestPage page, string display, string flexDirection) =>
        LayoutTestPage.Box(page.Block, box =>
        {
            (box.Display, box.FlexDirection, box.Position) = (display, flexDirection, CssConstants.Relative);
            (box.Width, box.PaddingLeft, box.PaddingTop) = ("200px", "9px", "11px");
            box.AlignItems = "flex-end";
            if (flexDirection != "row")
                box.JustifyContent = "flex-end";
        });

    /// <summary>An absolutely positioned box, 10px wide and 8px tall.</summary>
    private static CssBox Positioned(CssBox parent, Action<CssBox> style) =>
        LayoutTestPage.Box(parent, box =>
        {
            (box.Position, box.Width, box.Height) = (CssConstants.Absolute, "10px", "8px");
            style(box);
        });

    private static void AssertAt(double left, double top, CssBox box, CssBox container)
    {
        Assert.Equal(left, box.Location.X - container.Location.X, 1);
        Assert.Equal(top, box.Location.Y - container.Location.Y, 1);
    }

    private static void AutoMargins(CssBox item, string sides)
    {
        if (sides[0] == 'a')
            item.MarginTop = CssConstants.Auto;
        if (sides[1] == 'a')
            item.MarginBottom = CssConstants.Auto;
    }

    private static string Tops(CssBox column) =>
        string.Join(" ", column.Boxes.Select(item => Rounded(item.Location.Y - column.ClientTop)));

    private static int Rounded(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
