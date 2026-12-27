using System;
using System.Collections.Generic;

namespace Broiler.Layout.Engine;

/// <summary>
/// <c>text-wrap: balance</c> (CSS Text 4 §6.3.2): the lines of a paragraph about as long as one another, and no more of them.
/// </summary>
/// <remarks>
/// Each paragraph up to a forced break goes in as little width as it can without another line. As in Chrome, a block with more than
/// six lines stays as it is, and so does one that shows only some of them. Chrome also weighs how much room each line leaves, and with
/// three lines or more can end one a word earlier. The width is that of the flow alone: the lines are aligned in the whole block.
/// </remarks>
internal sealed class BalancedLines
{
    private const int MostLines = 6;

    // The lines of what is in a block that is only tried out are not balanced. In a nest of such blocks, each would try out all that
    // is in it again.
    [ThreadStatic] private static bool _isTrying;

    // How many lines each paragraph has, and how much narrower than the block it is.
    private readonly List<int> _lines = [1];
    private double[] _insets = [];

    /// <summary>How much narrower than the block the paragraph is that the flow is in.</summary>
    internal double Inset => _lines.Count <= _insets.Length ? _insets[_lines.Count - 1] : 0;

    /// <summary>The flow begins a line, after a forced break or where the one before had no room.</summary>
    internal void BeginLine(bool isForced)
    {
        if (isForced)
            _lines.Add(1);
        else
            _lines[^1]++;
    }

    /// <summary>
    /// Lays the lines of <paramref name="block"/> out by <paramref name="flow"/>, as often as it takes to balance them where the
    /// block says so.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <param name="width">How wide its lines can be.</param>
    /// <param name="flow">Lays them out from the start.</param>
    internal static void LayOut(CssBox block, double width, Action flow)
    {
        if (_isTrying || block.TextWrapStyle != "balance" || width is <= 0 or >= 90999 || InlineFloats.IsFlexOrGridContainer(block)
            || block.ResolveLineClamp() is not null)
        {
            flow();
            return;
        }

        List<int> lines = LayOut(block, [], flow);
        if (block.LineBoxes.Count > MostLines || !lines.Exists(static count => count > 1))
            return;

        // Between a width that is enough for each paragraph, and one that is not.
        int count = lines.Count;
        var enough = new double[count];
        Array.Fill(enough, width);
        var tooLittle = new double[count];

        _isTrying = true;
        try
        {
            while (true)
            {
                var tried = (double[])enough.Clone();
                bool isDone = true;
                for (int i = 0; i < count; i++)
                {
                    if (lines[i] == 1 || enough[i] - tooLittle[i] <= 0.5)
                        continue;

                    tried[i] = (enough[i] + tooLittle[i]) / 2;
                    isDone = false;
                }

                if (isDone)
                    break;

                List<int> triedLines = LayOut(block, InsetsOf(tried), flow);
                for (int i = 0; i < count; i++)
                {
                    if (tried[i] != enough[i])
                        (i < triedLines.Count && triedLines.Count == count && triedLines[i] <= lines[i] ? enough : tooLittle)[i] = tried[i];
                }
            }
        }
        finally
        {
            _isTrying = false;
        }

        // Beside floats, how long one paragraph is can change the next.
        List<int> balanced = LayOut(block, InsetsOf(enough), flow);
        bool isLonger = balanced.Count != count;
        for (int i = 0; i < count && !isLonger; i++)
            isLonger = balanced[i] > lines[i];

        if (isLonger)
            LayOut(block, [], flow);

        double[] InsetsOf(double[] widths) => Array.ConvertAll(widths, tried => width - tried);
    }

    private static List<int> LayOut(CssBox block, double[] insets, Action flow)
    {
        var lines = new BalancedLines { _insets = insets };
        block.BalancedLines = lines;
        try
        {
            flow();
        }
        finally
        {
            block.BalancedLines = null;
        }

        return lines._lines;
    }
}
