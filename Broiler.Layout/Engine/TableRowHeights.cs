using System;
using System.Collections.Generic;
using System.Linq;

namespace Broiler.Layout.Engine;

/// <summary>A row of a table that has been laid out, and what it takes part with where rows share out a height.</summary>
internal sealed class TableRow
{
    public required CssBox Box { get; init; }

    /// <summary>Where the row begins, and where its cells are laid out so far.</summary>
    public required double Top { get; set; }

    /// <summary>
    /// Where the row ends. So far, that is further down than its <see cref="Height"/> has it if a cell ends in it that needs
    /// more than the rows it spans.
    /// </summary>
    public required double Bottom { get; set; }

    /// <summary>How tall the row is: at first, as tall as the cells in it alone need it.</summary>
    public required double Height { get; set; }

    /// <summary>Whether the row, or a cell in it, has a length for its <c>height</c>.</summary>
    public required bool HasLength { get; init; }

    /// <summary>The largest percentage that the row, or a cell in it, has for its <c>height</c>, as a fraction, if any.</summary>
    public required double? Percentage { get; init; }

    /// <summary>Whether a cell in the row spans the next one, too.</summary>
    public required bool StartsSpan { get; init; }

    /// <summary>Whether the row is in the header or the footer of the table.</summary>
    public required bool IsInHeaderOrFooter { get; init; }

    /// <summary>How much of the height of the table groups without a row take right before this one.</summary>
    public double RoomBefore { get; set; }
}

/// <summary>
/// Shares out over the rows of a table what they have to be taller for: a cell that spans several of them, or a table that
/// is taller than its rows are together.
/// </summary>
/// <remarks>
/// <para>
/// CSS 2.1 §17.5.3 only says that the rows have to be tall enough, and the rest is as Chromium has it. Foremost, a row with a
/// height of its own keeps to that, and those without one take what there is, in proportion to how tall they are.
/// </para>
/// <para>
/// The last row that a cell spans took all that the cell needed, and in a table with a height all rows took the same. In a
/// 300px table, a heading with <c>height: 50px</c> above a row of 16px was 167px tall, where browsers leave it at 50px.
/// </para>
/// </remarks>
internal static class TableRowHeights
{
    /// <summary>
    /// How tall <paramref name="rows"/> are together, with <paramref name="spacing"/> between any two of them.
    /// </summary>
    internal static double Sum(IReadOnlyList<TableRow> rows, double spacing) =>
        rows.Sum(static row => row.Height) + spacing * (rows.Count - 1);

    /// <summary>Makes the rows that a cell spans taller by <paramref name="extra"/>, which it needs more than they have.</summary>
    internal static void GrowForSpan(IReadOnlyList<TableRow> rows, double extra)
    {
        // A percentage is one of the height of the table, which no row has yet.
        var startsSpan = rows.Skip(1).Where(static row => row.StartsSpan).ToList();
        var free = rows.Where(static row => row.Height > 0 && !(row.HasLength && row.Percentage is null)).ToList();

        if (startsSpan.Count > 0)
            ShareEqually(startsSpan, extra);
        else if (free.Count > 0)
            ShareInProportion(free, extra);
        else if (rows.All(static row => row.Height == 0))
            rows[^1].Height += extra;
        else
            ShareInProportion(rows, extra);
    }

    /// <summary>
    /// Makes the rows of a table taller by <paramref name="extra"/>, which it is taller than they are together. The rows of
    /// its body take that, if it has one, and not those of its header and footer; and where the body is in several groups,
    /// each group in proportion to how tall it is.
    /// </summary>
    /// <remarks>
    /// A body without a row takes it as well (<see cref="TableRow.RoomBefore"/>). A header above one, as in a table that waits
    /// for its data, was as tall as the table.
    /// </remarks>
    /// <param name="emptyGroups">The groups of the body that have no row, each by how many of <paramref name="rows"/> are
    /// before it.</param>
    internal static void GrowForTable(IReadOnlyList<TableRow> rows, double extra, double spacing, IReadOnlyList<int> emptyGroups)
    {
        var body = rows.Where(static row => !row.IsInHeaderOrFooter).ToList();
        var groups = (body.Count + emptyGroups.Count > 0 ? body : rows)
            .GroupBy(static row => row.Box.ParentBox).Select(static group => group.ToList()).ToList();
        double height = groups.Sum(group => Sum(group, spacing));

        // There is spacing after an empty group, too, in Chromium.
        extra = Math.Max(0, extra - spacing * emptyGroups.Count);
        double equalPart = extra / (groups.Count + emptyGroups.Count);

        foreach (var group in groups)
            GrowGroup(group, height > 0 ? extra * Sum(group, spacing) / height : equalPart, spacing);

        foreach (int next in emptyGroups)
        {
            if (height == 0 && next < rows.Count)
                rows[next].RoomBefore += equalPart;
        }
    }

    private static void GrowGroup(List<TableRow> rows, double extra, double spacing)
    {
        // First come the rows with a percentage, which is one of the height that the group comes to. Each takes what it lacks
        // of it, or a part of that if they lack too much. The percentages are 100% together at most, and the later rows get
        // what is left of that, as columns do. As much of a minimum as a length, a percentage made a row of `height: 100%`
        // below one of 50px as tall as the table, and it reached 50px below that.
        double height = Sum(rows, spacing) + extra;
        double left = 1;
        var lacks = new double[rows.Count];

        for (int i = 0; i < lacks.Length; i++)
        {
            double percentage = Math.Min(rows[i].Percentage ?? 0, left);
            left -= percentage;
            lacks[i] = Math.Max(0, percentage * height - rows[i].Height);
        }

        double lacking = lacks.Sum();
        double part = lacking > extra ? extra / lacking : 1;

        for (int i = 0; i < lacks.Length; i++)
            rows[i].Height += lacks[i] * part;

        extra -= lacking * part;
        if (extra <= 0)
            return;

        // Then those without a height, or if none of them has any content, the empty rows, or without one all of them.
        var free = rows.Where(static row => row.Height > 0 && !HasHeight(row)).ToList();
        var empty = rows.Where(static row => row.Height == 0).ToList();
        var emptyAndFree = empty.Where(static row => !HasHeight(row)).ToList();

        if (free.Count > 0)
            ShareInProportion(free, extra);
        else if (empty.Count > 0)
            ShareEqually(emptyAndFree.Count > 0 ? emptyAndFree : empty, extra);
        else
            ShareInProportion(rows, extra);

        static bool HasHeight(TableRow row) => row.HasLength || row.Percentage is not null;
    }

    private static void ShareEqually(IReadOnlyList<TableRow> rows, double extra)
    {
        foreach (TableRow row in rows)
            row.Height += extra / rows.Count;
    }

    private static void ShareInProportion(IReadOnlyList<TableRow> rows, double extra)
    {
        double height = rows.Sum(static row => row.Height);

        foreach (TableRow row in rows)
            row.Height += extra * row.Height / height;
    }
}
