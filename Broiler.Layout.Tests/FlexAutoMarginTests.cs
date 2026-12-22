using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// CSS Flexbox §8.1: a flex item's <c>auto</c> margins take the free space beside the item, before
/// <c>justify-content</c> and <c>align-self</c> align anything.
/// </summary>
/// <remarks>
/// <para>
/// They counted as nothing: <c>margin-left: auto</c>, the usual way to push the last item of a row to
/// its end, left it beside the one before, and <c>margin: auto</c> centred nothing.
/// </para>
/// <para>
/// Each container is 200px wide between 11px and 7px of padding, on a page of its own, and each number
/// is how far an item is from the left of the container's content box, measured in Chromium 159. The
/// four are for <c>row</c> and <c>row-reverse</c> in left-to-right text and then in right-to-left text.
/// </para>
/// </remarks>
public sealed class FlexAutoMarginTests
{
    /// <summary>
    /// Items 40, 30 and 20px wide with 5px between them leave 100px, which the auto margins share,
    /// whatever <c>justify-content</c> says. An auto margin is on its own side, whichever way the items
    /// run: <c>margin-left: auto</c> on the last does nothing where that is the leftmost.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("a- -- --", "100 145 180", "160 25 0", "160 25 0", "100 145 180")]
    [InlineData("-- -- a-", "0 45 180", "160 125 100", "160 125 100", "0 45 180")]
    [InlineData("-- -- -a", "0 45 80", "160 125 0", "160 125 0", "0 45 80")]
    [InlineData("aa -- --", "50 145 180", "110 25 0", "110 25 0", "50 145 180")]
    [InlineData("a- aa --", "33 112 180", "160 58 0", "160 58 0", "33 112 180")]
    public void Auto_Margins_Along_A_Row_Share_Its_Free_Space(string margins, params string[] lefts)
    {
        string[] sides = margins.Split(' ');

        foreach (string justifyContent in (string[])["normal", "center", "flex-end", "space-between"])
        {
            AssertRows(lefts, [40, 30, 20], row =>
            {
                (row.JustifyContent, row.ColumnGap) = (justifyContent, "5px");
                for (int i = 0; i < sides.Length; i++)
                    AutoMargins(row.Boxes[i], sides[i]);
            });
        }
    }

    /// <summary>
    /// With no space to share, for 280px of items in 200px, they are nothing, and
    /// <c>justify-content</c> aligns the items.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Without_Free_Space_They_Are_Nothing() =>
        AssertRows(["-80 40 130", "160 70 0", "160 70 0", "-80 40 130"], [120, 90, 70], row =>
        {
            row.JustifyContent = "flex-end";
            AutoMargins(row.Boxes[1], "aa");
        });

    /// <summary>
    /// Across a row, 50px tall here: a 10px item goes to the bottom with <c>margin-top: auto</c>, to
    /// the top with <c>margin-bottom: auto</c> and to the middle with both, whatever
    /// <c>align-items</c> says.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData(true, false, 40)]
    [InlineData(false, true, 0)]
    [InlineData(true, true, 20)]
    public void Auto_Margins_Across_A_Row_Place_An_Item(bool top, bool bottom, double expected)
    {
        foreach (string alignItems in (string[])["normal", "center", "flex-end"])
        {
            var page = new LayoutTestPage("800px");
            var row = Container(page, "rtl", "row", [40]);
            (row.Height, row.AlignItems) = ("50px", alignItems);
            if (top)
                row.Boxes[0].MarginTop = CssConstants.Auto;
            if (bottom)
                row.Boxes[0].MarginBottom = CssConstants.Auto;

            page.Layout();

            Assert.Equal(expected, row.Boxes[0].Location.Y - row.ClientTop, 1);
        }
    }

    /// <summary>
    /// Across a column, a 40px item. One 250px wide, with no space for them, overflows the column at
    /// the end of its text.
    /// </summary>
    [Theory(Timeout = 600000)]
    [InlineData("a-", "160 0", "160 -50")]
    [InlineData("-a", "0 0", "0 -50")]
    [InlineData("aa", "80 0", "80 -50")]
    public void Auto_Margins_Across_A_Column_Place_An_Item(string margins, string ltr, string rtl)
    {
        foreach (string alignItems in (string[])["normal", "center", "flex-end"])
        {
            foreach (string flexDirection in (string[])["column", "column-reverse"])
            {
                foreach (string direction in (string[])["ltr", "rtl"])
                {
                    var page = new LayoutTestPage("800px");
                    var column = Container(page, direction, flexDirection, [40, 250]);
                    column.AlignItems = alignItems;
                    foreach (var item in column.Boxes)
                        AutoMargins(item, margins);

                    page.Layout();

                    Assert.Equal(direction == "ltr" ? ltr : rtl, Lefts(column));
                }
            }
        }
    }

    /// <summary>Makes the left margin auto for an <c>a</c> in the first place, the right one in the second.</summary>
    private static void AutoMargins(CssBox item, string sides)
    {
        if (sides[0] == 'a')
            item.MarginLeft = CssConstants.Auto;
        if (sides[1] == 'a')
            item.MarginRight = CssConstants.Auto;
    }

    private static void AssertRows(string[] lefts, int[] widths, Action<CssBox> style)
    {
        var found = new List<string>();

        foreach (string direction in (string[])["ltr", "rtl"])
        {
            foreach (string flexDirection in (string[])["row", "row-reverse"])
            {
                var page = new LayoutTestPage("800px");
                var row = Container(page, direction, flexDirection, widths);
                style(row);

                page.Layout();
                found.Add(Lefts(row));
            }
        }

        Assert.Equal(lefts, found);
    }

    /// <summary>A container of items of the given widths, 10px tall, that neither grow nor shrink.</summary>
    private static CssBox Container(LayoutTestPage page, string direction, string flexDirection, int[] widths)
    {
        var container = LayoutTestPage.Box(page.Block, box =>
        {
            (box.Display, box.Direction, box.FlexDirection) = ("flex", direction, flexDirection);
            (box.Width, box.PaddingLeft, box.PaddingRight) = ("200px", "11px", "7px");
        });

        foreach (int width in widths)
        {
            LayoutTestPage.Box(container, box =>
                (box.Width, box.Height, box.FlexShrink, box.Direction) = (width + "px", "10px", "0", direction));
        }

        return container;
    }

    private static string Lefts(CssBox container) =>
        string.Join(" ", container.Boxes.Select(item =>
            (int)Math.Round(item.Location.X - container.ClientLeft, MidpointRounding.AwayFromZero)));
}
