using Broiler.CSS;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace Broiler.Layout.Engine;

/// <summary>
/// CSS Grid §7, §8.3: the explicit grid, which the templates of a grid and its named areas make, and the lines
/// in it that the items name with <c>grid-column</c> and <c>grid-row</c>.
/// </summary>
/// <remarks>
/// A line is the number of explicit tracks before it here: 0 for the first one, and as many as there are for the
/// last. The implicit lines go on from there, and before the first one they are negative.
/// </remarks>
internal partial class CssBox
{
    private const string LineStart = "-start", LineEnd = "-end";

    // ─────────────────────────── Named areas (§7.3) ───────────────────────────

    /// <summary>The named areas of a grid: the rows and columns their strings make, and the lines around each.</summary>
    private sealed class NamedGridAreas
    {
        public int Rows { get; private init; }
        public int Columns { get; private init; }
        public Dictionary<string, (int Top, int Left, int Bottom, int Right)> Areas { get; } = new(StringComparer.Ordinal);

        /// <summary>
        /// Reads <c>grid-template-areas</c>. Null for <c>none</c>, and for a value that is not valid: strings of
        /// different lengths, or an area that is not one rectangle.
        /// </summary>
        public static NamedGridAreas? Parse(string? value)
        {
            var rows = new List<List<string?>>();

            for (int i = 0; value != null && i < value.Length; i++)
            {
                if (char.IsWhiteSpace(value[i]))
                    continue;

                int end = StringEnd(value, i);

                if (end < 0 || ReadCells(value[(i + 1)..end]) is not { Count: > 0 } cells || rows.Count > 0 && cells.Count != rows[0].Count)
                    return null;

                rows.Add(cells);
                i = end;
            }

            if (rows.Count is 0 or > MaxGridLine || rows[0].Count > MaxGridLine)
                return null;

            var areas = new NamedGridAreas { Rows = rows.Count, Columns = rows[0].Count };
            var cellCounts = new Dictionary<string, int>(StringComparer.Ordinal);

            for (int row = 0; row < areas.Rows; row++)
            {
                for (int column = 0; column < areas.Columns; column++)
                {
                    if (rows[row][column] is not { } name)
                        continue;

                    cellCounts[name] = cellCounts.GetValueOrDefault(name) + 1;
                    areas.Areas[name] = areas.Areas.TryGetValue(name, out var area)
                        ? (area.Top, Math.Min(area.Left, column), row + 1, Math.Max(area.Right, column + 1))
                        : (row, column, row + 1, column + 1);
                }
            }

            foreach (var (name, area) in areas.Areas)
            {
                if ((area.Bottom - area.Top) * (area.Right - area.Left) != cellCounts[name])
                    return null;
            }

            return areas;
        }

        /// <summary>The cells of a row, null for one that dots leave empty; no list at all where the string is not valid.</summary>
        private static List<string?>? ReadCells(string row)
        {
            var cells = new List<string?>();

            for (int i = 0; i < row.Length;)
            {
                int start = i;

                if (char.IsWhiteSpace(row[i]))
                {
                    i++;
                }
                else if (row[i] == '.')
                {
                    while (i < row.Length && row[i] == '.') i++;
                    cells.Add(null);
                }
                else
                {
                    while (i < row.Length && (char.IsAsciiLetterOrDigit(row[i]) || row[i] is '-' or '_' or > '\u007f')) i++;
                    if (i == start) return null;
                    cells.Add(row[start..i]);
                }
            }

            return cells;
        }
    }

    /// <summary>Whether <paramref name="value"/> is one that <c>grid-template-areas</c> can have.</summary>
    internal static bool IsGridTemplateAreas(string value) =>
        IsNoneOrEmptyTemplate(value) || NamedGridAreas.Parse(value) != null;

    /// <summary>Where the string that starts at <paramref name="start"/> ends, at its closing quote, or -1.</summary>
    private static int StringEnd(string value, int start)
    {
        if (value[start] is not ('"' or '\''))
            return -1;

        for (int i = start + 1; i < value.Length; i++)
        {
            if (value[i] == '\\') i++;
            else if (value[i] == value[start]) return i;
        }

        return -1;
    }

    /// <summary>
    /// Adds the named areas of this grid to its explicit grid: tracks for those that the templates do not size, which
    /// have the size of implicit ones (§7.1), and the lines <c>name-start</c> and <c>name-end</c> around each area.
    /// </summary>
    /// <returns>Whether it has any.</returns>
    private bool AddNamedAreas(
        List<GridTrackSpec> columns, GridTrackSpec implicitColumn, Dictionary<string, List<int>> columnNames,
        List<GridTrackSpec> rows, GridTrackSpec implicitRow, Dictionary<string, List<int>> rowNames)
    {
        if (NamedGridAreas.Parse(GridTemplateAreas) is not { } areas)
            return false;

        while (columns.Count < areas.Columns) columns.Add(implicitColumn);
        while (rows.Count < areas.Rows) rows.Add(implicitRow);

        foreach (var (name, area) in areas.Areas)
        {
            NameLine(columnNames, name + LineStart, area.Left);
            NameLine(columnNames, name + LineEnd, area.Right);
            NameLine(rowNames, name + LineStart, area.Top);
            NameLine(rowNames, name + LineEnd, area.Bottom);
        }

        return true;
    }

    /// <summary>
    /// Reads the form of <c>grid-template</c> that draws the areas (§7.4): a string for each row, with the names of the
    /// lines around it and its size, and then the columns after a slash.
    /// </summary>
    internal static bool TryParseGridTemplateWithAreas(string value, out string areas, out string rows, out string columns)
    {
        (areas, rows, columns) = ("", "", CssConstants.None);
        StringBuilder strings = new(), sizes = new();
        bool isSized = true;

        for (int i = 0; i < value.Length;)
        {
            if (char.IsWhiteSpace(value[i]))
            {
                i++;
                continue;
            }

            if (value[i] == '/')
            {
                columns = value[(i + 1)..].Trim();
                if (columns.Length == 0) return false;
                break;
            }

            int start = i;

            if (value[i] is '"' or '\'')
            {
                i = StringEnd(value, i) + 1;
                if (i == 0) return false;

                // A row without a size of its own is an `auto` one.
                if (!isSized) sizes.Append("auto ");
                isSized = false;
                strings.Append(value, start, i - start).Append(' ');
                continue;
            }

            i = value[i] == '[' ? value.IndexOf(']', i) + 1 : TokenEnd(value, i);
            if (i <= start) return false;

            if (value[start] == '[')
            {
                if (!isSized) sizes.Append("auto ");
                isSized = true;
            }
            else if (isSized)
            {
                return false;
            }
            else
            {
                isSized = true;
            }

            sizes.Append(value, start, i - start).Append(' ');
        }

        if (!isSized) sizes.Append("auto");
        (areas, rows) = (strings.ToString().Trim(), sizes.ToString().Trim());
        return areas.Length > 0 && NamedGridAreas.Parse(areas) != null;

        static int TokenEnd(string value, int i)
        {
            for (int depth = 0; i < value.Length; i++)
            {
                if (value[i] == '(') depth++;
                else if (value[i] == ')') depth--;
                else if (depth == 0 && (char.IsWhiteSpace(value[i]) || value[i] is '/' or '"' or '\'' or '[')) break;
            }

            return i;
        }
    }

    // ─────────────────────────── Named lines (§7.2, §8.3) ───────────────────────────

    /// <summary>
    /// The lines that a track list names in brackets. One can have several names, and a name several lines, which
    /// are in the order they have in the grid.
    /// </summary>
    /// <param name="repetitions">How often an <c>auto-fill</c> or <c>auto-fit</c> in the list repeats its tracks.</param>
    private static Dictionary<string, List<int>> ParseLineNames(string template, int repetitions = 0)
    {
        var result = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        if (!string.IsNullOrWhiteSpace(template))
        {
            int line = 0;
            CollectLineNames(template, result, ref line, depth: 0, repetitions);
        }

        return result;
    }

    private static void CollectLineNames(
        string v, Dictionary<string, List<int>> result, ref int line, int depth, int repetitions)
    {
        if (depth > 4) return;
        int i = 0, n = v.Length;

        while (i < n)
        {
            while (i < n && char.IsWhiteSpace(v[i])) i++;
            if (i >= n) break;

            if (v[i] == '[')
            {
                int close = v.IndexOf(']', i);
                if (close < 0) return;

                foreach (var name in v[(i + 1)..close].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                    NameLine(result, name, line);

                i = close + 1;
                continue;
            }

            int start = i, paren = 0;
            while (i < n && (paren > 0 || !char.IsWhiteSpace(v[i])))
            {
                if (v[i] == '(') paren++;
                else if (v[i] == ')') paren--;
                i++;
            }

            string token = v[start..i];

            if (token.StartsWith("repeat(", StringComparison.OrdinalIgnoreCase) && token.EndsWith(')'))
            {
                string inner = token[7..^1];
                int comma = inner.IndexOf(',');

                if (comma < 0) return;

                int count = AutoRepeatCountKind(token) != null ? repetitions
                    : int.TryParse(inner[..comma].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int times) ? times : 0;

                if (count is < 1 or > MaxGridLine) return;

                for (int r = 0; r < count; r++)
                    CollectLineNames(inner[(comma + 1)..], result, ref line, depth + 1, repetitions);

                continue;
            }

            line++;                      // one track (length / minmax / keyword)
        }
    }

    private static void NameLine(Dictionary<string, List<int>> names, string name, int line)
    {
        if (!names.TryGetValue(name, out var lines))
            names[name] = lines = [];

        int index = lines.BinarySearch(line);
        if (index < 0) lines.Insert(~index, line);
    }

    /// <summary>
    /// What one side of <c>grid-column</c> or <c>grid-row</c> says: <c>auto</c>, a line by its number, its name or
    /// both, or <c>span</c> and how many lines on, or how many of a name.
    /// </summary>
    private readonly record struct GridLineReference(bool IsSpan, int Number, string? Name)
    {
        // Farther than any line that a grid can have here, counted from either end.
        private const int FarthestNumber = 3 * MaxGridLine;

        /// <summary>Whether it is a name alone, which stands for the area of that name as well.</summary>
        public bool IsNameAlone => !IsSpan && Number == 0 && Name != null;

        public static GridLineReference Parse(string side)
        {
            bool isSpan = false;
            int number = 0;
            string? name = null;

            foreach (string token in side.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (token.Equals("span", StringComparison.OrdinalIgnoreCase)) isSpan = true;
                else if (BigInteger.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
                    number = (int)BigInteger.Clamp(parsed, -FarthestNumber, FarthestNumber);
                else if (!token.Equals(CssConstants.Auto, StringComparison.OrdinalIgnoreCase)) name = token;
            }

            return new(isSpan, isSpan ? Math.Max(1, number) : number, name);
        }

        /// <summary>Both sides of a <c>grid-column</c> or <c>grid-row</c>, of which a name alone gives both (§8.4).</summary>
        public static (GridLineReference Start, GridLineReference End) ParseBoth(string? value)
        {
            string v = value ?? "";
            int slash = v.IndexOf('/');
            var start = Parse(slash < 0 ? v : v[..slash]);
            return (start, slash >= 0 ? Parse(v[(slash + 1)..]) : start.IsNameAlone ? start : default);
        }
    }

    /// <summary>
    /// The box whose <c>grid-column</c> and <c>grid-row</c> say where this item of a grid goes: its own, but for an
    /// anonymous block that is there for the block-level image in it (<see cref="CssLayoutEngine.BlockLevelImageOf"/>),
    /// where the image has them.
    /// </summary>
    private CssBox PlacedInGrid => CssLayoutEngine.BlockLevelImageOf(this) ?? this;

    /// <summary>
    /// Whether <paramref name="side"/>, one side of a <c>grid-column</c> or <c>grid-row</c>, is a name alone, which is that of
    /// the other side as well where nothing is said of it (§8.4).
    /// </summary>
    internal static bool IsGridLineNameAlone(string side) => GridLineReference.Parse(side).IsNameAlone;

    /// <summary>The lines of one axis of a grid that items can name.</summary>
    private readonly struct GridLines(int tracks, IReadOnlyDictionary<string, List<int>>? names)
    {
        private List<int> Named(string name) => names != null && names.TryGetValue(name, out var lines) ? lines : [];

        /// <summary>
        /// The line that <paramref name="reference"/> is, or null if it is <c>auto</c> or a span. A name alone is the
        /// edge of the area of that name on this side, where there is one, or else the first line with the name. All
        /// implicit lines have every name, beyond the lines of the explicit grid that have it.
        /// </summary>
        public int? Find(GridLineReference reference, bool isEnd)
        {
            var (isSpan, number, name) = reference;

            if (isSpan || number == 0 && name == null)
                return null;

            if (name == null)
                return number > 0 ? number - 1 : tracks + 1 + number;

            if (number == 0)
            {
                if (Named(name + (isEnd ? LineEnd : LineStart)) is { Count: > 0 } edges)
                    return edges[0];

                number = 1;
            }

            var lines = Named(name);

            return number > 0
                ? number <= lines.Count ? lines[number - 1] : tracks + number - lines.Count
                : -number <= lines.Count ? lines[^-number] : number + lines.Count;
        }

        /// <summary>The line that <paramref name="span"/> leads to from <paramref name="line"/>, towards the end or the start.</summary>
        public int Follow(GridLineReference span, int line, bool towardsEnd)
        {
            int left = span.Number;

            if (span.Name is not { } name)
                return towardsEnd ? line + left : line - left;

            var lines = Named(name);

            for (int i = 0; i < lines.Count; i++)
            {
                int next = towardsEnd ? lines[i] : lines[^(i + 1)];

                if ((towardsEnd ? next > line : next < line) && --left == 0)
                    return next;
            }

            return towardsEnd ? Math.Max(line, tracks) + left : Math.Min(line, 0) - left;
        }
    }

    /// <summary>
    /// Where <paramref name="value"/>, a <c>grid-column</c> or <c>grid-row</c>, places an item (CSS Grid §8.3): the line it
    /// starts at, null where that is left to auto-placement, and how many tracks it spans.
    /// </summary>
    private static (int? start, int span) ParseGridLine(
        string? value, int explicitTracks, IReadOnlyDictionary<string, List<int>>? names = null)
    {
        var (start, end) = GridLineReference.ParseBoth(value);
        var lines = new GridLines(explicitTracks, names);
        int? from = lines.Find(start, isEnd: false), to = lines.Find(end, isEnd: true);

        if (from is { } first)
            to ??= end.IsSpan ? lines.Follow(end, first, towardsEnd: true) : first + 1;
        else if (to is { } last)
            from = start.IsSpan ? lines.Follow(start, last, towardsEnd: false) : last - 1;
        else
            // Of two spans, that of the start counts, and without a line to count from, one for a name is one track.
            return (null, start.IsSpan ? TracksOf(start) : end.IsSpan ? TracksOf(end) : 1);

        // §8.3.1: lines in the wrong order change places, and between two that are the same there is one track.
        int a = from!.Value, b = to!.Value;
        return (Math.Min(a, b), Math.Max(1, Math.Abs(b - a)));

        static int TracksOf(GridLineReference span) => span.Name == null ? span.Number : 1;
    }

    /// <summary>
    /// The two lines that <paramref name="value"/> gives an absolutely positioned child of a grid (CSS Grid §9.1), counted
    /// with the <paramref name="explicitStart"/> implicit tracks before the explicit grid. Null for one that is
    /// <c>auto</c>, which is the edge of the grid's padding box and no line.
    /// </summary>
    private static (int? startLine, int? endLine) ParseAbsposGridLines(
        string? value, int explicitTracks, int explicitStart, IReadOnlyDictionary<string, List<int>>? names = null)
    {
        var (start, end) = GridLineReference.ParseBoth(value);
        var lines = new GridLines(explicitTracks, names);
        int? from = lines.Find(start, isEnd: false), to = lines.Find(end, isEnd: true);

        if (from is { } first && end.IsSpan)
            to = lines.Follow(end, first, towardsEnd: true);
        else if (to is { } last && start.IsSpan)
            from = lines.Follow(start, last, towardsEnd: false);

        if (from >= to)
            (from, to) = from > to ? (to, from) : (from, from + 1);

        return (from + explicitStart, to + explicitStart);
    }

    // ─────────────────────────── auto-fit (§7.2.3.2) ───────────────────────────

    /// <summary>The tracks that an <c>auto-fill</c> or <c>auto-fit</c> in a track list makes.</summary>
    /// <param name="First">How many tracks of the list are before them.</param>
    /// <param name="Tracks">How many they are, and 0 in a list without such a repeat.</param>
    /// <param name="Repetitions">How often the tracks in it are repeated for that.</param>
    /// <param name="IsFit">Whether it is an <c>auto-fit</c>, whose tracks collapse where nothing is in them.</param>
    private readonly record struct AutoRepeat(int First, int Tracks, int Repetitions, bool IsFit);

    /// <summary>
    /// Takes the tracks of an <c>auto-fit</c> that no item is in out of the grid. A collapsed track has no size, and the
    /// gutters on its two sides are one: as if it was not there.
    /// </summary>
    /// <param name="specs">The explicit tracks, which start after <paramref name="explicitStart"/> implicit ones.</param>
    /// <param name="count">How many tracks the grid has.</param>
    /// <returns>For each line of the grid, how many of the tracks before it are left. Null where all of them are.</returns>
    private static int[]? CollapseEmptyTracks(
        AutoRepeat repeat, List<GridPlacement> placements, bool areColumns, int explicitStart, List<GridTrackSpec> specs, ref int count)
    {
        if (!repeat.IsFit)
            return null;

        var isEmpty = new bool[count];
        Array.Fill(isEmpty, true, explicitStart + repeat.First, repeat.Tracks);

        foreach (var p in placements)
            Array.Fill(isEmpty, false, areColumns ? p.PlacedCol : p.PlacedRow, areColumns ? p.ColSpan : p.RowSpan);

        if (Array.IndexOf(isEmpty, true) < 0)
            return null;

        var linesLeft = new int[count + 1];

        for (int t = 0; t < count; t++)
            linesLeft[t + 1] = linesLeft[t] + (isEmpty[t] ? 0 : 1);

        for (int i = 0; i < placements.Count; i++)
        {
            var p = placements[i];
            if (areColumns) p.PlacedCol = linesLeft[p.PlacedCol];
            else p.PlacedRow = linesLeft[p.PlacedRow];
            placements[i] = p;
        }

        for (int t = count - 1; t >= 0; t--)
            if (isEmpty[t]) specs.RemoveAt(t - explicitStart);

        count = linesLeft[count];
        return linesLeft;
    }
}
