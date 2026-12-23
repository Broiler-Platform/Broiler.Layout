using Broiler.CSS;
using Broiler.Layout.Diagnostics;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §9.8: a column stretched across its row has the height that gives it, and flexes and
/// aligns its items in it.
/// </summary>
/// <remarks>
/// <para>
/// The row made the column as tall as its line and laid nothing in it out again, so the column's items
/// stayed as they were in a column of <c>height: auto</c>: neither grown nor shrunk, and stacked from
/// its top. <see cref="FlexColumnAlignmentTests"/> has <c>justify-content</c> and auto margins in such a
/// column.
/// </para>
/// <para>
/// Each row is 300px wide and, unless it says otherwise, 100px tall, by its own <c>height</c>, in pixels or
/// as half of a 200px block's, by its <c>min-height</c> or by a 20px wide item beside the column. The height
/// is known before the column is laid out, the others after. The column is 100px wide. All numbers are
/// measured in Chromium 159.
/// </para>
/// <para>
/// Serialized, because the cost tests take <see cref="LayoutWorkTrace"/>'s process-wide latch, the way
/// <c>LayoutWorkTraceTests</c> does.
/// </para>
/// </remarks>
[Collection(nameof(FlexStretchedColumnTests))]
[CollectionDefinition(nameof(FlexStretchedColumnTests), DisableParallelization = true)]
public sealed class FlexStretchedColumnTests
{
    private static readonly string[] Ways = ["height", "percentage", "min-height", "sibling"];

    /// <summary>
    /// Items with <c>flex-grow</c> 1 and 2 and nothing in them share the 90px a 10px one leaves. They
    /// had no height at all.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Its_Items_Grow_Into_The_Height() =>
        AssertItems("0+10 10+30 40+60", Ways, column =>
        {
            Item(column, "10px").FlexShrink = "0";
            foreach (string flexGrow in (string[])["1", "2"])
            {
                var item = Item(column, CssConstants.Auto);
                (item.FlexGrow, item.FlexBasis) = (flexGrow, "0px");
            }
        });

    /// <summary>
    /// Two 60px items shrink to fit in 100px. In a row that is only as tall as its items there is no need
    /// to, and it is 120px tall.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Its_Items_Shrink_Into_The_Height()
    {
        static void Items(CssBox column)
        {
            Item(column, "60px");
            Item(column, "60px");
        }

        AssertItems("0+50 50+50", ["height", "percentage", "max-height"], Items);
        AssertItems("0+60 60+60", ["min-height", "sibling"], Items);
    }

    /// <summary>
    /// The height counts as definite: <c>height: 25%</c> is 25px of it, and half of the 75px an item
    /// grows to 37.5px. They came to nothing.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Percentages_Of_The_Height_Resolve() =>
        AssertItems("0+25 25+75", Ways, column =>
        {
            Item(column, "25%");
            var growing = Item(column, CssConstants.Auto);
            growing.FlexGrow = "1";
            Item(growing, "50%");
        }, column => Assert.Equal(37.5, column.Boxes[1].Boxes[0].Size.Height, 1));

    /// <summary>
    /// The column's own limits and margins hold: a centred 10px item is 20px down one with
    /// <c>max-height: 50px</c>, 70px down one at least 150px tall, and 35px down one 80px tall between
    /// its margins.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("max-height", 0, 50, "20+10")]
    [InlineData("min-height", 0, 150, "70+10")]
    [InlineData("margins", 5, 80, "35+10")]
    public void Its_Limits_And_Margins_Hold(string style, double top, double height, string item) =>
        AssertItems(item, Ways, column =>
        {
            column.JustifyContent = "center";
            if (style == "max-height")
                column.MaxHeight = "50px";
            else if (style == "min-height")
                (column.MinHeight, column.IsMinHeightSpecified) = ("150px", true);
            else
                (column.MarginTop, column.MarginBottom) = ("5px", "15px");
            Item(column, "10px");
        }, column =>
        {
            Assert.Equal(top, column.Location.Y - column.ParentBox!.ClientTop, 1);
            Assert.Equal(height, column.Size.Height, 1);
        });

    /// <summary>
    /// A column that is as tall as its line already, by a <c>min-height</c> or a <c>max-height</c> of its
    /// own, has the height for good when it is stretched to it: between two 10px items one grows to 80px,
    /// which pushes a footer to the bottom of a page, and two 40px ones shrink to 25px.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("min-height", "0+10 10+80 90+10")]
    [InlineData("max-height", "0+25 25+25")]
    public void A_Column_Flexes_Into_Its_Own_Limits_When_It_Is_Stretched_To_Them(string limit, string items) =>
        AssertItems(items, ["auto"], column =>
        {
            if (limit == "min-height")
            {
                (column.MinHeight, column.IsMinHeightSpecified) = ("100px", true);
                Item(column, "10px");
                Item(column, CssConstants.Auto).FlexGrow = "1";
                Item(column, "10px");
            }
            else
            {
                column.MaxHeight = "50px";
                Item(column, "40px");
                Item(column, "40px");
            }
        });

    /// <summary>
    /// A column that is not stretched has no such height: one aligned <c>flex-start</c> is as tall as its
    /// item, and one with a height of its own aligns it in that.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("flex-start", CssConstants.Auto, 10, "0+10")]
    [InlineData("stretch", "40px", 40, "15+10")]
    public void A_Column_That_Is_Not_Stretched_Keeps_Its_Height(string alignSelf, string height, double used, string item) =>
        AssertItems(item, Ways, column =>
        {
            (column.JustifyContent, column.AlignSelf, column.Height) = ("center", alignSelf, height);
            Item(column, "10px");
        }, column => Assert.Equal(used, column.Size.Height, 1));

    /// <summary>
    /// Two columns too wide for one line of a row that wraps are as tall as their own lines, 40 and 60px
    /// for a 10 and a 30px item in 100px, and put them at the bottom of those.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Columns_On_Two_Lines_Have_The_Height_Of_Theirs()
    {
        var page = new LayoutTestPage("800px");
        var row = Row(page, "height");
        row.FlexWrap = "wrap";
        foreach (string height in (string[])["10px", "30px"])
        {
            var column = Column(row);
            (column.Width, column.JustifyContent) = ("200px", "flex-end");
            Item(column, height);
        }

        page.Layout();

        Assert.Equal("30+10", Items(row.Boxes[0]));
        Assert.Equal("30+30", Items(row.Boxes[1]));
        Assert.Equal(40, row.Boxes[1].Location.Y - row.ClientTop, 1);
    }

    /// <summary>
    /// A column that wraps breaks its items into lines at that height, 45px apart for a 20 and a 30px wide
    /// one, where it is stretched to less than they need, whether that is known before or after.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("height")]
    [InlineData("max-height")]
    public void A_Wrapping_Column_Breaks_Its_Lines_At_The_Height(string way) =>
        AssertItems("0+60 0+60", [way], column =>
        {
            (column.FlexWrap, column.AlignItems) = ("wrap", "flex-start");
            Item(column, "60px").Width = "20px";
            Item(column, "60px").Width = "30px";
        }, column => Assert.Equal([0f, 45f], column.Boxes.Select(item => item.Location.X - column.ClientLeft)));

    /// <summary>
    /// So it does at a <c>max-height</c> of its own, with items that are stretched across their lines: 50px
    /// wide each, half of the column, around 20px of content.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Wrapping_Column_Breaks_Its_Lines_At_Its_Own_Maximum() =>
        AssertItems("0+40 0+40", ["auto", "height"], column =>
        {
            (column.FlexWrap, column.MaxHeight) = ("wrap", "50px");
            foreach (var _ in (int[])[1, 2])
                Item(Item(column, CssConstants.Auto), "40px").Width = "20px";
        }, column =>
        {
            Assert.Equal([0f, 50f], column.Boxes.Select(item => item.Location.X - column.ClientLeft));
            Assert.All(column.Boxes, item => Assert.Equal(50, item.Size.Width, 1));
        });

    /// <summary>A box with <c>bottom: 0</c>, placed against the column, is at the bottom of that height.</summary>
    [Fact(Timeout = 600000)]
    public void A_Positioned_Child_Is_Placed_In_The_Height() =>
        AssertItems("0+10 95+5", Ways, column =>
        {
            column.Position = CssConstants.Relative;
            Item(column, "10px");
            var child = Item(column, "5px");
            (child.Position, child.Bottom) = (CssConstants.Absolute, "0");
        });

    /// <summary>
    /// A row inside the row has its height, too, and so have the columns in it. Beside a 900px pane that
    /// runs out of a 100px row, an inner row took the pane for its line, and the last item of a column,
    /// pushed down by <c>margin-top: auto</c>, would be 890px down.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Column_In_A_Row_In_A_Row_Has_The_Height_Of_Both()
    {
        var page = new LayoutTestPage("800px");
        var outer = Row(page, "height");
        var inner = LayoutTestPage.Box(outer, box => box.Display = "flex");
        var column = SidebarWithAFooter(inner);
        LayoutTestPage.Box(inner, box => (box.Width, box.Height) = ("100px", "900px"));

        page.Layout();

        Assert.Equal(100, inner.Size.Height, 1);
        Assert.Equal(100, column.Size.Height, 1);
        Assert.Equal("0+20 90+10", Items(column));
    }

    /// <summary>
    /// That is so however the outer row comes to its height, and for the inner row's own items, too: 20 and
    /// 30px ones centred in it are 40 and 35px down, as links in the middle of a header are beside a taller
    /// logo. They were centred in 30px, at the top of the 100, and a column in a row in a page with a
    /// <c>min-height</c> had its last item right below the first.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Row_In_A_Row_Has_Its_Height()
    {
        foreach (string way in Ways)
        {
            foreach (bool wrap in (bool[])[false, true])
            {
                var page = new LayoutTestPage("800px");
                var outer = Row(page, way);
                outer.FlexWrap = wrap ? "wrap" : "nowrap";
                var centring = LayoutTestPage.Box(outer, box => (box.Display, box.AlignItems) = ("flex", "center"));
                foreach (string height in (string[])["20px", "30px"])
                    Item(centring, height).Width = "30px";
                var sidebar = SidebarWithAFooter(LayoutTestPage.Box(outer, box => box.Display = "flex"));
                if (way == "sibling")
                    LayoutTestPage.Box(outer, box => (box.Width, box.Height) = ("20px", "100px"));

                page.Layout();

                Assert.Equal($"{way}: 40+20 35+30", $"{way}: {Items(centring)}");
                Assert.Equal($"{way}: 0+20 90+10", $"{way}: {Items(sidebar)}");
            }
        }
    }

    /// <summary>
    /// A row that grows in a column with a height leaves its columns to the layout at its flexed height,
    /// which it gets even where it has that height already, from a 200px item in it.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(20, 20, "0+20 170+10")]
    [InlineData(0, 200, "0+20 190+10")]
    public void A_Column_In_A_Growing_Row_Has_The_Flexed_Height(int headerHeight, int besideHeight, string items)
    {
        var page = new LayoutTestPage("800px");
        var outer = LayoutTestPage.Box(page.Block, box =>
            (box.Display, box.FlexDirection, box.Height) = ("flex", "column", "200px"));
        Item(outer, headerHeight + "px").FlexShrink = "0";
        var row = LayoutTestPage.Box(outer, box => (box.Display, box.FlexGrow) = ("flex", "1"));
        var column = SidebarWithAFooter(row);
        LayoutTestPage.Box(row, box => (box.Width, box.Height) = ("50px", besideHeight + "px"));

        page.Layout();

        Assert.Equal(200 - headerHeight, column.Size.Height, 1);
        Assert.Equal(items, Items(column));
    }

    /// <summary>
    /// The row runs the column's passes again and does not lay the column out again, which would double
    /// the work at every level of a nest. In each of these a column centres the next row beside a taller
    /// box, which stretches it: 12 levels lay out 28 boxes, one more than before the columns were centred,
    /// and not 12,288.
    /// </summary>
    [Theory]
    [InlineData(12)]
    [InlineData(24)]
    public void Nested_Columns_Are_Not_Laid_Out_Twice_Per_Level(int depth)
    {
        var (page, top) = Nest(depth, (parent, level) =>
        {
            var row = LayoutTestPage.Box(parent, box => box.Display = "flex");
            var column = LayoutTestPage.Box(row, box =>
            {
                (box.Display, box.FlexDirection) = ("flex", "column");
                (box.JustifyContent, box.AlignItems) = ("center", "flex-start");
            });
            Beside(row, level);
            return column;
        });

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= 3 * depth, $"{laidOut} boxes laid out for {depth} nested columns");
        Assert.Equal(5, top.Boxes[0].Boxes[0].Location.Y - top.Boxes[0].ClientTop, 1);
    }

    /// <summary>
    /// The items of a stretched column that flex are laid out again, and in a nest of them that is one
    /// layout more at each level, not twice as many: a row in an item that is laid out again anyway leaves
    /// its columns to that layout. The next row is the growing item, or is in one, as in a card in a card.
    /// 12 levels lay out 171 and 261 boxes, and 12,288 and 20,478 where the rows did not wait.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_Columns_That_Flex_Do_Not_Double_The_Work_Per_Level(bool inABlock)
    {
        var (page, top) = Nest(12, (parent, level) =>
        {
            var row = LayoutTestPage.Box(parent, box => (box.Display, box.FlexGrow) = ("flex", inABlock ? "0" : "1"));
            var column = LayoutTestPage.Box(row, box =>
                (box.Display, box.FlexDirection, box.AlignItems) = ("flex", "column", "flex-start"));
            Beside(row, level);
            return inABlock ? LayoutTestPage.Box(column, box => box.FlexGrow = "1") : column;
        });

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= 300, $"{laidOut} boxes laid out for 12 nested columns that flex");
        Assert.Equal(top.Size.Height, top.Boxes[0].Boxes[0].Size.Height, 1);
    }

    /// <summary>
    /// A row with <c>height: 100%</c> in such a column, whose height is known, is laid out in it once, as
    /// everything here is: 27 boxes for 12 levels, and not 8,193.
    /// </summary>
    [Fact]
    public void Nested_Rows_With_A_Percentage_Height_Are_Laid_Out_Once()
    {
        const int depth = 12;
        var (page, top) = Nest(depth, (parent, level) =>
        {
            var row = LayoutTestPage.Box(parent, box => (box.Display, box.Height) = ("flex", level == depth - 1 ? "400px" : "100%"));
            return LayoutTestPage.Box(row, box => (box.Display, box.FlexDirection) = ("flex", "column"));
        });

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= 2 * depth + 3, $"{laidOut} boxes laid out for {depth} nested rows");

        for (var row = top; row.Boxes.Count > 0; row = row.Boxes[0].Boxes[0])
            Assert.Equal(400, row.Size.Height, 1);
    }

    /// <summary>
    /// A row is laid out again at the height its row stretches it to, and leaves its columns to that layout,
    /// too: 184 boxes for 12 levels of a row with a column in one with a <c>min-height</c>, and 18,431 where
    /// it did not.
    /// </summary>
    [Fact]
    public void Nested_Rows_In_Rows_Do_Not_Double_The_Work_Per_Level()
    {
        var (page, top) = Nest(12, (parent, level) =>
        {
            var outer = LayoutTestPage.Box(parent, box =>
                (box.Display, box.MinHeight, box.IsMinHeightSpecified) = ("flex", 20 + 10 * level + "px", true));
            var inner = LayoutTestPage.Box(outer, box => box.Display = "flex");
            return LayoutTestPage.Box(inner, box => (box.Display, box.FlexDirection) = ("flex", "column"));
        });

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= 250, $"{laidOut} boxes laid out for 12 nested rows in rows");
        Assert.Equal(top.Size.Height, top.Boxes[0].Boxes[0].Size.Height, 1);
    }

    /// <summary>
    /// A growing item in which no row left anything to the layout at its flexed height, and that has that
    /// height already, is not laid out for it: 33 boxes for 12 levels of columns with a height, and 58 before what
    /// is in those waited for it. Laid out regardless, it was 30,716.
    /// </summary>
    [Fact]
    public void An_Item_That_Has_Its_Flexed_Height_Is_Not_Laid_Out_For_It()
    {
        var (page, _) = Nest(12, (parent, level) =>
        {
            var column = LayoutTestPage.Box(parent, box =>
                (box.Display, box.FlexDirection, box.Height) = ("flex", "column", "400px"));
            return LayoutTestPage.Box(column, box => (box.Display, box.FlexGrow) = ("flex", "1"));
        }, Beside);

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= 40, $"{laidOut} boxes laid out for 12 nested columns with a height");
    }

    /// <summary>
    /// An item whose height is known without laying it out, in a column with a height, is laid out once,
    /// at the height the column flexes it to: one with a height of its own, and one with vertical text, which
    /// is as tall as that is long, also in a column without a height. Everything here is laid out once, 27 boxes
    /// for 12 levels. For the first 8 levels it was 58,503.
    /// </summary>
    [Theory]
    [InlineData("height:100px", "height:100px")]
    [InlineData("height:100px", "height:50%")]
    [InlineData("height:100px", "height:20px;flex-grow:1")]
    [InlineData("height:100px", "width:50px;height:50px")]
    [InlineData("height:100px", "writing-mode:vertical-lr")]
    [InlineData("height:100px", "writing-mode:vertical-lr;flex-grow:1")]
    [InlineData("height:100px", "writing-mode:vertical-lr;height:150px")]
    [InlineData("", "writing-mode:vertical-lr")]
    [InlineData("align-items:flex-start", "writing-mode:vertical-lr")]
    public void Nested_Items_With_A_Known_Height_Are_Laid_Out_Once(string column, string item)
    {
        const int depth = 12;
        var (page, _) = Nest(depth, (parent, _) =>
            LayoutTestPage.Styled(LayoutTestPage.Styled(parent, $"display:flex;flex-direction:column;{column}"), item));

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= 2 * depth + 3, $"{laidOut} boxes laid out for {depth} nested columns");
    }

    /// <summary>
    /// One that is too tall for its column is laid out for the height of its content first, which it does not
    /// shrink below, and that is not done again at each level: 35 boxes for 8 levels, and 4,737 before.
    /// </summary>
    [Fact]
    public void Nested_Items_That_Are_Too_Tall_Do_Not_Double_The_Work_Per_Level()
    {
        var (page, _) = Nest(8, (parent, _) =>
            LayoutTestPage.Styled(LayoutTestPage.Styled(parent, "display:flex;flex-direction:column;height:100px"), "height:150px"));

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= 40, $"{laidOut} boxes laid out for 8 nested columns");
    }

    /// <summary>
    /// A pane that fills what is left of a column is no shorter than its content, for whose height it is laid
    /// out first. In an app shell in an app shell, the first of these layouts tells how tall every pane in it
    /// is: 277 boxes for 8 levels, and 789 where each was measured again at its own. Before the panes were
    /// flexed at all it was 490.
    /// </summary>
    [Fact]
    public void Nested_App_Shells_Measure_Each_Pane_Once()
    {
        const int depth = 8;
        var statuses = new List<CssBox>();
        var (page, shell) = Nest(1, (parent, _) => LayoutTestPage.Styled(parent, "display:flex;flex-direction:column;height:700px"));
        var parent = shell;
        LayoutTestPage.Style(shell.Boxes[0], "flex-shrink:0");

        for (int level = 0; level < depth; level++)
        {
            var pane = LayoutTestPage.Styled(parent, "display:flex;flex-grow:1;flex-basis:0px");
            var sidebar = LayoutTestPage.Styled(pane, "display:flex;flex-direction:column;width:80px");
            foreach (string style in (string[])["", "", "margin-top:auto"])
                LayoutTestPage.Styled(sidebar, $"height:10px;{style}");

            var main = LayoutTestPage.Styled(pane, "display:flex;flex-direction:column;flex-grow:1;flex-basis:0px");
            LayoutTestPage.Styled(main, "height:16px");
            parent = main;
            statuses.Add(sidebar.Boxes[2]);
        }

        long laidOut = BoxesLaidOut(page);

        Assert.True(laidOut <= 300, $"{laidOut} boxes laid out for {depth} nested app shells");
        Assert.All(statuses, status => Assert.Equal(700, status.ActualBottom - shell.Location.Y, 1));
    }

    /// <summary>
    /// The height of the content is that of the present one: a pane in a column too short for it is 50px tall,
    /// and in the next layout 70px, as what is in it is then.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void A_Pane_Is_As_Tall_As_What_Is_In_It_Now()
    {
        var page = new LayoutTestPage("300px");
        var column = LayoutTestPage.Styled(page.Block, "display:flex;flex-direction:column;height:100px");
        var pane = LayoutTestPage.Styled(column, "flex-grow:1;flex-basis:0px");
        var content = LayoutTestPage.Styled(pane, "height:50px");
        LayoutTestPage.Styled(column, "height:80px;flex-shrink:0");

        page.Layout();
        Assert.Equal("0+50 50+80", Items(column));

        content.Height = "70px";
        page.Layout();
        Assert.Equal("0+70 70+80", Items(column));
    }

    /// <summary>
    /// Lays out a column filled by <paramref name="fill"/> in a row that is 100px tall in each of
    /// <paramref name="ways"/>, by <c>flex</c> and by <c>inline-flex</c>, and compares the tops of its
    /// children in it and their heights.
    /// </summary>
    private static void AssertItems(string items, string[] ways, Action<CssBox> fill, Action<CssBox>? check = null)
    {
        foreach (string display in (string[])["flex", "inline-flex"])
        {
            foreach (string way in ways)
            {
                var page = new LayoutTestPage("800px");
                var row = Row(page, way);
                row.Display = display;
                var column = Column(row);
                fill(column);
                if (way == "sibling")
                    LayoutTestPage.Box(row, box => (box.Width, box.Height) = ("20px", "100px"));

                page.Layout();

                Assert.Equal($"{display}, {way}: {items}", $"{display}, {way}: {Items(column)}");
                check?.Invoke(column);
            }
        }
    }

    private static CssBox Row(LayoutTestPage page, string way) =>
        LayoutTestPage.Box(way == "percentage" ? LayoutTestPage.Box(page.Block, box => box.Height = "200px") : page.Block, row =>
        {
            (row.Display, row.Width) = ("flex", "300px");
            if (way is "height" or "percentage")
                row.Height = way == "height" ? "100px" : "50%";
            else if (way == "min-height")
                (row.MinHeight, row.IsMinHeightSpecified) = ("100px", true);
            else if (way == "max-height")
                row.MaxHeight = "100px";
        });

    private static CssBox Column(CssBox row) =>
        LayoutTestPage.Box(row, box => (box.Display, box.FlexDirection, box.Width) = ("flex", "column", "100px"));

    private static CssBox Item(CssBox column, string height) =>
        LayoutTestPage.Box(column, box => box.Height = height);

    /// <summary>A column of a 20px item and a 10px one that <c>margin-top: auto</c> pushes to its bottom.</summary>
    private static CssBox SidebarWithAFooter(CssBox row)
    {
        var column = Column(row);
        Item(column, "20px").FlexShrink = "0";
        var footer = Item(column, "10px");
        (footer.FlexShrink, footer.MarginTop) = ("0", CssConstants.Auto);
        return column;
    }

    /// <summary>
    /// Nests <paramref name="depth"/> levels, each in the box the one around it returns, with a 10px box
    /// in the last, and what <paramref name="after"/> puts after the next level in each.
    /// </summary>
    private static (LayoutTestPage Page, CssBox Top) Nest(
        int depth, Func<CssBox, int, CssBox> addLevel, Action<CssBox, int>? after = null)
    {
        var page = new LayoutTestPage("800px");
        var levels = new List<CssBox>();
        var parent = page.Block;

        for (int level = depth - 1; level >= 0; level--)
            levels.Add(parent = addLevel(parent, level));

        LayoutTestPage.Box(parent, box => (box.Width, box.Height) = ("10px", "10px"));

        for (int i = 0; i < depth; i++)
            after?.Invoke(levels[i], depth - 1 - i);

        return (page, page.Block.Boxes[0]);
    }

    /// <summary>A box beside the column of a level, 10px taller than the one in the level inside it.</summary>
    private static void Beside(CssBox row, int level) =>
        LayoutTestPage.Box(row, box => (box.Width, box.Height) = ("5px", 20 + 10 * level + "px"));

    private static long BoxesLaidOut(LayoutTestPage page)
    {
        LayoutWorkTrace.Reset();
        LayoutWorkTrace.Enabled = true;
        try
        {
            page.Layout();
            return LayoutWorkTrace.Counts().GetValueOrDefault(LayoutWorkTrace.Counters.BoxesLaidOut);
        }
        finally
        {
            LayoutWorkTrace.Enabled = false;
            LayoutWorkTrace.Reset();
        }
    }

    /// <summary>How far each child of <paramref name="column"/> is from its top, and how tall it is.</summary>
    private static string Items(CssBox column) =>
        string.Join(" ", column.Boxes.Select(item =>
            $"{Rounded(item.Location.Y - column.ClientTop)}+{Rounded(item.Size.Height)}"));

    private static int Rounded(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
