using System.Drawing;
using Broiler.CSS;
using Broiler.Layout.Engine;

namespace Broiler.Layout.Tests;

/// <summary>
/// A <see cref="LayoutTestPage"/> with a table in a block 500px wide, and a block after it, for the tests of the heights of
/// tables. The table is given as the markup that its sizes were measured with in a browser.
/// </summary>
internal sealed class TableTestPage
{
    private readonly LayoutTestPage _page = new("500px");

    /// <param name="markup">The table, or boxes with one in them.</param>
    /// <param name="layouts">How often the page is laid out.</param>
    /// <param name="viewHeight">The height of the view, and of a page in it.</param>
    internal TableTestPage(string markup, int layouts = 1, float viewHeight = 768)
    {
        _page.View = new SizeF(1024, viewHeight);
        MarkupBoxes.Add(_page.Block, markup);
        Next = MarkupBoxes.Add(_page.Block, "<div style='height:10px'></div>");

        FlexGridItemBlockification.Generate(_page.Root);
        BlockLevelImageHorizontalTests.WrapBlockLevelImages(_page.Root);

        for (int i = 0; i < layouts; i++)
            _page.Layout();
    }

    /// <summary>The block after the table, with what the table is in.</summary>
    internal CssBox Next { get; }

    internal CssBox Table => All(CssConstants.Table, CssConstants.InlineTable)[0];

    /// <summary>The cells, in document order.</summary>
    internal IReadOnlyList<CssBox> Cells => All(CssConstants.TableCell);

    /// <summary>A table 500px wide.</summary>
    internal static string TableOf(string style, params string[] rows) =>
        $"<div style='display:table;width:500px;{style}'>{string.Concat(rows)}</div>";

    internal static string Row(params string[] cells) => $"<div style='display:table-row'>{string.Concat(cells)}</div>";

    /// <summary>
    /// A cell, aligned <c>top</c> unless its style says otherwise: browsers align the baselines of the cells of a row, which
    /// the engine does not yet.
    /// </summary>
    internal static string Cell(string style, string content = "") =>
        $"<div style='display:table-cell;vertical-align:top;{style}'>{content}</div>";

    internal static string Block(int height, string style = "") => $"<div style='height:{height}px;{style}'></div>";

    /// <summary>
    /// How tall the table is, and each cell in it, as <c>60: 60 40</c>. Fails if what comes after the table does not start
    /// right below it.
    /// </summary>
    internal string Heights()
    {
        Assert.Equal(Table.ActualBottom, Next.Location.Y, 1);
        return $"{Height(Table)}: {string.Join(' ', Cells.Select(Height))}";
    }

    /// <summary>
    /// Where the cells are from the top of the table, and how tall they are, as <c>0+60 60+40</c>.
    /// </summary>
    internal string Rows() => string.Join(' ', Cells.Select(Place));

    /// <summary>Where a box is from the top of the table, and how tall it is, as <c>10+60</c>.</summary>
    internal string Place(CssBox box) => $"{LayoutTestPage.Rounded(box.Location.Y - Table.Location.Y)}+{Height(box)}";

    /// <summary>The first box in the first cell.</summary>
    internal CssBox Content => Cells[0].Boxes.First(box => box.HtmlTag != null);

    /// <summary>Where the first word in <paramref name="box"/> is from the top of the table.</summary>
    internal string TextTop(CssBox box) => LayoutTestPage.Rounded(MarkupBoxes.WordsIn(box).First().Top - Table.Location.Y);

    private static string Height(CssBox box) => LayoutTestPage.Rounded(box.Size.Height);

    private CssBox[] All(params string[] displays) =>
        [.. MarkupBoxes.InDocumentOrder(_page.Block).Where(box => displays.Contains(box.Display))];
}
